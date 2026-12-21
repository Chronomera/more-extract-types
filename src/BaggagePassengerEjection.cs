using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed class BaggagePassengerEjection : MonoBehaviour
{
    internal readonly record struct Carriage(Transform Frame, Vector3 CabinSize);

    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Spawned = AccessTools.FieldRefAccess<PlayerAvatar, bool>("spawned");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Disabled = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isDisabled");
    private static readonly AccessTools.FieldRef<PlayerAvatar, PlayerTumble> Tumble = AccessTools.FieldRefAccess<PlayerAvatar, PlayerTumble>("tumble");
    private static readonly AccessTools.FieldRef<PlayerTumble, bool> Tumbling = AccessTools.FieldRefAccess<PlayerTumble, bool>("isTumbling");
    private static readonly AccessTools.FieldRef<PlayerTumble, Rigidbody> TumbleBody = AccessTools.FieldRefAccess<PlayerTumble, Rigidbody>("rb");
    private static readonly AccessTools.FieldRef<PlayerAvatar, PlayerDeathHead> AvatarHead =
        AccessTools.FieldRefAccess<PlayerAvatar, PlayerDeathHead>("playerDeathHead");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, bool> Triggered = AccessTools.FieldRefAccess<PlayerDeathHead, bool>("triggered");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, float> HeadSpawnTimer =
        AccessTools.FieldRefAccess<PlayerDeathHead, float>("triggeredTimer");

    private readonly List<PendingHead> pending = new();
    private bool departed;
    private float until;

    internal void Begin(Carriage[] carriages, Vector3 rearPosition)
    {
        if (departed || !HasAuthority || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated || carriages.Length == 0)
            return;
        departed = true;
        until = Time.time + 8f;
        var rear = transform.InverseTransformPoint(rearPosition);

        // Snapshot existing heads before triggering any new deaths. Late arrivals cannot join this departure.
        foreach (var head in FindObjectsByType<PlayerDeathHead>(FindObjectsSortMode.None))
        {
            if (!head || head.gameObject.scene != gameObject.scene || !Triggered(head) ||
                !head.TryGetComponent<PhysGrabObject>(out var physical) || !physical.rb ||
                !IsOnBoard(carriages, physical.rb.worldCenterOfMass))
                continue;
            ExtractionRevival.Head? revival = ExtractionRevival.TryCapture(physical, out var token) ? token : null;
            pending.Add(new(head, null, revival, Apron(rear, pending.Count)));
            if (head.playerAvatar)
                ExtractionRevival.HoldWipeFor(head.playerAvatar, 5f);
        }

        var local = SemiFunc.PlayerGetLocal();
        foreach (var avatar in FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.None))
        {
            if (!avatar || avatar.gameObject.scene != gameObject.scene || !Spawned(avatar) || Disabled(avatar) ||
                !IsOnBoard(carriages, BoardingPosition(avatar, local)))
                continue;
            pending.Add(new(null, avatar, null, Apron(rear, pending.Count)));
            ExtractionRevival.HoldWipeFor(avatar, 5f);
            if (!ExtractionRevival.IsDeadOrDying(avatar))
                avatar.PlayerDeath(-1);
        }
    }

    private void FixedUpdate()
    {
        if (pending.Count == 0)
            return;
        if (!HasAuthority || Time.time > until)
        {
            pending.Clear();
            return;
        }
        for (var i = pending.Count - 1; i >= 0; i--)
            if (Release(pending[i]))
                pending.RemoveAt(i);
    }

    private bool Release(PendingHead passenger)
    {
        var head = passenger.Existing;
        if (passenger.Casualty is { } avatar)
        {
            if (!ExtractionRevival.IsDeadOrDying(avatar))
                return true;
            head = AvatarHead(avatar);
            if (!head || !Triggered(head))
                return false;
        }
        if (!head || !Triggered(head))
            return true;
        // Stock repeatedly places a newly activated head until its spawn timer expires.
        if (HeadSpawnTimer(head) > 0f || !head.TryGetComponent<PhysGrabObject>(out var physical) || !physical.rb || physical.rb.isKinematic)
            return false;

        var revival = passenger.Revival;
        if (revival is null && ExtractionRevival.TryCapture(physical, out var ready))
            revival = ready;
        if (revival is { } candidate && ExtractionRevival.TryRevive(candidate, transform.TransformPoint(passenger.Exit), candidate.Actor))
            return true;

        var point = transform.TransformPoint(passenger.Exit + Vector3.up * 0.72f);
        physical.Teleport(point, physical.rb.rotation);
        physical.rb.linearVelocity = -transform.forward * 4.2f + Vector3.up * 1.35f;
        return true;
    }

    private static bool HasAuthority => !SemiFunc.IsMultiplayer() || PhotonNetwork.IsMasterClient;

    private static Vector3 BoardingPosition(PlayerAvatar avatar, PlayerAvatar local)
    {
        var tumble = Tumble(avatar);
        if (tumble && Tumbling(tumble) && TumbleBody(tumble) is { } body && body)
            return body.worldCenterOfMass;
        return avatar == local && PlayerController.instance && PlayerController.instance.rb
            ? PlayerController.instance.rb.position
            : avatar.transform.position;
    }

    private static bool IsOnBoard(Carriage[] carriages, Vector3 position)
    {
        foreach (var carriage in carriages)
        {
            var point = carriage.Frame.InverseTransformPoint(position);
            var size = carriage.CabinSize;
            if (point.y >= -0.15f && point.y <= size.y && Mathf.Abs(point.x) <= size.x * 0.5f &&
                Mathf.Abs(point.z) <= size.z * 0.5f)
                return true;
        }
        return false;
    }

    private static Vector3 Apron(Vector3 rear, int index)
    {
        var x = rear.x + (index % 3 - 1) * 0.8f;
        var z = rear.z - 2.75f - index / 3 % 4 * 0.85f;
        return new Vector3(x, 0.06f, z);
    }

    private readonly record struct PendingHead(PlayerDeathHead? Existing, PlayerAvatar? Casualty,
        ExtractionRevival.Head? Revival, Vector3 Exit);
}
