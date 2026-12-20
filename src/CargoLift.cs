using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed class CargoLift : MonoBehaviour
{
    private static readonly AccessTools.FieldRef<PhysGrabCart, List<PhysGrabObject>> CartContents =
        AccessTools.FieldRefAccess<PhysGrabCart, List<PhysGrabObject>>("itemsInCart");
    private static readonly HashSet<string> StockNames = LoadStockNames();

    private readonly List<Cargo> cargo = new();
    private readonly List<Committed> committed = new();
    private readonly List<ValuableItem> committedItems = new();
    private readonly List<ValuableItem> drawerShipment = new();
    private readonly BonusSettlement settlement = new();
    private readonly HashSet<int> scanned = new();
    private readonly HashSet<PhysGrabObject> inCart = new();
    private readonly HashSet<int> previousLoad = new();
    private Collider[] hits = new Collider[48];
    private LiftRoom room = null!;
    private ExtractionPlan plan;
    private float baseValue;
    private bool precisionAnchored;
    private bool manual;
    private bool pressed;
    private bool expiringDiscovered;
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
    private int pendingActor;
    private float previousMass;
    private int ownerActor;
    private float liftHeight;
    private string display = "";
    private bool shared;
    private int[] tramActors = [];
    private readonly List<int> tramSettlements = new();
    private int[] carriedViews = [];
    private float[] carriedPositions = [];
    private readonly Dictionary<int, RemoteCargo> remoteCargo = new();

    internal LiftSnapshot Snapshot => new(liftHeight, hatch, (int)stage, ownerActor, display, carriedViews, carriedPositions);
    internal bool IsTram => plan.Kind == ExtractionKind.Expiring;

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

    internal void ApplySnapshot(LiftSnapshot snapshot)
    {
        if (!shared || PhotonNetwork.IsMasterClient || snapshot.Stage is < 0 or > (int)Stage.Complete ||
            !float.IsFinite(snapshot.Height) || snapshot.Height is < 0f or > LiftRoom.Travel ||
            !float.IsFinite(snapshot.Hatch) || snapshot.Hatch is < 0f or > 1f || snapshot.Message.Length > 80)
            return;
        var remote = (Stage)snapshot.Stage;
        if (IsTram && displayedStage == Stage.Complete)
            return;
        if (remote == Stage.Opening && displayedStage != remote)
            room.BeginWarning();
        if (remote == Stage.Complete && displayedStage != remote)
            room.CompleteAudio();
        displayedStage = stage = remote;
        hatch = snapshot.Hatch;
        liftHeight = snapshot.Height;
        ownerActor = snapshot.Actor;
        display = snapshot.Message;
        room.Drive(remote == Stage.Ascending);
        room.Deck(snapshot.Height);
        room.Hatch(snapshot.Hatch);
        room.Markers(remote is Stage.Opening or Stage.Ascending ? 1.1f : 0.35f);
        if (remote is Stage.Ascending or Stage.Settling)
            MoveRemoteCargo(snapshot);
        else if (remote == Stage.Complete)
            ReleaseRemoteCargo();
        var side = RivalsBridge.CrewSide(snapshot.Actor);
        var status = remote == Stage.Ascending && side > 0
            ? snapshot.Message + (side == 1 ? "\nYOUR CREW" : "\nRIVAL CREW")
            : snapshot.Message;
        room.Display(status, remote == Stage.Complete);
        if (IsTram && remote == Stage.Complete)
            room.RemoveExtraction();
    }

    internal void Configure(LiftRoom design, ExtractionPlan requirement, float quotaBase, bool manual)
    {
        room = design;
        plan = requirement;
        baseValue = quotaBase;
        this.manual = manual;
        room.ShowMeasuredValue(plan, default);
        Show(LoadText(default));
    }

    internal bool StartInspectionCountdown()
    {
        if (plan.Kind != ExtractionKind.Expiring || !float.IsPositiveInfinity(plan.Deadline) || stage != Stage.Loading)
            return false;
        plan = plan with { Deadline = MissionClock.Elapsed + Plugin.Settings.Expiring.Deadline(MissionClock.Level, new System.Random()) };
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
            room.OpenBoardingDoors(MissionClock.Elapsed);
        if (!shared && manual && stage == Stage.Loading && room.IsInteractionRequested())
            pressed = true;

        if (plan.Kind == ExtractionKind.Expiring && !expiringDiscovered && Plugin.Settings.Expiring.Remote &&
            LevelGenerator.Instance && LevelGenerator.Instance.Generated && SemiFunc.PlayerGetLocal() is { } player && player &&
            InRoom(player.transform.position))
            expiringDiscovered = true;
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
        if (!LevelGenerator.Instance || !LevelGenerator.Instance.Generated ||
            (SemiFunc.IsMultiplayer() && (!shared || !PhotonNetwork.IsMasterClient || !RivalsBridge.OwnsAuthority)))
            return;
        var delta = Time.fixedDeltaTime;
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
                hatch = Mathf.MoveTowards(hatch, 0f, delta * 1.55f);
                room.Hatch(hatch);
                if (hatch == 0f)
                {
                    room.LockHatch();
                    enabled = false;
                }
                break;
        }
    }

    private void UpdateLoad(float delta)
    {
        if (plan.Kind == ExtractionKind.ConveyorChutes)
        {
            UpdateSwitchback(delta);
            return;
        }
        AnchorPrecision();
        if (plan.Kind == ExtractionKind.Balanced)
            room.UpdateBalance(delta);
        var expiring = plan.Kind == ExtractionKind.Expiring;
        var heldForInspection = expiring && float.IsPositiveInfinity(plan.Deadline);
        var due = expiring && MissionClock.Elapsed >= plan.Deadline;
        Scan(out var load, out var clear, out var still, timed: expiring,
            frame: expiring ? room.TramFrame(LiftRoom.SoloCarriage) : null);
        room.ShowMeasuredValue(plan, load);
        var same = previousLoad.Count == cargo.Count && cargo.All(item => previousLoad.Contains(item.Id));
        if (shared && !expiring)
        {
            if (load.Mass < plan.Target)
                pendingActor = 0;
            else if (previousMass < plan.Target || pendingActor == 0)
                pendingActor = cargo
                    .Select(item => (item.Id, Actor: RivalsBridge.Actor(item.Item.Physical)))
                    .Where(item => item.Actor > 0).OrderBy(item => previousLoad.Contains(item.Id))
                    .ThenByDescending(item => item.Id).FirstOrDefault().Actor;
            previousMass = load.Mass;
        }
        if (!same)
        {
            previousLoad.Clear();
            foreach (var item in cargo)
                previousLoad.Add(item.Id);
        }

        var cradle = plan.Kind == ExtractionKind.Balanced;
        var ready = (cradle || clear && still && same) && plan.Ready(load) &&
            (!shared || RivalsBridge.CanStart && (ownerActor > 0 || pendingActor > 0));
        if (expiring && !heldForInspection && (due || pressed))
        {
            pressed = false;
            if (shared)
                ReserveTramShipments();
            // Capture the deadline load before beginning the warning animation.
            if (Commit())
            {
                room.BeginWarning();
                hatch = 1f;
                room.Hatch(hatch);
                Rise(delta);
            }
            return;
        }
        if (expiring && !departureWarning && plan.Deadline - MissionClock.Elapsed <= Plugin.Settings.Expiring.Warning)
        {
            departureWarning = true;
            room.BeginWarning();
        }
        if (ready)
            stillTime += delta;
        else
        {
            stillTime = 0f;
            stage = Stage.Loading;
        }
        room.SetInteractionReady(stage == Stage.Loading && (expiring ? !heldForInspection : ready && stillTime >= 0.2f));

        if (stage == Stage.Loading)
        {
            hatch = Mathf.MoveTowards(hatch, 0f, delta * 1.4f);
            room.Hatch(hatch);
            room.Markers(0.32f);
            Show(clear || expiring || cradle ? LoadText(load) : $"CLEAR DECK\n{LoadText(load)}");
            var requested = pressed;
            pressed = false;
            if (expiring || stillTime < (manual ? 0.2f : 0.85f) || hatch > 0f || (manual && !requested))
                return;
            if (ownerActor == 0)
                ownerActor = pendingActor;
            room.BeginWarning();
            stage = Stage.Opening;
            elapsed = 0f;
        }

        elapsed += delta;
        hatch = Mathf.MoveTowards(hatch, 1f, delta / 1.2f);
        room.Hatch(hatch);
        room.Markers(0.55f + 0.95f * Mathf.PingPong(elapsed * 4f, 1f));
        Show($"STEP BACK\n{LoadText(load)}");
        if (hatch < 1f)
            return;

        if (Commit())
            Rise(delta);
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
            if (cargo.Count == 0 || !RivalsBridge.ReserveTram(actor, cargo.Select(item => item.Id).ToArray(),
                    cargo.Select(item => item.Item.Dollars).ToArray()))
                continue;
            tramSettlements.Add(actor);
            reserved.AddRange(cargo);
        }
        cargo.Clear();
        cargo.AddRange(reserved);
    }

    private void UpdateSwitchback(float delta)
    {
        room.UpdateDrawers();
        drawerShipment.Clear();
        var docked = room.DockedDrawers;
        var ready = docked == room.TotalDrawers && room.CollectDrawers(drawerShipment);
        room.SetInteractionReady(ready);
        var counter = $"{docked} / {room.TotalDrawers} DRAWERS DOCKED";
        var status = room.DrawerRejection ?? (ready ? $"${drawerShipment.Sum(item => (long)item.Dollars):N0} LOADED" : null);
        Show(status is null ? counter : $"{counter}\n{status}");
        var requested = pressed;
        pressed = false;
        if (!ready || !requested)
            return;
        cargo.Clear();
        foreach (var item in drawerShipment)
            cargo.Add(new Cargo(item.Physical.GetInstanceID(), item));
        if (Commit())
        {
            room.LockDrawersForExtraction();
            room.BeginWarning();
            Rise(delta);
        }
    }

    private bool Commit()
    {
        if (shared && !IsTram && !RivalsBridge.Reserve(ownerActor, cargo.Select(item => item.Id).ToArray(),
                cargo.Select(item => item.Item.Dollars).ToArray()))
        {
            stillTime = 0f;
            stage = Stage.Loading;
            return false;
        }

        // The current scan and first movement share a physics tick.
        foreach (var item in cargo)
        {
            var body = item.Item.Physical.rb;
            var tracked = new Committed(item, body.position, body.isKinematic, body.detectCollisions);
            committed.Add(tracked);
            committedItems.Add(item.Item);
            room.ExcludeCradleCargo(item.Item.Physical);
            item.Item.Physical.OverrideGrabDisable(2f);
            body.isKinematic = true;
            body.detectCollisions = false;
        }
        if (shared)
        {
            carriedViews = committed.Select(item => item.Cargo.Id).ToArray();
            carriedPositions = committed.SelectMany(item => new[] { item.Position.x, item.Position.y, item.Position.z }).ToArray();
        }
        stage = Stage.Ascending;
        if (plan.Kind == ExtractionKind.Balanced && Plugin.Settings.Debug)
            Plugin.Log.LogInfo($"Suspended Cradle committed {committed.Count} valuables worth ${committedItems.Sum(item => (long)item.Dollars)} before descent.");
        Show(plan.Kind switch { ExtractionKind.Expiring => "DEPARTING", ExtractionKind.Balanced => "LOWERING",
            ExtractionKind.ConveyorChutes => "CONVEYING", _ => "LIFTING ↑" });
        room.Drive(true);
        elapsed = 0f;
        room.SetInteractionReady(false);
        return true;
    }

    private void Scan(out LoadSummary load, out bool clear, out bool still, bool timed, Transform? frame = null)
    {
        cargo.Clear();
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
        var center = deck.TransformPoint(new Vector3(0, half.y + 0.075f, 0));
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
            if (!physical || !ValuableData.TryRead(physical, out var item) || inCart.Contains(physical) ||
                (plan.Kind == ExtractionKind.Weighted && !IsStock(item.Valuable.name)) ||
                (plan.Kind is ExtractionKind.Weighted or ExtractionKind.WeightPrecision && item.Mass <= 0f))
            {
                clear = false;
                continue;
            }

            var id = shared ? physical.GetComponent<PhotonView>()?.ViewID ?? 0 : physical.GetInstanceID();
            if (shared && (id <= 0 || RivalsBridge.IsClaimed(id) || item.Dollars < 1))
            {
                clear = false;
                continue;
            }
            if (!scanned.Add(id))
                continue;
            var body = physical.rb;
            if (!Fits(body, deck) || (timed && (physical.grabbed || physical.grabbedLocal || body.isKinematic)))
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

    private bool Fits(Rigidbody body, Transform deck)
    {
        // Project box shapes directly so a tilted support doesn't inflate their world AABBs twice.
        var colliders = body.GetComponentsInChildren<Collider>();
        var half = room.LoadSize * 0.5f;
        foreach (var collider in colliders)
        {
            if (!collider.enabled || collider.isTrigger || collider.attachedRigidbody != body)
                continue;
            var bounds = collider.bounds;
            var relaxed = plan.Kind == ExtractionKind.Balanced;
            var center = deck.InverseTransformPoint(relaxed && collider is BoxCollider box
                ? box.transform.TransformPoint(box.center) : bounds.center);
            var extents = relaxed && collider is BoxCollider oriented
                ? new Vector3(BoxExtent(deck.right, oriented), BoxExtent(deck.up, oriented), BoxExtent(deck.forward, oriented))
                : new Vector3(ProjectedExtent(deck.right, bounds.extents), ProjectedExtent(deck.up, bounds.extents),
                    ProjectedExtent(deck.forward, bounds.extents));
            if (Mathf.Abs(center.x) + extents.x > half.x || Mathf.Abs(center.z) + extents.z > half.z ||
                center.y + extents.y > room.LoadSize.y || center.y - extents.y < (relaxed ? -0.32f : -0.14f))
                return false;
        }
        return true;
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
        var duration = plan.Kind == ExtractionKind.Expiring ? 4.8f : 7.4f;
        elapsed = Mathf.Min(elapsed + delta, duration);
        var height = plan.Kind == ExtractionKind.Expiring ? LiftRoom.Travel * elapsed / duration
            : Mathf.SmoothStep(0f, LiftRoom.Travel, elapsed / duration);
        liftHeight = height;
        room.Deck(height);
        room.Markers(1.1f);
        foreach (var item in committed)
        {
            var physical = item.Cargo.Item.Physical;
            if (!physical || !physical.rb)
                continue;
            physical.OverrideGrabDisable(2f);
            physical.rb.position = room.CargoPosition(item.Position, height);
        }
        if (elapsed < duration)
            return;
        room.Drive(false);
        if (plan.Kind == ExtractionKind.Balanced && Plugin.Settings.Debug)
            Plugin.Log.LogInfo($"Suspended Cradle delivered {committed.Count(item => item.Cargo.Item.Physical)}/{committed.Count} committed valuables for unloading.");
        stage = Stage.Settling;
        Show("UNLOADING");
    }

    private void Settle(float delta)
    {
        settleRetry -= delta;
        if (settleRetry > 0 || !PunManager.instance || !StatsManager.instance)
            return;
        try
        {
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
                if (IsTram ? !tramSettlements.All(RivalsBridge.CompleteTram) : !RivalsBridge.Complete())
                {
                    settleRetry = 0.12f;
                    return;
                }
                credit = LiftRules.NativeCredit(dollars);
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

            stage = Stage.Complete;
            room.ClearCradleCargo();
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
            Plugin.Log.LogInfo($"Settled bonus lift cargo valued at ${(shared ? dollars : settlement.Dollars)}; credit: {credit}K.");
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

    private void Show(string text, bool success = false)
    {
        display = text;
        var side = shared ? RivalsBridge.CrewSide(ownerActor) : 0;
        room.Display(stage == Stage.Ascending && side > 0 ? text + (side == 1 ? "\nYOUR CREW" : "\nRIVAL CREW") : text, success);
    }

    private string LoadText(LoadSummary load)
    {
        if (plan.Kind == ExtractionKind.ConveyorChutes)
            return $"0 / {room.TotalDrawers} DRAWERS DOCKED";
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

    private void AnchorPrecision()
    {
        if (precisionAnchored || plan.Kind is not (ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision))
            return;
        precisionAnchored = true;
        // Deterministically sample a bounded set of singles and pairs once loot has spawned.
        var amounts = new List<float>(48);
        foreach (var valuable in FindObjectsByType<ValuableObject>(FindObjectsSortMode.InstanceID))
        {
            if (!valuable || valuable.gameObject.scene != gameObject.scene ||
                !valuable.TryGetComponent<PhysGrabObject>(out var physical) || !ValuableData.TryRead(physical, out var item))
                continue;
            var amount = plan.Kind == ExtractionKind.ValuePrecision ? item.Dollars : item.Mass;
            if (amount <= 0f)
                continue;
            amounts.Add(amount);
            if (amounts.Count == 48)
                break;
        }
        var best = 0f;
        var distance = float.PositiveInfinity;
        void Consider(float amount)
        {
            var difference = Mathf.Abs(plan.Target - amount);
            if (difference < distance)
            {
                distance = difference;
                best = amount;
            }
        }
        for (var i = 0; i < amounts.Count; i++)
        {
            Consider(amounts[i]);
            for (var j = 0; j < i; j++)
                Consider(amounts[i] + amounts[j]);
        }
        if (best > 0f)
            plan = Plugin.Settings.MakePlan(plan.Kind, MissionClock.Level, baseValue, best);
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
                if (!view || view.gameObject.scene != gameObject.scene || !view.TryGetComponent<ValuableObject>(out _) ||
                    !view.TryGetComponent<PhysGrabObject>(out var physical) || !physical.rb)
                    continue;
                cargo = new RemoteCargo(physical, physical.rb.isKinematic, physical.rb.detectCollisions);
                remoteCargo.Add(id, cargo);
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
            body.position = position + room.CargoOffset(snapshot.Height);
        }
    }

    private void ReleaseRemoteCargo()
    {
        foreach (var cargo in remoteCargo.Values)
        {
            if (!cargo.Physical || !cargo.Physical.rb)
                continue;
            cargo.Physical.rb.detectCollisions = cargo.DetectCollisions;
            cargo.Physical.rb.isKinematic = cargo.WasKinematic;
        }
        remoteCargo.Clear();
    }

    private void OnDestroy()
    {
        if (room)
            room.ClearCradleCargo();
        ReleaseRemoteCargo();
        for (var i = 0; i < committed.Count; i++)
        {
            var item = committed[i];
            var physical = item.Cargo.Item.Physical;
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
        internal bool Removed { get; set; }
    }
}


