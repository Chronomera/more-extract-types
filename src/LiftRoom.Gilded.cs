using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const float GildedMouthHeight = Ceiling - 0.16f;
    private const float GildedReleaseHeight = 10f;
    internal const float GildedAscentSeconds = 8.2f;
    private const float GildedLooseAscent = 32.25f;
    // Aim for the middle of the stock 50 HP fall band on a clear drop to the deck.
    private const float GildedPlayerAscent = 19.2f;
    private const float GildedAirLead = 4.85f;
    private const float GildedRoomReach = 7.14f;
    private const float GildedTumbleReach = 9.65f;
    private const float GildedTakeoffStrength = 0.19f;
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> GildedPlayerSpawned =
        AccessTools.FieldRefAccess<PlayerAvatar, bool>("spawned");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> GildedPlayerDisabled =
        AccessTools.FieldRefAccess<PlayerAvatar, bool>("isDisabled");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> GildedPlayerDead =
        AccessTools.FieldRefAccess<PlayerAvatar, bool>("deadSet");
    private static readonly AccessTools.FieldRef<PlayerAvatar, PlayerTumble> GildedPlayerTumble =
        AccessTools.FieldRefAccess<PlayerAvatar, PlayerTumble>("tumble");
    private static readonly AccessTools.FieldRef<PlayerTumble, bool> GildedIsTumbling =
        AccessTools.FieldRefAccess<PlayerTumble, bool>("isTumbling");
    private static readonly AccessTools.FieldRef<PlayerTumble, Rigidbody> GildedTumbleBody =
        AccessTools.FieldRefAccess<PlayerTumble, Rigidbody>("rb");

    private readonly List<LineRenderer> gildedAirStreaks = new();
    private readonly HashSet<Rigidbody> gildedPlayerBodies = new();
    private readonly HashSet<Rigidbody> gildedPulledBodies = new();
    private readonly List<PhysGrabObject> gildedArrivals = new();
    private Collider[] gildedHits = new Collider[80];
    private Light? gildedThroatLight;
    private Light[] gildedShaftLights = [];
    private float gildedFlowTime;
    private float gildedAscentTime;

    internal float GildedIntakeStrength { get; private set; }
    internal IReadOnlyList<PhysGrabObject> GildedArrivals => gildedArrivals;

    private void BuildGildedIntake()
    {
        var shader = Shader.Find("Sprites/Default");
        var streakMaterial = shader ? new Material(shader) : Material(new Color32(185, 167, 128, 255), true);
        if (shader)
            materials.Add(streakMaterial);

        const int streakCount = 28;
        for (var i = 0; i < streakCount; i++)
        {
            var line = Node(machinery, "Airflow into bullion shaft", Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = streakMaterial;
            line.useWorldSpace = false;
            line.positionCount = 5;
            line.startWidth = 0.014f;
            line.endWidth = 0.051f;
            line.enabled = false;
            gildedAirStreaks.Add(line);
        }

        gildedThroatLight = Lamp(new(0f, Ceiling + 1.4f, DeckZ), new Color(1f, 0.84f, 0.53f), 9.2f, machinery);
        gildedThroatLight.intensity = 0f;
        gildedShaftLights =
        [
            Lamp(new(-2.8f, 15.1f, DeckZ + 0.58f), new Color(0.97f, 0.80f, 0.54f), 11.4f, machinery),
            Lamp(new(2.5f, 26.3f, DeckZ - 0.52f), new Color(0.88f, 0.75f, 0.58f), 12.1f, machinery)
        ];
        foreach (var lamp in gildedShaftLights)
            lamp.intensity = 0f;
    }

    internal void UpdateGildedIntake(float strength, float delta, bool authoritative)
    {
        gildedArrivals.Clear();
        if (!gildedThroatLight)
            return;

        var previousStrength = GildedIntakeStrength;
        GildedIntakeStrength = float.IsFinite(strength) ? Mathf.Clamp01(strength) : 0f;
        if (previousStrength <= 0.01f && GildedIntakeStrength <= 0.01f)
            return;
        gildedAscentTime = GildedIntakeStrength > 0.01f ? Mathf.Min(GildedAscentSeconds, gildedAscentTime + delta) : 0f;
        AnimateGildedFlow(delta);
        if (!authoritative || GildedIntakeStrength <= 0.01f || !LevelGenerator.Instance || !LevelGenerator.Instance.Generated)
            return;

        PullGildedPlayers();
        PullGildedLooseObjects();
    }

    internal Vector3 GildedCargoPosition(Vector3 origin, float height)
    {
        var progress = Mathf.Clamp01(height / Travel);
        var local = machinery.InverseTransformPoint(origin);
        var center = new Vector2(local.x, local.z - DeckZ);
        var twist = 0.23f * Mathf.Sin(progress * Mathf.PI);
        var movement = new Vector2(center.x * Mathf.Cos(twist) - center.y * Mathf.Sin(twist),
            center.x * Mathf.Sin(twist) + center.y * Mathf.Cos(twist));
        movement *= 1f - 0.76f * Mathf.SmoothStep(0f, 1f, progress);
        var rise = ShaftRise(Travel) * (0.40f * progress + 0.60f * Mathf.Pow(progress, 1.6f));
        return machinery.TransformPoint(new Vector3(movement.x, local.y + rise, DeckZ + movement.y));
    }

    private void PullGildedPlayers()
    {
        gildedPlayerBodies.Clear();
        var players = SemiFunc.PlayerGetList();
        if (players is null)
            return;
        foreach (var avatar in players)
        {
            if (!avatar || avatar.gameObject.scene != gameObject.scene || GildedPlayerTumble(avatar) is not { } tumble || !tumble)
                continue;
            var body = GildedTumbleBody(tumble);
            if (body)
                gildedPlayerBodies.Add(body);
            if (!CanPullGildedPlayer(avatar))
                continue;

            if (!GildedIsTumbling(tumble))
            {
                var at = machinery.InverseTransformPoint(avatar.transform.position);
                if (GildedIntakeStrength >= GildedTakeoffStrength && at.y is > -0.28f and < GildedMouthHeight &&
                    UnderGildedIntake(at))
                    tumble.TumbleSet(true, false, false);
                continue;
            }
            if (!body || body.isKinematic ||
                !TryGildedFlow(body.worldCenterOfMass, player: true, out var flow))
                continue;

            // As in the stock tumble FixedUpdate, only the master simulates this body in multiplayer.
            tumble.DisableCustomGravity(0.12f);
            ApplyGildedFlow(body, flow);
        }
    }

    private bool CanPullGildedPlayer(PlayerAvatar? avatar) => avatar && avatar!.gameObject.scene == gameObject.scene &&
        GildedPlayerSpawned(avatar) && !GildedPlayerDisabled(avatar) && !GildedPlayerDead(avatar);

    private void PullGildedLooseObjects()
    {
        var center = machinery.TransformPoint(new Vector3(0f, GildedLooseAscent * 0.5f, DeckZ));
        var half = new Vector3(LoadSize.x / 2f + 0.35f, GildedLooseAscent * 0.5f + 0.65f, LoadSize.z / 2f + 0.35f);
        var count = Physics.OverlapBoxNonAlloc(center, half, gildedHits, machinery.rotation, Physics.AllLayers,
            QueryTriggerInteraction.Ignore);
        while (count == gildedHits.Length && count < 640)
        {
            gildedHits = new Collider[gildedHits.Length * 2];
            count = Physics.OverlapBoxNonAlloc(center, half, gildedHits, machinery.rotation, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
        }

        gildedPulledBodies.Clear();
        var localController = PlayerController.instance;
        var playerBody = localController ? localController.rb : null;
        for (var i = 0; i < count; i++)
        {
            var shape = gildedHits[i];
            var body = shape ? shape.attachedRigidbody : null;
            if (!body || body.isKinematic || !gildedPulledBodies.Add(body) || body == playerBody ||
                gildedPlayerBodies.Contains(body) || body.transform.IsChildOf(transform) ||
                body.GetComponent<PhysGrabCart>() || body.GetComponent<InspectionTestBag>() ||
                body.GetComponentInParent<PlayerAvatar>() || body.GetComponentInParent<PlayerTumble>() ||
                !TryGildedFlow(body.worldCenterOfMass, player: false, out var flow))
                continue;
            // The intake sits at the same height the original deck shipment reaches.
            if (machinery.InverseTransformPoint(body.worldCenterOfMass).y >= GildedRise &&
                body.TryGetComponent<PhysGrabObject>(out var physical))
                gildedArrivals.Add(physical);
            ApplyGildedFlow(body, flow);
        }
    }

    private bool UnderGildedIntake(Vector3 local) => Mathf.Abs(local.x) <= LoadSize.x * 0.5f &&
        Mathf.Abs(local.z - DeckZ) <= LoadSize.z * 0.5f;

    private bool TryGildedFlow(Vector3 point, bool player, out Vector3 flow)
    {
        flow = default;
        var at = machinery.InverseTransformPoint(point);
        if (!float.IsFinite(at.sqrMagnitude) || Mathf.Abs(at.x) > GildedRoomReach || Mathf.Abs(at.z) > GildedRoomReach ||
            at.y is < -0.28f or > GildedLooseAscent + 0.65f)
            return false;
        var underneath = UnderGildedIntake(at);
        if (!underneath && !player)
            return false;

        var offset = new Vector3(at.x, 0f, at.z - DeckZ);
        var drop = Mathf.Max(0f, GildedMouthHeight - at.y);
        var distance = Mathf.Sqrt(offset.sqrMagnitude + drop * drop);
        var near = Mathf.Clamp01(1f - distance / GildedTumbleReach);
        if (near <= 0f)
            return false;

        // Keep loose cargo spread across the intake once clear of the rim. Converging on a single point
        // makes a packed load hit itself before the upper intake evaluates its actual condition.
        var inwardOffset = player ? offset : new Vector3(
            offset.x - Mathf.Clamp(offset.x, -LoadSize.x * 0.34f, LoadSize.x * 0.34f), 0f,
            offset.z - Mathf.Clamp(offset.z, -LoadSize.z * 0.34f, LoadSize.z * 0.34f));
        var inward = Vector3.ClampMagnitude(-inwardOffset * 2.65f, 10.5f * near);
        var upward = underneath ? 4.8f + 10.2f * near : 0.8f + 3.8f * near;
        // The air carries the body upward throughout the cycle and leaves the landing to native gravity.
        var target = player ? GildedPlayerAscent : GildedLooseAscent;
        var climb = (target - GildedAirLead) / GildedAscentSeconds;
        var front = GildedAirLead + climb * gildedAscentTime;
        var pace = Mathf.Max(0.12f, climb + (front - at.y) * 2.2f);
        upward = Mathf.Min(upward, pace);
        flow = (inward + Vector3.up * upward) * GildedIntakeStrength;
        return true;
    }

    private void ApplyGildedFlow(Rigidbody body, Vector3 flow)
    {
        var goal = machinery.TransformDirection(flow);
        var acceleration = (goal - body.linearVelocity) * 6.2f;
        if (body.useGravity)
            acceleration -= Physics.gravity * GildedIntakeStrength;
        body.AddForce(Vector3.ClampMagnitude(acceleration, 63f), ForceMode.Acceleration);
    }

    private void AnimateGildedFlow(float delta)
    {
        var strength = GildedIntakeStrength;
        var active = strength > 0.01f;
        gildedThroatLight!.intensity = 3.1f * strength;
        foreach (var lamp in gildedShaftLights)
            lamp.intensity = 1.8f * strength;
        SetSuctionAudio(strength);

        gildedFlowTime += delta * Mathf.Lerp(0.22f, 0.52f, strength);
        for (var i = 0; i < gildedAirStreaks.Count; i++)
        {
            var line = gildedAirStreaks[i];
            line.enabled = active;
            if (!active)
                continue;
            var phase = Mathf.Repeat(gildedFlowTime + i * 0.6180339f, 1f);
            var alpha = 0.27f * strength * Mathf.Sin(phase * Mathf.PI);
            line.startColor = new Color(1f, 0.85f, 0.63f, 0f);
            line.endColor = new Color(1f, 0.91f, 0.75f, alpha);
            var length = Mathf.Lerp(0.08f, 0.22f, phase);
            for (var sample = 0; sample < line.positionCount; sample++)
            {
                var step = Mathf.Clamp01(phase - length * (1f - sample / (line.positionCount - 1f)));
                line.SetPosition(sample, GildedStreakPoint(i, step));
            }
        }
    }

    private Vector3 GildedStreakPoint(int index, float progress)
    {
        var angle = index * 2.399963f + 0.91f * progress;
        var radius = (1.04f + 0.34f * (index % 5) / 4f) * (1f - 0.84f * Mathf.Pow(progress, 1.1f));
        var height = 0.16f + Mathf.Pow(progress, 1.45f) * (GildedLooseAscent - 0.25f);
        return new Vector3(Mathf.Cos(angle) * LoadSize.x * 0.5f * radius, height,
            DeckZ + Mathf.Sin(angle) * LoadSize.z * 0.5f * radius);
    }

}
