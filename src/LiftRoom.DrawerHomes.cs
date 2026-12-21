using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const float DrawerHomeSpacing = 4f;
    private const float DrawerHomeClearance = 0.91f;
    private const int DrawerHomeAttempts = 3;
    private static readonly AccessTools.FieldRef<RoomVolume, bool> DrawerTruckRoom =
        AccessTools.FieldRefAccess<RoomVolume, bool>("Truck");
    private static readonly AccessTools.FieldRef<RoomVolume, bool> DrawerExtractionRoom =
        AccessTools.FieldRefAccess<RoomVolume, bool>("Extraction");
    private static readonly AccessTools.FieldRef<PhysGrabObjectImpactDetector, bool> DrawerPitTeleport =
        AccessTools.FieldRefAccess<PhysGrabObjectImpactDetector, bool>("destroyDisableTeleport");
    private delegate void ReadValuableMarker(ValuableVolume marker, out Vector3 center, out Vector3 halfExtents);
    private static readonly ReadValuableMarker ValuableMarkerBounds = (ReadValuableMarker)AccessTools
        .DeclaredMethod(typeof(ValuableVolume), "OverlapBoxDataGet").CreateDelegate(typeof(ReadValuableMarker));
    private readonly Collider[] drawerHomeHits = new Collider[48];
    private Module[] drawerHomeRooms = [];
    private Vector3[] drawerProtectedExtractions = [];
    private Bounds[] drawerProtectedValuables = [];
    private bool drawerPitRecoverySet;
    private bool drawerHomesAssigned;
    private int drawerHomeSearches;
    private float nextDrawerHomeSearch;
    private Bounds? drawerMissionBounds;
    private float? drawerFallLimit;

    private void InitializeDrawerHomes()
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer() || !LevelGenerator.Instance ||
            !LevelGenerator.Instance.Generated || !LevelGenerator.Instance.LevelParent)
            return;
        if (!drawerPitRecoverySet)
        {
            foreach (var drawer in drawers)
                // The native -50 m catch otherwise sends indestructible props to the truck.
                DrawerPitTeleport(drawer.Physical.GetComponent<PhysGrabObjectImpactDetector>()) = false;
            drawerPitRecoverySet = true;
        }
        if (drawerHomesAssigned || Time.fixedTime < nextDrawerHomeSearch)
            return;
        if (InspectionMode.Active)
        {
            drawerHomesAssigned = true;
            return;
        }

        nextDrawerHomeSearch = Time.fixedTime + 0.9f;
        drawerHomeSearches++;
        RefreshDrawerWorld(LevelGenerator.Instance);
        var pending = drawers.Where(drawer => drawer.HomeModule is null && drawer.Frame && drawer.Body &&
            drawer.Slot is null && !DrawerHolder(drawer) &&
            (drawer.Body.position - machinery.TransformPoint(drawer.Home.position)).sqrMagnitude < 0.10f).ToList();
        if (drawerHomeRooms.Length != 0 && pending.Count != 0 && TryDrawerMapEntrance(out var entrance))
        {
            Physics.SyncTransforms();
            var random = new System.Random();
            var path = new NavMeshPath();
            var occupied = drawers.Where(drawer => drawer.HomeModule is not null)
                .Select(drawer => machinery.TransformPoint(drawer.Home.position)).ToList();
            var occupiedRooms = drawers.Select(drawer => drawer.HomeModule).OfType<Module>().ToHashSet();
            var candidates = drawerHomeRooms.OrderBy(room => room.type is not (Module.Type.Normal or Module.Type.DeadEnd))
                .ThenBy(room => occupiedRooms.Contains(room)).ThenBy(_ => random.Next());
            for (var pass = 0; pass < drawers.Count && pending.Count != 0; pass++)
            {
                var remaining = pending.Count;
                foreach (var room in candidates)
                {
                    if (pending.Count == 0)
                        break;
                    if (!TryFindDrawerHome(room, entrance, occupied, path, random, out var home))
                        continue;
                    var drawer = pending[0];
                    pending.RemoveAt(0);
                    drawer.Home = new Pose(machinery.InverseTransformPoint(home.position), Quaternion.Inverse(machinery.rotation) * home.rotation);
                    drawer.HomeModule = room;
                    MoveDrawerHome(drawer, home.position, home.rotation);
                    occupied.Add(home.position);
                    occupiedRooms.Add(room);
                }
                if (pending.Count == remaining)
                    break;
            }
        }

        drawerHomesAssigned = pending.Count == 0 || drawerHomeSearches >= DrawerHomeAttempts;
        if (drawerHomesAssigned && Plugin.Settings.Debug)
            Plugin.Log.LogInfo($"Conveyor scattered {drawers.Count(drawer => drawer.HomeModule is not null)}/{drawers.Count} drawer homes on reachable mission floors.");
    }

    private void RefreshDrawerWorld(LevelGenerator mission)
    {
        if (drawerMissionBounds is not null || !mission.LevelParent)
            return;
        var level = mission.LevelParent;
        var modules = level.GetComponentsInChildren<Module>();
        if (modules.Length == 0)
            return;
        var bounds = new Bounds(transform.position, Vector3.zero);
        foreach (var room in modules)
            bounds.Encapsulate(room.transform.position);
        bounds.Expand(new Vector3(84f, 0f, 84f));
        drawerMissionBounds = bounds;
        var nav = NavMesh.CalculateTriangulation().vertices;
        if (nav.Length > 0)
            drawerFallLimit = Mathf.Min(transform.position.y, nav.Min(vertex => vertex.y)) - 17f;
        drawerHomeRooms = modules.Where(room => room.type is not (Module.Type.StartRoom or Module.Type.Extraction) &&
            !room.GetComponent<LiftRoom>() && !room.GetComponentInChildren<StartRoom>() &&
            !room.GetComponentInChildren<ExtractionPoint>() &&
            !room.GetComponentsInChildren<RoomVolume>().Any(volume => DrawerTruckRoom(volume) || DrawerExtractionRoom(volume))).ToArray();
        drawerProtectedExtractions = level.GetComponentsInChildren<ExtractionPoint>().Select(point => point.transform.position).ToArray();
        drawerProtectedValuables = level.GetComponentsInChildren<ValuableVolume>(true).Select(marker =>
        {
            ValuableMarkerBounds(marker, out var center, out var extents);
            var axis = Quaternion.Inverse(marker.transform.rotation);
            var world = new Vector3(Extent(axis * Vector3.right, extents), Extent(axis * Vector3.up, extents),
                Extent(axis * Vector3.forward, extents));
            return new Bounds(center, 2f * world);
        }).ToArray();
    }

    private Module? FindDrawerHomeModule(Vector3 position) =>
        drawerHomeRooms.OrderBy(room => (room.transform.position - position).sqrMagnitude).FirstOrDefault(room =>
        {
            var offset = position - room.transform.position;
            return Mathf.Abs(offset.x) <= RoomWidth * 0.5f && Mathf.Abs(offset.z) <= RoomWidth * 0.5f;
        });

    private bool TryDrawerMapEntrance(out Vector3 entrance)
    {
        var edge = -RoomWidth * 0.5f;
        for (var step = 0; step < 4; step++)
        {
            var sample = transform.TransformPoint(new Vector3(0f, 0.10f, edge - 1.1f - step * 0.85f));
            if (!NavMesh.SamplePosition(sample, out var nav, 1.25f, NavMesh.AllAreas))
                continue;
            entrance = nav.position;
            return true;
        }
        entrance = default;
        return false;
    }

    private bool TryFindDrawerHome(Module room, Vector3 entrance, List<Vector3> occupied, NavMeshPath path,
        System.Random random, out Pose home)
    {
        var center = room.transform.position;
        var span = RoomWidth * 0.5f - 1.8f;
        for (var attempt = 0; attempt < 32; attempt++)
        {
            var guess = center + new Vector3((float)(random.NextDouble() * 2d - 1d) * span, 0.10f,
                (float)(random.NextDouble() * 2d - 1d) * span);
            if (!NavMesh.SamplePosition(guess, out var nav, 1.25f, NavMesh.AllAreas) ||
                Mathf.Abs(nav.position.x - center.x) > span || Mathf.Abs(nav.position.z - center.z) > span)
                continue;

            var facing = Quaternion.Euler(0f, 90f * random.Next(4), 0f);
            if (TryValidateDrawerHome(nav.position, facing, entrance, occupied, path, out home))
                return true;
        }
        home = default;
        return false;
    }

    private bool TryValidateDrawerHome(Vector3 nav, Quaternion rotation, Vector3 entrance, List<Vector3> occupied,
        NavMeshPath path, out Pose home)
    {
        home = default;
        var cabinet = machinery.InverseTransformPoint(nav);
        if (Mathf.Max(Mathf.Abs(cabinet.x), Mathf.Abs(cabinet.z)) < RoomWidth * 0.5f + 0.7f ||
            occupied.Any(position => (position - nav).sqrMagnitude < DrawerHomeSpacing * DrawerHomeSpacing) ||
            drawerProtectedExtractions.Any(position => (position - nav).sqrMagnitude < 4.2f * 4.2f) ||
            !NavMesh.FindClosestEdge(nav, out var navEdge, NavMesh.AllAreas) || navEdge.distance < DrawerHomeClearance ||
            !NavMesh.CalculatePath(entrance, nav, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete ||
            !TryDrawerFloor(nav, 0.30f, out var floor))
            return false;
        var position = floor + Vector3.up * 0.025f;
        var footprint = new Bounds(position + Vector3.up * 0.29f, new Vector3(1.62f, 0.76f, 1.62f));
        if (drawerProtectedValuables.Any(footprint.Intersects) || !DrawerHomeClear(position, rotation))
            return false;
        home = new Pose(position, rotation);
        return true;
    }

    private bool TryDrawerRecoveryHome(Drawer drawer, Vector3 home, Quaternion rotation, out Pose alternate)
    {
        alternate = default;
        if (InspectionMode.Active || !TryDrawerMapEntrance(out var entrance))
            return false;
        var occupied = drawers.Where(other => other != drawer).Select(other => machinery.TransformPoint(other.Home.position)).ToList();
        var path = new NavMeshPath();
        if (drawer.HomeModule)
        {
            for (var i = 0; i < 8; i++)
            {
                var offset = Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward * 1.45f;
                if (NavMesh.SamplePosition(home + offset, out var nav, 0.40f, NavMesh.AllAreas) &&
                    TryValidateDrawerHome(nav.position, rotation, entrance, occupied, path, out alternate))
                    return true;
            }
        }
        var random = new System.Random();
        foreach (var room in drawerHomeRooms.OrderBy(room => (room.transform.position - home).sqrMagnitude))
            if (TryFindDrawerHome(room, entrance, occupied, path, random, out alternate))
                return true;
        return false;
    }

    private bool DrawerHomeClear(Vector3 position, Quaternion rotation)
    {
        // Confirm that the entire portable drawer is above the same solid, level floor.
        foreach (var x in new[] { -0.53f, 0.53f })
        foreach (var z in new[] { -0.36f, 0.36f })
            if (!TryDrawerFloor(position + rotation * new Vector3(x, 0f, z), 0.12f, out var floor) ||
                Mathf.Abs(position.y - floor.y) > 0.075f)
                return false;

        var count = Physics.OverlapBoxNonAlloc(position + Vector3.up * 0.29f, new Vector3(0.68f, 0.27f, 0.62f),
            drawerHomeHits, rotation, Physics.AllLayers, QueryTriggerInteraction.Collide);
        if (count == drawerHomeHits.Length)
            return false;
        for (var i = 0; i < count; i++)
        {
            var hit = drawerHomeHits[i];
            if (!hit.isTrigger || hit.GetComponentInParent<HurtCollider>() || hit.GetComponentInParent<TrapColliderScript>())
                return false;
            if (hit.GetComponentInParent<RoomVolume>() is { } volume && volume &&
                (DrawerTruckRoom(volume) || DrawerExtractionRoom(volume)))
                return false;
        }
        return true;
    }

    private static bool TryDrawerFloor(Vector3 sample, float distance, out Vector3 floor)
    {
        if (Physics.Raycast(sample + Vector3.up * distance, Vector3.down, out var hit,
                distance * 2f, Physics.AllLayers, QueryTriggerInteraction.Ignore) &&
            hit.normal.y >= 0.97f && !hit.rigidbody && !hit.collider.GetComponentInParent<BreakableFloor>())
        {
            floor = hit.point;
            return true;
        }
        floor = default;
        return false;
    }

    private bool RecoverLostDrawer(Drawer drawer, PhysGrabber? holder)
    {
        var position = drawer.Body.position;
        var finite = float.IsFinite(position.x) && float.IsFinite(position.y) && float.IsFinite(position.z);
        var belowMap = position.y < (drawerFallLimit ?? machinery.position.y - 22f);
        var outsideMap = drawerMissionBounds is { } bounds &&
            (position.x < bounds.min.x || position.x > bounds.max.x || position.z < bounds.min.z || position.z > bounds.max.z);
        if (finite && !belowMap && (!outsideMap || holder))
            return false;

        if (Time.fixedTime >= drawer.RecoverAfter)
        {
            drawer.RecoverAfter = Time.fixedTime + 0.45f;
            var home = machinery.TransformPoint(drawer.Home.position);
            var rotation = machinery.rotation * drawer.Home.rotation;
            if (DrawerHomeClear(home, rotation))
                ReturnLostDrawer(drawer, holder, home, rotation);
            else if (TryDrawerRecoveryHome(drawer, home, rotation, out var alternate))
                ReturnLostDrawer(drawer, holder, alternate.position, alternate.rotation);
            else
            {
                var stand = machinery.TransformPoint(drawer.CabinetHome);
                if (drawer.HomeModule && DrawerHomeClear(stand, machinery.rotation))
                    ReturnLostDrawer(drawer, holder, stand, machinery.rotation);
            }
        }
        return true;
    }

    private static void ReturnLostDrawer(Drawer drawer, PhysGrabber? holder, Vector3 position, Quaternion rotation)
    {
        var players = drawer.Physical.playerGrabbing.Where(grabber =>
            grabber && grabber.grabbed && grabber.grabbedObjectTransform == drawer.Frame).ToList();
        if (holder && !players.Contains(holder!))
            players.Add(holder!);
        var view = SemiFunc.IsMultiplayer() ? DrawerIdentity(drawer.Physical) : -1;
        if (players.Count > 0 && view != 0)
        {
            foreach (var grabber in players)
                grabber.OverrideGrabRelease(view, 0.25f);
            drawer.Physical.OverrideGrabForceZero();
            drawer.Physical.OverrideGrabDisable(0.25f);
        }
        MoveDrawerHome(drawer, position, rotation);
    }

    private static void MoveDrawerHome(Drawer drawer, Vector3 position, Quaternion rotation)
    {
        if (!drawer.Body.isKinematic)
        {
            drawer.Body.linearVelocity = Vector3.zero;
            drawer.Body.angularVelocity = Vector3.zero;
        }
        drawer.Physical.Teleport(position, rotation);
        drawer.LastReleased = null;
        drawer.BeamHolder = null;
    }
}
