using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift : MonoBehaviour
{
    private const float CrankClaimTravel = 0.07f;
    private static readonly AccessTools.FieldRef<PhysGrabCart, List<PhysGrabObject>> CartContents =
        AccessTools.FieldRefAccess<PhysGrabCart, List<PhysGrabObject>>("itemsInCart");
    private static readonly HashSet<string> StockNames = LoadStockNames();

    private readonly List<Cargo> cargo = new();
    private readonly List<PhysGrabObject> overhangingCargo = new();
    private readonly List<Committed> committed = new();
    private readonly List<ValuableItem> committedItems = new();
    private readonly List<ValuableItem> drawerShipment = new();
    private BonusSettlement settlement = new();
    private readonly HashSet<int> scanned = new();
    private readonly HashSet<PhysGrabObject> inCart = new();
    private readonly Dictionary<int, PhysGrabObject> previousLoad = new();
    private Collider[] hits = new Collider[48];
    private LiftRoom room = null!;
    private ExtractionPlan plan;
    private RequirementProfile? requirementProfile;
    private float requirementRoll = 0.5f;
    private bool manual;
    private bool pressed;
    private bool expiringDiscovered;
    private bool inspectionDeparture;
    private bool departureWarning;
    private string? rejectedName;
    private float elapsed;
    private float stillTime;
    private float hatch;
    private float settleRetry;
    private int dollars;
    private bool loggedSettlementError;
    private Stage stage;
    private Stage displayedStage;
    private PhysGrabObject? latestLoadChange;
    private int pendingActor;
    private int requestingActor;
    private int requestedDrawer = -1;
    private int shipmentSequence;
    private int ownerActor;
    private float liftHeight;
    private string display = "";
    private bool shared;
    private bool scaledSettlement;
    private int[] tramActors = [];
    private readonly List<int> tramSettlements = new();
    private int[] carriedViews = [];
    private float[] carriedPositions = [];
    private int measuredDollars;
    private int tramCredit;
    private float crankingToClaim;
    private int crankingActor;
    private float crankTravel;
    private readonly Dictionary<int, RemoteCargo> remoteCargo = new();
    private LiftSnapshot? remoteDrawerMotion;
    private LiftSnapshot? observedDrawerLift;
    private float remoteDrawerSampleTime;
    private float remoteDrawerHeight;
    private int observedDrawerValue;

    internal LiftSnapshot Snapshot => new(liftHeight, hatch, (int)stage, ownerActor, display, carriedViews, carriedPositions);
    internal ManualExtractSnapshot ManualSnapshot => new(room.InteractionReady, measuredDollars,
        plan.Target, plan.Minimum, plan.Maximum, room.PlatformRotation, crankTravel);
    internal DrawerExtractSnapshot DrawerSnapshot => new(room.SeatedDrawerMask, room.ReadyDrawerMask,
        room.CompletedDrawerMask, room.ActiveDrawerSlot, room.ShippingDrawer, room.DrawerRecipeIds, room.DrawerRecipeKeys,
        room.GetDrawerHandoff(), Mathf.Max(dollars, committedItems.Sum(item => item.Dollars)));
    internal ExtractionKind Kind => plan.Kind;
    internal bool IsTram => plan.Kind == ExtractionKind.Expiring;
    internal bool UsesConfirmation => manual && Kind != ExtractionKind.ConveyorChutes;

    internal void SetNetworkTram(float deadline)
    {
        plan = plan with { Deadline = deadline };
        shared = true;
        Show(LoadText(default));
    }

    internal void SetNetworkThreshold(float required)
    {
        plan = ExtractionPlan.Weighted(required);
        shared = true;
        Show(plan.Display(default));
    }

    internal bool SetNetworkRequirement(float[] values)
    {
        var target = values[0];
        var minimum = values[1];
        var maximum = values[2];
        var condition = values[3];
        if (!float.IsFinite(target) || !float.IsFinite(minimum) || float.IsNaN(maximum) ||
            minimum < 0f || target < minimum || target > maximum || !float.IsFinite(condition) || condition is < 0f or > 1f)
            return false;
        plan = plan with { Target = target, Minimum = minimum, Maximum = maximum, MinimumCondition = condition };
        shared = true;
        room.ShowMeasuredValue(plan, default);
        Show(LoadText(default));
        return true;
    }

    internal void RequestSharedActivation(int actor, Vector3 position, int slot)
    {
        if (!shared || !manual || stage != Stage.Loading || requestingActor != 0)
            return;
        if (Kind == ExtractionKind.ConveyorChutes)
        {
            if (slot < 0 || slot >= room.TotalDrawers || (room.ReadyDrawerMask & (1 << slot)) == 0 ||
                !room.IsNearDrawerControl(slot, position) || !RivalsBridge.CanStartShipment(actor, shipmentSequence))
                return;
            requestedDrawer = slot;
        }
        else if (slot != -1 || !RivalsBridge.CanStart || !room.InteractionReady || !room.IsNearControl(position))
            return;
        requestingActor = actor;
    }

    internal void ApplyManualSnapshot(ManualExtractSnapshot snapshot)
    {
        room.SetInteractionReady(stage == Stage.Loading && snapshot.Ready);
        room.ApplyPlatformRotation(snapshot.Tilt);
        if (Kind == ExtractionKind.ValuePrecision && float.IsFinite(snapshot.Target) && float.IsFinite(snapshot.Lower) &&
            float.IsFinite(snapshot.Upper) && snapshot.Lower >= 0f && snapshot.Target >= snapshot.Lower &&
            snapshot.Target <= snapshot.Upper && snapshot.Dollars >= 0)
            room.ShowMeasuredValue(plan with { Target = snapshot.Target, Minimum = snapshot.Lower, Maximum = snapshot.Upper },
                new(0, 0f, snapshot.Dollars));
    }

    internal void ApplyDrawerSnapshot(DrawerExtractSnapshot snapshot)
    {
        room.ApplyDrawerState(snapshot.Seated, snapshot.Ready, snapshot.Completed, snapshot.Recipes, snapshot.RecipeKeys);
        room.ObserveDrawerHandoff(snapshot.Handoff, snapshot.Seated);
        observedDrawerValue = Mathf.Max(0, snapshot.ShipmentValue);
        room.ApplyDrawerAnimation(snapshot.Seated & room.AvailableDrawerMask, snapshot.ActiveSlot, snapshot.ActiveDrawer,
            remoteDrawerMotion.HasValue ? remoteDrawerHeight : liftHeight);
    }

    internal void ApplySnapshot(LiftSnapshot snapshot)
    {
        if (!shared || PhotonNetwork.IsMasterClient || snapshot.Stage is < 0 or > (int)Stage.Complete ||
            !float.IsFinite(snapshot.Height) || snapshot.Height is < 0f or > LiftRoom.Travel ||
            !float.IsFinite(snapshot.Hatch) || snapshot.Hatch is < 0f or > 1f || snapshot.Message.Length > 128)
            return;
        var remote = (Stage)snapshot.Stage;
        if (IsTram && displayedStage == Stage.Complete)
            return;
        if (displayedStage == Stage.Loading && remote != Stage.Loading)
        {
            if (IsTram)
                PlayDepartureWarning();
            else if (room.HasFreightDeck)
            {
                if (remote == Stage.Opening)
                    room.BeginWarningAt(snapshot.Hatch * LiftRoom.FreightWarningSeconds);
            }
            else if (remote is Stage.Opening or Stage.Ascending || Kind == ExtractionKind.Balanced)
                room.BeginWarning();
        }
        if (displayedStage == Stage.Opening && remote == Stage.Loading)
            room.CancelWarning();
        if (room.HasFreightDeck && remote == Stage.Ascending && displayedStage is Stage.Loading or Stage.Opening)
            room.BeginFreightMotion();
        if (room.HasFreightDeck && displayedStage == Stage.Opening && remote is Stage.Settling or Stage.Complete)
            room.EndWarning();
        if (displayedStage == Stage.Ascending && (remote is Stage.Settling or Stage.Complete) && Kind != ExtractionKind.ConveyorChutes)
            room.MotionEnded();
        if (remote == Stage.Complete && displayedStage != remote && Kind != ExtractionKind.ConveyorChutes)
            room.CompleteAudio();
        if (remote == Stage.Complete && hatch > 0f && snapshot.Hatch == 0f && !IsTram)
            room.LockHatch();
        displayedStage = stage = remote;
        hatch = snapshot.Hatch;
        if (room.HasFreightDeck && remote == Stage.Opening)
            elapsed = hatch * LiftRoom.FreightWarningSeconds;
        liftHeight = snapshot.Height;
        ownerActor = snapshot.Actor;
        display = snapshot.Message;
        if (Kind == ExtractionKind.ConveyorChutes)
            observedDrawerLift = snapshot;
        if (Kind == ExtractionKind.ConveyorChutes && remote == Stage.Ascending)
        {
            remoteDrawerMotion = snapshot;
            remoteDrawerSampleTime = Time.time;
            remoteDrawerHeight = Mathf.Max(remoteDrawerHeight, snapshot.Height);
            snapshot = snapshot with { Height = remoteDrawerHeight };
        }
        else
        {
            remoteDrawerMotion = null;
            remoteDrawerHeight = 0f;
        }
        if (Kind == ExtractionKind.Balanced)
            room.PlayCrankMovement(snapshot.Height);
        else
            room.Drive(remote == Stage.Ascending);
        room.Deck(snapshot.Height);
        room.Hatch(snapshot.Hatch);
        UpdateLoadBoundaryWarning();
        room.Markers(remote is Stage.Opening or Stage.Ascending ? 1.1f : 0.35f);
        if (remote is Stage.Ascending or Stage.Settling)
            MoveRemoteCargo(snapshot);
        else
            ReleaseRemoteCargo();
        room.Display(WithOwner(snapshot.Message), remote == Stage.Complete);
        if (IsTram && remote == Stage.Complete)
            room.RemoveExtraction();
    }

    internal void Configure(LiftRoom design, ExtractionPlan requirement, bool manual)
    {
        room = design;
        plan = requirement;
        this.manual = manual;
        hatch = Kind == ExtractionKind.Balanced ? 1f : 0f;
        room.ShowMeasuredValue(plan, default);
        Show(LoadText(default));
    }

    internal void SetRequirementProfile(RequirementProfile profile, ExtractionPlan initialPlan)
    {
        requirementProfile = profile;
        requirementRoll = profile.Roll;
        scaledSettlement = shared && RivalsLiftNetwork.ScaledSettlement;
        plan = initialPlan;
        room.ShowMeasuredValue(plan, default);
        Show(LoadText(default));
    }

    internal bool StartInspectionCountdown()
    {
        if (plan.Kind != ExtractionKind.Expiring || !float.IsPositiveInfinity(plan.Deadline) || stage != Stage.Loading)
            return false;
        inspectionDeparture = true;
        plan = plan with { Deadline = MissionClock.Elapsed + InspectionMode.TramCountdownSeconds };
        return true;
    }

    private void Update()
    {
        if (IsTram && shared && tramActors.Length == 0 && stage == Stage.Loading)
        {
            tramActors = RivalsBridge.TramCrewActors();
            if (tramActors.Length > 0)
                room.LabelTram(tramActors);
        }
        if (IsTram && stage == Stage.Loading && LevelGenerator.Instance && LevelGenerator.Instance.Generated)
        {
            room.OpenBoardingDoors(MissionClock.Elapsed);
            var warningLead = inspectionDeparture ? 3f : Plugin.Settings.Expiring.Warning;
            if (plan.Deadline - MissionClock.Elapsed <= warningLead)
                PlayDepartureWarning();
        }
        if (manual && stage == Stage.Loading)
        {
            var slot = Kind == ExtractionKind.ConveyorChutes ? room.ReadDrawerActivation() : -1;
            if (slot >= 0 || (Kind != ExtractionKind.ConveyorChutes && room.IsInteractionRequested()))
                TryActivate(slot);
        }

        if (plan.Kind == ExtractionKind.Expiring && !expiringDiscovered && Plugin.Settings.Expiring.Remote &&
            LevelGenerator.Instance && LevelGenerator.Instance.Generated && SemiFunc.PlayerGetLocal() is { } player && player &&
            InRoom(player.transform.position))
            expiringDiscovered = true;
    }

    internal void TryActivate(int slot)
    {
        if (!manual || stage != Stage.Loading)
            return;
        var drawer = Kind == ExtractionKind.ConveyorChutes;
        if (drawer ? slot < 0 || slot >= room.TotalDrawers : slot != -1)
            return;
        room.PlayButton(slot);
        if (drawer ? (room.ReadyDrawerMask & (1 << slot)) == 0 : !room.InteractionReady)
            return;
        if (shared)
            GetComponent<RivalsLiftNetwork>().RequestActivation(slot);
        else if (!pressed)
        {
            requestedDrawer = slot;
            pressed = true;
        }
    }

    private void OnGUI()
    {
        if (!expiringDiscovered || stage != Stage.Loading || !Plugin.Settings.Expiring.Remote ||
            SemiFunc.PlayerGetLocal() is not { } player || !player || InRoom(player.transform.position))
            return;
        GUI.Label(new Rect(Screen.width - 230f, 56f, 215f, 28f), float.IsPositiveInfinity(plan.Deadline)
            ? "Departure timer held" : $"Departs in {Countdown()}");
    }

    private bool InRoom(Vector3 position)
    {
        var local = transform.InverseTransformPoint(position);
        return Mathf.Abs(local.x) < LiftRoom.RoomWidth / 2f && Mathf.Abs(local.z) < LiftRoom.RoomWidth / 2f &&
            local.y is > -0.3f and < 4.8f;
    }

    private void FixedUpdate()
    {
        if (!LevelGenerator.Instance || !LevelGenerator.Instance.Generated)
            return;
        var delta = Time.fixedDeltaTime;
        if (SemiFunc.IsMultiplayer() && (!shared || !PhotonNetwork.IsMasterClient || !RivalsBridge.OwnsAuthority))
        {
            if (shared && Kind == ExtractionKind.Gilded)
                room.UpdateGildedIntake(GildedStrength(), delta, authoritative: false);
            if (shared && Kind == ExtractionKind.ConveyorChutes)
            {
                room.SetConveyorOutlet(stage is Stage.Ascending or Stage.Settling, delta);
                if (remoteDrawerMotion is { } motion)
                {
                    // Advance the visual feed between host packets, then wait if the host falls behind.
                    var ahead = Mathf.Clamp(Time.time - remoteDrawerSampleTime, 0f, 0.16f);
                    var next = motion.Height + LiftRoom.Travel * ahead / room.DrawerShipmentDuration;
                    remoteDrawerHeight = Mathf.Clamp(next, remoteDrawerHeight, LiftRoom.Travel);
                    room.Deck(remoteDrawerHeight);
                    MoveRemoteCargo(motion with { Height = remoteDrawerHeight });
                }
            }
            return;
        }
        if (Kind == ExtractionKind.ConveyorChutes && room.RestoreObservedDrawers())
            ResumeSharedDrawerShipment();
        UpdateShaftReturns();
        switch (stage)
        {
            case Stage.Loading:
            case Stage.Opening:
                UpdateLoad(delta);
                break;
            case Stage.Ascending:
                Rise(delta);
                break;
            case Stage.Settling:
                Settle(delta);
                break;
            case Stage.Complete:
                if (Kind == ExtractionKind.Balanced)
                {
                    room.UpdateBalance(delta);
                    if (liftHeight > 0f)
                    {
                        MoveBalanced(room.SupportedPlatformMass);
                        break;
                    }
                }
                if (!CloseShaft(delta))
                    break;
                if (Kind == ExtractionKind.ConveyorChutes)
                {
                    room.SetConveyorOutlet(false, delta);
                    room.UpdateDrawers();
                    break;
                }
                room.LockHatch();
                enabled = false;
                break;
        }
        UpdateLoadBoundaryWarning();
    }

    private void UpdateLoadBoundaryWarning() => room.SetLoadBoundaryWarning(stage == Stage.Opening ||
        Kind == ExtractionKind.Balanced && (stage == Stage.Settling || stage == Stage.Loading && liftHeight > 0f));

    private void UpdateLoad(float delta)
    {
        CalibrateRequirement();
        if (plan.Kind == ExtractionKind.ConveyorChutes)
        {
            UpdateSwitchback(delta);
            return;
        }
        if (Kind == ExtractionKind.Balanced)
        {
            UpdateBalanced(delta);
            return;
        }
        var expiring = plan.Kind == ExtractionKind.Expiring;
        var freight = room.HasFreightDeck;
        var due = expiring && MissionClock.Elapsed >= plan.Deadline;
        Scan(out var load, out var clear, out var still, timed: expiring,
            frame: expiring ? room.TramFrame(LiftRoom.SoloCarriage) : null);
        room.ShowMeasuredValue(plan, load);
        measuredDollars = load.Dollars;
        var qualified = (clear || Kind == ExtractionKind.Gilded) && plan.Ready(load);
        var same = previousLoad.Count == cargo.Count && cargo.All(item => previousLoad.ContainsKey(item.Id));
        if (shared && !manual && !expiring)
        {
            if (!same)
                latestLoadChange = cargo.Count > 0 ? FindAutomaticLoadChange() : null;
            if (!qualified)
                pendingActor = 0;
            else if (pendingActor == 0 || !same && !cargo.Any(item => previousLoad.ContainsKey(item.Id)))
            {
                pendingActor = latestLoadChange ? RivalsBridge.Actor(latestLoadChange!) : 0;
                if (pendingActor == 0)
                    pendingActor = cargo.OrderByDescending(item => item.Id).Select(item => RivalsBridge.Actor(item.Item.Physical))
                        .FirstOrDefault(actor => actor > 0);
            }
        }
        if (!same)
        {
            previousLoad.Clear();
            foreach (var item in cargo)
                previousLoad[item.Id] = item.Item.Physical;
        }

        var ready = qualified && still && same &&
            (!shared || RivalsBridge.CanStart && (manual || ownerActor > 0 || pendingActor > 0));
        if (due)
        {
            if (shared)
                ReserveTramShipments();
            // Capture the deadline load before beginning the warning animation.
            if (Commit())
            {
                PlayDepartureWarning();
                hatch = 1f;
                room.Hatch(hatch);
                Rise(delta);
            }
            return;
        }
        if (ready)
            stillTime += delta;
        else
        {
            if (stage == Stage.Opening)
                room.CancelWarning();
            stillTime = 0f;
            ownerActor = 0;
            stage = Stage.Loading;
        }
        room.SetInteractionReady(manual && stage == Stage.Loading && ready && stillTime >= 0.2f && (!freight || hatch == 0f));

        if (stage == Stage.Loading)
        {
            var shaftClosed = CloseShaft(delta);
            room.Markers(0.32f);
            Show(clear || expiring || Kind == ExtractionKind.Gilded ? LoadText(load) : $"CLEAR DECK\n{LoadText(load)}");
            if (freight && !shaftClosed)
                return;
            var requested = TakeActivation(out var actor);
            if (expiring || stillTime < (manual ? 0.2f : 0.85f) || (manual && !requested))
                return;
            ownerActor = manual ? actor : pendingActor;
            room.BeginWarning();
            stage = Stage.Opening;
            elapsed = 0f;
            if (freight)
            {
                Show($"STEP BACK · 3\n{LoadText(load)}");
                return;
            }
        }

        elapsed += delta;
        hatch = freight ? Mathf.Clamp01(elapsed / LiftRoom.FreightWarningSeconds) : Mathf.MoveTowards(hatch, 1f, delta / 1.2f);
        room.Hatch(hatch);
        room.Markers(0.55f + 0.95f * Mathf.PingPong(elapsed * 4f, 1f));
        var warning = freight ? $"STEP BACK · {Mathf.Max(1, Mathf.CeilToInt(LiftRoom.FreightWarningSeconds - elapsed))}" : "STEP BACK";
        Show($"{warning}\n{LoadText(load)}");
        if (hatch < 1f)
            return;

        if (Commit())
        {
            if (freight)
                room.BeginFreightMotion();
            Rise(delta);
        }
        else
            room.CancelWarning();
    }

    private PhysGrabObject? FindAutomaticLoadChange()
    {
        foreach (var item in cargo.OrderByDescending(item => item.Id))
            if (!previousLoad.ContainsKey(item.Id) && RivalsBridge.Actor(item.Item.Physical) > 0)
                return item.Item.Physical;

        // Removing an item can bring an overloaded precision platform back into range.
        foreach (var prior in previousLoad.OrderByDescending(item => item.Key))
            if (prior.Value && !cargo.Any(item => item.Id == prior.Key) && RivalsBridge.Actor(prior.Value) > 0)
                return prior.Value;
        return null;
    }

    private void PlayDepartureWarning()
    {
        if (departureWarning)
            return;
        departureWarning = true;
        room.BeginWarning();
    }

    private void UpdateBalanced(float delta)
    {
        room.UpdateBalance(delta);
        Scan(out var load, out _, out _, timed: false);
        if (liftHeight >= LiftRoom.Travel && room.PlatformHeight >= room.ShaftRise(LiftRoom.Travel) - 0.015f && plan.Ready(load) &&
            (!shared || ownerActor > 0 && RivalsBridge.CanStart) && Commit())
        {
            crankTravel = 0f;
            room.BeginWarning();
            stage = Stage.Settling;
            Show("UNLOADING");
            return;
        }

        var previousHeight = liftHeight;
        var input = MoveBalanced(room.SupportedPlatformMass);
        if (shared && liftHeight == 0f)
        {
            ownerActor = 0;
            crankingActor = 0;
            crankingToClaim = 0f;
        }
        else if (shared && ownerActor == 0 && input.Actor > 0)
        {
            if (crankingActor != input.Actor)
            {
                crankingActor = input.Actor;
                crankingToClaim = 0f;
            }
            crankingToClaim += liftHeight - previousHeight;
            if (crankingToClaim >= CrankClaimTravel)
                ownerActor = input.Actor;
        }
        var travel = Mathf.FloorToInt(liftHeight / LiftRoom.Travel * 100f);
        Show($"{LoadText(load)}\n{(liftHeight < previousHeight ? "UNWINDING" : "CRANK CLOCKWISE")} · {travel}%");
    }

    private LiftRoom.CrankInput MoveBalanced(float mass)
    {
        var input = room.AdvanceCrank(liftHeight, mass, shared);
        crankTravel = input.Height - liftHeight;
        room.PlayCrankMovement(input.Height);
        room.Deck(input.Height);
        if (input.BottomImpactSpeed > 0f)
            room.JoltCradleCargo(input.BottomImpactSpeed);
        liftHeight = input.Height;
        return input;
    }

    private bool TakeActivation(out int actor)
    {
        actor = requestingActor;
        requestingActor = 0;
        var requested = shared ? actor > 0 : pressed;
        pressed = false;
        return requested;
    }

    private void ReserveTramShipments()
    {
        var reserved = new List<Cargo>();
        for (var i = 0; i < tramActors.Length && i < room.TramCarCount; i++)
        {
            var actor = tramActors[i];
            if (actor <= 0)
                continue;
            Scan(out _, out _, out _, timed: true, frame: room.TramFrame(i));
            if (cargo.Count == 0)
                continue;
            var views = cargo.Select(item => item.Id).ToArray();
            var values = cargo.Select(item => item.Item.Dollars).ToArray();
            if (!(scaledSettlement ? RivalsBridge.ReserveTramScaled(actor, views, values, PayoutBasisPoints)
                : RivalsBridge.ReserveTram(actor, views, values)))
                continue;
            tramSettlements.Add(actor);
            tramCredit += SharedCredit(values.Sum(value => (long)value));
            reserved.AddRange(cargo);
        }
        cargo.Clear();
        cargo.AddRange(reserved);
    }

    private void UpdateSwitchback(float delta)
    {
        room.SetConveyorOutlet(false, delta);
        room.UpdateDrawers();
        var available = room.AvailableDrawerMask;
        var completed = room.CompletedDrawerMask;
        var status = !room.DrawerRecipesInitialized ? "ASSIGNING ON FIRST OPEN" : available == 0 ? "NO ELIGIBLE VALUABLE PAIRS" :
            $"{CountDrawers(completed)} / {CountDrawers(available)} DRAWERS SENT\n{plan.PayoutMultiplier:0.##}× PAYOUT";
        Show(room.DrawerRejection is { } rejection ? $"{status}\n{rejection}" : status);

        var slot = requestedDrawer;
        requestedDrawer = -1;
        var requested = TakeActivation(out var actor);
        if (!requested)
            return;
        drawerShipment.Clear();
        if (!room.TryReadReadyDrawer(slot, drawerShipment))
            return;
        cargo.Clear();
        foreach (var item in drawerShipment)
        {
            var id = CargoId(item);
            if (!CanExtractCargo(item, id))
                return;
            cargo.Add(new Cargo(id, item));
        }

        var previousOwner = ownerActor;
        ownerActor = actor;
        if (!Commit())
        {
            ownerActor = previousOwner;
            return;
        }
        room.StartDrawerShipment(slot);
        room.BeginWarning();
        Rise(delta);
    }

    private int CountDrawers(int mask) => Enumerable.Range(0, room.TotalDrawers).Count(slot => (mask & (1 << slot)) != 0);

    private bool Commit()
    {
        var sharedReady = !shared || IsTram || (Kind == ExtractionKind.Gilded
            ? cargo.Count <= MaximumSharedGildedCargo && (!scaledSettlement || RivalsBridge.CanStartShipment(ownerActor, shipmentSequence))
            : ReserveCrewShipment(cargo, ownerActor));
        if (!sharedReady)
        {
            stillTime = 0f;
            ownerActor = 0;
            pendingActor = 0;
            stage = Stage.Loading;
            return false;
        }

        CaptureHeadCargo();

        // The current scan and first movement share a physics tick.
        foreach (var item in cargo)
            HoldCargo(item);
        if (shared)
        {
            // Clients reconstruct absolute cargo positions by adding the lift travel to the packet origin.
            var origin = Kind == ExtractionKind.Balanced ? transform.up * room.ShaftRise(liftHeight) : Vector3.zero;
            carriedViews = committed.Select(item => item.Cargo.Id).Concat(recovery.Select(item => item.ViewId)).ToArray();
            carriedPositions = committed.Select(item => item.Position - origin).Concat(recovery.Select(item => item.Position - origin))
                .SelectMany(position => new[] { position.x, position.y, position.z }).ToArray();
        }

        // The lift can move once its in-bounds cargo qualifies. An item crossing the rim
        // is struck by the mechanism without being counted, reserved, or paid out.
        foreach (var physical in overhangingCargo)
            if (physical)
                physical.DestroyPhysGrabObject();
        overhangingCargo.Clear();

        stage = Stage.Ascending;
        Show(plan.Kind switch { ExtractionKind.Expiring => "DEPARTING", ExtractionKind.Balanced => "UNLOADING", ExtractionKind.Gilded => "INTAKE ACTIVE",
            ExtractionKind.ConveyorChutes => "CONVEYING", _ => "LIFTING ↑" });
        room.Drive(Kind != ExtractionKind.Balanced);
        elapsed = 0f;
        room.SetInteractionReady(false);
        return true;
    }

    private int PayoutBasisPoints => Mathf.RoundToInt(Mathf.Clamp(plan.PayoutMultiplier, 0f, 20f) * 10_000f);

    private int SharedCredit(long rawDollars) => (int)Math.Min(int.MaxValue,
        rawDollars * (scaledSettlement ? PayoutBasisPoints : 10_000L) / 10_000_000L);

    private void HoldCargo(Cargo item, bool atIntake = false)
    {
        var physical = item.Item.Physical;
        var body = physical.rb;
        committed.Add(new Committed(item, body.position, body.isKinematic, body.detectCollisions, committed.Count, atIntake));
        committedItems.Add(item.Item);
        ExtractionFrogSafety.Commit(physical);
        physical.OverrideGrabDisable(2f);
        body.isKinematic = true;
        body.detectCollisions = false;
    }

    private bool ReserveCrewShipment(IReadOnlyList<Cargo> contents, int actor)
    {
        var views = contents.Select(item => item.Id).ToArray();
        var values = contents.Select(item => item.Item.Dollars).ToArray();
        return scaledSettlement ? RivalsBridge.ReserveShipment(actor, shipmentSequence, views, values, PayoutBasisPoints)
            : RivalsBridge.Reserve(actor, views, values);
    }

    private void Scan(out LoadSummary load, out bool clear, out bool still, bool timed, Transform? frame = null)
    {
        cargo.Clear();
        overhangingCargo.Clear();
        scanned.Clear();
        inCart.Clear();
        var mass = 0f;
        var value = 0L;
        var rejected = 0;
        rejectedName = null;
        clear = true;
        still = true;
        var deck = frame ? frame! : room.LoadFrame;
        var half = room.LoadSize * 0.5f;
        // Start close to the deck so thin valuables still register when lying flat.
        var floorClearance = timed || Kind == ExtractionKind.Balanced ? 0.075f : 0.005f;
        var center = deck.TransformPoint(new Vector3(0, half.y + floorClearance, 0));
        var count = Physics.OverlapBoxNonAlloc(center, half, hits, deck.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        while (count == hits.Length)
        {
            hits = new Collider[hits.Length * 2];
            count = Physics.OverlapBoxNonAlloc(center, half, hits, deck.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        }
        for (var i = 0; i < count; i++)
        {
            var cart = hits[i].GetComponentInParent<PhysGrabCart>();
            if (cart && CartContents(cart) is { } contents)
                inCart.UnionWith(contents);
        }

        for (var i = 0; i < count; i++)
        {
            var contact = hits[i];
            if (!contact || contact.transform.IsChildOf(transform))
                continue;

            var physical = contact.GetComponentInParent<PhysGrabObject>();
            if ((physical && physical.GetComponent<PlayerDeathHead>()) || IsSemibotCollider(contact))
                continue;
            if (!physical || !ValuableData.TryRead(physical, out var item) || inCart.Contains(physical) ||
                (plan.Kind == ExtractionKind.Weighted && !IsStock(item.Valuable.name)) ||
                (plan.Kind is ExtractionKind.Weighted or ExtractionKind.WeightPrecision && item.Mass <= 0f))
            {
                clear = false;
                continue;
            }

            var id = CargoId(item);
            if (!CanExtractCargo(item, id))
            {
                clear = false;
                continue;
            }
            if (!scanned.Add(id))
                continue;
            var body = physical.rb;
            if (!Fits(body, deck, out var overhang))
            {
                if (overhang && (room.HasFreightDeck || Kind == ExtractionKind.Balanced))
                    overhangingCargo.Add(physical);
                else
                    clear = false;
                continue;
            }
            if ((timed && (physical.grabbed || physical.grabbedLocal || body.isKinematic)) ||
                (Kind == ExtractionKind.Balanced && (physical.grabbed || physical.grabbedLocal || !room.PlatformSupports(body))))
            {
                clear = false;
                continue;
            }

            if (plan.Kind == ExtractionKind.Gilded && item.Condition < plan.MinimumCondition)
            {
                rejected++;
                rejectedName ??= item.Valuable.name.Replace("Valuable ", "").Replace("(Clone)", "").Trim();
                continue;
            }

            still &= !physical.grabbed && !physical.grabbedLocal && !body.isKinematic &&
                     body.linearVelocity.sqrMagnitude <= 0.0256f && body.angularVelocity.sqrMagnitude <= 0.0625f;
            mass += item.Mass;
            value += item.Dollars;
            cargo.Add(new Cargo(id, item));
        }
        load = new(cargo.Count, mass, (int)Math.Min(int.MaxValue, value), rejected);
    }

    private bool Fits(Rigidbody body, Transform deck, out bool overhang)
    {
        // Project box shapes directly so angled cargo and the tilted cradle are checked against the visible rim.
        var colliders = body.GetComponentsInChildren<Collider>();
        var half = room.LoadSize * 0.5f;
        var balanced = Kind == ExtractionKind.Balanced;
        var checkBoxOrientation = balanced || room.HasFreightDeck;
        var fitsHeight = true;
        var crossesRim = false;
        foreach (var collider in colliders)
        {
            if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody != body)
                continue;
            var bounds = collider.bounds;
            var center = deck.InverseTransformPoint(checkBoxOrientation && collider is BoxCollider box
                ? box.transform.TransformPoint(box.center) : bounds.center);
            var extents = checkBoxOrientation && collider is BoxCollider oriented
                ? new Vector3(BoxExtent(deck.right, oriented), BoxExtent(deck.up, oriented), BoxExtent(deck.forward, oriented))
                : new Vector3(ProjectedExtent(deck.right, bounds.extents), ProjectedExtent(deck.up, bounds.extents),
                    ProjectedExtent(deck.forward, bounds.extents));
            crossesRim |= Mathf.Abs(center.x) + extents.x > half.x || Mathf.Abs(center.z) + extents.z > half.z;
            fitsHeight &= center.y + extents.y <= room.LoadSize.y && center.y - extents.y >= (balanced ? -0.32f : -0.14f);
        }
        overhang = fitsHeight && crossesRim;
        return fitsHeight && !crossesRim;
    }

    private static float BoxExtent(Vector3 axis, BoxCollider box)
    {
        var pivot = box.transform;
        return 0.5f * (Mathf.Abs(Vector3.Dot(axis, pivot.TransformVector(Vector3.right * box.size.x))) +
            Mathf.Abs(Vector3.Dot(axis, pivot.TransformVector(Vector3.up * box.size.y))) +
            Mathf.Abs(Vector3.Dot(axis, pivot.TransformVector(Vector3.forward * box.size.z))));
    }

    private static float ProjectedExtent(Vector3 axis, Vector3 extents) =>
        Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z;

    private void Rise(float delta)
    {
        var duration = Kind switch
        {
            ExtractionKind.Expiring => 4.8f,
            ExtractionKind.Gilded => LiftRoom.GildedAscentSeconds,
            ExtractionKind.ConveyorChutes => room.DrawerShipmentDuration,
            _ => 7.4f
        };
        var height = room.HasFreightDeck ? AdvanceFreight(delta) : TimedHeight(delta, duration);
        liftHeight = height;
        room.Deck(height);
        room.Markers(1.1f);
        if (Kind == ExtractionKind.ConveyorChutes)
        {
            room.SetConveyorOutlet(true, delta);
            if (height >= LiftRoom.Travel * 0.55f)
                KillConveyorOccupants();
        }
        if (Kind == ExtractionKind.Gilded)
        {
            room.UpdateGildedIntake(GildedStrength(), delta, authoritative: true);
            CaptureGildedArrivals();
        }
        for (var i = 0; i < committed.Count; i++)
        {
            var item = committed[i];
            var physical = item.Cargo.Item.Physical;
            if (!physical || !physical.rb)
                continue;
            physical.OverrideGrabDisable(2f);
            if (!item.AtIntake)
                physical.rb.position = room.CargoPosition(item.Position, height, item.Order);
        }
        MoveHeadCargo(height);
        if (height < LiftRoom.Travel)
            return;
        DischargeFreightRiders();
        room.Drive(false);
        room.MotionEnded();
        stage = Stage.Settling;
        if (Kind == ExtractionKind.Gilded)
            room.UpdateGildedIntake(0f, delta, authoritative: true);
        Show("UNLOADING");
    }

    private float GildedStrength() => stage == Stage.Ascending ? 0.35f + 0.65f * Mathf.Clamp01(liftHeight / 0.49f) : 0f;

    private float AdvanceFreight(float delta)
    {
        var motion = FreightMotion.For(Kind);
        elapsed = Mathf.Min(elapsed + delta, motion.Duration);
        return LiftRoom.Travel * motion.Progress(elapsed);
    }

    private float TimedHeight(float delta, float duration)
    {
        elapsed = Mathf.Min(elapsed + delta, duration);
        if (elapsed >= duration)
            return LiftRoom.Travel;
        return Kind is ExtractionKind.Expiring or ExtractionKind.ConveyorChutes ? LiftRoom.Travel * elapsed / duration
            : Mathf.SmoothStep(0f, LiftRoom.Travel, elapsed / duration);
    }

    private void Settle(float delta)
    {
        settleRetry -= delta;
        if (settleRetry > 0 || !PunManager.instance || !StatsManager.instance)
            return;
        try
        {
            if (!SettleRevival(delta))
                return;
            if (shared && Kind == ExtractionKind.Gilded && !ReserveGildedIntake())
                return;
            int credit;
            if (shared)
            {
                foreach (var item in committed)
                {
                    var physical = item.Cargo.Item.Physical;
                    if (item.Removed || !physical)
                        continue;
                    physical.DestroyPhysGrabObject();
                    item.Removed = true;
                    dollars += item.Cargo.Item.Dollars;
                }
                if (!CompleteCrewShipment())
                {
                    settleRetry = 0.12f;
                    return;
                }
                credit = IsTram ? tramCredit : SharedCredit(dollars);
            }
            else
            {
                if (!settlement.TryComplete(committedItems, plan.PayoutMultiplier))
                {
                    settleRetry = 0.5f;
                    return;
                }
                credit = settlement.Credit;
            }

            var rawDollars = shared ? dollars : settlement.Dollars;
            stage = Stage.Complete;
            foreach (var item in committedItems)
                ExtractionFrogSafety.Release(item.Physical);
            committed.Clear();
            committedItems.Clear();
            carriedViews = [];
            carriedPositions = [];
            room.Markers(0.35f);
            Show(IsTram && shared ? "DEPARTED" : $"EXTRACTED\n+${credit}K", success: true);
            room.CompleteAudio();
            if (plan.Kind == ExtractionKind.Expiring)
            {
                enabled = false;
                room.RemoveExtraction();
            }
            if (Kind == ExtractionKind.ConveyorChutes)
            {
                room.FinishDrawerShipment();
                shipmentSequence++;
                if (room.CompletedDrawerMask != room.AvailableDrawerMask)
                {
                    liftHeight = 0f;
                    dollars = 0;
                    settlement = new BonusSettlement();
                    stage = Stage.Loading;
                }
            }
            Plugin.Log.LogInfo($"Settled {Kind} cargo valued at ${rawDollars}, credit {credit}K.");
        }
        catch (Exception error)
        {
            if (!loggedSettlementError)
            {
                Plugin.Log.LogError($"Lift settlement will retry: {error}");
                loggedSettlementError = true;
            }
            settleRetry = 0.5f;
        }
    }

    private bool CompleteCrewShipment() => IsTram ? tramSettlements.All(RivalsBridge.CompleteTram)
        : scaledSettlement ? RivalsBridge.CompleteShipment(shipmentSequence) : RivalsBridge.Complete();

    private int CargoId(ValuableItem item) => shared ? item.Physical.GetComponent<PhotonView>()?.ViewID ?? 0 : item.Physical.GetInstanceID();

    private bool CanExtractCargo(ValuableItem item, int id) => !shared || id > 0 && item.Dollars > 0 && !RivalsBridge.IsClaimed(id);

    private void Show(string text, bool success = false)
    {
        display = text;
        room.Display(WithOwner(text), success);
    }

    private string WithOwner(string text) => (shared && (stage != Stage.Loading || Kind is ExtractionKind.ConveyorChutes or ExtractionKind.Balanced)
        ? RivalsBridge.CrewSide(ownerActor) : 0) switch
    {
        1 => text + "\nYOUR CREW",
        2 => text + "\nRIVAL CREW",
        _ => text
    };

    private string LoadText(LoadSummary load)
    {
        if (plan.Kind == ExtractionKind.ConveyorChutes)
            return "ASSIGNING ON FIRST OPEN";
        if (plan.Kind == ExtractionKind.Expiring)
            return float.IsPositiveInfinity(plan.Deadline) ? $"INSPECTION HOLD\n{plan.Format(load.Dollars)} LOADED"
                : $"DEPARTS IN {Countdown()}\n{plan.Format(load.Dollars)} LOADED";
        return plan.Display(load, rejectedName is { Length: > 0 } name ? name[..Math.Min(name.Length, 24)] : null);
    }

    private string Countdown()
    {
        if (float.IsPositiveInfinity(plan.Deadline))
            return "HELD";
        var seconds = Mathf.CeilToInt(Mathf.Max(0, plan.Deadline - MissionClock.Elapsed));
        return FormattableString.Invariant($"{seconds / 60:00}:{seconds % 60:00}");
    }

    private void CalibrateRequirement()
    {
        if (requirementProfile is not { } profile)
            return;
        if (!StandardExtractions.TryGetQuotaShare(out var quota) && MissionClock.Elapsed < 2f)
            return;
        requirementProfile = null;
        plan = Plugin.Settings.MakePlan(plan.Kind, profile with { QuotaPerPoint = quota > 0f ? quota : profile.QuotaPerPoint }) with { Deadline = plan.Deadline };
        if (plan.Kind is not (ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision))
            return;

        var available = new List<LoadSummary>();
        foreach (var valuable in FindObjectsByType<ValuableObject>(FindObjectsSortMode.InstanceID))
        {
            if (!valuable || valuable.gameObject.scene != gameObject.scene ||
                !valuable.TryGetComponent<PhysGrabObject>(out var physical) || !ValuableData.TryRead(physical, out var item) ||
                !CanExtractCargo(item, CargoId(item)))
                continue;
            available.Add(new LoadSummary(1, item.Mass, item.Dollars));
        }
        if (PrecisionAnchors.FindNear(plan, available) is { } best)
            plan = Plugin.Settings.WithPrecisionTarget(plan, best);
    }

    private static bool IsStock(string name)
    {
        const string suffix = "(Clone)";
        return StockNames.Contains(name.EndsWith(suffix, StringComparison.Ordinal)
            ? name.Substring(0, name.Length - suffix.Length).TrimEnd() : name);
    }

    private static HashSet<string> LoadStockNames()
    {
        using var stream = typeof(CargoLift).Assembly.GetManifestResourceStream("MoreExtractTypes.StockValuables.txt")
            ?? throw new InvalidOperationException("Missing stock valuable names.");
        using var reader = new StreamReader(stream);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.ReadLine() is { } line)
        {
            if (!string.IsNullOrWhiteSpace(line))
                names.Add(line);
        }
        return names;
    }

    private void MoveRemoteCargo(LiftSnapshot snapshot)
    {
        if (snapshot.Views.Length > 256 || snapshot.Positions.Length != snapshot.Views.Length * 3)
            return;
        for (var i = 0; i < snapshot.Views.Length; i++)
        {
            var id = snapshot.Views[i];
            if (!remoteCargo.TryGetValue(id, out var cargo))
            {
                var view = PhotonView.Find(id);
                if (!view || view.gameObject.scene != gameObject.scene ||
                    !(view.GetComponent<ValuableObject>() || view.GetComponent<PlayerDeathHead>()) ||
                    !view.TryGetComponent<PhysGrabObject>(out var physical) || !physical.rb)
                    continue;
                cargo = new RemoteCargo(physical, physical.rb.isKinematic, physical.rb.detectCollisions);
                remoteCargo.Add(id, cargo);
                ExtractionFrogSafety.Commit(physical);
            }
            if (!cargo.Physical || !cargo.Physical.rb)
                continue;
            var position = new Vector3(snapshot.Positions[i * 3], snapshot.Positions[i * 3 + 1], snapshot.Positions[i * 3 + 2]);
            if (!float.IsFinite(position.sqrMagnitude) || (transform.InverseTransformPoint(position)).sqrMagnitude > 130f)
                continue;
            var body = cargo.Physical.rb;
            cargo.Physical.OverrideGrabDisable(0.6f);
            body.isKinematic = true;
            body.detectCollisions = false;
            if (Kind != ExtractionKind.ConveyorChutes || !cargo.Physical.GetComponent<PlayerDeathHead>())
                body.position = room.CargoPosition(position, snapshot.Height, i);
        }
    }

    private void ReleaseRemoteCargo()
    {
        foreach (var cargo in remoteCargo.Values)
        {
            ExtractionFrogSafety.Release(cargo.Physical);
            if (!cargo.Physical || !cargo.Physical.rb)
                continue;
            cargo.Physical.rb.detectCollisions = cargo.DetectCollisions;
            cargo.Physical.rb.isKinematic = cargo.WasKinematic;
        }
        remoteCargo.Clear();
    }

    private void OnDestroy()
    {
        ReleaseRemoteCargo();
        ReleaseRecovery();
        for (var i = 0; i < committed.Count; i++)
        {
            var item = committed[i];
            var physical = item.Cargo.Item.Physical;
            ExtractionFrogSafety.Release(physical);
            if (item.Removed || (!shared && i < settlement.ConsumedCount) || !physical || !physical.rb)
                continue;
            var body = physical.rb;
            body.position = item.Position;
            body.detectCollisions = item.DetectCollisions;
            body.isKinematic = item.WasKinematic;
        }
    }

    private enum Stage { Loading, Opening, Ascending, Settling, Complete }
    private readonly record struct Cargo(int Id, ValuableItem Item);
    private readonly record struct RemoteCargo(PhysGrabObject Physical, bool WasKinematic, bool DetectCollisions);

    private sealed class Committed(Cargo cargo, Vector3 position, bool wasKinematic, bool detectCollisions, int order, bool atIntake = false)
    {
        internal Cargo Cargo { get; } = cargo;
        internal Vector3 Position { get; } = position;
        internal bool WasKinematic { get; } = wasKinematic;
        internal bool DetectCollisions { get; } = detectCollisions;
        internal int Order { get; } = order;
        internal bool AtIntake { get; } = atIntake;
        internal bool Removed { get; set; }
    }
}


