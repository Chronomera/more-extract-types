namespace MoreExtractTypes;

internal enum Region { None = 0, Station = 1, Museum = 2, Academy = 3, Manor = 4 }

internal static class LiftRules
{
    internal static Region SelectRegion(string assetName, string narrativeName, Region fallback) =>
        (assetName, narrativeName) switch
        {
            ("Level - Arctic", "McJannek Station") => Region.Station,
            ("Level - Museum", "Museum of Human Art") => Region.Museum,
            ("Level - Wizard", "Swiftbroom Academy") => Region.Academy,
            ("Level - Manor", "Headman Manor") => Region.Manor,
            _ => fallback is Region.Station or Region.Museum or Region.Academy or Region.Manor ? fallback : Region.None
        };

    internal static int NativeCredit(int stockDollars) => Math.Max(stockDollars, 0) / 1000;

    internal static int OnlyNeighbor<T>(int column, int row, T[,] tiles, Func<T, bool> occupied)
    {
        var found = -1;
        for (var side = 0; side < Directions.Length; side++)
        {
            var (xOffset, yOffset) = Directions[side];
            var x = column + xOffset;
            var y = row + yOffset;
            if (x < 0 || x >= tiles.GetLength(0) || y < 0 || y >= tiles.GetLength(1) || !occupied(tiles[x, y]))
                continue;
            if (found >= 0)
                return -1;
            found = side;
        }
        return found;
    }

    // These indices match ModulePropSwitch.Connection on the pinned game build.
    internal static readonly (int X, int Y)[] Directions = [(0, 1), (1, 0), (0, -1), (-1, 0)];
}

internal readonly record struct FreightMotion(float Duration, float Acceleration, float Braking)
{
    internal static FreightMotion For(ExtractionKind kind) => kind switch
    {
        ExtractionKind.Quantity => new(1.65f, 0.12f, 0.38f),
        ExtractionKind.ValuePrecision => new(2.25f, 0.23f, 0.44f),
        ExtractionKind.WeightPrecision => new(2.85f, 0.35f, 0.28f),
        _ => new(3.75f, 0.58f, 0.40f)
    };

    internal float Progress(float elapsed)
    {
        if (elapsed <= 0f || elapsed >= Duration)
            return elapsed <= 0f ? 0f : 1f;
        var effectiveTravelTime = Duration - (Acceleration + Braking) * 0.5f;
        if (elapsed < Acceleration)
            return elapsed * elapsed / (2f * Acceleration * effectiveTravelTime);
        var remaining = Duration - elapsed;
        if (remaining < Braking)
            return 1f - remaining * remaining / (2f * Braking * effectiveTravelTime);
        return (elapsed - Acceleration * 0.5f) / effectiveTravelTime;
    }
}

