using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private readonly List<Mesh> machineryMeshes = new();
    private readonly List<Texture2D> roomTextures = new();
    private readonly List<Transform[]> freightChains = new();
    private readonly List<Transform> freightDrums = new();
    private readonly List<Piston> pistons = new();
    private readonly List<Transform> precisionWeights = new();
    private readonly List<BoxCollider> cargoGuards = new();
    private readonly List<IrisBlade> iris = new();
    private readonly List<CradleRope> cradleRopes = new();
    private Texture2D mechanismWear = null!;
    private Transform? sightFluid;
    private Transform? sightLower;
    private Transform? sightUpper;
    private TMPro.TextMeshPro? sightValue;
    private const float SightBottom = 0.50f;
    private const float SightHeight = 3.20f;
    private const float ChainPitch = 0.34f;
    private const float ChainDrumY = FreightShaftTop - 0.68f;
    private const float PistonGlandY = FreightShaftTop - 2.41f;

    private void AddSurfaceFinishes(Material wall, Material floor, Material deck)
    {
        var slabs = SurfaceGrain("Room concrete", plated: false);
        var plate = SurfaceGrain("Worn traction plate", plated: true);
        mechanismWear = slabs;
        roomTextures.Add(slabs);
        roomTextures.Add(plate);
        ApplyTexture(wall, slabs, Vector2.one);
        ApplyTexture(floor, slabs, Vector2.one);
        ApplyTexture(deck, plate, new Vector2(4f, 3f));
    }

    private Material WornMetal(Color32 tint)
    {
        var material = Material(tint);
        ApplyTexture(material, mechanismWear, Vector2.one);
        return material;
    }

    private static void ApplyTexture(Material material, Texture2D texture, Vector2 repeats)
    {
        foreach (var property in new[] { "_BaseMap", "_MainTex" })
        {
            if (!material.HasProperty(property))
                continue;
            material.SetTexture(property, texture);
            material.SetTextureScale(property, repeats);
        }
    }

    private static Texture2D SurfaceGrain(string name, bool plated)
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true) { name = name, wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color32[size * size];
        var random = new System.Random(plated ? 23 : 39);
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var wave = Mathf.Sin(2 * Mathf.PI * x / size) * Mathf.Sin(2 * Mathf.PI * y / size * 2f);
            var grain = random.Next(-18, 19);
            var shade = 225f + grain + (plated ? 5 : 17) * wave;
            if (plated)
            {
                var strip = (x + (y / 16 % 2) * 8) % 16;
                var rise = (y + strip) % 16;
                if (strip is >= 4 and <= 10 && rise is 3 or 4 or 5)
                    shade += 25f;
                else if (strip is >= 4 and <= 10 && rise is 6 or 7)
                    shade -= 30f;
            }
            var value = (byte)Mathf.Clamp(shade, 0f, 255f);
            pixels[y * size + x] = new Color32(value, value, value, 255);
        }
        texture.SetPixels32(pixels);
        texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        return texture;
    }

    private void BuildChainFreight(Material frame, Material iron, Material paint)
    {
        var steel = WornMetal(new Color32(123, 123, 114, 255));
        var linkMesh = RingMesh("Freight chain link", 0.105f, 0.21f, 0.041f);
        foreach (var side in new[] { -1, 1 })
        foreach (var end in new[] { -1, 1 })
        {
            var x = side * (LoadSize.x / 2f + 0.22f);
            var z = end * (LoadSize.z / 2f - 0.42f);
            Box(platform, "Deck hoist bracket", new(x - side * 0.11f, 0.14f, z), new(0.48f, 0.28f, 0.56f), paint, false);
            Box(platform, "Chain anchor pin", new(x, 0.32f, z), new(0.18f, 0.15f, 0.23f), steel, false);
            Box(machinery, "Chain drive bearing seat", new(x + side * 0.27f, ChainDrumY, DeckZ + z), new(0.24f, 0.77f, 0.84f), frame, false);
            var drum = Node(machinery, "Chain winding drum", new(x, ChainDrumY, DeckZ + z));
            HingeBar(drum, "Chain winding drum rim", Vector3.zero, Vector3.right, 0.43f, 0.73f, steel);
            for (var tooth = 0; tooth < 8; tooth++)
            {
                var rotation = Quaternion.AngleAxis(tooth * 45f, Vector3.right);
                Box(drum, "Hoist winding tooth", rotation * Vector3.up * 0.37f, new(0.47f, 0.12f, 0.16f), frame, false)
                    .localRotation = rotation;
            }
            freightDrums.Add(drum);
            var links = new Transform[Mathf.CeilToInt(ChainDrumY / ChainPitch)];
            for (var i = 0; i < links.Length; i++)
            {
                var link = MeshPart(machinery, "Hoist chain link", new(x, 0, DeckZ + z), linkMesh, steel);
                link.localRotation = Quaternion.Euler(0, i % 2 == 0 ? 16f : 106f, 0);
                links[i] = link;
            }
            freightChains.Add(links);
        }

        for (var i = 1; i < 14; i++)
        {
            var z = -LoadSize.z / 2f + i * LoadSize.z / 14f;
            Box(platform, "Freight deck seam", new(0, 0.002f, z), new(LoadSize.x - 0.22f, 0.008f, 0.024f), iron, false);
        }
        MoveFreightChains(0f);
    }

    private void MoveFreightChains(float rise)
    {
        foreach (var chain in freightChains)
        for (var i = 0; i < chain.Length; i++)
        {
            var link = chain[i];
            var y = rise + 0.44f + i * ChainPitch;
            link.localPosition = new Vector3(link.localPosition.x, y, link.localPosition.z);
            var visible = y <= ChainDrumY - 0.16f;
            if (link.gameObject.activeSelf != visible)
                link.gameObject.SetActive(visible);
        }
        foreach (var drum in freightDrums)
            drum.localRotation = Quaternion.AngleAxis(rise * Mathf.Rad2Deg / 0.37f, Vector3.right);
    }

    private void BuildPneumaticLift()
    {
        var enamel = WornMetal(new Color32(54, 88, 88, 255));
        var alloy = WornMetal(new Color32(145, 154, 152, 255));
        var gasket = WornMetal(new Color32(49, 48, 42, 255));
        var pressure = Material(new Color32(84, 181, 184, 255), true);
        Box(platform, "Pneumatic face beam", new(0, -0.14f, -LoadSize.z / 2f + 0.14f),
            new(LoadSize.x - 0.12f, 0.23f, 0.22f), enamel, false);
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * (LoadSize.x / 2f + 0.21f);
            const float zOffset = -1.38f;
            var z = DeckZ + zOffset;
            Cylinder(machinery, "Suspended air cylinder barrel", new(x, PistonGlandY + 0.89f, z), new(0.70f, 1.78f, 0.70f), enamel);
            Cylinder(machinery, "Piston packing gland", new(x, PistonGlandY, z), new(0.79f, 0.18f, 0.79f), gasket);
            Box(machinery, "Piston head carrier", new(x + side * 0.26f, FreightShaftTop - 0.42f, z),
                new(1.05f, 0.48f, 0.91f), enamel, false);
            var sleeve = Cylinder(machinery, "Extending piston sleeve", new(x, PistonGlandY, z), new(0.43f, 0.30f, 0.43f), enamel);
            var ram = Cylinder(machinery, "Polished telescopic piston rod", new(x, PistonGlandY, z), new(0.22f, 0.30f, 0.22f), alloy);
            pistons.Add(new Piston(sleeve, ram));
            Box(platform, "Piston eye and deck yoke", new(side * (LoadSize.x / 2f + 0.08f), 0.24f, zOffset),
                new(0.57f, 0.41f, 0.51f), alloy, false);

            var supply = x + side * 0.64f;
            Cylinder(machinery, "Compressed air receiver", new(supply, 1.38f, z - 0.55f), new(0.55f, 2.35f, 0.55f), enamel);
            foreach (var bandHeight in new[] { 0.43f, 1.98f })
                Cylinder(machinery, "Receiver clamp", new(supply, bandHeight, z - 0.55f), new(0.59f, 0.098f, 0.59f), gasket);
            HingeBar(machinery, "Pressure gauge bezel", new(supply, 2.28f, z - 0.85f), Vector3.forward, 0.13f, 0.30f, alloy);
            Cylinder(machinery, "Pressure receiver gauge", new(supply, 2.28f, z - 0.925f), new(0.22f, 0.028f, 0.22f), pressure)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Cylinder(machinery, "Air supply pipe", new(supply, 3.71f, z - 0.55f), new(0.12f, 2.43f, 0.12f), gasket);
            Lamp(new(supply, 2.53f, z - 1f), new Color(0.40f, 0.83f, 0.93f), 4.8f, machinery).intensity = 1.1f;
        }
        MovePneumaticLift(0f);
    }

    private void MovePneumaticLift(float height)
    {
        foreach (var piston in pistons)
        {
            var eye = height + 0.36f;
            var junction = Mathf.Lerp(eye, PistonGlandY, 0.54f);
            Span(piston.Sleeve, junction, PistonGlandY);
            Span(piston.Rod, eye, junction + 0.19f);
        }

        static void Span(Transform part, float bottom, float top)
        {
            var p = part.localPosition;
            var scale = part.localScale;
            part.localPosition = new Vector3(p.x, (bottom + top) * 0.5f, p.z);
            part.localScale = new Vector3(scale.x, (top - bottom) * 0.5f, scale.z);
        }
    }

    private readonly record struct Piston(Transform Sleeve, Transform Rod);

    private void BuildFreightCage()
    {
        var frame = WornMetal(new Color32(55, 86, 93, 255));
        var bars = WornMetal(new Color32(137, 143, 134, 255));
        var latch = WornMetal(new Color32(184, 128, 46, 255));
        var x = LoadSize.x / 2f + 0.07f;
        var end = LoadSize.z / 2f;
        // Keep the front entirely open. Side and rear panels sit just outside the usable footprint.
        foreach (var side in new[] { -1, 1 })
        {
            AddCargoGuard(new Vector3(side * x, 2.08f, 0), new Vector3(0.10f, 4.16f, LoadSize.z));
            foreach (var z in new[] { -end + 0.15f, end + 0.06f })
                Box(platform, "Freight cage upright", new(side * x, 2.16f, z), new(0.15f, 4.32f, 0.17f), frame, false);
            for (var i = 1; i <= 10; i++)
            {
                var z = Mathf.Lerp(-end + 0.15f, end + 0.06f, i / 11f);
                Box(platform, "Cage vertical bar", new(side * x, 2.14f, z), new(0.070f, 4.16f, 0.07f), bars, false);
            }
            for (var i = 0; i < 4; i++)
                Box(platform, "Cage side rail", new(side * x, 0.18f + i * 1.34f, 0), new(0.14f, 0.11f, LoadSize.z), frame, false);
            Box(platform, "Cage entry marker", new(side * x, 1.8f, -end + 0.064f), new(0.16f, 0.62f, 0.11f), latch, false);
        }
        for (var i = 1; i <= 16; i++)
            Box(platform, "Cage rear bar", new(Mathf.Lerp(-x, x, i / 17f), 2.17f, end + 0.065f),
                new(0.07f, 4.26f, 0.07f), bars, false);
        Box(platform, "Cage front crossbar", new(0, 4.46f, -end + 0.12f), new(x * 2f, 0.20f, 0.2f), frame, false);
        Box(platform, "Cage rear crossbar", new(0, 4.36f, end + 0.065f), new(x * 2f, 0.2f, 0.15f), frame, false);
        AddCargoGuard(new Vector3(0, 2.10f, end + 0.065f), new Vector3(x * 2f, 4.20f, 0.10f));
    }

    private void AddCargoGuard(Vector3 local, Vector3 size)
    {
        var solid = Node(platform, "Cargo guard", local).gameObject.AddComponent<BoxCollider>();
        solid.size = size;
        cargoGuards.Add(solid);
    }

    private void BuildPrecisionDrive(ExtractionKind kind)
    {
        var value = kind == ExtractionKind.ValuePrecision;
        var rail = Material(value ? new Color32(103, 89, 61, 255) : new Color32(64, 94, 105, 255));
        var grip = Material(value ? new Color32(162, 131, 66, 255) : new Color32(115, 145, 147, 255));
        var railTop = FreightShaftTop - 0.51f;
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * (LoadSize.x * 0.5f + 0.49f);
            var z = value ? DeckZ - 1.18f : DeckZ + 1.24f;
            Box(machinery, value ? "Calibration lift rack" : "Cage vertical rack", new(x, railTop * 0.5f, z),
                new(0.22f, railTop, 0.34f), rail, false);
            for (var y = 0.35f; y < railTop; y += 0.55f)
                Box(machinery, "Machined rack tooth", new(x - side * 0.14f, y, z),
                    new(0.11f, 0.15f, 0.28f), grip, false);
            Box(platform, "Precision lift rack shoe", new(side * (LoadSize.x * 0.5f + 0.12f), 0.27f, z - DeckZ),
                new(0.57f, 0.54f, 0.40f), grip, false);
            var weightRail = x + side * 0.72f;
            Box(machinery, "Precision counterweight channel", new(weightRail, 3.1f, z + 0.01f),
                new(0.21f, 5.95f, 0.15f), rail, false);
            var weight = Box(machinery, "Traveling precision counterweight", new(weightRail, 5.32f, z - 0.17f),
                new(0.42f, 0.88f, 0.24f), grip, false);
            precisionWeights.Add(weight);
        }
    }

    private void MovePrecisionDrive(float rise)
    {
        foreach (var weight in precisionWeights)
        {
            var p = weight.localPosition;
            weight.localPosition = new Vector3(p.x, 5.32f - rise * 0.53f, p.z);
        }
    }

    private void BuildBullionIris(Material brass, Material gilded, Material dark)
    {
        const float rimX = 3.94f;
        const float rimZ = 3.07f;
        const int leaves = 10;
        var rim = RingMesh("Bullion vault ring", rimX, rimZ, 0.132f);
        var fascia = MeshPart(machinery, "Bullion iris collar", new(0, HatchPlane - 0.015f, DeckZ), rim, gilded);
        fascia.localRotation = Quaternion.Euler(90f, 0f, 0f);
        MeshPart(machinery, "Bullion iris fitted surround", new(0, HatchPlane + 0.075f, DeckZ),
            IrisSurround(rimX, rimZ), brass);
        var deckRim = MeshPart(platform, "Bullion weigh surface trim", new(0, 0.016f, 0),
            RingMesh("Bullion deck ring", 2.83f, 1.95f, 0.035f), gilded);
        deckRim.localRotation = Quaternion.Euler(90f, 0f, 0f);
        for (var i = 0; i < leaves; i++)
        {
            var sweep = 2f * Mathf.PI / leaves;
            var angle = i * sweep;
            var radial = RimPoint(angle);
            var edge = radial + new Vector3(0f, HatchPlane - 0.10f, DeckZ);
            var pivot = Node(machinery, "Bullion iris pivot", edge);
            var closed = Quaternion.LookRotation(radial, Vector3.up);
            pivot.localRotation = closed;
            Cylinder(pivot, "Gold hinge bolt", new(0, -0.046f, 0.03f), new(0.32f, 0.12f, 0.32f), dark);
            var inverse = Quaternion.Inverse(closed);
            var perimeter = new[] { RimPoint(angle - sweep * 0.63f), RimPoint(angle), RimPoint(angle + sweep * 0.63f),
                RimPoint(angle + sweep * 0.89f) * 0.70f, RimPoint(angle + sweep * 1.14f) * 0.34f,
                -radial * 0.036f, RimPoint(angle - sweep * 0.20f) * 0.34f, RimPoint(angle - sweep * 0.42f) * 0.70f };
            var panel = perimeter.Select(point => inverse * (point - radial)).ToArray();
            MeshPart(pivot, "Gilded segmented intake blade", new(0f, i * 0.007f, 0f), IrisPanel(panel), i % 2 == 0 ? brass : gilded);
            iris.Add(new IrisBlade(pivot, closed));
        }
        Lamp(new(0, 3.65f, DeckZ - 2.65f), new Color(1f, 0.73f, 0.28f), 8.3f, machinery).intensity = 2.25f;
        BuildGildedIntake();

        static Vector3 RimPoint(float angle) => new(rimX * Mathf.Cos(angle), 0f, rimZ * Mathf.Sin(angle));
    }

    private Mesh IrisSurround(float radiusX, float radiusZ)
    {
        const int segments = 64;
        var vertices = new Vector3[segments * 2];
        var faces = new int[segments * 6];
        for (var i = 0; i < segments; i++)
        {
            var angle = 2f * Mathf.PI * i / segments;
            var x = radiusX * Mathf.Cos(angle);
            var z = radiusZ * Mathf.Sin(angle);
            var scale = 1f / Mathf.Max(Mathf.Abs(x) / (shaftOpening.x * 0.5f + 0.025f),
                Mathf.Abs(z) / (shaftOpening.y * 0.5f + 0.025f));
            var a = i * 2;
            var b = ((i + 1) % segments) * 2;
            vertices[a] = new Vector3(x, 0f, z);
            vertices[a + 1] = new Vector3(x * scale, 0f, z * scale);
            var f = i * 6;
            faces[f] = a;
            faces[f + 1] = a + 1;
            faces[f + 2] = b;
            faces[f + 3] = b;
            faces[f + 4] = a + 1;
            faces[f + 5] = b + 1;
        }
        var mesh = new Mesh { name = "Fitted bullion iris surround", vertices = vertices, triangles = faces };
        mesh.RecalculateNormals();
        machineryMeshes.Add(mesh);
        return mesh;
    }

    private Mesh IrisPanel(Vector3[] perimeter)
    {
        var vertices = perimeter.Concat(perimeter.Select(point => point + Vector3.up * 0.10f)).ToArray();
        int[] bottom = [0, 1, 7, 1, 2, 3, 1, 3, 7, 7, 3, 4, 7, 4, 6, 6, 4, 5];
        var triangles = new List<int>(bottom);
        var count = perimeter.Length;
        for (var i = 0; i < bottom.Length; i += 3)
            triangles.AddRange([count + bottom[i], count + bottom[i + 2], count + bottom[i + 1]]);
        for (var i = 0; i < count; i++)
        {
            var next = (i + 1) % count;
            triangles.AddRange([i, next + count, next, i, i + count, next + count]);
        }
        var mesh = new Mesh { name = "Iris leaf", vertices = vertices, triangles = triangles.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        machineryMeshes.Add(mesh);
        return mesh;
    }

    private void MoveIris(float amount)
    {
        foreach (var blade in iris)
            blade.Pivot.localRotation = blade.Closed * Quaternion.Euler(amount * 88f, 0f, 0f);
    }

    private readonly record struct IrisBlade(Transform Pivot, Quaternion Closed);

    private const float CradleLipWidth = 0.16f;
    private const float CradleLipHeight = 0.14f;

    private void BuildSuspendedCradle(Material steel, Material paint, Material ropeColor)
    {
        var halfWidth = LoadSize.x * 0.5f;
        var halfDepth = LoadSize.z * 0.5f;
        var x = halfWidth + 0.03f;
        // The entrance is at negative Z. Join the far lip against the side lips without overlapping the corners.
        Box(platform, "Cradle far lip", new(0f, CradleLipHeight * 0.5f, halfDepth - CradleLipWidth * 0.5f),
            new(LoadSize.x - 2f * CradleLipWidth, CradleLipHeight, CradleLipWidth), paint);
        foreach (var side in new[] { -1, 1 })
        {
            var sideX = side * x;
            var z = halfDepth - 0.23f;
            Box(platform, side < 0 ? "Cradle left lip" : "Cradle right lip",
                new(side * (halfWidth - CradleLipWidth * 0.5f), CradleLipHeight * 0.5f, 0f),
                new(CradleLipWidth, CradleLipHeight, LoadSize.z), paint);
            Box(machinery, "Cradle overhead gantry", new(sideX, BalancedShaftTop - 0.37f, DeckZ),
                new(0.47f, 0.42f, LoadSize.z + 0.64f), steel, false);
            foreach (var end in new[] { -1, 1 })
            {
                var anchor = new Vector3(sideX, BalancedShaftTop - 0.52f, DeckZ + end * z);
                var shoe = new Vector3(sideX, 0.23f, end * z);
                Box(platform, "Cradle rope shoe", shoe, new(0.22f, 0.45f, 0.25f), steel, false);
                Cylinder(machinery, "Cradle cable drum", anchor + Vector3.up * 0.14f, new(0.58f, 0.26f, 0.58f), paint);
                var rope = Cylinder(machinery, "Steel suspension cable", anchor, new(0.064f, 0.3f, 0.064f), ropeColor);
                cradleRopes.Add(new CradleRope(rope, anchor, shoe));
            }
        }
        PositionCradleRopes();
    }

    private void PositionCradleRopes()
    {
        foreach (var rope in cradleRopes)
        {
            var foot = machinery.InverseTransformPoint(platform.TransformPoint(rope.Shoe));
            var span = rope.Anchor - foot;
            rope.Mesh.localPosition = (rope.Anchor + foot) * 0.5f;
            rope.Mesh.localRotation = Quaternion.FromToRotation(Vector3.up, span);
            rope.Mesh.localScale = new Vector3(0.064f, span.magnitude / 2f, 0.064f);
        }
    }

    private readonly record struct CradleRope(Transform Mesh, Vector3 Anchor, Vector3 Shoe);

    private void BuildSightGlass()
    {
        var frame = WornMetal(new Color32(57, 76, 79, 255));
        var bands = WornMetal(new Color32(161, 130, 73, 255));
        var liquid = Material(new Color32(56, 195, 161, 255), true);
        var glass = Material(new Color(0.55f, 0.83f, 0.87f, 0.19f));
        if (glass.HasProperty("_Mode"))
        {
            glass.SetFloat("_Mode", 3f);
            glass.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            glass.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite", 0);
            glass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        else
        {
            glass.SetOverrideTag("RenderType", "Transparent");
            if (glass.HasProperty("_Surface"))
                glass.SetFloat("_Surface", 1f);
            if (glass.HasProperty("_ZWrite"))
                glass.SetInt("_ZWrite", 0);
            glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        var meter = Node(machinery, "Value precision sight glass",
            new(-LoadSize.x * 0.5f - 0.9f, 0, DeckZ - LoadSize.z / 2f - 0.73f));
        meter.localRotation = Quaternion.Euler(0f, -27f, 0f);
        Box(meter, "Sight glass base", new(0, 0.14f, 0.08f), new(1.14f, 0.28f, 0.93f), frame);
        Box(meter, "Meter back spine", new(0, 2.12f, 0.45f), new(0.66f, 3.68f, 0.21f), frame, false);
        Cylinder(meter, "Glass reservoir", new(0, SightBottom + SightHeight / 2f, 0), new(0.72f, SightHeight, 0.72f), glass);
        Cylinder(meter, "Sight lower cap", new(0, 0.39f, 0), new(0.88f, 0.23f, 0.88f), bands);
        Cylinder(meter, "Sight upper cap", new(0, 3.76f, 0), new(0.88f, 0.23f, 0.88f), bands);
        sightFluid = Cylinder(meter, "Value liquid column", new(0, SightBottom, 0), new(0.57f, 0.025f, 0.57f), liquid);
        sightLower = Cylinder(meter, "Lower value limit collar", new(0, 1.83f, 0), new(0.85f, 0.085f, 0.85f), bands);
        sightUpper = Cylinder(meter, "Upper value limit collar", new(0, 2.48f, 0), new(0.85f, 0.085f, 0.85f), bands);
        Box(meter, "Current value housing", new(0, 4.04f, 0.01f), new(1.72f, 0.39f, 0.42f), frame, false);
        sightValue = Text(meter, "Current value display", new(0, 4.04f, -0.21f), new(1.58f, 0.38f), 3.15f);
        sightValue.color = new Color(0.57f, 1f, 0.86f);
        sightValue.text = "$0";
        Lamp(new(0, 2.29f, -0.52f), new Color(0.32f, 0.93f, 0.73f), 3f, meter).intensity = 0.68f;
    }

    internal void ShowMeasuredValue(ExtractionPlan plan, LoadSummary load)
    {
        if (roomKind == ExtractionKind.WeightPrecision)
        {
            DisplayWeightPrecision(plan, plan.Measure(load));
            return;
        }
        if (roomKind == ExtractionKind.ValuePrecision)
            DisplayPrecisionRows(plan.Format(plan.Minimum), plan.Format(plan.Maximum), plan.Format(load.Dollars));
        if (!sightFluid || !sightLower || !sightUpper || !sightValue)
            return;
        var maximum = Mathf.Max(plan.Maximum * 1.28f, plan.Target * 1.28f, 1f);
        var fill = Mathf.Max(0.014f, Mathf.Clamp01(load.Dollars / maximum) * SightHeight);
        sightFluid!.localScale = new Vector3(0.57f, fill / 2f, 0.57f);
        sightFluid.localPosition = new Vector3(0, SightBottom + fill / 2f, 0);
        sightLower!.localPosition = new Vector3(0, SightBottom + SightHeight * Mathf.Clamp01(plan.Minimum / maximum), 0);
        sightUpper!.localPosition = new Vector3(0, SightBottom + SightHeight * Mathf.Clamp01(plan.Maximum / maximum), 0);
        var label = plan.Format(load.Dollars);
        if (sightValue!.text != label)
            sightValue.text = label;
    }

    private static Transform Cylinder(Transform parent, string name, Vector3 center, Vector3 size, Material material)
    {
        var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = name;
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = center;
        cylinder.transform.localScale = new Vector3(size.x, size.y * 0.5f, size.z);
        cylinder.GetComponent<MeshRenderer>().sharedMaterial = material;
        cylinder.GetComponent<Collider>().enabled = false;
        return cylinder.transform;
    }

    private Mesh RingMesh(string name, float radiusX, float radiusY, float tube)
    {
        const int segments = 28;
        const int sides = 8;
        var vertices = new Vector3[segments * sides];
        var triangles = new int[segments * sides * 6];
        for (var i = 0; i < segments; i++)
        {
            var angle = i * (2 * Mathf.PI / segments);
            var center = new Vector3(radiusX * Mathf.Cos(angle), radiusY * Mathf.Sin(angle));
            var normal = new Vector3(Mathf.Cos(angle) / radiusX, Mathf.Sin(angle) / radiusY).normalized;
            for (var j = 0; j < sides; j++)
            {
                var section = j * (2 * Mathf.PI / sides);
                var a = i * sides + j;
                var b = ((i + 1) % segments) * sides + j;
                var c = ((i + 1) % segments) * sides + (j + 1) % sides;
                var d = i * sides + (j + 1) % sides;
                vertices[a] = center + tube * (Mathf.Cos(section) * normal + Mathf.Sin(section) * Vector3.forward);
                var start = a * 6;
                triangles[start] = a;
                triangles[start + 1] = b;
                triangles[start + 2] = c;
                triangles[start + 3] = a;
                triangles[start + 4] = c;
                triangles[start + 5] = d;
            }
        }
        var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        machineryMeshes.Add(mesh);
        return mesh;
    }

    private static Transform MeshPart(Transform parent, string name, Vector3 position, Mesh mesh, Material material)
    {
        var part = Node(parent, name, position);
        part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        return part;
    }
}
