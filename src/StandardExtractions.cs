using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal static class StandardExtractions
{
    private static readonly AccessTools.FieldRef<RoundDirector, List<GameObject>> RegisteredPoints =
        AccessTools.FieldRefAccess<RoundDirector, List<GameObject>>("extractionPointList");
    private static readonly AccessTools.FieldRef<RoundDirector, List<PhysGrabObject>> RegisteredObjects =
        AccessTools.FieldRefAccess<RoundDirector, List<PhysGrabObject>>("physGrabObjects");
    private static readonly AccessTools.FieldRef<RoundDirector, int> RequiredPoints =
        AccessTools.FieldRefAccess<RoundDirector, int>("extractionPoints");
    private static readonly AccessTools.FieldRef<RoundDirector, int> RequiredHaul =
        AccessTools.FieldRefAccess<RoundDirector, int>("haulGoal");
    private static readonly AccessTools.FieldRef<RoundDirector, int> BankedHaul =
        AccessTools.FieldRefAccess<RoundDirector, int>("extractionPointSurplus");
    private static readonly AccessTools.FieldRef<RoundDirector, int> CurrentHaul =
        AccessTools.FieldRefAccess<RoundDirector, int>("currentHaul");
    private static readonly AccessTools.FieldRef<RoundDirector, bool> PointsFetched =
        AccessTools.FieldRefAccess<RoundDirector, bool>("extractionPointsFetched");
    private static readonly AccessTools.FieldRef<RoundDirector, ExtractionPoint> CurrentPoint =
        AccessTools.FieldRefAccess<RoundDirector, ExtractionPoint>("extractionPointCurrent");
    private static readonly AccessTools.FieldRef<ExtractionPoint, bool> Shop =
        AccessTools.FieldRefAccess<ExtractionPoint, bool>("isShop");
    private static readonly AccessTools.FieldRef<ExtractionPoint, bool> CompletedOnActivation =
        AccessTools.FieldRefAccess<ExtractionPoint, bool>("isCompletedRightAway");
    private static readonly AccessTools.FieldRef<ExtractionPoint, bool> StartState =
        AccessTools.FieldRefAccess<ExtractionPoint, bool>("stateStart");
    private static readonly AccessTools.FieldRef<ExtractionPoint, ExtractionPoint.State> PointState =
        AccessTools.FieldRefAccess<ExtractionPoint, ExtractionPoint.State>("currentState");
    private static readonly AccessTools.FieldRef<ExtractionPoint, bool> TubeHit =
        AccessTools.FieldRefAccess<ExtractionPoint, bool>("tubeHit");
    private static readonly AccessTools.FieldRef<ExtractionPoint, float> SuccessDelay =
        AccessTools.FieldRefAccess<ExtractionPoint, float>("successDelay");
    private static readonly AccessTools.FieldRef<ValuableObject, RoomVolumeCheck> ValuableRoom =
        AccessTools.FieldRefAccess<ValuableObject, RoomVolumeCheck>("roomVolumeCheck");
    private static readonly Action<ExtractionPoint, ExtractionPoint.State> SetState =
        AccessTools.MethodDelegate<Action<ExtractionPoint, ExtractionPoint.State>>(
        AccessTools.DeclaredMethod(typeof(ExtractionPoint), "StateSet"));
    private static readonly Action<ExtractionPoint> RestoreHaulText = AccessTools.MethodDelegate<Action<ExtractionPoint>>(
        AccessTools.DeclaredMethod(typeof(ExtractionPoint), "SetHaulText"));

    private static readonly Dictionary<ExtractionPoint, AssignedPoint> Assigned = new();
    private static RoundDirector? plannedRound;

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(RoundDirector), "Update"), postfix: Hook(nameof(AssignPoints)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(ExtractionPoint), "StateSet"), prefix: Hook(nameof(BeginSuccess)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(ExtractionPoint), "CancelExtraction"),
            prefix: Hook(nameof(VerifyCargo)), postfix: Hook(nameof(RecordCommit)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(ExtractionPoint), "StateActive"), postfix: Hook(nameof(ShowLoad)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(ExtractionPoint), "StateComplete"),
            prefix: Hook(nameof(BeforeCompletion)), postfix: Hook(nameof(ApplyPayoutMultiplier)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(ExtractionPoint), "StateTaxReturn"),
            prefix: Hook(nameof(BeforeTaxReturn)), postfix: Hook(nameof(ApplyPayoutMultiplier)));
    }

    internal static void Clear()
    {
        foreach (var entry in Assigned.Values)
            entry.RestorePresentation();
        Assigned.Clear();
        plannedRound = null;
    }

    private static HarmonyMethod Hook(string name) => new(typeof(StandardExtractions), name);

    internal static bool TryGetQuotaShare(out float dollars)
    {
        dollars = 0f;
        var round = RoundDirector.instance;
        var generator = LevelGenerator.Instance;
        if (!round || !generator || round.gameObject.scene != generator.gameObject.scene || !PointsFetched(round))
            return false;
        var points = RequiredPoints(round);
        if (points <= 0)
            return false;
        dollars = RequiredHaul(round) / points;
        return dollars > 0f;
    }

    private static void AssignPoints(RoundDirector __instance)
    {
        if (__instance != RoundDirector.instance)
            return;
        if (!ReferenceEquals(plannedRound, null) && !ReferenceEquals(plannedRound, __instance))
            Clear();
        if (!Plugin.Settings.AllowsStandard || !SemiFunc.IsMasterClientOrSingleplayer() || InspectionMode.Active ||
            !LevelGenerator.Instance || !LevelGenerator.Instance.Generated ||
            !SemiFunc.RunIsLevel() || SemiFunc.RunIsTutorial() || SemiFunc.RunIsRecording() || SemiFunc.GameEventIsHalloween() ||
            !PointsFetched(__instance) || __instance == plannedRound)
            return;

        var required = RequiredPoints(__instance);
        if (required <= 0 || RequiredHaul(__instance) <= 0 ||
            !RequiredMissionSupply.Ready(__instance, RequiredHaul(__instance) / required))
            return;

        // ExtractionPoint.Start adds its game object to this roster and increments the stock required point count.
        Clear();
        plannedRound = __instance;
        if (SemiFunc.IsMultiplayer())
            return;
        var roster = RegisteredPoints(__instance);
        if (required <= 0 || roster.Count != required || RequiredHaul(__instance) <= 0)
            return;

        var points = roster.Where(point => point && point.scene == __instance.gameObject.scene)
            .Select(point => point.GetComponent<ExtractionPoint>())
            .Where(point => point && !Shop(point) && !CompletedOnActivation(point))
            .OrderBy(point => point.transform.position.x).ThenBy(point => point.transform.position.z)
            .ThenBy(point => point.transform.position.y).ToArray();
        if (points.Length != required || points.Distinct().Count() != required)
            return;

        var level = MissionClock.Level;
        var nativeShare = RequiredHaul(__instance) / required;
        var pool = ReadWorldLoot(__instance);
        pool.RemoveAll(item => RequiredMissionSupply.Reserved(item.Physical) ||
            RequiredMissionSupply.HasSurvey && !RequiredMissionSupply.Reachable(item.Physical));
        var nativeRemaining = points.Count(point => !RequiredMissionSupply.Replaced(point));
        var random = new System.Random(Guid.NewGuid().GetHashCode());
        var initialPool = pool.Select(RequiredMissionSupply.Measure).ToArray();
        var drafts = new List<ExtractionPlan>();

        for (var index = 0; index < points.Length; index++)
        {
            var point = points[index];
            if (RequiredMissionSupply.Replaced(point))
                continue;
            nativeRemaining--;
            var volume = point.roomVolume ? point.roomVolume.GetComponentInChildren<RoomVolume>(true) : null;
            var budget = pool.Sum(item => (long)item.Dollars) - (long)nativeRemaining * nativeShare;
            var candidates = new Dictionary<ExtractionKind, Candidate>();
            if (index >= Plugin.Settings.MinimumStandard && volume && volume.Extraction && point.haulGoalScreen)
            {
                var profile = new RequirementProfile(level, nativeShare, (float)random.NextDouble(), Bonus: false);
                foreach (var kind in SupportedTypes)
                {
                    var plan = Plugin.Settings.MakePlan(kind, profile);
                    var witness = FindWitness(plan, pool, nativeShare, budget, chooseTarget: true);
                    if (witness is null)
                        continue;
                    if (IsPrecision(kind))
                    {
                        var metric = kind == ExtractionKind.ValuePrecision
                            ? witness.Sum(item => item.Dollars)
                            : witness.Sum(item => item.Mass);
                        plan = Plugin.Settings.WithPrecisionTarget(plan, metric);
                    }
                    if (plan.Ready(Summarize(witness)) && RequiredMissionSupply.TryWithMargin(
                        NativeAllocationGoals(drafts, plan, nativeShare, nativeRemaining), initialPool, 0, out var allocation, out _))
                        candidates.Add(kind, new Candidate(plan, allocation[drafts.Count].Items.Select(item => item.Item).ToList()));
                }

                var selected = Plugin.Settings.Choose(Plugin.Selection, bonus: false, level, random,
                    kind => kind == ExtractionKind.StandardQuota || candidates.ContainsKey(kind));
                if (candidates.TryGetValue(selected, out var candidate))
                {
                    Assigned.Add(point, new AssignedPoint(point, volume, candidate.Plan));
                    drafts.Add(candidate.Plan);
                    RemoveWitness(pool, candidate.Witness);
                    Plugin.Log.LogInfo($"Standard extraction at {point.transform.position}: {selected}; stock quota share ${nativeShare}.");
                    continue;
                }
            }

            // Reserve a conservative, disjoint stock shipment for ordinary quota points as well.
            var stock = new RequirementProfile(level, nativeShare, 0.5f, Bonus: false);
            drafts.Add(new(ExtractionKind.StandardQuota, nativeShare, nativeShare, float.PositiveInfinity, 0f, 1f));
            var stockShipment = FindWitness(Plugin.Settings.MakePlan(ExtractionKind.StandardQuota, stock),
                pool, nativeShare, budget, chooseTarget: false, stockOnly: true);
            if (stockShipment is not null)
                RemoveWitness(pool, stockShipment);
        }
    }

    private static readonly ExtractionKind[] SupportedTypes =
        [ExtractionKind.Quantity, ExtractionKind.ValuePrecision, ExtractionKind.WeightPrecision, ExtractionKind.Gilded];

    private static RequiredLoadAllocation.Goal[] NativeAllocationGoals(List<ExtractionPlan> earlier, ExtractionPlan plan,
        int share, int remaining)
    {
        var stock = new ExtractionPlan(ExtractionKind.StandardQuota, share, share, float.PositiveInfinity, 0f, 1f);
        var space = new Vector3(3.8f, 3.1f, 3.8f);
        RequiredLoadAllocation.Goal NativePlan(ExtractionPlan item) => new(item, share, space, item.Kind != ExtractionKind.StandardQuota,
            item.Kind is ExtractionKind.StandardQuota or ExtractionKind.Quantity or ExtractionKind.WeightPrecision);
        return [.. earlier.Select(NativePlan), NativePlan(plan), .. Enumerable.Repeat(NativePlan(stock), remaining)];
    }

    private static bool IsPrecision(ExtractionKind kind) =>
        kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision;

    private static List<ValuableItem> ReadWorldLoot(RoundDirector round)
    {
        var items = new List<ValuableItem>();
        var seen = new HashSet<PhysGrabObject>();
        foreach (var physical in RegisteredObjects(round))
            if (physical && physical.gameObject.activeInHierarchy && physical.gameObject.scene == round.gameObject.scene &&
                seen.Add(physical) && ValuableData.TryRead(physical, out var item))
                items.Add(item);
        return items;
    }

    private static void RemoveWitness(List<ValuableItem> pool, List<ValuableItem> witness)
    {
        var objects = witness.Select(item => item.Physical).ToHashSet();
        pool.RemoveAll(item => objects.Contains(item.Physical));
    }

    private static List<ValuableItem>? FindWitness(ExtractionPlan plan, List<ValuableItem> pool,
        int requiredDollars, long budget, bool chooseTarget, bool stockOnly = false)
    {
        var eligible = pool.Where(item => plan.Kind != ExtractionKind.Gilded || item.Condition >= plan.MinimumCondition).ToArray();
        if (eligible.Length == 0 || budget < requiredDollars || eligible.Sum(item => (long)item.Dollars) < requiredDollars)
            return null;

        var precision = IsPrecision(plan.Kind);
        var orders = new[]
        {
            eligible.OrderBy(item => item.Dollars),
            eligible.OrderByDescending(item => item.Dollars),
            eligible.OrderBy(item => item.Mass),
            eligible.OrderByDescending(item => item.Mass),
            eligible.OrderBy(item => Math.Abs(Metric(plan.Kind, item) - plan.Target))
        };
        List<ValuableItem>? witness = null;
        var bestDistance = double.PositiveInfinity;
        var useAnchor = precision && chooseTarget;
        var anchorMinimum = plan.Target * 0.55f;
        var anchorMaximum = Math.Max(plan.Maximum, plan.Target * 1.5f);
        foreach (var order in orders)
        {
            var items = new List<ValuableItem>();
            var mass = 0f;
            var dollars = 0;
            foreach (var item in order)
            {
                var nextMass = mass + item.Mass;
                var nextDollars = (long)dollars + item.Dollars;
                if (nextDollars > budget || nextDollars > int.MaxValue)
                    continue;
                var nextLoad = new LoadSummary(items.Count + 1, nextMass, (int)nextDollars);
                var metric = plan.Measure(nextLoad);
                if (precision && metric > (useAnchor ? anchorMaximum : plan.Maximum))
                    continue;
                mass = nextMass;
                dollars = (int)nextDollars;
                items.Add(item);
                var ready = useAnchor ? metric >= anchorMinimum : plan.Ready(nextLoad);
                if (dollars < requiredDollars || (!stockOnly && !ready))
                    continue;

                if (!useAnchor)
                    return items;
                var distance = Math.Abs(metric - plan.Target);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    witness = new List<ValuableItem>(items);
                }
                if (metric >= plan.Target)
                    break;
            }
        }
        return witness;
    }

    private static float Metric(ExtractionKind kind, ValuableItem item) =>
        kind == ExtractionKind.WeightPrecision ? item.Mass : item.Dollars;

    private static LoadSummary Summarize(List<ValuableItem> items) =>
        new(items.Count, items.Sum(item => item.Mass), items.Sum(item => item.Dollars));

    private static AssignedPoint? GetActive(ExtractionPoint point) =>
        !SemiFunc.IsMultiplayer() && RoundDirector.instance && CurrentPoint(RoundDirector.instance) == point &&
        Assigned.TryGetValue(point, out var assigned) ? assigned : null;

    private static bool BeginSuccess(ExtractionPoint __instance, ExtractionPoint.State __0)
    {
        if (__0 != ExtractionPoint.State.Success || GetActive(__instance) is not { } assigned || assigned.Committed)
            return true;
        if (assigned.Plan.Ready(assigned.ReadLoad(RoundDirector.instance, refresh: true)))
        {
            assigned.RestoreReadout();
            return true;
        }
        SuccessDelay(__instance) = 1.5f;
        return false;
    }

    private static bool VerifyCargo(ExtractionPoint __instance, ref bool __result)
    {
        if (GetActive(__instance) is not { } assigned || assigned.Committed)
            return true;
        var atCommit = PointState(__instance) == ExtractionPoint.State.Extracting && TubeHit(__instance);
        if (assigned.Plan.Ready(assigned.ReadLoad(RoundDirector.instance, refresh: atCommit)))
            return true;

        SetState(__instance, ExtractionPoint.State.Cancel);
        __result = true;
        return false;
    }

    private static void RecordCommit(ExtractionPoint __instance, bool __result)
    {
        if (!__result && PointState(__instance) == ExtractionPoint.State.Extracting && TubeHit(__instance) &&
            GetActive(__instance) is { } assigned)
            assigned.Committed = true;
    }

    private static void ShowLoad(ExtractionPoint __instance)
    {
        if (PointState(__instance) != ExtractionPoint.State.Active || GetActive(__instance) is not { } assigned)
            return;
        var round = RoundDirector.instance;
        var stockHaul = (long)CurrentHaul(round) + BankedHaul(round);
        if (Time.time >= assigned.NextFeasibility && __instance.haulGoal > 0 &&
            (stockHaul < __instance.haulGoal || !assigned.Plan.Ready(assigned.ReadLoad(round, refresh: false))))
        {
            assigned.NextFeasibility = Time.time + 2f;
            var required = Math.Max(0, __instance.haulGoal - BankedHaul(round));
            var remaining = ReadWorldLoot(round);
            if (FindWitness(assigned.Plan, remaining, required, int.MaxValue, chooseTarget: false) is null)
            {
                assigned.RestorePresentation();
                Assigned.Remove(__instance);
                RestoreHaulText(__instance);
                if (Plugin.Settings.Debug)
                    Plugin.Log.LogDebug($"Restored stock extraction at {__instance.transform.position}: no feasible {assigned.Plan.Kind} cargo remains.");
                return;
            }
        }

        assigned.Show(round);
    }

    private static void BeforeCompletion(ExtractionPoint __instance, out PayoutState? __state) =>
        __state = CapturePayout(__instance, ExtractionPoint.State.Complete);

    private static void BeforeTaxReturn(ExtractionPoint __instance, out PayoutState? __state) =>
        __state = CapturePayout(__instance, ExtractionPoint.State.TaxReturn);

    private static PayoutState? CapturePayout(ExtractionPoint point, ExtractionPoint.State phase) =>
        PointState(point) == phase && StartState(point) && !SemiFunc.IsMultiplayer() &&
        Assigned.TryGetValue(point, out var assigned) && assigned.Committed && assigned.Plan.PayoutMultiplier != 1f
            ? new PayoutState(SemiFunc.StatGetRunCurrency(), SemiFunc.StatGetRunTotalHaul(), assigned.Plan.PayoutMultiplier)
            : null;

    private static void ApplyPayoutMultiplier(PayoutState? __state)
    {
        if (__state is not { } state)
            return;
        var currency = SemiFunc.StatGetRunCurrency();
        var haul = SemiFunc.StatGetRunTotalHaul();
        if (currency > state.Currency)
            SemiFunc.StatSetRunCurrency(ScaleEarned(state.Currency, currency, state.Multiplier));
        if (haul > state.Haul)
            SemiFunc.StatSetRunTotalHaul(ScaleEarned(state.Haul, haul, state.Multiplier));
        if (currency > state.Currency && CurrencyUI.instance)
            CurrencyUI.instance.FetchCurrency();
    }

    private static int ScaleEarned(int previous, int current, float multiplier) =>
        (int)Math.Min(int.MaxValue, previous + Math.Floor(((double)current - previous) * multiplier));

    private readonly record struct Candidate(ExtractionPlan Plan, List<ValuableItem> Witness);
    private readonly record struct PayoutState(int Currency, int Haul, float Multiplier);

    private sealed class AssignedPoint
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");
        private static readonly Color Gold = new(0.91f, 0.69f, 0.24f);

        private readonly ExtractionPoint point;
        private readonly RoomVolume volume;
        private readonly List<(Renderer Renderer, MaterialPropertyBlock Original)> originalColors = new();
        private readonly HashSet<GameObject> seen = new();
        private readonly float originalFontSize;
        private readonly Color originalTextColor;
        private LoadSummary lastLoad;
        private float nextScan;

        internal AssignedPoint(ExtractionPoint point, RoomVolume volume, ExtractionPlan plan)
        {
            this.point = point;
            this.volume = volume;
            Plan = plan;
            originalFontSize = point.haulGoalScreen.fontSize;
            originalTextColor = point.haulGoalScreen.color;
            NextFeasibility = Time.time + 1f;

            if (plan.Kind != ExtractionKind.Gilded || !point.platform)
                return;
            foreach (var renderer in point.platform.GetComponentsInChildren<Renderer>(true))
            {
                var original = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(original);
                var gilded = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(gilded);
                gilded.SetColor(BaseColor, Gold);
                gilded.SetColor(ColorProperty, Gold);
                originalColors.Add((renderer, original));
                renderer.SetPropertyBlock(gilded);
            }
        }

        internal ExtractionPlan Plan { get; }
        internal bool Committed { get; set; }
        internal float NextFeasibility { get; set; }
        private string? RejectedName { get; set; }

        internal LoadSummary ReadLoad(RoundDirector round, bool refresh)
        {
            if (!refresh && Time.time < nextScan)
                return lastLoad;

            nextScan = Time.time + 0.12f;
            var count = 0;
            var rejected = 0;
            var mass = 0f;
            var dollars = 0L;
            seen.Clear();
            RejectedName = null;
            foreach (var gameObject in round.dollarHaulList)
            {
                if (!gameObject || !seen.Add(gameObject) || !gameObject.TryGetComponent<ValuableObject>(out var valuable))
                    continue;
                var check = ValuableRoom(valuable);
                if (!check)
                    continue;
                check.CheckSet();
                if (!check.CurrentRooms.Contains(volume))
                    continue;
                if (!gameObject.TryGetComponent<PhysGrabObject>(out var physical) ||
                    !ValuableData.TryRead(physical, out var item) ||
                    (Plan.Kind == ExtractionKind.Gilded && item.Condition < Plan.MinimumCondition))
                {
                    if (Plan.Kind == ExtractionKind.Gilded)
                    {
                        rejected++;
                        RejectedName ??= DisplayName(gameObject.name);
                    }
                    continue;
                }
                count++;
                mass += item.Mass;
                dollars += item.Dollars;
            }
            if (Plan.Kind == ExtractionKind.Gilded)
            {
                var boxes = round.valuableBoxHaulList.Count(box => box);
                rejected += boxes;
                if (boxes > 0)
                    RejectedName ??= "valuable box";
            }
            return lastLoad = new LoadSummary(count, mass, (int)Math.Min(dollars, int.MaxValue), rejected);
        }

        internal void Show(RoundDirector round)
        {
            var screen = point.haulGoalScreen;
            if (!screen || !screen.enabled)
                return;
            var load = ReadLoad(round, refresh: false);
            screen.fontSize = originalFontSize * 0.58f;
            var status = Plan.Display(load, RejectedName);
            var stockHaul = (long)CurrentHaul(round) + BankedHaul(round);
            status += $"\nQuota ${Math.Min(stockHaul, point.haulGoal):N0} / ${point.haulGoal:N0}";
            if (screen.text != status)
                screen.text = status;
            screen.color = Plan.Ready(load) && stockHaul >= point.haulGoal ? Color.green :
                Plan.Kind == ExtractionKind.Gilded ? Gold : Color.white;
        }

        internal void RestorePresentation()
        {
            foreach (var (renderer, original) in originalColors)
                if (renderer)
                    renderer.SetPropertyBlock(original);
            RestoreReadout();
        }

        internal void RestoreReadout()
        {
            if (!point || !point.haulGoalScreen)
                return;
            point.haulGoalScreen.fontSize = originalFontSize;
            point.haulGoalScreen.color = originalTextColor;
        }

        private static string DisplayName(string name)
        {
            var clean = name.Replace("(Clone)", "").Replace("<", "").Replace(">", "").Trim();
            return clean.Length <= 26 ? clean : clean.Substring(0, 25) + "…";
        }
    }
}
