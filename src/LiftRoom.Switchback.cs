using Photon.Pun;
using UnityEngine;
using UnityEngine.Events;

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
    private bool drawersLocked;
    private static readonly Vector3[] SwitchbackPath = [
        new(5.52f, 1.45f, -0.30f), new(6.14f, 1.45f, 0.28f), new(6.14f, 1.45f, 0.96f), new(5.52f, 1.45f, 1.57f),
        new(-5.49f, 1.45f, 1.57f), new(-6.09f, 1.45f, 2.17f), new(-6.09f, 1.45f, 3.05f), new(-5.49f, 1.45f, 3.66f),
        new(7.46f, 1.45f, 3.66f)];

    internal int DockedDrawers => drawers.Count(drawer => drawer.Slot is not null);
    internal int TotalDrawers => drawers.Count;
    internal string? DrawerRejection { get; private set; }

    private void BuildSwitchback(Material dark, Material paint, Material lens)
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
        var prior = new Vector3(-5.25f, 1.45f, -0.30f);
        foreach (var next in SwitchbackPath)
        {
            var segment = Node(machinery, "Switchback belt section", (prior + next) * 0.5f - Vector3.up * 0.12f);
            var span = next - prior;
            segment.localRotation = Quaternion.LookRotation(span, Vector3.up);
            Box(segment, "Belt chassis", new(0, -0.09f, 0), new(0.91f, 0.18f, span.magnitude + 0.10f), steel);
            Box(segment, "Conveyor surface", new(0, 0.06f, 0), new(0.83f, 0.12f, span.magnitude + 0.10f), enamel, false);
            var slats = Mathf.Max(1, Mathf.FloorToInt(span.magnitude / 0.18f));
            for (var i = 0; i < slats; i++)
            {
                var z = ((i + 0.5f) / slats - 0.5f) * span.magnitude;
                Box(segment, "Belt slat seam", new(0, 0.121f, z), new(0.81f, 0.01f, 0.019f), dark, false);
            }
            for (var i = 0; i < span.magnitude / 3f; i++)
                Box(segment, "Conveyor support", new(0, -0.66f, i * 3f - span.magnitude * 0.5f + 0.22f), new(0.25f, 1.32f, 0.25f), steel);
            prior = next;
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
            drawerSlots.Add(new DrawerSlot(seat, indicator.GetComponent<Renderer>(), lens, green));
            Box(machinery, "Loading-side drawer stand", shelves[i] - new Vector3(0, shelves[i].y * 0.5f, 0),
                new(1.52f, shelves[i].y, 1.05f), steel);
            var drawer = Node(machinery, "Removable freight drawer", shelves[i]);
            drawer.gameObject.SetActive(false);
            var body = drawer.gameObject.AddComponent<Rigidbody>();
            body.mass = 0.8f;
            drawer.gameObject.AddComponent<PhotonView>();
            drawer.gameObject.AddComponent<PhotonTransformView>();
            DrawerPiece(drawer, "Drawer floor", new(0, 0.042f, 0), new(DrawerWidth, 0.084f, DrawerDepth), steel);
            DrawerPiece(drawer, "Drawer face", new(0, 0.20f, -DrawerDepth * 0.5f), new(DrawerWidth, 0.40f, 0.07f), grip);
            DrawerPiece(drawer, "Drawer back", new(0, 0.20f, DrawerDepth * 0.5f), new(DrawerWidth, 0.40f, 0.07f), steel);
            foreach (var side in new[] { -1, 1 })
                DrawerPiece(drawer, "Drawer runner", new(side * (DrawerWidth / 2f - 0.045f), 0.20f, 0), new(0.09f, 0.40f, DrawerDepth), steel);
            DrawerPiece(drawer, "Drawer pull", new(0, 0.23f, -0.46f), new(0.43f, 0.095f, 0.13f), paint);
            SafeLoadArea(drawer, new Vector3(DrawerWidth - 0.08f, 0.77f, DrawerDepth - 0.06f), 0.08f);

            // The stock grab grid reads the impact detector before attaching the beam.
            var impacts = drawer.gameObject.AddComponent<PhysGrabObjectImpactDetector>();
            impacts.destroyDisable = true;
            impacts.playerHurtDisable = true;
            impacts.particleDisable = true;
            impacts.indestructibleBreakEffects = false;
            // Stock prefabs deserialize these events. A component added at runtime needs its own instances.
            impacts.onAllImpacts = new UnityEvent();
            impacts.onImpactLight = new UnityEvent();
            impacts.onImpactMedium = new UnityEvent();
            impacts.onImpactHeavy = new UnityEvent();
            impacts.onAllBreaks = new UnityEvent();
            impacts.onBreakLight = new UnityEvent();
            impacts.onBreakMedium = new UnityEvent();
            impacts.onBreakHeavy = new UnityEvent();
            impacts.onDestroy = new UnityEvent();
            impacts.onHurtColliderHit = new UnityEvent();
            var physical = drawer.gameObject.AddComponent<PhysGrabObject>();
            drawers.Add(new Drawer(drawer, body, physical, shelves[i]));
            drawer.gameObject.SetActive(true);
        }
        Lamp(new(-1.6f, 3.9f, 0.8f), new Color(0.66f, 0.81f, 1f), 10f, machinery).intensity = 1.75f;
        foreach (var side in new[] { -1, 1 })
            Lamp(new(side * 4.25f, 2.85f, -4.47f), new Color(0.90f, 0.83f, 0.68f), 5.2f, machinery).intensity = 1.1f;
    }

    private static void DrawerPiece(Transform drawer, string name, Vector3 at, Vector3 size, Material material)
    {
        var part = Box(drawer, name, at, size, material);
        part.gameObject.tag = "Phys Grab Object";
        var layer = LayerMask.NameToLayer("PhysGrabObject");
        if (layer >= 0)
            part.gameObject.layer = layer;
        part.gameObject.AddComponent<PhysGrabObjectCollider>();
    }

    internal void UpdateDrawers()
    {
        DrawerRejection = null;
        foreach (var drawer in drawers)
        {
            if (!drawer.Physical || !drawer.Body)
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
            foreach (var slot in drawerSlots)
            {
                var delta = at - slot.Position;
                var target = aim - slot.Position;
                if (slot.Drawer is not null || Mathf.Abs(delta.x) > 0.29f || delta.y is < -0.20f or > 0.36f ||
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
        slot.Indicator.sharedMaterial = slot.Closed;
        effects.PlayOneShot(latch);
    }

    private void UpdateSeatedDrawer(Drawer drawer, DrawerSlot slot, PhysGrabber? holder)
    {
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
        if (!room || room.drawersLocked)
            return;
        var drawer = room.drawers.Find(value => value.Physical == __1);
        if (drawer?.Slot is { } slot)
            UnseatDrawer(drawer, slot);
    }

    private static void UnseatDrawer(Drawer drawer, DrawerSlot slot)
    {
        drawer.Body.constraints = drawer.FreeConstraints;
        drawer.Body.WakeUp();
        drawer.Slot = null;
        drawer.LastReleased = slot;
        drawer.PullHolder = null;
        slot.Drawer = null;
        slot.Indicator.sharedMaterial = slot.Open;
    }

    private static PhysGrabber? DrawerHolder(Drawer drawer)
    {
        var local = PhysGrabber.instance;
        return Holds(local) ? local : drawer.Physical.playerGrabbing.FirstOrDefault(Holds);

        bool Holds(PhysGrabber holder) => holder && holder.grabbed && holder.grabbedObjectTransform == drawer.Frame;
    }

    private Vector3 DrawerGrabTarget(Drawer drawer, PhysGrabber holder) =>
        machinery.InverseTransformPoint(holder.physGrabPointPullerPosition - drawer.Body.rotation * holder.localGrabPosition);

    internal void LockDrawersForExtraction()
    {
        drawersLocked = true;
        foreach (var slot in drawerSlots)
        {
            if (slot.Drawer is not { } drawer || !drawer.Physical)
                continue;
            DrawerHolder(drawer)?.OverrideGrabRelease(-1, 0.4f);
            drawer.Body.constraints = drawer.FreeConstraints;
        }
    }

    internal bool CollectDrawers(List<ValuableItem> shipment)
    {
        foreach (var slot in drawerSlots)
        {
            if (slot.Drawer is not { } drawer)
                return false;
            if (ReadDrawerContents(drawer) is { } rejection)
            {
                DrawerRejection = rejection;
                return false;
            }
            foreach (var item in drawerContents)
                if (!shipment.Contains(item))
                    shipment.Add(item);
        }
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
        foreach (var slot in drawerSlots)
        {
            if (slot.Drawer is not { } drawer || !drawer.Physical)
                continue;
            drawer.Physical.OverrideKinematic(0.4f);
            drawer.Physical.OverrideGrabDisable(0.4f);
            drawer.Body.isKinematic = true;
            drawer.Body.detectCollisions = false;
            drawer.Body.position = machinery.TransformPoint(BeltPoint(slot.Position, progress));
        }
    }

    internal Vector3 CargoPosition(Vector3 origin, float progress)
    {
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

    private sealed class DrawerSlot(Vector3 position, Renderer indicator, Material open, Material closed)
    {
        internal Vector3 Position { get; } = position;
        internal Renderer Indicator { get; } = indicator;
        internal Material Open { get; } = open;
        internal Material Closed { get; } = closed;
        internal Drawer? Drawer { get; set; }
    }
}
