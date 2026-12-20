using MoreExtractTypes;

internal static class ExtractionChecks
{
    internal static void Run()
    {
        var checks = 0;
        var quota = new SpawnRule(ExtractionKind.StandardQuota, true, 30, true, true, 1, -1, -1);
        var quantity = new SpawnRule(ExtractionKind.Quantity, true, 15, true, true, 1, -1, -1);
        var gilded = new SpawnRule(ExtractionKind.Gilded, true, 5, true, true, 1, -1, -1);
        SpawnRule[] weightedPool = [quota, quantity, gilded];

        Verify(Draw(weightedPool, [0, 29], bonus: false) == ExtractionKind.StandardQuota, "last mandatory quota ticket");
        Verify(Draw(weightedPool, [0, 30], bonus: false) == ExtractionKind.Quantity, "first Quantity ticket");
        Verify(Draw(weightedPool, [0, 44], bonus: false) == ExtractionKind.Quantity, "last Quantity ticket");
        Verify(Draw(weightedPool, [0, 45], bonus: false) == ExtractionKind.Gilded, "first Gilded ticket");
        Verify(Draw(weightedPool, [0, 49], bonus: false) == ExtractionKind.Gilded, "last Gilded ticket");
        Verify(Draw(weightedPool, [0, 0], bonus: false, allowQuota: false) == ExtractionKind.Quantity, "excluding quota removes it from the mandatory draw");
        Verify(Draw(weightedPool, [0, 0]) == ExtractionKind.Quantity, "optional draws exclude quota even with legacy bonus permission enabled");
        Verify(Draw([quota], [0]) == ExtractionKind.StandardQuota, "an optional pool containing only quota declines to assign a custom type");
        Verify(Draw(weightedPool, [24, 0], chance: 25, allowQuota: false) == ExtractionKind.Quantity, "chance accepts the last eligible roll");
        Verify(Draw(weightedPool, [25], chance: 25, allowQuota: false) == ExtractionKind.StandardQuota, "chance failure preserves quota");
        Verify(Draw([quantity], [0], chance: 0, allowQuota: false) == ExtractionKind.StandardQuota, "zero chance preserves quota");

        Verify(Draw([quantity with { Weight = 0 }], [0], allowQuota: false) == ExtractionKind.StandardQuota, "zero weight falls back to quota");
        Verify(Draw([quantity with { Enabled = false }], [0], allowQuota: false) == ExtractionKind.StandardQuota, "disabled type falls back to quota");
        Verify(Draw([quantity], [0], allowQuota: false, supported: _ => false) == ExtractionKind.StandardQuota, "unsupported assignment preserves quota");
        Verify(Draw([], [0], allowQuota: false) == ExtractionKind.StandardQuota, "empty pool preserves quota");
        Verify(Draw([quantity with { Bonus = false }], [0], allowQuota: false) == ExtractionKind.StandardQuota, "standard-only type cannot appear on a bonus point");
        Verify(Draw([quantity with { Standard = false }], [0], bonus: false, allowQuota: false) == ExtractionKind.StandardQuota, "bonus-only type cannot appear on a standard point");
        Verify(Draw([quantity with { Standard = false }], [0, 0], allowQuota: false) == ExtractionKind.Quantity, "bonus-only type appears on a bonus point");
        Verify(Draw([quantity with { Bonus = false }], [0, 0], bonus: false, allowQuota: false) == ExtractionKind.Quantity, "standard-only type appears on a standard point");
        var bounded = quantity with { MinimumLevel = 3, MaximumLevel = 5 };
        Verify(Draw([bounded], [0], level: 2, allowQuota: false) == ExtractionKind.StandardQuota, "minimum level excludes an earlier round");
        Verify(Draw([bounded], [0, 0], level: 3, allowQuota: false) == ExtractionKind.Quantity, "minimum level is inclusive");
        Verify(Draw([bounded], [0, 0], level: 5, allowQuota: false) == ExtractionKind.Quantity, "maximum level is inclusive");
        Verify(Draw([bounded], [0], level: 6, allowQuota: false) == ExtractionKind.StandardQuota, "maximum level excludes a later round");

        var selection = new ExtractionSelection();
        Verify(Draw([quota, quantity], [0, 0], bonus: false, selection: selection, maxCustom: 1) == ExtractionKind.StandardQuota, "quota participates in a capped mandatory draw");
        Verify(Draw([quantity], [0, 0], selection: selection, maxCustom: 1) == ExtractionKind.Quantity, "quota never spends the custom cap");
        Verify(Draw([quantity, gilded], [], selection: selection, maxCustom: 1) == ExtractionKind.StandardQuota, "global cap blocks other custom types");
        selection.Cancel(ExtractionKind.Quantity);
        selection.Cancel(ExtractionKind.Quantity);
        Verify(Draw([gilded], [0, 0], selection: selection, maxCustom: 1) == ExtractionKind.Gilded, "failed placement releases a reserved count once");
        Verify(Draw([quantity], [], selection: selection, maxCustom: 1) == ExtractionKind.StandardQuota, "repeated cancellation cannot underflow the custom count");
        Verify(Draw([quantity], [], maxCustom: 0) == ExtractionKind.StandardQuota, "zero custom cap preserves quota");

        selection = new ExtractionSelection();
        Verify(Draw([quantity], [0, 0], selection: selection, duplicates: false) == ExtractionKind.Quantity, "the first copy passes a no-duplicates policy");
        Verify(Draw([quantity], [0], bonus: false, selection: selection, duplicates: false) == ExtractionKind.StandardQuota, "duplicate protection spans slots in the same selection policy");
        Verify(Draw([quantity, gilded], [0, 0], selection: selection, duplicates: false) == ExtractionKind.Gilded, "duplicated type is excluded without blocking other types");
        selection = new ExtractionSelection();
        var oneQuantity = quantity with { Limit = 1 };
        Verify(Draw([oneQuantity], [0, 0], selection: selection) == ExtractionKind.Quantity, "first copy spends the instance limit");
        Verify(Draw([oneQuantity], [0], selection: selection) == ExtractionKind.StandardQuota, "per-type limit applies when duplicates are enabled");
        Verify(Draw([quantity], [0, 0], selection: selection) == ExtractionKind.Quantity, "unlimited per-type setting permits repeats");

        var weightPlan = ExtractionPlan.Weighted(16);
        Verify(!weightPlan.Ready(new LoadSummary(2, 15.99f, 50_000)), "weighted extraction requires the mass threshold regardless of price");
        Verify(weightPlan.Ready(new LoadSummary(2, 16f, 150)), "weighted threshold is inclusive");
        Verify(weightPlan.PayoutMultiplier == 1f, "legacy Weighted retains native monetary credit");

        var quantityPlan = new ExtractionPlan(ExtractionKind.Quantity, 3, 3, float.PositiveInfinity, 0, 1);
        Verify(!quantityPlan.Ready(new LoadSummary(2, 100f, 50_000)), "too few valuables cannot be rescued by mass or dollars");
        Verify(quantityPlan.Ready(new LoadSummary(3, 0.4f, 100)), "distinct valuable count at the Quantity threshold is sufficient");
        Verify(quantityPlan.Ready(new LoadSummary(4, 0.5f, 120)), "Quantity accepts loads above the threshold");
        Verify(!quantityPlan.Ready(new LoadSummary(2, 0.4f, 100)), "removal of the deciding valuable clears readiness");

        var valuePlan = ExtractionPlan.PrecisionPlan(ExtractionKind.ValuePrecision, 5_000, 250, 10, 700, false, 1.25f);
        Verify(valuePlan.Minimum == 4_500 && valuePlan.Maximum == 5_500, "percentage tolerance yields the expected dollar range");
        Verify(valuePlan.Ready(new LoadSummary(1, 0, 4_500)) && valuePlan.Ready(new LoadSummary(1, 0, 5_500)), "both value endpoints are inclusive");
        Verify(!valuePlan.Ready(new LoadSummary(1, 0, 4_499)) && !valuePlan.Ready(new LoadSummary(1, 0, 5_501)), "both sides outside the value range fail");
        Verify(valuePlan.Display(new LoadSummary(1, 0, 4_499)).Contains("UNDERLOADED") &&
            valuePlan.Display(new LoadSummary(1, 0, 5_501)).Contains("OVERLOADED") &&
            valuePlan.Display(new LoadSummary(1, 0, 5_000)).Contains("$4,500–$5,500 REQUIRED"),
            "the display states the accepted value range and explains both failures");
        Verify(valuePlan.PayoutMultiplier == 1.25f, "precision retains the configured payout multiplier for settlement");

        var maxClamped = ExtractionPlan.PrecisionPlan(ExtractionKind.ValuePrecision, 5_000, 250, 100, 700, false, 1);
        Verify(maxClamped.Minimum == 4_300 && maxClamped.Maximum == 5_700, "maximum tolerance caps a high percentage");
        var minClamped = ExtractionPlan.PrecisionPlan(ExtractionKind.ValuePrecision, 5_000, 250, 0, 700, false, 1);
        Verify(minClamped.Minimum == 4_750 && minClamped.Maximum == 5_250, "minimum tolerance raises a low percentage");
        var reversed = ExtractionPlan.PrecisionPlan(ExtractionKind.ValuePrecision, 5_000, 250, 50, 100, false, 1);
        Verify(reversed.Minimum == 4_750 && reversed.Maximum == 5_250, "reversed tolerances normalize to the minimum");

        var massPlan = ExtractionPlan.PrecisionPlan(ExtractionKind.WeightPrecision, 16.004f, 0, 0, 0, false, 1);
        Verify(massPlan.Target == 16f && massPlan.Minimum == 15.99f && massPlan.Maximum == 16.01f, "weight rounds to hundredths and retains a nonzero tolerance");
        Verify(massPlan.Ready(new LoadSummary(1, 15.99f, 0)) && massPlan.Ready(new LoadSummary(1, 16.01f, 0)), "both mass endpoints are inclusive");
        Verify(massPlan.Ready(new LoadSummary(1, 16.014f, 0)) &&
            massPlan.Display(new LoadSummary(1, 16.014f, 0)).StartsWith("16.01 MASS", StringComparison.Ordinal),
            "the mass readout gives the unit and uses the readiness calculation's rounding");
        Verify(!massPlan.Ready(new LoadSummary(1, 16.016f, 0)) && !massPlan.Ready(new LoadSummary(1, 15.984f, 0)), "both sides outside the rounded mass range fail");
        var exact = ExtractionPlan.PrecisionPlan(ExtractionKind.ValuePrecision, 5_000, 0, 0, 0, true, 1);
        Verify(exact.Minimum == exact.Maximum && exact.Ready(new LoadSummary(1, 0, 5_000)) &&
            !exact.Ready(new LoadSummary(1, 0, 4_999)), "exact precision works after explicit opt-in");
        var zeroTarget = ExtractionPlan.PrecisionPlan(ExtractionKind.ValuePrecision, 0, 0, 0, 0, true, 1);
        Verify(!zeroTarget.Ready(new LoadSummary(0, 0, 0)), "even exact zero cannot process an empty load");

        var gildedPlan = new ExtractionPlan(ExtractionKind.Gilded, 4_000, 4_000, float.PositiveInfinity, 0.95f, 1);
        Verify(gildedPlan.Ready(new LoadSummary(2, 3f, 4_000)), "qualifying Gilded valuables at the target are accepted");
        Verify(!gildedPlan.Ready(new LoadSummary(2, 3f, 10_000, 1)), "a rejected Gilded valuable blocks an otherwise qualifying load");
        var rejectedLoad = new LoadSummary(2, 3f, 10_000, 2);
        Verify(gildedPlan.Display(rejectedLoad).Contains("MIN 95% CONDITION\nREMOVE 2 ITEMS") &&
            gildedPlan.Display(rejectedLoad, "Music Box").Contains("REMOVE Music Box +1"),
            "the condition readout gives the threshold, a named rejection when known, and the rejected count");
        Verify(!gildedPlan.Ready(new LoadSummary(1, 2f, 3_999)), "Gilded loses readiness when qualifying value drops below the target");
        Verify(LiftRules.NativeCredit(7_999) == 7 && LiftRules.NativeCredit(-2_000) == 0, "native credit uses whole thousands of actual nonnegative dollars");

        Console.WriteLine($"{checks} checks passed for distribution, weighted, quantity, precision, and gilded rules.");

        void Verify(bool passed, string scenario)
        {
            if (!passed)
                throw new InvalidOperationException($"Extraction rules check failed: {scenario}.");
            checks++;
        }
    }

    private static ExtractionKind Draw(SpawnRule[] rules, int[] rolls, bool bonus = true, int level = 1,
        int chance = 100, bool allowQuota = true, int maxCustom = -1, bool duplicates = true,
        ExtractionSelection? selection = null, Func<ExtractionKind, bool>? supported = null)
    {
        var random = new DrawRandom(rolls);
        var chosen = (selection ?? new ExtractionSelection()).Choose(rules, bonus, level, chance, allowQuota,
            maxCustom, duplicates, random, supported ?? (_ => true));
        if (!random.AllRollsUsed)
            throw new InvalidOperationException("The selection used fewer random rolls than expected.");
        return chosen;
    }

    private sealed class DrawRandom(int[] rolls) : Random
    {
        private int index;

        internal bool AllRollsUsed => index == rolls.Length;

        public override int Next(int maxValue)
        {
            if (index >= rolls.Length || rolls[index] < 0 || rolls[index] >= maxValue)
                throw new InvalidOperationException($"Unexpected random draw below {maxValue} with index {index}.");
            return rolls[index++];
        }
    }
}
