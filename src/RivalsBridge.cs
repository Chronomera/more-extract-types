using System.Reflection;
using System.Globalization;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace MoreExtractTypes;

internal static class RivalsBridge
{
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

    private static T? Bind<T>(string name) where T : Delegate =>
        Api?.GetMethod(name, BindingFlags.Public | BindingFlags.Static)?.CreateDelegate(typeof(T)) as T;
}

internal sealed class RivalsLiftNetwork : MonoBehaviour, IPunInstantiateMagicCallback, IPunObservable
{
    private const string PrefabPrefix = "WeightedExtract/Room/";
    private const string TramPrefix = "WeightedExtract/Tram/";
    private const string SupportsLift = "weightedExtractProtocol";
    private const string SupportsTram = "expiringTramProtocol";
    private const int Protocol = 1;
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
        if (PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { [SupportsLift] = Protocol, [SupportsTram] = RivalsBridge.TramAvailable ? 1 : 0 }))
            advertisedRoom = room;
    }

    internal static bool CanPlace => RivalsBridge.Available && RivalsBridge.InMission && PhotonNetwork.IsMasterClient &&
        PhotonNetwork.CurrentRoom is { IsOpen: false, IsVisible: false } room &&
        room.Players.Values.All(player => !player.IsInactive && player.CustomProperties[SupportsLift] is int protocol && protocol == Protocol);

    internal static bool CanPlaceTram => CanPlace && RivalsBridge.TramAvailable &&
        PhotonNetwork.CurrentRoom.Players.Values.All(player => player.CustomProperties[SupportsTram] is 1);

    internal static GameObject Spawn(TileLook look, ExtractionKind kind, Vector3 center, Quaternion rotation, float requirement,
        Vector3 parentPosition, int side, int column, int row) =>
        PhotonNetwork.InstantiateRoomObject((kind == ExtractionKind.Expiring ? TramPrefix : PrefabPrefix) + (int)look.Region, center, rotation, 0,
            [requirement, parentPosition, side, column, row]);

    internal static bool CreatePrefab(string __0, Vector3 __1, Quaternion __2, ref GameObject __result)
    {
        var tram = __0.StartsWith(TramPrefix, StringComparison.Ordinal);
        if (!tram && !__0.StartsWith(PrefabPrefix, StringComparison.Ordinal))
            return true;
        if (!RivalsBridge.Available || !RivalsBridge.InMission || (tram && !RivalsBridge.TramAvailable) ||
            !int.TryParse(__0.Substring(tram ? TramPrefix.Length : PrefabPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var region) ||
            !TileLook.TryGet((Region)region, out var look))
            return false;

        __result = Placement.CreateNetworkRoom(LevelGenerator.Instance, look, __1, __2, tram);
        return false;
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        view = GetComponent<PhotonView>();
        lift = GetComponent<CargoLift>();
        if (!view.IsRoomView || view.InstantiationData is not [float requirement, Vector3 parent, int side, int column, int row] ||
            side is < 0 or > 3 || !float.IsFinite(requirement) || requirement < 1 || requirement > (lift.IsTram ? 124_000f : 100f))
            return;
        if (lift.IsTram)
            lift.SetNetworkTram(requirement);
        else
            lift.SetNetworkThreshold(requirement);
        Placement.SetGridPosition(GetComponent<Module>(), column, row);
        if (!PhotonNetwork.IsMasterClient && Placement.OpenRemoteEntrance(gameObject.scene, parent, side) is { } module)
            GetComponent<LiftRoom>().MatchConnection(module.transform);
        view.ObservedComponents = [this];
        view.Synchronization = ViewSynchronization.UnreliableOnChange;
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
        }
        else
        {
            var snapshot = new LiftSnapshot((float)stream.ReceiveNext(), (float)stream.ReceiveNext(),
                (int)stream.ReceiveNext(), (int)stream.ReceiveNext(), (string)stream.ReceiveNext(),
                (int[])stream.ReceiveNext(), (float[])stream.ReceiveNext());
            if (info.Sender is { IsMasterClient: true })
                lift.ApplySnapshot(snapshot);
        }
    }
}

internal readonly record struct LiftSnapshot(float Height, float Hatch, int Stage, int Actor, string Message, int[] Views, float[] Positions);

