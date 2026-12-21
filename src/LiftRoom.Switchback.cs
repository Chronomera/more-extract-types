using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const float DrawerWidth = 1.20f;
    private const float DrawerDepth = 0.78f;
    private const float DrawerSlotY = 0.76f;
    private const float DrawerSlotZ = -1.47f;
    private const float DrawerPullDistance = 0.16f;
    private readonly List<Drawer> drawers = new();
    private readonly List<DrawerSlot> drawerSlots = new();
    private readonly List<ValuableItem> drawerContents = new(3);
    private readonly Collider[] drawerHits = new Collider[48];
    private PhysicsMaterial? drawerSlideMaterial;
    private int activeDrawerSlot = -1;
    private static readonly Vector3[] SwitchbackPath = [
        new(5.52f, 1.45f, -0.30f), new(6.14f, 1.45f, 0.28f), new(6.14f, 1.45f, 0.96f), new(5.52f, 1.45f, 1.57f),
        new(-5.49f, 1.45f, 1.57f), new(-6.09f, 1.45f, 2.17f), new(-6.09f, 1.45f, 3.05f), new(-5.49f, 1.45f, 3.66f),
        new(7.46f, 1.45f, 3.66f)];

    internal int DockedDrawers => drawers.Count(drawer => drawer.Slot is not null);
    internal int TotalDrawers => drawers.Count;
    internal string? DrawerRejection { get; private set; }
    internal int SeatedDrawerMask => drawerSlots.Select((slot, index) => slot.Drawer is null ? 0 : 1 << index).Sum();
    internal int ReadyDrawerMask { get; private set; }
    internal int CompletedDrawerMask { get; private set; }
    internal int ProcessedDrawerMask { get; private set; }

    private void BuildSwitchback(Material dark, Material paint, Material lens, bool shared)
    {
        var steel = Material(new Color32(115, 69, 51, 255));
        var enamel = Material(new Color32(51, 65, 117, 255));
        var grip = Material(new Color32(166, 123, 66, 255));
        var green = Material(new Color32(77, 167, 105, 255), true);
        var slides = drawerSlideMaterial = new PhysicsMaterial("Drawer slides")
        {
            staticFriction = 0.13f,
            dynamicFriction = 0.08f,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };
        Vector3[] path = [new(-5.25f, 1.45f, -0.30f), .. SwitchbackPath];
        BuildBeltSkin(path, 0.455f, -0.12f, -0.30f, steel, "Continuous belt chassis");
        BuildBeltSkin(path, 0.415f, 0f, -0.13f, enamel, "Continuous conveyor surface");
        for (var index = 1; index < path.Length; index++)
        {
            var prior = path[index - 1];
            var next = path[index];
            var segment = Node(machinery, "Switchback belt section", (prior + next) * 0.5f - Vector3.up * 0.12f);
            var span = next - prior;
            segment.localRotation = Quaternion.LookRotation(span, Vector3.up);
            Box(segment, "Belt chassis", new(0, -0.09f, 0), new(0.91f, 0.18f, span.magnitude + 0.10f), steel)
                .GetComponent<Renderer>().enabled = false;
            var slats = Mathf.Max(1, Mathf.FloorToInt(span.magnitude / 0.18f));
            for (var i = 0; i < slats; i++)
            {
                var z = ((i + 0.5f) / slats - 0.5f) * span.magnitude;
                if ((index > 1 && z < 0.30f - span.magnitude * 0.5f) ||
                    (index < path.Length - 1 && z > span.magnitude * 0.5f - 0.30f))
                    continue;
                Box(segment, "Belt slat seam", new(0, 0.121f, z), new(0.81f, 0.01f, 0.019f), dark, false);
            }
            for (var i = 0; i < span.magnitude / 3f; i++)
                Box(segment, "Conveyor support", new(0, -0.66f, i * 3f - span.magnitude * 0.5f + 0.22f), new(0.25f, 1.32f, 0.25f), steel);
        }

        Box(machinery, "Outfeed shroud", new(6.73f, 2.12f, 3.66f), new(1.07f, 0.20f, 1.8f), steel);
        Box(machinery, "Outfeed dark lining", new(7.15f, 1.63f, 3.66f), new(0.085f, 1.03f, 1.81f), dark);
        var shelves = new Vector3[] { new(-5.15f, 0.42f, -3.55f), new(-3.85f, 0.42f, -5.45f),
            new(3.85f, 0.42f, -5.45f), new(5.15f, 0.42f, -3.55f) };
        for (var i = 0; i < shelves.Length; i++)
        {
            var x = (i - 1.5f) * 2.06f;
            var seat = new Vector3(x, DrawerSlotY, DrawerSlotZ);
            Box(machinery, "Drawer socket shelf", seat - new Vector3(0, 0.04f, 0.03f), new(1.31f, 0.08f, 0.96f), steel)
                .GetComponent<BoxCollider>().sharedMaterial = slides;
            Box(machinery, "Drawer socket backstop", seat + new Vector3(0, 0.33f, 0.53f), new(1.40f, 0.66f, 0.10f), steel);
            foreach (var side in new[] { -1, 1 })
            {
                Box(machinery, "Drawer socket side", seat + new Vector3(side * 0.75f, 0.32f, 0.02f), new(0.09f, 0.65f, 0.96f), grip)
                    .GetComponent<BoxCollider>().sharedMaterial = slides;
                Box(machinery, "Drawer slide rail", seat + new Vector3(side * 0.57f, 0.01f, 0.03f), new(0.06f, 0.08f, 0.86f), paint, false);
            }
            var indicator = Box(machinery, "Drawer seat indicator", seat + new Vector3(0, -0.15f, -0.50f), new(0.19f, 0.07f, 0.045f), lens, false);
            var controls = BuildDrawerControls(seat, steel, dark, grip, lens, green);
            ExtractionButton.Add(controls.Button, i);
            drawerSlots.Add(new DrawerSlot(seat, indicator.GetComponent<Renderer>(), lens, green, controls));
            Box(machinery, "Loading-side drawer stand", shelves[i] - new Vector3(0, shelves[i].y * 0.5f, 0),
                new(1.52f, shelves[i].y, 1.05f), steel);
            var drawer = Node(machinery, "Removable freight drawer", shelves[i]);
            drawer.gameObject.SetActive(false);
            var body = drawer.gameObject.AddComponent<Rigidbody>();
            body.mass = 0.8f;
            GrabbablePiece(drawer, "Drawer floor", new(0, 0.044f, 0), new(DrawerWidth - 0.16f, 0.080f, DrawerDepth - 0.06f), steel);
            GrabbablePiece(drawer, "Drawer face", new(0, 0.20f, -DrawerDepth * 0.5f), new(DrawerWidth, 0.40f, 0.07f), grip);
            GrabbablePiece(drawer, "Drawer back", new(0, 0.20f, DrawerDepth * 0.5f), new(DrawerWidth, 0.40f, 0.07f), steel);
            foreach (var side in new[] { -1, 1 })
                GrabbablePiece(drawer, "Drawer runner", new(side * (DrawerWidth / 2f - 0.045f), 0.19f, 0), new(0.09f, 0.38f, DrawerDepth - 0.06f), steel);
            GrabbablePiece(drawer, "Drawer pull", new(0, 0.23f, -0.46f), new(0.43f, 0.095f, 0.13f), paint);
            SafeLoadArea(drawer, new Vector3(DrawerWidth - 0.08f, 0.77f, DrawerDepth - 0.06f), 0.08f);
            var physical = AddGrabbable(drawer, shared);
            drawers.Add(new Drawer(drawer, body, physical, shelves[i]));
            drawer.gameObject.SetActive(true);
        }
        Lamp(new(-1.6f, 3.9f, 0.8f), new Color(0.66f, 0.81f, 1f), 10f, machinery).intensity = 1.75f;
        foreach (var side in new[] { -1, 1 })
            Lamp(new(side * 4.25f, 2.85f, -4.47f), new Color(0.90f, 0.83f, 0.68f), 5.2f, machinery).intensity = 1.1f;
    }

    private void BuildBeltSkin(Vector3[] path, float halfWidth, float top, float bottom, Material material, string name)
    {
        var corners = new Vector3[path.Length * 4];
        for (var i = 0; i < path.Length; i++)
        {
            var previous = path[Math.Max(0, i - 1)];
            var next = path[Math.Min(path.Length - 1, i + 1)];
            var from = i == 0 ? (next - path[i]).normalized : (path[i] - previous).normalized;
            var to = i == path.Length - 1 ? from : (next - path[i]).normalized;
            var right = Vector3.Cross(Vector3.up, from);
            var mitre = (right + Vector3.Cross(Vector3.up, to)).normalized;
            var offset = mitre * (halfWidth / Mathf.Max(0.55f, Vector3.Dot(mitre, right)));
            corners[i * 4] = path[i] + Vector3.up * top - offset;
            corners[i * 4 + 1] = path[i] + Vector3.up * top + offset;
            corners[i * 4 + 2] = path[i] + Vector3.up * bottom - offset;
            corners[i * 4 + 3] = path[i] + Vector3.up * bottom + offset;
        }
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (var i = 0; i < path.Length - 1; i++)
        {
            var a = i * 4;
            var b = (i + 1) * 4;
            Face(a, b, b + 1, a + 1);
            Face(a + 2, a + 3, b + 3, b + 2);
            Face(a, a + 2, b + 2, b);
            Face(a + 1, b + 1, b + 3, a + 3);
        }
        var last = corners.Length - 4;
        Face(0, 1, 3, 2);
        Face(last, last + 2, last + 3, last + 1);
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        machineryMeshes.Add(mesh);
        MeshPart(machinery, name, Vector3.zero, mesh, material);

        void Face(int a, int b, int c, int d)
        {
            var start = vertices.Count;
            vertices.AddRange([corners[a], corners[b], corners[c], corners[d]]);
            triangles.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);
        }
    }

    internal void UpdateDrawers()
    {
        DrawerRejection = null;
        InitializeDrawerRecipes();
        foreach (var drawer in drawers)
        {
            if (!drawer.Physical || !drawer.Body || !drawer.Frame.gameObject.activeSelf)
                continue;
            var holder = DrawerHolder(drawer);
            if (drawer.Slot is { } seated)
            {
                UpdateSeatedDrawer(drawer, seated, holder);
                continue;
            }

            var at = machinery.InverseTransformPoint(drawer.Body.position);
            if (Mathf.Abs(at.x) > 20f || Mathf.Abs(at.z) > 20f || at.y < -5f)
            {
                drawer.Physical.Teleport(machinery.TransformPoint(drawer.Home), machinery.rotation);
                drawer.LastReleased = null;
                continue;
            }
            if (drawer.LastReleased is { } released)
            {
                var separation = at - released.Position;
                if (separation.z > -0.45f && Mathf.Abs(separation.x) < 0.68f && Mathf.Abs(separation.y) < 0.48f)
                    continue;
                drawer.LastReleased = null;
            }

            var aim = holder ? DrawerGrabTarget(drawer, holder!) : at;
            for (var slotIndex = 0; slotIndex < drawerSlots.Count; slotIndex++)
            {
                var slot = drawerSlots[slotIndex];
                var delta = at - slot.Position;
                var target = aim - slot.Position;
                if ((AvailableDrawerMask & ~CompletedDrawerMask & (1 << slotIndex)) == 0 || slot.Drawer is not null ||
                    Mathf.Abs(delta.x) > 0.29f || delta.y is < -0.20f or > 0.36f ||
                    delta.z is < -0.62f or > 0.15f || Mathf.Abs(target.x) > 0.34f || Mathf.Abs(target.y) > 0.39f ||
                    target.z < -0.24f || target.z < delta.z - 0.10f ||
                    Vector3.Dot(drawer.Body.rotation * Vector3.up, machinery.up) < 0.82f ||
                    Vector3.Dot(drawer.Body.rotation * Vector3.forward, machinery.forward) < 0.78f)
                    continue;
                if (ReadDrawerContents(drawer) is { } rejection)
                {
                    DrawerRejection ??= rejection;
                    break;
                }
                SeatDrawer(drawer, slot, holder);
                break;
            }
        }
        RefreshDrawerReadiness();
    }

    private void SeatDrawer(Drawer drawer, DrawerSlot slot, PhysGrabber? holder)
    {
        var from = new Pose(drawer.Body.position, drawer.Body.rotation);
        var to = new Pose(machinery.TransformPoint(slot.Position), machinery.rotation);
        var turn = to.rotation * Quaternion.Inverse(from.rotation);
        foreach (var item in drawerContents)
        {
            var body = item.Physical.rb;
            item.Physical.Teleport(to.position + turn * (body.position - from.position), turn * body.rotation);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        if (!drawer.Body.isKinematic)
        {
            drawer.Body.linearVelocity = Vector3.zero;
            drawer.Body.angularVelocity = Vector3.zero;
        }
        // Freeze the seat without disabling native grab input. The beam can pull the drawer free.
        drawer.FreeConstraints = drawer.Body.constraints;
        drawer.Body.constraints = RigidbodyConstraints.FreezeAll;
        drawer.Physical.Teleport(to.position, to.rotation);
        drawer.Slot = slot;
        drawer.PullHolder = holder;
        drawer.PullBaseline = holder ? Mathf.Min(slot.Position.z, DrawerGrabTarget(drawer, holder!).z) : slot.Position.z;
        slot.Drawer = drawer;
        PlayDrawerHandling(slot.Position, seated: true);
    }

    private void UpdateSeatedDrawer(Drawer drawer, DrawerSlot slot, PhysGrabber? holder)
    {
        if (activeDrawerSlot >= 0 && drawerSlots[activeDrawerSlot] == slot)
            return;
        if (!holder)
        {
            drawer.PullHolder = null;
            return;
        }
        if (drawer.PullHolder != holder || DrawerGrabTarget(drawer, holder!).z <= drawer.PullBaseline - DrawerPullDistance)
            UnseatDrawer(drawer, slot);
    }

    internal static void AfterNativeGrab(PhysGrabber __instance, PhysGrabObject __1)
    {
        if (!__1 || !__instance.grabbed || __instance.grabbedObjectTransform != __1.transform)
            return;
        var room = __1.GetComponentInParent<LiftRoom>();
        if (!room)
            return;
        var drawer = room.drawers.Find(value => value.Physical == __1);
        if (drawer?.Slot is { } slot && (room.activeDrawerSlot < 0 || room.drawerSlots[room.activeDrawerSlot] != slot))
            room.UnseatDrawer(drawer, slot);
    }

    private void UnseatDrawer(Drawer drawer, DrawerSlot slot)
    {
        drawer.Body.constraints = drawer.FreeConstraints;
        drawer.Body.WakeUp();
        drawer.Slot = null;
        drawer.LastReleased = slot;
        drawer.PullHolder = null;
        slot.Drawer = null;
        slot.Indicator.sharedMaterial = slot.Open;
        PlayDrawerHandling(slot.Position, seated: false);
    }

    private static PhysGrabber? DrawerHolder(Drawer drawer)
    {
        var local = PhysGrabber.instance;
        return local && local.grabbed && local.grabbedObjectTransform == drawer.Frame
            ? local : drawer.Physical.playerGrabbing.FirstOrDefault(holder => holder && holder != local);
    }

    private Vector3 DrawerGrabTarget(Drawer drawer, PhysGrabber holder) =>
        machinery.InverseTransformPoint(holder.physGrabPointPullerPosition - drawer.Body.rotation * holder.localGrabPosition);

    internal void StartDrawerShipment(int index)
    {
        var slot = drawerSlots[index];
        var drawer = slot.Drawer!;
        activeDrawerSlot = index;
        ReadyDrawerMask = 0;
        DrawerHolder(drawer)?.OverrideGrabRelease(-1, 0.4f);
        drawer.Body.constraints = drawer.FreeConstraints;
        RefreshDrawerControls(SeatedDrawerMask);
    }

    internal void FinishDrawerShipment()
    {
        if (activeDrawerSlot < 0)
            return;
        var slot = drawerSlots[activeDrawerSlot];
        CompletedDrawerMask |= 1 << activeDrawerSlot;
        if (slot.Drawer is { } drawer)
        {
            ProcessedDrawerMask |= 1 << drawers.IndexOf(drawer);
            drawer.Slot = null;
            drawer.Frame.gameObject.SetActive(false);
        }
        slot.Drawer = null;
        activeDrawerSlot = -1;
        RefreshDrawerControls(SeatedDrawerMask);
    }

    internal bool TryReadReadyDrawer(int index, List<ValuableItem> shipment)
    {
        if (activeDrawerSlot >= 0 || !DrawerSocketAvailable(index) || drawerSlots[index].Drawer is not { } drawer ||
            ReadDrawerContents(drawer) is not null || !MatchesDrawerRecipe(index))
            return false;
        shipment.AddRange(drawerContents);
        return true;
    }

    private string? ReadDrawerContents(Drawer drawer)
    {
        drawerContents.Clear();
        var center = drawer.Frame.TransformPoint(new Vector3(0, 0.31f, 0));
        var count = Physics.OverlapBoxNonAlloc(center, new Vector3(0.51f, 0.26f, 0.31f), drawerHits, drawer.Frame.rotation,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        if (count == drawerHits.Length)
            return "CLEAR EXCESS ITEMS";
        for (var i = 0; i < count; i++)
        {
            var physical = drawerHits[i].GetComponentInParent<PhysGrabObject>();
            if (!physical || physical == drawer.Physical || drawerContents.Any(item => item.Physical == physical))
                continue;
            if (physical.grabbed || physical.grabbedLocal)
                return "RELEASE THE CARGO";
            if (!ValuableData.TryRead(physical, out var valuable))
                return "LOAD VALUABLES ONLY";
            if (drawerContents.Count >= 2)
                return "MAX 2 ITEMS PER DRAWER";
            foreach (var shape in physical.GetComponentsInChildren<Collider>())
            {
                if (!shape.enabled || shape.isTrigger || shape.attachedRigidbody != physical.rb)
                    continue;
                var bounds = shape.bounds;
                var at = drawer.Frame.InverseTransformPoint(bounds.center);
                if (Mathf.Abs(at.x) + Extent(drawer.Frame.right, bounds.extents) > 0.55f ||
                    Mathf.Abs(at.z) + Extent(drawer.Frame.forward, bounds.extents) > 0.36f ||
                    at.y + Extent(drawer.Frame.up, bounds.extents) > 0.51f)
                    return "ITEM TOO LARGE FOR DRAWER";
            }
            drawerContents.Add(valuable);
        }
        return null;
    }

    private static float Extent(Vector3 axis, Vector3 extents) => Vector3.Dot(new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)), extents);

    private void MoveSwitchback(float progress)
    {
        if (activeDrawerSlot < 0 || drawerSlots[activeDrawerSlot] is not { Drawer: { } drawer } slot || !drawer.Physical)
            return;
        drawer.Physical.OverrideKinematic(0.4f);
        drawer.Physical.OverrideGrabDisable(0.4f);
        drawer.Body.isKinematic = true;
        drawer.Body.detectCollisions = false;
        drawer.Body.position = machinery.TransformPoint(BeltPoint(slot.Position, progress));
    }

    internal Vector3 CargoPosition(Vector3 origin, float progress)
    {
        if (iris.Count != 0)
            return GildedCargoPosition(origin, progress);
        if (drawers.Count == 0)
            return origin + CargoOffset(progress);
        var local = machinery.InverseTransformPoint(origin);
        var slot = drawerSlots.OrderBy(value => Mathf.Abs(value.Position.x - local.x)).First();
        return machinery.TransformPoint(BeltPoint(slot.Position, progress / Travel) + (local - slot.Position));
    }

    private static Vector3 BeltPoint(Vector3 from, float progress)
    {
        var start = new Vector3(from.x, 1.45f, -0.30f);
        var raised = new Vector3(from.x, start.y, from.z);
        if (progress <= 0.065f)
            return Vector3.Lerp(from, raised, progress / 0.065f);
        if (progress <= 0.15f)
            return Vector3.Lerp(raised, start, Mathf.InverseLerp(0.065f, 0.15f, progress));
        var total = 0f;
        var previous = start;
        foreach (var end in SwitchbackPath)
        {
            total += Vector3.Distance(previous, end);
            previous = end;
        }
        var remaining = total * Mathf.InverseLerp(0.15f, 1f, progress);
        previous = start;
        foreach (var end in SwitchbackPath)
        {
            var length = Vector3.Distance(previous, end);
            if (remaining <= length)
                return Vector3.Lerp(previous, end, remaining / length);
            remaining -= length;
            previous = end;
        }
        return SwitchbackPath[^1];
    }

    private sealed class Drawer(Transform frame, Rigidbody body, PhysGrabObject physical, Vector3 home)
    {
        internal Transform Frame { get; } = frame;
        internal Rigidbody Body { get; } = body;
        internal PhysGrabObject Physical { get; } = physical;
        internal Vector3 Home { get; } = home;
        internal DrawerSlot? Slot { get; set; }
        internal DrawerSlot? LastReleased { get; set; }
        internal PhysGrabber? PullHolder { get; set; }
        internal float PullBaseline { get; set; }
        internal RigidbodyConstraints FreeConstraints { get; set; }
    }

    private sealed class DrawerSlot(Vector3 position, Renderer indicator, Material open, Material closed, DrawerControls controls)
    {
        internal Vector3 Position { get; } = position;
        internal Renderer Indicator { get; } = indicator;
        internal Material Open { get; } = open;
        internal Material Closed { get; } = closed;
        internal DrawerControls Controls { get; } = controls;
        internal Drawer? Drawer { get; set; }
    }
}
