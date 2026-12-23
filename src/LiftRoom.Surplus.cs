using HarmonyLib;
using TMPro;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private readonly List<ReturnOutlet> returns = new();
    private readonly Queue<PhysGrabObject> returnBeltCargo = new();
    private ReturnOutlet? selectedReturn;
    private Transform[] returnTreads = [];
    private float returnBeltPhase;
    internal const int InspectionReturnButton = -2;
    private PhysGrabObject? inspectionConveyorBag;
    private bool inspectionBagCollisions;
    private TextMeshPro? inspectionBeltLabel;
    private const float QuantityTubeSpeed = 8.125f;
    private (Vector3 Point, Quaternion Rotation, float Distance)[] tubePath = [];
    private PhysGrabObject? tubeBag;
    private int tubeNext;
    private float tubeDistance;
    private Vector3 tubeBagCenter;
    private bool tubeBagCollisions;
    private Rigidbody? returningBag;
    private float returnTime;
    private float returnHeight;
    private bool returnDispatched;
    private Rigidbody? surplusCarrier;
    private Transform? surplusTrolley;
    private Transform? surplusHoistCable;
    private Transform? valueChute;
    private PhysicsMaterial? valueSlideMaterial;
    private Transform[] gripperJaws = [];
    private Vector3 carrierTop;
    private Vector3 carrierPickUp;
    private Vector3 carrierFeedStart;
    private Vector3 carrierFeedStop;
    private Vector3 carrierBagCenter;
    private bool carrierBagCollisions;
    private float carrierNominalHalfHeight;
    private float carrierHeightOffset;
    private float gripperJawReach;
    private float gripperGripReach;
    private PhysGrabObject? carrierBag;
    private float carrierTime;
    private bool carrierMoving;
    private bool deckReturning;
    private bool requiredReturnsBuilt;
    private int activeReturnIndex;

    internal void BuildInspectionConveyorReturn()
    {
        var belt = returns[0].Mount;
        var control = Node(belt, "Inspection bag release", new(0.5f, 0.16f, 0.24f));
        var housing = WornMetal(new Color32(55, 61, 54, 255));
        var green = Material(new Color32(32, 114, 73, 255), true);
        Box(control, "Release housing", Vector3.zero, new(0.32f, 0.25f, 0.16f), housing, false);
        var button = Box(control, "Release inspection bag button", new(0f, 0f, 0.10f),
            new(0.24f, 0.17f, 0.05f), green).GetComponent<Collider>();
        ExtractionButton.Add(button, InspectionReturnButton);
        inspectionBeltLabel = Text(control, "Release label", new(0f, 0.23f, 0.13f), new(0.70f, 0.15f), 1.5f);
        inspectionBeltLabel.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        inspectionBeltLabel.text = "RELEASE BAG";
    }

    internal void ReleaseInspectionConveyorBag()
    {
        var bag = inspectionConveyorBag;
        if (!bag || !bag!.rb)
            return;
        inspectionConveyorBag = null;
        bag.rb.position = returns[0].Spawn.position;
        ReleaseBagGuide(bag, inspectionBagCollisions);
        returnBeltCargo.Enqueue(bag);
        if (inspectionBeltLabel)
            inspectionBeltLabel!.text = "BAG DISPATCHED";
    }

    private Transform TramSurplusSpawn { get; set; } = null!;
    internal bool ReturnsOnDeck => roomKind is ExtractionKind.Balanced or ExtractionKind.Weighted;
    internal bool ReturnedDeck { get; private set; }
    internal float ReturnDeckHeight => returnHeight;
    internal float ReturnHatch => Mathf.Clamp01(returnTime * 2.9f);

    internal void BuildRequiredReturns()
    {
        if (requiredReturnsBuilt)
            return;
        requiredReturnsBuilt = true;
        var diameter = BigBagDiameter();
        var metal = WornMetal(new Color32(91, 87, 78, 255));
        var dark = WornMetal(new Color32(32, 30, 32, 255));
        if (roomKind == ExtractionKind.Gilded)
        {
            var gold = WornMetal(new Color32(172, 123, 42, 255));
            AddIris(new(-6.91f, 1.25f, -1.75f), Vector3.right, diameter, gold, dark);
            AddIris(new(6.91f, 3.35f, -0.50f), Vector3.left, diameter, gold, dark);
            AddIris(new(-2.15f, 2.55f, 6.91f), Vector3.back, diameter, gold, dark);
            AddIris(new(3.55f, 1.55f, 6.91f), Vector3.back, diameter, gold, dark);
        }
        else if (roomKind == ExtractionKind.ConveyorChutes)
        {
            var root = Node(machinery, "Surplus wall return", new(7.05f, 0.82f + diameter * 0.5f, -2.06f));
            root.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            Box(root, "Recessed bag opening", Vector3.zero, new(diameter, diameter, 0.12f), dark, false);
            var lip = -diameter * 0.5f;
            Box(root, "Short return belt", new(0f, lip, 0.53f), new(diameter, 0.12f, 1.04f), metal);
            returnTreads = new Transform[6];
            for (var i = 0; i < returnTreads.Length; i++)
                returnTreads[i] = Box(root, "Return belt tread", new(0f, lip + 0.062f, 0.13f + i * 0.16f),
                    new(diameter - 0.08f, 0.012f, 0.05f), dark, false).transform;
            foreach (var side in new[] { -1, 1 })
                Box(root, "Bag opening jamb", new(side * (diameter * 0.5f + 0.07f), 0f, 0f), new(0.13f, diameter + 0.22f, 0.18f), metal);
            Box(root, "Bag opening header", new(0f, diameter * 0.5f + 0.08f, 0f), new(diameter + 0.28f, 0.14f, 0.18f), metal);
            returns.Add(new ReturnOutlet(root, Node(root, "Surplus spawn", new(0f, 0.05f, 0.20f)), []));
        }
        else if (roomKind == ExtractionKind.Quantity)
            BuildQuantityReturn(diameter, metal);
        else if (roomKind == ExtractionKind.ValuePrecision)
            BuildValueChute(diameter, metal);
        else if (roomKind == ExtractionKind.WeightPrecision)
            BuildWeightGripper(diameter, metal);
    }

    private void BuildValueChute(float diameter, Material metal)
    {
        var brass = WornMetal(new Color32(163, 131, 80, 255));
        var glass = CabinetGlass();
        glass.color = new Color(0.59f, 0.82f, 0.74f, 0.27f);
        // Leave the nearby cart bay on its own approach, ahead of the glass pickup.
        const float z = 6.04f;
        var upper = new Vector3(-BackWallFace, 3.32f, z);
        var lower = new Vector3(-4.52f, 0.44f, z);
        var span = diameter + 0.26f;
        var clearHeight = diameter + 0.12f;
        var length = Vector3.Distance(upper, lower);
        var shadow = DarkPassageMaterial();
        var halfMouth = span * 0.5f;
        var mouthFloor = upper.y - 0.19f;
        var mouthCeiling = upper.y + clearHeight;
        var wall = valueFeedWall!;
        wall.gameObject.SetActive(false);
        var wallX = wall.localPosition.x;
        var left = z - halfMouth;
        var right = z + halfMouth;
        ShellBox("Side wall before bag feed", new(wallX, Ceiling * 0.5f, (left - 7.5f) * 0.5f),
            new(0.30f, Ceiling, left + 7.5f), Surfaces.Wall);
        ShellBox("Side wall beyond bag feed", new(wallX, Ceiling * 0.5f, (7.5f + right) * 0.5f),
            new(0.30f, Ceiling, 7.5f - right), Surfaces.Wall);
        ShellBox("Side wall below bag feed", new(wallX, mouthFloor * 0.5f, z),
            new(0.30f, mouthFloor, span), Surfaces.Wall);
        ShellBox("Side wall above bag feed", new(wallX, (mouthCeiling + Ceiling) * 0.5f, z),
            new(0.30f, Ceiling - mouthCeiling, span), Surfaces.Wall);
        var mouth = Node(machinery, "Recessed wall bag inlet", new(-BackWallFace, (mouthFloor + mouthCeiling) * 0.5f, z));
        var mouthHeight = mouthCeiling - mouthFloor;
        Box(mouth, "Black feeder backing", new(-0.24f, 0f, 0f), new(0.08f, mouthHeight, span), shadow);
        foreach (var side in new[] { -1, 1 })
        {
            Box(mouth, "Recessed brass jamb", new(0.10f, 0f, side * (halfMouth + 0.055f)),
                new(0.68f, mouthHeight + 0.18f, 0.12f), brass, false);
            Box(mouth, "Recessed brass lintel", new(0.10f, side * (mouthHeight * 0.5f + 0.035f), 0f),
                new(0.68f, 0.12f, span), brass, false);
        }
        var chute = valueChute = Node(machinery, "Surplus glass chute", upper);
        chute.localRotation = Quaternion.LookRotation(lower - upper, Vector3.up);
        var feedLength = diameter + 0.37f;
        // Stop the sloping glass above the landing so its lower corner cannot overhang the manual pull path.
        var guideLength = length - clearHeight * 1.02f;
        Box(chute, "Wall feeder canopy", new(0f, clearHeight, feedLength * 0.5f),
            new(span + 0.20f, 0.14f, feedLength), brass, false);
        foreach (var side in new[] { -1, 1 })
        {
            var edge = side * (span * 0.5f + 0.045f);
            Box(chute, "Wall feeder casing", new(edge, clearHeight * 0.5f, feedLength * 0.5f),
                new(0.12f, clearHeight, feedLength), brass, false);
            Box(chute, "Safety glass side", new(edge, clearHeight * 0.34f, guideLength * 0.5f),
                new(0.065f, clearHeight * 0.68f, guideLength), glass);
            Box(chute, "Brass glass rail", new(edge, clearHeight * 0.69f, (guideLength + feedLength) * 0.5f),
                new(0.085f, 0.085f, guideLength - feedLength), brass, false);
            Box(chute, "Feeder mouth upright", new(edge, clearHeight * 0.51f, feedLength),
                new(0.15f, clearHeight + 0.08f, 0.16f), brass, false);
        }
        Box(chute, "Feeder mouth header", new(0f, clearHeight, feedLength),
            new(span + 0.24f, 0.16f, 0.16f), brass, false);
        // The same floor supports the bag inside the feeder and behind the safety glass.
        valueSlideMaterial = new PhysicsMaterial("Surplus slide")
        {
            staticFriction = 0.12f,
            dynamicFriction = 0.10f,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };
        Box(chute, "Sloped bag guide", new(0f, -0.065f, length * 0.5f),
            new(span + 0.13f, 0.13f, length), metal).GetComponent<Collider>().sharedMaterial = valueSlideMaterial;

        var trayEnd = new Vector3(-2.57f, 0.065f, z);
        var trayLength = trayEnd.x - lower.x + 0.08f;
        var tray = Node(machinery, "Open surplus pickup", new((lower.x + trayEnd.x - 0.08f) * 0.5f, trayEnd.y, z));
        var runout = Box(tray, "Pickup bed", new(0f, (lower.y - trayEnd.y) * 0.5f - 0.065f, 0f),
            new(trayLength, 0.13f, span + 0.14f), metal);
        runout.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(lower.y - trayEnd.y, trayEnd.x - lower.x) * Mathf.Rad2Deg);
        runout.GetComponent<Collider>().sharedMaterial = valueSlideMaterial;
        Box(tray, "Pickup end stop", new(trayLength * 0.5f, 0.27f, 0f),
            new(0.13f, 0.54f, span + 0.20f), brass);
        Box(tray, "Pickup back stop", new(0f, 0.30f, span * 0.5f + 0.08f),
            new(trayLength, 0.60f, 0.10f), brass);
        Lamp(new(-4.88f, 2.37f, z - 0.31f), new Color(0.52f, 0.93f, 0.76f), 3.6f, machinery).intensity = 1.22f;

        // The tied end stays uphill, and gravity moves the physical bag from the feed.
        var spawn = Node(chute, "Concealed surplus spawn", new(0f, diameter * 0.5f, diameter * 0.61f));
        spawn.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        returns.Add(new ReturnOutlet(chute, spawn, []));
    }

    private void BuildWeightGripper(float diameter, Material metal)
    {
        carrierNominalHalfHeight = diameter * 0.5f;
        gripperJawReach = diameter * 0.46f;
        gripperGripReach = gripperJawReach;
        var steel = WornMetal(new Color32(92, 116, 134, 255));
        var brace = WornMetal(new Color32(129, 139, 149, 255));
        const float feedZ = 5.74f;
        var x = WeightCartPickup.x;
        carrierTop = new Vector3(x, 3.69f, feedZ);
        carrierPickUp = new Vector3(x, carrierTop.y, WeightCartPickup.z);
        var railLength = feedZ - carrierPickUp.z;
        Box(machinery, "Blue-gray return rail", new(x, 4.62f, (feedZ + carrierPickUp.z) * 0.5f),
            new(0.31f, 0.24f, railLength + 0.82f), steel);
        foreach (var station in new[] { 0.02f, 0.34f, 0.66f, 0.98f })
            Box(machinery, "Rail bracket", new(x, 4.82f, Mathf.Lerp(feedZ, carrierPickUp.z, station)),
                new(0.45f, 0.32f, 0.19f), brace);
        surplusTrolley = Node(machinery, "Return trolley", new(x, 4.46f, feedZ));
        surplusTrolley.localRotation = Quaternion.Euler(0f, 90f, 0f);
        Box(surplusTrolley, "Rail trolley body", Vector3.zero, new(0.63f, 0.24f, 0.47f), steel, false);
        foreach (var side in new[] { -1, 1 })
            Box(surplusTrolley, "Trolley wheel housing", new(side * 0.23f, 0.16f, 0f), new(0.17f, 0.18f, 0.40f), brace, false);
        surplusHoistCable = Box(machinery, "Gripper hoist cable", Vector3.zero, new(0.055f, 1f, 0.055f), metal, false).transform;
        PositionSurplusHoist(carrierTop);
        var claw = Node(machinery, "Return gripper", carrierTop);
        Box(claw, "Gripper gearbox", new(0f, 0.07f, 0f), new(0.48f, 0.19f, 0.36f), steel, false);
        Box(claw, "Sliding jaw guide", new(0f, 0.007f, 0f), new(diameter + 0.16f, 0.09f, 0.18f), steel, false);
        Box(claw, "Gripper shank", new(0f, 0.22f, 0f), new(0.12f, 0.24f, 0.13f), metal, false);
        gripperJaws = new Transform[2];
        for (var i = 0; i < gripperJaws.Length; i++)
        {
            var side = 2 * i - 1;
            var jaw = Node(claw, "Gripper jaw pivot", new(side * gripperJawReach, -0.015f, 0f));
            gripperJaws[i] = jaw;
            Box(jaw, "Gripper jaw", Vector3.down * 0.20f, new(0.105f, 0.48f, 0.13f), brace, false);
            Box(jaw, "Gripper shoe", Vector3.down * 0.40f, new(0.19f, 0.095f, 0.19f), metal, false);
        }
        OpenGripper(1f);

        var feedHeight = carrierTop.y - 0.64f;
        var feeder = Node(machinery, "Weight surplus wall feeder", new(carrierTop.x, feedHeight, 6.95f));
        var span = diameter + 0.19f;
        var shelfHeight = -diameter * 0.5f - 0.045f;
        Box(feeder, "Feed shelf", new(0f, shelfHeight, -0.62f), new(span, 0.13f, 1.37f), steel, false);
        Box(feeder, "Recessed feeder back", new(0f, 0.035f, 0.20f), new(span, span, 0.12f), metal, false);
        Box(feeder, "Feeder canopy", new(0f, span * 0.5f, -0.04f), new(span + 0.16f, 0.14f, 0.62f), steel, false);
        foreach (var side in new[] { -1, 1 })
            Box(feeder, "Feeder jamb", new(side * span * 0.5f, .02f, -0.06f),
                new(0.13f, span, 0.59f), brace, false);
        carrierFeedStart = feeder.localPosition;
        carrierFeedStop = new Vector3(x, feedHeight, feedZ);

        Box(machinery, "Bag pickup mat", new(x, 0.022f, carrierPickUp.z), new(diameter + 0.44f, 0.044f, diameter + 0.44f), steel);
        surplusCarrier = claw.gameObject.AddComponent<Rigidbody>();
        surplusCarrier.isKinematic = true;
        surplusCarrier.useGravity = false;
        returns.Add(new ReturnOutlet(feeder, Node(feeder, "Gripper bag spawn", Vector3.zero), []));
    }

    private void OpenGripper(float amount)
    {
        for (var i = 0; i < gripperJaws.Length; i++)
        {
            var side = 2 * i - 1;
            gripperJaws[i].localPosition = new Vector3(side * Mathf.Lerp(gripperGripReach, gripperJawReach, amount), -0.015f, 0f);
            gripperJaws[i].localRotation = Quaternion.Euler(0f, 0f, side * Mathf.Lerp(-17f, 28f, amount));
        }
    }

    private void PositionSurplusHoist(Vector3 claw)
    {
        var trolley = surplusTrolley!.localPosition;
        trolley.x = claw.x;
        trolley.z = claw.z;
        surplusTrolley.localPosition = trolley;
        var lower = claw.y + 0.28f;
        var cable = surplusHoistCable!;
        cable.localPosition = new Vector3(trolley.x, (trolley.y + lower) * 0.5f, trolley.z);
        cable.localScale = new Vector3(0.055f, trolley.y - lower, 0.055f);
    }

    private void BuildQuantityReturn(float diameter, Material trim)
    {
        const float arcRadius = 1.05f;
        const float tubeHeight = 4.24f;
        var outletZ = QuantityCartPickup.z;
        var outletX = QuantityCartPickup.x;
        Vector3[] bends = [new(-5.55f, tubeHeight, 5.35f), new(-5.65f, tubeHeight, 0.40f),
            new(-5.47f, tubeHeight, -3.52f), new(-4.33f, tubeHeight, -4.62f),
            new(-2.57f, tubeHeight, -4.90f), new(2.85f, tubeHeight, -4.90f),
            new(4.62f, tubeHeight, -4.10f), new(outletX, tubeHeight, -2.55f),
            new(outletX, tubeHeight, outletZ - arcRadius)];
        var points = new List<Vector3>();
        for (var section = 0; section < bends.Length - 1; section++)
        {
            var a = bends[Mathf.Max(0, section - 1)];
            var b = bends[section];
            var c = bends[section + 1];
            var d = bends[Mathf.Min(bends.Length - 1, section + 2)];
            for (var step = 0; step < 8; step++)
            {
                var t = step / 8f;
                points.Add((2f * b + (-a + c) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) +
                    (-a + 3f * b - 3f * c + d) * (t * t * t)) * 0.5f);
            }
        }
        // The long elbow turns through a quarter circle before the vertical mouth.
        for (var step = 0; step <= 12; step++)
        {
            var angle = Mathf.PI * 0.5f * step / 12f;
            points.Add(new(outletX, tubeHeight - arcRadius + arcRadius * Mathf.Cos(angle),
                outletZ - arcRadius + arcRadius * Mathf.Sin(angle)));
        }
        points.Add(new(outletX, 3.10f, outletZ));
        var inlet = points[0];
        var inletDirection = (points[1] - inlet).normalized;
        var wall = inlet + inletDirection * ((BackWallFace - inlet.z) / inletDirection.z);
        // Leave room behind the bag for its tied end while the casing hides the stock spawn.
        var spawn = wall + inletDirection * (diameter * 0.6f);
        points.InsertRange(0, [wall, spawn]);
        const int glassStart = 2;
        tubePath = new (Vector3, Quaternion, float)[points.Count - 1];
        var rotation = Quaternion.identity;
        var distance = 0f;
        const int sides = 20;
        // Clear the bag's corners as it turns through the enclosed bends.
        var radius = diameter * 0.65f;
        var vertices = new Vector3[points.Count * sides];
        var feederIndices = new List<int>();
        var glassIndices = new List<int>();
        var right = Vector3.Cross(Vector3.up, points[1] - points[0]).normalized;
        for (var ring = 0; ring < points.Count; ring++)
        {
            var tangent = (points[Mathf.Min(ring + 1, points.Count - 1)] - points[Mathf.Max(ring - 1, 0)]).normalized;
            // The tied end of the native bag is local +Y. Transport the roll smoothly around the bends.
            rotation = Quaternion.FromToRotation(rotation * Vector3.up, -tangent) * rotation;
            if (ring > 1)
                distance += Vector3.Distance(points[ring - 1], points[ring]);
            if (ring > 0)
                tubePath[ring - 1] = (points[ring], rotation, distance);
            right = Vector3.ProjectOnPlane(right, tangent).normalized;
            var up = Vector3.Cross(tangent, right);
            var indices = ring <= glassStart ? feederIndices : glassIndices;
            for (var side = 0; side < sides; side++)
            {
                var angle = side * (2f * Mathf.PI / sides);
                var a = ring * sides + side;
                vertices[a] = points[ring] + radius * (right * Mathf.Cos(angle) + up * Mathf.Sin(angle));
                if (ring == 0)
                    continue;
                var next = ring * sides + (side + 1) % sides;
                indices.AddRange([a, a - sides, next, next, a - sides, next - sides]);
            }
        }
        var mesh = new Mesh { name = "Quantity returns tube", vertices = vertices, subMeshCount = 2 };
        mesh.SetTriangles(feederIndices, 0, false);
        mesh.SetTriangles(glassIndices, 1, false);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        machineryMeshes.Add(mesh);
        var glass = CabinetGlass();
        glass.color = new Color(0.54f, 0.75f, 0.79f, 0.18f);
        glass.SetFloat("_Glossiness", 0.32f);
        // The return motor guides the bag. Keep the door sweep and cargo aisle free of tube colliders.
        MeshPart(machinery, "Surplus duct and slide", Vector3.zero, mesh, trim)
            .GetComponent<MeshRenderer>().sharedMaterials = [trim, glass];
        var collarMesh = RingMesh("Slide collar", radius + 0.014f, radius + 0.014f, 0.038f);
        foreach (var ring in new[] { glassStart, glassStart + 11, glassStart + 22, glassStart + 32,
            glassStart + 45, glassStart + 57, points.Count - 1 })
        {
            var name = ring == glassStart ? "Tube inlet flange" : ring == points.Count - 1 ? "Open vertical outlet rim" : "Slide collar";
            var collar = MeshPart(machinery, name, points[ring], collarMesh, trim);
            var direction = (points[Mathf.Min(ring + 1, points.Count - 1)] - points[Mathf.Max(ring - 1, 0)]).normalized;
            collar.localRotation = Quaternion.FromToRotation(Vector3.forward, direction);
        }
        var flange = radius * 2f + 0.14f;
        var mount = Box(machinery, "Feeder bulkhead flange", wall - Vector3.forward * 0.025f,
            new(flange, flange, 0.10f), trim, false).transform;
        var shadow = Cylinder(machinery, "Inset feeder darkness", wall - Vector3.forward * 0.085f,
            new(radius * 2f, 0.02f, radius * 2f), DarkPassageMaterial());
        shadow.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shadow.GetComponent<Collider>().enabled = false;
        var source = Node(machinery, "Quantity bag spawn", spawn);
        source.localRotation = Quaternion.LookRotation(inletDirection);
        returns.Add(new ReturnOutlet(mount, source, []));
    }

    private void AddIris(Vector3 position, Vector3 direction, float diameter, Material edge, Material dark)
    {
        var mount = Node(machinery, "Surplus wall iris", position);
        mount.localRotation = Quaternion.LookRotation(direction, Vector3.up);
        var radius = diameter * 0.5f;
        MeshPart(mount, "Bronze iris ring", Vector3.back * 0.025f,
            RingMesh("Bag return ring", radius + 0.095f, radius + 0.095f, 0.06f), edge);
        var throat = Cylinder(mount, "Recessed iris throat", new(0f, 0f, -0.095f), new(diameter, 0.10f, diameter), dark);
        throat.localRotation = Quaternion.Euler(90f, 0f, 0f);
        throat.GetComponent<Collider>().enabled = false;
        var blades = new Transform[8];
        for (var i = 0; i < blades.Length; i++)
        {
            var hinge = Node(mount, "Iris leaf pivot", Vector3.zero);
            hinge.localRotation = Quaternion.AngleAxis(i * 45f, Vector3.forward);
            var leaf = Node(hinge, "Wall iris leaf", Vector3.zero);
            Box(leaf, "Bronze shutter leaf", new(radius * 0.48f, 0f, 0.015f), new(radius * 0.96f, radius * 0.68f, 0.075f), edge, false)
                .localRotation = Quaternion.Euler(0f, 0f, -20f);
            blades[i] = leaf;
        }
        returns.Add(new ReturnOutlet(mount, Node(mount, "Surplus spawn", new(0f, 0f, radius * 0.52f)), blades));
    }

    private static float BigBagDiameter()
    {
        var prefab = AssetManager.instance ?
            AccessTools.Field(typeof(AssetManager), "surplusValuableBig").GetValue(AssetManager.instance) as GameObject : null;
        if (!prefab)
            return 1.15f;
        var size = 0f;
        foreach (var shape in prefab!.GetComponentsInChildren<Collider>(true))
        {
            if (!shape.enabled || shape.isTrigger)
                continue;
            var local = shape switch
            {
                BoxCollider box => box.size,
                SphereCollider sphere => Vector3.one * (2f * sphere.radius),
                CapsuleCollider capsule => Vector3.one * Mathf.Max(capsule.height, 2f * capsule.radius),
                MeshCollider mesh when mesh.sharedMesh => mesh.sharedMesh.bounds.size,
                _ => Vector3.zero
            };
            var scaled = Vector3.Scale(local, shape.transform.lossyScale);
            size = Mathf.Max(size, Mathf.Abs(scaled.x), Mathf.Abs(scaled.y), Mathf.Abs(scaled.z));
        }
        return Mathf.Max(0.85f, size + 0.18f);
    }

    internal Transform ArmSurplusReturn(int outletIndex)
    {
        if (roomKind == ExtractionKind.Expiring)
            return TramSurplusSpawn;
        if (ReturnsOnDeck)
            return Node(LoadFrame, "Surplus spawn", Vector3.up * 0.42f);
        activeReturnIndex = outletIndex;
        var outlet = returns[outletIndex];
        selectedReturn = outlet;
        returnTime = 0f;
        returnDispatched = false;
        GetComponent<RivalsLiftNetwork>()?.SendSurplusAnimation(outletIndex, launched: false);
        return outlet.Spawn;
    }

    internal void ObserveSurplusAnimation(int index, bool launched)
    {
        if (index < 0 || index >= returns.Count)
            return;
        selectedReturn = returns[index];
        returnTime = 0f;
        returnDispatched = launched;
        if (launched && surplusCarrier)
        {
            carrierMoving = true;
            carrierTime = 0f;
        }
    }

    internal int SurplusOutletCount => Mathf.Max(1, returns.Count);

    internal Vector3 SurplusVelocity(Transform outlet) => roomKind switch
    {
        ExtractionKind.Gilded => outlet.forward * 5.2f + Vector3.up * 1.65f,
        ExtractionKind.ConveyorChutes => outlet.forward * 0.85f,
        _ => Vector3.zero
    };

    internal void DeliverSurplusBag(PhysGrabObject bag, Transform outlet, int actor = 0)
    {
        if (bag)
            StartCoroutine(DeliverWhenSpawned(bag, outlet, actor));
    }

    private void StartDeckReturn(Rigidbody? bag)
    {
        returningBag = bag;
        deckReturning = true;
        ReturnedDeck = true;
        returnTime = 0f;
        returnHeight = Travel;
        deckCollider.enabled = true;
    }

    private void ReleaseIssuedBag(PhysGrabObject bag, Transform outlet, CartReturn? delivery, bool inspectionTest = false)
    {
        var parkedCart = CartAtPickup(delivery);
        bag.rb.position = outlet.position;
        bag.rb.angularVelocity = Vector3.zero;
        if (selectedReturn is not null)
        {
            returnDispatched = true;
            returnTime = 0f;
            GetComponent<RivalsLiftNetwork>()?.SendSurplusAnimation(activeReturnIndex, launched: true);
        }
        if (ReturnsOnDeck && !inspectionTest)
        {
            if (delivery is null)
                StartDeckReturn(bag.rb);
            else
            {
                var pickup = machinery.InverseTransformPoint(parkedCart ? BasketOpening(parkedCart!) : LoadFrame.position);
                pickup.y = HatchPlane + 0.36f;
                bag.rb.position = machinery.TransformPoint(pickup);
                bag.OverrideIndestructible(1.35f);
            }
        }
        else if (roomKind == ExtractionKind.ConveyorChutes)
        {
            if (inspectionBeltLabel && !inspectionTest)
            {
                inspectionConveyorBag = bag;
                BeginBagGuide(bag, out inspectionBagCollisions, out _);
                bag.rb.position = outlet.position - outlet.forward * 0.63f;
                inspectionBeltLabel!.text = "RELEASE BAG";
                return;
            }
            returnBeltCargo.Enqueue(bag);
        }
        else if (roomKind == ExtractionKind.Quantity)
        {
            StartQuantityTube(bag);
            return;
        }
        else if (roomKind == ExtractionKind.Expiring)
        {
            StartCoroutine(DeliverTramBag(bag, outlet, delivery, inspectionTest));
            return;
        }
        else if (valueChute)
        {
            bag.Teleport(outlet.position, outlet.rotation);
            bag.OverrideIndestructible(1.65f);
            bag.rb.linearVelocity = Vector3.zero;
            bag.rb.WakeUp();
            return;
        }
        else if (surplusCarrier)
        {
            carrierBag = bag;
            carrierMoving = true;
            carrierTime = 0f;
            carrierBagCenter = BeginBagGuide(bag, out carrierBagCollisions, out var size);
            carrierHeightOffset = size.y * 0.5f - carrierNominalHalfHeight;
            gripperGripReach = Mathf.Min(gripperJawReach, size.x * 0.5f + 0.11f);
            bag.rb.rotation = machinery.rotation;
            bag.rb.position = machinery.TransformPoint(carrierFeedStart + Vector3.up * carrierHeightOffset) -
                bag.rb.rotation * carrierBagCenter;
            return;
        }
        if (!bag.rb.isKinematic)
        {
            bag.rb.linearVelocity = SurplusVelocity(outlet);
            bag.rb.WakeUp();
        }
    }

    private const float TramBagSpeed = 5.8f;
    // Three degrees adds less than 0.10 m of sideways travel at the tunnel mouth.
    private const float TramBagMaxYaw = 3f;

    private static float SampleTramBagYaw() => UnityEngine.Random.Range(-TramBagMaxYaw, TramBagMaxYaw);

    private static Vector3 TramBagHeading(Transform outlet, float yaw) =>
        Quaternion.AngleAxis(yaw, outlet.up) * outlet.forward;

    private System.Collections.IEnumerator DeliverTramBag(PhysGrabObject bag, Transform outlet, CartReturn? delivery,
        bool inspectionTest)
    {
        var center = BeginBagGuide(bag, out var collisions, out _);
        var body = bag.rb;
        body.position = outlet.position - body.rotation * center;
        while (bag && !inspectionTest && tramCars.Any(car => car.Frame.gameObject.activeSelf))
        {
            bag.OverrideGrabDisable(0.12f);
            yield return new WaitForFixedUpdate();
        }

        // The payout owner chooses the heading once. The real bag follows it through the opening.
        var heading = TramBagHeading(outlet, SampleTramBagYaw());
        var clearanceDistance = outlet.localPosition.x - 5.85f;
        var clear = outlet.position + heading * (clearanceDistance / Vector3.Dot(heading, outlet.forward));
        var position = outlet.position;
        while (bag && position != clear)
        {
            position = Vector3.MoveTowards(position, clear, TramBagSpeed * Time.fixedDeltaTime);
            bag.OverrideGrabDisable(0.12f);
            body.MovePosition(position - body.rotation * center);
            yield return new WaitForFixedUpdate();
        }
        if (!bag)
            yield break;

        ReleaseBagGuide(bag, collisions);
        var parked = inspectionTest ? FindInspectionCart(cartBay!.position) : CartAtPickup(delivery);
        var velocity = heading * TramBagSpeed + Vector3.up * 2.15f;
        if (parked)
        {
            const float flightTime = 0.68f;
            var target = BasketOpening(parked!) + Vector3.up * 0.10f;
            velocity = (target - body.position) / flightTime - Physics.gravity * (flightTime * 0.5f);
        }
        body.linearVelocity = velocity;
    }

    private System.Collections.IEnumerator DeliverWhenSpawned(PhysGrabObject bag, Transform outlet, int actor)
    {
        var until = Time.time + 1.5f;
        do
        {
            yield return new WaitForFixedUpdate();
        }
        while (bag && (!bag.rb || bag.rb.isKinematic || !ValuableData.TryRead(bag, out _)) && Time.time < until);
        if (!bag || !bag.rb || !outlet)
            yield break;
        var delivery = CartForBag(actor);
        if (delivery is not null)
        {
            delivery.BagAssigned = true;
            if (!delivery.Delivered)
            {
                var body = bag.rb;
                var collisions = body.detectCollisions;
                body.isKinematic = true;
                body.detectCollisions = false;
                var untilReturned = Time.time + 12f;
                while (bag && bag.rb && !delivery.Delivered && Time.time < untilReturned)
                {
                    bag.OverrideGrabDisable(0.12f);
                    yield return new WaitForFixedUpdate();
                }
                ReleaseBagGuide(bag, collisions);
            }
        }
        if (bag && bag.rb && outlet)
            ReleaseIssuedBag(bag, outlet, delivery);
    }

    internal void EnableReturnDeck() => deckCollider.enabled = true;

    private void StartQuantityTube(PhysGrabObject bag)
    {
        ReleaseQuantityTube();
        tubeBag = bag;
        tubeNext = 1;
        tubeDistance = 0f;
        tubeBagCenter = BeginBagGuide(bag, out tubeBagCollisions, out _);
        var body = bag.rb;
        body.rotation = machinery.rotation * tubePath[0].Rotation;
        body.position = machinery.TransformPoint(tubePath[0].Point) - body.rotation * tubeBagCenter;
    }

    private static Vector3 BeginBagGuide(PhysGrabObject bag, out bool collisions, out Vector3 size)
    {
        var body = bag.rb;
        collisions = body.detectCollisions;
        var shapes = bag.GetComponentsInChildren<Collider>()
            .Where(shape => shape.enabled && !shape.isTrigger && shape.attachedRigidbody == body).ToArray();
        var bounds = new Bounds(body.worldCenterOfMass, Vector3.zero);
        if (shapes.Length > 0)
        {
            bounds = shapes[0].bounds;
            foreach (var shape in shapes.Skip(1))
                bounds.Encapsulate(shape.bounds);
        }
        var center = Quaternion.Inverse(body.rotation) * (bounds.center - body.transform.position);
        size = bounds.size;
        bag.OverrideGrabDisable(0.12f);
        body.isKinematic = true;
        body.detectCollisions = false;
        return center;
    }

    private void MoveQuantityTube(float delta)
    {
        if (!tubeBag || !tubeBag!.rb)
            return;
        tubeDistance += QuantityTubeSpeed * delta;
        while (tubeNext < tubePath.Length && tubeDistance >= tubePath[tubeNext].Distance)
            tubeNext++;
        var body = tubeBag.rb;
        if (tubeNext == tubePath.Length)
        {
            var exit = tubePath[^1];
            body.rotation = machinery.rotation * exit.Rotation;
            body.position = machinery.TransformPoint(exit.Point) - body.rotation * tubeBagCenter;
            ReleaseQuantityTube();
            body.linearVelocity = -machinery.up * 0.90f;
            return;
        }
        var from = tubePath[tubeNext - 1];
        var to = tubePath[tubeNext];
        var along = Mathf.InverseLerp(from.Distance, to.Distance, tubeDistance);
        var rotation = machinery.rotation * Quaternion.Slerp(from.Rotation, to.Rotation, along);
        tubeBag.OverrideGrabDisable(0.12f);
        body.MoveRotation(rotation);
        body.MovePosition(machinery.TransformPoint(Vector3.Lerp(from.Point, to.Point, along)) - rotation * tubeBagCenter);
    }

    private void ReleaseQuantityTube()
    {
        ReleaseBagGuide(tubeBag, tubeBagCollisions);
        tubeBag = null;
    }

    private static void ReleaseBagGuide(PhysGrabObject? bag, bool collisions)
    {
        if (!bag || !bag!.rb)
            return;
        bag.OverrideIndestructible(1.35f);
        bag.rb.detectCollisions = collisions;
        bag.rb.isKinematic = false;
        bag.rb.WakeUp();
    }

    private void MoveWeightGripper()
    {
        const float feedEnd = 0.58f;
        const float reachEnd = 1.00f;
        const float gripEnd = 1.24f;
        const float liftEnd = 1.65f;
        const float acrossEnd = 4.65f;
        const float releaseAt = 4.88f;
        const float homeAt = 7.20f;
        var gripHeight = carrierTop.y - 0.28f + carrierHeightOffset;
        var lowered = Mathf.InverseLerp(feedEnd, reachEnd, carrierTime) - Mathf.InverseLerp(gripEnd, liftEnd, carrierTime);
        var extension = Mathf.InverseLerp(liftEnd, acrossEnd, carrierTime) - Mathf.InverseLerp(releaseAt, homeAt, carrierTime);
        var claw = Vector3.Lerp(carrierTop, carrierPickUp, Mathf.SmoothStep(0f, 1f, extension));
        claw.y = Mathf.SmoothStep(carrierTop.y, gripHeight, lowered);
        var closed = Mathf.InverseLerp(reachEnd, gripEnd, carrierTime) - Mathf.InverseLerp(acrossEnd, releaseAt, carrierTime);
        OpenGripper(1f - closed);
        PositionSurplusHoist(claw);
        surplusCarrier!.MovePosition(machinery.TransformPoint(claw));
        var feed = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, feedEnd, carrierTime));
        var at = Vector3.Lerp(carrierFeedStart, carrierFeedStop, feed) + Vector3.up * carrierHeightOffset;
        if (carrierTime >= gripEnd)
            at += claw - new Vector3(carrierTop.x, gripHeight, carrierTop.z);
        GuideCarrierBag(at, carrierTime >= releaseAt);
        if (carrierTime >= homeAt)
            carrierMoving = false;
    }

    private void GuideCarrierBag(Vector3 localPosition, bool release)
    {
        if (!carrierBag || !carrierBag!.rb)
            return;
        var body = carrierBag.rb;
        var position = machinery.TransformPoint(localPosition) - body.rotation * carrierBagCenter;
        if (!release)
        {
            carrierBag.OverrideGrabDisable(0.12f);
            body.MovePosition(position);
            return;
        }
        body.position = position;
        ReleaseBagGuide(carrierBag, carrierBagCollisions);
        body.linearVelocity = Vector3.zero;
        carrierBag = null;
    }

    private void FixedUpdate()
    {
        var delta = Time.fixedDeltaTime;
        if (carrierMoving && surplusCarrier)
        {
            carrierTime += delta;
            MoveWeightGripper();
        }
        MoveQuantityTube(delta);
        if (selectedReturn is { } outlet)
        {
            returnTime += delta;
            var opened = returnDispatched ? Mathf.Clamp01((2.45f - returnTime) * 3.8f) : Mathf.Clamp01(returnTime * 3.8f);
            foreach (var blade in outlet.Blades)
            {
                blade.localPosition = Vector3.right * (opened * 0.38f);
                blade.localRotation = Quaternion.AngleAxis(62f * opened, Vector3.forward);
            }
            if (returnDispatched && returnTime >= 2.45f || returnTime >= 12f)
                selectedReturn = null;
        }

        if (deckReturning)
        {
            returnTime += delta;
            Hatch(Mathf.Clamp01(returnTime * 2.9f));
            if (returnTime >= 0.40f)
            {
                if (roomKind == ExtractionKind.Balanced)
                {
                    UpdateBalance(delta);
                    returnHeight = crankDrive.Advance(returnHeight, Travel, CrankDegreesPerProgress, SupportedPlatformMass, 0f, delta);
                    PlayCrankMovement(returnHeight);
                }
                else
                    returnHeight = Mathf.SmoothStep(Travel, 0f, (returnTime - 0.4f) / FreightMotion.For(ExtractionKind.Weighted).Duration);
                Deck(returnHeight);
                if (returnHeight <= 0f)
                {
                    if (returningBag && roomKind == ExtractionKind.Balanced && !returningBag!.isKinematic &&
                        returningBag.position.y <= LoadFrame.position.y + 1.0f)
                        returningBag.AddForce((transform.up * 1.2f - transform.forward * 0.6f), ForceMode.VelocityChange);
                    returningBag = null;
                    deckReturning = false;
                }
            }
        }

        if (inspectionConveyorBag)
        {
            inspectionConveyorBag!.OverrideGrabDisable(0.12f);
            if (AvailableDrawerMask != 0 && AvailableDrawerMask == CompletedDrawerMask)
                ReleaseInspectionConveyorBag();
        }

        if (returnBeltCargo.TryPeek(out var bag))
        {
            var belt = returns[0];
            if (!bag || !bag.rb || bag.grabbed || bag.grabbedLocal ||
                belt.Mount.InverseTransformPoint(bag.rb.position).z >= 1.60f ||
                belt.Mount.InverseTransformPoint(bag.rb.position).y < -1.0f)
                returnBeltCargo.Dequeue();
            else if (!bag.rb.isKinematic)
                bag.rb.AddForce(belt.Spawn.forward * Mathf.Clamp(1.30f - Vector3.Dot(bag.rb.linearVelocity, belt.Spawn.forward),
                    -0.30f, 0.30f), ForceMode.VelocityChange);
        }
        UpdateCartReturns(delta);
        if (returnTreads.Length > 0 && (returnBeltCargo.Count > 0 || returnDispatched && returnTime < 1.2f))
        {
            returnBeltPhase = Mathf.Repeat(returnBeltPhase + delta * 1.30f, 0.96f);
            for (var i = 0; i < returnTreads.Length; i++)
            {
                var tread = returnTreads[i];
                var local = tread.localPosition;
                local.z = 0.08f + Mathf.Repeat(returnBeltPhase + i * 0.16f, 0.96f);
                tread.localPosition = local;
            }
        }
    }

    private sealed record ReturnOutlet(Transform Mount, Transform Spawn, Transform[] Blades);
}
