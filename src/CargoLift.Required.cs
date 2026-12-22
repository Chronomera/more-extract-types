using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift
{
    private bool requiredRoom;
    private bool requiredReserved;
    private bool requiredShortfall;
    private int requiredCredit;
    private int requiredReceipt;
    private ExtractionPoint? requiredStockPoint;
    private bool drawerQuotaPaid;
    private bool inspectionDrawerSurplus;
    private int drawerCrewActor;
    private bool requiredInspection;
    private bool inspectionCaseReady;
    private int sharedRequiredPoint;
    private ExtractionPoint? plannedRequiredPoint;
    internal bool PlansAgainstMission => requiredRoom && !requiredInspection;
    internal Vector3 MissionCargoSpace => room.LoadSize;
    internal ExtractionPlan MissionPlan
    {
        get
        {
            CalibrateRequirement();
            return plan;
        }
    }

    internal void ApplyMissionPlan(ExtractionPlan fitted, ExtractionPoint? point)
    {
        requirementProfile = null;
        plannedRequiredPoint = point;
        plan = fitted with { Deadline = plan.Deadline };
    }
    private readonly List<int> requiredTramReceipts = new();
    internal bool IsRequiredRoom => requiredRoom;
    private bool InspectionQuotaArmed => inspectionCaseReady && requiredStockPoint &&
        SoloRequiredRoom.OwnsInspectionQuota(requiredStockPoint!, room);
    private int BalancedInspectionMinimum => Math.Max(2, Mathf.CeilToInt(plan.Minimum));

    internal void SetRequiredRoom()
    {
        if (requiredRoom)
            return;
        requiredRoom = true;
        room.BuildRequiredReturns();
    }

    internal void EnableRequiredInspection()
    {
        if (requiredInspection)
            return;
        SetRequiredRoom();
        requiredInspection = true;
        if (Kind == ExtractionKind.ConveyorChutes)
            room.BuildInspectionConveyorReturn();
    }

    internal string PrepareRequiredInspection(bool overQuota)
    {
        if (requiredInspection && Kind == ExtractionKind.ConveyorChutes)
        {
            if (shared || drawerQuotaPaid || requiredReserved || drawerFlights.Count != 0)
                return "The drawer shipment has already started.";
            if (!FindRequiredStockPoint())
                return SoloRequiredRoom.QuotaMessage().Replace('\n', ' ');
            inspectionDrawerSurplus = overQuota;
            return overQuota
                ? "Test bag armed. Send a matching item, then grab RELEASE BAG at the return belt."
                : "Direct payout. Send a matching item to complete the required point.";
        }
        if (!requiredInspection || stage != Stage.Loading || drawerQuotaPaid)
            return "This required extract has already started.";
        var point = SoloRequiredRoom.FindPoint(transform.position, inspection: true);
        if (!point)
            return SoloRequiredRoom.QuotaMessage().Replace('\n', ' ');
        if (Kind == ExtractionKind.Balanced && requirementProfile is not null)
            return "Waiting for the cradle's load requirement.";
        Scan(out var load, out _, timed: IsTram, frame: IsTram ? room.TramFrame(LiftRoom.SoloCarriage) : null);
        if (Kind == ExtractionKind.Balanced && load.Dollars < BalancedInspectionMinimum)
            return FormattableString.Invariant($"Load at least ${BalancedInspectionMinimum:N0} onto the cradle.");
        if (!IsTram && !plan.Ready(load))
            return "Load valuables that meet this extract's goal first.";
        var amount = load.Dollars;
        if (amount < 2)
            return "Load some valuables first.";
        var goal = overQuota ? amount - Mathf.Min(1500, Mathf.Max(1, amount / 3)) : amount;
        requiredStockPoint = point;
        SoloRequiredRoom.SetInspectionQuota(point!, room, goal);
        inspectionCaseReady = true;
        return $"Loaded ${amount:N0}   {(IsTram ? "Surplus above" : "Required")} ${goal:N0}   Expected surplus ${amount - goal:N0}";
    }

    private bool FindRequiredStockPoint() => drawerQuotaPaid ||
        (requiredInspection || !requiredRoom || RequiredMissionSupply.CanRoute(RoundDirector.instance)) &&
        (requiredInspection && inspectionCaseReady
            ? InspectionQuotaArmed && SoloRequiredRoom.Available(requiredStockPoint!)
            : plannedRequiredPoint ? SoloRequiredRoom.Available(requiredStockPoint = plannedRequiredPoint!) :
              requiredStockPoint && SoloRequiredRoom.Available(requiredStockPoint!) ||
              (requiredStockPoint = SoloRequiredRoom.FindPoint(transform.position, requiredInspection)));

    private int[] RequiredCrewPoint(int actor)
    {
        if (!IsTram && AssignedCrewPoint() == 0)
            return [];
        return RivalsBridge.RequiredRoomPoint(actor, sharedRequiredPoint);
    }

    private int AssignedCrewPoint()
    {
        if (sharedRequiredPoint == 0)
            sharedRequiredPoint = RivalsBridge.RequiredRoomAssignment(transform.position);
        return sharedRequiredPoint;
    }

    private bool MeetsCrewQuota(int actor, int dollars) => RequiredCrewPoint(actor) is [_, int goal, _] && dollars >= goal;

    private bool SettleRequiredRoom(float delta)
    {
        if (Kind == ExtractionKind.ConveyorChutes)
            return SettleRequiredDrawer();
        if (shared && IsTram)
        {
            foreach (var item in committed)
                DestroyRequiredCargo(item);
            return requiredTramReceipts.All(RivalsBridge.RequiredRoomPaid) && CompleteCrewShipment();
        }

        if (requiredReserved)
            return shared ? RivalsBridge.RequiredRoomPaid(requiredReceipt) : SoloRequiredRoom.Paid(requiredStockPoint!);

        if (Kind is ExtractionKind.Balanced or ExtractionKind.Gilded && !CloseShaft(delta))
            return false;

        if (shared)
        {
            if (!TryReserveRequired(ownerActor, committed.Select(item => item.Cargo).ToList(), out requiredReceipt))
                return RejectRequiredShipment();
            requiredReserved = true;
            foreach (var item in committed)
                DestroyRequiredCargo(item);
            return false;
        }

        var dollars = committed.Sum(item => (long)item.Cargo.Item.Dollars);
        if (IsTram && dollars == 0)
            return true;
        var plannedPoint = requiredStockPoint;
        if (!FindRequiredStockPoint() || !requiredStockPoint)
        {
            if (Plugin.Settings.Debug)
                Plugin.Log.LogDebug($"{Kind} did not have an available native quota point at settlement: {SoloRequiredRoom.QuotaState(plannedPoint)}.");
            return IsTram ? SettleTramWithoutStockPoint() : RejectRequiredShipment();
        }

        var goal = SoloRequiredRoom.Goal(requiredStockPoint!);
        if (!IsTram && dollars < goal)
            return RejectRequiredShipment();

        var last = SoloRequiredRoom.LastPoint && !InspectionQuotaArmed;
        var outlet = dollars > goal && !last ? ChooseRequiredOutlet() : null;
        var creditedGoal = IsTram ? (int)Math.Min(goal, dollars) : goal;
        if (!SoloRequiredRoom.Start(requiredStockPoint!, room, outlet, (int)Math.Min(int.MaxValue, dollars), creditedGoal))
            return IsTram ? SettleTramWithoutStockPoint() : RejectRequiredShipment();
        requiredReserved = true;
        requiredCredit = (int)((last ? dollars : creditedGoal) / 1000L);
        foreach (var item in committed)
            DestroyRequiredCargo(item);
        return false;
    }

    private bool SettleTramWithoutStockPoint()
    {
        if (!settlement.TryComplete(committedItems, 1f))
            return false;
        requiredCredit = settlement.Credit;
        return true;
    }

    private bool SettleRequiredDrawer()
    {
        if (requiredReserved)
        {
            drawerQuotaPaid = shared ? RivalsBridge.RequiredRoomPaid(requiredReceipt) : SoloRequiredRoom.Paid(requiredStockPoint!);
            return drawerQuotaPaid;
        }
        if (committed.Count == 0)
            return true;
        var entry = committed[0];
        var value = entry.Cargo.Item.Dollars;
        var reward = shared ? (int)Math.Min(int.MaxValue, value * (long)PayoutBasisPoints / 10_000) :
            (int)Math.Min(int.MaxValue, Math.Floor(value * (double)plan.PayoutMultiplier));
        if (shared)
        {
            if (RequiredCrewPoint(ownerActor) is not [int point, _, _] ||
                !RivalsBridge.ReserveRequiredDrawer(ownerActor, point, entry.Cargo.Id, value, PayoutBasisPoints))
                return RejectRequiredShipment();
            requiredReceipt = point;
        }
        else
        {
            var nativeReward = Mathf.Max(1, reward);
            if (!FindRequiredStockPoint())
                return RejectRequiredShipment();
            var sample = requiredInspection && inspectionDrawerSurplus ? Mathf.Min(1500, int.MaxValue - nativeReward) : 0;
            Transform? outlet = null;
            if (sample > 0)
            {
                SoloRequiredRoom.SetInspectionQuota(requiredStockPoint!, room, nativeReward);
                outlet = ChooseRequiredOutlet();
            }
            if (!SoloRequiredRoom.Start(requiredStockPoint!, room, outlet, nativeReward + sample, goalOverride: nativeReward))
                return RejectRequiredShipment();
        }
        requiredCredit = reward / 1000;
        requiredReserved = true;
        DestroyRequiredCargo(entry);
        return false;
    }

    private bool DrawerOwnerAllows(int actor) => drawerCrewActor == 0 ||
        RivalsBridge.CrewSide(actor) is var side && side != 0 && side == RivalsBridge.CrewSide(drawerCrewActor);

    private bool TryReserveRequired(int actor, IReadOnlyList<Cargo> contents, out int point)
    {
        point = 0;
        if (RequiredCrewPoint(actor) is not [int view, int goal, int final] ||
            contents.Sum(item => (long)item.Item.Dollars) < goal)
            return false;
        var total = contents.Sum(item => (long)item.Item.Dollars);
        var outlet = total > goal && final == 0 ? ChooseRequiredOutlet() : null;
        if (!RivalsBridge.ReserveRequiredRoom(actor, view, contents.Select(item => item.Id).ToArray(),
            contents.Select(item => item.Item.Dollars).ToArray(), false, outlet ? outlet!.position : transform.position,
            Kind == ExtractionKind.Gilded ? 0.3f : 0f, bag => { if (outlet) room.DeliverSurplusBag(bag, outlet!, actor); }))
            return false;
        point = view;
        requiredCredit += (int)((final != 0 ? total : goal) / 1000L);
        return true;
    }

    private Transform ChooseRequiredOutlet() => room.ArmSurplusReturn(UnityEngine.Random.Range(0, room.SurplusOutletCount));

    private bool RejectRequiredShipment()
    {
        requiredShortfall = true;
        if (Kind == ExtractionKind.Gilded)
        {
            var captured = committed.Sum(item => (long)item.Cargo.Item.Dollars);
            var goal = shared ? RivalsBridge.RequiredRoomQuota(AssignedCrewPoint()) :
                requiredStockPoint ? SoloRequiredRoom.Goal(requiredStockPoint!) : 0;
            gildedRetryMessage = goal > 0 && captured < goal ? $"INTAKE ${captured:N0} / ${goal:N0}" : "QUOTA UNAVAILABLE";
            Plugin.Log.LogInfo($"Gilded returned {committed.Count} captured valuables worth ${captured} from its upper intake. Required ${goal}. No payout.");
            return true;
        }
        RestoreReturned(committed);
        committed.Clear();
        return true;
    }

    private void RestoreReturned(IEnumerable<Committed> contents)
    {
        var restored = new List<PhysGrabObject>();
        foreach (var item in contents)
        {
            var physical = item.Cargo.Item.Physical;
            if (!physical || !physical.rb)
                continue;
            ExtractionFrogSafety.Release(physical);
            physical.rb.isKinematic = item.WasKinematic;
            physical.rb.detectCollisions = item.DetectCollisions;
            restored.Add(physical);
        }
        ReturnUnshipped(restored, 0);
    }

    private void ReturnUnshipped(IEnumerable<PhysGrabObject> contents, int lane)
    {
        var index = lane;
        foreach (var physical in contents)
        {
            if (!physical || !physical.rb)
                continue;
            var at = transform.TransformPoint(new Vector3((index % 5 - 2) * 0.62f, 0.65f + index / 10 * 0.55f,
                -4.85f + index / 5 % 2 * 0.75f));
            physical.Teleport(at, physical.rb.rotation);
            if (!physical.rb.isKinematic)
                physical.rb.linearVelocity = Vector3.zero;
            ValuableData.ProtectRide(physical);
            index++;
        }
    }

    private static void DestroyRequiredCargo(Committed item)
    {
        if (!item.Removed && item.Cargo.Item.Physical)
            item.Cargo.Item.Physical.DestroyPhysGrabObject();
        item.Removed = true;
    }
}
