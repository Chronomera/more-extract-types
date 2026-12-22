using UnityEngine;

namespace MoreExtractTypes;

internal static class RequiredLoadAllocation
{
    internal readonly record struct Loot(ValuableItem Item, Vector3 Size, bool FitsDrawer);
    internal readonly record struct Goal(ExtractionPlan Plan, int Quota, Vector3 Space, bool CanCalibrate,
        bool CarriesSurplus = false);
    internal readonly record struct Shipment(ExtractionPlan Plan, List<Loot> Items, int CashUsed = 0);

    internal static bool TryAllocate(IReadOnlyList<Goal> goals, IReadOnlyList<Loot> loot, bool calibrate,
        out Shipment[] shipments)
    {
        // Scarce shapes and condition-sensitive stock go first. Each strategy starts with a fresh physical roster.
        var order = Enumerable.Range(0, goals.Count).OrderBy(i => goals[i].Plan.Kind switch
        {
            ExtractionKind.ConveyorChutes => 0,
            ExtractionKind.Gilded => 1,
            ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision => 2,
            ExtractionKind.Weighted or ExtractionKind.Quantity or ExtractionKind.Balanced => 3,
            ExtractionKind.Expiring => 4,
            _ => 5
        }).ThenByDescending(i => goals[i].Quota).ToArray();
        shipments = new Shipment[goals.Count];
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var remaining = new List<Loot>(loot);
            var failed = false;
            var quotasLeft = goals.Sum(goal => (long)goal.Quota);
            var cash = new List<int>();
            foreach (var index in order)
            {
                var goal = goals[index];
                quotasLeft -= goal.Quota;
                var paidByBag = 0;
                var bagSlots = 0;
                if (goal.Plan.Kind == ExtractionKind.StandardQuota && goal.CarriesSurplus)
                {
                    // Real native bags are indivisible. Use whole bags and carry only the real returned excess.
                    var usable = cash.OrderByDescending(amount => amount).ToArray();
                    foreach (var amount in usable)
                    {
                        if (paidByBag >= goal.Quota || (bagSlots + 1) * 1.15f > goal.Space.x)
                            break;
                        cash.Remove(amount);
                        paidByBag += amount;
                        bagSlots++;
                    }
                }
                var effective = goal with
                {
                    Quota = Math.Max(0, goal.Quota - paidByBag),
                    Space = goal.Space - new Vector3(bagSlots * 1.15f, 0f, 0f)
                };
                var budget = goal.CarriesSurplus ? int.MaxValue :
                    remaining.Sum(item => (long)item.Item.Dollars) + cash.Sum(amount => (long)amount) - quotasLeft;
                Shipment shipment;
                if (paidByBag >= goal.Quota && paidByBag > 0)
                    shipment = new Shipment(goal.Plan, [], paidByBag);
                else if (!TryPack(effective, remaining, budget, attempt, calibrate && goal.CanCalibrate, out shipment))
                {
                    failed = true;
                    break;
                }
                shipments[index] = shipment with { CashUsed = paidByBag };
                var used = shipment.Items.ToHashSet();
                remaining.RemoveAll(used.Contains);
                if (goal.CarriesSurplus)
                {
                    // The stock point has already credited its quota. Only the excess can travel to another point.
                    var surplus = (long)paidByBag + shipment.Items.Sum(item => (long)item.Item.Dollars) - goal.Quota;
                    if (surplus > 0 && quotasLeft > 0)
                        cash.Add((int)Math.Min(surplus, int.MaxValue));
                }
            }
            if (!failed)
                return true;
        }
        return false;
    }

    private static bool TryPack(Goal goal, List<Loot> pool, long budget, int attempt, bool calibrate, out Shipment shipment)
    {
        shipment = default;
        var plan = goal.Plan;
        var kind = plan.Kind;
        var drawers = kind == ExtractionKind.ConveyorChutes;
        var precision = kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision;
        var suitable = pool.Where(loot => loot.Item.Condition >= plan.MinimumCondition &&
            (!drawers || loot.FitsDrawer) && Fits(loot.Size, goal.Space)).ToArray();
        if (suitable.Length == 0 || budget < goal.Quota)
            return false;
        if (drawers)
        {
            // Only the first drawer is a requirement. Leave high value pieces for native dollar quotas.
            var smallest = suitable.OrderBy(loot => loot.Item.Dollars).First();
            if (smallest.Item.Dollars > budget)
                return false;
            shipment = new Shipment(plan, [smallest]);
            return true;
        }

        double Rank(Loot loot, int strategy)
        {
            var item = loot.Item;
            var area = Math.Max(0.04f, loot.Size.x * loot.Size.z);
            return strategy switch
            {
                0 when kind is ExtractionKind.Weighted or ExtractionKind.WeightPrecision => -item.Mass / area,
                0 when kind == ExtractionKind.Quantity => area,
                0 => -item.Dollars / area,
                1 => Math.Abs(item.Dollars - goal.Quota),
                2 => item.Dollars,
                3 => -item.Dollars,
                4 => -item.Mass,
                5 => -area,
                6 => area,
                7 => item.Mass,
                8 => Math.Abs(plan.Target - plan.Measure(new LoadSummary(1, item.Mass, item.Dollars))),
                9 => (loot.FitsDrawer ? 1 : 0) * 100_000 - item.Dollars / area,
                10 => unchecked(item.Physical.GetInstanceID() * 486187739),
                _ => unchecked(item.Physical.GetInstanceID() * -2080647169)
            };
        }

        var sorted = suitable.OrderBy(loot => Rank(loot, attempt)).ToArray();
        // Try the empty tray and several alternate seed pieces before accepting a greedy packing.
        for (var seed = -1; seed < Math.Min(sorted.Length, 9); seed++)
        {
            var items = new List<Loot>();
            var free = new List<Rect> { new(0f, 0f, goal.Space.x, goal.Space.z) };
            var dollars = 0;
            var mass = 0f;
            for (var step = seed < 0 ? 0 : -1; step < sorted.Length; step++)
            {
                if (step >= 0 && step == seed)
                    continue;
                var item = sorted[step < 0 ? seed : step];
                var nextValue = (long)dollars + item.Item.Dollars;
                var nextMass = mass + item.Item.Mass;
                if (nextValue > Math.Min(budget, int.MaxValue) ||
                    kind == ExtractionKind.Balanced && nextMass > 23.5f ||
                    precision && !calibrate && plan.Measure(new LoadSummary(items.Count + 1, nextMass, (int)nextValue)) > plan.Maximum ||
                    !Pack(free, item.Size))
                    continue;
                items.Add(item);
                dollars = (int)nextValue;
                mass = nextMass;
                if (dollars < goal.Quota)
                    continue;
                var load = new LoadSummary(items.Count, mass, dollars);
                if (kind == ExtractionKind.StandardQuota && plan.Minimum > goal.Quota || plan.Ready(load))
                {
                    shipment = new Shipment(plan, items);
                    return true;
                }
                if (!calibrate)
                    continue;
                var metric = plan.Measure(load);
                if (metric <= 0f || kind == ExtractionKind.Weighted && metric < 1f ||
                    kind == ExtractionKind.Quantity && metric < Plugin.Settings.MinimumQuantity)
                    continue;
                var adjusted = precision ? Plugin.Settings.WithPrecisionTarget(plan, metric) :
                    plan with { Target = metric, Minimum = metric };
                if (adjusted.Ready(load))
                {
                    shipment = new Shipment(adjusted, items);
                    return true;
                }
            }
        }
        return false;
    }

    internal static bool Fits(Vector3 item, Vector3 space) => item.y <= space.y &&
        ((item.x <= space.x && item.z <= space.z) || (item.z <= space.x && item.x <= space.z));

    private static bool Pack(List<Rect> free, Vector3 size)
    {
        for (var index = 0; index < free.Count; index++)
        {
            var area = free[index];
            var width = size.x;
            var depth = size.z;
            if (width > area.width || depth > area.height)
                (width, depth) = (depth, width);
            if (width > area.width || depth > area.height)
                continue;
            free.RemoveAt(index);
            free.Add(new Rect(area.x + width, area.y, area.width - width, depth));
            free.Add(new Rect(area.x, area.y + depth, area.width, area.height - depth));
            return true;
        }
        return false;
    }
}
