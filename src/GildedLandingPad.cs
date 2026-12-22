using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed class GildedLandingPad : MonoBehaviour
{
    private readonly Dictionary<Rigidbody, float> touchdown = new();
    private static readonly AccessTools.FieldRef<PhysGrabObjectImpactDetector, bool> Indestructible =
        AccessTools.FieldRefAccess<PhysGrabObjectImpactDetector, bool>("isIndestructible");
    private static readonly AccessTools.FieldRef<PhysGrabObjectImpactDetector, bool> IsValuable =
        AccessTools.FieldRefAccess<PhysGrabObjectImpactDetector, bool>("isValuable");
    private static readonly AccessTools.FieldRef<PhysGrabObjectImpactDetector, float> LightImpact =
        AccessTools.FieldRefAccess<PhysGrabObjectImpactDetector, float>("impactLightCooldown");
    private static readonly AccessTools.FieldRef<PhysGrabObjectImpactDetector, float> MediumImpact =
        AccessTools.FieldRefAccess<PhysGrabObjectImpactDetector, float>("impactMediumCooldown");
    private static readonly AccessTools.FieldRef<PhysGrabObjectImpactDetector, float> HeavyImpact =
        AccessTools.FieldRefAccess<PhysGrabObjectImpactDetector, float>("impactHeavyCooldown");

    internal static void Install(Harmony patches)
    {
        patches.Patch(AccessTools.DeclaredMethod(typeof(PhysGrabObjectImpactDetector), "OnCollisionStay"),
            prefix: new HarmonyMethod(typeof(GildedLandingPad), nameof(CushionLanding)),
            finalizer: new HarmonyMethod(typeof(GildedLandingPad), nameof(RestoreImpactState)));
    }

    private void OnCollisionEnter(Collision collision)
    {
        var body = collision.rigidbody;
        if (!body || Mathf.Abs(Vector3.Dot(collision.relativeVelocity, transform.up)) < 1f)
            return;
        var top = GetComponent<Collider>().bounds.max.y;
        for (var i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).point.y < top - 0.07f)
                continue;
            if (touchdown.Count > 32)
                foreach (var item in touchdown.Where(pair => !pair.Key || pair.Value < Time.fixedTime).Select(pair => pair.Key).ToArray())
                    touchdown.Remove(item);
            touchdown[body] = Time.fixedTime + Time.fixedDeltaTime * 3f;
            return;
        }
    }

    private void OnCollisionExit(Collision collision)
    {
        if (collision.rigidbody)
            touchdown.Remove(collision.rigidbody);
    }

    private static void CushionLanding(PhysGrabObjectImpactDetector __instance, Collision __0, out ImpactState? __state)
    {
        __state = null;
        var surface = __0.collider;
        if (!surface || !surface.TryGetComponent<GildedLandingPad>(out var pad) || !IsValuable(__instance) ||
            !__instance.TryGetComponent<Rigidbody>(out var body) || !pad.touchdown.TryGetValue(body, out var until) ||
            Time.fixedTime > until)
            return;

        for (var i = 0; i < __0.contactCount; i++)
        {
            if (Vector3.Dot(__0.GetContact(i).normal, surface.transform.up) <= 0.5f)
                continue;

            // The native impact still runs. Only this contact can suppress its loss of value.
            __state = new ImpactState(Indestructible(__instance), LightImpact(__instance), MediumImpact(__instance), HeavyImpact(__instance));
            Indestructible(__instance) = true;
            return;
        }
    }

    private static void RestoreImpactState(PhysGrabObjectImpactDetector __instance, ImpactState? __state)
    {
        if (__state is not { } previous || !__instance)
            return;
        Indestructible(__instance) = previous.Indestructible;
        LightImpact(__instance) = previous.Light;
        MediumImpact(__instance) = previous.Medium;
        HeavyImpact(__instance) = previous.Heavy;
    }

    private readonly record struct ImpactState(bool Indestructible, float Light, float Medium, float Heavy);
}
