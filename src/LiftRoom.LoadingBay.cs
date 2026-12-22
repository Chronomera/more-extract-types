using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private GameObject? loadBoundary;

    private void BuildFreightLoadingBay(ExtractionKind kind, Material steel, Material shadow, Material paint)
    {
        var halfWidth = LoadSize.x * 0.5f;
        var halfDepth = LoadSize.z * 0.5f;
        var entry = DeckZ - halfDepth;
        ApplyTexture(paint, mechanismWear, Vector2.one);

        // The grating is flush with the approach floor and the moving deck.
        const float sillDepth = 0.48f;
        var sill = Node(machinery, "Recessed loading threshold", new(0f, 0f, entry - sillDepth * 0.5f));
        Box(sill, "Threshold recess", new(0f, 0.001f, 0f), new(LoadSize.x + 0.56f, 0.002f, sillDepth), shadow, false);
        for (var z = -0.18f; z <= 0.181f; z += 0.12f)
            Box(sill, "Grate crossbrace", new(0f, 0.005f, z), new(LoadSize.x + 0.50f, 0.006f, 0.028f), steel, false);
        for (var i = -14; i <= 14; i++)
            Box(sill, "Grate bar", new(i * (LoadSize.x + 0.48f) / 29f, 0.007f, 0f),
                new(0.028f, 0.006f, sillDepth - 0.025f), steel, false);

        if (kind == ExtractionKind.WeightPrecision)
            return;

        const float guardHeight = 0.46f;
        const float guardWidth = 0.16f;
        foreach (var side in new[] { -1, 1 })
        {
            var center = new Vector3(side * (halfWidth + guardWidth * 0.5f), guardHeight * 0.5f, 0f);
            AddCargoGuard(center, new(guardWidth, guardHeight, LoadSize.z));
            Box(platform, "Side retaining plate", center, new(guardWidth, guardHeight, LoadSize.z), steel, false);
            Box(platform, "Worn side rail", new(center.x, guardHeight + 0.015f, 0f),
                new(guardWidth + 0.035f, 0.03f, LoadSize.z), paint, false);
            for (var i = 1; i < 5; i++)
                Box(platform, "Side plate rib", new(center.x + side * 0.085f, center.y, Mathf.Lerp(-halfDepth, halfDepth, i / 5f)),
                    new(0.038f, guardHeight - 0.10f, 0.095f), shadow, false);
        }

        var rear = new Vector3(0f, guardHeight * 0.5f, halfDepth + guardWidth * 0.5f);
        AddCargoGuard(rear, new(LoadSize.x, guardHeight, guardWidth));
        Box(platform, "Cargo backstop", rear, new(LoadSize.x + guardWidth * 2f, guardHeight, guardWidth), steel, false);
        Box(platform, "Backstop cap", new(0f, guardHeight + 0.015f, rear.z),
            new(LoadSize.x + guardWidth * 2f, 0.03f, guardWidth + 0.035f), paint, false);
    }

    private void BuildLoadBoundary()
    {
        var halfWidth = LoadSize.x * 0.5f;
        var halfDepth = LoadSize.z * 0.5f;
        const float y = 0.014f;
        var boundary = Node(platform, "Cargo boundary", Vector3.zero);
        loadBoundary = boundary.gameObject;
        loadBoundary.SetActive(false);
        var red = Material(WarningRed, emissive: true);
        if (red.HasProperty("_EmissionColor"))
            red.SetColor("_EmissionColor", WarningRed * 2.2f);
        // On the cradle, paint the three raised edges on top of the solid lips.
        var balanced = roomKind == ExtractionKind.Balanced;
        var lipInset = balanced ? CradleLipWidth * 0.5f : 0f;
        var lipTop = balanced ? y + CradleLipHeight : y;
        var sides = halfWidth - lipInset;
        var far = halfDepth - lipInset;
        Mark(new(-halfWidth, y, -halfDepth), new(halfWidth, y, -halfDepth));
        Mark(new(-sides, lipTop, far), new(sides, lipTop, far));
        foreach (var side in new[] { -1, 1 })
            Mark(new(side * sides, lipTop, -halfDepth), new(side * sides, lipTop, far));

        void Mark(Vector3 start, Vector3 end)
        {
            const float gap = 0.13f;
            var length = Vector3.Distance(start, end);
            var count = Mathf.Max(1, Mathf.RoundToInt(length / 0.55f));
            var stride = length / count;
            var rotation = Quaternion.FromToRotation(Vector3.right, (end - start).normalized);
            for (var i = 0; i < count; i++)
            {
                var center = Vector3.Lerp(start, end, (i + 0.5f) / count);
                var segment = Box(boundary, "Warning dash", center, new(stride - gap, 0.008f, 0.054f), red, false);
                segment.localRotation = rotation;
            }
        }
    }

    private void ShowLoadBoundary(bool visible)
    {
        if (loadBoundary && loadBoundary!.activeSelf != visible)
            loadBoundary.SetActive(visible);
    }
}
