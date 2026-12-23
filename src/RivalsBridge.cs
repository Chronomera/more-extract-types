using System.Reflection;
using System.Globalization;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace MoreExtractTypes;

internal static class RivalsBridge
{
    internal const int SettlementProtocol = 2;
    private static readonly Type? Api = Type.GetType("Rivals.Plugin.WeightedExtractCompatibility, Rivals", throwOnError: false);
    private static readonly Func<bool>? SharedMission = Bind<Func<bool>>("InSharedMission");
    private static readonly Func<bool>? Authority = Bind<Func<bool>>("IsAuthority");
    private static readonly Func<bool>? Start = Bind<Func<bool>>("CanStartLift");
    private static readonly Func<int, bool>? Claimed = Bind<Func<int, bool>>("CargoClaimed");
    private static readonly Func<PhysGrabObject, int>? Activator = Bind<Func<PhysGrabObject, int>>("ActivatingActor");
    private static readonly Func<int, int>? Side = Bind<Func<int, int>>("CrewSide");
    private static readonly Func<int, int[], int[], bool>? ReserveCargo = Bind<Func<int, int[], int[], bool>>("Reserve");
    private static readonly Func<bool>? CompleteCargo = Bind<Func<bool>>("Complete");
    private static readonly Func<int[]>? TramActors = Bind<Func<int[]>>("TramCrewActors");
    private static readonly Func<int, int[], int[], bool>? ReserveTramCargo = Bind<Func<int, int[], int[], bool>>("ReserveTram");
    private static readonly Func<int, bool>? CompleteTramCargo = Bind<Func<int, bool>>("CompleteTram");
    private static readonly Func<int>? SettlementVersion = Bind<Func<int>>("GetSettlementProtocol");
    private static readonly Func<int, int, bool>? StartShipment = Bind<Func<int, int, bool>>("CanStartShipment");
    private static readonly Func<int, int, int[], int[], int, bool>? ReserveShipmentCargo =
        Bind<Func<int, int, int[], int[], int, bool>>("ReserveShipment");
    private static readonly Func<int, bool>? CompleteShipmentCargo = Bind<Func<int, bool>>("CompleteShipment");
    private static readonly Func<int, int[], int[], int, bool>? ReserveScaledTramCargo =
        Bind<Func<int, int[], int[], int, bool>>("ReserveTramScaled");
    private static readonly Action<Func<bool>?>? SetPendingRevival = Bind<Action<Func<bool>?>>("SetBonusRevivalPending");
    private static readonly Func<Vector3, int>? AssignRequired = Bind<Func<Vector3, int>>("RequiredRoomAssignment");
    private static readonly Func<int, int>? RequiredQuota = Bind<Func<int, int>>("RequiredRoomQuota");
    private static readonly Func<int, int, int[]>? RequiredPoint = Bind<Func<int, int, int[]>>("RequiredRoomPoint");
    private static readonly Func<int, int, int[], int[], bool, Vector3, float, Action<PhysGrabObject>, bool>? ReserveRequired =
        Bind<Func<int, int, int[], int[], bool, Vector3, float, Action<PhysGrabObject>, bool>>("ReserveRequiredRoom");
    private static readonly Func<int, bool>? RequiredPaid = Bind<Func<int, bool>>("RequiredRoomPaid");
    private static readonly Func<int, int, int, int, int, bool>? RequiredDrawer =
        Bind<Func<int, int, int, int, int, bool>>("ReserveRequiredDrawer");
    internal static bool Available => SharedMission is not null && Authority is not null && Start is not null && Claimed is not null &&
        Activator is not null && Side is not null && ReserveCargo is not null && CompleteCargo is not null;
    internal static bool InMission => SharedMission?.Invoke() == true;
    internal static bool OwnsAuthority => Authority?.Invoke() == true;
    internal static bool CanStart => Start?.Invoke() == true;
    internal static bool IsClaimed(int view) => Claimed?.Invoke(view) == true;
    internal static int Actor(PhysGrabObject cargo) => Activator?.Invoke(cargo) ?? 0;
    internal static int CrewSide(int actor) => Side?.Invoke(actor) ?? 0;
    internal static bool Reserve(int actor, int[] views, int[] dollars) => ReserveCargo?.Invoke(actor, views, dollars) == true;
    internal static bool Complete() => CompleteCargo?.Invoke() == true;
    internal static bool TramAvailable => TramActors is not null && ReserveTramCargo is not null && CompleteTramCargo is not null;
    internal static int[] TramCrewActors() => TramActors?.Invoke() ?? [];
    internal static bool ReserveTram(int actor, int[] views, int[] dollars) => ReserveTramCargo?.Invoke(actor, views, dollars) == true;
    internal static bool CompleteTram(int actor) => CompleteTramCargo?.Invoke(actor) == true;
    internal static bool SettlementAvailable => SettlementVersion?.Invoke() == SettlementProtocol && StartShipment is not null &&
        ReserveShipmentCargo is not null && CompleteShipmentCargo is not null && ReserveScaledTramCargo is not null;
    internal static bool CanStartShipment(int actor, int sequence) => StartShipment?.Invoke(actor, sequence) == true;
    internal static bool ReserveShipment(int actor, int sequence, int[] views, int[] dollars, int factor) =>
        ReserveShipmentCargo?.Invoke(actor, sequence, views, dollars, factor) == true;
    internal static bool CompleteShipment(int sequence) => CompleteShipmentCargo?.Invoke(sequence) == true;
    internal static bool ReserveTramScaled(int actor, int[] views, int[] dollars, int factor) =>
        ReserveScaledTramCargo?.Invoke(actor, views, dollars, factor) == true;
    internal static void SetBonusRevivalPending(Func<bool>? pending) => SetPendingRevival?.Invoke(pending);
    internal static bool RequiredRoomAvailable => AssignRequired is not null && RequiredPoint is not null &&
        ReserveRequired is not null && RequiredPaid is not null;
    internal static int RequiredRoomAssignment(Vector3 chamber) => AssignRequired?.Invoke(chamber) ?? 0;
    internal static int RequiredRoomQuota(int point) => RequiredQuota?.Invoke(point) ?? 0;
    internal static int[] RequiredRoomPoint(int actor, int assignedPoint) => RequiredPoint?.Invoke(actor, assignedPoint) ?? [];
    internal static bool ReserveRequiredRoom(int actor, int point, int[] views, int[] values, bool deferred, Vector3 spawn,
        float animationDelay, Action<PhysGrabObject> deliver) => ReserveRequired?.Invoke(actor, point, views, values, deferred, spawn,
            animationDelay, deliver) == true;
    internal static bool RequiredRoomPaid(int point) => RequiredPaid?.Invoke(point) == true;
    internal static bool RequiredDrawerAvailable => RequiredDrawer is not null;
    internal static bool ReserveRequiredDrawer(int actor, int point, int view, int value, int factor) =>
        RequiredDrawer?.Invoke(actor, point, view, value, factor) == true;
    private static T? Bind<T>(string name) where T : Delegate =>
        Api?.GetMethod(name, BindingFlags.Public | BindingFlags.Static)?.CreateDelegate(typeof(T)) as T;
}

internal sealed class RivalsLiftNetwork : MonoBehaviour, IPunInstantiateMagicCallback, IPunObservable
{
    private const string PrefabPrefix = "WeightedExtract/Room/";
    private const string TramPrefix = "WeightedExtract/Tram/";
    private const string ManualPrefix = "MoreExtractTypes/Manual/";
    private const string ConfirmPrefix = "MoreExtractTypes/Confirm/";
    private const string RequiredPrefix = "MoreExtractTypes/Required/";
    private const string SupportsLift = "weightedExtractProtocol";
    private const string SupportsTram = "expiringTramProtocol";
    private const string SupportsManual = "manualExtractProtocol";
    private const string SupportsSettlement = "weightedExtractSettlementProtocol";
    private const string SupportsConfirmation = "moreExtractTypesConfirmButton";
    private const string SupportsRequired = "moreExtractTypesRequiredRoom";
    private const string SupportsRequiredDrawer = "moreExtractTypesRequiredDrawer";
    private const int Protocol = 10;
    private const int TramProtocol = 4;
    private const int ManualProtocol = 6;
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Dead = AccessTools.FieldRefAccess<PlayerAvatar, bool>("deadSet");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Disabled = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isDisabled");
    private static Room? advertisedRoom;
    private static float nextAdvertise;
    private CargoLift lift = null!;
    private PhotonView view = null!;

    internal static void Advertise()
    {
        var room = PhotonNetwork.CurrentRoom;
        if (room is null || room.IsOpen || room.IsVisible || !RivalsBridge.Available)
        {
            advertisedRoom = null;
            return;
        }
        if (ReferenceEquals(advertisedRoom, room) || Time.unscaledTime < nextAdvertise)
            return;
        nextAdvertise = Time.unscaledTime + 0.75f;
        if (PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable
        {
            [SupportsLift] = Protocol,
            [SupportsTram] = RivalsBridge.TramAvailable ? TramProtocol : 0,
            [SupportsManual] = ManualProtocol,
            [SupportsRequired] = RivalsBridge.RequiredRoomAvailable ? 1 : 0,
            [SupportsRequiredDrawer] = RivalsBridge.RequiredDrawerAvailable ? 1 : 0,
            [SupportsConfirmation] = Plugin.ConfirmButtonLoaded ? 1 : 0,
            [ExtractionRevival.CapabilityKey] = ExtractionRevival.Protocol,
            [SupportsSettlement] = RivalsBridge.SettlementAvailable ? RivalsBridge.SettlementProtocol : 0
        }))
            advertisedRoom = room;
    }

    internal static bool CanPlace => RivalsBridge.Available && RivalsBridge.InMission && PhotonNetwork.IsMasterClient &&
        PhotonNetwork.CurrentRoom is { IsOpen: false, IsVisible: false } &&
        AllSupport(SupportsLift) && AllSupport(ExtractionRevival.CapabilityKey, ExtractionRevival.Protocol);

    internal static bool SupportsMap(Region region) =>
        region != Region.Manor || AllSupport(SupportsManual, ManualProtocol);

    internal static bool Supports(ExtractionKind kind) => kind switch
    {
        ExtractionKind.Weighted => true,
        ExtractionKind.Expiring => RivalsBridge.TramAvailable && AllSupport(SupportsTram, TramProtocol),
        ExtractionKind.ConveyorChutes => ScaledSettlement && AllSupport(SupportsManual, ManualProtocol),
        _ => HasVariantTuning(kind) && AllSupport(SupportsManual, ManualProtocol)
    };

    internal static bool ScaledSettlement => RivalsBridge.SettlementAvailable && PhotonNetwork.CurrentRoom is not null &&
        AllSupport(SupportsSettlement, RivalsBridge.SettlementProtocol);

    internal static bool RequiredSettlement => RivalsBridge.RequiredRoomAvailable && PhotonNetwork.CurrentRoom is not null &&
        AllSupport(SupportsRequired, 1);

    internal static bool RequiredDrawers => RivalsBridge.RequiredDrawerAvailable && AllSupport(SupportsRequiredDrawer, 1);

    private static bool AllSupport(string key, int version = Protocol) =>
        PhotonNetwork.CurrentRoom.Players.Values.All(player => !player.IsInactive && player.CustomProperties[key] is int protocol && protocol == version);

    private static bool HasVariantTuning(ExtractionKind kind) => kind is ExtractionKind.Quantity or ExtractionKind.ValuePrecision or
        ExtractionKind.WeightPrecision or ExtractionKind.Gilded or ExtractionKind.ConveyorChutes or ExtractionKind.Balanced;

    internal static GameObject Spawn(TileLook look, ExtractionPlan plan, Vector3 center, Quaternion rotation,
        Vector3 parentPosition, int side, int column, int row, bool required = false)
    {
        var region = (int)look.Region;
        var confirm = ExtractionPlan.HasConfirmableGoal(plan.Kind) && AllSupport(SupportsConfirmation, 1);
        var prefab = confirm ? ConfirmPrefix + region + "/" + (int)plan.Kind : plan.Kind switch
        {
            ExtractionKind.Weighted => PrefabPrefix + region,
            ExtractionKind.Expiring => TramPrefix + region,
            _ => ManualPrefix + region + "/" + (int)plan.Kind
        };
        if (required)
            prefab = RequiredPrefix + prefab;
        object requirement = plan.Kind switch
        {
            ExtractionKind.Weighted => Mathf.Clamp(plan.Target, 1f, 100f),
            ExtractionKind.Expiring => plan.Deadline,
            _ => new[] { plan.Target, plan.Minimum, plan.Maximum, plan.MinimumCondition }
        };
        // The wheel and drawers receive the room data. PhysGrabObject reads the first three entries as its scale.
        object[] data = plan.Kind is ExtractionKind.ConveyorChutes or ExtractionKind.Balanced
            ? [1f, 1f, 1f, requirement, parentPosition, side, column, row, required]
            : [requirement, parentPosition, side, column, row, required];
        return PhotonNetwork.InstantiateRoomObject(prefab, center, rotation, 0, data);
    }

    internal static bool CreatePrefab(string __0, Vector3 __1, Quaternion __2, ref GameObject __result)
    {
        var required = __0.StartsWith(RequiredPrefix, StringComparison.Ordinal);
        var prefab = required ? __0.Substring(RequiredPrefix.Length) : __0;
        var tram = prefab.StartsWith(TramPrefix, StringComparison.Ordinal);
        var variant = prefab.StartsWith(ManualPrefix, StringComparison.Ordinal);
        var confirm = prefab.StartsWith(ConfirmPrefix, StringComparison.Ordinal);
        if (!tram && !variant && !confirm && !prefab.StartsWith(PrefabPrefix, StringComparison.Ordinal))
            return true;
        if (!RivalsBridge.Available || !RivalsBridge.InMission || (tram && !RivalsBridge.TramAvailable) ||
            required && !RivalsBridge.RequiredRoomAvailable)
            return false;

        var prefix = confirm ? ConfirmPrefix : variant ? ManualPrefix : tram ? TramPrefix : PrefabPrefix;
        var suffix = prefab.Substring(prefix.Length);
        var kind = tram ? ExtractionKind.Expiring : ExtractionKind.Weighted;
        if (variant || confirm)
        {
            var separator = suffix.IndexOf('/');
            if (separator < 0 || !int.TryParse(suffix.Substring(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var type) ||
                !(confirm ? ExtractionPlan.HasConfirmableGoal((ExtractionKind)type) : HasVariantTuning((ExtractionKind)type)))
                return false;
            kind = (ExtractionKind)type;
            suffix = suffix.Substring(0, separator);
        }
        if (!int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var region) ||
            !TileLook.TryGet((Region)region, out var look))
            return false;
        __result = Placement.CreateNetworkRoom(LevelGenerator.Instance, look, __1, __2, kind, confirm, required);
        return false;
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        view = GetComponent<PhotonView>();
        lift = GetComponent<CargoLift>();
        if (!view.IsRoomView)
            return;
        var data = view.InstantiationData;
        if (lift.Kind is ExtractionKind.ConveyorChutes or ExtractionKind.Balanced)
        {
            if (data is not [1f, 1f, 1f, .. var roomData])
                return;
            data = roomData;
        }
        if (data is not [object requirement, Vector3 parent, int side, int column, int row, bool required] || side is < 0 or > 3 ||
            required != lift.IsRequiredRoom)
            return;
        if (HasVariantTuning(lift.Kind))
        {
            if (requirement is not float[] { Length: 4 } values || !lift.SetNetworkRequirement(values))
                return;
        }
        else
        {
            if (requirement is not float limit || !float.IsFinite(limit) || limit < 1 || limit > (lift.IsTram ? 124_000f : 100f))
                return;
            if (lift.IsTram)
                lift.SetNetworkTram(limit);
            else
                lift.SetNetworkThreshold(limit);
        }
        Placement.SetGridPosition(GetComponent<Module>(), column, row);
        if (!PhotonNetwork.IsMasterClient && Placement.OpenRemoteEntrance(gameObject.scene, parent, side) is { } module)
            GetComponent<LiftRoom>().MatchConnection(module.transform);
        view.ObservedComponents = [this];
        view.Synchronization = ViewSynchronization.UnreliableOnChange;
    }

    internal void RequestActivation(int slot) => view.RPC(nameof(ActivateBonusExtract), RpcTarget.MasterClient, slot);

    internal void SendSurplusAnimation(int outlet, bool launched)
    {
        if (PhotonNetwork.IsMasterClient && RivalsBridge.OwnsAuthority)
            view.RPC(nameof(AnimateSurplusReturn), RpcTarget.Others, outlet, launched);
    }

    [PunRPC]
    private void AnimateSurplusReturn(int outlet, bool launched, PhotonMessageInfo info)
    {
        if (!lift || info.Sender is not { IsMasterClient: true })
            return;
        GetComponent<LiftRoom>().ObserveSurplusAnimation(outlet, launched);
    }

    [PunRPC]
    private void ActivateBonusExtract(int slot, PhotonMessageInfo info)
    {
        if (!lift || !PhotonNetwork.IsMasterClient || !RivalsBridge.OwnsAuthority ||
            info.Sender is not { IsInactive: false } sender || RivalsBridge.CrewSide(sender.ActorNumber) == 0)
            return;
        foreach (var avatar in FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.None))
        {
            if (avatar.gameObject.scene != gameObject.scene || !avatar.TryGetComponent<PhotonView>(out var playerView) ||
                playerView.OwnerActorNr != sender.ActorNumber || Dead(avatar) || Disabled(avatar))
                continue;
            lift.RequestSharedActivation(sender.ActorNumber, avatar.transform.position, slot);
            return;
        }
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (!lift)
            return;
        if (stream.IsWriting)
        {
            var snapshot = lift.Snapshot;
            stream.SendNext(snapshot.Height);
            stream.SendNext(snapshot.Hatch);
            stream.SendNext(snapshot.Stage);
            stream.SendNext(snapshot.Actor);
            stream.SendNext(snapshot.Message);
            stream.SendNext(snapshot.Views);
            stream.SendNext(snapshot.Positions);
            stream.SendNext(snapshot.ReturnedDeck);
            if (HasVariantTuning(lift.Kind) || lift.UsesConfirmation)
            {
                var controls = lift.ManualSnapshot;
                stream.SendNext(controls.Ready);
                stream.SendNext(controls.Dollars);
                stream.SendNext(controls.Target);
                stream.SendNext(controls.Lower);
                stream.SendNext(controls.Upper);
                stream.SendNext(controls.Tilt);
                stream.SendNext(controls.WeightMass);
                if (lift.Kind == ExtractionKind.Balanced)
                    stream.SendNext(controls.BalancedDollars);
            }
            if (lift.Kind == ExtractionKind.ConveyorChutes)
            {
                var drawer = lift.DrawerSnapshot;
                stream.SendNext(drawer.Seated);
                stream.SendNext(drawer.Ready);
                stream.SendNext(drawer.Completed);
                stream.SendNext(drawer.ActiveSlot);
                stream.SendNext(drawer.ActiveDrawer);
                stream.SendNext(drawer.Recipes);
                stream.SendNext(drawer.RecipeKeys);
                stream.SendNext(drawer.Handoff.HomesAssigned);
                stream.SendNext(drawer.Handoff.Seats);
                stream.SendNext(drawer.Handoff.Homes);
                stream.SendNext(drawer.Flights);
                stream.SendNext(drawer.Ledger);
            }
        }
        else
        {
            var snapshot = new LiftSnapshot((float)stream.ReceiveNext(), (float)stream.ReceiveNext(),
                (int)stream.ReceiveNext(), (int)stream.ReceiveNext(), (string)stream.ReceiveNext(),
                (int[])stream.ReceiveNext(), (float[])stream.ReceiveNext(), (bool)stream.ReceiveNext());
            if (info.Sender is not { IsMasterClient: true })
                return;
            lift.ApplySnapshot(snapshot);
            if (HasVariantTuning(lift.Kind) || lift.UsesConfirmation)
                lift.ApplyManualSnapshot(new ManualExtractSnapshot((bool)stream.ReceiveNext(), (int)stream.ReceiveNext(),
                    (float)stream.ReceiveNext(), (float)stream.ReceiveNext(), (float)stream.ReceiveNext(),
                    (Quaternion)stream.ReceiveNext(), (float)stream.ReceiveNext(),
                    lift.Kind == ExtractionKind.Balanced ? (int)stream.ReceiveNext() : 0));
            if (lift.Kind == ExtractionKind.ConveyorChutes)
                lift.ApplyDrawerSnapshot(new DrawerExtractSnapshot((int)stream.ReceiveNext(), (int)stream.ReceiveNext(),
                    (int)stream.ReceiveNext(), (int)stream.ReceiveNext(), (int)stream.ReceiveNext(),
                    (int[])stream.ReceiveNext(), (string[])stream.ReceiveNext(),
                    new DrawerHandoff((bool)stream.ReceiveNext(), (int[])stream.ReceiveNext(), (float[])stream.ReceiveNext()),
                    (int[])stream.ReceiveNext(), (int[])stream.ReceiveNext()));
        }
    }
}

internal readonly record struct LiftSnapshot(float Height, float Hatch, int Stage, int Actor, string Message, int[] Views, float[] Positions,
    bool ReturnedDeck = false);

internal readonly record struct ManualExtractSnapshot(bool Ready, int Dollars, float Target, float Lower, float Upper, Quaternion Tilt,
    float WeightMass, int BalancedDollars);

internal readonly record struct DrawerExtractSnapshot(int Seated, int Ready, int Completed, int ActiveSlot, int ActiveDrawer,
    int[] Recipes, string[] RecipeKeys, DrawerHandoff Handoff, int[] Flights, int[] Ledger);

