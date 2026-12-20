using BepInEx.Configuration;

namespace MoreExtractTypes;

internal sealed class ExtractionSettings
{
    private readonly ConfigEntry<bool> enabled;
    private readonly ConfigEntry<ReplacementMode> mode;
    private readonly ConfigEntry<int> chance;
    private readonly ConfigEntry<bool> allowQuota;
    private readonly ConfigEntry<int> minimumStandard;
    private readonly ConfigEntry<int> maxCustom;
    private readonly ConfigEntry<bool> duplicates;
    private readonly ConfigEntry<bool> debug;
    private readonly ConfigEntry<float> targetVariance;
    private readonly ConfigEntry<float> massGrowth;
    private readonly ConfigEntry<float> bonusQuotaShare;
    private readonly ConfigEntry<float> difficultyPayout;
    private readonly Dictionary<ExtractionKind, TypeSettings> types = new();
    private readonly ConfigEntry<int> minQuantity;
    private readonly ConfigEntry<int> maxQuantity;
    private readonly ConfigEntry<float> quantityScaling;
    private readonly ConfigEntry<float> gildedCondition;
    private readonly ConfigEntry<float> gildedValue;
    private readonly PrecisionSettings valuePrecision;
    private readonly PrecisionSettings weightPrecision;

    internal ExtractionSettings(ConfigFile config)
    {
        const string global = "Distribution";
        enabled = config.Bind(global, "EnableMod", true, "Enable the extraction expansion.");
        mode = config.Bind(global, "ExtractionReplacementMode", ReplacementMode.BonusOnly,
            "Select Disabled, BonusOnly, StandardOnly or All. Unsupported replacements retain quota behavior.");
        chance = Range(config, global, "CustomExtractionChance", 100, 0, 100, "Chance in percent for each eligible point to enter the weighted draw.");
        allowQuota = config.Bind(global, "AllowStandardQuota", true, "Allow mandatory stock extractors to stay Standard Quota in the weighted draw.");
        minimumStandard = Range(config, global, "PreserveMinimumStandardExtractions", 0, 0, 64, "Mandatory points to keep as standard quota before drawing.");
        maxCustom = Range(config, global, "MaximumCustomExtractions", -1, -1, 64, "Custom points per level. -1 is unlimited.");
        duplicates = config.Bind(global, "AllowDuplicateTypes", true, "Allow multiple points of the same custom type per level.");
        debug = config.Bind(global, "EnableDebugLogging", false, "Log extraction assignment decisions.");

        const string requirements = "Requirements";
        targetVariance = Range(config, requirements, "TargetVarianceFraction", 0.20f, 0f, 0.80f,
            "Maximum variation either side of the calculated custom requirement. 0.20 gives ±20%. Quantity still respects its configured bounds.");
        massGrowth = Range(config, requirements, "MassGrowthPerLevel", 0.09f, 0f, 0.50f,
            "Mass requirement growth per run level after the first. The native quota also adjusts mass targets when this setting is nonzero.");
        bonusQuotaShare = Range(config, requirements, "BonusQuotaShare", 0.35f, 0.05f, 1f,
            "Starting dollar goal of optional value-based extractors, as a fraction of an ordinary extractor's quota share.");
        difficultyPayout = Range(config, requirements, "DifficultyPayoutBonus", 0.20f, 0f, 1f,
            "Maximum additional proportional reward for difficult custom contracts and later run levels. Standard Quota and the legacy Weighted payout use their base multiplier.");

        var defaults = new (ExtractionKind Kind, int Weight, bool Standard, float Payout)[]
        {
            (ExtractionKind.StandardQuota, 30, true, 1f), (ExtractionKind.Weighted, 20, false, 1f),
            (ExtractionKind.Quantity, 15, true, 1.15f), (ExtractionKind.ValuePrecision, 10, true, 1.35f),
            (ExtractionKind.WeightPrecision, 10, true, 1.4f), (ExtractionKind.Gilded, 10, true, 1.5f),
            (ExtractionKind.ConveyorChutes, 15, false, 5f), (ExtractionKind.Balanced, 8, false, 1.5f),
            (ExtractionKind.Expiring, 8, false, 1.15f)
        };
        foreach (var (kind, weight, standard, payout) in defaults)
            types.Add(kind, new TypeSettings(config, kind, weight, standard, payout));

        minQuantity = Range(config, "Quantity", "MinimumQuantity", 3, 1, 64, "Minimum number of individual valuables.");
        maxQuantity = Range(config, "Quantity", "MaximumQuantity", 8, 1, 64, "Maximum number of individual valuables required.");
        quantityScaling = Range(config, "Quantity", "QuantityScalingMultiplier", 0.5f, 0f, 10f, "Additional valuables per run level after the first.");
        valuePrecision = new PrecisionSettings(config, ExtractionKind.ValuePrecision, 250f, 1_500f);
        weightPrecision = new PrecisionSettings(config, ExtractionKind.WeightPrecision, 0.5f, 4f);
        gildedCondition = Range(config, "Gilded", "MinimumConditionPercentage", 95f, 0f, 100f, "Minimum remaining value of each valuable, as a percentage of its original value.");
        gildedValue = Range(config, "Gilded", "RequiredValueMultiplier", 1f, 0.1f, 10f, "Multiplier on the base dollar target for Gilded.");
        Balanced = BalanceSettings.Bind(config);
        Expiring = new ExpiringSettings(config);
    }

    internal bool AllowsStandard => enabled.Value && mode.Value is ReplacementMode.StandardOnly or ReplacementMode.All;
    internal bool AllowsBonus => enabled.Value && mode.Value is ReplacementMode.BonusOnly or ReplacementMode.All;
    internal int MinimumStandard => minimumStandard.Value;
    internal bool Debug => debug.Value;
    internal BalanceSettings Balanced { get; }
    internal ExpiringSettings Expiring { get; }

    internal ExtractionKind Choose(ExtractionSelection selection, bool bonus, int level, Random random, Func<ExtractionKind, bool> supported)
    {
        if (!(bonus ? AllowsBonus : AllowsStandard))
            return ExtractionKind.StandardQuota;
        return selection.Choose(types.Values.Select(type => type.SpawnRule).ToArray(), bonus, level, chance.Value,
            allowQuota.Value, maxCustom.Value, duplicates.Value, random, supported);
    }

    internal ExtractionPlan MakePlan(ExtractionKind kind, RequirementProfile profile, float? feasibleTarget = null)
    {
        var type = types[kind];
        var multiplier = Finite(type.Requirement.Value, 1f);
        var variance = Finite(targetVariance.Value, 0.20f);
        var quota = profile.ValueBase(Finite(bonusQuotaShare.Value, 0.35f));
        var mass = profile.MassBase(Finite(Plugin.Threshold.Value, 16f), Finite(massGrowth.Value, 0.09f));
        var variesByPoint = kind switch
        {
            ExtractionKind.ConveyorChutes => false,
            ExtractionKind.Expiring => Expiring.Varies,
            ExtractionKind.Quantity => variance > 0f && maxQuantity.Value > minQuantity.Value,
            _ => variance > 0f
        };
        var rewardProfile = variesByPoint ? profile : profile with { Variation = 0.5f };
        var payoutFactor = kind is ExtractionKind.StandardQuota or ExtractionKind.Weighted ? 1f :
            rewardProfile.RewardFactor(Finite(difficultyPayout.Value, 0.20f), shorterIsHarder: kind == ExtractionKind.Expiring);
        var payout = RequirementProfile.PayoutMultiplier(type.BasePayout, Finite(type.Payout.Value, 1f), payoutFactor);
        var massTarget = Math.Clamp(profile.Vary(mass, variance) * multiplier, 0.01f, 10_000f);
        var valueTarget = MathF.Ceiling(Math.Clamp(profile.Vary(quota, variance) * multiplier, 1f, 100_000_000f));
        if (kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision)
        {
            var precision = kind == ExtractionKind.ValuePrecision ? valuePrecision : weightPrecision;
            return precision.Plan(kind, kind == ExtractionKind.ValuePrecision ? valueTarget : massTarget, feasibleTarget, payout);
        }

        var condition = kind == ExtractionKind.Gilded ? Finite(gildedCondition.Value, 95f) / 100f : 0f;
        var target = kind switch
        {
            ExtractionKind.Weighted => Math.Clamp(MathF.Round(massTarget * 10f) / 10f, 1f, 100f),
            ExtractionKind.Quantity => RequirementProfile.QuantityTarget(profile.Level, minQuantity.Value, maxQuantity.Value,
                Finite(quantityScaling.Value, 0.5f), multiplier, profile.Vary(1f, variance)),
            ExtractionKind.Gilded => MathF.Ceiling(Math.Clamp(valueTarget * Finite(gildedValue.Value, 1f), 1f, 100_000_000f)),
            ExtractionKind.ConveyorChutes => 0,
            ExtractionKind.Balanced => MathF.Ceiling(Math.Clamp(valueTarget * Balanced.RequiredValueMultiplier, 1f, 100_000_000f)),
            ExtractionKind.Expiring => 0,
            _ => valueTarget
        };
        return new(kind, target, target, float.PositiveInfinity, condition, payout);
    }

    internal ExtractionPlan WithPrecisionTarget(ExtractionPlan plan, float target)
    {
        if (plan.Kind is not (ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision) || !float.IsFinite(target) || target <= 0f)
            return plan;
        var precision = plan.Kind == ExtractionKind.ValuePrecision ? valuePrecision : weightPrecision;
        return precision.Plan(plan.Kind, plan.Target, target, plan.PayoutMultiplier) with { Deadline = plan.Deadline };
    }

    internal static ConfigEntry<T> Range<T>(ConfigFile config, string section, string key, T fallback, T low, T high, string description)
        where T : IComparable => config.Bind(section, key, fallback, new ConfigDescription(description, new AcceptableValueRange<T>(low, high)));

    internal static float Finite(float value, float fallback) => float.IsFinite(value) ? value : fallback;

    private sealed class TypeSettings
    {
        private readonly ExtractionKind kind;
        private readonly ConfigEntry<bool> enabled;
        private readonly ConfigEntry<int> weight;
        private readonly ConfigEntry<bool> standard;
        private readonly ConfigEntry<bool>? bonus;
        private readonly ConfigEntry<int> minimumLevel;
        private readonly ConfigEntry<int> maximumLevel;
        private readonly ConfigEntry<int> limit;

        internal TypeSettings(ConfigFile config, ExtractionKind kind, int weight, bool standard, float payout)
        {
            this.kind = kind;
            var section = kind.ToString();
            enabled = config.Bind(section, "Enabled", true, "Include this type in eligible draws.");
            this.weight = Range(config, section, "SpawnWeight", weight, 0, 1_000, "Relative draw weight. Zero excludes this type.");
            this.standard = config.Bind(section, "AllowOnStandardExtractions", standard, "Allow this type on compatible mandatory extraction points.");
            if (kind != ExtractionKind.StandardQuota)
                bonus = config.Bind(section, "AllowOnBonusExtractions", true, "Allow this type at compatible optional bonus points.");
            minimumLevel = Range(config, section, "MinimumLevel", 1, 1, 1_000, "First one-based run level on which this type is eligible.");
            maximumLevel = Range(config, section, "MaximumLevel", -1, -1, 1_000, "Last eligible run level. -1 is unlimited.");
            limit = Range(config, section, "MaximumInstancesPerLevel", -1, -1, 64, "Maximum copies per level. -1 is unlimited.");
            Requirement = Range(config, section, "RequirementMultiplier", 1f, 0.1f, 10f, "Multiplier applied once to the type's base requirement.");
            BasePayout = payout;
            Payout = Range(config, section, "PayoutMultiplier", 1f, 0f, 20f,
                FormattableString.Invariant($"Factor on this type's {payout:0.##}x base currency and haul payout. The Requirements difficulty bonus also applies to custom contracts."));
        }

        internal ConfigEntry<float> Requirement { get; }
        internal ConfigEntry<float> Payout { get; }
        internal float BasePayout { get; }
        internal SpawnRule SpawnRule => new(kind, enabled.Value, weight.Value, standard.Value, bonus?.Value == true,
            minimumLevel.Value, maximumLevel.Value < 0 ? -1 : Math.Max(minimumLevel.Value, maximumLevel.Value), limit.Value);
    }

    private sealed class PrecisionSettings
    {
        private readonly ConfigEntry<float> multiplier;
        private readonly ConfigEntry<float> min;
        private readonly ConfigEntry<float> max;
        private readonly ConfigEntry<float> percentage;
        private readonly ConfigEntry<bool> allowExact;

        internal PrecisionSettings(ConfigFile config, ExtractionKind kind, float minimum, float maximum)
        {
            var section = kind.ToString();
            var units = kind == ExtractionKind.ValuePrecision ? "dollars" : "mass units";
            multiplier = Range(config, section, "TargetRequirementMultiplier", 1f, 0.1f, 10f, "Additional multiplier on the desired precision target.");
            min = Range(config, section, "MinimumTolerance", minimum, 0f, 100_000f, $"Minimum tolerance either side of the target, in {units}.");
            max = Range(config, section, "MaximumTolerance", maximum, 0f, 100_000f, $"Maximum tolerance either side of the target, in {units}.");
            percentage = Range(config, section, "PercentageTolerance", 15f, 0f, 100f, "Tolerance either side of the target, as a percentage of the target.");
            allowExact = config.Bind(section, "AllowExactPrecision", false, "Permit a zero-width tolerance when the tolerance settings produce one.");
        }

        internal ExtractionPlan Plan(ExtractionKind kind, float target, float? feasibleTarget, float payout) =>
            ExtractionPlan.PrecisionPlan(kind, feasibleTarget ?? target * Finite(multiplier.Value, 1f), Finite(min.Value, 0f),
                Finite(percentage.Value, 15f), Finite(max.Value, 0f), allowExact.Value, payout);
    }
}

internal sealed class ExpiringSettings
{
    private readonly ConfigEntry<float> minimum;
    private readonly ConfigEntry<float> maximum;
    private readonly ConfigEntry<float> scaling;
    private readonly ConfigEntry<float> warning;
    private readonly ConfigEntry<bool> manual;
    private readonly ConfigEntry<bool> remote;

    internal ExpiringSettings(ConfigFile config)
    {
        const string section = "Expiring";
        minimum = ExtractionSettings.Range(config, section, "MinimumDepartureTime", 120f, 1f, 3_600f, "Earliest departure, in seconds since level start.");
        maximum = ExtractionSettings.Range(config, section, "MaximumDepartureTime", 240f, 1f, 3_600f, "Latest departure, in seconds since level start.");
        scaling = ExtractionSettings.Range(config, section, "DepartureTimeScaling", 0f, 0f, 120f, "Seconds added to the deadline per run level after the first.");
        manual = config.Bind(section, "AllowManualActivation", false, "Allow pressing the extraction control before the automatic departure.");
        warning = ExtractionSettings.Range(config, section, "WarningTime", 20f, 0f, 3_600f, "Begin departure warnings this many seconds before the deadline.");
        remote = config.Bind(section, "ShowRemoteCountdown", false, "Show a remote countdown after first approaching the extraction.");
    }

    internal bool Manual => manual.Value;
    internal bool Remote => remote.Value;
    internal bool Varies => ExtractionSettings.Finite(maximum.Value, 240f) > ExtractionSettings.Finite(minimum.Value, 120f);
    internal float Warning => ExtractionSettings.Finite(warning.Value, 20f);

    internal float Deadline(int level, Random random)
        => Deadline(level, (float)random.NextDouble());

    internal float Deadline(int level, float roll)
    {
        var start = ExtractionSettings.Finite(minimum.Value, 120f);
        var end = Math.Max(start, ExtractionSettings.Finite(maximum.Value, 240f));
        return start + (end - start) * Math.Clamp(ExtractionSettings.Finite(roll, 0.5f), 0f, 1f) +
            Math.Max(0, level - 1) * ExtractionSettings.Finite(scaling.Value, 0f);
    }
}
