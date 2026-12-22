using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const float HatchPlane = Ceiling - 0.13f;
    private const float MeterChannelRadius = 0.76f;
    private const float MeterChannelDepth = 0.98f;
    private const float HatchContactBase = HatchPlane - 0.24f;
    internal const float FreightRevivalBottom = HatchPlane + 0.36f;
    private const float FreightRevivalTop = HatchPlane + 1.65f;
    private const float FreightShaftTop = 14.20f;
    private const float GildedShaftTop = 35.70f;
    private const float FreightRise = 8.65f;
    private const float FreightCargoHeight = FreightShaftTop - FreightRise - 0.12f;
    private const float GildedRise = 27.125f;
    private const float BalancedRise = 10.60f;

    private readonly List<HingedShaftLeaf> shaftHinges = new();
    private readonly List<Transform> meterShutter = new();
    private readonly Collider[] hatchObstacles = new Collider[48];
    private BoxCollider? shaftSeal;
    private Vector2 shaftOpening;
    private float hatchPosition = -1f;

    internal static float ShaftTop(ExtractionKind kind) => kind switch
    {
        ExtractionKind.Balanced => BalancedShaftTop,
        ExtractionKind.Gilded => GildedShaftTop,
        ExtractionKind.Expiring or ExtractionKind.ConveyorChutes => Ceiling + 0.28f,
        _ => FreightShaftTop
    };

    internal static Vector2 ShaftFootprint(ExtractionKind kind) => kind switch
    {
        ExtractionKind.Weighted => new Vector2(WeightedDeckWidth + 0.85f, WeightedDeckDepth + 0.80f),
        ExtractionKind.Balanced => new Vector2(10.25f, 9.10f),
        ExtractionKind.Gilded => new Vector2(8.40f, 6.70f),
        ExtractionKind.Expiring or ExtractionKind.ConveyorChutes => Vector2.zero,
        _ => new Vector2(FreightDeckWidth + 0.85f, FreightDeckDepth + 0.80f)
    };

    internal static float ShaftFrontPocket(ExtractionKind kind) =>
        kind == ExtractionKind.ValuePrecision ? MeterChannelDepth : 0f;

    internal float ShaftRise(float progress) => progress * ((roomKind switch
    {
        ExtractionKind.Balanced => BalancedRise,
        ExtractionKind.Gilded => GildedRise,
        ExtractionKind.Expiring or ExtractionKind.ConveyorChutes => Travel,
        _ => FreightRise
    }) / Travel);

    internal Vector3 RevivalRelease => machinery.TransformPoint(roomKind == ExtractionKind.Gilded
        ? new Vector3(0f, GildedReleaseHeight, DeckZ - 0.36f)
        : new Vector3(0f, 0.12f, -4.25f));

    internal bool InFreightDischarge(Vector3 worldPosition)
    {
        var local = machinery.InverseTransformPoint(worldPosition);
        // The standing controller position is at the feet. At the discharge tick it can still be at the previous physics pose.
        return local.y >= FreightRise - 0.10f && local.y <= FreightShaftTop &&
            Mathf.Abs(local.x) <= LoadSize.x * 0.5f && Mathf.Abs(local.z - DeckZ) <= LoadSize.z * 0.5f;
    }

    internal bool TryGetShaftReturnHeight(Vector3 worldPosition, out float height)
    {
        var local = machinery.InverseTransformPoint(worldPosition);
        height = local.y;
        return height is >= -0.65f and <= FreightShaftTop && Mathf.Abs(local.x) < 7.2f && Mathf.Abs(local.z) < 7.2f;
    }

    internal Vector3 ShaftReturnDrop => machinery.TransformPoint(new Vector3(0f, Ceiling + 0.72f, DeckZ));

    internal bool TryGetShaftRevivalPosition(Vector3 headPosition, out Vector3 release)
    {
        release = default;
        var local = machinery.InverseTransformPoint(headPosition);
        if (local.y is < FreightRevivalBottom or > FreightRevivalTop || !InShaftOpening(local))
            return false;

        // Stock revives at 1 HP and resets the fall counter. This window leaves less than its 8 m damage threshold.
        if (ShaftFallClear(local))
        {
            release = headPosition;
            return true;
        }

        var center = new Vector3(0f, local.y, DeckZ);
        if (!ShaftFallClear(center))
            return false;
        release = machinery.TransformPoint(center);
        return true;
    }

    internal bool ShaftRiderClear(Vector3 feet)
    {
        var local = machinery.InverseTransformPoint(feet);
        return local.y <= HatchContactBase - 2.0f || !InShaftOpening(local, 0.6f);
    }

    private bool InShaftOpening(Vector3 local, float padding = 0f)
    {
        var halfDepth = shaftOpening.y * 0.5f + padding;
        return Mathf.Abs(local.x) <= shaftOpening.x * 0.5f + padding &&
            local.z >= DeckZ - halfDepth - ShaftFrontPocket(roomKind) && local.z <= DeckZ + halfDepth;
    }

    private bool ShaftFallClear(Vector3 local)
    {
        const float radius = 0.43f;
        var bottom = machinery.TransformPoint(new Vector3(local.x, 0.50f, local.z));
        var top = machinery.TransformPoint(local + Vector3.up * 1.20f);
        var overlaps = Physics.OverlapCapsule(bottom, top, radius, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        return !overlaps.Any(shape => !shape.attachedRigidbody || shape.transform.IsChildOf(machinery));
    }

    internal bool IntersectsShaft(Bounds worldBounds)
    {
        if (!shaftSeal)
            return false;
        var center = machinery.InverseTransformPoint(worldBounds.center);
        var extents = worldBounds.extents;
        var right = machinery.right;
        var forward = machinery.forward;
        var localX = Mathf.Abs(right.x) * extents.x + Mathf.Abs(right.y) * extents.y + Mathf.Abs(right.z) * extents.z;
        var localZ = Mathf.Abs(forward.x) * extents.x + Mathf.Abs(forward.y) * extents.y + Mathf.Abs(forward.z) * extents.z;
        var pocket = ShaftFrontPocket(roomKind);
        return center.y + extents.y >= HatchContactBase && center.y - extents.y <= ShaftTop(roomKind) &&
            Mathf.Abs(center.x) <= shaftOpening.x * 0.5f + localX &&
            center.z + localZ >= DeckZ - shaftOpening.y * 0.5f - pocket &&
            center.z - localZ <= DeckZ + shaftOpening.y * 0.5f;
    }

    internal bool ShaftEntranceClear()
    {
        if (!shaftSeal)
            return true;
        var pocket = ShaftFrontPocket(roomKind);
        var top = ShaftTop(roomKind);
        var center = machinery.TransformPoint(new(0, (HatchContactBase + top) * 0.5f, DeckZ - pocket * 0.5f));
        var half = new Vector3(shaftOpening.x * 0.5f, (top - HatchContactBase) * 0.5f, (shaftOpening.y + pocket) * 0.5f);
        var count = Physics.OverlapBoxNonAlloc(center, half, hatchObstacles, machinery.rotation,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        if (count == hatchObstacles.Length)
            return !Physics.OverlapBox(center, half, machinery.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore)
                .Any(IsShaftObstruction);
        for (var i = 0; i < count; i++)
            if (IsShaftObstruction(hatchObstacles[i]))
                return false;
        return true;
    }

    private bool IsShaftObstruction(Collider shape) => !shape.transform.IsChildOf(transform) &&
        (shape.attachedRigidbody || shape.GetComponentInParent<PlayerAvatar>());

    private void BuildShaft(Material wall, Material trim, Material metal, Material dark)
    {
        shaftOpening = ShaftFootprint(roomKind);
        const float shaftBase = Ceiling + 0.18f;
        var top = ShaftTop(roomKind);
        var height = top - shaftBase;
        var center = (shaftBase + top) * 0.5f;
        var width = shaftOpening.x;
        var depth = shaftOpening.y;
        var fore = DeckZ - depth * 0.5f;
        var aft = DeckZ + depth * 0.5f;
        var meterPocket = ShaftFrontPocket(roomKind);
        var approachEdge = fore - meterPocket;
        var shaftDepth = depth + meterPocket;
        var shaftZ = DeckZ - meterPocket * 0.5f;
        var interior = ReturnsOnDeck ? DarkPassageMaterial() : dark;
        ShellBox("Ceiling over approach", new(0, Ceiling + 0.14f, (approachEdge - 7.5f) * 0.5f),
            new(RoomWidth, 0.28f, approachEdge + 7.5f), wall);
        ShellBox("Ceiling behind shaft", new(0, Ceiling + 0.14f, (aft + 7.5f) * 0.5f),
            new(RoomWidth, 0.28f, 7.5f - aft), wall);
        foreach (var side in new[] { -1, 1 })
        {
            var sideWidth = (RoomWidth - width) * 0.5f;
            var sideCenter = (RoomWidth + width) * 0.25f;
            ShellBox("Shaft ceiling cheek", new(side * sideCenter, Ceiling + 0.15f, shaftZ),
                new(sideWidth, 0.30f, shaftDepth), wall);
            Box(machinery, "Shaft side wall", new(side * (width * 0.5f + 0.225f), center, shaftZ),
                new(0.28f, height, shaftDepth + 0.32f), interior);
            foreach (var z in new[] { fore + 0.73f, aft - 0.78f })
                Box(machinery, "Shaft upright", new(side * (width * 0.5f + 0.022f), center, z),
                    new(0.11f, height, 0.14f), trim, false);
            Lamp(new(side * (width * 0.5f - 0.34f), Ceiling + 2.4f, fore + 1.1f),
                new Color(0.84f, 0.74f, 0.56f), 9.2f, machinery).intensity = 1.52f;
        }
        var shellWidth = width + 0.71f;
        Box(machinery, "Shaft approach wall", new(0, center, approachEdge - 0.16f),
            new(shellWidth, height, 0.28f), interior);
        Box(machinery, "Shaft rear wall", new(0, center, aft + 0.16f), new(shellWidth, height, 0.28f), interior);
        Box(machinery, "Shaft roof", new(0, top + 0.06f, shaftZ), new(shellWidth, 0.12f, shaftDepth + 0.6f), interior);
        shaftSeal = Node(machinery, "Closed extraction shaft seal", new(0, HatchPlane, shaftZ)).gameObject.AddComponent<BoxCollider>();
        shaftSeal.size = new Vector3(width, 0.12f, shaftDepth);

        switch (roomKind)
        {
            case ExtractionKind.Weighted:
                BuildFreightDoors(width, depth, metal, trim);
                BuildWeightedShaftCollar(width, depth, trim);
                break;
            case ExtractionKind.Quantity:
                BuildPressureDoors(width, depth);
                break;
            case ExtractionKind.ValuePrecision:
                BuildMeterShutter(width, depth, fore);
                break;
            case ExtractionKind.WeightPrecision:
                BuildCageGates(width, depth);
                break;
            case ExtractionKind.Balanced:
                BuildCradleGate(width, depth, trim);
                break;
        }
    }

    private void BuildWeightedShaftCollar(float width, float depth, Material trim)
    {
        // Leave running clearance around the deck while placing the physical throat at the marked load footprint.
        const float frontClearance = 0.035f;
        const float guardClearance = 0.19f;
        const float thickness = 0.24f;
        var openingWidth = WeightedDeckWidth + 2f * guardClearance;
        var sideWidth = (width - openingWidth) * 0.5f;
        var y = Ceiling + thickness * 0.5f;
        foreach (var side in new[] { -1, 1 })
        {
            Box(machinery, "Weighted shaft side collar", new(side * (openingWidth + sideWidth) * 0.5f, y, DeckZ),
                new(sideWidth, thickness, depth), trim);
            var inside = WeightedDeckDepth * 0.5f + (side < 0 ? frontClearance : guardClearance);
            var endDepth = depth * 0.5f - inside;
            Box(machinery, "Weighted shaft end collar", new(0f, y, DeckZ + side * (inside + endDepth * 0.5f)),
                new(openingWidth, thickness, endDepth), trim);
        }
    }

    private void BuildFreightDoors(float width, float depth, Material metal, Material trim)
    {
        var amber = Material(new Color32(193, 131, 49, 255));
        foreach (var side in new[] { -1, 1 })
        {
            var half = width * 0.5f + 0.095f;
            var pivot = ShaftHinge("Freight clamshell hinge", new(side * half, HatchPlane, DeckZ), Vector3.forward, -side * 90f);
            var wing = -side * (half * 0.5f);
            Box(pivot, "Freight steel door", new(wing, 0, 0), new(half - 0.022f, 0.13f, depth - 0.07f), metal, false);
            for (var row = -2; row <= 2; row++)
                Box(pivot, "Reinforced hoist door rib", new(wing, -0.109f, row * (depth / 5.8f)),
                    new(half - 0.29f, 0.15f, 0.20f), trim, false);
            Box(pivot, "Freight door leading edge", new(-side * (half - 0.15f), -0.085f, 0),
                new(0.14f, 0.09f, depth - 0.18f), amber, false);
            HingeBar(pivot, "Freight pivot pin", Vector3.zero, Vector3.forward, depth, 0.27f, trim);
        }
    }

    private void BuildPressureDoors(float width, float depth)
    {
        var teal = Material(new Color32(40, 110, 117, 255));
        var steel = Material(new Color32(131, 163, 168, 255));
        var gasket = Material(new Color32(36, 49, 53, 255));
        foreach (var end in new[] { -1, 1 })
        {
            var half = depth * 0.5f - 0.06f;
            var pivot = ShaftHinge("Pressure hatch cross hinge", new(0, HatchPlane, DeckZ + end * half), Vector3.right, end * 90f);
            var panelZ = -end * half * 0.5f;
            Box(pivot, "Teal pressure door", new(0, 0, panelZ), new(width - 0.10f, 0.12f, half - 0.023f), teal, false);
            Box(pivot, "Pressure door soft seal", new(0, -0.075f, -end * (half - 0.055f)), new(width - 0.16f, 0.08f, 0.11f), gasket, false);
            foreach (var x in new[] { -width * 0.35f, 0f, width * 0.35f })
            {
                Box(pivot, "Pressed pressure panel seam", new(x, -0.073f, panelZ), new(0.11f, 0.045f, half - 0.38f), steel, false);
                Cylinder(pivot, "Pressure panel fastener", new(x, -0.10f, -end * (half - 0.27f)), new(0.18f, 0.075f, 0.18f), steel);
            }
            HingeBar(pivot, "Pressure hatch pivot barrel", Vector3.zero, Vector3.right, width - 0.15f, 0.26f, gasket);
        }
    }

    private void BuildMeterShutter(float width, float depth, float fore)
    {
        const int segments = 19;
        var bronze = Material(new Color32(159, 119, 58, 255));
        var black = Material(new Color32(53, 58, 55, 255));
        var glow = Material(new Color32(64, 152, 131, 255), true);
        for (var i = 0; i < segments; i++)
        {
            var segment = Node(machinery, "Calibration shutter slat", Vector3.zero);
            Box(segment, "Bronze shutter plate", Vector3.zero, new(width - 0.12f, 0.10f, depth / segments - 0.024f),
                i % 3 == 1 ? black : bronze, false);
            if (i % 3 == 1)
                Box(segment, "Calibration shutter index strip", new(0, -0.059f, 0),
                    new(width - 0.68f, 0.023f, 0.05f), glow, false);
            meterShutter.Add(segment);
        }
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * (width * 0.5f - 0.055f);
            Box(machinery, "Calibration shutter horizontal race", new(x, HatchPlane, DeckZ),
                new(0.19f, 0.27f, depth), black, false);
            Box(machinery, "Calibration shutter upper race", new(x, HatchPlane + 4.20f, fore - MeterChannelRadius),
                new(0.19f, 6.90f, 0.31f), black, false);
            for (var i = 0; i < 7; i++)
            {
                var theta = (i + 0.5f) * Mathf.PI / 14f;
                var rail = Box(machinery, "Calibration shutter turning race",
                    new(x, HatchPlane + MeterChannelRadius * (1f - Mathf.Cos(theta)), fore - MeterChannelRadius * Mathf.Sin(theta)),
                    new(0.19f, 0.24f, 0.185f), black, false);
                rail.localRotation = Quaternion.AngleAxis(theta * Mathf.Rad2Deg, Vector3.right);
            }
        }
        HingeBar(machinery, "Calibration shutter drive", new(0f, HatchPlane + 0.38f, fore - 0.40f),
            Vector3.right, width - 0.20f, 0.22f, bronze);
    }

    private void BuildCageGates(float width, float depth)
    {
        var frame = Material(new Color32(53, 104, 120, 255));
        var steel = Material(new Color32(131, 147, 148, 255));
        var grip = Material(new Color32(196, 144, 50, 255));
        var pivotX = width * 0.5f + 0.045f;
        var leafWidth = (pivotX - 0.012f) * 0.5f;
        foreach (var side in new[] { -1, 1 })
        {
            var outer = ShaftHinge("Cage outer folding pivot", new(side * pivotX, HatchPlane, DeckZ),
                Vector3.forward, -side * 90f);
            var inner = ShaftHinge("Cage inner folding pivot", new(-side * leafWidth, 0.16f, 0), Vector3.forward, side * 178f, outer);
            foreach (var pivot in new[] { outer, inner })
            {
                var center = -side * leafWidth * 0.5f;
                foreach (var x in new[] { 0.11f, leafWidth - 0.12f })
                    Box(pivot, "Cage gate spar", new(-side * x, 0, 0), new(0.16f, 0.16f, depth - 0.05f), frame, false);
                for (var i = 0; i < 16; i++)
                    Box(pivot, "Grated cage gate tie", new(center, 0f, (i - 7.5f) * (depth - 0.26f) / 15f),
                        new(leafWidth - 0.27f, 0.10f, i is 0 or 15 ? 0.20f : 0.09f), steel, false);
                HingeBar(pivot, "Cage folding knuckle", Vector3.zero, Vector3.forward, depth - 0.16f, 0.16f, grip);
            }
        }
    }

    private void BuildCradleGate(float width, float depth, Material trim)
    {
        var timber = Material(new Color32(98, 74, 53, 255));
        var bracket = Material(new Color32(125, 116, 82, 255));
        var edge = DeckZ + depth * 0.5f - 0.16f;
        var leafDepth = depth - 0.23f;
        var gate = ShaftHinge("Cradle gate rear pivot", new(0, HatchPlane, edge), Vector3.right, 90f);
        for (var i = 0; i < 15; i++)
            Box(gate, "Cradle gate timber plank", new((i - 7) * (width / 15f), 0, -leafDepth * 0.5f),
                new(width / 15f - 0.017f, 0.15f, leafDepth), timber, false);
        foreach (var x in new[] { -width * 0.37f, width * 0.37f })
            Box(gate, "Cradle gate lengthwise brace", new(x, -0.124f, -leafDepth * 0.5f),
                new(0.28f, 0.15f, leafDepth - 0.16f), trim, false);
        foreach (var row in new[] { 0.16f, 0.52f, 0.86f })
            Box(gate, "Cradle gate cross brace", new(0, -0.143f, -leafDepth * row),
                new(width - 0.14f, 0.15f, 0.26f), bracket, false);
        HingeBar(gate, "Cradle gate full-width shaft", Vector3.zero, Vector3.right, width, 0.31f, trim);
        foreach (var side in new[] { -1, 1 })
            HingeBar(machinery, "Cradle gate counterbalance sheave",
                new(side * (width * 0.5f + 0.19f), HatchPlane + 0.4f, edge), Vector3.right, 0.22f, 0.78f, bracket);
    }

    private Transform ShaftHinge(string name, Vector3 position, Vector3 axis, float turn, Transform? parent = null)
    {
        var pivot = Node(parent ? parent! : machinery, name, position);
        shaftHinges.Add(new HingedShaftLeaf(pivot, axis, turn));
        return pivot;
    }

    private static Transform HingeBar(Transform parent, string name, Vector3 position, Vector3 axis, float length,
        float diameter, Material material)
    {
        var bar = Cylinder(parent, name, position, new Vector3(diameter, length, diameter), material);
        bar.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
        return bar;
    }

    private void MoveShaftHatch(float raw)
    {
        if (!shaftSeal)
            return;
        var amount = Mathf.Clamp01(raw);
        if (hatchPosition == amount)
            return;
        hatchPosition = amount;
        shaftSeal.enabled = amount <= 0.001f;
        var eased = Mathf.SmoothStep(0f, 1f, amount);
        foreach (var hinge in shaftHinges)
            hinge.Transform.localRotation = Quaternion.AngleAxis(hinge.Degrees * eased, hinge.Axis);
        if (meterShutter.Count > 0)
            MoveMeterShutter(eased);
        MoveIris(eased);
    }

    private void MoveMeterShutter(float amount)
    {
        var fore = DeckZ - shaftOpening.y * 0.5f;
        var pitch = shaftOpening.y / meterShutter.Count;
        const float travelArc = MeterChannelRadius * Mathf.PI * 0.5f;
        for (var i = 0; i < meterShutter.Count; i++)
        {
            var travel = (shaftOpening.y + 0.15f) * amount - (i + 0.5f) * pitch;
            var theta = Mathf.Clamp(travel / MeterChannelRadius, 0f, Mathf.PI * 0.5f);
            var y = HatchPlane + MeterChannelRadius * (1f - Mathf.Cos(theta)) + Mathf.Max(0f, travel - travelArc);
            var z = fore - MeterChannelRadius * Mathf.Sin(theta) + Mathf.Max(0f, -travel);
            var slat = meterShutter[i];
            slat.localPosition = new Vector3(0, y, z);
            slat.localRotation = Quaternion.AngleAxis(theta * Mathf.Rad2Deg, Vector3.right);
        }
    }

    private readonly record struct HingedShaftLeaf(Transform Transform, Vector3 Axis, float Degrees);
}
