using UnityEngine;
using BeamPosition = System.Numerics.Vector2;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    internal const float BalancedPitFloorY = -4.60f;
    internal const float BalancedShaftTop = 16.20f;
    private const float CradleRestY = -0.32f;
    private const float CradleLoadingGap = 0.64f;
    private const float PitHalfWidth = 5.40f;
    private const float PitBack = 6.38f;
    private const float RampCenterX = -4.75f;
    private const float RampCenterZ = -3.95f;
    private const float RampInnerRadius = 0.94f;
    private const float RampOuterRadius = 2.28f;
    private const float GuardRailWidth = 0.085f;
    private const float CrankDegreesPerProgress = 1_080f * (BalancedRise / Travel) / Travel;
    private static readonly Vector3 CrankAxle = new(3.56f, 1.28f, -3.12f);
    private readonly Dictionary<PhysGrabber, CrankGrip> crankGrips = new();
    private readonly List<PhysGrabber> releasedCrankGrips = new();
    private PhysGrabObject? crank;
    private BalancedCrankDrive crankDrive;
    private Transform? crankDriveWheel;
    private int crankTick;
    private int crankActor;
    private Transform? cartBridge;
    private Vector3 cartBridgeRest;

    private void BuildBalancedFloor(Material floor, Material paint)
    {
        const float edge = RoomWidth * 0.5f;
        const float openingLeft = -7.20f;
        const float openingRight = -2.25f;
        const float openingNear = -6.38f;
        const float openingFar = -1.49f;
        const float slabThickness = 0.18f;
        const float liningThickness = 0.24f;
        var pitFront = DeckZ - LoadSize.z * 0.5f - CradleLoadingGap;
        var lining = Material(new Color32(48, 53, 60, 255));
        var railing = Material(new Color32(113, 117, 121, 255));

        NavigationFloor(ShellBox("Pit foundation", new(0f, BalancedPitFloorY - 0.14f, 0f),
            new(RoomWidth, 0.28f, RoomWidth), floor));
        Floor("Cradle loading walkway", openingRight, edge, -edge, pitFront);
        Floor("Entrance-side floor", -edge, openingRight, -edge, openingNear);
        Floor("Pit-side floor", -edge, openingRight, openingFar, pitFront);
        Floor("Wall-side floor", -edge, openingLeft, openingNear, openingFar);
        Floor("Rear floor", -edge, edge, PitBack, edge);
        Floor("Left pit walkway", -edge, -PitHalfWidth, pitFront, PitBack);
        Floor("Right pit walkway", PitHalfWidth, edge, pitFront, PitBack);
        Floor("Spiral upper landing", RampCenterX + RampInnerRadius, openingRight, openingNear, RampCenterZ);

        var depth = -BalancedPitFloorY;
        var liningDepth = depth - slabThickness;
        var passageLength = pitFront - openingNear;
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * (PitHalfWidth + liningThickness * 0.5f);
            LiningWall("Pit side wall", new(x, (pitFront + PitBack) * 0.5f), new(liningThickness, PitBack - pitFront));
            Guard(new(x, 0f, pitFront + 0.10f), new(x, 0f, PitBack - 0.10f), 4);
            Lamp(new(side * (PitHalfWidth - 0.25f), -1.6f, 3.35f), new Color(1f, 0.73f, 0.43f), 7.5f).intensity = 1.65f;
        }
        EndWall("Pit rear wall", -PitHalfWidth, PitHalfWidth, PitBack + liningThickness * 0.5f);
        // The passage wall already fills this corner. Butt the front wall against its side.
        EndWall("Pit front wall", openingRight + liningThickness, PitHalfWidth, pitFront - liningThickness * 0.5f);
        // Join the wider ramp alcove to the narrower pit beneath the left walkway.
        EndWall("Ramp alcove return", openingLeft - liningThickness, -PitHalfWidth - liningThickness,
            pitFront + liningThickness * 0.5f);
        EndWall("Ramp alcove front", openingLeft, openingRight, openingNear - liningThickness * 0.5f);
        LiningWall("Ramp alcove side", new(openingLeft - liningThickness * 0.5f, (openingNear + pitFront) * 0.5f),
            new(liningThickness, passageLength));
        LiningWall("Ramp passage side", new(openingRight + liningThickness * 0.5f, (openingNear + pitFront) * 0.5f),
            new(liningThickness, passageLength));

        Guard(new(openingLeft, 0f, openingFar), new(openingRight, 0f, openingFar), 3);
        Guard(new(openingRight, 0f, openingFar), new(openingRight, 0f, RampCenterZ), 2, joinedStart: true);
        Guard(new(openingLeft, 0f, openingNear), new(RampCenterX + RampInnerRadius, 0f, openingNear), 2);
        Guard(new(RampCenterX + RampInnerRadius, 0f, openingNear), new(RampCenterX + RampInnerRadius, 0f, RampCenterZ), 2, joinedStart: true);
        Box(transform, "Loading walkway edge stripe", new(0f, 0.01f, pitFront - 0.15f),
            new(PitHalfWidth * 2f, 0.018f, 0.18f), paint, false);
        var bridge = new Vector3(0f, CradleRestY + 0.015f, pitFront + CradleLoadingGap - 0.045f) -
            new Vector3(0f, 0.015f, pitFront - 0.075f);
        cartBridgeRest = new Vector3(0f, -0.032f, pitFront - 0.075f) + bridge * 0.5f;
        cartBridge = Box(transform, "Retracting loading bridge", cartBridgeRest,
            new(1.84f, 0.065f, bridge.magnitude), paint);
        cartBridge.localRotation = Quaternion.LookRotation(bridge);
        Lamp(new(-3.78f, -2.8f, -1.65f), new Color(0.80f, 0.96f, 0.64f), 6.5f).intensity = 2.1f;
        Lamp(new(-4.72f, 2.25f, -4.28f), Surfaces.Light, 6f).intensity = 1.55f;
        BuildSpiralRamp(paint, railing);

        void Floor(string name, float left, float right, float near, float far) =>
            NavigationFloor(ShellBox(name, new((left + right) * 0.5f, -slabThickness * 0.5f, (near + far) * 0.5f),
                new(right - left, slabThickness, far - near), floor));

        void EndWall(string name, float left, float right, float z) =>
            LiningWall(name, new((left + right) * 0.5f, z), new(right - left, liningThickness));

        void LiningWall(string name, Vector2 center, Vector2 size)
        {
            // The slab owns its top and edge faces. The lining ends at its underside.
            var wall = Box(transform, name, new(center.x, BalancedPitFloorY + liningDepth * 0.5f, center.y),
                new(size.x, liningDepth, size.y), lining);
            var collider = wall.GetComponent<BoxCollider>();
            collider.center = Vector3.up * (slabThickness * 0.5f / liningDepth);
            collider.size = new(1f, depth / liningDepth, 1f);
        }

        void Guard(Vector3 from, Vector3 to, int spans, bool joinedStart = false)
        {
            // The perpendicular rail and post already occupy the corner.
            var railStart = joinedStart ? Vector3.MoveTowards(from, to, GuardRailWidth * 0.5f) : from;
            Rail(transform, "Walkway guardrail", railStart, to, 0.91f, railing, overlap: 0f);
            Rail(transform, "Walkway midrail", railStart, to, 0.45f, railing, overlap: 0f);
            for (var i = joinedStart ? 1 : 0; i <= spans; i++)
                Box(transform, "Walkway rail post", Vector3.Lerp(from, to, (float)i / spans) + Vector3.up * 0.47f,
                    new(0.08f, 0.94f, 0.08f), railing);
        }
    }

    private void MoveBalancedCartBridge(float rise)
    {
        if (!cartBridge)
            return;
        var retract = Mathf.InverseLerp(0.04f, 0.65f, rise);
        cartBridge!.localPosition = cartBridgeRest - Vector3.forward * (retract * 0.68f) - Vector3.up * (retract * 0.05f);
    }

    private void BuildSpiralRamp(Material tread, Material railing)
    {
        const int segments = 36;
        var vertices = new Vector3[(segments + 1) * 2];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[segments * 6];
        for (var i = 0; i <= segments; i++)
        {
            var t = (float)i / segments;
            var angle = -t * (2f * Mathf.PI);
            var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            var center = new Vector3(RampCenterX, Mathf.Lerp(BalancedPitFloorY + 0.01f, 0f, t), RampCenterZ);
            vertices[i * 2] = center + radial * RampInnerRadius;
            vertices[i * 2 + 1] = center + radial * RampOuterRadius;
            uv[i * 2] = new Vector2(0f, t * 8f);
            uv[i * 2 + 1] = new Vector2(1f, t * 8f);
            if (i == 0)
                continue;
            var start = (i - 1) * 2;
            var face = (i - 1) * 6;
            triangles[face] = start;
            triangles[face + 1] = start + 1;
            triangles[face + 2] = start + 2;
            triangles[face + 3] = start + 1;
            triangles[face + 4] = start + 3;
            triangles[face + 5] = start + 2;
        }

        var surface = new Mesh { name = "Walkable spiral ramp", vertices = vertices, uv = uv, triangles = triangles };
        surface.RecalculateNormals();
        surface.RecalculateTangents();
        machineryMeshes.Add(surface);
        var ramp = MeshPart(transform, "Spiral recovery ramp", Vector3.zero, surface, tread);
        ramp.gameObject.AddComponent<MeshCollider>().sharedMesh = surface;
        NavigationFloor(ramp);

        for (var side = 0; side < 2; side++)
        for (var i = 0; i < segments; i++)
        {
            var from = vertices[i * 2 + side];
            var to = vertices[(i + 1) * 2 + side];
            Rail(ramp, "Spiral tread edge", from, to, -0.035f, railing);
            Rail(ramp, "Spiral handrail", from, to, 0.91f, railing);
            Rail(ramp, "Spiral midrail", from, to, 0.46f, railing);
            if (i % 3 == 0)
                Box(ramp, "Spiral rail post", from + Vector3.up * 0.45f, new(0.08f, 0.90f, 0.08f), railing);
        }
    }

    private static void Rail(Transform parent, string name, Vector3 from, Vector3 to, float height, Material material, float overlap = 0.035f)
    {
        var span = to - from;
        var rail = Box(parent, name, (from + to) * 0.5f + Vector3.up * height,
            new(GuardRailWidth, 0.09f, span.magnitude + overlap), material);
        rail.localRotation = Quaternion.LookRotation(span, Vector3.up);
    }

    private void BuildCrank(Material steel, Material paint, Material dark, bool shared)
    {
        var axle = CrankAxle;
        Box(machinery, "Crank pedestal", new(axle.x, 0.63f, axle.z + 0.37f), new(0.52f, 1.26f, 0.40f), steel);
        Box(machinery, "Crank gearbox", axle + Vector3.forward * 0.30f, new(0.52f, 0.43f, 0.40f), dark);
        BuildCrankTransmission(axle, steel, paint, dark);
        var wheel = Node(machinery, "Lift crank wheel", axle);
        wheel.gameObject.SetActive(false);
        var body = wheel.gameObject.AddComponent<Rigidbody>();
        body.mass = 1.8f;
        body.useGravity = false;
        body.isKinematic = true;
        body.constraints = RigidbodyConstraints.FreezePosition;

        const float radius = 0.66f;
        const int sides = 16;
        MeshPart(wheel, "Crank wheel rim", Vector3.zero, RingMesh("Continuous crank rim", radius, radius, 0.067f), paint);
        Cylinder(wheel, "Crank hub", Vector3.zero, new(0.27f, 0.19f, 0.27f), steel).localRotation =
            Quaternion.Euler(90f, 0f, 0f);
        for (var i = 0; i < sides; i++)
        {
            var angle = (i + 0.5f) * (360f / sides);
            var rotation = Quaternion.Euler(0f, 0f, angle);
            var rim = GrabbablePiece(wheel, "Crank rim grip", rotation * Vector3.up * radius,
                new(0.28f, 0.105f, 0.105f), paint);
            rim.localRotation = rotation;
            rim.GetComponent<Renderer>().enabled = false;
            if (i % 4 == 0)
            {
                var spoke = GrabbablePiece(wheel, "Crank spoke", rotation * Vector3.up * (radius * 0.5f),
                    new(0.084f, radius, 0.08f), steel);
                spoke.localRotation = rotation;
            }
        }
        GrabbablePiece(wheel, "Crank handle", new(0f, radius, -0.16f), new(0.18f, 0.18f, 0.32f), steel);
        crank = AddGrabbable(wheel, shared);
        wheel.gameObject.SetActive(true);
    }

    private void BuildCrankTransmission(Vector3 axle, Material steel, Material paint, Material dark)
    {
        const float driveX = 5.66f;
        var driveZ = axle.z + 0.4f;
        var riser = new Vector3(driveX, axle.y, driveZ);
        HingeBar(machinery, "Crank gearbox driveshaft", (axle + riser) * 0.5f + Vector3.forward * 0.20f,
            Vector3.right, driveX - axle.x, 0.16f, steel);
        Box(machinery, "Crank riser bracket", riser + Vector3.back * 0.08f, new(0.53f, 0.61f, 0.37f), dark, false);
        Cylinder(machinery, "Cradle hoist torque tube", new(driveX, (Ceiling + axle.y) * 0.5f, driveZ),
            new(0.24f, Ceiling - axle.y, 0.24f), steel);
        foreach (var y in new[] { 2.05f, 3.28f, 4.47f })
            Cylinder(machinery, "Cradle hoist torque tube clamp", new(driveX, y, driveZ),
                new(0.35f, 0.17f, 0.35f), dark);

        crankDriveWheel = Node(machinery, "Cradle crank transmission gear", riser + Vector3.back * 0.18f);
        HingeBar(crankDriveWheel, "Cradle crank transmission hub", Vector3.zero, Vector3.forward, 0.31f, 0.41f, paint);
        for (var i = 0; i < 8; i++)
        {
            var angle = Quaternion.AngleAxis(i * 45f, Vector3.forward);
            Box(crankDriveWheel, "Cradle crank gear tooth", angle * Vector3.up * 0.23f,
                new(0.10f, 0.11f, 0.12f), steel, false).localRotation = angle;
        }
        var railZ = DeckZ - LoadSize.z * 0.5f + 0.23f;
        HingeBar(machinery, "Overhead cradle drum drive", new(0f, BalancedShaftTop - 0.37f, railZ),
            Vector3.right, LoadSize.x + 0.61f, 0.17f, steel);
    }

    private void MoveCrankTransmission(float normalizedHeight)
    {
        if (crankDriveWheel)
            crankDriveWheel!.localRotation = Quaternion.AngleAxis(normalizedHeight * CrankDegreesPerProgress * 1.7f, Vector3.forward);
    }

    internal CrankInput AdvanceCrank(float height, float supportedMass, bool shared)
    {
        if (!crank || !crank.rb || !crank.spawned)
            return new CrankInput(height, 0, 0f);
        var body = crank.rb;
        // The native beam registers input while the gearbox drives the wheel's physics pose.
        if (!body.isKinematic)
            body.isKinematic = true;

        crankTick++;
        var delta = Time.fixedDeltaTime;
        var power = new BalancedCrankPower(crankActor);
        ReadCrankGrip(PhysGrabber.instance, shared, delta, ref power);
        foreach (var holder in crank.playerGrabbing)
            ReadCrankGrip(holder, shared, delta, ref power);
        releasedCrankGrips.Clear();
        foreach (var (holder, grip) in crankGrips)
            if (grip.Tick != crankTick)
                releasedCrankGrips.Add(holder);
        foreach (var holder in releasedCrankGrips)
            crankGrips.Remove(holder);
        crankActor = power.Actor;

        var next = crankDrive.Advance(height, Travel, CrankDegreesPerProgress, supportedMass, power.Strength, delta);
        var axle = machinery.TransformPoint(CrankAxle);
        var rotation = machinery.rotation * Quaternion.AngleAxis(-next * CrankDegreesPerProgress, Vector3.forward);
        // Apply the rigidbody and rendered pose together so the stock beam stays on the moving wheel.
        body.position = axle;
        body.rotation = rotation;
        body.transform.SetPositionAndRotation(axle, rotation);
        return new CrankInput(next, next > height ? crankActor : 0, ShaftRise(crankDrive.BottomImpactSpeed));
    }

    internal void JoltCradleCargo(float impactSpeed) => balance?.JoltCargo(impactSpeed);

    private void ReadCrankGrip(PhysGrabber? holder, bool shared, float delta, ref BalancedCrankPower power)
    {
        if (!holder || !holder.grabbed || holder.grabbedObjectTransform != crank!.transform)
            return;
        var revision = GrabRevision(holder);
        if (!crankGrips.TryGetValue(holder, out var grip) || grip.Revision != revision)
            grip = new CrankGrip { Revision = revision };
        if (grip.Tick == crankTick)
            return;

        var relative = machinery.InverseTransformPoint(holder.physGrabPointPullerPosition) - CrankAxle;
        var clockwise = grip.Sweep.Sample(new BeamPosition(relative.x, relative.y), delta);
        grip.Tick = crankTick;
        crankGrips[holder] = grip;
        if (clockwise)
            power.Add(holder.grabStrength, shared && holder.photonView ? holder.photonView.OwnerActorNr : 0);
    }

    private struct CrankGrip
    {
        internal BalancedCrankSweep Sweep;
        internal int Revision;
        internal int Tick;
    }

    internal readonly record struct CrankInput(float Height, int Actor, float BottomImpactSpeed);
}
