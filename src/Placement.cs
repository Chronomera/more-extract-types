using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MoreExtractTypes;

internal static class Placement
{
    private static readonly System.Reflection.FieldInfo SpawnTarget = AccessTools.Field(typeof(LevelGenerator), "ModulesSpawnedTarget");
    private static readonly System.Reflection.FieldInfo GridField = AccessTools.Field(typeof(LevelGenerator), "LevelGrid");
    private static readonly Type TileType = AccessTools.Inner(typeof(LevelGenerator), "Tile");
    private static readonly System.Reflection.FieldInfo Active = AccessTools.Field(TileType, "active");
    private static readonly System.Reflection.FieldInfo Kind = AccessTools.Field(TileType, "type");
    private static readonly System.Reflection.FieldInfo TileModule = AccessTools.Field(TileType, "module");
    private static readonly System.Reflection.FieldInfo GridX = AccessTools.Field(typeof(Module), "GridX");
    private static readonly System.Reflection.FieldInfo GridY = AccessTools.Field(typeof(Module), "GridY");
    private static readonly System.Reflection.FieldInfo PropConnected = AccessTools.Field(typeof(ModulePropSwitch), "Connected");
    private static readonly System.Reflection.FieldInfo[] ModuleConnections =
        new[] { "ConnectingTop", "ConnectingRight", "ConnectingBottom", "ConnectingLeft" }
        .Select(name => AccessTools.Field(typeof(Module), name)).ToArray();

    internal static void BeforeConnections(LevelGenerator __instance)
    {
        ExtractionKind? testKind = null;
        try
        {
            if (SoloExtractionTest.Attempted(__instance))
                return;
            if (InspectionMode.Begin(__instance))
            {
                if (__instance.Level.ConnectObject != null)
                    TryPlace(__instance, InspectionMode.Look(__instance.Level), inspection: true);
                return;
            }

            if (SoloExtractionTest.TryTake(__instance, out var requested))
            {
                testKind = requested;
                var generator = __instance;
                string? problem = null;
                if (generator.Level.ConnectObject == null || !generator.LevelParent)
                    problem = "this mission has no native room connection.";
                else if (generator.LevelParent.GetComponentInChildren<LiftRoom>(true))
                    problem = "this mission already contains a bonus extraction.";
                else if (!TryPlace(generator, InspectionMode.Look(generator.Level), inspection: false, forced: requested))
                    problem = "this mission has no compatible native room slot.";
                SoloExtractionTest.Report(generator, requested, problem);
                return;
            }

            if ((!Plugin.Settings.AllowsBonus && !Plugin.Settings.AllowsStandard) || (SemiFunc.IsMultiplayer() && !RivalsLiftNetwork.CanPlace) ||
                !__instance.Level || !SemiFunc.RunIsLevel(__instance.Level) ||
                !TileLook.TrySelect(__instance.Level, Plugin.GlobalDefault.Value, out var look) ||
                (SemiFunc.IsMultiplayer() && !RivalsLiftNetwork.SupportsMap(look.Region)) ||
                __instance.LevelParent.GetComponentInChildren<LiftRoom>(true) ||
                __instance.Level.ConnectObject == null)
                return;
            if (Plugin.Settings.AllowsStandard && (!SemiFunc.IsMultiplayer() || RivalsLiftNetwork.RequiredSettlement))
            {
                var required = Plugin.Settings.Choose(new ExtractionSelection(), bonus: false, MissionClock.Level,
                    new System.Random(Guid.NewGuid().GetHashCode()),
                    kind => !SemiFunc.IsMultiplayer() || kind == ExtractionKind.StandardQuota || RivalsLiftNetwork.Supports(kind) &&
                        (kind != ExtractionKind.ConveyorChutes || RivalsLiftNetwork.RequiredDrawers));
                if ((required is ExtractionKind.Expiring or ExtractionKind.Gilded or ExtractionKind.ConveyorChutes or
                    ExtractionKind.Balanced or ExtractionKind.Weighted or ExtractionKind.Quantity or
                    ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision) &&
                    TryPlace(__instance, look, inspection: false, forced: required, required: true))
                    return;
            }
            if (Plugin.Settings.AllowsBonus)
                TryPlace(__instance, look, inspection: false);
        }
        catch (Exception error)
        {
            if (testKind is { } failed)
                SoloExtractionTest.Report(__instance, failed, "native room placement failed. See LogOutput.log.");
            Plugin.Log.LogError($"Bonus tile skipped: {error}");
        }
    }

    private static bool TryPlace(LevelGenerator generator, TileLook look, bool inspection, ExtractionKind? forced = null, bool required = false)
    {
        if (GridField.GetValue(generator) is not object[,] tiles)
            return false;
        var width = LevelGenerator.TileSize * LevelGenerator.ModuleWidth;
        if (Mathf.Abs(width - LiftRoom.RoomWidth) > 0.01f)
            return false;

        var candidates = new List<Slot>();
        var layoutHash = 17;
        for (var x = 0; x < tiles.GetLength(0); x++)
        for (var y = 0; y < tiles.GetLength(1); y++)
        {
            var tile = tiles[x, y];
            if (Occupied(tile))
            {
                layoutHash = unchecked(layoutHash * 31 + x * 127 + y);
                continue;
            }

            var neighbor = LiftRules.OnlyNeighbor(x, y, tiles, Occupied);
            if (tile is null || neighbor < 0)
                continue;
            var (dx, dy) = LiftRules.Directions[neighbor];
            var neighborTile = tiles[x + dx, y + dy];
            if (Kind.GetValue(neighborTile) is not Module.Type.Normal || TileModule.GetValue(neighborTile) is not Module parent || !parent ||
                parent.type != Module.Type.Normal || parent.GetComponent<StartRoom>())
                continue;

            var center = new Vector3((x - generator.LevelWidth / 2) * width, 0f, (y + 0.5f) * width);
            candidates.Add(new Slot(tile, x, y, parent, neighbor, center, new Vector3(-dx, 0f, -dy)));
        }

        // Choosing the bonus room does not draw from Unity's RNG for stock generation.
        var random = new System.Random(layoutHash);
        if (inspection)
        {
            var placedAny = false;
            foreach (var kind in InspectionMode.Kinds)
                if (InspectionMode.Needs(kind) && TryCandidates(generator, look, tiles, candidates, random, kind, inspection: true))
                    placedAny = true;
            return placedAny;
        }
        var networked = SemiFunc.IsMultiplayer();
        if (forced is null && random.Next(100) >= Plugin.Appearance.Value)
            return false;

        var selected = forced ?? Plugin.Settings.Choose(Plugin.Selection, bonus: true, MissionClock.Level, random,
            kind => !networked || RivalsLiftNetwork.Supports(kind));
        if (selected == ExtractionKind.StandardQuota)
            return false;

        Plugin.Log.LogDebug($"Placement: {candidates.Count} candidates on {tiles.GetLength(0)}x{tiles.GetLength(1)} grid.");
        var installed = false;
        try
        {
            installed = TryCandidates(generator, look, tiles, candidates, random, selected, inspection: false, required);
            if (!installed && forced is null)
                Plugin.Log.LogInfo($"No clear bonus room slot for {look.Name}.");
            return installed;
        }
        finally
        {
            if (!installed && forced is null)
                Plugin.Selection.Cancel(selected);
        }
    }

    private static bool TryCandidates(LevelGenerator generator, TileLook look, object[,] tiles, List<Slot> candidates,
        System.Random random, ExtractionKind kind, bool inspection, bool required = false)
    {
        while (candidates.Count > 0)
        {
            var index = random.Next(candidates.Count);
            var slot = candidates[index];
            candidates.RemoveAt(index);
            if ((!inspection || LiftRules.OnlyNeighbor(slot.X, slot.Y, tiles, Occupied) == slot.Neighbor) &&
                Install(generator, slot, look, random, kind, inspection, required))
                return true;
        }
        return false;
    }

    private static bool Occupied(object? tile) => tile is not null && Active.GetValue(tile) is true;

    private static bool Install(LevelGenerator generator, Slot slot, TileLook look, System.Random random,
        ExtractionKind kind, bool inspection, bool required)
    {
        var rotation = Quaternion.LookRotation(slot.Inward);
        var entry = slot.Center - slot.Inward * (LiftRoom.RoomWidth * 0.5f);
        var parentSide = (slot.Neighbor + 2) % 4;
        var switches = EntranceSwitches(slot.Parent, parentSide);
        var networked = SemiFunc.IsMultiplayer();
        var oldKind = Kind.GetValue(slot.Tile);
        GameObject? room = null;
        var installed = false;

        try
        {
            foreach (var state in switches)
                state.Apply(open: true);
            Physics.SyncTransforms();

            var bottom = kind == ExtractionKind.Balanced ? LiftRoom.BalancedPitFloorY - 0.28f : 0.10f;
            const float roomTop = 5.28f;
            var intrusions = Physics.OverlapBox(slot.Center + Vector3.up * ((roomTop + bottom) * 0.5f),
                new Vector3(7.18f, (roomTop - bottom) * 0.5f, 7.18f),
                rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (intrusions.Length == 0 && LiftRoom.ShaftTop(kind) > roomTop)
            {
                var footprint = LiftRoom.ShaftFootprint(kind);
                var pocket = LiftRoom.ShaftFrontPocket(kind);
                var top = LiftRoom.ShaftTop(kind) + 0.12f;
                var center = slot.Center + slot.Inward * (LiftRoom.DeckZ - pocket * 0.5f) + Vector3.up * ((top + roomTop) * 0.5f);
                intrusions = Physics.OverlapBox(center, new Vector3((footprint.x + 0.71f) * 0.5f,
                    (top - roomTop) * 0.5f, (footprint.y + pocket + 0.60f) * 0.5f),
                    rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            }
            var nativeRegion = LiftRules.SelectRegion(generator.Level.name, generator.Level.NarrativeName, Region.None);
            if (intrusions.Length > 0 || !Walkable(entry, slot.Inward, rotation, nativeRegion))
            {
                Plugin.Log.LogDebug($"Slot ({slot.X},{slot.Y}) {slot.Parent.name}: {(intrusions.Length > 0 ? string.Join(", ", intrusions.Take(4).Select(c => c.name + " " + c.bounds)) : "approach rejected")}");
                return false;
            }

            if (networked)
            {
                var plan = MakeBonusPlan(kind, random, inspection: false, out var profile);
                room = RivalsLiftNetwork.Spawn(look, plan, slot.Center, rotation,
                    slot.Parent.transform.position, parentSide, slot.X, slot.Y, required);
                if (room)
                    room.GetComponent<CargoLift>().SetRequirementProfile(profile, plan);
            }
            else
            {
                room = CreateSoloRoom(generator.LevelParent.transform, look, slot.Center, rotation, kind,
                    random, inspection, connectToMap: true);
                if (required)
                    room.GetComponent<CargoLift>().SetRequiredRoom();
            }
            if (!room)
                return false;
            room.GetComponent<LiftRoom>().MatchConnection(slot.Parent.transform);
            var module = room.GetComponent<Module>();
            SetGridPosition(module, slot.X, slot.Y);
            if (!networked)
                room.SetActive(true);
            module.ModuleConnectionSet(slot.Neighbor == 0, slot.Neighbor == 2, slot.Neighbor == 1, slot.Neighbor == 3, false);
            Kind.SetValue(slot.Tile, Module.Type.DeadEnd);
            TileModule.SetValue(slot.Tile, module);
            ModuleConnections[parentSide].SetValue(slot.Parent, true);
            Active.SetValue(slot.Tile, true);
            if (networked)
                SpawnTarget.SetValue(generator, (int)SpawnTarget.GetValue(generator)! + 1);
            installed = true;
            if (inspection)
                InspectionMode.Record(kind, room, nativeDoorway: true);

            Plugin.Log.LogInfo($"{look.Name} reserved at ({slot.X}, {slot.Y}) via a native connection.");
            if (inspection || Plugin.Settings.Debug)
                Plugin.Log.LogInfo($"Assigned {kind} at ({slot.X}, {slot.Y}), connected to {slot.Parent.name} on side {parentSide}.");
            return true;
        }
        finally
        {
            if (!installed)
            {
                if (room)
                {
                    if (networked && room.GetComponent<PhotonView>().ViewID > 0)
                        PhotonNetwork.Destroy(room);
                    else
                    {
                        room.SetActive(false);
                        Object.Destroy(room);
                    }
                }
                Active.SetValue(slot.Tile, false);
                Kind.SetValue(slot.Tile, oldKind);
                TileModule.SetValue(slot.Tile, null);
                foreach (var state in switches)
                    state.Apply(open: false);
            }
        }
    }

    internal static GameObject CreateNetworkRoom(LevelGenerator generator, TileLook look, Vector3 center,
        Quaternion rotation, ExtractionKind kind, bool confirm, bool required) => CreateRoom(generator.LevelParent.transform, look, center, rotation,
            Plugin.Settings.MakePlan(kind, new RequirementProfile(MissionClock.Level, 0f, 0.5f, Bonus: true)) with
            { Deadline = float.PositiveInfinity }, networked: true, connectToMap: true, confirm, required);

    internal static GameObject CreateSoloRoom(Transform parent, TileLook look, Vector3 center, Quaternion rotation,
        ExtractionKind kind, System.Random random, bool inspection, bool connectToMap)
    {
        var plan = MakeBonusPlan(kind, random, inspection, out var profile);
        var confirm = ExtractionPlan.HasConfirmableGoal(kind) && Plugin.ConfirmButtonLoaded;
        var room = CreateRoom(parent, look, center, rotation, plan, networked: false, connectToMap, confirm);
        room.GetComponent<CargoLift>().SetRequirementProfile(profile, plan);
        return room;
    }

    private static ExtractionPlan MakeBonusPlan(ExtractionKind kind, System.Random random, bool inspection, out RequirementProfile profile)
    {
        if (kind == ExtractionKind.StandardQuota)
            throw new ArgumentOutOfRangeException(nameof(kind), "Standard Quota uses the native mandatory extractor.");
        StandardExtractions.TryGetQuotaShare(out var quota);
        profile = new RequirementProfile(MissionClock.Level, quota, (float)random.NextDouble(), Bonus: true);
        var plan = Plugin.Settings.MakePlan(kind, profile);
        return kind == ExtractionKind.Expiring
            ? plan with { Deadline = inspection ? float.PositiveInfinity : Plugin.Settings.Expiring.Deadline(profile.Level, profile.Roll) }
            : plan;
    }

    private static GameObject CreateRoom(Transform parent, TileLook look, Vector3 center,
        Quaternion rotation, ExtractionPlan plan, bool networked, bool connectToMap, bool confirm, bool required = false)
    {
        var room = new GameObject($"More Extract Types - {look.Name}");
        room.SetActive(false);
        try
        {
            room.transform.SetParent(parent, false);
            room.transform.SetPositionAndRotation(center, rotation);
            if (connectToMap)
            {
                room.AddComponent<PhotonView>().ObservedComponents = new List<Component>();
                room.AddComponent<Module>().type = Module.Type.DeadEnd;
            }
            var settings = Plugin.Settings;
            var manual = confirm || plan.Kind == ExtractionKind.ConveyorChutes;
            var design = LiftRoom.Build(room, look, plan.Kind, settings.Balanced, manual, connectToMap, networked);
            var lift = room.AddComponent<CargoLift>();
            lift.Configure(design, plan, manual);
            if (required)
                lift.SetRequiredRoom();
            if (networked)
                room.AddComponent<RivalsLiftNetwork>();
            return room;
        }
        catch
        {
            Object.Destroy(room);
            throw;
        }
    }

    internal static void SetGridPosition(Module module, int column, int row)
    {
        GridX.SetValue(module, column);
        GridY.SetValue(module, row);
    }

    internal static Module? OpenRemoteEntrance(Scene scene, Vector3 parentPosition, int side)
    {
        var parent = Object.FindObjectsByType<Module>(FindObjectsSortMode.None).FirstOrDefault(module =>
            module.gameObject.scene == scene && (module.transform.position - parentPosition).sqrMagnitude < 0.02f);
        if (!parent)
            return null;
        foreach (var state in EntranceSwitches(parent, side))
            state.Apply(open: true);
        ModuleConnections[side].SetValue(parent, true);
        return parent;
    }

    private static PropState[] EntranceSwitches(Module parent, int side) =>
        parent.GetComponentsInChildren<ModulePropSwitch>()
            .Where(prop => (int)prop.ConnectionSide == side && prop.ConnectedParent && prop.NotConnectedParent)
            .Select(prop => new PropState(prop, prop.ConnectedParent.activeSelf, prop.NotConnectedParent.activeSelf,
                PropConnected.GetValue(prop) is true)).ToArray();

    private static bool Walkable(Vector3 entry, Vector3 inward, Quaternion rotation, Region nativeRegion)
    {
        var approach = entry - inward * 1.15f;
        // The Manor has single-leaf doors with narrower native jambs.
        var manor = nativeRegion == Region.Manor;
        var halfWidth = manor ? 0.63f : 1.05f;
        var floorOffset = manor ? 0.48f : 0.8f;
        var overlaps = Physics.OverlapBox(approach + Vector3.up * 0.98f, new Vector3(halfWidth, 0.86f, 1.17f), rotation,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        if (overlaps.Length > 0)
        {
            Plugin.Log.LogDebug($"Approach obstacle at {approach}: {string.Join(" | ", overlaps.Take(3).Select(c => c.name + " " + c.bounds + " " + LayerMask.LayerToName(c.gameObject.layer)))}");
            return false;
        }
        var right = rotation * Vector3.right;
        foreach (var offset in new[] { -floorOffset, 0f, floorOffset })
        {
            var point = approach + right * offset + Vector3.up * 0.45f;
            if (!Physics.Raycast(point, Vector3.down, out var floor, 0.67f, Physics.AllLayers,
                    QueryTriggerInteraction.Ignore) || floor.normal.y < 0.7f)
            {
                Plugin.Log.LogDebug($"Missing approach floor at {point}: {string.Join(" | ", Physics.RaycastAll(point + Vector3.up * 2f, Vector3.down, 6f, Physics.AllLayers, QueryTriggerInteraction.Ignore).Take(3).Select(c => c.collider.name + " " + c.point + " " + c.normal))}");
                return false;
            }
        }
        return true;
    }

    private readonly record struct Slot(object Tile, int X, int Y, Module Parent, int Neighbor, Vector3 Center, Vector3 Inward);

    private readonly record struct PropState(ModulePropSwitch Prop, bool Open, bool Closed, bool Connected)
    {
        internal void Apply(bool open)
        {
            Prop.NotConnectedParent.SetActive(!open && Closed);
            Prop.ConnectedParent.SetActive(open || Open);
            PropConnected.SetValue(Prop, open || Connected);
        }
    }
}
