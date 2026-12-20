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
