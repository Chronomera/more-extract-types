using UnityEngine;
using UnityEngine.Rendering;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const float CabinetFront = 5.14f;
    private const float BeltHeight = 0.33f;
    private const float BeltStart = -4.10f;
    private const float BeltEnd = 7.13f;
    private const float BeltTravel = 19f;
    private const float FirstDrop = 0.035f;
    private const float DropSpacing = 0.22f;
    private const float ItemTravel = 0.74f;
    private const float FallStart = 0.065f;
    private const float FallEnd = 0.20f;

    private readonly List<Transform> cabinetCleats = new();
    private int remoteDrawerSlot = -1;
    private int remoteDrawer = -1;

    internal int ActiveDrawerSlot => activeDrawerSlot;
    internal int ShippingDrawer => activeDrawerSlot >= 0 && drawerSlots[activeDrawerSlot].Drawer is { } drawer
        ? drawers.IndexOf(drawer) : -1;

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
            Box(machinery, "Cabinet inspection glass", position, new(1.89f, 0.86f, 0.035f), glass);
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
        Box(machinery, "Cabinet belt", new(x, BeltHeight - 0.026f, DrawerSlotZ), new(length, 0.052f, 1.08f), dark);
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
        Box(ConveyorThroat, "Outfeed casing", new(0.40f, 0.54f, 0), new(0.30f, 0.98f, 1.42f), dark);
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
        foreach (var drawer in drawers)
            for (var lane = 0; lane < drawer.Hinges.Length; lane++)
            {
                var phase = drawer == active ? FeedPhase(progress, lane) : 0f;
                var open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.014f, FallStart, phase)) *
                    Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(FallEnd, 0.28f, phase));
                drawer.Hinges[lane].localRotation = Quaternion.Euler(0f, 0f, (2f * lane - 1f) * 91f * open);
            }
        for (var i = 0; i < drawerSlots.Count; i++)
            drawerSlots[i].Shelf.enabled = i != activeSlot;

        if (active is not null)
        {
            active.Physical.OverrideGrabDisable(0.4f);
            var length = BeltEnd - BeltStart;
            var travel = progress * BeltTravel;
            for (var i = 0; i < cabinetCleats.Count; i++)
                cabinetCleats[i].localPosition = new Vector3(BeltStart + length * Mathf.Repeat((i + 0.5f) / cabinetCleats.Count + travel / length, 1f),
                    BeltHeight + 0.015f, DrawerSlotZ);
            if (conveyorRoller)
                conveyorRoller.localRotation = Quaternion.Euler(0, 0, -travel * Mathf.Rad2Deg / 0.079f);
        }
    }

    private static float FeedPhase(float progress, int order) =>
        Mathf.Clamp01((progress - FirstDrop - order * DropSpacing) / ItemTravel);

    internal Vector3 CargoPosition(Vector3 origin, float progress, int order = 0)
    {
        if (iris.Count != 0)
            return GildedCargoPosition(origin, progress);
        if (drawers.Count == 0)
            return origin + (tramRoot ? CargoOffset(progress) : transform.up * ShaftRise(progress));

        var local = machinery.InverseTransformPoint(origin);
        var slot = drawerSlots.OrderBy(value => Mathf.Abs(value.Position.x - local.x)).First().Position;
        var phase = FeedPhase(progress / Travel, order);
        var lane = new Vector3(slot.x + (2f * order - 1f) * 0.255f, local.y, slot.z);
        var belt = new Vector3(lane.x, BeltHeight + Mathf.Max(0.05f, local.y - slot.y - 0.08f), slot.z);
        if (phase <= FallStart)
            return machinery.TransformPoint(Vector3.Lerp(local, lane, Mathf.SmoothStep(0f, 1f, phase / FallStart)));
        if (phase <= FallEnd)
        {
            var fall = Mathf.InverseLerp(FallStart, FallEnd, phase);
            return machinery.TransformPoint(Vector3.Lerp(lane, belt, fall * fall));
        }
        belt.x = Mathf.Min(BeltEnd + 0.72f, belt.x + (phase - FallEnd) * ItemTravel * BeltTravel);
        return machinery.TransformPoint(belt);
    }
}
