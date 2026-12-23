using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift : MonoBehaviour
{
    private const float CrankClaimTravel = 0.07f;
    private const float CradleCargoBottom = -0.32f;
    private const float FreightCargoBottom = -0.06f;
    private static readonly HashSet<string> StockNames = LoadStockNames();

    private readonly List<Cargo> cargo = new();
    private readonly List<Committed> committed = new();
    private readonly List<ValuableItem> committedItems = new();
    private readonly HashSet<int> arrived = new();
    private readonly List<ValuableItem> drawerShipment = new();
    private BonusSettlement settlement = new();
    private readonly HashSet<int> scanned = new();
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
    private float dischargeTime;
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
    private int unloadedCars;
    private float crankingToClaim;
    private int crankingActor;
    private readonly Dictionary<int, RemoteCargo> remoteCargo = new();
    private LiftSnapshot? remoteDrawerMotion;
    private LiftSnapshot? observedDrawerLift;
    private float remoteDrawerSampleTime;
    private float remoteDrawerHeight;
    private int observedFeedSlot = -1;

    internal LiftSnapshot Snapshot => Kind == ExtractionKind.ConveyorChutes ? ConveyorLiftSnapshot() : new(room.ReturnedDeck ? room.ReturnDeckHeight : liftHeight,
        room.ReturnedDeck ? room.ReturnHatch : hatch, (int)stage, ownerActor, display, carriedViews, carriedPositions, room.ReturnedDeck);
    // Each variant reuses an otherwise unused readout field without expanding the packet.
    internal ManualExtractSnapshot ManualSnapshot => new(room.InteractionReady,
        Kind == ExtractionKind.Balanced ? room.BalancedReadoutGoal : measuredDollars,
        plan.Target, plan.Minimum, plan.Maximum, room.PlatformRotation,
        room.WeightReadoutMass, Kind == ExtractionKind.Balanced ? measuredDollars : 0);
    internal DrawerExtractSnapshot DrawerSnapshot => new(room.SeatedDrawerMask, room.ReadyDrawerMask,
        room.CompletedDrawerMask, room.ActiveDrawerSlot, room.ShippingDrawer, room.DrawerRecipeIds, room.DrawerRecipeKeys,
        room.GetDrawerHandoff(), EncodeDrawerFlights(), EncodeDrawerLedger());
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
        if (!shared || !manual || (Kind != ExtractionKind.ConveyorChutes && stage != Stage.Loading) || requestingActor != 0)
            return;
        if (Kind == ExtractionKind.ConveyorChutes)
        {
            if (slot < 0 || slot >= room.TotalDrawers || !ConveyorCanAccept(actor, slot) ||
                !room.IsNearDrawerControl(slot, position))
                return;
            requestedDrawer = slot;
        }
        else if (slot != -1 || (requiredRoom ? !MeetsCrewQuota(actor, measuredDollars) : !RivalsBridge.CanStart) ||
            !room.InteractionReady || !room.IsNearControl(position))
            return;
        requestingActor = actor;
    }

    internal void ApplyManualSnapshot(ManualExtractSnapshot snapshot)
    {
        room.SetInteractionReady(stage == Stage.Loading && snapshot.Ready);
        room.ApplyPlatformRotation(snapshot.Tilt);
        if (Kind == ExtractionKind.Balanced)
            room.DisplayBalancedLoad(Math.Max(0, snapshot.Dollars), Math.Max(0, snapshot.BalancedDollars));
        else if (Kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision &&
            float.IsFinite(snapshot.Target) && float.IsFinite(snapshot.Lower) &&
            float.IsFinite(snapshot.Upper) && snapshot.Lower >= 0f && snapshot.Target >= snapshot.Lower &&
            snapshot.Target <= snapshot.Upper && snapshot.Dollars >= 0)
        {
            var updated = plan with { Target = snapshot.Target, Minimum = snapshot.Lower, Maximum = snapshot.Upper };
            if (Kind == ExtractionKind.ValuePrecision)
                room.ShowMeasuredValue(updated, new(0, 0f, snapshot.Dollars));
            else if (float.IsFinite(snapshot.WeightMass) && snapshot.WeightMass >= 0f)
                room.DisplayWeightPrecision(updated, snapshot.WeightMass);
        }
    }

    internal void ApplyDrawerSnapshot(DrawerExtractSnapshot snapshot)
    {
        var mask = FlightMask(snapshot);
        if (mask < 0)
            return;
        room.ApplyDrawerState(snapshot.Seated, snapshot.Ready, snapshot.Completed, snapshot.Recipes, snapshot.RecipeKeys, mask);
        room.ObserveDrawerHandoff(snapshot.Handoff, snapshot.Seated);
        observedConveyor = snapshot;
        remoteDrawerHeight = snapshot.ActiveSlot == observedFeedSlot ? Mathf.Max(remoteDrawerHeight, liftHeight) : liftHeight;
        observedFeedSlot = snapshot.ActiveSlot;
        room.ApplyDrawerAnimation(snapshot.Seated & room.AvailableDrawerMask, snapshot.ActiveSlot, snapshot.ActiveDrawer,
            remoteDrawerHeight);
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
            else if (remote is Stage.Opening or Stage.Ascending || Kind == ExtractionKind.Balanced && remote == Stage.Settling)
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
        if (Kind == ExtractionKind.ConveyorChutes && remote is Stage.Ascending or Stage.Settling)
        {
            remoteDrawerMotion = snapshot;
            remoteDrawerSampleTime = Time.time;
        }
        else
        {
            remoteDrawerMotion = null;
            remoteDrawerHeight = 0f;
        }
        if (Kind == ExtractionKind.Balanced)
            room.PlayCrankMovement(snapshot.Height);
        else
            room.Drive(remote == Stage.Ascending || Kind == ExtractionKind.ConveyorChutes && remote == Stage.Settling);
        if (Kind != ExtractionKind.ConveyorChutes)
            room.Deck(snapshot.Height);
        if (snapshot.ReturnedDeck && requiredRoom && room.ReturnsOnDeck)
            room.EnableReturnDeck();
        else if (room.HasFreightDeck && remote is Stage.Settling or Stage.Complete)
            room.OpenFreightDischarge();
        room.Hatch(snapshot.Hatch);
        room.Markers(remote is Stage.Opening or Stage.Ascending ? 1.1f : 0.35f);
        if (Kind == ExtractionKind.ConveyorChutes || remote is Stage.Ascending or Stage.Settling)
            MoveRemoteCargo(snapshot);
        else
            ReleaseRemoteCargo();
        room.Display(WithOwner(snapshot.Message), remote == Stage.Complete);
        if (IsTram && remote == Stage.Complete && !requiredRoom)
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
        if (plan.Kind != ExtractionKind.Expiring || !float.IsPositiveInfinity(plan.Deadline) || stage != Stage.Loading ||
            room.InspectionTestActive)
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
        if (manual && (stage == Stage.Loading || Kind == ExtractionKind.ConveyorChutes))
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
        if (slot is LiftRoom.InspectionTestBagButton or LiftRoom.InspectionTestCartButton)
        {
            if (InspectionMode.Active && !shared)
            {
                if (pressed || drawerFlights.Count != 0 || stage is not (Stage.Loading or Stage.Complete) ||
                    (IsTram && stage == Stage.Loading && !float.IsPositiveInfinity(plan.Deadline)) ||
                    (room.ReturnsOnDeck && stage == Stage.Loading && liftHeight > 0.02f))
                    InspectionMode.ShowNotice("Wait until the extractor is parked.");
                else
                    room.StartInspectionTest(slot == LiftRoom.InspectionTestCartButton);
            }
            return;
        }
        if (room.InspectionTestActive)
            return;
        if (slot == LiftRoom.InspectionReturnButton)
        {
            if (requiredInspection && !shared && Kind == ExtractionKind.ConveyorChutes)
                room.ReleaseInspectionConveyorBag();
            return;
        }
        if (!manual || (stage != Stage.Loading && Kind != ExtractionKind.ConveyorChutes))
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

    internal bool InRoom(Vector3 position)
    {
        var local = transform.InverseTransformPoint(position);
        return Mathf.Abs(local.x) < LiftRoom.RoomWidth / 2f && Mathf.Abs(local.z) < LiftRoom.RoomWidth / 2f &&
            local.y is > -0.3f and < 4.8f;
    }

    private void FixedUpdate()
    {
        if (!LevelGenerator.Instance || !LevelGenerator.Instance.Generated || room.InspectionTestActive)
            return;
        var delta = Time.fixedDeltaTime;
        if (SemiFunc.IsMultiplayer() && (!shared || !PhotonNetwork.IsMasterClient || !RivalsBridge.OwnsAuthority))
        {
            if (shared && Kind == ExtractionKind.Gilded)
                room.UpdateGildedIntake(GildedStrength(), delta, authoritative: false);
            if (shared && Kind == ExtractionKind.ConveyorChutes)
            {
                room.SetConveyorOutlet(stage is Stage.Ascending or Stage.Settling, delta);
                if (remoteDrawerMotion is { } motion && observedFeedSlot >= 0)
                {
                    // Advance the visual feed between host packets, then wait if the host falls behind.
                    var ahead = Mathf.Clamp(Time.time - remoteDrawerSampleTime, 0f, 0.16f);
                    var next = motion.Height + LiftRoom.Travel * ahead / room.DrawerShipmentDuration;
                    remoteDrawerHeight = Mathf.Clamp(next, remoteDrawerHeight, LiftRoom.Travel);
                    room.Deck(remoteDrawerHeight);
                }
            }
            return;
        }
        if (Kind == ExtractionKind.ConveyorChutes && room.RestoreObservedDrawers())
            ResumeSharedDrawerShipment();
        UpdateShaftReturns();
        if (Kind == ExtractionKind.ConveyorChutes)
        {
            UpdateSwitchback(delta);
            return;
        }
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
                // A completed cradle stays parked above the hatch. Only loading can unwind it.
                if (room.ReturnedDeck)
                {
                    enabled = false;
                    break;
                }
                if (!CloseShaft(delta))
                    break;
                room.LockHatch();
                enabled = false;
                break;
        }
    }

    private void UpdateLoad(float delta)
    {
        CalibrateRequirement();
        if (Kind == ExtractionKind.Balanced)
        {
            UpdateBalanced(delta);
            return;
        }
        if (requiredRoom && !shared && !IsTram && !FindRequiredStockPoint())
        {
            if (Kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision)
            {
                Scan(out var waitingLoad, out _, timed: false);
                room.ShowMeasuredValue(plan, waitingLoad);
                measuredDollars = waitingLoad.Dollars;
            }
            room.SetInteractionReady(false);
            Show(SoloRequiredRoom.QuotaMessage());
            return;
        }
        if (requiredInspection && !IsTram && !InspectionQuotaArmed)
        {
            room.SetInteractionReady(false);
            Scan(out var setupLoad, out _, timed: IsTram, frame: IsTram ? room.TramFrame(LiftRoom.SoloCarriage) : null);
            room.ShowMeasuredValue(plan, setupLoad);
            measuredDollars = setupLoad.Dollars;
            Show(LoadText(setupLoad));
            return;
        }
        var expiring = plan.Kind == ExtractionKind.Expiring;
        var freight = room.HasFreightDeck;
        var due = expiring && MissionClock.Elapsed >= plan.Deadline;
        Scan(out var load, out var clear, timed: expiring,
            frame: expiring ? room.TramFrame(LiftRoom.SoloCarriage) : null);
        room.ShowMeasuredValue(plan, load);
        measuredDollars = load.Dollars;
        var requiredGoal = requiredRoom && !shared && requiredStockPoint ? SoloRequiredRoom.Goal(requiredStockPoint!) : 0;
        var qualified = (clear || Kind == ExtractionKind.Gilded) && plan.Ready(load) && load.Dollars >= requiredGoal;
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

        var ready = qualified && (!shared || (manual || ownerActor > 0 || pendingActor > 0) &&
            (requiredRoom ? manual && ownerActor == 0 || MeetsCrewQuota(ownerActor != 0 ? ownerActor : pendingActor, load.Dollars)
                : RivalsBridge.CanStart));
        if (due)
        {
            if (BeginShipment())
            {
                PlayDepartureWarning();
                hatch = 1f;
                room.Hatch(hatch);
                Rise(delta);
            }
            return;
        }
        if (!ready)
        {
            if (stage == Stage.Opening)
                room.CancelWarning();
            ownerActor = 0;
            stage = Stage.Loading;
        }
        room.SetInteractionReady(manual && stage == Stage.Loading && ready && (!freight || hatch == 0f));

        if (stage == Stage.Loading)
        {
            var shaftClosed = CloseShaft(delta);
            room.Markers(0.32f);
            var loadText = !expiring && requiredGoal > 0 ? $"{LoadText(load)}\nREQUIRED ${requiredGoal:N0}" : LoadText(load);
            if (Kind == ExtractionKind.Gilded && !ready && Time.time < gildedRetryUntil)
                loadText = $"{gildedRetryMessage}\nRELOAD FROM IN FRONT OF PAD";
            Show(clear || expiring || Kind == ExtractionKind.Gilded ? loadText : $"CLEAR DECK\n{loadText}");
            if (freight && !shaftClosed)
                return;
            var requested = TakeActivation(out var actor);
            if (expiring || !ready || (manual && !requested))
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

        if (BeginShipment())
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
        // Readiness follows supported cargo, but the upper intake decides what can actually ship.
        var atIntake = liftHeight >= LiftRoom.Travel && room.PlatformHeight >= room.ShaftRise(LiftRoom.Travel) - 0.015f;
        Scan(out var load, out _, timed: false, atIntake: atIntake);
        var needsCase = requiredInspection && !InspectionQuotaArmed;
        var goal = requiredRoom && !shared && !needsCase && FindRequiredStockPoint()
            ? SoloRequiredRoom.Goal(requiredStockPoint!) : 0;
        var displayQuota = requiredRoom && shared ? RivalsBridge.RequiredRoomQuota(AssignedCrewPoint()) : goal;
        // Before F4, show the calibrated value needed to arm a case. Shipment still needs the armed quota.
        var displayGoal = requirementProfile is null && (!requiredRoom || needsCase || displayQuota > 0)
            ? Math.Max(needsCase ? BalancedInspectionMinimum : Mathf.CeilToInt(plan.Minimum), displayQuota) : 0;
        measuredDollars = load.Dollars;
        room.DisplayBalancedLoad(displayGoal, measuredDollars);
        var quotaMet = !requiredRoom || (shared ? MeetsCrewQuota(ownerActor, load.Dollars) :
            !needsCase && goal > 0 && load.Dollars >= goal);
        if (atIntake && plan.Ready(load) && quotaMet &&
            (!shared || ownerActor > 0 && (requiredRoom || RivalsBridge.CanStart)) && BeginShipment())
        {
            room.BeginWarning();
            CaptureHeadCargo();
            CaptureArrivals();
            CaptureCarts(ownerActor);
            PublishArrivals();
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
        var instructions = needsCase ? "" :
            atIntake && goal > load.Dollars ? $"QUOTA SHORT ${goal - load.Dollars:N0} · LOWER TO RELOAD" :
            goal > 0 ? $"QUOTA ${load.Dollars:N0} / ${goal:N0}" :
            requiredRoom && !shared ? SoloRequiredRoom.QuotaMessage() : "";
        Show($"{LoadText(load)}\n{(liftHeight < previousHeight ? "UNWINDING" : "CRANK CLOCKWISE")} · {travel}%" +
            (instructions.Length > 0 ? $"\n{instructions}" : ""));
    }

    private LiftRoom.CrankInput MoveBalanced(float mass)
    {
        var input = room.AdvanceCrank(liftHeight, mass, shared);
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

    private void CaptureTramArrivals()
    {
        for (var i = 0; i < room.TramCarCount; i++)
        {
            var bit = 1 << i;
            if ((unloadedCars & bit) != 0 || !room.TramCarReachedTunnel(i))
                continue;
            unloadedCars |= bit;
            if (shared ? i >= tramActors.Length || tramActors[i] <= 0 : i != LiftRoom.SoloCarriage)
                continue;
            Scan(out _, out _, timed: true, frame: room.TramFrame(i), atIntake: true);
            CaptureTramShipment(i);
            CaptureCarts(shared ? tramActors[i] : 0);
        }
    }

    private void CaptureTramShipment(int i)
    {
        if (cargo.Count == 0)
            return;
        if (shared)
        {
            var actor = tramActors[i];
            if (requiredRoom && TryReserveRequired(actor, cargo, out var point))
            {
                requiredTramReceipts.Add(point);
                CaptureArrivals();
                return;
            }
            // Older Rivals ledgers require the full stock share for point credit. Their tram payout
            // can still consume the surviving cargo without closing that crew's stock point.
            var views = cargo.Select(item => item.Id).ToArray();
            var values = cargo.Select(item => item.Item.Dollars).ToArray();
            if (!(scaledSettlement ? RivalsBridge.ReserveTramScaled(actor, views, values, requiredRoom ? 10_000 : PayoutBasisPoints)
                : RivalsBridge.ReserveTram(actor, views, values)))
                return;
            tramSettlements.Add(actor);
            var total = values.Sum(value => (long)value);
            tramCredit += requiredRoom ? (int)(total / 1000L) : SharedCredit(total);
        }
        CaptureArrivals();
    }

    private int CountDrawers(int mask) => Enumerable.Range(0, room.TotalDrawers).Count(slot => (mask & (1 << slot)) != 0);

    private bool BeginShipment()
    {
        var sharedReady = !shared || IsTram || requiredRoom || (scaledSettlement
            ? RivalsBridge.CanStartShipment(ownerActor, shipmentSequence) : RivalsBridge.CanStart);
        if (!sharedReady)
        {
            ownerActor = 0;
            pendingActor = 0;
            stage = Stage.Loading;
            return false;
        }

        stage = Stage.Ascending;
        if (Kind == ExtractionKind.Gilded)
            CaptureHeadCargo();
        Show(plan.Kind switch { ExtractionKind.Expiring => "DEPARTING", ExtractionKind.Balanced => "UNLOADING", ExtractionKind.Gilded => "INTAKE ACTIVE",
            ExtractionKind.ConveyorChutes => "CONVEYING", _ => "LIFTING ↑" });
        room.Drive(Kind != ExtractionKind.Balanced);
        elapsed = 0f;
        dischargeTime = 0f;
        revivalWait = 0f;
        revived = 0;
        room.SetInteractionReady(false);
        return true;
    }

    private int PayoutBasisPoints => Mathf.RoundToInt(Mathf.Clamp(plan.PayoutMultiplier, 0f, 20f) * 10_000f);

    private int SharedCredit(long rawDollars) => (int)Math.Min(int.MaxValue,
        rawDollars * (scaledSettlement ? PayoutBasisPoints : 10_000L) / 10_000_000L);

    private void CaptureArrivals()
    {
        foreach (var item in cargo)
            CaptureArrival(item);
    }

    private void CaptureArrival(Cargo item)
    {
        if ((shared && committed.Count >= MaximumSharedCargo) || !arrived.Add(item.Id))
            return;
        var recoveryBounds = Kind == ExtractionKind.Gilded ? GildedRecoveryBounds(item.Item.Physical.rb) : default;
        var entry = HoldAtIntake(item);
        entry.RecoveryBounds = recoveryBounds;
        committed.Add(entry);
        committedItems.Add(item.Item);
    }

    private static Committed HoldAtIntake(Cargo item)
    {
        var physical = item.Item.Physical;
        var body = physical.rb;
        var entry = new Committed(item, body.position, body.isKinematic, body.detectCollisions);
        ExtractionFrogSafety.Commit(physical);
        physical.OverrideGrabDisable(2f);
        body.isKinematic = true;
        body.detectCollisions = false;
        return entry;
    }

    private void PublishArrivals()
    {
        if (!shared || carriedViews.Length == committed.Count + recovery.Count)
            return;
        var headSlots = MaximumSharedCargo - committed.Count;
        carriedViews = committed.Select(item => item.Cargo.Id).Concat(recovery.Take(headSlots).Select(item => item.ViewId)).ToArray();
        carriedPositions = committed.Select(item => item.Position).Concat(recovery.Take(headSlots).Select(item => item.Position))
            .SelectMany(position => new[] { position.x, position.y, position.z }).ToArray();
    }

    private bool ReserveCrewShipment(IReadOnlyList<Cargo> contents, int actor)
    {
        var views = contents.Select(item => item.Id).ToArray();
        var values = contents.Select(item => item.Item.Dollars).ToArray();
        return scaledSettlement ? RivalsBridge.ReserveShipment(actor, shipmentSequence, views, values, PayoutBasisPoints)
            : RivalsBridge.Reserve(actor, views, values);
    }

    private void Scan(out LoadSummary load, out bool clear, bool timed, Transform? frame = null, bool atIntake = false)
    {
        cargo.Clear();
        scanned.Clear();
        var mass = 0f;
        var value = 0L;
        var rejected = 0;
        rejectedName = null;
        clear = true;
        var deck = frame ? frame! : room.LoadFrame;
        var balanced = Kind == ExtractionKind.Balanced;
        var freight = room.HasFreightDeck;
        var half = room.LoadSize * 0.5f;
        // The cradle's support check excludes loose objects underneath it. Scan down to its
        // permitted cargo bottom so thin items in contact with the deck are also found.
        var bottom = balanced ? CradleCargoBottom : timed ? 0.050f : freight ? FreightCargoBottom : 0.005f;
        half.y -= bottom * 0.5f;
        var center = deck.TransformPoint(new Vector3(0, half.y + bottom, 0));
        var count = Physics.OverlapBoxNonAlloc(center, half, hits, deck.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        while (count == hits.Length)
        {
            hits = new Collider[hits.Length * 2];
            count = Physics.OverlapBoxNonAlloc(center, half, hits, deck.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        }
        ScanCarts(count, deck, atIntake);

        for (var i = 0; i < count; i++)
        {
            var contact = hits[i];
            if (!contact || contact.transform.IsChildOf(transform))
                continue;

            var physical = contact.GetComponentInParent<PhysGrabObject>();
            if ((physical && (physical.GetComponent<PlayerDeathHead>() || physical.GetComponent<InspectionTestBag>())) ||
                IsSemibotCollider(contact))
                continue;
            if (physical && (physical.TryGetComponent<PhysGrabCart>(out _) || outsideCartCargo.Contains(physical)))
                continue;
            if (!physical || !ValuableData.TryRead(physical, out var item) ||
                (plan.Kind == ExtractionKind.Weighted && !IsStock(item.Valuable.name)) ||
                (plan.Kind is ExtractionKind.Weighted or ExtractionKind.WeightPrecision && item.Mass <= 0f))
            {
                if (physical && supportedCartCargo.Contains(physical))
                    continue;
                var obstruction = contact.attachedRigidbody;
                if (!freight || !obstruction || Fits(obstruction, deck))
                    clear = false;
                continue;
            }

            var id = CargoId(item);
            if (!scanned.Add(id))
                continue;
            var body = physical.rb;
            if (!Fits(body, deck))
            {
                if (!freight)
                    clear = false;
                continue;
            }
            if (!CanExtractCargo(item, id))
            {
                clear = false;
                continue;
            }
            if (!atIntake && !supportedCartCargo.Contains(physical) &&
                ((timed && body.isKinematic) || (balanced && !room.PlatformSupports(body))))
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

            mass += item.Mass;
            value += item.Dollars;
            cargo.Add(new Cargo(id, item));
        }
        load = new(cargo.Count, mass, (int)Math.Min(int.MaxValue, value), rejected);
    }

    private bool Fits(Rigidbody body, Transform deck, bool cart = false)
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
            fitsHeight &= center.y + extents.y <= room.LoadSize.y &&
                center.y - extents.y >= (cart || balanced ? CradleCargoBottom : room.HasFreightDeck ? FreightCargoBottom : -0.14f);
        }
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
        if (IsTram)
            CaptureTramArrivals();
        if (room.HasFreightDeck)
        {
            // Keep normal drop protection inside the moving rim without shielding overhanging cargo.
            Scan(out var riding, out _, timed: false, atIntake: true);
            if (Kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision)
            {
                room.ShowMeasuredValue(plan, riding);
                measuredDollars = riding.Dollars;
            }
            foreach (var item in cargo)
                ValuableData.ProtectRide(item.Item.Physical);
        }
        var duration = Kind switch
        {
            ExtractionKind.Expiring => 4.8f,
            ExtractionKind.Gilded => LiftRoom.GildedAscentSeconds,
            _ => 7.4f
        };
        var height = room.HasFreightDeck ? AdvanceFreight(delta) : TimedHeight(delta, duration);
        liftHeight = height;
        room.Deck(height);
        room.Markers(1.1f);
        if (Kind == ExtractionKind.Gilded)
        {
            room.UpdateGildedIntake(GildedStrength(), delta, authoritative: true);
            CaptureGildedArrivals();
            MoveHeadCargo(height);
        }
        if (room.HasFreightDeck)
        {
            Scan(out _, out _, timed: false, frame: room.FreightDischarge, atIntake: true);
            CaptureArrivals();
        }
        PublishArrivals();
        if (height < LiftRoom.Travel)
            return;
        dischargeTime += delta;
        if (room.HasFreightDeck && dischargeTime < 0.42f)
            return;
        if (room.HasFreightDeck)
        {
            CaptureHeadCargo();
            CaptureCarts(ownerActor);
            PublishArrivals();
            room.OpenFreightDischarge();
        }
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
        return Kind == ExtractionKind.Expiring ? LiftRoom.Travel * elapsed / duration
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
            if (room.HasQueuedCarts && (Kind is ExtractionKind.Balanced or ExtractionKind.Gilded) && !CloseShaft(delta))
                return;
            room.StartCartReturns();
            var completesRequired = requiredRoom && (Kind != ExtractionKind.ConveyorChutes || !drawerQuotaPaid);
            if (completesRequired)
            {
                if (!(Kind == ExtractionKind.Gilded && requiredShortfall) && !SettleRequiredRoom(delta))
                    return;
                if (Kind == ExtractionKind.Gilded && requiredShortfall)
                {
                    AdvanceGildedRecovery();
                    return;
                }
            }
            if (!completesRequired && shared && !IsTram && committed.Count > 0 && !ReserveArrivedCargo())
                return;
            int credit;
            if (completesRequired)
                credit = requiredCredit + tramCredit;
            else if (shared)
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
                if ((IsTram || cargoReserved || committed.Count > 0) && !CompleteCrewShipment())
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

            var rawDollars = completesRequired ? committed.Sum(item => (long)item.Cargo.Item.Dollars) : shared ? dollars : settlement.Dollars;
            stage = Stage.Complete;
            foreach (var item in committedItems)
                ExtractionFrogSafety.Release(item.Physical);
            committed.Clear();
            committedItems.Clear();
            arrived.Clear();
            carriedViews = [];
            carriedPositions = [];
            room.Markers(0.35f);
            if (Kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision)
            {
                room.ShowMeasuredValue(plan, default);
                measuredDollars = 0;
            }
            if (Kind == ExtractionKind.Balanced)
            {
                measuredDollars = 0;
                room.DisplayBalancedLoad(room.BalancedReadoutGoal, measuredDollars);
            }
            Show(requiredRoom && requiredShortfall ?
                Kind == ExtractionKind.ConveyorChutes ? "POINT UNAVAILABLE\nCARGO RETURNED" : "BELOW QUOTA\nCARGO RETURNED" :
                Kind == ExtractionKind.ConveyorChutes && rawDollars == 0 ? "NO VALUABLE DELIVERED" :
                IsTram && shared ? "DEPARTED" : $"EXTRACTED\n+${credit}K", success: !requiredShortfall);
            room.CompleteAudio();
            if (plan.Kind == ExtractionKind.Expiring && !requiredRoom)
            {
                enabled = false;
                if (!InspectionMode.Active)
                    room.RemoveExtraction();
            }
            if (Kind == ExtractionKind.ConveyorChutes)
                FinishConveyorShipment(rawDollars > 0);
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

    private bool CanExtractCargo(ValuableItem item, int id) => !item.Physical.GetComponent<InspectionTestBag>() &&
        (!shared || id > 0 && item.Dollars > 0 && !RivalsBridge.IsClaimed(id));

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
            return float.IsPositiveInfinity(plan.Deadline) ? $"TIMER PAUSED\n{plan.Format(load.Dollars)} LOADED"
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
        StandardExtractions.TryGetQuotaShare(out var quota);
        if (shared && requiredRoom && !IsTram)
            quota = RivalsBridge.RequiredRoomQuota(AssignedCrewPoint());
        if (quota <= 0f && (MissionClock.Elapsed < 2f || shared && requiredRoom && !IsTram))
            return;
        requirementProfile = null;
        plan = Plugin.Settings.MakePlan(plan.Kind, profile with
        {
            QuotaPerPoint = quota > 0f ? quota : profile.QuotaPerPoint,
            Bonus = !requiredRoom
        }) with { Deadline = plan.Deadline };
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
        var floor = requiredRoom && Kind == ExtractionKind.ValuePrecision ? quota : 0f;
        if (PrecisionAnchors.FindNear(plan, available, floor) is { } best)
            plan = Plugin.Settings.WithPrecisionTarget(plan, best);
        else if (floor > plan.Target)
            plan = Plugin.Settings.WithPrecisionTarget(plan, floor);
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
        if (Kind is ExtractionKind.ConveyorChutes or ExtractionKind.Gilded)
            foreach (var id in remoteCargo.Keys.Where(id => !snapshot.Views.Contains(id)).ToArray())
            {
                ReleaseRemoteHold(remoteCargo[id]);
                remoteCargo.Remove(id);
            }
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
            if (!room.IsShipmentPosition(position))
                continue;
            var body = cargo.Physical.rb;
            cargo.Physical.OverrideGrabDisable(0.6f);
            body.isKinematic = true;
            body.detectCollisions = false;
            if (Kind != ExtractionKind.ConveyorChutes || !cargo.Physical.GetComponent<PlayerDeathHead>())
                body.position = Kind == ExtractionKind.Gilded && cargo.Physical.GetComponent<PlayerDeathHead>()
                    ? room.GildedCargoPosition(position, snapshot.Height) : position;
        }
    }

    private void ReleaseRemoteCargo()
    {
        foreach (var cargo in remoteCargo.Values)
            ReleaseRemoteHold(cargo);
        remoteCargo.Clear();
    }

    private static void ReleaseRemoteHold(RemoteCargo cargo)
    {
        ExtractionFrogSafety.Release(cargo.Physical);
        if (!cargo.Physical || !cargo.Physical.rb)
            return;
        cargo.Physical.rb.detectCollisions = cargo.DetectCollisions;
        cargo.Physical.rb.isKinematic = cargo.WasKinematic;
    }

    private void OnDestroy()
    {
        ReleaseRemoteCargo();
        ReleaseRecovery();
        if (Kind == ExtractionKind.ConveyorChutes)
            committed.AddRange(drawerFlights.Select(flight => flight.Arrival).OfType<Committed>().Except(committed));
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

    private sealed class Committed(Cargo cargo, Vector3 position, bool wasKinematic, bool detectCollisions)
    {
        internal Cargo Cargo { get; } = cargo;
        internal Vector3 Position { get; } = position;
        internal bool WasKinematic { get; } = wasKinematic;
        internal bool DetectCollisions { get; } = detectCollisions;
        internal Bounds RecoveryBounds { get; set; }
        internal bool Removed { get; set; }
    }
}


