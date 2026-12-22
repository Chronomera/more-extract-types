using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift
{
    private const int FlightFields = 5;
    private const int LedgerFields = 6;
    private DrawerExtractSnapshot? observedConveyor;

    private LiftSnapshot ConveyorLiftSnapshot()
    {
        var loot = drawerFlights.Select(flight => flight.Arrival).OfType<Committed>()
            .Where(item => !item.Removed && item.Cargo.Item.Physical).ToArray();
        var heads = recovery.Take(MaximumSharedCargo - loot.Length);
        var views = loot.Select(item => item.Cargo.Id).Concat(heads.Select(item => item.ViewId)).ToArray();
        var positions = loot.Select(item => item.Position).Concat(heads.Select(item => item.Position))
            .SelectMany(position => new[] { position.x, position.y, position.z }).ToArray();
        return new(liftHeight, hatch, (int)stage, ownerActor, display, views, positions);
    }

    private int[] EncodeDrawerFlights()
    {
        var data = new int[drawerFlights.Count * FlightFields];
        for (var i = 0; i < drawerFlights.Count; i++)
        {
            var flight = drawerFlights[i];
            var index = i * FlightFields;
            data[index] = flight.Slot;
            data[index + 1] = flight.Actor;
            data[index + 2] = Mathf.RoundToInt(flight.Elapsed * 1000f);
            data[index + 3] = flight.Item.Id;
            data[index + 4] = flight.Dropped ? 1 : 0;
        }
        return data;
    }

    [Flags]
    private enum DrawerLedgerFlags
    {
        Settling = 1,
        BonusReserved = 2,
        RequiredReserved = 4,
        QuotaPaid = 8
    }

    private int[] EncodeDrawerLedger()
    {
        var flags = (settlingDrawer ? DrawerLedgerFlags.Settling : 0) |
            (cargoReserved ? DrawerLedgerFlags.BonusReserved : 0) |
            (requiredReserved ? DrawerLedgerFlags.RequiredReserved : 0) |
            (drawerQuotaPaid ? DrawerLedgerFlags.QuotaPaid : 0);
        return [shipmentSequence, drawerCrewActor, requiredReceipt, requiredCredit, dollars, (int)flags];
    }

    private int FlightMask(DrawerExtractSnapshot snapshot)
    {
        var data = snapshot.Flights;
        if (data.Length % FlightFields != 0 || data.Length > room.TotalDrawers * FlightFields ||
            snapshot.Ledger.Length != LedgerFields || snapshot.Ledger.Any(value => value < 0) ||
            snapshot.Ledger[0] > room.TotalDrawers || snapshot.Ledger[5] > 15)
            return -1;
        var mask = 0;
        var items = new HashSet<int>();
        for (var i = 0; i < data.Length; i += FlightFields)
        {
            var slot = data[i];
            if ((uint)slot >= room.TotalDrawers || ((mask | snapshot.Completed) & (1 << slot)) != 0 ||
                (snapshot.Seated & (1 << slot)) == 0 || data[i + 1] <= 0 || data[i + 2] < 0 ||
                data[i + 3] <= 0 || data[i + 4] is < 0 or > 1 || !items.Add(data[i + 3]))
                return -1;
            mask |= 1 << slot;
        }
        return snapshot.ActiveSlot == -1 ||
            ((uint)snapshot.ActiveSlot < room.TotalDrawers && (mask & (1 << snapshot.ActiveSlot)) != 0) ? mask : -1;
    }

    private void ResumeSharedDrawerShipment()
    {
        var observed = observedDrawerLift;
        var conveyor = observedConveyor;
        observedDrawerLift = null;
        observedConveyor = null;
        remoteDrawerMotion = null;
        remoteDrawerHeight = 0f;
        observedFeedSlot = -1;
        if (observed is not { } shipment || conveyor is not { } state)
        {
            ReleaseRemoteCargo();
            return;
        }

        drawerFlights.Clear();
        for (var i = 0; i < state.Flights.Length; i += FlightFields)
        {
            var flight = new DrawerFlight(state.Flights[i], state.Flights[i + 1], ResolveDrawerItem(state.Flights[i + 3]))
            {
                Elapsed = state.Flights[i + 2] / 1000f,
                Dropped = state.Flights[i + 4] == 1
            };
            drawerFlights.Add(flight);
        }

        shipmentSequence = state.Ledger[0];
        drawerCrewActor = state.Ledger[1];
        requiredReceipt = state.Ledger[2];
        requiredCredit = state.Ledger[3];
        dollars = state.Ledger[4];
        var flags = (DrawerLedgerFlags)state.Ledger[5];
        settlingDrawer = flags.HasFlag(DrawerLedgerFlags.Settling) && drawerFlights.Count != 0;
        cargoReserved = flags.HasFlag(DrawerLedgerFlags.BonusReserved);
        requiredReserved = flags.HasFlag(DrawerLedgerFlags.RequiredReserved);
        drawerQuotaPaid = flags.HasFlag(DrawerLedgerFlags.QuotaPaid);

        if (shipment.Views.Length <= MaximumSharedCargo && shipment.Positions.Length == shipment.Views.Length * 3)
            for (var i = 0; i < shipment.Views.Length; i++)
                ResumeDrawerCargo(shipment.Views[i], new Vector3(shipment.Positions[i * 3], shipment.Positions[i * 3 + 1],
                    shipment.Positions[i * 3 + 2]));
        if (settlingDrawer && drawerFlights[0].Arrival is { } arrival)
        {
            committed.Add(arrival);
            committedItems.Add(arrival.Cargo.Item);
        }
        ReleaseRemoteCargo();
    }

    private DrawerItem ResolveDrawerItem(int id)
    {
        var view = PhotonView.Find(id);
        return new(id, view && view.gameObject.scene == gameObject.scene ? view.GetComponent<PhysGrabObject>() : null);
    }

    private void ResumeDrawerCargo(int id, Vector3 origin)
    {
        if (!room.IsShipmentPosition(origin))
            return;
        if (!remoteCargo.TryGetValue(id, out var tracked))
        {
            var item = ResolveDrawerItem(id).Physical;
            if (!item || !item!.rb)
                return;
            tracked = new RemoteCargo(item, item.rb.isKinematic, item.rb.detectCollisions);
        }
        if (!tracked.Physical || !tracked.Physical.rb)
            return;
        if (ValuableData.TryRead(tracked.Physical, out var valuable))
        {
            var flight = drawerFlights.Find(candidate => candidate.Dropped && candidate.Item.Id == id);
            if (flight is null || flight.Arrival is not null)
                return;
            flight.Arrival = new(new(id, valuable), origin, tracked.WasKinematic, tracked.DetectCollisions);
        }
        else if (ExtractionRevival.TryCapture(tracked.Physical, out var head))
            recovery.Add(new(head, tracked.Physical, id, origin, tracked.WasKinematic, tracked.DetectCollisions));
        else
            return;

        tracked.Physical.rb.isKinematic = true;
        tracked.Physical.rb.detectCollisions = false;
        ExtractionFrogSafety.Commit(tracked.Physical);
        remoteCargo.Remove(id);
    }
}
