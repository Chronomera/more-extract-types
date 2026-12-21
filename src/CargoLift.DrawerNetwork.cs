using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift
{
    private void ResumeSharedDrawerShipment()
    {
        var observed = observedDrawerLift;
        observedDrawerLift = null;
        remoteDrawerMotion = null;
        remoteDrawerHeight = 0f;
        shipmentSequence = CountDrawers(room.CompletedDrawerMask);
        if (room.ActiveDrawerSlot < 0 || stage is not (Stage.Ascending or Stage.Settling) || observed is not { } shipment ||
            shipment.Views.Length > 256 || shipment.Positions.Length != shipment.Views.Length * 3)
        {
            ReleaseRemoteCargo();
            return;
        }

        carriedViews = shipment.Views;
        carriedPositions = shipment.Positions;
        elapsed = room.DrawerShipmentDuration * liftHeight / LiftRoom.Travel;
        for (var i = 0; i < carriedViews.Length; i++)
        {
            var id = carriedViews[i];
            var origin = new Vector3(carriedPositions[i * 3], carriedPositions[i * 3 + 1], carriedPositions[i * 3 + 2]);
            if (!float.IsFinite(origin.sqrMagnitude) || transform.InverseTransformPoint(origin).sqrMagnitude > 130f)
                continue;
            if (!remoteCargo.TryGetValue(id, out var tracked))
            {
                var view = PhotonView.Find(id);
                if (!view || view.gameObject.scene != gameObject.scene || !view.TryGetComponent<PhysGrabObject>(out var physical) || !physical.rb)
                    continue;
                tracked = new RemoteCargo(physical, physical.rb.isKinematic, physical.rb.detectCollisions);
            }
            if (!tracked.Physical || !tracked.Physical.rb)
                continue;

            if (ValuableData.TryRead(tracked.Physical, out var item))
            {
                committed.Add(new(new(id, item), origin, tracked.WasKinematic, tracked.DetectCollisions, i));
                committedItems.Add(item);
            }
            else if (ExtractionRevival.TryCapture(tracked.Physical, out var head))
                recovery.Add(new(head, tracked.Physical, id, origin, tracked.WasKinematic, tracked.DetectCollisions));
            else
                continue;

            tracked.Physical.rb.isKinematic = true;
            tracked.Physical.rb.detectCollisions = false;
            ExtractionFrogSafety.Commit(tracked.Physical);
            remoteCargo.Remove(id);
        }
        // Any cargo already consumed by the former host still belongs to the existing ledger reservation.
        dollars = Mathf.Max(0, observedDrawerValue - committedItems.Sum(item => item.Dollars));
        ReleaseRemoteCargo();
    }
}
