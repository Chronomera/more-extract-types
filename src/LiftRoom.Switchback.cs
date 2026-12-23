using HarmonyLib;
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
    private const float DrawerGuideStart = -1.16f;
    private const float DrawerGuideFull = -0.82f;
    private const float DrawerGuideStrokeTime = 0.13f;
    private const float DrawerLatchDepth = -0.40f;
    private const float DrawerBeamMotion = 0.002f;
    private const float DockClosureClosed = 0.471f;
    private const float DockClosureOpen = 0.733f;
    private static readonly AccessTools.FieldRef<PhysGrabber, int> GrabRevision =
        AccessTools.FieldRefAccess<PhysGrabber, int>("grabRevision");
    private readonly List<Drawer> drawers = new();
    private readonly List<DrawerSlot> drawerSlots = new();
    private readonly List<ValuableItem> drawerContents = new(1);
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
    internal int InFlightDrawerMask { get; private set; }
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
        InitializeDrawerHomes();
        InitializeDrawerRecipes();
        RefreshDrawerRequests();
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

            if (RecoverLostDrawer(drawer, holder))
                continue;
            var at = machinery.InverseTransformPoint(drawer.Body.position);
            if (drawer.LastReleased is { } released)
            {
                var separation = at - released.Position;
                if (separation.z > -0.45f && Mathf.Abs(separation.x) < 0.68f && Mathf.Abs(separation.y) < 0.48f)
                    continue;
                drawer.LastReleased = null;
            }

            var aim = at;
            var beamTravel = Vector3.zero;
            if (holder)
            {
                var beam = DrawerBeamPosition(holder!);
                beamTravel = SampleDrawerBeam(drawer, holder!, beam, out var newGrab);
                var crossTravel = Mathf.Max(Mathf.Abs(beamTravel.x), Mathf.Abs(beamTravel.y));
                if (newGrab || beamTravel.z < -DrawerBeamMotion || crossTravel > Mathf.Max(0.008f, beamTravel.z * 1.2f))
                    drawer.LastInwardGuideStroke = float.NegativeInfinity;
                else if (beamTravel.z > DrawerBeamMotion)
                    drawer.LastInwardGuideStroke = Time.fixedTime;
                aim = beam - machinery.InverseTransformDirection(drawer.Body.rotation * holder!.localGrabPosition);
            }
            else
                drawer.BeamHolder = null;

            var velocity = machinery.InverseTransformDirection(drawer.Body.linearVelocity);
            for (var slotIndex = 0; slotIndex < drawerSlots.Count; slotIndex++)
            {
                var slot = drawerSlots[slotIndex];
                if (!DrawerSocketAvailable(slotIndex) || slot.Drawer is not null)
                    continue;

                var delta = at - slot.Position;
                var target = aim - slot.Position;
                if (Mathf.Abs(delta.x) > 0.44f || delta.y is < -0.32f or > 0.43f ||
                    delta.z is < DrawerGuideStart or > 0.12f || Mathf.Abs(target.x) > 0.43f || Mathf.Abs(target.y) > 0.43f ||
                    beamTravel.z < -DrawerBeamMotion)
                    continue;
                if (LeavingDrawerSlot(target, beamTravel))
                {
                    drawer.LastInwardGuideStroke = float.NegativeInfinity;
                    continue;
                }

                var up = drawer.Body.rotation * Vector3.up;
                var forward = drawer.Body.rotation * Vector3.forward;
                var upright = Vector3.Dot(up, machinery.up);
                var facing = Vector3.Dot(forward, machinery.forward);
                if (Mathf.Abs(delta.x) > 0.20f || delta.y is < -0.14f or > 0.25f ||
                    delta.z < DrawerLatchDepth || Mathf.Abs(target.x) > 0.27f || Mathf.Abs(target.y) > 0.32f ||
                    target.z < -0.23f || target.z < delta.z - 0.06f || upright < 0.91f || facing < 0.93f)
                {
                    // Bridge the gaps between remote beam samples only while the drawer still travels inward.
                    if (holder && Time.fixedTime - drawer.LastInwardGuideStroke <= DrawerGuideStrokeTime &&
                        target.z > delta.z + 0.04f && upright > 0.63f && facing > 0.52f &&
                        (beamTravel.z > DrawerBeamMotion || velocity.z > 0.035f))
                        GuideDrawer(drawer.Body, delta, velocity, up, forward);
                    continue;
                }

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

    private static bool LeavingDrawerSlot(Vector3 target, Vector3 beamTravel) =>
        (Mathf.Abs(target.x) > 0.17f && beamTravel.x * Mathf.Sign(target.x) > DrawerBeamMotion) ||
        (Mathf.Abs(target.y) > 0.20f && beamTravel.y * Mathf.Sign(target.y) > DrawerBeamMotion);

    private void GuideDrawer(Rigidbody body, Vector3 offset, Vector3 velocity, Vector3 up, Vector3 forward)
    {
        if (body.isKinematic)
            return;
        var strength = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DrawerGuideStart, DrawerGuideFull, offset.z));
        var centering = Mathf.Clamp(-offset.x * 20f - velocity.x * 3.2f, -5.2f, 5.2f);
        var straightening = (Vector3.Cross(up, machinery.up) + Vector3.Cross(forward, machinery.forward)) * 24f -
            body.angularVelocity * 3f;
        body.AddForce(machinery.right * (centering * strength), ForceMode.Acceleration);
        body.AddTorque(Vector3.ClampMagnitude(straightening, 13f) * strength, ForceMode.Acceleration);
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
        // A kinematic seat still accepts the native beam but ignores its physical torque.
        drawer.FreeConstraints = drawer.Body.constraints;
        drawer.FreeKinematic = drawer.Body.isKinematic;
        drawer.Body.constraints = RigidbodyConstraints.FreezeAll;
        drawer.Physical.Teleport(to.position, to.rotation);
        drawer.Body.isKinematic = true;
        drawer.Slot = slot;
        drawer.DockSettlesAt = Time.fixedTime + DrawerDockGrace;
        drawer.ReadyOnDock = readyOnDock;
        drawer.BeamHolder = null;
        slot.Drawer = drawer;
        SetDockClosure(slot, true);
        PlayDrawerHandling(slot.Position, seated: true);
    }

    private void UpdateSeatedDrawer(Drawer drawer, DrawerSlot slot, PhysGrabber? holder)
    {
        var seat = machinery.TransformPoint(slot.Position);
        var direction = machinery.rotation;
        if ((drawer.Body.position - seat).sqrMagnitude > 0.000004f || (drawer.Frame.position - seat).sqrMagnitude > 0.000004f ||
            Quaternion.Angle(drawer.Body.rotation, direction) > 0.35f || Quaternion.Angle(drawer.Frame.rotation, direction) > 0.35f)
        {
            // The native teleport updates both physics and Photon interpolation; keep both facing the cabinet.
            drawer.Physical.Teleport(seat, direction);
            drawer.BeamHolder = null;
        }
        if (!holder || drawer.IsSettling || (InFlightDrawerMask & (1 << drawerSlots.IndexOf(slot))) != 0)
        {
            drawer.BeamHolder = null;
            return;
        }

        var beam = DrawerBeamPosition(holder!);
        SampleDrawerBeam(drawer, holder!, beam, out var newGrab);
        var pull = drawer.PullBaseline - beam;
        var sideways = Mathf.Max(0.12f, pull.z);
        if (newGrab || pull.z <= 0f || pull.x * pull.x + pull.y * pull.y > sideways * sideways)
        {
            // Ignore the offset of a newly attached beam or a sideways sweep. Measure only fresh outward travel.
            drawer.PullBaseline = beam;
            return;
        }
        if (pull.z >= DrawerPullDistance)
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
        if (drawer is not null)
            drawer.BeamHolder = null;
    }

    private void UnseatDrawer(Drawer drawer, DrawerSlot slot)
    {
        SetDockClosure(slot, false);
        drawer.Body.constraints = drawer.FreeConstraints;
        drawer.Body.isKinematic = drawer.FreeKinematic;
        drawer.Body.WakeUp();
        drawer.Slot = null;
        drawer.LastReleased = slot;
        drawer.BeamHolder = null;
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
            ? local : drawer.Physical.playerGrabbing.FirstOrDefault(holder =>
                holder && holder != local && holder.grabbed && holder.grabbedObjectTransform == drawer.Frame);
    }

    private Vector3 DrawerBeamPosition(PhysGrabber holder)
    {
        // The local grab initializes the puller Transform before its cached network field is updated.
        var point = holder.isLocal && holder.physGrabPointPuller
            ? holder.physGrabPointPuller.position : holder.physGrabPointPullerPosition;
        return machinery.InverseTransformPoint(point);
    }

    private static Vector3 SampleDrawerBeam(Drawer drawer, PhysGrabber holder, Vector3 point, out bool newGrab)
    {
        var revision = GrabRevision(holder);
        newGrab = drawer.BeamHolder != holder || drawer.BeamRevision != revision;
        var change = newGrab ? Vector3.zero : point - drawer.LastBeamPosition;
        drawer.BeamHolder = holder;
        drawer.BeamRevision = revision;
        drawer.LastBeamPosition = point;
        return change;
    }

    internal void StartDrawerShipment(int index)
    {
        var slot = drawerSlots[index];
        var drawer = slot.Drawer!;
        activeDrawerSlot = index;
        InFlightDrawerMask |= 1 << index;
        ReadyDrawerMask = 0;
        DrawerHolder(drawer)?.OverrideGrabRelease(-1, 0.4f);
        RefreshDrawerControls(SeatedDrawerMask);
    }

    internal void FinishDrawerFeed()
    {
        activeDrawerSlot = -1;
        MoveCabinet(0f);
    }

    internal void FinishDrawerShipment(int index, bool delivered)
    {
        if (delivered)
            CompletedDrawerMask |= 1 << index;
        InFlightDrawerMask &= ~(1 << index);
        RefreshDrawerControls(SeatedDrawerMask);
    }

    internal bool TryReadReadyDrawer(int index, List<ValuableItem> shipment)
    {
        if (!CanFeedDrawer(index) || drawerSlots[index].Drawer is not { } drawer ||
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
            if (physical.GetComponent<InspectionTestBag>() || !ValuableData.TryRead(physical, out var valuable))
                return "LOAD VALUABLES ONLY";
            if (valuable.Dollars == 0)
                return "ITEM HAS NO VALUE";
            if (drawerContents.Count != 0)
                return "ONE ITEM PER DRAWER";
            if (!TryDrawerDimensions(physical.rb, out _))
                return "ITEM TOO LARGE FOR DRAWER";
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
        internal Vector3 CabinetHome { get; } = home;
        internal Pose Home { get; set; } = new(home, Quaternion.identity);
        internal Module? HomeModule { get; set; }
        internal float RecoverAfter { get; set; }
        internal Transform[] Hinges { get; } = hinges;
        internal DrawerSlot? Slot { get; set; }
        internal DrawerSlot? LastReleased { get; set; }
        internal float DockSettlesAt { get; set; }
        internal bool IsSettling => Time.fixedTime < DockSettlesAt;
        internal bool ReadyOnDock { get; set; }
        internal PhysGrabber? BeamHolder { get; set; }
        internal int BeamRevision { get; set; }
        internal Vector3 LastBeamPosition { get; set; }
        internal float LastInwardGuideStroke { get; set; } = float.NegativeInfinity;
        internal Vector3 PullBaseline { get; set; }
        internal RigidbodyConstraints FreeConstraints { get; set; }
        internal bool FreeKinematic { get; set; }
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
