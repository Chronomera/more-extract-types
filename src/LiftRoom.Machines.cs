using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private readonly List<Mesh> machineryMeshes = new();
    private readonly List<Texture2D> roomTextures = new();
    private readonly List<Transform[]> freightChains = new();
    private readonly List<Transform> pistonRods = new();
    private readonly List<BoxCollider> cageSides = new();
    private readonly List<IrisBlade> iris = new();
    private readonly List<CradleRope> cradleRopes = new();
    private Transform? sightFluid;
    private Transform? sightLower;
    private Transform? sightUpper;
    private TMPro.TextMeshPro? sightValue;
    private const float SightBottom = 0.50f;
    private const float SightHeight = 3.20f;
    private const float ChainPitch = 0.34f;

    private void AddSurfaceFinishes(Material wall, Material floor, Material deck)
    {
        var slabs = SurfaceGrain("Room concrete", plated: false);
        var plate = SurfaceGrain("Worn traction plate", plated: true);
        roomTextures.Add(slabs);
        roomTextures.Add(plate);
        ApplyTexture(wall, slabs, Vector2.one);
        ApplyTexture(floor, slabs, Vector2.one);
        ApplyTexture(deck, plate, new Vector2(4f, 3f));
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
        var steel = Material(new Color32(131, 133, 132, 255));
        var linkMesh = RingMesh("Freight chain link", 0.105f, 0.21f, 0.041f);
        foreach (var side in new[] { -1, 1 })
        foreach (var end in new[] { -1, 1 })
        {
            var x = side * (DeckWidth / 2f + 0.22f);
            var z = end * (DeckDepth / 2f - 0.42f);
            Box(platform, "Deck hoist bracket", new(x - side * 0.11f, 0.14f, z), new(0.48f, 0.28f, 0.56f), paint, false);
            Box(platform, "Chain anchor pin", new(x, 0.32f, z), new(0.18f, 0.15f, 0.23f), steel, false);
            Box(machinery, "Chain drive casing", new(x, Ceiling + 0.36f, DeckZ + z), new(0.68f, 0.70f, 0.72f), frame, false);
            var links = new Transform[33];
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
            var z = -DeckDepth / 2f + i * DeckDepth / 14f;
            Box(platform, "Freight deck seam", new(0, 0.002f, z), new(DeckWidth - 0.22f, 0.008f, 0.024f), iron, false);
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
            var visible = y <= 11.23f;
            if (link.gameObject.activeSelf != visible)
                link.gameObject.SetActive(visible);
        }
    }

    private void BuildPneumaticLift()
    {
        var enamel = Material(new Color32(40, 110, 117, 255));
        var alloy = Material(new Color32(149, 174, 178, 255));
        var gasket = Material(new Color32(33, 44, 49, 255));
        var pressure = Material(new Color32(84, 181, 184, 255), true);
        Box(platform, "Pneumatic face beam", new(0, 0.12f, LoadSize.z / 2f - 0.12f), new(LoadSize.x, 0.24f, 0.23f), enamel, false);
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * (LoadSize.x / 2f + 0.66f);
            var z = DeckZ + 1.25f;
            Cylinder(machinery, "Air cylinder barrel", new(x, 1.53f, z), new(0.90f, 2.87f, 0.90f), enamel);
            Cylinder(machinery, "Air cylinder base", new(x, 0.14f, z), new(1.16f, 0.28f, 1.16f), gasket);
            Cylinder(machinery, "Piston gland", new(x, 3.04f, z), new(1.04f, 0.19f, 1.04f), alloy);
            Cylinder(machinery, "Compressed air supply", new(x + side * 0.66f, 1.11f, z), new(0.48f, 1.8f, 0.48f), pressure);
            var rod = Cylinder(machinery, "Pneumatic piston rod", new(x, 3.22f, z), new(0.28f, 0.32f, 0.28f), alloy);
            pistonRods.Add(rod);
            Box(machinery, "Cylinder rib", new(x, 1.45f, z - 0.47f), new(0.46f, 0.29f, 0.13f), gasket, false);
            Box(platform, "Lift piston bracket", new(side * (LoadSize.x / 2f - 0.22f), 0.12f, 1.25f),
                new(0.44f, 0.24f, 0.54f), alloy, false);
            Lamp(new(x, 2.68f, z - 0.6f), new Color(0.40f, 0.83f, 0.93f), 3.4f, machinery).intensity = 0.68f;
        }
    }

    private void MovePneumaticLift(float height)
    {
        foreach (var rod in pistonRods)
        {
            var length = 0.32f + height;
            rod.localPosition = new Vector3(rod.localPosition.x, 3.04f + length / 2f, rod.localPosition.z);
            rod.localScale = new Vector3(0.28f, length / 2f, 0.28f);
        }
    }

    private void BuildFreightCage()
    {
        var frame = Material(new Color32(55, 113, 129, 255));
        var bars = Material(new Color32(123, 152, 151, 255));
        var latch = Material(new Color32(222, 156, 48, 255));
        var x = LoadSize.x / 2f + 0.07f;
        var end = LoadSize.z / 2f;
        // Keep the front entirely open. Side and rear panels sit just outside the usable footprint.
        foreach (var side in new[] { -1, 1 })
        {
            CageContainment(new Vector3(side * x, 2.08f, 0), new Vector3(0.10f, 4.16f, LoadSize.z));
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
        CageContainment(new Vector3(0, 2.10f, end + 0.065f), new Vector3(x * 2f, 4.20f, 0.10f));
    }

    private void CageContainment(Vector3 local, Vector3 size)
    {
        var solid = Node(platform, "Cage cargo guard", local).gameObject.AddComponent<BoxCollider>();
        solid.size = size;
        cageSides.Add(solid);
    }

    private void BuildBullionIris(Material brass, Material gilded, Material dark)
    {
        var rim = RingMesh("Bullion vault ring", 4.03f, 3.14f, 0.17f);
        var fascia = MeshPart(machinery, "Bullion iris collar", new(0, Ceiling - 0.12f, DeckZ), rim, gilded);
        fascia.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var deckRim = MeshPart(platform, "Bullion weigh surface trim", new(0, 0.016f, 0),
            RingMesh("Bullion deck ring", 2.83f, 1.95f, 0.035f), gilded);
        deckRim.localRotation = Quaternion.Euler(90f, 0f, 0f);
        for (var i = 0; i < 10; i++)
        {
            var angle = i * (2 * Mathf.PI / 10);
            var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var edge = new Vector3(4.02f * radial.x, Ceiling - 0.28f, DeckZ + 3.12f * radial.z);
            var pivot = Node(machinery, "Bullion iris pivot", edge);
            var direction = new Vector3(edge.x, 0, edge.z - DeckZ);
            var closed = Quaternion.LookRotation(direction, Vector3.up);
            pivot.localRotation = closed;
            Cylinder(pivot, "Gold hinge bolt", new(0, -0.046f, 0.03f), new(0.32f, 0.12f, 0.32f), dark);
            var leafMesh = IrisPanel(direction.magnitude);
            MeshPart(pivot, "Overlapping gold iris leaf", new(0f, i * 0.005f, 0f), leafMesh, i % 2 == 0 ? brass : gilded);
            iris.Add(new IrisBlade(pivot, closed));
        }
        Lamp(new(0, 3.65f, DeckZ - 2.65f), new Color(1f, 0.73f, 0.28f), 8.3f, machinery).intensity = 2.25f;
        BuildGildedIntake();
    }

    private Mesh IrisPanel(float length)
    {
        var perimeter = new Vector3[] { new(-0.78f, 0, 0.14f), new(0.85f, 0, -0.04f),
            new(1.03f, 0, -1.25f), new(0.57f, 0, -length * 0.73f), new(-0.25f, 0, -length - 0.10f),
            new(-0.40f, 0, -length * 0.54f) };
        var vertices = perimeter.Concat(perimeter.Select(point => point + Vector3.up * 0.10f)).ToArray();
        var triangles = new List<int>();
        var count = perimeter.Length;
        for (var i = 1; i < count - 1; i++)
            triangles.AddRange([0, i + 1, i, count, count + i, count + i + 1]);
        for (var i = 0; i < count; i++)
        {
            var next = (i + 1) % count;
            triangles.AddRange([i, next, next + count, i, next + count, i + count]);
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
            blade.Pivot.localRotation = blade.Closed * Quaternion.Euler(amount * 83f, amount * 17f, 0f);
    }

    private readonly record struct IrisBlade(Transform Pivot, Quaternion Closed);

    private void BuildSuspendedCradle(Material steel, Material paint, Material ropeColor)
    {
        var x = LoadSize.x / 2f + 0.03f;
        foreach (var side in new[] { -1, 1 })
        {
            var sideX = side * x;
            var z = LoadSize.z / 2f - 0.23f;
            Box(platform, "Cradle side beam", new(sideX - side * 0.095f, 0.07f, 0),
                new(0.16f, 0.14f, LoadSize.z), paint, false);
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
        var frame = Material(new Color32(47, 83, 94, 255));
        var bands = Material(new Color32(180, 149, 83, 255));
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
        var meter = Node(machinery, "Value precision sight glass", new(-3.48f, 0, DeckZ - LoadSize.z / 2f - 0.73f));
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
