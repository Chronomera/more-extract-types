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

internal readonly record struct RequirementProfile(int Level, float QuotaPerPoint, float Variation, bool Bonus)
{
    internal int LevelsAfterFirst => Math.Clamp(Level - 1, 0, 100);
    internal float Roll => float.IsFinite(Variation) ? Math.Clamp(Variation, 0f, 1f) : 0.5f;
    private float EstimatedQuota => Math.Min(40_000f, 9_000f + 1_000f * LevelsAfterFirst);
    private bool QuotaKnown => float.IsFinite(QuotaPerPoint) && QuotaPerPoint > 0f;

    internal float ValueBase(float bonusShare) => (QuotaKnown ? QuotaPerPoint : EstimatedQuota) * (Bonus ? bonusShare : 1f);

    internal float MassBase(float startingMass, float growthPerLevel)
    {
        var growth = Math.Clamp(1f + growthPerLevel * LevelsAfterFirst, 1f, 3f);
        var quotaScale = QuotaKnown && growthPerLevel > 0f
            ? Math.Clamp(MathF.Pow(QuotaPerPoint / EstimatedQuota, 0.2f), 0.85f, 1.3f)
            : 1f;
        return startingMass * growth * quotaScale;
    }

    internal float Vary(float target, float fraction) => target * (1f + (2f * Roll - 1f) * fraction);

    internal static float QuantityTarget(int level, int minimum, int maximum, float growth, float multiplier, float variationFactor)
    {
        maximum = Math.Max(minimum, maximum);
        var progressed = Math.Min((minimum + Math.Max(0, level - 1) * growth) * multiplier, maximum);
        return Math.Clamp(MathF.Ceiling(progressed * variationFactor), minimum, maximum);
    }

    internal float RewardFactor(float maximumBonus, bool shorterIsHarder = false)
    {
        var progression = Math.Clamp(LevelsAfterFirst / 9f, 0f, 1f);
        var pressure = shorterIsHarder ? 1f - Roll : Roll;
        return 1f + maximumBonus * (progression + pressure) * 0.5f;
    }

    internal static float PayoutMultiplier(float typeBase, float configuredFactor, float difficultyFactor) =>
        Math.Clamp(typeBase * configuredFactor * difficultyFactor, 0f, 20f);
}

internal static class PrecisionAnchors
{
    private const int SampleLimit = 96;
    private const int ShipmentLimit = 8;

    internal static float? FindNear(ExtractionPlan plan, IReadOnlyList<LoadSummary> valuables, float minimum = 0f)
    {
        if (plan.Kind is not (ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision))
            return null;
        var amounts = valuables.Select(valuable => plan.Kind == ExtractionKind.ValuePrecision ? valuable.Dollars : valuable.Mass)
            .Where(amount => float.IsFinite(amount) && amount > 0f).OrderBy(amount => amount).ToArray();
        if (amounts.Length == 0)
            return null;
        if (amounts.Length > SampleLimit)
        {
            var all = amounts;
            amounts = Enumerable.Range(0, SampleLimit).Select(i => all[(int)((long)i * (all.Length - 1) / (SampleLimit - 1))]).ToArray();
        }

        var best = 0f;
        var distance = float.PositiveInfinity;
        void Consider(float amount)
        {
            if (amount < minimum)
                return;
            var difference = Math.Abs(plan.Target - amount);
            if (difference < distance)
            {
                distance = difference;
                best = amount;
            }
        }

        for (var i = 0; i < amounts.Length; i++)
        {
            Consider(amounts[i]);
            for (var j = 0; j < i; j++)
                Consider(amounts[i] + amounts[j]);
        }

        // Larger requests need actual shipments, even when no single valuable or pair comes close.
        // Try a bounded greedy shipment from each sampled first item and never reuse an index.
        for (var first = 0; first < amounts.Length; first++)
        {
            var combined = amounts[first];
            var used = new HashSet<int> { first };
            for (var count = 1; count < ShipmentLimit && combined < plan.Target; count++)
            {
                var next = -1;
                var closest = float.PositiveInfinity;
                for (var i = 0; i < amounts.Length; i++)
                {
                    var remaining = Math.Abs(plan.Target - combined - amounts[i]);
                    if (remaining < closest && !used.Contains(i))
                    {
                        closest = remaining;
                        next = i;
                    }
                }
                if (next < 0)
                    break;
                combined += amounts[next];
                used.Add(next);
                Consider(combined);
            }
        }
        return best > 0f ? best : null;
    }
}

internal readonly record struct ExtractionPlan(ExtractionKind Kind, float Target, float Minimum, float Maximum,
    float MinimumCondition, float PayoutMultiplier, float Deadline = 0f)
{
    internal static bool HasConfirmableGoal(ExtractionKind kind) => kind is ExtractionKind.Weighted or ExtractionKind.Quantity or
        ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision or ExtractionKind.Gilded;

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
