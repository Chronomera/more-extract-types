using UnityEngine;
using TMPro;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const float DrawerWidth = 1.20f;
    private const float DrawerDepth = 0.78f;
    private const float DrawerSlotY = 1.48f;
    private const float DrawerSlotZ = 5.72f;
    private const float DrawerPullDistance = 0.16f;
    private const float DrawerDockGrace = 0.40f;
    private const float DockClosureClosed = 0.471f;
    private const float DockClosureOpen = 0.733f;
    private readonly List<Drawer> drawers = new();
    private readonly List<DrawerSlot> drawerSlots = new();
    private readonly List<ValuableItem> drawerContents = new(3);
    private readonly Collider[] drawerHits = new Collider[48];
    private PhysicsMaterial? drawerSlideMaterial;
    private int activeDrawerSlot = -1;
    private Transform? conveyorShutter;
    private Transform? conveyorRoller;
    private float conveyorOpening;
    private readonly Collider[] conveyorClearance = new Collider[16];
    internal int DockedDrawers => drawers.Count(drawer => drawer.Slot is not null);
    internal int TotalDrawers => drawers.Count;
    internal string? DrawerRejection { get; private set; }
    internal int SeatedDrawerMask => drawerSlots.Select((slot, index) => slot.Drawer is null ? 0 : 1 << index).Sum();
    internal int ReadyDrawerMask { get; private set; }
    internal int CompletedDrawerMask { get; private set; }
    internal Transform ConveyorRecovery { get; private set; } = null!;
    internal Transform ConveyorThroat { get; private set; } = null!;

    private void BuildConveyorRecovery(Material steel, Material grip)
    {
        ConveyorRecovery = Node(machinery, "Conveyor head intake", new(0, 0.13f, 2.04f));
        Box(ConveyorRecovery, "Head recovery tray", new(0, -0.06f, 0), new(1.40f, 0.12f, 1.07f), steel);
        foreach (var side in new[] { -1, 1 })
            Box(ConveyorRecovery, "Intake rim", new(side * 0.69f, 0.037f, 0), new(0.055f, 0.075f, 1.09f), grip);
        var label = Node(ConveyorRecovery, "Head recovery label", new(0, 0.013f, -0.40f));
        label.localRotation = Quaternion.Euler(90, 0, 0);
        var text = label.gameObject.AddComponent<TextMeshPro>();
        text.text = "HEAD RECOVERY";
        text.fontSize = 1.76f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color32(245, 210, 128, 255);
        text.rectTransform.sizeDelta = new Vector2(1.30f, 0.21f);
    }

    internal void SetConveyorOutlet(bool run, float delta)
    {
        if (!conveyorShutter || !conveyorRoller)
            return;
        if (!run && conveyorOpening > 0f)
        {
            var count = Physics.OverlapBoxNonAlloc(ConveyorThroat.TransformPoint(new Vector3(0, 0.42f, 0)),
                new Vector3(0.18f, 0.47f, 0.61f), conveyorClearance, ConveyorThroat.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (count == conveyorClearance.Length)
                return;
            for (var i = 0; i < count; i++)
            {
                var collider = conveyorClearance[i];
                if (collider && !collider.transform.IsChildOf(transform) &&
                    (collider.attachedRigidbody || collider.GetComponentInParent<PlayerAvatar>()))
                    return;
            }
        }
        conveyorOpening = Mathf.MoveTowards(conveyorOpening, run ? 1f : 0f, delta * (run ? 2.9f : 1.8f));
        conveyorShutter.localPosition = Vector3.up * (0.61f * conveyorOpening);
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
                SeatDrawer(drawer, slot, MatchesDrawerRecipe(slotIndex));
                break;
            }
        }
        RefreshDrawerReadiness();
    }

    private void SeatDrawer(Drawer drawer, DrawerSlot slot, bool readyOnDock)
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
        drawer.DockSettlesAt = Time.fixedTime + DrawerDockGrace;
        drawer.ReadyOnDock = readyOnDock;
        drawer.PullHolder = null;
        slot.Drawer = drawer;
        SetDockClosure(slot, true);
        PlayDrawerHandling(slot.Position, seated: true);
    }

    private void UpdateSeatedDrawer(Drawer drawer, DrawerSlot slot, PhysGrabber? holder)
    {
        if (drawer.IsSettling || (activeDrawerSlot >= 0 && drawerSlots[activeDrawerSlot] == slot))
            return;
        if (!holder)
        {
            drawer.PullHolder = null;
            return;
        }
        var target = DrawerGrabTarget(drawer, holder!).z;
        if (drawer.PullHolder != holder)
        {
            // Teleporting the drawer can leave the beam behind its new seat. Measure a fresh pull after settling.
            drawer.PullHolder = holder;
            drawer.PullBaseline = Mathf.Min(slot.Position.z, target);
            return;
        }
        if (target <= drawer.PullBaseline - DrawerPullDistance)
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
        if (drawer?.Slot is { } slot && !drawer.IsSettling &&
            (room.activeDrawerSlot < 0 || room.drawerSlots[room.activeDrawerSlot] != slot))
            room.UnseatDrawer(drawer, slot);
    }

    private void UnseatDrawer(Drawer drawer, DrawerSlot slot)
    {
        SetDockClosure(slot, false);
        drawer.Body.constraints = drawer.FreeConstraints;
        drawer.Body.WakeUp();
        drawer.Slot = null;
        drawer.LastReleased = slot;
        drawer.PullHolder = null;
        slot.Drawer = null;
        slot.Indicator.sharedMaterial = slot.Open;
        PlayDrawerHandling(slot.Position, seated: false);
    }

    private static void SetDockClosure(DrawerSlot slot, bool seated)
    {
        var at = slot.Closure.transform.localPosition;
        at.y = slot.Position.y + (seated ? DockClosureClosed : DockClosureOpen);
        slot.Closure.transform.localPosition = at;
        slot.Closure.enabled = seated;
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
        RefreshDrawerControls(SeatedDrawerMask);
    }

    internal void FinishDrawerShipment()
    {
        if (activeDrawerSlot < 0)
            return;
        CompletedDrawerMask |= 1 << activeDrawerSlot;
        activeDrawerSlot = -1;
        MoveCabinet(1f);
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

    private sealed class Drawer(Transform frame, Rigidbody body, PhysGrabObject physical, Vector3 home, Transform[] hinges)
    {
        internal Transform Frame { get; } = frame;
        internal Rigidbody Body { get; } = body;
        internal PhysGrabObject Physical { get; } = physical;
        internal Vector3 Home { get; } = home;
        internal Transform[] Hinges { get; } = hinges;
        internal DrawerSlot? Slot { get; set; }
        internal DrawerSlot? LastReleased { get; set; }
        internal float DockSettlesAt { get; set; }
        internal bool IsSettling => Time.fixedTime < DockSettlesAt;
        internal bool ReadyOnDock { get; set; }
        internal PhysGrabber? PullHolder { get; set; }
        internal float PullBaseline { get; set; }
        internal RigidbodyConstraints FreeConstraints { get; set; }
    }

    private sealed class DrawerSlot(Vector3 position, Renderer indicator, Material open, Material closed, DrawerControls controls,
        BoxCollider closure, BoxCollider shelf)
    {
        internal Vector3 Position { get; } = position;
        internal Renderer Indicator { get; } = indicator;
        internal Material Open { get; } = open;
        internal Material Closed { get; } = closed;
        internal DrawerControls Controls { get; } = controls;
        internal BoxCollider Closure { get; } = closure;
        internal BoxCollider Shelf { get; } = shelf;
        internal Drawer? Drawer { get; set; }
    }
}
