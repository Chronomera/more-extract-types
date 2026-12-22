using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal readonly record struct ValuableItem(PhysGrabObject Physical, ValuableObject Valuable, float Mass, int Dollars, float Condition);

internal static class ValuableData
{
    private static readonly AccessTools.FieldRef<ValuableObject, float> CurrentValue =
        AccessTools.FieldRefAccess<ValuableObject, float>("dollarValueCurrent");
    private static readonly AccessTools.FieldRef<ValuableObject, float> OriginalValue =
        AccessTools.FieldRefAccess<ValuableObject, float>("dollarValueOriginal");
    private static readonly AccessTools.FieldRef<ValuableObject, bool> ValueReady =
        AccessTools.FieldRefAccess<ValuableObject, bool>("dollarValueSet");
    private static readonly AccessTools.FieldRef<PhysGrabObject, bool> Dead =
        AccessTools.FieldRefAccess<PhysGrabObject, bool>("dead");
    private static readonly AccessTools.FieldRef<PhysGrabObjectImpactDetector, float> SafeAreaTimer =
        AccessTools.FieldRefAccess<PhysGrabObjectImpactDetector, float>("timerInSafeArea");
    private static readonly AccessTools.FieldRef<PhysGrabObjectImpactDetector, int> LightBreakLevel =
        AccessTools.FieldRefAccess<PhysGrabObjectImpactDetector, int>("breakLevelLight");
    private static readonly Action<PhysGrabObjectImpactDetector, float, Vector3, int, bool> Break =
        AccessTools.MethodDelegate<Action<PhysGrabObjectImpactDetector, float, Vector3, int, bool>>(
            AccessTools.DeclaredMethod(typeof(PhysGrabObjectImpactDetector), "Break"));

    internal static bool TryRead(PhysGrabObject physical, out ValuableItem item)
    {
        item = default;
        if (!physical || !physical.rb || Dead(physical) || !physical.TryGetComponent<ValuableObject>(out var valuable) || !ValueReady(valuable))
            return false;

        var value = CurrentValue(valuable);
        var original = OriginalValue(valuable);
        if (!float.IsFinite(value) || value < 0f || value > 100_000_000f)
            return false;
        var mass = float.IsFinite(physical.massOriginal) && physical.massOriginal > 0f ? physical.massOriginal : 0f;
        var condition = float.IsFinite(original) && original > 0f ? Mathf.Clamp01(value / original) : -1f;
        item = new(physical, valuable, mass, Mathf.FloorToInt(value), condition);
        return true;
    }

    internal static bool IsLiveDrawerCopy(PhysGrabObject physical, ValuableObject item) => physical && physical.rb &&
        !Dead(physical) && (!ValueReady(item) || CurrentValue(item) > 0f);

    internal static void ProtectRide(PhysGrabObject physical)
    {
        if (physical.TryGetComponent<PhysGrabObjectImpactDetector>(out var detector))
            SafeAreaTimer(detector) = Mathf.Max(SafeAreaTimer(detector), 0.08f);
    }

    internal static void ApplyCradleImpact(PhysGrabObject physical, float severity)
    {
        if (!TryRead(physical, out var item) || item.Condition <= 0.15f ||
            !physical.TryGetComponent<PhysGrabObjectImpactDetector>(out var detector))
            return;
        var original = OriginalValue(item.Valuable);
        // The native break path destroys valuables below 15% of original value.
        var damage = Mathf.Floor(Mathf.Min(original * 0.03f * severity, item.Dollars - original * 0.151f));
        if (damage <= 0f)
            return;

        // Suspend the cradle protection for this one impact, then restore it before physics resumes.
        var safety = SafeAreaTimer(detector);
        try
        {
            SafeAreaTimer(detector) = 0f;
            Break(detector, damage, physical.rb.worldCenterOfMass, LightBreakLevel(detector), false);
        }
        finally
        {
            if (detector)
                SafeAreaTimer(detector) = safety;
        }
    }
}

internal sealed class BonusSettlement
{
    private int next;
    private long dollars;
    private bool currencyPosted;
    private bool haulPosted;
    private bool loggedError;

    internal int Credit { get; private set; }
    internal long Dollars => dollars;
    internal int ConsumedCount => next;

    internal bool TryComplete(List<ValuableItem> items, float multiplier)
    {
        if (!PunManager.instance || !StatsManager.instance)
            return false;
        try
        {
            while (next < items.Count)
            {
                var item = items[next];
                if (item.Physical)
                {
                    item.Physical.DestroyPhysGrabObject();
                    dollars += item.Dollars;
                }
                next++;
            }

            // Stock chute settlement credits whole thousands of current dollar value.
            Credit = (int)Math.Min(int.MaxValue, Math.Floor(dollars * (double)multiplier / 1_000d));
            if (!currencyPosted)
            {
                if (Credit > 0)
                    SemiFunc.StatSetRunCurrency(AddCredit(SemiFunc.StatGetRunCurrency()));
                currencyPosted = true;
            }
            if (!haulPosted)
            {
                if (Credit > 0)
                    SemiFunc.StatSetRunTotalHaul(AddCredit(SemiFunc.StatGetRunTotalHaul()));
                haulPosted = true;
            }
            if (Credit > 0 && CurrencyUI.instance)
                CurrencyUI.instance.FetchCurrency();
            return true;
        }
        catch (Exception error)
        {
            if (!loggedError)
            {
                loggedError = true;
                Plugin.Log.LogError($"Bonus settlement will retry: {error}");
            }
            return false;
        }
    }

    private int AddCredit(int existing) => (int)Math.Min(int.MaxValue, (long)existing + Credit);
}
