using UnityEngine;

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
    private const float CrankDegreesPerProgress = 1_080f * (BalancedRise / Travel) / Travel;
    private const float EmptyCradleMass = 5f;
    private const float CrankLeverage = 0.11f;
    private PhysGrabObject? crank;
    private Transform? crankDriveWheel;
    private float lastCrankAngle;

    private void BuildBalancedFloor(Material floor, Material paint)
    {
        const float edge = RoomWidth * 0.5f;
        const float openingLeft = -7.20f;
        const float openingRight = -2.25f;
        const float openingNear = -6.38f;
        const float openingFar = -1.49f;
        var pitFront = DeckZ - LoadSize.z * 0.5f - CradleLoadingGap;
        var lining = Material(new Color32(48, 53, 60, 255));
        var railing = Material(new Color32(113, 117, 121, 255));
        var beacon = Material(new Color32(169, 154, 78, 255), true);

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
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * (PitHalfWidth + 0.12f);
            Box(transform, "Pit side wall", new(x, -depth * 0.5f, (pitFront + PitBack) * 0.5f),
                new(0.24f, depth, PitBack - pitFront), lining);
            Guard(new(x, 0f, pitFront + 0.10f), new(x, 0f, PitBack - 0.10f), 4);
            Lamp(new(side * (PitHalfWidth - 0.25f), -1.6f, 3.35f), new Color(1f, 0.73f, 0.43f), 7.5f).intensity = 1.65f;
        }
        LowerWall("Pit rear wall", -PitHalfWidth, PitHalfWidth, PitBack + 0.12f);
        LowerWall("Pit front wall", openingRight, PitHalfWidth, pitFront - 0.12f);
        LowerWall("Ramp alcove front", openingLeft, openingRight, openingNear - 0.12f);
        Box(transform, "Ramp alcove side", new(openingLeft - 0.12f, -depth * 0.5f, (openingNear + pitFront) * 0.5f),
            new(0.24f, depth, pitFront - openingNear), lining);
        Box(transform, "Ramp passage side", new(openingRight + 0.12f, -depth * 0.5f, (openingNear + pitFront) * 0.5f),
            new(0.24f, depth, pitFront - openingNear), lining);

        Guard(new(openingLeft, 0f, openingFar), new(openingRight, 0f, openingFar), 3);
        Guard(new(openingRight, 0f, openingFar), new(openingRight, 0f, RampCenterZ), 2);
        Guard(new(openingLeft, 0f, openingNear), new(RampCenterX + RampInnerRadius, 0f, openingNear), 2);
        Guard(new(RampCenterX + RampInnerRadius, 0f, openingNear), new(RampCenterX + RampInnerRadius, 0f, RampCenterZ), 2);
        Box(transform, "Loading walkway edge stripe", new(0f, 0.01f, pitFront - 0.15f),
            new(PitHalfWidth * 2f, 0.018f, 0.18f), paint, false);
        Lamp(new(-3.78f, -2.8f, -1.65f), new Color(0.80f, 0.96f, 0.64f), 6.5f).intensity = 2.1f;
        Lamp(new(-4.72f, 2.25f, -4.28f), Surfaces.Light, 6f).intensity = 1.55f;
        var exit = Text(transform, "Recovery ramp direction", new(-4.05f, -2.25f, pitFront - 0.05f), new(2.1f, 0.32f), 2.1f);
        exit.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        exit.text = "RAMP UP";
        exit.color = beacon.color;
        BuildSpiralRamp(paint, railing);

        void Floor(string name, float left, float right, float near, float far) =>
            NavigationFloor(ShellBox(name, new((left + right) * 0.5f, -0.09f, (near + far) * 0.5f),
                new(right - left, 0.18f, far - near), floor));

        void LowerWall(string name, float left, float right, float z) =>
            Box(transform, name, new((left + right) * 0.5f, -depth * 0.5f, z),
                new(right - left, depth, 0.24f), lining);

        void Guard(Vector3 from, Vector3 to, int spans)
        {
            Rail(transform, "Walkway guardrail", from, to, 0.91f, railing, overlap: 0f);
            Rail(transform, "Walkway midrail", from, to, 0.45f, railing, overlap: 0f);
            for (var i = 0; i <= spans; i++)
                Box(transform, "Walkway rail post", Vector3.Lerp(from, to, (float)i / spans) + Vector3.up * 0.47f,
                    new(0.08f, 0.94f, 0.08f), railing);
        }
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
            new(0.085f, 0.09f, span.magnitude + overlap), material);
        rail.localRotation = Quaternion.LookRotation(span, Vector3.up);
    }

    private void BuildCrank(Material steel, Material paint, Material dark, bool shared)
    {
        var axle = new Vector3(3.56f, 1.28f, -3.12f);
        Box(machinery, "Crank pedestal", new(axle.x, 0.63f, axle.z + 0.37f), new(0.52f, 1.26f, 0.40f), steel);
        Box(machinery, "Crank gearbox", axle + Vector3.forward * 0.30f, new(0.52f, 0.43f, 0.40f), dark);
        BuildCrankTransmission(axle, steel, paint, dark);
        var wheel = Node(machinery, "Lift crank wheel", axle);
        wheel.gameObject.SetActive(false);
        var body = wheel.gameObject.AddComponent<Rigidbody>();
        body.mass = 1.8f;
        body.useGravity = false;
        body.angularDamping = 1.45f;
        body.maxAngularVelocity = 7f;
        var hinge = wheel.gameObject.AddComponent<HingeJoint>();
        hinge.axis = Vector3.forward;
        hinge.autoConfigureConnectedAnchor = false;
        hinge.connectedAnchor = wheel.position;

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
        if (!crank || !crank.rb || crank.rb.isKinematic)
            return new CrankInput(height, 0);
        var body = crank.rb;
        var held = crank.grabbed || crank.grabbedLocal || crank.playerGrabbing.Exists(holder => holder);
        var angle = (Quaternion.Inverse(machinery.rotation) * body.rotation).eulerAngles.z;
        var clockwise = Mathf.Clamp(-Mathf.DeltaAngle(lastCrankAngle, angle), -40f, 40f);
        var driven = height + (held ? clockwise : Mathf.Min(clockwise, 0f)) / CrankDegreesPerProgress;
        var next = Mathf.Clamp(driven, 0f, Travel);

        var axle = machinery.forward;
        var angularSpeed = Vector3.Dot(body.angularVelocity, axle);
        if ((!held && clockwise > 0f) || !Mathf.Approximately(next, driven))
        {
            angle = -next * CrankDegreesPerProgress;
            body.rotation = machinery.rotation * Quaternion.AngleAxis(angle, Vector3.forward);
        }
        lastCrankAngle = angle;
        if ((angularSpeed < 0f && (!held || next >= Travel)) || (angularSpeed > 0f && next <= 0f))
            body.angularVelocity -= axle * angularSpeed;

        // Gravity back-drives the shaft. Native grab strength supplies the opposing torque.
        if (held || next > 0f)
            body.AddTorque(axle * (Physics.gravity.magnitude * CrankLeverage * (EmptyCradleMass + supportedMass)), ForceMode.Force);
        return new CrankInput(next, shared && held && next > height ? RivalsBridge.Actor(crank) : 0);
    }

    internal readonly record struct CrankInput(float Height, int Actor);
}
