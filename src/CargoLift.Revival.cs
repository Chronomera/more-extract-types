using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift
{
    private const float RevivalTimeout = 2.2f;
    private const float ShaftReturnTimeout = 6.5f;
    private const float ShaftLandingTimeout = 4f;
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> OccupantDead =
        AccessTools.FieldRefAccess<PlayerAvatar, bool>("deadSet");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> OccupantDisabled =
        AccessTools.FieldRefAccess<PlayerAvatar, bool>("isDisabled");
    private static readonly AccessTools.FieldRef<PlayerAvatar, PlayerTumble> OccupantTumble =
        AccessTools.FieldRefAccess<PlayerAvatar, PlayerTumble>("tumble");
    private static readonly AccessTools.FieldRef<PlayerTumble, bool> OccupantTumbling =
        AccessTools.FieldRefAccess<PlayerTumble, bool>("isTumbling");
    private static readonly AccessTools.FieldRef<PlayerTumble, Rigidbody> OccupantTumbleBody =
        AccessTools.FieldRefAccess<PlayerTumble, Rigidbody>("rb");

    private readonly List<HeadCargo> recovery = new();
    private readonly HashSet<PlayerAvatar> casualties = new();
    private readonly List<ShaftCasualty> shaftReturns = new();
    private readonly List<ShaftRider> shaftRiders = new();
    private float revivalWait;
    private float keepShaftOpenUntil;
    private int revived;

    private static bool IsSemibotCollider(Collider collider) =>
        collider.GetComponentInParent<PlayerAvatar>() || collider.GetComponentInParent<PlayerTumble>() ||
        collider.GetComponentInParent<PlayerController>();

    private bool CloseShaft(float delta)
    {
        if (hatch == 0f || IsTram || Kind == ExtractionKind.ConveyorChutes)
            return true;
        var clear = shaftReturns.Count == 0 && shaftRiders.Count == 0 && Time.time >= keepShaftOpenUntil && room.ShaftEntranceClear();
        hatch = Mathf.MoveTowards(hatch, clear ? 0f : 1f, delta * 1.55f);
        room.Hatch(hatch);
        return hatch == 0f;
    }

    private void CaptureHeadCargo()
    {
        if (IsTram)
            return;
        revivalWait = 0f;
        revived = 0;
        var conveyor = Kind == ExtractionKind.ConveyorChutes;
        var frame = conveyor ? room.ConveyorRecovery : room.LoadFrame;
        var size = conveyor ? new Vector3(1.36f, 1.10f, 1.02f) : room.LoadSize;
        foreach (var candidate in FindObjectsByType<PlayerDeathHead>(FindObjectsSortMode.InstanceID))
        {
            if (!candidate.TryGetComponent<PhysGrabObject>(out var physical) || physical.gameObject.scene != gameObject.scene ||
                !ExtractionRevival.TryCapture(physical, out var head) || !ExtractionRevival.CanRevive(head, head.Actor) ||
                !ContainsOccupant(frame, size, physical.rb.worldCenterOfMass) || physical.grabbed || physical.grabbedLocal ||
                (Kind == ExtractionKind.Balanced && !room.PlatformSupports(physical.rb)))
                continue;

            var body = physical.rb;
            var viewId = shared ? physical.GetComponent<PhotonView>()?.ViewID ?? 0 : 0;
            if (shared && viewId <= 0)
                continue;
            recovery.Add(new(head, physical, viewId, body.position, body.isKinematic, body.detectCollisions));
            physical.OverrideGrabDisable(1f);
            body.isKinematic = true;
            body.detectCollisions = false;
        }
    }

    private void KillConveyorOccupants()
    {
        if (SemiFunc.PlayerGetList() is not { } players)
            return;
        var frame = room.ConveyorThroat;
        var size = new Vector3(0.96f, 1.68f, 0.85f);
        foreach (var avatar in players)
        {
            if (!avatar || avatar.gameObject.scene != gameObject.scene || OccupantDisabled(avatar) || OccupantDead(avatar) ||
                casualties.Contains(avatar) || !ContainsOccupant(frame, size, OccupantPosition(avatar)))
                continue;
            casualties.Add(avatar);
            var remaining = Mathf.Max(0f, room.DrawerShipmentDuration - elapsed);
            ExtractionRevival.HoldWipeFor(avatar, remaining + RevivalTimeout + 1f);
            avatar.PlayerDeath(-1);
        }
    }

    private void DischargeFreightRiders()
    {
        if (!room.HasFreightDeck || SemiFunc.PlayerGetList() is not { } players)
            return;
        foreach (var avatar in players)
        {
            if (!avatar || avatar.gameObject.scene != gameObject.scene || OccupantDisabled(avatar) || OccupantDead(avatar) ||
                !room.InFreightDischarge(OccupantPosition(avatar)))
                continue;
            ExtractionRevival.HoldWipeFor(avatar, ShaftReturnTimeout);
            shaftReturns.Add(new(avatar, Time.time + ShaftReturnTimeout, false));
            avatar.PlayerDeath(-1);
        }
    }

    private void UpdateShaftReturns()
    {
        for (var i = shaftRiders.Count - 1; i >= 0; i--)
        {
            var rider = shaftRiders[i];
            if (!rider.Avatar || ExtractionRevival.IsDeadOrDying(rider.Avatar) || Time.time >= rider.Until ||
                room.ShaftRiderClear(OccupantPosition(rider.Avatar)))
                shaftRiders.RemoveAt(i);
        }

        for (var i = shaftReturns.Count - 1; i >= 0; i--)
        {
            var casualty = shaftReturns[i];
            var avatar = casualty.Avatar;
            if (!avatar || !ExtractionRevival.IsDeadOrDying(avatar) || Time.time >= casualty.Until)
            {
                ExtractionRevival.ReleaseWipeFor(avatar!);
                shaftReturns.RemoveAt(i);
                continue;
            }
            if (!ExtractionRevival.TryCapture(avatar, out var head))
                continue;
            var body = head.Physical.rb;
            var headPosition = body.worldCenterOfMass;
            if (!room.TryGetShaftReturnHeight(headPosition, out var height))
                continue;
            if (!body.isKinematic && Vector3.Dot(body.linearVelocity, transform.up) <= -0.65f &&
                room.TryGetShaftRevivalPosition(headPosition, out var release) && ExtractionRevival.TryRevive(head, release, head.Actor))
            {
                // Let the stock fall sampler see the new position before it starts counting the remaining drop.
                avatar.FallDamageResetSet(0.40f);
                RecordRevival();
                shaftRiders.Add(new(avatar, Time.time + ShaftLandingTimeout));
                shaftReturns.RemoveAt(i);
            }
            else if (!casualty.Dropped && (height < LiftRoom.FreightRevivalBottom || Time.time >= casualty.Until - 2.5f))
            {
                // Retry once from a clear fall column if the head missed the window or caught on machinery.
                head.Physical.Teleport(room.ShaftReturnDrop, body.rotation);
                if (!body.isKinematic)
                    body.linearVelocity = Vector3.zero;
                shaftReturns[i] = casualty with { Dropped = true };
            }
        }
    }

    private static Vector3 OccupantPosition(PlayerAvatar avatar)
    {
        var tumble = OccupantTumble(avatar);
        if (tumble && OccupantTumbling(tumble) && OccupantTumbleBody(tumble) is { } body && body)
            return body.worldCenterOfMass;
        return avatar == SemiFunc.PlayerGetLocal() && PlayerController.instance && PlayerController.instance.rb
            ? PlayerController.instance.rb.position : avatar.transform.position;
    }

    private static bool ContainsOccupant(Transform frame, Vector3 size, Vector3 position)
    {
        var local = frame.InverseTransformPoint(position);
        return local.y >= -0.20f && local.y <= size.y && Mathf.Abs(local.x) <= size.x * 0.5f &&
            Mathf.Abs(local.z) <= size.z * 0.5f;
    }

    private void MoveHeadCargo(float height)
    {
        foreach (var item in recovery)
        {
            if (!item.Physical || !item.Physical.rb)
                continue;
            item.Physical.OverrideGrabDisable(1f);
            if (Kind != ExtractionKind.ConveyorChutes)
                item.Physical.rb.position = room.CargoPosition(item.Position, height);
        }
    }

    private bool SettleRevival(float delta)
    {
        if (IsTram)
            return true;
        revivalWait += delta;
        for (var i = recovery.Count - 1; i >= 0; i--)
        {
            var item = recovery[i];
            RestoreHeadPhysics(item);
            if (ExtractionRevival.TryRevive(item.Head, NextRelease(), item.Head.Actor))
            {
                RecordRevival();
                recovery.RemoveAt(i);
            }
            else if (revivalWait > RevivalTimeout || !item.Physical || !ExtractionRevival.IsDeadOrDying(item.Head.Avatar))
                recovery.RemoveAt(i);
        }
        foreach (var avatar in casualties.ToArray())
        {
            if (!avatar || revivalWait > RevivalTimeout || !ExtractionRevival.IsDeadOrDying(avatar))
            {
                ExtractionRevival.ReleaseWipeFor(avatar!);
                casualties.Remove(avatar!);
                continue;
            }
            if (!ExtractionRevival.TryCapture(avatar, out var head))
                continue;
            if (ExtractionRevival.TryRevive(head, NextRelease(), head.Actor))
            {
                RecordRevival();
                casualties.Remove(avatar);
            }
        }
        return casualties.Count == 0 && recovery.Count == 0;
    }

    private Vector3 NextRelease()
    {
        var center = Kind == ExtractionKind.ConveyorChutes ? room.ConveyorRecovery.position : room.RevivalRelease;
        if (revived == 0)
            return center;
        var angle = revived * 2.4f;
        return center + 0.54f * (Mathf.Cos(angle) * transform.right + Mathf.Sin(angle) * transform.forward);
    }

    private void RecordRevival()
    {
        revived++;
        keepShaftOpenUntil = Time.time + 0.70f;
    }

    private void ReleaseRecovery()
    {
        foreach (var avatar in casualties)
            ExtractionRevival.ReleaseWipeFor(avatar);
        casualties.Clear();
        foreach (var casualty in shaftReturns)
            ExtractionRevival.ReleaseWipeFor(casualty.Avatar);
        shaftReturns.Clear();
        shaftRiders.Clear();
        foreach (var item in recovery)
        {
            if (item.Physical && item.Physical.rb)
                item.Physical.rb.position = item.Position;
            RestoreHeadPhysics(item);
        }
        recovery.Clear();
    }

    private static void RestoreHeadPhysics(HeadCargo item)
    {
        if (!item.Physical || !item.Physical.rb)
            return;
        item.Physical.rb.detectCollisions = item.DetectCollisions;
        item.Physical.rb.isKinematic = item.WasKinematic;
    }

    private readonly record struct HeadCargo(ExtractionRevival.Head Head, PhysGrabObject Physical, int ViewId,
        Vector3 Position, bool WasKinematic, bool DetectCollisions);
    private readonly record struct ShaftCasualty(PlayerAvatar Avatar, float Until, bool Dropped);
    private readonly record struct ShaftRider(PlayerAvatar Avatar, float Until);
}
