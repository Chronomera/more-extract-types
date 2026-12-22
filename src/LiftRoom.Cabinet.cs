using UnityEngine;
using UnityEngine.Rendering;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const float CabinetFront = 5.14f;
    private const float BeltHeight = 0.33f;
    private const float BeltStart = -4.10f;
    private const float BeltEnd = 7.13f;
    private const float CargoOutletX = BeltEnd + 0.72f;
    private const float RollerRadius = 0.079f;

    private readonly List<Transform> cabinetCleats = new();
    private readonly HashSet<Rigidbody> conveyorBodies = new();
    private readonly List<PhysGrabObject> conveyorArrivals = new();
    private Collider[] conveyorCargoHits = new Collider[32];
    private int remoteDrawerSlot = -1;
    private int remoteDrawer = -1;

    internal int ActiveDrawerSlot => activeDrawerSlot;
    internal IReadOnlyList<PhysGrabObject> ConveyorArrivals => conveyorArrivals;
    internal int ShippingDrawer => activeDrawerSlot >= 0 && drawerSlots[activeDrawerSlot].Drawer is { } drawer
        ? drawers.IndexOf(drawer) : -1;
    internal float DrawerShipmentDuration => ConveyorPacing.ShipmentDuration(
        drawerSlots[Mathf.Max(0, Mathf.Max(activeDrawerSlot, remoteDrawerSlot))].Position.x, CargoOutletX);
    internal float ConveyorDuration(int slot) => ConveyorPacing.ShipmentDuration(drawerSlots[slot].Position.x, CargoOutletX);

    internal bool CanFeedDrawer(int index)
    {
        if (activeDrawerSlot >= 0 || !DrawerSocketAvailable(index) || drawerSlots[index].Drawer is null)
            return false;

        // Include approaching cargo as well as the landing footprint below the drawer.
        var center = machinery.TransformPoint(new Vector3(drawerSlots[index].Position.x - 0.45f, BeltHeight + 0.42f, DrawerSlotZ));
        var count = FindConveyorContacts(center, new Vector3(1.16f, 0.42f, 0.54f));
        for (var i = 0; i < count; i++)
            if (conveyorCargoHits[i].attachedRigidbody && !conveyorCargoHits[i].transform.IsChildOf(transform))
                return false;
        return true;
    }

    internal bool PassedDrawerFloor(int slot, PhysGrabObject item)
    {
        var point = machinery.InverseTransformPoint(item.rb.worldCenterOfMass);
        return Mathf.Abs(point.x - drawerSlots[slot].Position.x) < 0.80f &&
            Mathf.Abs(point.z - DrawerSlotZ) < 0.52f && point.y >= BeltHeight - 0.08f && point.y < DrawerSlotY - 0.10f;
    }

    internal bool TryMeasureBeltProgress(PhysGrabObject item, out float along)
    {
        var point = machinery.InverseTransformPoint(item.rb.worldCenterOfMass);
        along = point.x;
        return point.x >= BeltStart - 0.15f && point.x <= CargoOutletX &&
            point.y >= BeltHeight - 0.15f && point.y <= BeltHeight + 0.76f && Mathf.Abs(point.z - DrawerSlotZ) <= 0.57f;
    }

    internal void AnimateDrawerFeed(float seconds)
    {
        MoveCabinet(activeDrawerSlot < 0 ? 0f : Mathf.Clamp01(seconds / DrawerShipmentDuration));
    }

    private void BuildCabinet(Material dark, Material paint, Material lens, bool shared)
    {
        var steel = Material(new Color32(73, 67, 61, 255));
        var timber = Material(new Color32(98, 57, 38, 255));
        var grip = Material(new Color32(172, 122, 69, 255));
        var green = Material(new Color32(77, 167, 105, 255), true);
        var lamp = Material(new Color32(254, 181, 91, 255), true);
        var glass = CabinetGlass();
        var slides = drawerSlideMaterial = new PhysicsMaterial("Drawer slides")
        {
            staticFriction = 0.13f,
            dynamicFriction = 0.08f,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };

        Box(machinery, "Cabinet backing", new(0f, 1.57f, 6.66f), new(8.46f, 2.93f, 0.22f), dark);
        Box(machinery, "Cabinet crown rail", new(0f, 2.96f, 5.94f), new(8.69f, 0.26f, 1.82f), timber);
        Box(machinery, "Cabinet plinth", new(0f, 0.092f, 5.94f), new(8.63f, 0.184f, 1.80f), timber);
        Box(machinery, "Cabinet window header", new(0f, 1.11f, CabinetFront), new(8.48f, 0.16f, 0.16f), timber);
        Box(machinery, "Cabinet recipe fascia", new(0f, 1.31f, CabinetFront + 0.09f), new(8.48f, 0.29f, 0.18f), steel);
        foreach (var side in new[] { -1, 1 })
        {
            Box(machinery, "Cabinet outer upright", new(side * 4.25f, 1.55f, CabinetFront), new(0.21f, 2.91f, 0.28f), timber);
            Box(machinery, "Cabinet end cheek", new(side * 4.25f, 2.15f, 5.98f), new(0.17f, 1.50f, 1.57f), timber);
        }
        Box(machinery, "Guarded outfeed roof", new(5.57f, 1.00f, DrawerSlotZ), new(2.52f, 0.16f, 1.45f), steel);

        BuildCabinetBelt(steel, dark);
        BuildConveyorOutlet(steel, grip, dark, paint);
        BuildConveyorRecovery(steel, grip);
        Vector3[] shelves = [new(-5.12f, 0.62f, 2.65f), new(-3.62f, 0.62f, 0.35f),
            new(3.62f, 0.62f, 0.35f), new(5.11f, 0.62f, 2.55f)];
        for (var i = 0; i < shelves.Length; i++)
        {
            var x = (i - 1.5f) * 2.06f;
            var seat = new Vector3(x, DrawerSlotY, DrawerSlotZ);
            var position = new Vector3(x, 0.63f, CabinetFront);
            Box(machinery, "Cabinet inspection glass", position, new(1.89f, 0.86f, 0.035f), glass, false);
            foreach (var side in new[] { -1, 1 })
                Box(machinery, "Inspection window glazing bead", position + new Vector3(side * 0.962f, 0f, -0.02f),
                    new(0.075f, 0.91f, 0.092f), grip, false);
            if (i < shelves.Length - 1)
                Box(machinery, "Cabinet mullion", new(x + 1.03f, 1.58f, CabinetFront), new(0.12f, 2.70f, 0.18f), timber);
            Box(machinery, "Inspection lamp", new(x - 0.62f, 0.94f, 5.30f), new(0.26f, 0.052f, 0.12f), lamp, false);
            Lamp(new(x - 0.62f, 0.86f, 5.44f), new Color(1f, 0.73f, 0.44f), 2.45f, machinery).intensity = 1.55f;

            var shelf = Box(machinery, "Drawer socket shelf", seat - new Vector3(0, 0.04f, 0.03f),
                new(1.30f, 0.08f, 0.91f), steel);
            shelf.GetComponent<MeshRenderer>().enabled = false;
            shelf.GetComponent<BoxCollider>().sharedMaterial = slides;
            Box(machinery, "Drawer socket backstop", seat + new Vector3(0, 0.32f, 0.50f), new(1.44f, 0.64f, 0.12f), steel);
            Box(machinery, "Enclosed drawer hood", seat + new Vector3(0, 0.673f, 0.015f), new(1.43f, 0.16f, 1.08f), steel);
            foreach (var side in new[] { -1, 1 })
            {
                Box(machinery, "Drawer socket side", seat + new Vector3(side * 0.69f, 0.31f, 0.02f),
                    new(0.12f, 0.62f, 1.01f), timber).GetComponent<BoxCollider>().sharedMaterial = slides;
                Box(machinery, "Drawer slide rail", seat + new Vector3(side * 0.56f, -0.037f, 0),
                    new(0.10f, 0.075f, 0.95f), paint);
                Box(machinery, "Drawer face gasket", seat + new Vector3(side * 0.630f, 0.28f, -0.47f),
                    new(0.052f, 0.56f, 0.057f), dark, false);
            }
            Box(machinery, "Recessed cupboard panel", new(x, 2.52f, CabinetFront + 0.07f), new(1.92f, 0.50f, 0.19f), timber);
            Box(machinery, "Upper cabinet inset", new(x, 2.52f, CabinetFront - 0.034f), new(1.59f, 0.30f, 0.025f), steel, false);
            var closure = Box(machinery, "Dock closure", seat + new Vector3(0f, DockClosureOpen, -0.467f),
                new(1.265f, 0.246f, 0.082f), steel);
            closure.GetComponent<BoxCollider>().enabled = false;
            var indicator = Box(machinery, "Drawer seat indicator", seat + new Vector3(0, -0.10f, -0.50f),
                new(0.19f, 0.065f, 0.047f), lens, false);
            var controls = BuildDrawerControls(seat, steel, dark, grip, lens, green);
            ExtractionButton.Add(controls.Button, i);
            drawerSlots.Add(new DrawerSlot(seat, indicator.GetComponent<Renderer>(), lens, green, controls,
                closure.GetComponent<BoxCollider>(), shelf.GetComponent<BoxCollider>()));

            var home = shelves[i];
            Box(machinery, "Loading-side drawer stand", home - new Vector3(0, home.y * 0.5f, 0),
                new(1.48f, home.y, 1.00f), timber);
            drawers.Add(BuildCabinetDrawer(home, timber, steel, grip, shared));
        }
        Lamp(new(0f, 3.81f, 3.65f), new Color(1f, 0.88f, 0.68f), 9f, machinery).intensity = 1.55f;
        Lamp(new(0f, 3.54f, -1.7f), new Color(0.74f, 0.80f, 0.96f), 10f, machinery).intensity = 0.95f;
    }

    private Material CabinetGlass()
    {
        var glass = Material(new Color(0.58f, 0.49f, 0.37f, 0.13f));
        glass.SetFloat("_Mode", 3f);
        glass.SetInt("_SrcBlend", (int)BlendMode.One);
        glass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        glass.SetInt("_ZWrite", 0);
        glass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        glass.SetOverrideTag("RenderType", "Transparent");
        glass.renderQueue = (int)RenderQueue.Transparent;
        return glass;
    }

    private Drawer BuildCabinetDrawer(Vector3 home, Material timber, Material steel, Material grip, bool shared)
    {
        var drawer = Node(machinery, "Removable freight drawer", home);
        drawer.gameObject.SetActive(false);
        var body = drawer.gameObject.AddComponent<Rigidbody>();
        body.mass = 0.8f;
        var hinges = new Transform[2];
        foreach (var side in new[] { -1, 1 })
        {
            var hinge = Node(drawer, "Drawer floor hinge", new(side * 0.522f, 0.055f, 0));
            GrabbablePiece(hinge, "Drawer floor trapdoor", new(-side * 0.259f, -0.011f, 0), new(0.515f, 0.080f, 0.72f), timber);
            hinges[(side + 1) / 2] = hinge;
            GrabbablePiece(drawer, "Drawer runner", new(side * 0.552f, 0.157f, 0), new(0.093f, 0.31f, 0.72f), timber);
            Box(drawer, "Iron corner strap", new(side * 0.544f, 0.152f, -0.423f), new(0.081f, 0.30f, 0.021f), steel, false);
        }
        GrabbablePiece(drawer, "Drawer face", new(0, 0.175f, -0.39f), new(DrawerWidth, 0.35f, 0.07f), timber);
        GrabbablePiece(drawer, "Drawer back", new(0, 0.157f, 0.39f), new(DrawerWidth, 0.31f, 0.07f), timber);
        GrabbablePiece(drawer, "Drawer pull", new(0, 0.185f, -0.501f), new(0.41f, 0.069f, 0.051f), grip);
        foreach (var side in new[] { -1, 1 })
            Box(drawer, "Brass pull mount", new(side * 0.179f, 0.19f, -0.458f), new(0.09f, 0.106f, 0.076f), grip, false);
        SafeLoadArea(drawer, new Vector3(DrawerWidth - 0.08f, 0.77f, DrawerDepth - 0.06f), 0.08f);
        var physical = AddGrabbable(drawer, shared);
        drawer.gameObject.SetActive(true);
        return new Drawer(drawer, body, physical, home, hinges);
    }

    private void BuildCabinetBelt(Material steel, Material dark)
    {
        var length = BeltEnd - BeltStart;
        var x = (BeltEnd + BeltStart) * 0.5f;
        Box(machinery, "Cabinet drive bed", new(x, BeltHeight - 0.16f, DrawerSlotZ), new(length + 0.04f, 0.29f, 1.21f), steel);
        Box(machinery, "Cabinet belt", new(x, BeltHeight - 0.026f, DrawerSlotZ), new(length, 0.052f, 1.08f), dark)
            .GetComponent<BoxCollider>().sharedMaterial = drawerSlideMaterial;
        var transfer = Node(machinery, "Belt transfer", new(x, 0f, DrawerSlotZ));
        SafeLoadArea(transfer, new Vector3(length, 1.56f, 1.08f), BeltHeight - 0.06f);
        foreach (var side in new[] { -1, 1 })
            Box(machinery, "Belt edge rail", new(x, BeltHeight + 0.07f, DrawerSlotZ + side * 0.575f),
                new(length, 0.14f, 0.07f), steel);
        var count = Mathf.FloorToInt(length / 0.23f);
        for (var i = 0; i < count; i++)
        {
            var at = BeltStart + length * (i + 0.5f) / count;
            cabinetCleats.Add(Box(machinery, "Conveyor cleat", new(at, BeltHeight + 0.015f, DrawerSlotZ),
                new(0.071f, 0.031f, 1.01f), steel, false));
        }
    }

    private void BuildConveyorOutlet(Material steel, Material grip, Material dark, Material paint)
    {
        ConveyorThroat = Node(machinery, "Conveyor outlet", new(6.75f, BeltHeight - 0.016f, DrawerSlotZ));
        foreach (var side in new[] { -1, 1 })
            Box(ConveyorThroat, "Shutter channel", new(0, 0.33f, side * 0.62f), new(0.27f, 0.97f, 0.125f), grip);
        Box(ConveyorThroat, "Shutter housing", new(0, 0.99f, 0), new(0.46f, 0.74f, 1.41f), steel);
        Box(ConveyorThroat, "Outfeed casing", new(0.40f, 0.54f, 0), new(0.30f, 0.98f, 1.42f), dark, false);
        conveyorShutter = Node(ConveyorThroat, "Roll-up outlet shutter", Vector3.zero);
        for (var i = 0; i < 7; i++)
            Box(conveyorShutter, "Interlocking steel slat", new(0, 0.049f + i * 0.087f, 0),
                new(0.095f, 0.082f, 1.14f), i == 0 ? paint : steel, false);
        conveyorRoller = Node(ConveyorThroat, "Driven exit roller", new(-0.34f, -0.018f, 0));
        for (var side = 0; side < 6; side++)
        {
            var tread = Node(conveyorRoller, "Roller tread", Vector3.zero);
            tread.localRotation = Quaternion.Euler(0, 0, side * 60f);
            Box(tread, "Roller grip", new(0, 0.063f, 0), new(0.064f, 0.032f, 1.01f), side % 2 == 0 ? dark : steel, false);
        }
    }

    internal void ApplyDrawerAnimation(int seated, int slot, int drawer, float height)
    {
        remoteDrawerSlot = (uint)slot < drawerSlots.Count && (seated & (1 << slot)) != 0 ? slot : -1;
        remoteDrawer = remoteDrawerSlot >= 0 && (uint)drawer < drawers.Count ? drawer : -1;
        for (var i = 0; i < drawerSlots.Count; i++)
            SetDockClosure(drawerSlots[i], (seated & (1 << i)) != 0);
        MoveCabinet(height / Travel);
    }

    private void MoveCabinet(float progress)
    {
        var activeSlot = activeDrawerSlot >= 0 ? activeDrawerSlot : remoteDrawerSlot;
        var active = activeDrawerSlot >= 0 ? drawerSlots[activeDrawerSlot].Drawer :
            remoteDrawer >= 0 ? drawers[remoteDrawer] : null;
        var seconds = activeSlot < 0 ? 0f : progress * ConveyorPacing.ShipmentDuration(drawerSlots[activeSlot].Position.x, CargoOutletX);
        foreach (var drawer in drawers)
            for (var lane = 0; lane < drawer.Hinges.Length; lane++)
            {
                var time = drawer == active ? ConveyorPacing.ItemTime(seconds) : 0f;
                var open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.035f, ConveyorPacing.AlignSeconds, time));
                drawer.Hinges[lane].localRotation = Quaternion.Euler(0f, 0f, (2f * lane - 1f) * 91f * open);
            }
        for (var i = 0; i < drawerSlots.Count; i++)
            drawerSlots[i].Shelf.enabled = i != activeSlot;

        if (active is not null)
            active.Physical.OverrideGrabDisable(0.4f);
    }

    private void MoveBelt()
    {
        const float length = BeltEnd - BeltStart;
        var seconds = Time.timeAsDouble;
        var travel = ConveyorPacing.LoopDistance(seconds, length);
        for (var i = 0; i < cabinetCleats.Count; i++)
        {
            var x = BeltStart + Mathf.Repeat(length * (i + 0.5f) / cabinetCleats.Count + travel, length);
            cabinetCleats[i].localPosition = new Vector3(x, BeltHeight + 0.015f, DrawerSlotZ);
        }
        if (conveyorRoller)
        {
            var run = ConveyorPacing.LoopDistance(seconds, 2f * Mathf.PI * RollerRadius);
            conveyorRoller.localRotation = Quaternion.Euler(0f, 0f, -run * Mathf.Rad2Deg / RollerRadius);
        }
    }

    internal void AdvanceConveyorCargo(float seconds)
    {
        if (activeDrawerSlot >= 0 && drawerSlots[activeDrawerSlot].Drawer is { } drawer &&
            seconds >= ConveyorPacing.ReleaseSeconds && seconds <= ConveyorPacing.ReleaseSeconds + ConveyorPacing.LandSeconds)
        {
            // A sleeping valuable may not wake when a hinged collider moves under a docked drawer.
            var slotCenter = drawer.Frame.TransformPoint(new Vector3(0f, 0.26f, 0f));
            var drawerCount = Physics.OverlapBoxNonAlloc(slotCenter, new Vector3(0.55f, 0.32f, 0.37f), drawerHits,
                drawer.Frame.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < drawerCount; i++)
            {
                var body = drawerHits[i].attachedRigidbody;
                if (body && !body.isKinematic && body != drawer.Body)
                {
                    body.WakeUp();
                    if (body.TryGetComponent<PhysGrabObject>(out var physical))
                        ValuableData.ProtectRide(physical);
                }
            }
        }
        conveyorArrivals.Clear();
        conveyorBodies.Clear();
        // Admit cargo at the face of the outlet, where the shutter channels start.
        // Waiting until it clears the housing can let two pairs pile up in front of the shutter.
        var outletCenter = ConveyorThroat.TransformPoint(new Vector3(0.14f, 0.39f, 0f));
        var outletCount = FindConveyorContacts(outletCenter, new Vector3(0.30f, 0.47f, 0.55f));
        for (var i = 0; i < outletCount; i++)
        {
            var body = conveyorCargoHits[i].attachedRigidbody;
            if (body && !body.isKinematic && conveyorBodies.Add(body) && body.TryGetComponent<PhysGrabObject>(out var physical))
                conveyorArrivals.Add(physical);
        }

        conveyorBodies.Clear();
        var center = machinery.TransformPoint(new Vector3((BeltStart + BeltEnd) * 0.5f, BeltHeight + 0.40f, DrawerSlotZ));
        var half = new Vector3((BeltEnd - BeltStart) * 0.5f, 0.50f, 0.55f);
        var count = FindConveyorContacts(center, half);

        for (var i = 0; i < count; i++)
        {
            var collider = conveyorCargoHits[i];
            if (!collider || collider.transform.IsChildOf(transform) || !collider.attachedRigidbody ||
                !conveyorBodies.Add(collider.attachedRigidbody))
                continue;
            var body = collider.attachedRigidbody;
            if (body.isKinematic || !body.TryGetComponent<PhysGrabObject>(out var physical))
                continue;
            var local = machinery.InverseTransformPoint(body.worldCenterOfMass);
            if (local.y < BeltHeight - 0.06f || Mathf.Abs(local.z - DrawerSlotZ) > 0.55f)
                continue;
            ValuableData.ProtectRide(physical);
            if (local.y > BeltHeight + 0.73f)
                continue;
            if (local.x < BeltStart)
                continue;
            var alongBelt = Vector3.Dot(body.linearVelocity, machinery.right);
            var drive = Mathf.Clamp(ConveyorPacing.BeltSpeed - alongBelt, -0.24f, 0.24f);
            body.AddForce(machinery.right * drive, ForceMode.VelocityChange);
        }
    }

    private int FindConveyorContacts(Vector3 center, Vector3 half)
    {
        var count = Physics.OverlapBoxNonAlloc(center, half, conveyorCargoHits, machinery.rotation,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        while (count == conveyorCargoHits.Length)
        {
            conveyorCargoHits = new Collider[conveyorCargoHits.Length * 2];
            count = Physics.OverlapBoxNonAlloc(center, half, conveyorCargoHits, machinery.rotation,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
        }
        return count;
    }

}
