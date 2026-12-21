using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed class BaggagePassengerEjection : MonoBehaviour
{
    internal readonly record struct Carriage(Transform Frame, Vector3 CabinSize, float HalfWidth);

    private const float FlightBeforeDamage = 0.20f;
    private const float FlightBeforeFatalFallback = 0.95f;
    private const int ImpactDamage = 10_000;
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Spawned = AccessTools.FieldRefAccess<PlayerAvatar, bool>("spawned");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Disabled = AccessTools.FieldRefAccess<PlayerAvatar, bool>("isDisabled");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Dead = AccessTools.FieldRefAccess<PlayerAvatar, bool>("deadSet");
    private static readonly AccessTools.FieldRef<PlayerAvatar, PlayerTumble> Tumble = AccessTools.FieldRefAccess<PlayerAvatar, PlayerTumble>("tumble");
    private static readonly AccessTools.FieldRef<PlayerTumble, bool> Tumbling = AccessTools.FieldRefAccess<PlayerTumble, bool>("isTumbling");
    private static readonly AccessTools.FieldRef<PlayerTumble, PhysGrabObject> TumblePhysical =
        AccessTools.FieldRefAccess<PlayerTumble, PhysGrabObject>("physGrabObject");
    private static readonly Action<PlayerTumble, float> HoldTumble = AccessTools.MethodDelegate<Action<PlayerTumble, float>>(
        AccessTools.DeclaredMethod(typeof(PlayerTumble), "OverrideTumbleHold"));
    private static readonly AccessTools.FieldRef<PlayerAvatar, PlayerDeathHead> AvatarHead =
        AccessTools.FieldRefAccess<PlayerAvatar, PlayerDeathHead>("playerDeathHead");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, bool> Triggered = AccessTools.FieldRefAccess<PlayerDeathHead, bool>("triggered");
    private static readonly AccessTools.FieldRef<PlayerDeathHead, float> HeadSpawnTimer =
        AccessTools.FieldRefAccess<PlayerDeathHead, float>("triggeredTimer");

    private readonly List<Rider> riders = new();
    private readonly List<LoadedHead> heads = new();
    private readonly List<ThrownRider> flights = new();
    private readonly List<HeadRecovery> recoveries = new();
    private bool boarded;

    internal void Begin(Carriage[] carriages)
    {
        if (boarded || !HasAuthority || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated || carriages.Length == 0)
            return;
        boarded = true;

        foreach (var head in FindObjectsByType<PlayerDeathHead>(FindObjectsSortMode.InstanceID))
        {
            if (!head || head.gameObject.scene != gameObject.scene || !ReadyHead(head, out var physical) ||
                FindCarriage(carriages, physical.rb.worldCenterOfMass) is not { } carriage)
                continue;
            heads.Add(new(head, Capture(carriage, physical, physical.rb.position), heads.Count));
        }

        var local = SemiFunc.PlayerGetLocal();
        foreach (var avatar in FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.InstanceID))
        {
            if (!avatar || avatar.gameObject.scene != gameObject.scene || !Spawned(avatar) || Disabled(avatar) || Dead(avatar) ||
                Tumble(avatar) is not { } tumble || !tumble || TumblePhysical(tumble) is not { } physical || !physical || !physical.rb)
                continue;
            var alreadyTumbling = Tumbling(tumble);
            var position = alreadyTumbling ? physical.rb.worldCenterOfMass : StandingPosition(avatar, local);
            if (FindCarriage(carriages, position) is not { } carriage)
                continue;
            // Use the native host-simulated body so the camera and remote peers follow the rider during transport.
            if (!alreadyTumbling)
                tumble.TumbleSet(true, false, false);
            var bodyPosition = alreadyTumbling ? physical.rb.position : position + transform.up * 0.30f;
            riders.Add(new(avatar, tumble, Capture(carriage, physical, bodyPosition), riders.Count + heads.Count));
        }
    }

    internal void Advance(float displacement, float exitPlane)
    {
        if (!boarded || !HasAuthority)
            return;

        for (var i = heads.Count - 1; i >= 0; i--)
        {
            var head = heads[i];
            if (!head.Head || !Triggered(head.Head) || !Valid(head.Hold))
            {
                Restore(head.Hold);
                heads.RemoveAt(i);
            }
            else if (ReachedExit(head.Hold.Car, displacement, exitPlane))
            {
                Throw(head.Hold, Apron(head.Hold.Car, exitPlane, head.Slot), living: false);
                heads.RemoveAt(i);
            }
            else
                Pin(head.Hold);
        }

        for (var i = riders.Count - 1; i >= 0; i--)
        {
            var rider = riders[i];
            if (!rider.Avatar || !rider.Tumble || !Valid(rider.Hold))
            {
                Restore(rider.Hold);
                riders.RemoveAt(i);
                continue;
            }
            var landing = Apron(rider.Hold.Car, exitPlane, rider.Slot);
            if (Dead(rider.Avatar) || Disabled(rider.Avatar))
            {
                Restore(rider.Hold);
                WaitForHead(rider.Avatar, landing);
                riders.RemoveAt(i);
                continue;
            }
            if (!Tumbling(rider.Tumble))
                rider.Tumble.TumbleSet(true, false, false);
            if (ReachedExit(rider.Hold.Car, displacement, exitPlane))
            {
                HoldTumble(rider.Tumble, 1.3f);
                rider.Tumble.DisableCustomGravity(FlightBeforeFatalFallback);
                rider.Tumble.OverrideDisableLookAtCamera(FlightBeforeFatalFallback);
                Throw(rider.Hold, landing, living: true);
                flights.Add(new(rider.Avatar, rider.Tumble, landing, Time.time, false));
                riders.RemoveAt(i);
            }
            else
            {
                HoldTumble(rider.Tumble, 0.2f);
                rider.Tumble.DisableCustomGravity(0.12f);
                Pin(rider.Hold);
            }
        }
    }

    private void FixedUpdate()
    {
        if (!boarded)
            return;
        if (!HasAuthority)
        {
            Clear();
            return;
        }
        for (var i = flights.Count - 1; i >= 0; i--)
        {
            var flight = flights[i];
            if (!flight.Avatar)
            {
                flights.RemoveAt(i);
                continue;
            }
            var elapsed = Time.time - flight.Start;
            if (!Dead(flight.Avatar) && !Disabled(flight.Avatar))
            {
                if (elapsed < FlightBeforeFatalFallback)
                {
                    if (!flight.Armed && elapsed >= FlightBeforeDamage && flight.Tumble)
                    {
                        flight.Tumble.ImpactHurtSet(1f, ImpactDamage);
                        flights[i] = flight with { Armed = true };
                    }
                    continue;
                }
                // A soft landing or a missed remote impact can avoid stock impact damage.
                flight.Avatar.PlayerDeath(-1);
            }
            WaitForHead(flight.Avatar, flight.Apron);
            flights.RemoveAt(i);
        }

        for (var i = recoveries.Count - 1; i >= 0; i--)
        {
            var recovery = recoveries[i];
            if (!recovery.Avatar || !Dead(recovery.Avatar) || Time.time > recovery.Until)
            {
                recoveries.RemoveAt(i);
                continue;
            }
            if (AvatarHead(recovery.Avatar) is not { } head || !head || !ReadyHead(head, out var physical))
                continue;
            var local = transform.InverseTransformPoint(physical.rb.worldCenterOfMass);
            if (Mathf.Abs(local.x) > 6.65f || local.z is < -6.15f or > 0.55f || local.y is < -0.2f or > 4.7f)
            {
                physical.Teleport(transform.TransformPoint(recovery.Apron + Vector3.up * 0.72f), physical.rb.rotation);
                if (!physical.rb.isKinematic)
                    physical.rb.linearVelocity = -transform.forward * 2.4f;
            }
            recoveries.RemoveAt(i);
        }
    }

    private void WaitForHead(PlayerAvatar avatar, Vector3 apron) => recoveries.Add(new(avatar, apron, Time.time + 4f));

    private void Throw(CarriedBody hold, Vector3 apron, bool living)
    {
        Restore(hold);
        var height = living ? 1.35f : 0.72f;
        hold.Physical.Teleport(transform.TransformPoint(apron + Vector3.up * height), hold.Body.rotation);
        hold.Physical.OverrideGrabForceZero();
        if (hold.Body.isKinematic)
            return;
        hold.Body.linearVelocity = living
            ? -transform.right * 4.7f - transform.forward * 4.9f + transform.up * 2.7f
            : -transform.right * 2.8f - transform.forward * 3.6f + transform.up * 1.4f;
        hold.Body.angularVelocity = living ? transform.right * 7f + transform.forward * 5f : transform.right * 4f;
        hold.Body.WakeUp();
    }

    private static CarriedBody Capture(Carriage carriage, PhysGrabObject physical, Vector3 position)
    {
        var body = physical.rb;
        var local = carriage.Frame.InverseTransformPoint(position);
        local.y = Mathf.Clamp(local.y, 0.36f, carriage.CabinSize.y - 0.4f);
        var hold = new CarriedBody(carriage, physical, body, local, body.rotation, body.detectCollisions);
        if (physical.playerGrabbing.Count > 0)
        {
            var view = physical.GetComponent<PhotonView>();
            var viewId = view && view.ViewID > 0 ? view.ViewID : -1;
            if (viewId > 0 || !SemiFunc.IsMultiplayer())
                foreach (var holder in physical.playerGrabbing.ToArray())
                    if (holder)
                        holder.OverrideGrabRelease(viewId, 0.25f);
        }
        Pin(hold);
        return hold;
    }

    private static void Pin(CarriedBody hold)
    {
        hold.Physical.OverrideGrabDisable(0.15f);
        hold.Body.detectCollisions = false;
        if (!hold.Body.isKinematic)
        {
            hold.Body.linearVelocity = Vector3.zero;
            hold.Body.angularVelocity = Vector3.zero;
        }
        hold.Body.position = hold.Car.Frame.TransformPoint(hold.Local);
        hold.Body.rotation = hold.Rotation;
    }

    private static void Restore(CarriedBody hold)
    {
        if (hold.Body)
            hold.Body.detectCollisions = hold.DetectCollisions;
    }

    private static bool Valid(CarriedBody hold) => hold.Body && hold.Physical && hold.Car.Frame;
    private static bool HasAuthority => !SemiFunc.IsMultiplayer() ||
        PhotonNetwork.IsMasterClient && RivalsBridge.InMission && RivalsBridge.OwnsAuthority;

    private static bool ReadyHead(PlayerDeathHead head, out PhysGrabObject physical) =>
        head.TryGetComponent(out physical) && physical && physical.rb && Triggered(head) && HeadSpawnTimer(head) <= 0f;

    private static Vector3 StandingPosition(PlayerAvatar avatar, PlayerAvatar local) =>
        avatar == local && PlayerController.instance && PlayerController.instance.rb
            ? PlayerController.instance.rb.position : avatar.transform.position;

    private static Carriage? FindCarriage(Carriage[] carriages, Vector3 position)
    {
        foreach (var carriage in carriages)
        {
            var point = carriage.Frame.InverseTransformPoint(position);
            var size = carriage.CabinSize;
            if (point.y >= -0.15f && point.y <= size.y && Mathf.Abs(point.x) <= size.x * 0.5f &&
                Mathf.Abs(point.z) <= size.z * 0.5f)
                return carriage;
        }
        return null;
    }

    private static bool ReachedExit(Carriage carriage, float displacement, float exitPlane) =>
        carriage.Frame.localPosition.x + displacement + carriage.HalfWidth >= exitPlane;

    private static Vector3 Apron(Carriage carriage, float exitPlane, int slot)
    {
        // Start on the room side of both the trailing end and the front door wall at the exact crossing.
        var x = exitPlane - 2f * carriage.HalfWidth - 0.55f - slot % 3 * 0.68f;
        var z = LiftRoom.DeckZ - 2.75f - slot / 3 % 3 * 0.64f;
        return new Vector3(x, 0f, z);
    }

    private void OnDisable() => Clear();

    private void Clear()
    {
        boarded = false;
        foreach (var rider in riders)
            Restore(rider.Hold);
        foreach (var head in heads)
            Restore(head.Hold);
        riders.Clear();
        heads.Clear();
        flights.Clear();
        recoveries.Clear();
    }

    private readonly record struct CarriedBody(Carriage Car, PhysGrabObject Physical, Rigidbody Body, Vector3 Local,
        Quaternion Rotation, bool DetectCollisions);
    private readonly record struct Rider(PlayerAvatar Avatar, PlayerTumble Tumble, CarriedBody Hold, int Slot);
    private readonly record struct LoadedHead(PlayerDeathHead Head, CarriedBody Hold, int Slot);
    private readonly record struct ThrownRider(PlayerAvatar Avatar, PlayerTumble Tumble, Vector3 Apron, float Start, bool Armed);
    private readonly record struct HeadRecovery(PlayerAvatar Avatar, Vector3 Apron, float Until);
}
