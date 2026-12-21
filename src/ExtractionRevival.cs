using System.Reflection.Emit;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace MoreExtractTypes;

internal static class ExtractionRevival
{
    internal const string CapabilityKey = "optionalExtractRevivalProtocol";
    internal const int Protocol = 1;
    private const byte ReleaseEvent = 181;
    private const float ReleaseLifetime = 3f;
    private const float MaximumWipeHold = 11f;
    private const float NativeHeightOffset = 0.25f;

    private static readonly AccessTools.FieldRef<PlayerAvatar, PlayerDeathHead> AvatarHead =
        AccessTools.FieldRefAccess<PlayerAvatar, PlayerDeathHead>("playerDeathHead");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> AvatarSpawned =
        AccessTools.FieldRefAccess<PlayerAvatar, bool>("spawned");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> AvatarDead =
        AccessTools.FieldRefAccess<PlayerAvatar, bool>("deadSet");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> AvatarDisabled =
        AccessTools.FieldRefAccess<PlayerAvatar, bool>("isDisabled");
    private static readonly AccessTools.FieldRef<PlayerAvatar, int> RevivalRevision =
        AccessTools.FieldRefAccess<PlayerAvatar, int>("cameraCullingTransitionRevision");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, PhysGrabObject> HeadPhysical =
        AccessTools.FieldRefAccess<PlayerDeathHead, PhysGrabObject>("physGrabObject");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, bool> HeadTriggered =
        AccessTools.FieldRefAccess<PlayerDeathHead, bool>("triggered");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, float> HeadTriggerTimer =
        AccessTools.FieldRefAccess<PlayerDeathHead, float>("triggeredTimer");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, Collider[]> HeadColliders =
        AccessTools.FieldRefAccess<PlayerDeathHead, Collider[]>("colliders");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, bool> HeadInExtraction =
        AccessTools.FieldRefAccess<PlayerDeathHead, bool>("inExtractionPoint");

    internal readonly record struct Head(PlayerAvatar Avatar, PlayerDeathHead DeathHead, PhysGrabObject Physical,
        int Actor, int Revision);

    private readonly record struct Release(Head Head, Vector3 Position, LevelGenerator Level, float Expires,
        Room? Room, int Master, int ExtractionActor);

    private readonly record struct WipeHold(LevelGenerator Level, Room? Room, int Actor, float Expires);

    private static readonly Dictionary<PlayerAvatar, Release> releases = new();
    private static readonly Dictionary<PlayerAvatar, WipeHold> wipeHolds = new();
    private static readonly ReleaseReceiver receiver = new();
    private static bool listening;

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(PlayerAvatar), "ReviveRPC"),
            transpiler: new HarmonyMethod(typeof(ExtractionRevival), nameof(ProjectReleasePoint)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(PlayerAvatar), "Revive"),
            prefix: new HarmonyMethod(typeof(ExtractionRevival), nameof(BeforeNativeBroadcast)) { priority = Priority.Last });
        harmony.Patch(AccessTools.DeclaredMethod(typeof(RunManager), "ChangeLevel"),
            prefix: new HarmonyMethod(typeof(ExtractionRevival), nameof(BeforeChangeLevel)));
        if (!listening)
        {
            PhotonNetwork.AddCallbackTarget(receiver);
            listening = true;
        }
    }

    internal static void Uninstall()
    {
        if (listening)
            PhotonNetwork.RemoveCallbackTarget(receiver);
        listening = false;
        releases.Clear();
        wipeHolds.Clear();
    }

    internal static bool IsDeadOrDying(PlayerAvatar avatar) => avatar && AvatarDead(avatar);

    internal static bool TryCapture(PlayerAvatar avatar, out Head head)
    {
        head = default;
        return avatar && AvatarHead(avatar) is { } native && native && native.playerAvatar == avatar &&
            TryCapture(HeadPhysical(native), out head);
    }

    internal static bool TryCapture(PhysGrabObject physical, out Head head)
    {
        head = default;
        if (!OwnsAuthority() || !TryReadLinked(physical, out var linked) || !linked.DeathHead.isActiveAndEnabled ||
            !physical.gameObject.activeInHierarchy || !physical.spawned || physical.dead || !physical.rb ||
            !physical.rb.detectCollisions || !HeadTriggered(linked.DeathHead) || HeadTriggerTimer(linked.DeathHead) > 0 ||
            HeadColliders(linked.DeathHead) is not { } colliders || !colliders.Any(collider =>
                collider && collider.enabled && collider.gameObject.activeInHierarchy && collider.attachedRigidbody == physical.rb))
            return false;
        head = linked;
        return true;
    }

    internal static bool CanRevive(Head head, int extractionActor = 0) =>
        TryCapture(head.Physical, out var current) && current == head && SameCrew(head.Actor, extractionActor);

    internal static bool TryRevive(Head head, Vector3 releaseWorldPosition, int extractionActor = 0)
    {
        if (!Finite(releaseWorldPosition) || !CanRevive(head, extractionActor) || releases.ContainsKey(head.Avatar))
            return false;

        var room = GameManager.Multiplayer() ? PhotonNetwork.CurrentRoom : null;
        releases[head.Avatar] = new Release(head, releaseWorldPosition, LevelGenerator.Instance,
            Time.realtimeSinceStartup + ReleaseLifetime, room, room?.MasterClientId ?? 0, extractionActor);

        var wasInside = HeadInExtraction(head.DeathHead);
        HeadInExtraction(head.DeathHead) = true;
        try
        {
            head.DeathHead.Revive();
            var revived = !AvatarDead(head.Avatar) && !AvatarDisabled(head.Avatar);
            if (revived)
                ReleaseWipeFor(head.Avatar);
            return revived;
        }
        finally
        {
            releases.Remove(head.Avatar);
            if (head.DeathHead)
                HeadInExtraction(head.DeathHead) = wasInside;
        }
    }

    internal static void HoldWipeFor(PlayerAvatar avatar, float seconds)
    {
        if (!avatar || !OwnedMissionAvatar(avatar) || !OwnsAuthority() || !float.IsFinite(seconds) || seconds <= 0)
            return;
        var room = GameManager.Multiplayer() ? PhotonNetwork.CurrentRoom : null;
        var actor = ActorOf(avatar, room);
        if (actor < 0 || (room is not null && RivalsBridge.CrewSide(actor) == 0))
            return;
        wipeHolds[avatar] = new WipeHold(LevelGenerator.Instance, room, actor,
            Time.time + Mathf.Min(seconds, MaximumWipeHold));
    }

    internal static void ReleaseWipeFor(PlayerAvatar avatar)
    {
        if (avatar is not null)
            wipeHolds.Remove(avatar);
    }

    internal static bool SharedWipeHeld() => GameManager.instance && GameManager.Multiplayer() && PendingWipe();

    private static bool BeforeChangeLevel(bool __0, bool __1, RunManager.ChangeLevelType __2) =>
        __0 || !__1 || (int)__2 != 0 || !PendingWipe();

    private static bool PendingWipe()
    {
        if (wipeHolds.Count == 0)
            return false;
        if (!OwnsAuthority())
        {
            wipeHolds.Clear();
            return false;
        }

        var room = GameManager.Multiplayer() ? PhotonNetwork.CurrentRoom : null;
        var now = Time.time;
        var held = false;
        foreach (var (avatar, hold) in wipeHolds.ToArray())
        {
            if (!avatar || hold.Expires <= now || hold.Level != LevelGenerator.Instance || !ReferenceEquals(hold.Room, room) ||
                ActorOf(avatar, room) != hold.Actor || !OwnedMissionAvatar(avatar))
                wipeHolds.Remove(avatar!);
            else if (AvatarDead(avatar) && AvatarDisabled(avatar))
                held = true;
        }
        return held;
    }

    private static bool OwnsAuthority() => GameManager.instance && (!GameManager.Multiplayer() ||
        (PhotonNetwork.IsMasterClient && RivalsBridge.OwnsAuthority && SharedRoom() is not null));

    private static Room? SharedRoom() => RivalsBridge.InMission &&
        PhotonNetwork.CurrentRoom is { IsOpen: false, IsVisible: false } room && room.Players.Values.All(player =>
            !player.IsInactive && player.CustomProperties[CapabilityKey] is int version && version == Protocol) ? room : null;

    private static bool InMission(PlayerAvatar avatar) => LevelGenerator.Instance is { } level && level && level.Generated &&
        level.Level && SemiFunc.RunIsLevel(level.Level) && level.gameObject.scene == avatar.gameObject.scene;

    private static bool OwnedMissionAvatar(PlayerAvatar avatar) => AvatarSpawned(avatar) && InMission(avatar) &&
        GameDirector.instance && SemiFunc.PlayerGetList().Contains(avatar);

    private static bool TryReadLinked(PhysGrabObject physical, out Head head, bool requireDisabled = true)
    {
        head = default;
        if (!physical || !physical.TryGetComponent<PlayerDeathHead>(out var native) || native.playerAvatar is not { } avatar ||
            !avatar || !avatar.playerHealth || AvatarHead(avatar) != native || HeadPhysical(native) != physical ||
            !AvatarDead(avatar) || (requireDisabled && !AvatarDisabled(avatar)) ||
            physical.gameObject.scene != avatar.gameObject.scene || !OwnedMissionAvatar(avatar))
            return false;

        var actor = ActorOf(avatar, GameManager.Multiplayer() ? PhotonNetwork.CurrentRoom : null);
        if (actor < 0)
            return false;
        head = new Head(avatar, native, physical, actor, RevivalRevision(avatar));
        return true;
    }

    private static int ActorOf(PlayerAvatar avatar, Room? room)
    {
        if (room is null)
            return GameManager.Multiplayer() ? -1 : 0;
        return avatar.TryGetComponent<PhotonView>(out var view) && view.ViewID > 0 &&
            view.Owner is { IsInactive: false } owner && Present(room, owner.ActorNumber) ? owner.ActorNumber : -1;
    }

    private static bool SameCrew(int headActor, int extractionActor)
    {
        if (!GameManager.Multiplayer())
            return headActor == 0 && extractionActor == 0;
        if (PhotonNetwork.CurrentRoom is not { } room || !Present(room, extractionActor) || !Present(room, headActor))
            return false;
        var side = RivalsBridge.CrewSide(extractionActor);
        return side != 0 && side == RivalsBridge.CrewSide(headActor);
    }

    private static bool Present(Room room, int actor) => actor > 0 && room.GetPlayer(actor) is { IsInactive: false };

    private static bool Finite(Vector3 position) =>
        float.IsFinite(position.x) && float.IsFinite(position.y) && float.IsFinite(position.z);

    private static bool BeforeNativeBroadcast(PlayerAvatar __instance, bool __0)
    {
        if (__0 || !releases.TryGetValue(__instance, out var release) || release.Room is null)
            return true;
        if (!Current(release) || !PhotonNetwork.IsMasterClient || !release.Head.Avatar.TryGetComponent<PhotonView>(out var avatar) ||
            !release.Head.Physical.TryGetComponent<PhotonView>(out var head) || avatar.ViewID <= 0 || head.ViewID <= 0)
            return false;
        // Both events use the same ordered Photon channel. Position arrives before the native ReviveRPC.
        return PhotonNetwork.RaiseEvent(ReleaseEvent,
            new object[] { avatar.ViewID, head.ViewID, release.Head.Revision, release.ExtractionActor, release.Position },
            new RaiseEventOptions { Receivers = ReceiverGroup.Others, CachingOption = EventCaching.DoNotCache }, SendOptions.SendReliable);
    }

    private static bool Current(Release release) => release.Level && release.Level == LevelGenerator.Instance &&
        Time.realtimeSinceStartup < release.Expires && (release.Room is null ? !GameManager.Multiplayer() :
        ReferenceEquals(PhotonNetwork.CurrentRoom, release.Room) && release.Room.MasterClientId == release.Master && RivalsBridge.InMission);

    private static IEnumerable<CodeInstruction> ProjectReleasePoint(IEnumerable<CodeInstruction> source)
    {
        var instructions = source.ToList();
        var center = AccessTools.Field(typeof(PhysGrabObject), nameof(PhysGrabObject.centerPoint));
        var indexes = Enumerable.Range(0, instructions.Count).Where(index => instructions[index].LoadsField(center)).ToArray();
        if (indexes.Length != 1)
            throw new InvalidOperationException("The native revival point could not be matched.");

        // Preserve the original object's stack position and any jump/exception metadata on its load.
        var at = indexes[0];
        instructions[at].opcode = OpCodes.Ldarg_0;
        instructions[at].operand = null;
        instructions.Insert(at + 1, new CodeInstruction(OpCodes.Ldarg_1));
        instructions.Insert(at + 2, CodeInstruction.Call(typeof(ExtractionRevival), nameof(ReadCenter)));
        return instructions;
    }

    private static Vector3 ReadCenter(PhysGrabObject physical, PlayerAvatar avatar, bool truck)
    {
        if (truck || !releases.TryGetValue(avatar, out var release))
            return physical.centerPoint;
        if (!Current(release))
        {
            releases.Remove(avatar);
            return physical.centerPoint;
        }
        var revision = unchecked(release.Head.Revision + 1);
        if (release.Head.Physical != physical || (revision == 0 ? 1 : revision) != RevivalRevision(avatar))
            return physical.centerPoint;
        releases.Remove(avatar);
        return release.Position + Vector3.up * NativeHeightOffset;
    }

    private sealed class ReleaseReceiver : IOnEventCallback
    {
        public void OnEvent(EventData data)
        {
            if (data.Code != ReleaseEvent || SharedRoom() is not { } room || PhotonNetwork.IsMasterClient ||
                data.Sender != room.MasterClientId || !Present(room, data.Sender) ||
                data.CustomData is not object[] { Length: 5 } payload ||
                payload is not [int avatarId, int headId, int revision, int extractionActor, Vector3 position] ||
                avatarId <= 0 || headId <= 0 || !Finite(position))
                return;

            var avatarView = PhotonView.Find(avatarId);
            var headView = PhotonView.Find(headId);
            if (!avatarView || !headView || !headView.TryGetComponent<PhysGrabObject>(out var physical) ||
                !TryReadLinked(physical, out var head, requireDisabled: false) || head.Avatar.gameObject != avatarView.gameObject ||
                head.Revision != revision || !SameCrew(head.Actor, extractionActor))
                return;

            foreach (var avatar in releases.Where(pair => !pair.Key || !Current(pair.Value)).Select(pair => pair.Key).ToArray())
                releases.Remove(avatar);
            releases[head.Avatar] = new Release(head, position, LevelGenerator.Instance,
                Time.realtimeSinceStartup + ReleaseLifetime, room, data.Sender, extractionActor);
        }
    }
}
