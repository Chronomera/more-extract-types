using BepInEx.Configuration;
using UnityEngine;

namespace MoreExtractTypes;

internal readonly record struct BalanceSettings(float MaximumTiltAngle, float Sensitivity,
    float ResponseSpeed, float Damping, float RequiredValueMultiplier, bool IncludeNonValuableWeight)
{
    internal static BalanceSettings Bind(ConfigFile config) => new(
        PlatformConfig.Number(config, "Balanced", "MaximumTiltAngle", 18f, 4f, 22f,
            "Maximum total platform tilt, in degrees, including diagonal tilt."),
        PlatformConfig.Number(config, "Balanced", "TiltSensitivity", 43f, 4f, 60f,
            "Target degrees of tilt at a full-width offset under a heavy load, before clamping."),
        PlatformConfig.Number(config, "Balanced", "TiltResponseSpeed", 3.4f, 0.5f, 8f,
            "Rate at which the platform responds to changes in weight distribution."),
        PlatformConfig.Number(config, "Balanced", "TiltDamping", 1.1f, 0.5f, 3f,
            "Amount of smoothing applied to platform movement."),
        PlatformConfig.Number(config, "Balanced", "RequiredValueMultiplier", 0.9f, 0.1f, 5f,
            "Multiplier applied to the base dollar target for Balanced."),
        config.Bind("Balanced", "IncludeNonValuableWeight", true, "Let movable props and equipment affect balance without adding payout.").Value);
}

internal static class PlatformConfig
{
    internal static float Number(ConfigFile config, string section, string key, float defaultValue, float min, float max,
        string description)
    {
        var value = config.Bind(section, key, defaultValue,
            new ConfigDescription(description, new AcceptableValueRange<float>(min, max))).Value;
        return float.IsFinite(value) ? Mathf.Clamp(value, min, max) : defaultValue;
    }
}

internal sealed class PlatformBalance : MonoBehaviour
{
    private const float SupportGap = 0.2f;
    private const float MinimumWeightedMass = 0.001f;
    private readonly HashSet<Collider> contacts = new();
    private readonly HashSet<Rigidbody> supported = new();
    private readonly Dictionary<Rigidbody, Candidate> candidates = new();
    private readonly List<Candidate> ordered = new();
    private Collider[] volumeHits = new Collider[48];
    private RaycastHit[] supportHits = new RaycastHit[16];
    private Rigidbody deck = null!;
    private BoxCollider surface = null!;
    private PhysicsMaterial material = null!;
    private BalanceSettings settings;
    private Quaternion restRotation;
    private Vector3 restPosition;
    private Vector3 size;
    private Vector2 tilt;
    private Vector2 angularSpeed;
    internal float SupportedMass { get; private set; }

    internal void Initialize(BoxCollider collider, Vector3 loadSize, BalanceSettings options)
    {
        surface = collider;
        size = loadSize;
        settings = options;
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;
        deck = gameObject.AddComponent<Rigidbody>();
        deck.isKinematic = true;
        deck.useGravity = false;
        material = new PhysicsMaterial("Balance deck")
        {
            staticFriction = 0.12f,
            dynamicFriction = 0.09f,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };
        surface.sharedMaterial = material;
    }

    internal void Tick(float delta)
    {
        // CargoLift only samples the deck on the solo instance or the Rivals authority.
        if (!surface.enabled)
            return;

        MeasureLoad(out var mass, out var moment);
        var loaded = mass >= MinimumWeightedMass;
        var offset = loaded ? moment / mass : Vector2.zero;
        var loadStrength = mass / (mass + 2f);
        var target = Vector2.ClampMagnitude(offset * (settings.Sensitivity * loadStrength), settings.MaximumTiltAngle);
        tilt = Vector2.SmoothDamp(tilt, target, ref angularSpeed,
            settings.Damping / settings.ResponseSpeed, settings.MaximumTiltAngle * settings.ResponseSpeed, delta);
        tilt = Vector2.ClampMagnitude(tilt, settings.MaximumTiltAngle);
        var angle = tilt.magnitude;
        var rotation = angle > 0.001f ? Quaternion.AngleAxis(angle, new Vector3(tilt.y, 0f, -tilt.x)) : Quaternion.identity;
        deck.MoveRotation(transform.parent.rotation * restRotation * rotation);
    }

    internal void MoveHeight(float height) => deck.MovePosition(transform.parent.TransformPoint(restPosition + Vector3.up * height));

    internal bool Supports(Rigidbody body) => supported.Contains(body);

    internal void JoltCargo(float impactSpeed)
    {
        var severity = Mathf.InverseLerp(1.25f, 5.35f, impactSpeed);
        if (severity <= 0f)
            return;
        var up = transform.parent.up;
        foreach (var body in supported)
        {
            if (!body || body.isKinematic || !body.TryGetComponent<PhysGrabObject>(out var physical) ||
                physical.grabbed || physical.grabbedLocal || physical.GetComponent<PlayerDeathHead>())
                continue;

            var offset = Vector3.ProjectOnPlane(body.worldCenterOfMass - transform.position, up);
            var fallingSpeed = Mathf.Min(0f, Vector3.Dot(body.linearVelocity, up));
            body.AddForce(up * (severity * 2.4f - fallingSpeed) + offset.normalized * (severity * 0.85f),
                ForceMode.VelocityChange);
            ValuableData.ApplyCradleImpact(physical, severity);
        }
    }

    private void MeasureLoad(out float mass, out Vector2 moment)
    {
        var center = transform.TransformPoint(Vector3.up * (size.y / 2f - 0.07f));
        var half = size * 0.5f + new Vector3(0.14f, 0.12f, 0.14f);
        var count = Physics.OverlapBoxNonAlloc(center, half, volumeHits, transform.rotation, Physics.AllLayers,
            QueryTriggerInteraction.Ignore);
        while (count == volumeHits.Length && count < 768)
        {
            volumeHits = new Collider[volumeHits.Length * 2];
            count = Physics.OverlapBoxNonAlloc(center, half, volumeHits, transform.rotation, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
        }

        var up = transform.up;
        var playerBody = PlayerController.instance ? PlayerController.instance.rb : null;
        candidates.Clear();
        ordered.Clear();
        supported.Clear();
        contacts.RemoveWhere(collider => !collider || !collider.enabled);

        // Track support even for equipment whose weight has been disabled. A box can hold another object up.
        for (var i = 0; i < count; i++)
        {
            var collider = volumeHits[i];
            if (!collider || collider == surface || collider.transform.IsChildOf(transform.parent))
                continue;
            var body = collider.attachedRigidbody;
            if (!body || body == deck || body.isKinematic)
                continue;

            var bounds = collider.bounds;
            var extentAlongUp = Mathf.Abs(up.x) * bounds.extents.x + Mathf.Abs(up.y) * bounds.extents.y +
                Mathf.Abs(up.z) * bounds.extents.z;
            var bottom = Vector3.Dot(up, bounds.center - transform.position) - extentAlongUp;
            if (candidates.TryGetValue(body, out var existing))
                candidates[body] = existing with { Bottom = Mathf.Min(bottom, existing.Bottom), Direct = existing.Direct || contacts.Contains(collider) };
            else
                candidates.Add(body, new Candidate(body, bottom, contacts.Contains(collider), transform.InverseTransformPoint(body.worldCenterOfMass).y));
        }
        ordered.AddRange(candidates.Values);
        ordered.Sort(static (left, right) => left.Height.CompareTo(right.Height));
        foreach (var candidate in ordered)
            if (candidate.Direct)
                supported.Add(candidate.Body);

        mass = 0f;
        moment = Vector2.zero;
        SupportedMass = 0f;
        foreach (var candidate in ordered)
        {
            if (!supported.Contains(candidate.Body) && !RestingOverSupport(candidate, up))
                continue;
            supported.Add(candidate.Body);

            var bodyMass = candidate.Body.mass;
            if (!float.IsFinite(bodyMass) || bodyMass < MinimumWeightedMass)
                continue;
            SupportedMass += bodyMass;
            var physical = candidate.Body.GetComponentInParent<PhysGrabObject>();
            if (!Counts(candidate.Body, playerBody, physical))
                continue;

            // Measure the center of mass in the untilted room frame so measuring the tilt cannot amplify it.
            var restCenter = transform.parent.InverseTransformPoint(candidate.Body.worldCenterOfMass) - restPosition;
            var localOffset = new Vector2(restCenter.x / (size.x * 0.5f), restCenter.z / (size.z * 0.5f));
            moment += Vector2.ClampMagnitude(localOffset, 1.5f) * bodyMass;
            mass += bodyMass;
        }

    }

    internal void ApplyRotation(Quaternion rotation) => deck.MoveRotation(transform.parent.rotation * rotation);

    private bool Counts(Rigidbody body, Rigidbody? playerBody, PhysGrabObject? physical)
    {
        if (body == playerBody || body.GetComponentInParent<PlayerAvatarCollision>())
            return true;
        if (physical && (physical.grabbed || physical.grabbedLocal))
            return false;
        return settings.IncludeNonValuableWeight || (physical && physical.GetComponent<ValuableObject>());
    }

    private bool RestingOverSupport(Candidate candidate, Vector3 up)
    {
        if (Mathf.Abs(Vector3.Dot(candidate.Body.linearVelocity - deck.GetPointVelocity(candidate.Body.worldCenterOfMass), up)) > 0.6f)
            return false;
        var origin = candidate.Body.worldCenterOfMass + up * 0.02f;
        var count = Physics.RaycastNonAlloc(origin, -up, supportHits, size.y + SupportGap, Physics.AllLayers,
            QueryTriggerInteraction.Ignore);
        while (count == supportHits.Length && count < 128)
        {
            supportHits = new RaycastHit[supportHits.Length * 2];
            count = Physics.RaycastNonAlloc(origin, -up, supportHits, size.y + SupportGap, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
        }
        if (count == supportHits.Length)
            return false;

        RaycastHit nearest = default;
        var distance = float.PositiveInfinity;
        for (var i = 0; i < count; i++)
        {
            var hit = supportHits[i];
            if (!hit.collider || hit.rigidbody == candidate.Body || hit.distance >= distance)
                continue;
            nearest = hit;
            distance = hit.distance;
        }
        if (!nearest.collider || candidate.Bottom - Vector3.Dot(up, nearest.point - transform.position) > SupportGap)
            return false;
        return nearest.collider == surface || (nearest.rigidbody && supported.Contains(nearest.rigidbody));
    }

    private void OnCollisionEnter(Collision collision) => contacts.Add(collision.collider);
    private void OnCollisionStay(Collision collision) => contacts.Add(collision.collider);
    private void OnCollisionExit(Collision collision) => contacts.Remove(collision.collider);

    private void OnDestroy()
    {
        if (material)
            Destroy(material);
    }

    private readonly record struct Candidate(Rigidbody Body, float Bottom, bool Direct, float Height);
}
