using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift
{
    private const int MaximumSharedCargo = 256;
    private const float ReservationGrace = 3f;
    private bool cargoReserved;
    private float reservationDeadline;
    private string? gildedRetryMessage;
    private float gildedRetryUntil;

    private void CaptureGildedArrivals()
    {
        foreach (var physical in room.GildedArrivals)
        {
            if (shared && committed.Count >= MaximumSharedCargo)
                break;
            if (!physical || physical.GetComponent<PlayerDeathHead>() ||
                !ValuableData.TryRead(physical, out var item) || item.Condition < plan.MinimumCondition)
                continue;
            var id = CargoId(item);
            if (CanExtractCargo(item, id))
                CaptureArrival(new Cargo(id, item));
        }
    }

    private void AdvanceGildedRecovery()
    {
        var placed = new List<Bounds>();
        for (var i = committed.Count - 1; i >= 0; i--)
        {
            var entry = committed[i];
            var physical = entry.Cargo.Item.Physical;
            if (physical && physical.rb)
            {
                if (!TryFindGildedRecoverySpot(entry.RecoveryBounds, placed, out var at))
                    continue;
                var body = physical.rb;
                // Only cargo already accepted at the intake gets a cushioned, low-height recovery placement.
                physical.OverrideIndestructible(0.4f);
                physical.Teleport(at, body.rotation);
                body.position = at;
                ExtractionFrogSafety.Release(physical);
                body.isKinematic = entry.WasKinematic;
                body.detectCollisions = entry.DetectCollisions;
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    body.WakeUp();
                }
                Physics.SyncTransforms();
                Plugin.Log.LogDebug($"Recovered Gilded cargo {physical.name} at {transform.InverseTransformPoint(at)}.");
            }
            committed.RemoveAt(i);
        }
        PublishArrivals();
        if (committed.Count != 0)
        {
            Show("MAKE ROOM IN FRONT OF PAD\nCARGO WAITING TO RETURN");
            settleRetry = 0.24f;
            return;
        }

        committedItems.Clear();
        arrived.Clear();
        previousLoad.Clear();
        ownerActor = 0;
        pendingActor = 0;
        latestLoadChange = null;
        pressed = false;
        requestingActor = 0;
        requiredShortfall = false;
        liftHeight = 0f;
        elapsed = 0f;
        dischargeTime = 0f;
        settleRetry = 0f;
        room.Markers(0.32f);
        stage = Stage.Loading;
        gildedRetryUntil = Time.time + 4f;
        Show($"{gildedRetryMessage}\nRELOAD FROM IN FRONT OF PAD");
    }

    private Bounds GildedRecoveryBounds(Rigidbody body)
    {
        var bounds = new Bounds(body.position, Vector3.zero);
        foreach (var shape in body.GetComponentsInChildren<Collider>())
            if (shape.enabled && !shape.isTrigger && shape.attachedRigidbody == body)
                bounds.Encapsulate(shape.bounds);
        var offset = transform.InverseTransformDirection(bounds.center - body.position);
        var half = new Vector3(ProjectedExtent(transform.right, bounds.extents), bounds.extents.y,
            ProjectedExtent(transform.forward, bounds.extents));
        return new Bounds(offset, half * 2f);
    }

    private bool TryFindGildedRecoverySpot(Bounds cargo, List<Bounds> placed, out Vector3 position)
    {
        var half = cargo.extents;
        var clearance = half + new Vector3(0.065f, 0.02f, 0.065f);
        // Return to the room's clear loading aisle. A low placement avoids a second fall and keeps the pad ready for reloading.
        for (var z = -2.05f - half.z; z - half.z >= -6.65f; z -= 0.45f)
            for (var x = -6.2f + half.x; x + half.x <= 6.2f; x += 0.45f)
            {
                var center = new Vector3(x, half.y + 0.035f, z);
                var area = new Bounds(center, clearance * 2f);
                if (placed.Any(area.Intersects) || Physics.CheckBox(transform.TransformPoint(center), clearance, transform.rotation,
                    Physics.AllLayers, QueryTriggerInteraction.Ignore))
                    continue;
                placed.Add(area);
                position = transform.TransformPoint(center - cargo.center);
                return true;
            }
        position = default;
        return false;
    }

    private bool ReserveArrivedCargo()
    {
        if (cargoReserved)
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
            cargoReserved = true;
            return true;
        }

        if (reservationDeadline == 0f)
            reservationDeadline = Time.time + ReservationGrace;
        if (Time.time < reservationDeadline)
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
        return true;
    }
}
