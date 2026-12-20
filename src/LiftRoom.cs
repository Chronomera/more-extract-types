using TMPro;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom : MonoBehaviour
{
    internal const float RoomWidth = 15f;
    internal const float DeckWidth = 9.2f;
    internal const float DeckDepth = 6.8f;
    internal const float DeckZ = 2.45f;
    internal const float LoadHeight = 4.35f;
    internal const float Travel = 6.2f;
    private const float HatchWidth = 10.05f;
    private const float HatchDepth = 7.6f;
    private const float Ceiling = 5f;
    private const float CradleRestY = -0.32f;
    private const float CradlePitWidth = 10.8f;
    private const float CradleLoadingGap = 0.64f;
    private const float CradlePitBack = 6.38f;
    private const float CradlePitLethalDepth = 0.85f;

    private readonly List<Material> materials = new();
    private readonly List<AudioClip> clips = new();
    private readonly List<HatchLeaf> hatch = new();
    private Transform machinery = null!;
    private Transform platform = null!;
    private BoxCollider deckCollider = null!;
    private TextMeshPro readout = null!;
    private Collider? controlButton;
    private Material? controlLight;
    private PlatformBalance? balance;
    private HurtCollider? cradlePit;
    private Light[] markers = null!;
    private AudioSource effects = null!;
    private AudioSource motor = null!;
    private AudioClip warning = null!;
    private AudioClip latch = null!;
    private AudioClip finish = null!;
    private bool interactionReady;
    internal RoomSurfaces Surfaces { get; private set; } = null!;

    internal Transform LoadFrame => platform;
    internal Vector3 LoadSize { get; private set; } = new(DeckWidth, LoadHeight, DeckDepth);

    internal static LiftRoom Build(GameObject room, TileLook look, ExtractionKind kind,
        BalanceSettings balance, bool allowManualActivation, bool connectToMap, bool shared)
    {
        var design = room.AddComponent<LiftRoom>();
        design.Create(look, kind, balance, allowManualActivation, connectToMap, shared);
        return design;
    }

    private void Create(TileLook look, ExtractionKind kind, BalanceSettings balanceOptions,
        bool allowManualActivation, bool connectToMap, bool shared)
    {
        var weighted = kind == ExtractionKind.Weighted;
        var balanced = kind == ExtractionKind.Balanced;
        var gilded = kind == ExtractionKind.Gilded;
        var tram = kind == ExtractionKind.Expiring;
        if (tram)
            LoadSize = new Vector3(3.40f, 2.48f, 3.16f);
        var chutes = kind == ExtractionKind.ConveyorChutes;
        if (balanced)
            LoadSize = new Vector3(6.2f, LoadHeight, 5.2f);
        else if (gilded)
            LoadSize = new Vector3(6.15f, LoadHeight, 4.35f);
        machinery = weighted ? transform : Node(transform, "Extraction machinery", Vector3.zero);

        var wallFallback = Material(look.Wall);
        var trim = Material(look.Trim);
        var accent = Material(look.Accent);
        var floorFallback = Material(look.Floor);
        var metal = Material(gilded ? new Color32(187, 125, 37, 255) : new Color32(54, 55, 63, 255));
        var dark = Material(new Color32(28, 28, 35, 255));
        var paint = Material(gilded ? new Color32(237, 183, 66, 255) : new Color32(144, 108, 34, 255));
        var lens = Material(new Color32(192, 118, 23, 255), true);
        AddSurfaceFinishes(wallFallback, floorFallback, metal);
        Surfaces = RoomSurfaces.Resolve(look.Region, wallFallback, floorFallback, trim);
        var wall = Surfaces.Wall;
        var floor = Surfaces.Floor;
        var level = connectToMap && LevelGenerator.Instance ? LevelGenerator.Instance.Level : null;
        var entry = DoorProfile.For(level ? LiftRules.SelectRegion(level.name, level.NarrativeName, Region.None) : look.Region);
        var entryHalf = entry.HalfWidth;
        var entryHeight = entry.Height;
        if (gilded && metal.HasProperty("_Metallic"))
        {
            metal.SetFloat("_Metallic", 0.52f);
            metal.SetFloat("_Glossiness", 0.45f);
        }

        if (tram || chutes)
            NavigationFloor(ShellBox("Machine room floor", new(0, -0.09f, 0), new(15, 0.18f, 15), floor));
        else
            CreateFloor(kind, floor, paint, balanceOptions.MaximumTiltAngle);
        foreach (var side in new[] { -1, 1 })
        {
            ShellBox("Side wall", new(side * 7.35f, 2.5f, 0), new(0.3f, 5f, 15f), wall);
            Box(transform, "Entrance return", new(side * (RoomWidth * 0.5f + entryHalf) * 0.5f, 2.5f, -7.35f),
                new(RoomWidth * 0.5f - entryHalf, 5f, 0.3f), wall)
                .GetComponent<MeshRenderer>().enabled = false;
            var guideX = LoadSize.x * 0.5f + 0.77f;
            var guideZ = DeckZ + (weighted ? 1.75f : LoadSize.z * 0.26f);
            if (weighted)
            {
                Box(machinery, "Guide column", new(side * guideX, 2.6f, guideZ), new(0.66f, 5.2f, 0.82f), trim);
                Box(machinery, "Guide column base", new(side * guideX, 0.18f, guideZ), new(0.98f, 0.36f, 1.15f), accent);
                Box(machinery, "Guide track", new(side * (guideX - 0.22f), 5.45f, guideZ - 0.07f), new(0.15f, 10.9f, 0.35f), metal);
            }
        }

        Box(transform, "Entrance header", new(0, (Ceiling + entryHeight) * 0.5f, -7.35f),
            new(entryHalf * 2f, Ceiling - entryHeight, 0.3f), wall)
            .GetComponent<MeshRenderer>().enabled = false;
        BuildDoorway(entry);
        ShellBox("Back wall", new(0, 2.5f, 7.35f), new(15, 5, 0.3f), wall);

        if (tram || balanced || chutes)
            ShellBox("Room ceiling", new(0, Ceiling + 0.14f, 0), new(15, 0.28f, 15), Surfaces.Ceiling);
        else
            BuildShaft(weighted, gilded, Surfaces.Ceiling, trim, metal, dark);

        platform = Node(machinery, "Cargo platform", new(0, balanced ? CradleRestY : 0f, DeckZ));
        var deck = Box(platform, "Deck", new(0, -0.09f, 0), new(LoadSize.x, 0.18f, LoadSize.z), metal, !tram && !chutes);
        deckCollider = deck.GetComponent<BoxCollider>();
        if (tram || chutes)
            deck.GetComponent<Renderer>().enabled = false;
        else
            SafeLoadArea(platform, LoadSize, 0f);
        if (tram)
            BuildBaggageTram(shared, trim, dark, lens);
        if (balanced)
        {
            balance = platform.gameObject.AddComponent<PlatformBalance>();
            balance.Initialize(deckCollider, LoadSize, balanceOptions);
            BuildSuspendedCradle(trim, paint, dark);
        }
        if (weighted)
            BuildChainFreight(metal, dark, paint);
        if (kind == ExtractionKind.Quantity)
            BuildPneumaticLift();
        if (kind == ExtractionKind.WeightPrecision)
            BuildFreightCage();
        if (gilded)
            BuildBullionIris(metal, paint, dark);
        if (kind == ExtractionKind.ValuePrecision)
            BuildSightGlass();
        if (chutes)
            BuildSwitchback(dark, paint, lens);

        FinishRoom(look, kind, allowManualActivation, connectToMap, trim, accent, dark, paint, lens);
    }

    private void BuildShaft(bool weighted, bool gilded, Material wall, Material trim, Material metal, Material dark)
    {
        // A rectangular opening separates the side pockets and fore/aft ceiling strips.
        var hatchWidth = weighted ? HatchWidth : LoadSize.x + (HatchWidth - DeckWidth);
        var hatchDepth = weighted ? HatchDepth : LoadSize.z + (HatchDepth - DeckDepth);
        var foreEdge = DeckZ - hatchDepth * 0.5f;
        var aftEdge = DeckZ + hatchDepth * 0.5f;
        ShellBox("Ceiling over approach", new(0, Ceiling + 0.14f, (foreEdge - 7.5f) / 2),
            new(15, 0.28f, foreEdge + 7.5f), wall);
        ShellBox("Ceiling behind hatch", new(0, Ceiling + 0.14f, (aftEdge + 7.5f) / 2),
            new(15, 0.28f, 7.5f - aftEdge), wall);
        foreach (var side in new[] { -1, 1 })
        {
            var pocketWidth = weighted ? 2.65f : (RoomWidth - hatchWidth) * 0.5f;
            var pocketCenter = weighted ? 6.35f : (RoomWidth + hatchWidth) * 0.25f;
            ShellBox("Hatch side pocket", new(side * pocketCenter, Ceiling + 0.15f, DeckZ),
                new(pocketWidth, 0.30f, hatchDepth), wall);
            Box(machinery, "Shaft side", new(side * (hatchWidth * 0.5f + 0.225f), 8.24f, DeckZ),
                new(0.28f, 6.48f, hatchDepth + 0.32f), dark);
            if (gilded)
                continue;
            for (var i = 0; i < 3; i++)
            {
                var bladeWidth = hatchWidth / 6f;
                var closed = new Vector3(side * (i + 0.5f) * bladeWidth, Ceiling - 0.10f - i * 0.075f, DeckZ);
                var open = new Vector3(side * ((weighted ? 6.03f : pocketCenter) + 0.045f * i), closed.y, DeckZ);
                var blade = Box(machinery, "Telescoping hatch panel", closed, new(bladeWidth + 0.015f, 0.075f, hatchDepth - 0.03f),
                    i == 0 ? trim : metal, false);
                hatch.Add(new HatchLeaf(blade, closed, open));
            }
        }
        var shaftWidth = hatchWidth + (10.76f - HatchWidth);
        Box(machinery, "Shaft front", new(0, 8.24f, foreEdge - 0.16f), new(shaftWidth, 6.48f, 0.28f), dark);
        Box(machinery, "Shaft back", new(0, 8.24f, aftEdge + 0.16f), new(shaftWidth, 6.48f, 0.28f), dark);
        Box(machinery, "Shaft cap", new(0, 11.42f, DeckZ), new(shaftWidth, 0.12f, hatchDepth + 0.6f), dark);

    }

    private void FinishRoom(TileLook look, ExtractionKind kind, bool allowManualActivation, bool connectToMap,
        Material trim, Material accent, Material dark, Material paint, Material lens)
    {
        var weighted = kind == ExtractionKind.Weighted;
        var belt = kind == ExtractionKind.ConveyorChutes;
        var tram = kind == ExtractionKind.Expiring;
        var markerX = weighted ? 5.2f : belt ? 4.52f : tram ? 6.22f : LoadSize.x * 0.5f + 0.6f;
        var markerZ = belt ? DrawerSlotZ - 0.46f : tram ? DeckZ - 2.04f : DeckZ - LoadSize.z * 0.5f;
        if (kind == ExtractionKind.Balanced)
            markerZ -= CradleLoadingGap + 0.26f;
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * (LoadSize.x * 0.5f - 0.42f);
            foreach (var end in belt || tram ? Array.Empty<int>() : new[] { -1, 1 })
            {
                var z = end * (LoadSize.z * 0.5f - 0.22f);
                Box(platform, "Load corner marking", new(x, 0.006f, z), new(0.68f, 0.01f, 0.09f), paint, false);
                Box(platform, "Load corner marking return", new(x + side * 0.30f, 0.006f, z - end * 0.27f),
                    new(0.09f, 0.01f, 0.58f), paint, false);
            }
            Box(machinery, "Caged corner lamp", new(side * markerX, 0.17f, markerZ + 0.1f), new(0.4f, 0.3f, 0.24f), trim, false);
            Box(machinery, "Lens", new(side * markerX, 0.18f, markerZ - 0.035f), new(0.28f, 0.19f, 0.035f), lens, false);
        }
        markers = [Lamp(new(-markerX, 0.31f, markerZ - 0.1f), new Color(1f, 0.6f, 0.19f), 2.7f, machinery),
            Lamp(new(markerX, 0.31f, markerZ - 0.1f), new Color(1f, 0.6f, 0.19f), 2.7f, machinery)];

        BuildArchitecture(look.Region, trim, accent);
        AddReadout(kind, trim, dark, paint, allowManualActivation);
        AddNavigation(connectToMap);
        AddAudio();
        Markers(0.32f);
    }

    private void CreateFloor(ExtractionKind kind, Material floor, Material paint, float maxTilt)
    {
        var balanced = kind == ExtractionKind.Balanced;
        var pitWidth = balanced ? CradlePitWidth : LoadSize.x;
        var halfRoom = RoomWidth * 0.5f;
        var front = DeckZ - LoadSize.z * 0.5f - (balanced ? CradleLoadingGap : 0f);
        var back = balanced ? CradlePitBack : DeckZ + LoadSize.z * 0.5f;
        var pitDepth = back - front;
        var center = (front + back) * 0.5f;
        var sideWidth = (RoomWidth - pitWidth) * 0.5f;
        var tiltDrop = new Vector2(LoadSize.x, LoadSize.z).magnitude * 0.5f * Mathf.Sin(maxTilt * Mathf.Deg2Rad);
        var recess = balanced ? Travel - CradleRestY + tiltDrop + 0.45f : 0.18f;
        NavigationFloor(ShellBox("Floor foundation", new(0, -recess - 0.14f, 0),
            new(RoomWidth, 0.28f, RoomWidth), floor));
        NavigationFloor(ShellBox(balanced ? "Cradle loading walkway" : "Loading approach", new(0, -0.09f, (front - halfRoom) * 0.5f),
            new(RoomWidth, 0.18f, front + halfRoom), floor));
        NavigationFloor(ShellBox("Rear floor", new(0, -0.09f, (back + halfRoom) * 0.5f),
            new(RoomWidth, 0.18f, halfRoom - back), floor));
        foreach (var side in new[] { -1, 1 })
            NavigationFloor(ShellBox("Side floor", new(side * (halfRoom - sideWidth * 0.5f), -0.09f, center),
                new(sideWidth, 0.18f, pitDepth), floor));

        if (balanced)
        {
            FinishCradlePit(front, back, recess, paint);
            BuildCradleHazard(front, back, -recess + CradlePitLethalDepth, -recess - 0.25f);
        }
    }

    private void BuildCradleHazard(float front, float back, float top, float bottom)
    {
        var hazard = Node(transform, "Cradle death pit", new Vector3(0, (top + bottom) * 0.5f, (front + back) * 0.5f)).gameObject;
        hazard.SetActive(false);
        var volume = hazard.AddComponent<BoxCollider>();
        volume.isTrigger = true;
        volume.size = new Vector3(CradlePitWidth, top - bottom, back - front);
        cradlePit = hazard.AddComponent<HurtCollider>();
        cradlePit.deathPit = true;
        cradlePit.onImpactAny = new UnityEvent();
        cradlePit.onImpactPlayer = new UnityEvent();
        cradlePit.onImpactPhysObject = new UnityEvent();
        cradlePit.onImpactEnemy = new UnityEvent();
        hazard.SetActive(true);
    }

    internal void ExcludeCradleCargo(PhysGrabObject cargo)
    {
        if (cradlePit)
            cradlePit.ignoreObjects.Add(cargo);
    }

    internal void ClearCradleCargo()
    {
        if (cradlePit)
            cradlePit.ignoreObjects.Clear();
    }

    private void FinishCradlePit(float front, float back, float recess, Material paint)
    {
        var depth = back - front;
        var center = (front + back) * 0.5f;
        var halfWidth = CradlePitWidth * 0.5f;
        var pit = Material(new Color32(48, 53, 60, 255));
        var rail = Material(new Color32(109, 113, 117, 255));
        var lamp = Material(new Color32(189, 125, 38, 255), true);
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * (halfWidth + 0.15f);
            Box(transform, "Cradle pit side", new(x, -recess * 0.5f - 0.08f, center), new(0.28f, recess - 0.16f, depth), pit);
            var end = side < 0 ? front - 0.12f : back + 0.12f;
            Box(transform, "Cradle pit end", new(0, -recess * 0.5f - 0.08f, end),
                new(CradlePitWidth + 0.55f, recess - 0.16f, 0.23f), pit);
            for (var i = 0; i <= 3; i++)
                Box(transform, "Walkway railing post", new(x, 0.48f, Mathf.Lerp(front + 0.22f, back - 0.20f, i / 3f)),
                    new(0.10f, 0.96f, 0.10f), rail);
            Box(transform, "Walkway upper rail", new(x, 0.92f, center), new(0.10f, 0.11f, depth - 0.30f), rail);
            Box(transform, "Walkway middle rail", new(x, 0.46f, center), new(0.08f, 0.08f, depth - 0.30f), rail);
            Box(transform, "Recessed pit light", new(side * (halfWidth - 0.06f), -1.25f, center + 1.45f),
                new(0.12f, 0.24f, 0.58f), lamp, false);
            Lamp(new(side * (halfWidth - 0.34f), -1.28f, center + 1.45f), new Color(1f, 0.62f, 0.29f), 6.1f).intensity = 1.65f;
        }
        Box(transform, "Loading walkway edge stripe", new(0, 0.009f, front - 0.15f),
            new(CradlePitWidth, 0.018f, 0.18f), paint, false);
    }

    private void AddReadout(ExtractionKind kind, Material surround, Material glass, Material paint, bool manual)
    {
        var weighted = kind == ExtractionKind.Weighted;
        var tram = kind == ExtractionKind.Expiring;
        var chutes = kind == ExtractionKind.ConveyorChutes;
        var position = new Vector3(Mathf.Min(3.35f, LoadSize.x * 0.5f + 0.55f), 2.05f,
            DeckZ - LoadSize.z * 0.5f - 0.82f);
        if (kind == ExtractionKind.Balanced)
            position.z -= CradleLoadingGap;
        if (tram)
            position = new Vector3(0, 4.10f, position.z);
        if (chutes)
            position = new Vector3(0, 3.48f, DrawerSlotZ + 0.29f);
        var housing = Node(machinery, weighted ? "Platform mass meter" : "Extraction terminal", position);
        // The text faces local -Z. Aim that face down the center of the loading approach.
        housing.localRotation = Quaternion.Euler(tram || chutes ? -6f : 0f, Mathf.Atan2(position.x, position.z + 5.8f) * Mathf.Rad2Deg, 0f);
        var housingWidth = weighted ? 2.9f : 3.3f;
        var housingHeight = weighted ? 1f : 1.46f;
        Box(housing, "Readout housing", Vector3.zero, new(housingWidth, housingHeight, 0.32f), surround, false);
        Box(housing, "Black meter glass", new(0, 0, -0.172f), new(housingWidth - 0.15f, housingHeight - 0.16f, 0.05f), glass, false);
        Box(housing, "Meter corner stripe", new(housingWidth / 2f - 0.20f, -housingHeight / 2f + 0.052f, -0.171f),
            new(0.24f, 0.062f, 0.023f), paint, false);
        if (tram || chutes)
        {
            var mount = position.y + housingHeight * 0.5f;
            foreach (var side in new[] { -1, 1 })
                Box(machinery, "Overhead readout hanger", new(side * 0.95f, (Ceiling + mount) * 0.5f, position.z + 0.10f),
                    new(0.13f, Ceiling - mount, 0.17f), surround, false);
        }
        else
        {
            Box(machinery, "Terminal support", new(position.x, position.y * 0.5f, position.z + 0.10f),
                new(0.25f, position.y, 0.25f), surround, false);
            Box(machinery, "Terminal foot", new(position.x, 0.06f, position.z + 0.10f),
                new(0.58f, 0.12f, 0.56f), surround, false);
        }
        Lamp(new(0f, 0.57f, -0.58f), new Color(0.9f, 0.85f, 0.71f), 2.1f, housing).intensity = 0.32f;
        if (weighted)
        {
            var symbol = Node(housing, "Crate pictogram", new(-1.10f, 0, -0.208f));
            var ink = Material(new Color32(184, 216, 62, 255), true);
            foreach (var side in new[] { -1, 1 })
            {
                Box(symbol, "Crate edge", new(side * 0.13f, 0, 0), new(0.025f, 0.26f, 0.012f), ink, false);
                Box(symbol, "Crate edge", new(0, side * 0.13f, 0), new(0.26f, 0.025f, 0.012f), ink, false);
            }
            Box(symbol, "Crate brace", Vector3.zero, new(0.024f, 0.32f, 0.012f), ink, false).localRotation =
                Quaternion.Euler(0, 0, 45f);
        }

        readout = Text(housing, "Live load", new(weighted ? 0.19f : 0f, 0f, -0.21f),
            weighted ? new Vector2(2.35f, 0.78f) : new Vector2(2.98f, 1.20f), weighted ? 3.2f : 3.1f);
        if (!weighted)
        {
            readout.enableAutoSizing = true;
            readout.fontSizeMin = 1.65f;
            readout.fontSizeMax = 3.1f;
        }
        readout.color = new Color(0.76f, 0.91f, 0.31f);
        if (!manual)
            return;

        Transform panel;
        if (tram || chutes)
        {
            var buttonPosition = new Vector3(chutes ? 0f : 2.22f, 1.06f, position.z - 0.70f);
            panel = Node(machinery, "Manual activation controls", buttonPosition);
            Box(machinery, "Control post", new(buttonPosition.x, buttonPosition.y * 0.5f, buttonPosition.z),
                new(0.22f, buttonPosition.y, 0.22f), surround, chutes);
        }
        else
            panel = Node(housing, "Manual activation controls", new(0f, -0.93f, -0.12f));
        var panelWidth = chutes ? 0.47f : 0.98f;
        Box(panel, "Control housing", Vector3.zero, new(panelWidth, 0.34f, 0.17f), surround, false);
        controlLight = Material(new Color32(104, 72, 23, 255), true);
        controlButton = Box(panel, "Interact to extract", new(0f, 0f, -0.102f), new(panelWidth - 0.06f, 0.26f, 0.092f), controlLight)
            .GetComponent<BoxCollider>();
        var prompt = Text(panel, "Native interaction", new(0f, 0f, -0.157f), new(panelWidth - 0.08f, 0.25f), chutes ? 1.15f : 2.2f);
        prompt.color = new Color(0.93f, 0.92f, 0.78f);
        prompt.text = "INTERACT";
    }

    private static TextMeshPro Text(Transform parent, string name, Vector3 position, Vector2 size, float fontSize)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshPro));
        label.transform.SetParent(parent, false);
        label.transform.localPosition = position;
        var text = label.GetComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.sizeDelta = size;
        text.fontSize = fontSize;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.richText = false;
        return text;
    }

    private static void NavigationFloor(Transform floor)
    {
        // The native spread bake only collects marked source geometry.
        floor.gameObject.AddComponent<NavMeshModifier>().applyToChildren = false;
    }

    private void AddNavigation(bool connectToMap)
    {
        // RoomVolume.Setup requires a parent Module, which the inspection wing lacks.
        if (!connectToMap)
            return;

        var volume = Node(transform, "Bonus room volume", new(0, 2.45f, 0));
        volume.gameObject.AddComponent<BoxCollider>().size = new Vector3(14.45f, 4.9f, 15f);
        var roomVolume = volume.gameObject.AddComponent<RoomVolume>();

        var entrance = Node(transform, "Entrance path point", new(0, 0f, -6.65f));
        entrance.localRotation = Quaternion.Euler(0, 180, 0);
        var entryPoint = entrance.gameObject.AddComponent<LevelPoint>();
        entryPoint.Room = roomVolume;
        entryPoint.ModuleConnect = true;
        var loadingPoint = Node(transform, "Loading path point", new(0, 0f, -3.5f)).gameObject.AddComponent<LevelPoint>();
        loadingPoint.Room = roomVolume;
        loadingPoint.ConnectedPoints = [entryPoint];
        entryPoint.ConnectedPoints = [loadingPoint];

        for (var x = -1; x <= 1; x++)
        for (var z = -1; z <= 1; z++)
        {
            var tile = Node(transform, "Minimap floor", new(x * 5f, 0f, z * 5f));
            tile.gameObject.AddComponent<DirtFinderMapFloor>().Type = DirtFinderMapFloor.FloorType.Floor_1x1;
        }
    }

    private void AddAudio()
    {
        effects = Source("Lift sounds", transform);
        motor = Source("Chain drive", machinery);
        motor.loop = true;
        motor.clip = Clip("Chain drive", 1f, 65f, 0.3f, true);
        warning = Clip("Weight reached", 0.22f, 680f, 0.32f);
        latch = Clip("Hatch latch", 0.32f, 48f, 0.65f);
        finish = Clip("Unload confirmation", 0.38f, 440f, 0.31f);
    }

    internal void Display(string text, bool success = false)
    {
        if (readout.text != text)
            readout.text = text;
        readout.color = success ? new Color(0.48f, 0.98f, 0.35f) : new Color(0.76f, 0.91f, 0.31f);
    }

    internal void Markers(float intensity)
    {
        foreach (var marker in markers)
            marker.intensity = intensity;
    }

    internal void Hatch(float amount)
    {
        foreach (var blade in hatch)
            blade.Transform.localPosition = Vector3.Lerp(blade.Closed, blade.Open, amount);
        MoveIris(amount);
    }

    internal void Deck(float height)
    {
        if (drawers.Count != 0)
        {
            MoveSwitchback(height / Travel);
            return;
        }
        if (tramRoot)
        {
            MoveTram(height);
            return;
        }
        platform.localPosition = new Vector3(0, (balance ? CradleRestY : 0f) + LocalLiftHeight(height), DeckZ);
        deckCollider.enabled = height == 0f || balance;
        foreach (var side in cageSides)
            side.enabled = height == 0f;
        MoveFreightChains(height);
        MovePneumaticLift(height);
        PositionCradleRopes();
    }

    internal void UpdateBalance(float delta)
    {
        if (balance)
        {
            balance.Tick(delta);
            PositionCradleRopes();
        }
    }

    internal bool IsInteractionRequested()
    {
        if (!controlButton || !interactionReady || SemiFunc.IsMultiplayer() || !SemiFunc.InputDown(InputKey.Interact))
            return false;
        var camera = SemiFunc.MainCamera();
        return camera && Physics.Raycast(camera.transform.position, camera.transform.forward, out var hit, 3f,
            Physics.AllLayers, QueryTriggerInteraction.Ignore) && hit.collider == controlButton;
    }

    internal void SetInteractionReady(bool ready)
    {
        if (!controlLight || ready == interactionReady)
            return;
        interactionReady = ready;
        var color = ready ? new Color32(44, 137, 61, 255) : new Color32(104, 72, 23, 255);
        controlLight.color = color;
        if (controlLight.HasProperty("_EmissionColor"))
            controlLight.SetColor("_EmissionColor", (Color)color * 0.75f);
    }

    internal void RemoveExtraction()
    {
        if (!machinery)
            return;
        SetInteractionReady(false);
        machinery.gameObject.SetActive(false);
        Object.Destroy(machinery.gameObject);
    }

    private float LocalLiftHeight(float height) => balance ? -height : height;

    internal void BeginWarning() => effects.PlayOneShot(warning);
    internal void LockHatch() => effects.PlayOneShot(latch);
    internal void CompleteAudio() => effects.PlayOneShot(finish);
    internal void Drive(bool running)
    {
        if (running && !motor.isPlaying)
            motor.Play();
        else if (!running && motor.isPlaying)
            motor.Stop();
    }

    private static AudioSource Source(string name, Transform parent)
    {
        var audio = Node(parent, name, new Vector3(0, 2.2f, DeckZ)).gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f;
        audio.minDistance = 2f;
        audio.maxDistance = 17f;
        audio.volume = 0.52f;
        return audio;
    }

    private AudioClip Clip(string name, float seconds, float frequency, float noise, bool loop = false)
    {
        const int rate = 24000;
        var samples = new float[(int)(rate * seconds)];
        var random = new System.Random(42);
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / (float)rate;
            var fade = loop ? 0.27f + 0.58f * Mathf.Pow(1f - t * 8f % 1f, 10f)
                : Mathf.Min(1f, t * 160f) * Mathf.Pow(1f - t / seconds, 1.8f);
            var grit = (float)(random.NextDouble() * 2 - 1);
            samples[i] = (Mathf.Sin(Mathf.PI * 2f * frequency * t) * 0.34f + grit * noise) * fade * 0.55f;
        }
        var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        clips.Add(clip);
        return clip;
    }

    private Light Lamp(Vector3 position, Color color, float range, Transform? parent = null)
    {
        var light = Node(parent ? parent : transform, "Local lamp", position).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    private Material Material(Color color, bool emissive = false)
    {
        var shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Legacy Shaders/Diffuse");
        if (!shader)
            throw new InvalidOperationException("No supported room shader.");
        var material = new Material(shader) { color = color, enableInstancing = true };
        if (material.HasProperty("_Glossiness"))
            material.SetFloat("_Glossiness", 0.08f);
        if (emissive && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 0.75f);
        }
        materials.Add(material);
        return material;
    }

    private static Transform Node(Transform parent, string name, Vector3 position)
    {
        var node = new GameObject(name).transform;
        node.SetParent(parent, false);
        node.localPosition = position;
        return node;
    }

    private static BoxCollider SafeLoadArea(Transform frame, Vector3 size, float bottom)
    {
        // Stock safe areas use the Cart tag without a PhysGrabCart parent.
        var tag = Node(frame, "Extraction drop protection", new(0, bottom + size.y * 0.5f, 0)).gameObject;
        tag.tag = "Cart";
        var trigger = tag.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = size;
        return trigger;
    }

    private static Transform Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool collision = true)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        var pose = box.transform;
        pose.SetParent(parent, false);
        pose.localPosition = center;
        pose.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!collision)
            box.GetComponent<BoxCollider>().enabled = false;
        return pose;
    }

    private void OnDestroy()
    {
        if (drawerSlideMaterial)
            Object.Destroy(drawerSlideMaterial);
        foreach (var mesh in machineryMeshes)
            Object.Destroy(mesh);
        foreach (var texture in roomTextures)
            Object.Destroy(texture);
        foreach (var material in materials)
            Object.Destroy(material);
        foreach (var clip in clips)
            Object.Destroy(clip);
    }

    private readonly record struct HatchLeaf(Transform Transform, Vector3 Closed, Vector3 Open);
}




