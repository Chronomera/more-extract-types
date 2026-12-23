using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    // Profiles fit the stock connector leaves, with a narrow reveal around each moving door.
    private readonly record struct DoorProfile(float HalfWidth, float Height, float Shoulder, float CrownHalfWidth, bool Arched)
    {
        internal static DoorProfile For(Region region) => region switch
        {
            Region.Station => new(1.12f, 2.99f, 2.43f, 0.61f, false),
            Region.Academy => new(1.39f, 3.72f, 2.24f, 0f, true),
            Region.Museum => new(1.39f, 2.80f, 2.80f, 1.39f, false),
            Region.Manor => new(0.82f, 3.19f, 3.19f, 0.82f, false),
            _ => new(2.3f, 3.95f, 3.95f, 2.3f, false)
        };
    }
    private MeshRenderer doorwayReturn = null!;
    private MeshRenderer threshold = null!;

    internal void MatchConnection(Transform parent)
    {
        var entry = transform.TransformPoint(new Vector3(0, 0, -RoomWidth * 0.5f));
        var (wall, floor) = Surfaces.AtConnection(parent, entry);
        doorwayReturn.sharedMaterial = wall;
        threshold.sharedMaterial = floor;
        threshold.enabled = floor != Surfaces.Floor;
    }

    private Transform ShellBox(string name, Vector3 center, Vector3 size, Material material, bool solid = true)
    {
        var box = Box(transform, name, center, size, material, solid);
        machineryMeshes.Add(TileSurface(box, transform));
        return box;
    }

    // Project in room units so walkway sections and wall segments share the same texture repeat.
    internal static Mesh TileSurface(Transform box, Transform room)
    {
        var filter = box.GetComponent<MeshFilter>();
        var mesh = Instantiate(filter.sharedMesh);
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var uv = new Vector2[vertices.Length];
        for (var i = 0; i < vertices.Length; i++)
        {
            var at = room.InverseTransformPoint(box.TransformPoint(vertices[i]));
            var normal = room.InverseTransformDirection(box.TransformDirection(normals[i]));
            uv[i] = new Vector2(Mathf.Abs(normal.x) > 0.5f ? at.z : at.x, Mathf.Abs(normal.y) > 0.5f ? at.z : at.y) * 0.5f;
        }
        mesh.uv = uv;
        mesh.RecalculateTangents();
        filter.sharedMesh = mesh;
        return mesh;
    }

    private void BuildArchitecture(Region region, Material trim, Material accent)
    {
        var start = transform.childCount;
        var diffuser = Material(Surfaces.Light, true);
        switch (region)
        {
            case Region.Station:
                BuildStationWalls(trim, accent, diffuser);
                break;
            case Region.Museum:
                BuildGalleryWalls(trim, accent, diffuser);
                break;
            case Region.Academy:
                BuildAcademyWalls(trim, accent, diffuser);
                break;
            case Region.Manor:
                BuildManorWalls(trim, accent, diffuser);
                break;
        }
        if (roomKind == ExtractionKind.Expiring)
        {
            ClipTramWallFinishes(start, 1, TramCartPickup.z, CartOpeningHalfWidth, CartOpeningHeight);
            ClipTramWallFinishes(start, 1, DeckZ, RailOpeningHalfWidth, RailOpeningHeight);
            ClipTramWallFinishes(start, -1, DeckZ, RailOpeningHalfWidth, RailOpeningHeight);
        }
        Lamp(new(0, 3.65f, -5.7f), Surfaces.Light, 8.5f).intensity = 1.05f;
    }

    private void ClipTramWallFinishes(int start, int side, float center, float halfWidth, float height)
    {
        // Keep the map's paneling on either side of the cutout and above its header.
        var openingLeft = center - halfWidth;
        var openingRight = center + halfWidth;
        var end = transform.childCount;
        for (var i = start; i < end; i++)
        {
            var finish = transform.GetChild(i);
            var at = finish.localPosition;
            var half = finish.localScale * 0.5f;
            if (!finish.gameObject.activeSelf || at.x * side < 6.85f || at.y - half.y >= height ||
                at.z - half.z >= openingRight || at.z + half.z <= openingLeft ||
                !finish.TryGetComponent<MeshRenderer>(out var render))
                continue;
            var left = at.z - half.z;
            var right = at.z + half.z;
            var bottom = at.y - half.y;
            var top = at.y + half.y;
            Section(left, Mathf.Min(right, openingLeft), bottom, top);
            Section(Mathf.Max(left, openingRight), right, bottom, top);
            Section(Mathf.Max(left, openingLeft), Mathf.Min(right, openingRight), height, top);
            finish.gameObject.SetActive(false);

            void Section(float from, float to, float low, float high)
            {
                if (to - from <= 0.002f || high - low <= 0.002f)
                    return;
                ShellBox(finish.name, new(at.x, (low + high) * 0.5f, (from + to) * 0.5f),
                    new(half.x * 2f, high - low, to - from), render.sharedMaterial, false);
            }
        }
    }

    private void BuildStationWalls(Material trim, Material accent, Material diffuser)
    {
        foreach (var side in new[] { -1, 1 })
        {
            ShellBox("Maintenance wall plating", new(side * 7.17f, 0.53f, 0), new(0.12f, 1.06f, 14.38f), Surfaces.Trim, false);
            Box(transform, "Coolant line", new(side * 7.02f, 3.64f, 0), new(0.15f, 0.15f, 14.12f), accent, false);
            Box(transform, "Coolant return", new(side * 7.02f, 3.89f, 0), new(0.12f, 0.12f, 14.12f), trim, false);
            for (var z = -5.4f; z <= 5.5f; z += 3.6f)
            {
                Box(transform, "Station wall rib", new(side * 7.04f, 2.53f, z), new(0.26f, 4.91f, 0.22f), trim, false);
                Box(transform, "Coolant mounting plate", new(side * 6.95f, 3.77f, z), new(0.23f, 0.48f, 0.39f), Surfaces.Trim, false);
            }
            foreach (var z in new[] { -3.62f, 3.62f })
            {
                Box(transform, "Station strip-light casing", new(side * 6.93f, 4.33f, z), new(0.36f, 0.27f, 2.23f), trim, false);
                Box(transform, "Station strip light", new(side * 6.78f, 4.20f, z), new(0.15f, 0.11f, 2.02f), diffuser, false);
                Lamp(new(side * 6.38f, 4.11f, z), Surfaces.Light, 12f).intensity = 1.65f;
            }
        }
        Box(transform, "Rear maintenance gantry beam", new(0, 4.03f, 7.02f), new(14.2f, 0.34f, 0.25f), trim, false);
    }

    private void BuildGalleryWalls(Material trim, Material accent, Material diffuser)
    {
        var plaster = Material(new Color32(148, 137, 116, 255));
        foreach (var side in new[] { -1, 1 })
        {
            ShellBox("Gallery lower panels", new(side * 7.16f, 0.54f, 0), new(0.10f, 1.08f, 14.40f), Surfaces.Trim, false);
            Box(transform, "Gallery chair rail", new(side * 7.08f, 1.12f, 0), new(0.20f, 0.13f, 14.25f), trim, false);
            Box(transform, "Gallery cornice", new(side * 7.03f, 4.74f, -0.155f), new(0.27f, 0.24f, 14.09f), plaster, false);
            foreach (var z in new[] { -5.75f, -1.9f, 1.9f, 5.75f })
            {
                Box(transform, "Gallery pilaster", new(side * 7.10f, 2.77f, z), new(0.19f, 3.21f, 0.40f), plaster, false);
                Box(transform, "Gallery pilaster cap", new(side * 7.02f, 4.49f, z), new(0.29f, 0.24f, 0.64f), plaster, false);
            }
            foreach (var z in new[] { -3.82f, 3.82f })
            {
                Box(transform, "Brass picture light", new(side * 6.96f, 3.43f, z), new(0.48f, 0.12f, 1.34f), accent, false);
                Box(transform, "Gallery light diffuser", new(side * 6.79f, 3.35f, z), new(0.22f, 0.07f, 1.18f), diffuser, false);
                Box(transform, "Gallery wall recess", new(side * 7.155f, 2.24f, z), new(0.035f, 1.58f, 1.98f), trim, false);
                foreach (var edge in new[] { -1, 1 })
                {
                    Box(transform, "Display frame stile", new(side * 7.07f, 2.24f, z + edge * 0.9675f), new(0.16f, 1.66f, 0.075f), accent, false);
                    Box(transform, "Display frame rail", new(side * 7.07f, 2.24f + edge * 0.7925f, z), new(0.16f, 0.075f, 1.856f), accent, false);
                }
                Lamp(new(side * 6.46f, 3.25f, z), Surfaces.Light, 11.5f).intensity = 1.55f;
            }
        }
        Box(transform, "Back gallery cornice", new(0, 4.74f, 7.03f), new(14.40f, 0.24f, 0.27f), plaster, false);
    }

    private void BuildAcademyWalls(Material trim, Material accent, Material diffuser)
    {
        foreach (var side in new[] { -1, 1 })
        {
            ShellBox("Academy timber lining", new(side * 7.15f, 0.61f, 0), new(0.12f, 1.29f, 14.40f), Surfaces.Trim, false);
            Box(transform, "Timber lining cap", new(side * 7.09f, 1.27f, 0), new(0.19f, 0.15f, 14.27f), trim, false);
            Box(transform, "Ceiling timber", new(side * 7.034f, 4.79f, 0), new(0.37f, 0.33f, 14.40f), trim, false);
            foreach (var z in new[] { -5.55f, 0f, 5.55f })
            {
                Box(transform, "Oak wall post", new(side * 7.007f, 2.504f, z), new(0.414f, 5.043f, 0.28f), trim, false);
                var brace = Box(transform, "Carved knee brace", new(side * 6.60f, 4.37f, z), new(0.27f, 1.34f, 0.29f), trim, false);
                brace.localRotation = Quaternion.Euler(0, 0, side * 41f);
            }
            foreach (var z in new[] { -3.1f, 3.1f })
            {
                Box(transform, "Iron sconce bracket", new(side * 6.97f, 3.33f, z), new(0.46f, 0.32f, 0.18f), accent, false);
                Box(transform, "Lantern undertray", new(side * 6.75f, 3.46f, z), new(0.42f, 0.16f, 0.44f), trim, false);
                Box(transform, "Academy lantern glass", new(side * 6.75f, 3.68f, z), new(0.28f, 0.31f, 0.27f), diffuser, false);
                Box(transform, "Lantern cap", new(side * 6.75f, 3.87f, z), new(0.37f, 0.10f, 0.37f), trim, false);
                Lamp(new(side * 6.34f, 3.57f, z), Surfaces.Light, 11.5f).intensity = 1.6f;
            }
        }
        Box(transform, "Academy approach crossbeam", new(0, 4.82f, -5.55f), new(14.45f, 0.34f, 0.38f), trim, false);
        Box(transform, "Academy rear crossbeam", new(0, 4.82f, 7.05f), new(14.45f, 0.34f, 0.38f), trim, false);
    }

    private void BuildManorWalls(Material trim, Material accent, Material diffuser)
    {
        var walnut = Surfaces.Trim;
        var panel = Material(new Color32(81, 55, 42, 255));
        foreach (var side in new[] { -1, 1 })
        {
            // Bury rear faces behind the wallpaper and stagger the finish planes at each molding joint.
            ShellBox("Manor walnut wainscot", new(side * 7.159f, 0.57f, 0), new(0.13f, 1.18f, 14.20f), walnut, false);
            Box(transform, "Manor wainscot cap", new(side * 7.061f, 1.165f, 0), new(0.24f, 0.12f, 14.12f), panel, false);
            Box(transform, "Manor skirting", new(side * 7.082f, 0.14f, 0), new(0.20f, 0.28f, 14.24f), panel, false);
            Box(transform, "Manor crown molding", new(side * 7.04f, 4.71f, -0.17f), new(0.33f, 0.29f, 13.91f), walnut, false);
            for (var z = -6.12f; z <= 6.12f; z += 2.04f)
            {
                Box(transform, "Manor lower panel inset", new(side * 7.073f, 0.65f, z), new(0.04f, 0.60f, 1.64f), trim, false);
                Box(transform, "Manor lower panel upright", new(side * 7.028f, 0.67f, z + 0.91f), new(0.15f, 0.64f, 0.09f), panel, false);
            }
            foreach (var z in new[] { -3.67f, 3.67f })
            {
                Box(transform, "Manor bronze sconce plate", new(side * 7.098f, 2.90f, z), new(0.13f, 0.59f, 0.29f), accent, false);
                Box(transform, "Manor bronze sconce arm", new(side * 6.912f, 2.72f, z), new(0.38f, 0.13f, 0.12f), accent, false);
                Box(transform, "Manor candle tray", new(side * 6.69f, 2.75f, z), new(0.27f, 0.09f, 0.33f), panel, false);
                Cylinder(transform, "Manor wall candle", new(side * 6.69f, 2.88f, z), new(0.13f, 0.16f, 0.13f), diffuser);
                Lamp(new(side * 6.47f, 3.08f, z), Surfaces.Light, 10.6f).intensity = 1.43f;
            }
        }
        ShellBox("Manor rear walnut wainscot", new(0f, 0.57f, 7.159f), new(14.09f, 1.18f, 0.13f), walnut, false);
        Box(transform, "Manor rear wainscot cap", new(0f, 1.165f, 7.061f), new(13.86f, 0.12f, 0.24f), panel, false);
        Box(transform, "Manor rear crown molding", new(0f, 4.71f, 7.04f), new(14.20f, 0.29f, 0.33f), walnut, false);
    }

    private void BuildDoorway(DoorProfile profile)
    {
        const float face = -7.195f;
        const float seam = -7.498f;
        const float wallHalf = 7.2f;
        const float wallTop = 5f;
        const float revealEnd = -7.66f;
        var half = profile.HalfWidth;
        var top = profile.Height;
        var spring = profile.Shoulder;
        var outline = new List<Vector2> { new(-half, 0), new(-half, spring) };
        if (profile.Arched)
        {
            const int segments = 20;
            for (var i = 1; i < segments; i++)
            {
                var angle = Mathf.PI * i / segments;
                outline.Add(new Vector2(-half * Mathf.Cos(angle), spring + (top - spring) * Mathf.Sin(angle)));
            }
        }
        else if (spring < top)
        {
            outline.Add(new Vector2(-profile.CrownHalfWidth, top));
            outline.Add(new Vector2(profile.CrownHalfWidth, top));
        }
        outline.Add(new Vector2(half, spring));
        outline.Add(new Vector2(half, 0));

        var wall = new List<Vector3>();
        AddWall(wall, face, exterior: false);
        AddWall(wall, seam, exterior: true);
        DoorMesh("Finished doorway wall", wall, Surfaces.Wall, facing: true);

        var reveal = new List<Vector3>();
        for (var i = 1; i < outline.Count; i++)
        {
            var a = outline[i - 1];
            var b = outline[i];
            reveal.AddRange([new(a.x, a.y, revealEnd), new(b.x, b.y, revealEnd), new(b.x, b.y, face), new(a.x, a.y, face)]);
        }
        doorwayReturn = DoorMesh("Textured doorway jamb and soffit", reveal, Surfaces.Wall, facing: false);
        // The threshold stays on the extraction-room side of the stock floor and door saddle.
        threshold = ShellBox("Finished doorway threshold", new(0, -0.007f, -7.29f), new(half * 2f, 0.03f, 0.415f), Surfaces.Floor, false)
            .GetComponent<MeshRenderer>();
        threshold.enabled = false;

        void AddWall(List<Vector3> vertices, float z, bool exterior)
        {
            Quad(new(-wallHalf, 0), new(-half, 0), new(-half, wallTop), new(-wallHalf, wallTop));
            Quad(new(half, 0), new(wallHalf, 0), new(wallHalf, wallTop), new(half, wallTop));
            for (var i = 2; i < outline.Count - 1; i++)
            {
                var a = outline[i - 1];
                var b = outline[i];
                Quad(a, b, new(b.x, wallTop), new(a.x, wallTop));
            }

            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                foreach (var p in exterior ? new[] { d, c, b, a } : new[] { a, b, c, d })
                    vertices.Add(new Vector3(p.x, p.y, z));
            }
        }
    }

    private MeshRenderer DoorMesh(string name, List<Vector3> vertices, Material material, bool facing)
    {
        var indices = new List<int>(vertices.Count / 4 * 6);
        var uv = new List<Vector2>(vertices.Count);
        var distance = 0f;
        for (var i = 0; i < vertices.Count; i += 4)
        {
            indices.AddRange([i, i + 1, i + 2, i, i + 2, i + 3]);
            var run = Vector3.Distance(vertices[i], vertices[i + 1]);
            for (var j = 0; j < 4; j++)
            {
                var p = vertices[i + j];
                uv.Add((facing ? new Vector2(p.x, p.y) : new Vector2(p.z, distance + (j is 1 or 2 ? run : 0f))) * 0.5f);
            }
            distance += run;
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        machineryMeshes.Add(mesh);
        var node = Node(transform, name, Vector3.zero).gameObject;
        node.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = node.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }
}
