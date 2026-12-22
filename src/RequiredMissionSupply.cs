using System.Collections;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace MoreExtractTypes;

internal static class RequiredMissionSupply
{
    private static readonly AccessTools.FieldRef<RoundDirector, int> InitialHaul =
        AccessTools.FieldRefAccess<RoundDirector, int>("haulGoalMax");
    private static readonly AccessTools.FieldRef<RoundDirector, List<PhysGrabObject>> Objects =
        AccessTools.FieldRefAccess<RoundDirector, List<PhysGrabObject>>("physGrabObjects");
    private static readonly AccessTools.FieldRef<RoundDirector, List<GameObject>> Points =
        AccessTools.FieldRefAccess<RoundDirector, List<GameObject>>("extractionPointList");
    private static readonly Func<ValuableDirector, PrefabRef, ValuableVolume, ValuableObject> Spawn =
        AccessTools.MethodDelegate<Func<ValuableDirector, PrefabRef, ValuableVolume, ValuableObject>>(
            AccessTools.DeclaredMethod(typeof(ValuableDirector), "SpawnValuable"));
    private static readonly string[] PrefabLists = ["tinyValuables", "smallValuables", "mediumValuables", "bigValuables"];
    private static readonly Vector3 StockSpace = new(3.8f, 3.1f, 3.8f);
    private static RoundDirector? scheduled;
    private static bool finished;

    internal static bool Replaced(ExtractionPoint point) => customPoints.Contains(point);
    private static readonly HashSet<ExtractionPoint> customPoints = new();
    internal static bool Reserved(PhysGrabObject item) => reservedCargo.Contains(item);
    private static readonly HashSet<PhysGrabObject> reservedCargo = new();
    internal static bool Reachable(PhysGrabObject item) => reachableCargo.Contains(item);
    private static readonly HashSet<PhysGrabObject> reachableCargo = new();
    internal static bool HasSurvey => finished && reachableCargo.Count > 0;
    internal static bool CanRoute(RoundDirector round) => scheduled == round && finished;

    internal static bool Ready(RoundDirector round, int share)
    {
        if (scheduled == round)
            return finished;
        scheduled = round;
        finished = false;
        customPoints.Clear();
        reservedCargo.Clear();
        reachableCargo.Clear();
        var chambers = Object.FindObjectsByType<CargoLift>(FindObjectsSortMode.InstanceID)
            .Where(lift => lift.gameObject.scene == round.gameObject.scene && lift.PlansAgainstMission).ToArray();
        round.StartCoroutine(RunSurvey(round, chambers, share));
        return false;
    }

    private static IEnumerator RunSurvey(RoundDirector round, CargoLift[] chambers, int share)
    {
        var survey = Plan(round, chambers, share);
        while (scheduled == round && round)
        {
            bool next;
            try
            {
                next = survey.MoveNext();
            }
            catch (Exception error)
            {
                Plugin.Log.LogWarning($"Required mission supply check stopped: {error}");
                next = false;
            }
            if (!next)
                break;
            yield return survey.Current;
        }
        if (scheduled == round)
            finished = true;
    }

    private static IEnumerator Plan(RoundDirector round, CargoLift[] chambers, int share)
    {
        var level = LevelGenerator.Instance!;
        var pointList = Points(round).Where(point => point && point.scene == round.gameObject.scene)
            .Select(point => point.GetComponent<ExtractionPoint>()).Where(point => point).ToArray();
        var networked = SemiFunc.IsMultiplayer();
        var binding = new Dictionary<int, CargoLift>();
        var pointViews = new int[pointList.Length];
        var quotas = Enumerable.Repeat(share, pointList.Length).ToArray();
        if (networked)
        {
            // Rivals publishes its own roster after the physical stock pads have bound to crews.
            var until = Time.time + 7f;
            do
            {
                for (var i = 0; i < pointList.Length; i++)
                {
                    pointViews[i] = RivalsBridge.RequiredRoomAssignment(pointList[i].transform.position);
                    quotas[i] = RivalsBridge.RequiredRoomQuota(pointViews[i]);
                }
                if (quotas.Any(quota => quota > 0))
                    break;
                yield return new WaitForSeconds(.15f);
            }
            while (Time.time < until && round);
            var seen = new HashSet<int>();
            var valid = Enumerable.Range(0, pointList.Length).Where(i => quotas[i] > 0 && seen.Add(pointViews[i])).ToArray();
            pointList = valid.Select(i => pointList[i]).ToArray();
            pointViews = valid.Select(i => pointViews[i]).ToArray();
            quotas = valid.Select(i => quotas[i]).ToArray();
        }
        foreach (var chamber in chambers)
        {
            var choices = Enumerable.Range(0, pointList.Length)
                .Where(i => networked ? quotas[i] > 0 && !binding.ContainsKey(i) : !binding.ContainsKey(i))
                .OrderBy(i => (pointList[i].transform.position - chamber.transform.position).sqrMagnitude)
                .Skip(networked ? 0 : Plugin.Settings.MinimumStandard);
            if (networked && chamber.Kind == ExtractionKind.Expiring)
            {
                var crewPoints = RivalsBridge.TramCrewActors().Select(actor => RivalsBridge.RequiredRoomPoint(actor, 0))
                    .Where(point => point.Length > 0).Select(point => point[0]).ToHashSet();
                foreach (var slot in choices.Where(i => crewPoints.Contains(pointViews[i])).ToArray())
                    binding[slot] = chamber;
            }
            else if (choices.DefaultIfEmpty(-1).First() is var index && index >= 0)
                binding[index] = chamber;
        }
        if (!level || !level.LevelParent || networked && binding.Count == 0 || pointList.Length == 0)
        {
            finished = true;
            yield break;
        }

        // Sample the entrance, and require a complete navigation path from it for supply we count.
        var start = level.LevelParent.GetComponentInChildren<StartRoom>();
        var avatar = SemiFunc.PlayerGetLocal();
        var origin = avatar ? avatar!.transform.position : start ? start!.transform.position : pointList[0].transform.position;
        var nav = new NavMeshPath();
        if (!NavMesh.SamplePosition(origin, out var spawn, 3f, NavMesh.AllAreas))
        {
            Plugin.Log.LogWarning("Required supply could not find a navigation start to verify loot reachability.");
            finished = true;
            yield break;
        }
        bool CanReach(Vector3 position) => NavMesh.SamplePosition(position, out var floor, 2.2f, NavMesh.AllAreas) &&
            Mathf.Abs(floor.position.y - position.y) < 2.0f &&
            NavMesh.CalculatePath(spawn.position, floor.position, NavMesh.AllAreas, nav) && nav.status == NavMeshPathStatus.PathComplete;

        var goals = new RequiredLoadAllocation.Goal[pointList.Length];
        for (var i = 0; i < pointList.Length; i++)
        {
            var quota = quotas[i];
            var stock = new ExtractionPlan(ExtractionKind.StandardQuota, quota, quota, float.PositiveInfinity, 0f, 1f);
            if (!binding.TryGetValue(i, out var chamber))
            {
                goals[i] = new(stock, Math.Max(0, quota), StockSpace, false, CarriesSurplus: !networked);
                continue;
            }
            var plan = chamber.MissionPlan;
            var canForward = plan.Kind is ExtractionKind.Weighted or ExtractionKind.Quantity or ExtractionKind.WeightPrecision;
            goals[i] = new(plan, plan.Kind == ExtractionKind.ConveyorChutes ? 0 : quota,
                chamber.MissionCargoSpace - new Vector3(.12f, 0f, .12f), true, CarriesSurplus: !networked && canForward);
        }
        var target = goals.Sum(goal => (long)goal.Quota);
        var baseline = Math.Max(0, InitialHaul(round!) - quotas.Sum());
        // Reserve a portion of the native mission's slack as a concrete loss test, bounded for unusually rich maps.
        var allowance = Math.Min(baseline / 3, target / 8);
        var issued = new HashSet<ValuableVolume>();
        for (var attempt = 0; attempt <= 12 && round && scheduled == round; attempt++)
        {
            var loot = Objects(round).Where(item => item && item.gameObject.activeInHierarchy &&
                    item.gameObject.scene == round.gameObject.scene).Distinct()
                .Where(item => item.rb && CanReach(item.rb.position))
                .Select(item => ValuableData.TryRead(item, out var read) ? Measure(read) : default)
                .Where(item => item.Item.Dollars > 0 && item.Size.sqrMagnitude > 0f).ToArray();
            reachableCargo.Clear();
            foreach (var item in loot)
                reachableCargo.Add(item.Item.Physical);
            if (binding.Count == 0)
            {
                finished = true;
                yield break;
            }
            if (TryWithMargin(goals, loot, allowance, out var found, out var removed))
            {
                foreach (var (slot, chamber) in binding)
                {
                    chamber.ApplyMissionPlan(found[slot].Plan, networked ? null : pointList[slot]);
                    customPoints.Add(pointList[slot]);
                    foreach (var item in found[slot].Items)
                        reservedCargo.Add(item.Item.Physical);
                }
                Plugin.Log.LogInfo($"Required supply: {loot.Length} reachable valuables, {goals.Length} disjoint shipments, " +
                    $"baseline stock slack ${baseline:N0}, verified loss ${removed:N0}, {issued.Count} supplemental stock spawns.");
                if (Plugin.Settings.Debug)
                    for (var i = 0; i < found.Length; i++)
                    {
                        var shipment = found[i];
                        Plugin.Log.LogDebug($"{shipment.Plan.Kind}: {shipment.Items.Count} packed items, " +
                            $"{shipment.Items.Sum(item => item.Item.Mass):0.##} mass, ${shipment.Items.Sum(item => (long)item.Item.Dollars):N0} for " +
                            $"${goals[i].Quota:N0} quota, target {shipment.Plan.Target:0.##}, prior bags ${shipment.CashUsed:N0}.");
                    }
                finished = true;
                yield break;
            }
            if (attempt == 12 || !SupplyOne(level, issued, CanReach, goals, loot, attempt))
                break;
            yield return new WaitForSeconds(.35f);
        }
        Plugin.Log.LogWarning("Required supply could not verify a disjoint allocation with the native loss margin. Existing required rooms and quota counts remain active.");
        finished = true;
    }

    internal static bool TryWithMargin(RequiredLoadAllocation.Goal[] goals, RequiredLoadAllocation.Loot[] loot, long allowance,
        out RequiredLoadAllocation.Shipment[] found, out long removed)
    {
        removed = 0;
        var reserve = new HashSet<RequiredLoadAllocation.Loot>();
        foreach (var item in loot.OrderByDescending(item => item.Item.Dollars))
        {
            if (removed >= allowance || item.Item.Dollars > allowance * 1.25)
                continue;
            reserve.Add(item);
            removed += item.Item.Dollars;
        }
        if (removed < allowance * .70)
        {
            found = [];
            return false;
        }
        var afterLoss = loot.Where(item => !reserve.Contains(item)).ToArray();
        if (!RequiredLoadAllocation.TryAllocate(goals, afterLoss, false, out found) &&
            !RequiredLoadAllocation.TryAllocate(goals, afterLoss, true, out found))
            return false;
        var shipments = found;
        var calibrated = goals.Select((goal, index) => goal with { Plan = shipments[index].Plan }).ToArray();
        // One fragile specialist item should not be the only way to satisfy the non-dollar rules.
        foreach (var index in Enumerable.Range(0, goals.Length).Where(i => goals[i].CanCalibrate))
        {
            var items = found[index].Items;
            var vulnerable = goals[index].Plan.Kind is ExtractionKind.Weighted or ExtractionKind.WeightPrecision
                ? items.OrderByDescending(item => item.Item.Mass).First()
                : items.OrderByDescending(item => item.Item.Dollars).First();
            if (!RequiredLoadAllocation.TryAllocate(calibrated, loot.Where(item => item != vulnerable).ToArray(), false, out _))
                return false;
        }
        return true;
    }

    internal static RequiredLoadAllocation.Loot Measure(ValuableItem item)
    {
        var physical = item.Physical;
        var body = physical.rb;
        var size = new Bounds();
        var any = false;
        foreach (var shape in physical.GetComponentsInChildren<Collider>())
        {
            if (!shape.enabled || shape.isTrigger || shape.attachedRigidbody != body)
                continue;
            var bounds = shape.bounds;
            var center = body.transform.InverseTransformPoint(bounds.center);
            var local = new Bounds(center, bounds.size);
            if (shape is BoxCollider box)
            {
                var at = body.transform.InverseTransformPoint(box.transform.TransformPoint(box.center));
                var x = body.transform.InverseTransformDirection(box.transform.TransformVector(Vector3.right * box.size.x));
                var y = body.transform.InverseTransformDirection(box.transform.TransformVector(Vector3.up * box.size.y));
                var z = body.transform.InverseTransformDirection(box.transform.TransformVector(Vector3.forward * box.size.z));
                local = new Bounds(at, Abs(x) + Abs(y) + Abs(z));
            }
            if (!any)
                size = local;
            else
                size.Encapsulate(local);
            any = true;
        }
        return new(item, any ? size.size + new Vector3(.04f, .01f, .04f) : Vector3.zero, LiftRoom.CanFitDrawer(physical));
    }

    private static Vector3 Abs(Vector3 value) => new(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));

    private static bool SupplyOne(LevelGenerator level, HashSet<ValuableVolume> issued, Func<Vector3, bool> reachable,
        RequiredLoadAllocation.Goal[] goals, RequiredLoadAllocation.Loot[] loot, int attempt)
    {
        var director = ValuableDirector.instance;
        if (!director)
            return false;
        var scarceDrawer = goals.Any(goal => goal.Plan.Kind == ExtractionKind.ConveyorChutes) &&
            loot.Count(item => item.FitsDrawer) < 2;
        var volumes = level.LevelParent.GetComponentsInChildren<ValuableVolume>().Where(volume =>
            !issued.Contains(volume) && reachable(volume.transform.position) &&
            volume.OverlapBoxCheck(SemiFunc.LayerMaskGetPhysGrabObject()).Length == 0).ToArray();
        var order = scarceDrawer ? new[] { 0, 1, 2, 3 } : attempt % 3 == 1 ? new[] { 2, 1, 0, 3 } : new[] { 1, 2, 0, 3 };
        foreach (var type in order)
        {
            var pool = AccessTools.Field(typeof(ValuableDirector), PrefabLists[type]).GetValue(director) as List<PrefabRef>;
            var volume = volumes.FirstOrDefault(candidate => (int)candidate.VolumeType == type && candidate.GetComponentInParent<Module>());
            if (!volume || pool is not { Count: > 0 })
                continue;
            var asset = pool[attempt % pool.Count];
            if (!Spawn(director, asset, volume!))
                continue;
            issued.Add(volume!);
            return true;
        }
        return false;
    }
}
