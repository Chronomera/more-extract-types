using UnityEngine;

namespace MoreExtractTypes;

internal readonly record struct TileLook(Region Region, string Name, Color Wall, Color Trim, Color Accent, Color Floor)
{
    internal static bool TrySelect(Level level, Region fallback, out TileLook look) =>
        TryGet(LiftRules.SelectRegion(level.name, level.NarrativeName, fallback), out look);

    internal static bool TryGet(Region region, out TileLook look)
    {
        look = region switch
        {
            Region.Station => new(region, "Station Service Bay", new Color32(72, 78, 92, 255),
                new Color32(44, 49, 65, 255), new Color32(40, 81, 85, 255), new Color32(62, 66, 74, 255)),
            Region.Museum => new(region, "Museum Freight Room", new Color32(127, 119, 111, 255),
                new Color32(71, 68, 69, 255), new Color32(123, 103, 56, 255), new Color32(84, 82, 83, 255)),
            Region.Academy => new(region, "Academy Service Annex", new Color32(76, 56, 57, 255),
                new Color32(49, 36, 38, 255), new Color32(106, 53, 43, 255), new Color32(70, 56, 57, 255)),
            Region.Manor => new(region, "Manor Service Wing", new Color32(104, 93, 78, 255),
                new Color32(61, 42, 33, 255), new Color32(119, 81, 51, 255), new Color32(81, 60, 45, 255)),
            _ => default
        };
        return look.Region != Region.None;
    }
}
