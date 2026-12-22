using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift
{
    private const float DrawerArrivalGrace = 2.5f;
    private const float ConveyorStallSeconds = 4f;
    private const float ConveyorMaximumDelay = 20f;
    private const float DrawerFeedSeconds = ConveyorPacing.ReleaseSeconds + ConveyorPacing.LandSeconds + 0.30f;
    private readonly List<DrawerFlight> drawerFlights = new(4);
    private bool settlingDrawer;

    internal void CollectInFlightDrawerItems(HashSet<int> destination)
    {
        if (observedConveyor is { } remote)
        {
            for (var i = 0; i < remote.Flights.Length; i += FlightFields)
                destination.Add(remote.Flights[i + 3]);
            return;
        }
        foreach (var flight in drawerFlights)
            destination.Add(flight.Item.Id);
    }

    private bool ConveyorCanAccept(int actor, int slot) =>
        (room.ReadyDrawerMask & (1 << slot)) != 0 && DrawerOwnerAllows(actor) &&
        (!shared || (requiredRoom && !drawerQuotaPaid ? RequiredCrewPoint(actor).Length != 0 :
            drawerFlights.Count > 0 || RivalsBridge.CanStartShipment(actor, shipmentSequence)));

    private void UpdateSwitchback(float delta)
    {
        CalibrateRequirement();
        // A reserved stock point stops being available as soon as the native completion starts.
        var quotaReady = !requiredRoom || shared || requiredReserved || FindRequiredStockPoint();
        room.UpdateDrawers();
        if (quotaReady)
            AcceptDrawerSend();

        room.SetConveyorOutlet(drawerFlights.Count > 0, delta);
        if (drawerFlights.Count == 0)
        {
            var available = room.AvailableDrawerMask;
            var completed = room.CompletedDrawerMask;
            if ((available & ~completed) != 0 && stage == Stage.Complete)
                stage = Stage.Loading;
            var payout = $"{plan.PayoutMultiplier:0.##}× PAYOUT";
            var counts = !room.DrawerRecipesInitialized ? "ASSIGNING ON FIRST OPEN" : available == 0 ?
                "NO ELIGIBLE VALUABLES" : $"{CountDrawers(completed)} / {CountDrawers(available)} DRAWERS SENT";
            if (!quotaReady)
                Show(SoloRequiredRoom.QuotaMessage());
            else if (stage == Stage.Loading)
            {
                var progression = requiredRoom ? drawerQuotaPaid ? "REMAINING DRAWERS OPTIONAL" : "FIRST DELIVERY COMPLETES POINT" : null;
                var detail = room.DrawerRejection ?? progression;
                Show(detail is null ? $"{counts}\n{payout}" : $"{counts}\n{payout}\n{detail}");
            }
            return;
        }

        if (!settlingDrawer)
            Show($"CONVEYING\n{plan.PayoutMultiplier:0.##}× PAYOUT");

        foreach (var flight in drawerFlights)
            flight.Elapsed += delta;
        var feed = drawerFlights.Find(flight => flight.Slot == room.ActiveDrawerSlot);
        if (feed is not null)
        {
            var physical = feed.Item.Physical;
            if (physical && physical.rb && !physical.grabbed && !physical.grabbedLocal && room.PassedDrawerFloor(feed.Slot, physical))
                feed.Dropped = true;
            room.AnimateDrawerFeed(feed.Elapsed);
            if ((feed.Elapsed >= DrawerFeedSeconds && feed.Dropped) ||
                feed.Elapsed >= room.ConveyorDuration(feed.Slot) + DrawerArrivalGrace)
                room.FinishDrawerFeed();
        }
        liftHeight = room.ActiveDrawerSlot < 0 || feed is null ? 0f :
            LiftRoom.Travel * Mathf.Clamp01(feed.Elapsed / room.DrawerShipmentDuration);
        room.AdvanceConveyorCargo(feed?.Elapsed ?? 0f);
        CaptureDrawerArrivals();
        foreach (var flight in drawerFlights)
            MeasureDrawerProgress(flight);
        if (drawerFlights.Any(flight => flight.Elapsed >= room.ConveyorDuration(flight.Slot) * 0.28f))
            KillConveyorOccupants(drawerFlights.Max(flight => room.ConveyorDuration(flight.Slot) - flight.Elapsed));

        var first = drawerFlights[0];
        if (!settlingDrawer && (first.Arrival is not null || DrawerTimedOut(first)))
        {
            settlingDrawer = true;
            stage = Stage.Settling;
            ownerActor = first.Actor;
            if (first.Arrival is { } arrival)
            {
                committed.Add(arrival);
                committedItems.Add(arrival.Cargo.Item);
            }
        }
        if (settlingDrawer)
            Settle(delta);
    }

    private void AcceptDrawerSend()
    {
        var slot = requestedDrawer;
        requestedDrawer = -1;
        if (!TakeActivation(out var actor) || slot < 0 || !ConveyorCanAccept(actor, slot))
            return;
        drawerShipment.Clear();
        if (!room.TryReadReadyDrawer(slot, drawerShipment))
            return;
        var issued = drawerShipment[0];
        var item = new DrawerItem(CargoId(issued), issued.Physical);
        if (!CanExtractCargo(issued, item.Id) || DrawerItemInFlight(item.Id))
            return;

        if (shared && drawerCrewActor == 0)
            drawerCrewActor = actor;
        if (drawerFlights.Count == 0)
        {
            ownerActor = actor;
            room.Drive(true);
            room.BeginWarning();
        }
        if (recovery.Count == 0)
            CaptureHeadCargo();
        drawerFlights.Add(new DrawerFlight(slot, actor, item));
        room.StartDrawerShipment(slot);
        if (Plugin.Settings.Debug)
            Plugin.Log.LogDebug($"Conveyor sent drawer {slot + 1} with {issued.Physical.name} worth ${issued.Dollars}.");
        if (!settlingDrawer)
            stage = Stage.Ascending;
    }

    private bool DrawerItemInFlight(int id)
    {
        var committedIds = new HashSet<int>();
        foreach (var lift in FindObjectsByType<CargoLift>(FindObjectsSortMode.None))
            if (lift.Kind == ExtractionKind.ConveyorChutes && lift.gameObject.scene == gameObject.scene)
                lift.CollectInFlightDrawerItems(committedIds);
        return committedIds.Contains(id);
    }

    private void CaptureDrawerArrivals()
    {
        foreach (var physical in room.ConveyorArrivals)
        {
            if (!ValuableData.TryRead(physical, out var item))
                continue;
            var id = CargoId(item);
            if (!CanExtractCargo(item, id))
                continue;
            var flight = drawerFlights.Find(candidate => candidate.Dropped && candidate.Item.Id == id);
            if (flight is null || settlingDrawer && flight == drawerFlights[0] || flight.Arrival is not null)
                continue;
            flight.Arrival = HoldAtIntake(new Cargo(id, item));
        }
    }

    private void MeasureDrawerProgress(DrawerFlight flight)
    {
        var item = flight.Item.Physical;
        if (!flight.Dropped || !item || !item!.rb || item.rb.isKinematic ||
            !room.TryMeasureBeltProgress(item, out var along) || along < flight.BeltPosition + 0.05f)
            return;
        flight.BeltPosition = along;
        flight.LastProgress = flight.Elapsed;
    }

    private bool DrawerTimedOut(DrawerFlight flight)
    {
        var duration = room.ConveyorDuration(flight.Slot);
        if (flight.Elapsed < duration + DrawerArrivalGrace)
            return false;
        if (flight.Elapsed >= duration + ConveyorMaximumDelay)
            return true;
        // A small or rolling valuable can travel slower than the belt animation. Give it time while it still advances.
        var item = flight.Item.Physical;
        return !item || !item!.rb || item.rb.isKinematic || !room.TryMeasureBeltProgress(item, out _) ||
            flight.Elapsed - flight.LastProgress >= ConveyorStallSeconds;
    }

    private void FinishConveyorShipment(bool delivered)
    {
        var sent = drawerFlights[0];
        drawerFlights.RemoveAt(0);
        if (room.ActiveDrawerSlot == sent.Slot)
            room.FinishDrawerFeed();
        room.FinishDrawerShipment(sent.Slot, delivered);
        settlingDrawer = false;
        if (shared && cargoReserved)
            shipmentSequence++;
        if (drawerFlights.Count == 0)
        {
            liftHeight = 0f;
            room.Drive(false);
        }
        dollars = 0;
        settlement = new BonusSettlement();
        cargoReserved = false;
        reservationDeadline = 0f;
        requiredReserved = false;
        requiredCredit = 0;
        requiredShortfall = false;
        stage = drawerFlights.Count > 0 ? Stage.Ascending :
            room.CompletedDrawerMask == room.AvailableDrawerMask ? Stage.Complete : Stage.Loading;
    }

    private readonly record struct DrawerItem(int Id, PhysGrabObject? Physical);

    private sealed class DrawerFlight(int slot, int actor, DrawerItem item)
    {
        internal int Slot { get; } = slot;
        internal int Actor { get; } = actor;
        internal DrawerItem Item { get; } = item;
        internal float Elapsed { get; set; }
        internal bool Dropped { get; set; }
        internal Committed? Arrival { get; set; }
        internal float BeltPosition { get; set; } = float.NegativeInfinity;
        internal float LastProgress { get; set; } = float.NegativeInfinity;
    }
}
