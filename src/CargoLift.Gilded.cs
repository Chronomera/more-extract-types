using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift
{
    private const int MaximumSharedGildedCargo = 256;
    private const float GildedReservationGrace = 3f;
    private bool gildedReserved;
    private float gildedReservationDeadline;

    private void CaptureGildedArrivals()
    {
        foreach (var physical in room.GildedArrivals)
        {
            if (shared && committed.Count >= MaximumSharedGildedCargo)
                break;
            if (!physical || physical.grabbed || physical.grabbedLocal || physical.GetComponent<PlayerDeathHead>() ||
                !ValuableData.TryRead(physical, out var item) || item.Condition < plan.MinimumCondition)
                continue;
            var id = CargoId(item);
            if (CanExtractCargo(item, id))
                HoldCargo(new Cargo(id, item), atIntake: true);
        }
    }

    private bool ReserveGildedIntake()
    {
        if (gildedReserved)
            return true;

        // Reserve the complete shipment with the crew that started the intake, including arrivals during the pull.
        var actor = ownerActor;
        if (scaledSettlement && !RivalsBridge.CanStartShipment(actor, shipmentSequence))
        {
            var crew = RivalsBridge.CrewSide(ownerActor);
            if (crew != 0 && PhotonNetwork.CurrentRoom is { } photonRoom)
                actor = photonRoom.Players.Keys.Where(candidate => RivalsBridge.CrewSide(candidate) == crew)
                    .OrderBy(candidate => candidate)
                    .FirstOrDefault(candidate => RivalsBridge.CanStartShipment(candidate, shipmentSequence));
        }
        if (actor > 0 && ReserveCrewShipment(committed.Select(item => item.Cargo).ToArray(), actor))
        {
            gildedReserved = true;
            return true;
        }

        if (gildedReservationDeadline == 0f)
            gildedReservationDeadline = Time.time + GildedReservationGrace;
        if (Time.time < gildedReservationDeadline)
        {
            settleRetry = 0.12f;
            return false;
        }

        // If the ledger cannot reserve the shipment, leave the cargo recoverable in the room.
        foreach (var item in committed)
        {
            var physical = item.Cargo.Item.Physical;
            ExtractionFrogSafety.Release(physical);
            if (!physical || !physical.rb)
                continue;
            physical.rb.detectCollisions = item.DetectCollisions;
            physical.rb.isKinematic = item.WasKinematic;
        }
        committed.Clear();
        committedItems.Clear();
        carriedViews = [];
        carriedPositions = [];
        room.Markers(0.35f);
        stage = Stage.Complete;
        Show("CARGO RETURNED");
        return false;
    }
}
