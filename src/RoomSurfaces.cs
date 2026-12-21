using UnityEngine;

namespace MoreExtractTypes;

internal sealed class RoomSurfaces
{
    private static readonly Dictionary<Region, Dictionary<string, Material>> NativeFinishes = new();
    private readonly Material[] walls;
    private readonly Material[] floors;

    internal Material Wall => walls[0];
    internal Material Floor => floors[0];
    internal Material Ceiling { get; }
    internal Material Trim { get; }
    internal Color Light { get; }

    private RoomSurfaces(Material[] walls, Material[] floors, Material ceiling, Material trim, Color light)
    {
        this.walls = walls;
        this.floors = floors;
        Ceiling = ceiling;
        Trim = trim;
        Light = light;
    }

    internal (Material Wall, Material Floor) AtConnection(Transform parent, Vector3 entry)
    {
        var wall = Wall;
        var floor = Floor;
        var wallDistance = float.PositiveInfinity;
        var floorDistance = float.PositiveInfinity;
        foreach (var renderer in parent.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled)
                continue;
            var distance = renderer.bounds.SqrDistance(entry + Vector3.up);
            if (distance > 25f)
                continue;
            foreach (var material in renderer.sharedMaterials)
            {
                if (!material)
                    continue;
                if (distance < wallDistance && walls.Any(candidate => candidate.name == material.name))
                {
                    wall = material;
                    wallDistance = distance;
                }
                if (distance < floorDistance && floors.Any(candidate => candidate.name == material.name))
                {
                    floor = material;
                    floorDistance = distance;
                }
            }
        }
        return (wall, floor);
    }

    internal static RoomSurfaces Resolve(Region region, Material wall, Material floor, Material trim)
    {
        var style = region switch
        {
            Region.Station => new Style(
                ["level/arctic/modules/module - arctic - e - 2 - cooling hall", "level/arctic/modules/module - arctic - e - 1 - bath extract",
                    "level/arctic/start room/start room - arctic - walkway"],
                ["Wall Arctic Concrete 2 Main", "Wall Arctic Concrete", "Wall Arctic Maintenance"],
                ["Metal Floor", "Floor_Dirty_tiles_World_Space", "Catwalk Floor"],
                "Ceiling Arctic", "Wall Arctic Maintenance", new Color(0.71f, 0.85f, 0.92f)),
            Region.Museum => new Style(
                ["level/museum/modules/module - museum - e - 2 - stair extract", "level/museum/start room/start room - museum - wooden section"],
                ["Museum Dirty Walls 01", "Wall Museum Concrete Bright"],
                ["Floor_Museum_Concrete_Bright World Space", "Floor_Museum_Wood World Space"],
                "Museum Ceiling", "Floor_Museum_Wood World Space", new Color(0.97f, 0.83f, 0.67f)),
            Region.Manor => new Style(
                ["level/manor/modules/module - manor - e - 2 - basement extract", "level/manor/modules/module - manor - n - 1 - cross corridors",
                    "level/manor/start room/start room - manor - manor entrance"],
                ["Wall Wallpaper Old 2", "Wall Manor Wood", "Wallpaper Mansion Red", "Wall Wood Short", "Wall Brick01"],
                ["Floor Wooden 2", "Floor Manor Red Rug"],
                "Ceiling Wood Dark01", "Wooden Detail", new Color(0.96f, 0.77f, 0.51f)),
            _ => new Style(
                ["level/wizard/modules/module - wizard - n - 1 - hallway", "level/wizard/modules/module - wizard - e - 1 - dorm extract"],
                ["Wall Brick Rock Blue", "Wall Brick Rock", "Wall Wizard Stars", "Wall Wood Planks", "Wall Botanical"],
                ["Floor Wooden 2", "Floor Stone Slabs Sand"],
                "Ceiling Wood Dark01", "Wall Wood Planks", new Color(0.83f, 0.68f, 0.92f))
        };
        var native = Load(region, style);
        return new RoomSurfaces(FindAll(wall, style.Walls), FindAll(floor, style.Floors),
            Find(wall, style.Ceiling), Find(trim, style.Trim), style.Light);

        Material Find(Material fallback, string name) => native.TryGetValue(name, out var result) ? result : fallback;

        Material[] FindAll(Material fallback, string[] names) => names.Where(native.ContainsKey)
            .Select(name => native[name]).DefaultIfEmpty(fallback).ToArray();
    }

    private static Dictionary<string, Material> Load(Region region, Style style)
    {
        if (NativeFinishes.TryGetValue(region, out var materials))
            return materials;
        var names = style.Walls.Concat(style.Floors).Append(style.Ceiling).Append(style.Trim).ToHashSet(StringComparer.Ordinal);
        materials = new Dictionary<string, Material>(StringComparer.Ordinal);
        foreach (var source in style.Prefabs)
        {
            var prefab = Resources.Load<GameObject>(source);
            if (!prefab)
                continue;
            foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
            foreach (var material in renderer.sharedMaterials)
                if (material && names.Contains(material.name))
                    materials.TryAdd(material.name, material);
        }
        NativeFinishes.Add(region, materials);
        return materials;
    }

    private sealed record Style(string[] Prefabs, string[] Walls, string[] Floors, string Ceiling, string Trim, Color Light);
}
