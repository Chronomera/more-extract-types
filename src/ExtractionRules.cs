using System.Globalization;

namespace MoreExtractTypes;

internal enum ExtractionKind
{
    StandardQuota = 0,
    Weighted = 1,
    Quantity = 2,
    ValuePrecision = 3,
    WeightPrecision = 4,
    Gilded = 5,
    ConveyorChutes = 6,
    Balanced = 7,
    Expiring = 8
}

internal enum ReplacementMode { Disabled, BonusOnly, StandardOnly, All }

internal readonly record struct SpawnRule(ExtractionKind Kind, bool Enabled, int Weight, bool Standard, bool Bonus,
    int MinimumLevel, int MaximumLevel, int Limit);

internal sealed class ExtractionSelection
{
    private readonly Dictionary<ExtractionKind, int> assigned = new();
    private int customCount;

    internal ExtractionKind Choose(IReadOnlyList<SpawnRule> rules, bool bonus, int level, int chance, bool allowQuota,
        int maxCustom, bool duplicates, Random random, Func<ExtractionKind, bool> supported)
    {
        if ((maxCustom >= 0 && customCount >= maxCustom) || random.Next(100) >= chance)
            return ExtractionKind.StandardQuota;

        var pool = new List<SpawnRule>();
        var weight = 0;
        foreach (var rule in rules)
        {
            var quota = rule.Kind == ExtractionKind.StandardQuota;
            var count = assigned.TryGetValue(rule.Kind, out var previous) ? previous : 0;
            if (!rule.Enabled || rule.Weight <= 0 || !(bonus ? rule.Bonus : rule.Standard) ||
                level < rule.MinimumLevel || (rule.MaximumLevel >= 0 && level > rule.MaximumLevel) ||
                (rule.Limit >= 0 && count >= rule.Limit) || (!quota && !duplicates && count > 0) ||
                (quota && (bonus || !allowQuota)) || !supported(rule.Kind))
                continue;
            pool.Add(rule);
            weight += rule.Weight;
        }

        if (weight == 0)
            return ExtractionKind.StandardQuota;

        var roll = random.Next(weight);
        foreach (var rule in pool)
        {
            roll -= rule.Weight;
            if (roll >= 0)
                continue;
            assigned[rule.Kind] = assigned.TryGetValue(rule.Kind, out var count) ? count + 1 : 1;
            if (rule.Kind != ExtractionKind.StandardQuota)
                customCount++;
            return rule.Kind;
        }
        return ExtractionKind.StandardQuota;
    }

    internal void Cancel(ExtractionKind kind)
    {
        if (!assigned.TryGetValue(kind, out var count) || count <= 0)
            return;
        assigned[kind] = count - 1;
        if (kind != ExtractionKind.StandardQuota)
            customCount--;
    }
}

internal readonly record struct LoadSummary(int Count, float Mass, int Dollars, int Rejected = 0);

internal readonly record struct ExtractionPlan(ExtractionKind Kind, float Target, float Minimum, float Maximum,
    float MinimumCondition, float PayoutMultiplier, float Deadline = 0f)
{
    private bool Precision => Kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision;

    internal float Measure(LoadSummary load) => Kind switch
    {
        ExtractionKind.Weighted => load.Mass,
        ExtractionKind.WeightPrecision => MathF.Round(load.Mass, 2),
        ExtractionKind.Quantity => load.Count,
        _ => load.Dollars
    };

    internal bool Ready(LoadSummary load) => load.Count > 0 && load.Rejected == 0 &&
        Measure(load) >= Minimum && Measure(load) <= Maximum;

    internal string Display(LoadSummary load, string? rejectedItem = null)
    {
        var total = Measure(load);
        if (Kind == ExtractionKind.Weighted)
            return FormattableString.Invariant($"{total:0.#} / {Target:0.#} MASS");
        if (Precision)
        {
            var state = total < Minimum ? "UNDERLOADED" : total > Maximum ? "OVERLOADED" : "IN RANGE";
            var required = Minimum == Maximum ? Format(Minimum) : $"{Format(Minimum)}–{Format(Maximum)}";
            var unit = Kind == ExtractionKind.WeightPrecision ? " MASS" : "";
            return $"{Format(total)}{unit}  {state}\n{required}{unit} REQUIRED";
        }
        if (Kind == ExtractionKind.Gilded)
        {
            var requirement = FormattableString.Invariant($"{Format(total)} / {Format(Target)}\nMIN {MinimumCondition:0.##%} CONDITION");
            if (load.Rejected == 0)
                return requirement;
            if (string.IsNullOrWhiteSpace(rejectedItem))
                return $"{requirement}\nREMOVE {load.Rejected} {(load.Rejected == 1 ? "ITEM" : "ITEMS")}";
            var remaining = load.Rejected > 1 ? $" +{load.Rejected - 1}" : "";
            return $"{requirement}\nREMOVE {rejectedItem}{remaining}";
        }
        return $"{Format(total)} / {Format(Target)}{(Kind == ExtractionKind.Quantity ? " ITEMS" : "")}";
    }

    internal string Format(float amount) => Kind switch
    {
        ExtractionKind.Weighted or ExtractionKind.WeightPrecision => amount.ToString("0.##", CultureInfo.InvariantCulture),
        ExtractionKind.Quantity => amount.ToString("0", CultureInfo.InvariantCulture),
        _ => amount.ToString("$#,0", CultureInfo.InvariantCulture)
    };

    internal static ExtractionPlan Weighted(float threshold) =>
        new(ExtractionKind.Weighted, threshold, threshold, float.PositiveInfinity, 0, 1);

    internal static ExtractionPlan PrecisionPlan(ExtractionKind kind, float target, float minTolerance,
        float percent, float maxTolerance, bool allowExact, float payout)
    {
        var units = kind == ExtractionKind.ValuePrecision ? 1f : 0.01f;
        var rounded = MathF.Round(target / units);
        var tolerance = Math.Clamp(target * percent / 100f, minTolerance, Math.Max(minTolerance, maxTolerance));
        var spread = Math.Max(allowExact ? 0 : 1, MathF.Floor(tolerance / units));
        float Normalize(float count) => kind == ExtractionKind.ValuePrecision ? count : MathF.Round(count * units, 2);
        return new(kind, Normalize(rounded), Normalize(Math.Max(0, rounded - spread)), Normalize(rounded + spread), 0, payout);
    }
}
