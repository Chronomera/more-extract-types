using System.Collections;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoreExtractTypes;

internal static class InspectionMode
{
    internal const int TramCountdownSeconds = 10;
    internal static readonly ExtractionKind[] Kinds = [ExtractionKind.Balanced,
        ExtractionKind.Weighted, ExtractionKind.Quantity, ExtractionKind.ValuePrecision, ExtractionKind.WeightPrecision,
        ExtractionKind.Gilded, ExtractionKind.ConveyorChutes, ExtractionKind.Expiring];

    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Spawned = AccessTools.FieldRefAccess<PlayerAvatar, bool>("spawned");
    private static readonly AccessTools.FieldRef<PlayerAvatar, bool> Dead = AccessTools.FieldRefAccess<PlayerAvatar, bool>("deadSet");
    private static readonly AccessTools.FieldRef<PlayerAvatar, PlayerTumble> Tumble = AccessTools.FieldRefAccess<PlayerAvatar, PlayerTumble>("tumble");
    private static readonly AccessTools.FieldRef<PlayerTumble, bool> Tumbling = AccessTools.FieldRefAccess<PlayerTumble, bool>("isTumbling");
    private static readonly Dictionary<ExtractionKind, InspectionRoom> Rooms = new();
    private static LevelGenerator? activeLevel;
    private static bool armed;
    private static bool armRequired;
    internal static bool Required { get; private set; }
    private static bool built;
    private static int visit = -1;
    private static Pose? returnPose;
    private static string notice = "";
    private static float noticeUntil;

    internal static bool Active => activeLevel && activeLevel == LevelGenerator.Instance && !SemiFunc.IsMultiplayer();
    internal static bool Needs(ExtractionKind kind) => !Rooms.ContainsKey(kind);

    internal static void Install(Harmony patches)
    {
        patches.Patch(AccessTools.DeclaredMethod(typeof(LevelGenerator), "EnemySetup"),
            prefix: new HarmonyMethod(typeof(InspectionMode), nameof(EnemySetup)));
        patches.Patch(AccessTools.DeclaredMethod(typeof(LevelGenerator), "EnemySpawnObject"),
            prefix: new HarmonyMethod(typeof(InspectionMode), nameof(AllowEnemy)));
        patches.Patch(AccessTools.DeclaredMethod(typeof(EnemyParent), "Spawn"),
            prefix: new HarmonyMethod(typeof(InspectionMode), nameof(AllowEnemy)));
        patches.Patch(AccessTools.DeclaredMethod(typeof(LevelGenerator), "GenerateDoneApply"),
            postfix: new HarmonyMethod(typeof(InspectionMode), nameof(AfterGeneration)));
    }

    internal static bool Begin(LevelGenerator generator)
    {
        if (Active && activeLevel == generator)
            return true;
        if (!armed || SemiFunc.IsMultiplayer() || !generator.Level || !SemiFunc.RunIsLevel(generator.Level) || SemiFunc.RunIsTutorial())
            return false;

        ClearMission();
        activeLevel = generator;
        Required = armRequired;
        armed = false;
        Plugin.Log.LogInfo($"Preparing a solo extraction inspection on {generator.Level.NarrativeName}. Enemy spawning is disabled for this mission.");
        return true;
    }

    internal static TileLook Look(Level level)
    {
        var fallback = Plugin.GlobalDefault.Value;
        if (!TileLook.TrySelect(level, fallback, out var look))
            TileLook.TryGet(Region.Station, out look);
        return look;
    }

    internal static void Record(ExtractionKind kind, GameObject room, bool nativeDoorway)
    {
        Rooms.Add(kind, new InspectionRoom(room, nativeDoorway));
        var lift = room.GetComponent<CargoLift>();
        if (Required)
            lift.EnableRequiredInspection();
        room.GetComponent<LiftRoom>().BuildInspectionTests();
        var lamp = new GameObject("Doorway inspection light").AddComponent<Light>();
        lamp.transform.SetParent(room.transform, false);
        lamp.transform.localPosition = new Vector3(-0.7f, 2.7f, -6.8f);
        lamp.type = LightType.Point;
        lamp.range = 6f;
        lamp.intensity = 0.9f;
        lamp.shadows = LightShadows.None;
    }

    private static bool EnemySetup(ref IEnumerator __result)
    {
        if (!Active)
            return true;
        __result = EmptyEnemySetup();
        return false;
    }

    private static IEnumerator EmptyEnemySetup()
    {
        // Preserve the generator's normal bookkeeping while leaving the enemy roster empty.
        RunManager.instance.EnemiesSpawnedRemoveStart();
        RunManager.instance.EnemiesSpawnedRemoveEnd();
        yield break;
    }

    private static bool AllowEnemy() => !Active;

    private static void AfterGeneration(LevelGenerator __instance)
    {
        if (!Active || !__instance.Generated || built)
            return;
        try
        {
            BuildWing(__instance);
            Physics.SyncTransforms();
            foreach (var (kind, room) in Rooms)
            {
                room.Doorway = DoorwayAudit.Check(room.Root.transform, room.NativeDoorway);
                Plugin.Log.LogInfo($"Inspection doorway {Name(kind)} ({room.Route}): {room.Doorway.Description}");
            }
            built = Rooms.Count == Kinds.Length;
            Plugin.Log.LogInfo($"Inspection ready: {Rooms.Count}/{Kinds.Length} extraction rooms, {Rooms.Values.Count(room => room.NativeDoorway)} native doorways.");
        }
        catch (Exception error)
        {
            ShowNotice("Extraction inspection could not build every room. See LogOutput.log.");
            Plugin.Log.LogError(error);
        }
    }

    private static void BuildWing(LevelGenerator generator)
    {
        var missing = Kinds.Where(Needs).ToArray();
        if (missing.Length == 0)
            return;

        var look = Look(generator.Level);
        var wing = new GameObject("Extraction inspection wing");
        wing.transform.SetParent(generator.LevelParent.transform, false);
        // Keep the inspection rooms above and beyond the map and its auxiliary truck routes.
        const float spacing = LiftRoom.RoomWidth + 2f;
        var nearEdge = generator.LevelParent.GetComponentsInChildren<Module>()
            .Select(module => module.transform.position.z).DefaultIfEmpty(0f).Min();
        wing.transform.position = new Vector3(0f, 70f, Mathf.Min(-160f, nearEdge - 65f));
        var random = new System.Random(92);
        RoomSurfaces? finish = null;
        for (var i = 0; i < missing.Length; i++)
        {
            var center = wing.transform.position + Vector3.right * (spacing * i);
            var room = Placement.CreateSoloRoom(wing.transform, look, center, Quaternion.identity, missing[i], random,
                inspection: true, connectToMap: false);
            room.SetActive(true);
            Record(missing[i], room, nativeDoorway: false);
            finish ??= room.GetComponent<LiftRoom>().Surfaces;
        }

        var wallLength = (missing.Length - 1) * spacing + LiftRoom.RoomWidth;
        var wallCenter = (missing.Length - 1) * spacing * 0.5f;
        var edge = LiftRoom.RoomWidth * 0.5f;
        var corridorCenter = -edge - 2f;
        WingBox(wing.transform, "Inspection corridor floor", new(wallCenter, -0.10f, corridorCenter), new(wallLength, 0.2f, 4f), finish!.Floor);
        WingBox(wing.transform, "Inspection corridor ceiling", new(wallCenter, 5.10f, corridorCenter), new(wallLength, 0.2f, 4f), finish.Ceiling);
        WingBox(wing.transform, "Inspection corridor back wall", new(wallCenter, 2.5f, -edge - 4f), new(wallLength, 5f, 0.25f), finish.Wall);
        WingBox(wing.transform, "Inspection corridor left end", new(-edge, 2.5f, corridorCenter), new(0.25f, 5f, 4f), finish.Wall);
        WingBox(wing.transform, "Inspection corridor right end", new((missing.Length - 1) * spacing + edge, 2.5f, corridorCenter),
            new(0.25f, 5f, 4f), finish.Wall);
        for (var i = 0; i < missing.Length - 1; i++)
            WingBox(wing.transform, "Inspection corridor divider", new(i * spacing + spacing * 0.5f, 2.5f, -edge),
                new(spacing - LiftRoom.RoomWidth, 5f, 0.25f), finish.Wall);
    }

    private static void WingBox(Transform parent, string name, Vector3 center, Vector3 dimensions, Material material)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = center;
        box.transform.localScale = dimensions;
        box.GetComponent<Renderer>().sharedMaterial = material;
    }

    internal static void Update(TestHotkeys hotkeys)
    {
        if (activeLevel != LevelGenerator.Instance && !ReferenceEquals(activeLevel, null))
            ClearMission();

        if (Active && built)
            ExtractionButton.ReadInspectionInteraction();

        var keyboard = Keyboard.current;
        if (keyboard == null || !SemiFunc.NoTextInputsActive())
            return;
        if (TestHotkeys.Pressed(keyboard, hotkeys.Inspection))
        {
            if (keyboard.shiftKey.isPressed)
                ToggleRequired();
            else
                Toggle();
        }
        if (TestHotkeys.Pressed(keyboard, hotkeys.RequiredTestCase) && !keyboard.altKey.isPressed && Active && Required && built)
            PrepareRequiredCase(keyboard.shiftKey.isPressed);
        if (!TestHotkeys.Pressed(keyboard, hotkeys.RoomVisit) || !Active || !built)
            return;
        if (keyboard.shiftKey.isPressed)
            Return();
        else if (keyboard.ctrlKey.isPressed)
            TestExpiry();
        else
            VisitNext();
    }

    internal static void Toggle() => Arm(required: false);

    internal static void ToggleRequired() => Arm(required: true);

    private static void Arm(bool required)
    {
        armed = !armed || armRequired != required;
        armRequired = required;
        if (armed)
            SoloExtractionTest.ClearPending();
        ShowNotice(armed ? $"{(required ? "Required" : "Bonus")} extraction inspection armed for the next solo mission." :
            "Next-mission extraction inspection cancelled.");
        Plugin.Log.LogInfo(notice);
    }

    private static void PrepareRequiredCase(bool overQuota)
    {
        var room = CurrentRoom();
        ShowNotice(room is { } current ? current.Room.Root.GetComponent<CargoLift>().PrepareRequiredInspection(overQuota) :
            "Enter a required inspection room to prepare a test case.");
        Plugin.Log.LogInfo(notice);
    }

    private static (ExtractionKind Kind, InspectionRoom Room)? CurrentRoom()
    {
        if (SemiFunc.PlayerGetLocal() is { } player && player)
            foreach (var (kind, room) in Rooms)
                if (room.Root && room.Root.GetComponent<CargoLift>().InRoom(player.transform.position))
                    return (kind, room);
        return visit >= 0 ? (Kinds[visit], Rooms[Kinds[visit]]) : null;
    }

    internal static void ClearPending()
    {
        if (armed)
            noticeUntil = 0f;
        armed = false;
    }

    internal static bool VisitNext()
    {
        if (!Active || !built || !CanTravel(out var player))
            return false;
        returnPose ??= new Pose(player.transform.position, player.transform.rotation);
        visit = (visit + 1) % Kinds.Length;
        var room = Rooms[Kinds[visit]];
        var frame = room.Root.transform;
        var target = frame.TransformPoint(new Vector3(0f, 0f, -9.8f));
        if (!DoorwayAudit.TryFloor(target, out var floor) || DoorwayAudit.Blocked(floor, frame.rotation))
        {
            // Stay inside the room when its native approach has an obstruction worth investigating.
            target = frame.TransformPoint(new Vector3(0f, 0f, -6f));
            if (!DoorwayAudit.TryFloor(target, out floor) || DoorwayAudit.Blocked(floor, frame.rotation))
            {
                ShowNotice($"{Name(Kinds[visit])}: both inspection landing spots are blocked.");
                return false;
            }
        }
        MovePlayer(player, new Pose(floor + Vector3.up * 0.10f, frame.rotation));
        return true;
    }

    internal static bool Return()
    {
        if (returnPose is not { } pose || !CanTravel(out var player))
            return false;
        MovePlayer(player, pose);
        returnPose = null;
        visit = -1;
        return true;
    }

    private static bool CanTravel(out PlayerAvatar player)
    {
        player = SemiFunc.PlayerGetLocal();
        if (player is null || !player || !Spawned(player) || Dead(player) || Tumbling(Tumble(player)) || !PlayerController.instance)
            return false;
        var grabber = player!.physGrabber;
        if (grabber == null || !grabber || !grabber.grabbed)
            return true;
        ShowNotice("Release the object before travelling to another extraction room.");
        return false;
    }

    private static void MovePlayer(PlayerAvatar player, Pose pose)
    {
        player.Spawn(pose.position, pose.rotation, false);
        var body = PlayerController.instance.rb;
        body.position = pose.position;
        body.rotation = pose.rotation;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
    }

    private static void TestExpiry()
    {
        if (visit < 0 || Kinds[visit] != ExtractionKind.Expiring)
            return;
        var lift = Rooms[ExtractionKind.Expiring].Root.GetComponent<CargoLift>();
        if (lift && lift.StartInspectionCountdown())
            ShowNotice($"Tram leaves in {TramCountdownSeconds} seconds.");
    }

    internal static void Draw(TestHotkeys hotkeys)
    {
        var y = Screen.height - 134f;
        var width = Mathf.Min(725f, Screen.width - 24f);
        if (Active && built)
        {
            var current = CurrentRoom();
            GUI.Box(new Rect(12f, y, width, 74f), "");
            GUI.Label(new Rect(22f, y + 4f, width - 20f, 24f),
                $"{(Required ? "Required" : "Bonus")} extraction inspection   {Rooms.Count}/{Kinds.Length} rooms   |   Enemies off" +
                (armed ? "   |   Next map armed" : ""));
            var roomLabel = current is { } found
                ? $"{Name(found.Kind)} ({found.Room.Route})   |   {found.Room.Doorway.Short}"
                : hotkeys.RoomVisit == Key.None ? "Walk into an inspection room" :
                    $"Walk into an inspection room or visit with {hotkeys.RoomVisit}";
            GUI.Label(new Rect(22f, y + 26f, width - 20f, 24f), roomLabel);
            var controls = new List<string>(3);
            if (hotkeys.RoomVisit != Key.None)
                controls.Add($"{hotkeys.RoomVisit} next · Shift+{hotkeys.RoomVisit} return");
            if (Required && hotkeys.RequiredTestCase != Key.None)
                controls.Add(current?.Kind == ExtractionKind.ConveyorChutes
                    ? $"{hotkeys.RequiredTestCase} direct payout / Shift+{hotkeys.RequiredTestCase} test bag, then Send"
                    : $"Load first, then {hotkeys.RequiredTestCase} exact / Shift+{hotkeys.RequiredTestCase} surplus");
            if (current?.Kind == ExtractionKind.Expiring && hotkeys.RoomVisit != Key.None)
                controls.Add($"Ctrl+{hotkeys.RoomVisit} tram timer");
            GUI.Label(new Rect(22f, y + 48f, width - 20f, 24f), string.Join(" · ", controls));
        }

        if (Time.unscaledTime < noticeUntil || (armed && !Active))
            GUI.Box(new Rect(12f, y - 30f, width, 28f), Time.unscaledTime < noticeUntil
                ? notice : $"{(armRequired ? "Required" : "Bonus")} inspection armed for the next solo mission");
    }

    internal static void ShowNotice(string message)
    {
        notice = message;
        noticeUntil = Time.unscaledTime + 5f;
    }

    internal static string Name(ExtractionKind kind) => kind switch
    {
        ExtractionKind.ValuePrecision => "Value Precision",
        ExtractionKind.WeightPrecision => "Weight Precision",
        ExtractionKind.ConveyorChutes => "Conveyor Chutes",
        _ => kind.ToString()
    };

    private static void ClearMission()
    {
        activeLevel = null;
        Rooms.Clear();
        built = false;
        Required = false;
        visit = -1;
        returnPose = null;
    }

    private sealed class InspectionRoom(GameObject root, bool nativeDoorway)
    {
        internal GameObject Root { get; } = root;
        internal bool NativeDoorway { get; } = nativeDoorway;
        internal string Route => NativeDoorway ? "native doorway" : "inspection wing";
        internal DoorwayResult Doorway { get; set; }
    }
}
