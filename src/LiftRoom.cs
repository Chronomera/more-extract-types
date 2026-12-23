using TMPro;
using Unity.AI.Navigation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom : MonoBehaviour
{
    internal const float RoomWidth = 15f;
    internal const float FreightDeckWidth = 4f;
    internal const float FreightDeckDepth = 3.75f;
    private const float WeightedDeckWidth = 4.8f;
    private const float WeightedDeckDepth = 4.3f;
    internal const float DeckZ = 2.45f;
    internal const float LoadHeight = 4.35f;
    // All machines use the original network progress range, including the horizontal tram and drawers.
    internal const float Travel = 6.2f;
    private const float Ceiling = 5f;
    private const float BackWallFace = RoomWidth * 0.5f - 0.30f;

    private readonly List<Material> materials = new();
    private readonly List<AudioClip> clips = new();
    private readonly List<BoxCollider> safeLoadAreas = new();
    private ExtractionKind roomKind;
    private Transform machinery = null!;
    private Transform? valueFeedWall;
    private Transform platform = null!;
    private BoxCollider deckCollider = null!;
    private Rigidbody? freightDeck;
    private TextMeshPro readout = null!;
    private TextMeshPro? requirementReadout;
    private int balancedReadoutLoad = -1;
    internal int BalancedReadoutGoal { get; private set; }
    internal float WeightReadoutMass { get; private set; }
    private Collider? controlButton;
    private Material? controlLight;
    private PlatformBalance? balance;
    private Light[] markers = null!;
    private AudioSource effects = null!;
    private AudioSource motor = null!;
    private AudioClip warning = null!;
    private AudioClip? latch;
    private AudioClip finish = null!;
    private bool interactionReady;
    internal RoomSurfaces Surfaces { get; private set; } = null!;

    internal Transform LoadFrame => platform;
    internal Vector3 LoadSize { get; private set; }
    internal bool HasFreightDeck => freightDeck;
    internal Transform FreightDischarge { get; private set; } = null!;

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
        roomKind = kind;
        var weighted = kind == ExtractionKind.Weighted;
        var balanced = kind == ExtractionKind.Balanced;
        var gilded = kind == ExtractionKind.Gilded;
        var tram = kind == ExtractionKind.Expiring;
        var chutes = kind == ExtractionKind.ConveyorChutes;
        LoadSize = kind switch
        {
            ExtractionKind.Weighted => new(WeightedDeckWidth, FreightCargoHeight, WeightedDeckDepth),
            ExtractionKind.Expiring => new(3.40f, TramClearanceHeight, 3.16f),
            ExtractionKind.Balanced => new(6.2f, LoadHeight, 5.2f),
            ExtractionKind.Gilded => new(6.15f, LoadHeight, 4.35f),
            ExtractionKind.ConveyorChutes => new(9.2f, LoadHeight, 6.8f),
            _ => new(FreightDeckWidth, FreightCargoHeight, FreightDeckDepth)
        };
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
        else if (balanced)
            BuildBalancedFloor(floor, paint);
        else
            CreateFloor(floor);
        foreach (var side in new[] { -1, 1 })
        {
            if (tram)
                BuildTramSideWall(side, wall);
            else
            {
                var sideWall = ShellBox("Side wall", new(side * 7.35f, 2.5f, 0), new(0.3f, 5f, 15f), wall);
                if (side < 0 && kind == ExtractionKind.ValuePrecision)
                    valueFeedWall = sideWall;
            }
            Box(transform, "Entrance return", new(side * (RoomWidth * 0.5f + entryHalf) * 0.5f, 2.5f, -7.35f),
                new(RoomWidth * 0.5f - entryHalf, 5f, 0.3f), wall)
                .GetComponent<MeshRenderer>().enabled = false;
            var guideX = LoadSize.x * 0.5f + 0.77f;
            var guideZ = DeckZ + (weighted ? 1.75f : LoadSize.z * 0.26f);
            if (weighted)
            {
                Box(machinery, "Guide column", new(side * guideX, 2.6f, guideZ), new(0.66f, 5.2f, 0.82f), trim);
                Box(machinery, "Guide column base", new(side * guideX, 0.18f, guideZ), new(0.98f, 0.36f, 1.15f), accent);
                var guideHeight = FreightShaftTop - 0.51f;
                Box(machinery, "Guide track", new(side * (guideX - 0.22f), guideHeight * 0.5f, guideZ - 0.07f),
                    new(0.15f, guideHeight, 0.35f), metal);
            }
        }

        Box(transform, "Entrance header", new(0, (Ceiling + entryHeight) * 0.5f, -7.35f),
            new(entryHalf * 2f, Ceiling - entryHeight, 0.3f), wall)
            .GetComponent<MeshRenderer>().enabled = false;
        BuildDoorway(entry);
        ShellBox("Back wall", new(0, 2.5f, BackWallFace + 0.15f), new(14.4f, 5, 0.3f), wall);

        if (tram || chutes)
            ShellBox("Room ceiling", new(0, Ceiling + 0.14f, 0), new(15, 0.28f, 15), Surfaces.Ceiling);
        else
            BuildShaft(Surfaces.Ceiling, trim, metal, dark);

        platform = Node(machinery, "Cargo platform", new(0, balanced ? CradleRestY : 0f, DeckZ));
        var deck = Box(platform, "Deck", new(0, -0.09f, 0), new(LoadSize.x, 0.18f, LoadSize.z), metal, !tram && !chutes);
        deckCollider = deck.GetComponent<BoxCollider>();
        if (kind is ExtractionKind.Weighted or ExtractionKind.Quantity or ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision)
        {
            freightDeck = platform.gameObject.AddComponent<Rigidbody>();
            freightDeck.isKinematic = true;
            freightDeck.useGravity = false;
            freightDeck.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            FreightDischarge = Node(machinery, "Upper cargo intake", new(0f, FreightRise, DeckZ));
        }
        if (tram || chutes)
            deck.GetComponent<Renderer>().enabled = false;
        else
            SafeLoadArea(platform, LoadSize, 0f, protectsImpacts: !gilded);
        if (gilded)
            deck.gameObject.AddComponent<GildedLandingPad>();
        if (freightDeck)
            BuildFreightLoadingBay(kind, metal, dark, paint);
        if (freightDeck || balanced)
            BuildLoadBoundary();
        if (tram)
            BuildBaggageTram(shared, trim, dark, lens);
        if (balanced)
        {
            balance = platform.gameObject.AddComponent<PlatformBalance>();
            balance.Initialize(deckCollider, LoadSize, balanceOptions);
            BuildSuspendedCradle(trim, paint, dark);
            BuildCrank(trim, paint, dark, shared);
        }
        if (weighted)
            BuildChainFreight(metal, dark, paint);
        BuildCartBay(metal, paint);
        if (kind == ExtractionKind.Quantity)
            BuildPneumaticLift();
        if (kind == ExtractionKind.WeightPrecision)
            BuildFreightCage();
        if (gilded)
            BuildBullionIris(metal, paint, dark);
        if (kind == ExtractionKind.ValuePrecision)
            BuildSightGlass();
        if (kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision)
            BuildPrecisionDrive(kind);
        if (chutes)
            BuildCabinet(dark, paint, lens, shared);

        FinishRoom(look, kind, allowManualActivation, connectToMap, trim, accent, dark, paint, lens);
        Hatch(balanced ? 1f : 0f);
    }

    private void FinishRoom(TileLook look, ExtractionKind kind, bool allowManualActivation, bool connectToMap,
        Material trim, Material accent, Material dark, Material paint, Material lens)
    {
        var belt = kind == ExtractionKind.ConveyorChutes;
        var tram = kind == ExtractionKind.Expiring;
        var markerX = belt ? 4.52f : tram ? 6.22f : LoadSize.x * 0.5f + 0.6f;
        var markerZ = belt ? DrawerSlotZ - 0.46f : tram ? DeckZ - 2.04f : DeckZ - LoadSize.z * 0.5f;
        if (kind == ExtractionKind.Balanced)
            markerZ -= CradleLoadingGap + 0.26f;
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * (LoadSize.x * 0.5f - 0.42f);
            foreach (var end in kind == ExtractionKind.Gilded ? new[] { -1, 1 } : Array.Empty<int>())
            {
                var z = end * (LoadSize.z * 0.5f - 0.22f);
                Box(platform, "Load corner marking", new(x, 0.006f, z), new(0.68f, 0.01f, 0.09f), paint, false);
                Box(platform, "Load corner marking return", new(x + side * 0.295f, 0.006f, z - end * 0.3225f),
                    new(0.09f, 0.01f, 0.555f), paint, false);
            }
            Box(machinery, "Caged corner lamp", new(side * markerX, 0.17f, markerZ + 0.1f), new(0.4f, 0.3f, 0.24f), trim, false);
            var fixture = Box(machinery, "Lens", new(side * markerX, 0.18f, markerZ - 0.035f), new(0.28f, 0.19f, 0.035f), lens, false);
            AddWarningFixture(fixture, lens);
        }
        markers = [Lamp(new(-markerX, 0.31f, markerZ - 0.1f), new Color(1f, 0.6f, 0.19f), 2.7f, machinery),
            Lamp(new(markerX, 0.31f, markerZ - 0.1f), new Color(1f, 0.6f, 0.19f), 2.7f, machinery)];

        BuildArchitecture(look.Region, trim, accent);
        AddReadout(kind, trim, dark, paint, allowManualActivation);
        AddNavigation(connectToMap);
        AddAudio(kind);
        Markers(0.32f);
    }

    private void CreateFloor(Material floor)
    {
        var pitWidth = LoadSize.x;
        var halfRoom = RoomWidth * 0.5f;
        var front = DeckZ - LoadSize.z * 0.5f;
        var back = DeckZ + LoadSize.z * 0.5f;
        var pitDepth = back - front;
        var center = (front + back) * 0.5f;
        var sideWidth = (RoomWidth - pitWidth) * 0.5f;
        NavigationFloor(ShellBox("Floor foundation", new(0, -0.32f, 0),
            new(RoomWidth, 0.28f, RoomWidth), floor));
        NavigationFloor(ShellBox("Loading approach", new(0, -0.09f, (front - halfRoom) * 0.5f),
            new(RoomWidth, 0.18f, front + halfRoom), floor));
        NavigationFloor(ShellBox("Rear floor", new(0, -0.09f, (back + halfRoom) * 0.5f),
            new(RoomWidth, 0.18f, halfRoom - back), floor));
        foreach (var side in new[] { -1, 1 })
            NavigationFloor(ShellBox("Side floor", new(side * (halfRoom - sideWidth * 0.5f), -0.09f, center),
                new(sideWidth, 0.18f, pitDepth), floor));

    }

    private void AddReadout(ExtractionKind kind, Material surround, Material glass, Material paint, bool manual)
    {
        var weighted = kind == ExtractionKind.Weighted;
        var balanced = kind == ExtractionKind.Balanced;
        var precision = kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision;
        var twoRows = balanced || precision;
        var rowWidth = balanced ? 1.29f : 1.50f;
        var tram = kind == ExtractionKind.Expiring;
        var chutes = kind == ExtractionKind.ConveyorChutes;
        var position = new Vector3(freightDeck ? LoadSize.x * 0.5f + 1.12f : Mathf.Min(3.35f, LoadSize.x * 0.5f + 0.55f), 2.05f,
            DeckZ - LoadSize.z * 0.5f - 0.82f);
        if (balanced)
            position.z -= CradleLoadingGap;
        if (tram)
            position = new Vector3(0, 4.10f, position.z);
        if (chutes)
            position = new Vector3(0, 3.19f, CabinetFront - 0.10f);
        var housing = Node(machinery, weighted ? "Platform mass meter" : "Extraction terminal", position);
        // The text faces local -Z. Aim that face down the center of the loading approach.
        housing.localRotation = Quaternion.Euler(tram || chutes ? -6f : 0f, Mathf.Atan2(position.x, position.z + 5.8f) * Mathf.Rad2Deg, 0f);
        var housingWidth = balanced ? 1.55f : freightDeck ? 1.85f : chutes ? 2.9f : 3.3f;
        var housingHeight = kind switch
        {
            ExtractionKind.Balanced => 0.92f,
            ExtractionKind.ConveyorChutes => 0.64f,
            ExtractionKind.Quantity => 0.90f,
            ExtractionKind.Weighted or ExtractionKind.Expiring => 1f,
            ExtractionKind.Gilded or ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision => 1.20f,
            _ => 1.46f
        };
        var caseMaterial = freightDeck ? WornMetal(new Color32(80, 75, 63, 255)) : surround;
        Box(housing, "Readout housing", Vector3.zero, new(housingWidth, housingHeight, 0.32f), caseMaterial, false);
        Box(housing, "Black meter glass", new(0, 0, -0.172f), new(housingWidth - 0.15f, housingHeight - 0.16f, 0.05f), glass, false);
        if (freightDeck)
        {
            foreach (var side in new[] { -1, 1 })
            foreach (var end in new[] { -1, 1 })
                HingeBar(housing, "Bezel fastener", new(side * (housingWidth * 0.5f - 0.04f),
                    end * (housingHeight * 0.5f - 0.045f), -0.164f), Vector3.forward, 0.023f, 0.035f, paint);
        }
        Box(housing, "Meter corner stripe", new(housingWidth / 2f - 0.20f, -housingHeight / 2f + 0.052f, -0.171f),
            new(0.24f, 0.062f, 0.023f), paint, false);
        if (tram)
        {
            var mount = position.y + housingHeight * 0.5f;
            foreach (var side in new[] { -1, 1 })
                Box(machinery, "Overhead readout hanger", new(side * 0.95f, (Ceiling + mount) * 0.5f, position.z + 0.10f),
                    new(0.13f, Ceiling - mount, 0.17f), surround, false);
        }
        else if (!chutes)
        {
            Box(machinery, "Terminal support", new(position.x, (position.y + 0.10f) * 0.5f, position.z + 0.10f),
                new(0.25f, position.y - 0.10f, 0.25f), surround, false);
            Box(machinery, "Terminal foot", new(position.x, 0.06f, position.z + 0.10f),
                new(0.58f, 0.12f, 0.56f), surround, false);
        }
        Lamp(new(0f, housingHeight * 0.5f + 0.05f, -0.58f), new Color(0.9f, 0.85f, 0.71f), 2.1f, housing).intensity = 0.32f;
        if (weighted)
        {
            var symbol = Node(housing, "Crate pictogram", new(-housingWidth * 0.5f + 0.24f, 0, -0.208f));
            var ink = Material(new Color32(184, 216, 62, 255), true);
            foreach (var side in new[] { -1, 1 })
            {
                Box(symbol, "Crate edge", new(side * 0.13f, 0, 0), new(0.025f, 0.26f, 0.012f), ink, false);
                Box(symbol, "Crate edge", new(0, side * 0.13f, 0), new(0.26f, 0.025f, 0.012f), ink, false);
            }
            Box(symbol, "Crate brace", Vector3.zero, new(0.024f, 0.32f, 0.012f), ink, false).localRotation =
                Quaternion.Euler(0, 0, 45f);
        }

        readout = Text(housing, "Live load", new(weighted ? 0.19f : 0f, balanced ? -0.17f : precision ? -0.23f : 0f, -0.21f),
            twoRows ? new Vector2(rowWidth, balanced ? 0.38f : 0.43f) :
            chutes ? new Vector2(2.62f, 0.53f) :
                new Vector2(housingWidth - (weighted ? 0.49f : 0.32f), housingHeight - (weighted ? 0.22f : 0.16f)),
            weighted ? 3.2f : 3.1f);
        if (twoRows)
            readout.text = string.Empty;
        if (!weighted || freightDeck)
        {
            readout.enableAutoSizing = true;
            readout.fontSizeMin = twoRows ? 0.85f : chutes ? 0.9f : 1.65f;
            readout.fontSizeMax = twoRows ? 3.5f : chutes ? 2.75f : 3.1f;
            if (chutes)
                readout.overflowMode = TextOverflowModes.Ellipsis;
        }
        if (twoRows)
        {
            requirementReadout = Text(housing, "Requirement", new(0f, balanced ? 0.17f : 0.22f, -0.21f),
                new(rowWidth, balanced ? 0.30f : 0.39f), 2.7f);
            requirementReadout.enableAutoSizing = true;
            requirementReadout.fontSizeMin = 0.72f;
            requirementReadout.fontSizeMax = 2.7f;
            requirementReadout.overflowMode = TextOverflowModes.Truncate;
            requirementReadout.color = new Color(0.76f, 0.84f, 0.65f);
            readout.overflowMode = TextOverflowModes.Truncate;
        }
        readout.color = new Color(0.76f, 0.91f, 0.31f);
        if (!manual || !ExtractionPlan.HasConfirmableGoal(kind))
            return;

        var panel = Node(housing, "Manual activation controls", new(0f, -0.93f, -0.12f));
        const float panelWidth = 0.98f;
        Box(panel, "Control housing", Vector3.zero, new(panelWidth, 0.34f, 0.17f), surround, false);
        controlLight = Material(new Color32(104, 72, 23, 255), true);
        controlButton = Box(panel, "Extraction button", new(0f, 0f, -0.102f), new(panelWidth - 0.06f, 0.26f, 0.092f), controlLight)
            .GetComponent<BoxCollider>();
        ExtractionButton.Add(controlButton);
        var prompt = Text(panel, "Native interaction", new(0f, 0f, -0.157f), new(panelWidth - 0.08f, 0.25f), 2.2f);
        prompt.color = new Color(0.93f, 0.92f, 0.78f);
        prompt.text = "CONFIRM";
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

    internal void Display(string text, bool success = false)
    {
        if (roomKind is not (ExtractionKind.Balanced or ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision) && readout.text != text)
            readout.text = text;
        readout.color = success ? new Color(0.48f, 0.98f, 0.35f) : new Color(0.76f, 0.91f, 0.31f);
    }

    internal void DisplayBalancedLoad(int goal, int dollars)
    {
        if (BalancedReadoutGoal == goal && balancedReadoutLoad == dollars)
            return;
        BalancedReadoutGoal = goal;
        balancedReadoutLoad = dollars;
        DisplayNumericRows(goal > 0 ? FormattableString.Invariant($"${goal:N0}") : string.Empty,
            FormattableString.Invariant($"${dollars:N0}"));
    }

    internal void DisplayWeightPrecision(ExtractionPlan plan, float mass)
    {
        WeightReadoutMass = mass;
        var lower = FormatPanelMass(plan.Minimum);
        DisplayPrecisionRows(lower, FormatPanelMass(plan.Maximum), FormatPanelMass(mass), " mass");
    }

    private void DisplayPrecisionRows(string lower, string upper, string reading, string unit = "")
    {
        DisplayNumericRows(lower == upper ? lower + unit : $"{lower}–{upper}{unit}", reading + unit);
    }

    private void DisplayNumericRows(string requirement, string load)
    {
        if (requirementReadout!.text != requirement)
            requirementReadout.text = requirement;
        if (readout.text != load)
            readout.text = load;
    }

    private static string FormatPanelMass(float mass) => FormattableString.Invariant($"{(double)mass:0.##}");

    internal void Markers(float intensity)
    {
        foreach (var marker in markers)
            marker.intensity = intensity;
    }

    internal void Hatch(float amount)
    {
        MoveShaftHatch(amount);
    }

    internal void Deck(float height)
    {
        if (drawers.Count != 0)
        {
            MoveCabinet(height / Travel);
            return;
        }
        if (tramRoot)
        {
            MoveTram(height);
            return;
        }
        if (iris.Count != 0)
            return;
        var rise = ShaftRise(height);
        if (balance)
        {
            MoveBalancedCartBridge(rise);
            balance.MoveHeight(rise);
        }
        else if (freightDeck)
        {
            // Loading protection ends when the platform moves. Loose cargo can hit the shaft.
            foreach (var area in safeLoadAreas)
                area.enabled = height == 0f;
            freightDeck!.MovePosition(platform.parent.TransformPoint(new Vector3(0f, rise, DeckZ)));
        }
        else
            platform.localPosition = new Vector3(0f, rise, DeckZ);
        if (!freightDeck)
            deckCollider.enabled = balance || height < Travel;
        MoveFreightChains(rise);
        MovePneumaticLift(rise);
        MovePrecisionDrive(rise);
        MoveCrankTransmission(height);
        PositionCradleRopes();
    }

    internal void OpenFreightDischarge()
    {
        // Keep the physical deck through unloading, then clear the return path for riders.
        deckCollider.enabled = false;
        foreach (var guard in cargoGuards)
            guard.enabled = false;
    }

    internal bool IsShipmentPosition(Vector3 world)
    {
        var local = machinery.InverseTransformPoint(world);
        return float.IsFinite(local.sqrMagnitude) && Mathf.Abs(local.x) <= (tramRoot ? 18f : 7.6f) &&
            Mathf.Abs(local.z) <= 7.6f && local.y >= -0.5f && local.y <= ShaftTop(roomKind) + 0.5f;
    }

    internal void UpdateBalance(float delta)
    {
        if (balance)
        {
            balance.Tick(delta);
            PositionCradleRopes();
        }
    }

    internal Quaternion PlatformRotation => balance ? platform.localRotation : Quaternion.identity;

    internal float SupportedPlatformMass => balance ? balance.SupportedMass : 0f;

    internal float PlatformHeight => platform.localPosition.y - CradleRestY;

    internal bool PlatformSupports(Rigidbody body) => balance && balance.Supports(body);

    internal void ApplyPlatformRotation(Quaternion rotation)
    {
        var magnitude = Quaternion.Dot(rotation, rotation);
        if (!balance || !float.IsFinite(magnitude) || magnitude is < 0.99f or > 1.01f)
            return;
        balance.ApplyRotation(rotation);
        PositionCradleRopes();
    }

    internal bool InteractionReady => interactionReady;

    internal bool IsNearControl(Vector3 position) => controlButton &&
        (controlButton.ClosestPoint(position) - position).sqrMagnitude <= 3.5f * 3.5f;

    internal bool IsInteractionRequested()
    {
        if (!controlButton || !interactionReady || !SemiFunc.InputDown(InputKey.Interact))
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
        if (ready)
            PlayCalibration();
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

    private BoxCollider SafeLoadArea(Transform frame, Vector3 size, float bottom, bool protectsImpacts = true)
    {
        // Stock safe areas use the Cart tag without a PhysGrabCart parent.
        var tag = Node(frame, protectsImpacts ? "Extraction drop protection" : "Frog safe area",
            new(0, bottom + size.y * 0.5f, 0)).gameObject;
        if (protectsImpacts)
            tag.tag = "Cart";
        var trigger = tag.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = size;
        safeLoadAreas.Add(trigger);
        ExtractionFrogSafety.AddArea(trigger);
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
        EndWarning();
        ReleaseQuantityTube();
        ReleaseBagGuide(carrierBag, carrierBagCollisions);
        ReleaseBagGuide(inspectionConveyorBag, inspectionBagCollisions);
        inspectionCartReturn?.Restore();
        foreach (var delivery in cartReturns)
            delivery.Restore();
        foreach (var area in safeLoadAreas)
            ExtractionFrogSafety.RemoveArea(area);
        if (drawerSlideMaterial)
            Object.Destroy(drawerSlideMaterial);
        if (valueSlideMaterial)
            Object.Destroy(valueSlideMaterial);
        foreach (var mesh in machineryMeshes)
            Object.Destroy(mesh);
        foreach (var texture in roomTextures)
            Object.Destroy(texture);
        foreach (var material in materials)
            Object.Destroy(material);
        foreach (var clip in clips)
            Object.Destroy(clip);
    }

}




