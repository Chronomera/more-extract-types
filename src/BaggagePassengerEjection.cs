using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed class BaggagePassengerEjection : MonoBehaviour
{
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Dead = AccessTools.FieldRefAccess<PlayerAvatar, bool>("deadSet");
    private static readonly AccessTools.FieldRef<PlayerAvatar, float> DeadTimer = AccessTools.FieldRefAccess<PlayerAvatar, float>("deadTimer");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, bool> Triggered = AccessTools.FieldRefAccess<PlayerDeathHead, bool>("triggered");
    private static readonly System.Reflection.MethodInfo Death = AccessTools.DeclaredMethod(typeof(PlayerAvatar), "PlayerDeath", [typeof(int)]);
    private readonly HashSet<int> launched = new();
    private readonly HashSet<int> passengers = new();
    private static readonly AccessTools.FieldRef<PlayerAvatar, PlayerDeathHead> Head =
        AccessTools.FieldRefAccess<PlayerAvatar, PlayerDeathHead>("playerDeathHead");
    private Vector3[] boardingCenters = [];
    private Vector3 baySize;
    private bool departed;
    private float until;

    internal void Begin(Vector3[] centers, Vector3 size)
    {
        if (departed)
            return;
        departed = true;
        boardingCenters = centers.Select(transform.InverseTransformPoint).ToArray();
        baySize = size;
        until = Time.time + 8f;
        if (!LevelGenerator.Instance || !LevelGenerator.Instance.Generated)
            return;
        foreach (var avatar in FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.None))
            if (avatar && avatar.gameObject.scene == gameObject.scene && OnBoard(avatar.transform.position) && Head(avatar) is { } head && head)
                passengers.Add(head.GetInstanceID());
        var local = SemiFunc.PlayerGetLocal();
        if (local && !Dead(local) && PlayerController.instance && OnBoard(PlayerController.instance.rb.position))
        {
            Death.Invoke(local, [-1]);
            if (Dead(local))
                DeadTimer(local) = 0f;
        }
    }

    private void FixedUpdate()
    {
        if (!departed || Time.time > until || (SemiFunc.IsMultiplayer() && !PhotonNetwork.IsMasterClient))
            return;
        foreach (var head in FindObjectsByType<PlayerDeathHead>(FindObjectsSortMode.None))
        {
            if (!head || head.gameObject.scene != gameObject.scene || !Triggered(head) ||
                (!passengers.Contains(head.GetInstanceID()) && !OnBoard(head.transform.position)) ||
                !head.TryGetComponent<PhysGrabObject>(out var physical) || !physical.rb || physical.rb.isKinematic || !launched.Add(head.GetInstanceID()))
                continue;
            var local = transform.InverseTransformPoint(head.transform.position);
            var apron = new Vector3(Mathf.Clamp(local.x, -5.7f, 5.7f), 0.72f, LiftRoom.DeckZ - baySize.z / 2f - 0.56f);
            physical.Teleport(transform.TransformPoint(apron), physical.rb.rotation);
            physical.rb.linearVelocity = -transform.forward * 4.2f + Vector3.up * 1.35f;
        }
    }

    private bool OnBoard(Vector3 position)
    {
        var point = transform.InverseTransformPoint(position);
        foreach (var center in boardingCenters)
        {
            var local = point - center;
            if (local.y >= -0.15f && local.y <= baySize.y && Mathf.Abs(local.x) <= baySize.x / 2f &&
                Mathf.Abs(local.z) <= baySize.z / 2f + 0.08f)
                return true;
        }
        return false;
    }
}
