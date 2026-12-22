using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal static class SoloRequiredRoom
{
    private static readonly AccessTools.FieldRef<RoundDirector, List<GameObject>> Points =
        AccessTools.FieldRefAccess<RoundDirector, List<GameObject>>("extractionPointList");
    private static readonly AccessTools.FieldRef<RoundDirector, int> Completed =
        AccessTools.FieldRefAccess<RoundDirector, int>("extractionPointsCompleted");
    private static readonly AccessTools.FieldRef<RoundDirector, int> Required =
        AccessTools.FieldRefAccess<RoundDirector, int>("extractionPoints");
    private static readonly AccessTools.FieldRef<RoundDirector, bool> Active =
        AccessTools.FieldRefAccess<RoundDirector, bool>("extractionPointActive");
    private static readonly AccessTools.FieldRef<RoundDirector, int> PendingSurplus =
        AccessTools.FieldRefAccess<RoundDirector, int>("extractionPointSurplus");
    private static readonly AccessTools.FieldRef<RoundDirector, ExtractionPoint> Current =
        AccessTools.FieldRefAccess<RoundDirector, ExtractionPoint>("extractionPointCurrent");
    private static readonly AccessTools.FieldRef<ExtractionPoint, ExtractionPoint.State> State =
        AccessTools.FieldRefAccess<ExtractionPoint, ExtractionPoint.State>("currentState");
    private static readonly AccessTools.FieldRef<ExtractionPoint, int> HaulCurrent =
        AccessTools.FieldRefAccess<ExtractionPoint, int>("haulCurrent");
    private static readonly AccessTools.FieldRef<ExtractionPoint, int> HaulSurplus =
        AccessTools.FieldRefAccess<ExtractionPoint, int>("haulSurplus");
    private static readonly AccessTools.FieldRef<ExtractionPoint, int> ExtractionHaul =
        AccessTools.FieldRefAccess<ExtractionPoint, int>("extractionHaul");
    private static readonly AccessTools.FieldRef<ExtractionPoint, bool> IsTaxReturn =
        AccessTools.FieldRefAccess<ExtractionPoint, bool>("taxReturn");
    private static readonly AccessTools.FieldRef<ExtractionPoint, Transform> Outlet =
        AccessTools.FieldRefAccess<ExtractionPoint, Transform>("surplusSpawnTransform");
    private static readonly Action<ExtractionPoint, ExtractionPoint.State> SetState =
        AccessTools.MethodDelegate<Action<ExtractionPoint, ExtractionPoint.State>>(
            AccessTools.DeclaredMethod(typeof(ExtractionPoint), "StateSet"));
    private static readonly Action<RoundDirector, GameObject> LockOtherPoints =
        AccessTools.MethodDelegate<Action<RoundDirector, GameObject>>(
            AccessTools.DeclaredMethod(typeof(RoundDirector), "ExtractionPointsLock"));
    private static readonly Dictionary<ExtractionPoint, Receipt> Receipts = new();
    private static readonly Dictionary<ExtractionPoint, (LiftRoom Room, int Dollars)> InspectionGoals = new();
    private static RoundDirector? receiptRound;
    private static readonly Action<ExtractionPoint, int> SetNativeGoal =
        AccessTools.MethodDelegate<Action<ExtractionPoint, int>>(AccessTools.DeclaredMethod(typeof(ExtractionPoint), "HaulGoalSet"));
    private static readonly Action<ExtractionPoint> SpawnTaxReturn =
        AccessTools.MethodDelegate<Action<ExtractionPoint>>(AccessTools.DeclaredMethod(typeof(ExtractionPoint), "SpawnTaxReturn"));
    private sealed record Receipt(LiftRoom Room, Transform? ReturnOutlet, int Dollars);

    internal static void Install(Harmony patches)
    {
        patches.Patch(AccessTools.DeclaredMethod(typeof(ExtractionPoint), "HaulInternalStatsUpdate"),
            prefix: new HarmonyMethod(typeof(SoloRequiredRoom), nameof(UseAcceptedCargo)));
        patches.Patch(AccessTools.DeclaredMethod(typeof(ExtractionPoint), "SpawnTaxReturn"),
            prefix: new HarmonyMethod(typeof(SoloRequiredRoom), nameof(SelectOutlet)),
            transpiler: new HarmonyMethod(typeof(SoloRequiredRoom), nameof(FindSpawnedBag)),
            finalizer: new HarmonyMethod(typeof(SoloRequiredRoom), nameof(RestoreOutlet)));
    }

    internal static ExtractionPoint? FindPoint(Vector3 room, bool inspection)
    {
        if (!RoundDirector.instance || !StandardExtractions.TryGetQuotaShare(out _))
            return null;
        if (receiptRound != RoundDirector.instance)
        {
            Clear();
            receiptRound = RoundDirector.instance;
        }
        return Points(RoundDirector.instance).Where(entry => entry && entry.scene == RoundDirector.instance.gameObject.scene)
            .Select(entry => entry.GetComponent<ExtractionPoint>())
            .Where(point => point)
            .OrderBy(point => (point.transform.position - room).sqrMagnitude)
            .Skip(inspection ? 0 : Plugin.Settings.MinimumStandard).FirstOrDefault(Available);
    }

    internal static bool LastPoint => RoundDirector.instance && Completed(RoundDirector.instance) + 1 >= Required(RoundDirector.instance);
    internal static int Goal(ExtractionPoint point) => InspectionGoals.TryGetValue(point, out var goal)
        ? goal.Dollars : point.haulGoal > 0 && State(point) == ExtractionPoint.State.Active ? point.haulGoal :
            StandardExtractions.TryGetQuotaShare(out var share) ? (int)share : 0;

    internal static void SetInspectionQuota(ExtractionPoint point, LiftRoom room, int goal) => InspectionGoals[point] = (room, goal);

    internal static bool OwnsInspectionQuota(ExtractionPoint point, LiftRoom room) =>
        InspectionGoals.TryGetValue(point, out var entry) && entry.Room == room;

    internal static bool Start(ExtractionPoint point, LiftRoom room, Transform? outlet, int dollars, int? goalOverride = null)
    {
        var round = RoundDirector.instance;
        if (!round || !Available(point) || Receipts.ContainsKey(point))
        {
            if (Plugin.Settings.Debug && point)
                Plugin.Log.LogDebug($"Required settlement could not open the stock point. Active round point: {round && Active(round)}. " +
                    $"Point state: {State(point)}. Existing receipt: {Receipts.ContainsKey(point)}.");
            return false;
        }
        var goal = goalOverride ?? Goal(point);
        if (goal <= 0 || dollars < goal)
            return false;
        var surplus = dollars - goal;
        // Inspection can exercise a return on the final real point without increasing the mission's point count.
        var taxReturn = (!LastPoint || OwnsInspectionQuota(point, room)) && surplus > 0;
        Receipts.Add(point, new Receipt(room, outlet, dollars));
        var alreadyActive = Active(round);
        Current(round) = point;
        Active(round) = true;
        if (!alreadyActive)
            LockOtherPoints(round, point.gameObject);
        SetNativeGoal(point, goal);
        HaulCurrent(point) = dollars;
        HaulSurplus(point) = surplus;
        ExtractionHaul(point) = goal;
        IsTaxReturn(point) = taxReturn;
        PendingSurplus(round) = taxReturn ? surplus : 0;
        if (LastPoint)
            round.ExtractionCompletedAllCheck();
        SetState(point, taxReturn ? ExtractionPoint.State.TaxReturn : ExtractionPoint.State.Complete);
        return true;
    }

    internal static string QuotaMessage()
    {
        var round = RoundDirector.instance;
        if (round && Active(round) && Current(round) && State(Current(round)) == ExtractionPoint.State.TaxReturn)
            return "PREVIOUS SURPLUS RETURN IN PROGRESS";
        if (round && Required(round) > 0 && Completed(round) >= Required(round))
            return InspectionMode.Required ? "ALL STOCK QUOTAS COMPLETE\nSTART A FRESH INSPECTION" : "ALL STOCK QUOTAS COMPLETE";
        return "WAITING FOR A STOCK QUOTA POINT";
    }

    internal static bool Paid(ExtractionPoint point) => point && State(point) is ExtractionPoint.State.Complete or ExtractionPoint.State.TaxReturn;
    internal static bool Available(ExtractionPoint point)
    {
        var round = RoundDirector.instance;
        if (!round || !point)
            return false;
        return Active(round) ? Current(round) == point && State(point) == ExtractionPoint.State.Active :
            State(point) == ExtractionPoint.State.Idle;
    }
    internal static string QuotaState(ExtractionPoint? point) =>
        $"point {(point ? State(point!).ToString() : "missing")}, active {RoundDirector.instance && Active(RoundDirector.instance)}, " +
        $"current {(RoundDirector.instance && Current(RoundDirector.instance) ? State(Current(RoundDirector.instance)).ToString() : "none")}";

    internal static void Clear()
    {
        Receipts.Clear();
        InspectionGoals.Clear();
    }

    private static bool UseAcceptedCargo(ExtractionPoint __instance)
    {
        if (!Receipts.TryGetValue(__instance, out var receipt))
            return true;
        HaulCurrent(__instance) = receipt.Dollars;
        return false;
    }

    private static bool SelectOutlet(ExtractionPoint __instance, out Transform? __state)
    {
        __state = null;
        if (!Receipts.TryGetValue(__instance, out var receipt) || !receipt.Room)
            return true;
        if (receipt.ReturnOutlet is { } outlet && outlet)
        {
            __state = Outlet(__instance);
            Outlet(__instance) = outlet;
        }
        return true;
    }

    private static void RestoreOutlet(ExtractionPoint __instance, Transform? __state)
    {
        if (__state)
            Outlet(__instance) = __state!;
    }

    private static IEnumerable<CodeInstruction> FindSpawnedBag(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.operand is not System.Reflection.MethodInfo method || method.DeclaringType != typeof(UnityEngine.Object) ||
                method.Name != nameof(UnityEngine.Object.Instantiate) || method.ReturnType != typeof(GameObject))
                continue;
            yield return new CodeInstruction(OpCodes.Dup);
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(SoloRequiredRoom), nameof(DeliverBag)));
        }
    }

    private static void DeliverBag(GameObject bag, ExtractionPoint point)
    {
        if (bag && Receipts.TryGetValue(point, out var receipt) && receipt.Room && receipt.ReturnOutlet is { } outlet && outlet &&
            bag.TryGetComponent<PhysGrabObject>(out var physical))
            receipt.Room.DeliverSurplusBag(physical, outlet);
    }
}
