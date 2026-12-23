using TMPro;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private readonly List<TramCar> tramCars = new();
    private Transform? tramRoot;
    private Rigidbody? tramBody;
    private BaggagePassengerEjection? passengers;
    private Transform? tramPassengerOutlet;
    private BoxCollider? departureTunnelBacking;
    private bool tramPassengersCaptured;
    private const float TrackTravel = 15.8f;
    private const float TramDoorClosure = 0.70f;
    private const float TramExitPlane = 7.12f;
    private const float RailOpeningHalfWidth = 1.92f;
    private const float RailOpeningHeight = 3.18f;
    private const float RailTunnelDepth = 1.08f;
    // Leave room for the ends of two neighboring sliding doors when both carriages are open.
    private const float CarSpacing = 4.24f;
    private const int CarCount = 3;
    private const float TramDeckHeight = 0.065f;
    private const float TramClearanceHeight = 2.82f;
    internal const int SoloCarriage = 1;

    internal int TramCarCount => tramCars.Count;
    internal Transform TramFrame(int index) => tramCars[index].Frame;
    internal bool TramCarReachedTunnel(int index)
    {
        var car = tramCars[index];
        return car.Frame.localPosition.x + tramRoot!.localPosition.x - car.Width * 0.5f >= TramExitPlane;
    }

    private void BuildTramSideWall(int side, Material wall)
    {
        var x = side * 7.35f;
        var front = DeckZ - RailOpeningHalfWidth;
        var back = DeckZ + RailOpeningHalfWidth;
        if (side > 0)
        {
            var left = TramCartPickup.z - CartOpeningHalfWidth;
            var right = TramCartPickup.z + CartOpeningHalfWidth;
            ShellBox("Side wall before cart passage", new(x, 2.5f, (left - 7.5f) * 0.5f),
                new(0.3f, 5f, left + 7.5f), wall);
            ShellBox("Side wall between cart and rail passages", new(x, 2.5f, (right + front) * 0.5f),
                new(0.3f, 5f, front - right), wall);
            ShellBox("Side wall above cart passage", new(x, (5f + CartOpeningHeight) * 0.5f, TramCartPickup.z),
                new(0.3f, 5f - CartOpeningHeight, 2f * CartOpeningHalfWidth), wall);
        }
        else
            ShellBox("Side wall before tunnel", new(x, 2.5f, (front - 7.5f) * 0.5f), new(0.3f, 5f, front + 7.5f), wall);
        ShellBox("Side wall beyond tunnel", new(x, 2.5f, (back + 7.5f) * 0.5f), new(0.3f, 5f, 7.5f - back), wall);
        ShellBox("Side wall above tunnel", new(x, (RailOpeningHeight + 5f) * 0.5f, DeckZ),
            new(0.3f, 5f - RailOpeningHeight, 2f * RailOpeningHalfWidth), wall);
    }

    private void BuildBaggageTram(bool shared, Material trim, Material dark, Material lens)
    {
        var enamel = Material(new Color32(36, 98, 105, 255));
        var brass = Material(new Color32(179, 138, 62, 255));
        var floor = Material(new Color32(64, 54, 46, 255));
        var red = Material(new Color32(172, 57, 42, 255), true);
        // Carriages travel towards local +X. Return the bag through that opening in the opposite direction.
        TramSurplusSpawn = Node(machinery, "Tram departure tunnel bag feed",
            new(BackWallFace + RailTunnelDepth + 0.70f, 1.34f, DeckZ - 1.02f));
        TramSurplusSpawn.localRotation = Quaternion.LookRotation(Vector3.left);
        tramPassengerOutlet = Node(machinery, "Passenger ejection origin", new(6.55f, 1.22f, DeckZ - 2.26f));
        tramPassengerOutlet.localRotation = Quaternion.LookRotation(new Vector3(-1f, 0f, -0.30f));
        var opening = BigBagDiameter();
        tramRoot = Node(machinery, "Baggage tram", new(0, 0, DeckZ));
        tramBody = tramRoot.gameObject.AddComponent<Rigidbody>();
        tramBody.isKinematic = true;
        tramBody.useGravity = false;
        tramBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var width = LoadSize.x + 0.28f;
        const float front = -1.67f;
        const float back = 1.67f;
        for (var i = 0; i < CarCount; i++)
        {
            var x = (i - SoloCarriage) * CarSpacing;
            var active = !shared && i == SoloCarriage;
            var frame = Node(tramRoot, $"Baggage carriage {i + 1}", new(x, 0f, 0f));
            // The carriage has its own raised floor. Sharing y=0 with the room floor makes both surfaces flicker.
            const float endThickness = 0.16f;
            var interiorWidth = width - 2f * endThickness;
            Box(frame, "Carriage deck", new(0, TramDeckHeight - 0.04f, 0), new(interiorWidth, 0.08f, 3.45f), floor);
            Box(frame, "Curved roof center", new(0, 2.98f, 0), new(width + 0.06f, 0.21f, 3.36f), enamel);
            Box(frame, "Roof fascia", new(0, 2.72f, front), new(width - 0.04f, 0.42f, 0.21f), enamel);
            Box(frame, "Carriage back", new(0, 1.485f, back), new(interiorWidth, 2.84f, 0.18f), enamel);
            Box(frame, "Rear cargo ejector", new(-width * 0.5f - 0.07f, 1.14f, -0.91f), new(0.14f, opening + 0.17f, opening + 0.17f), brass, false);
            Box(frame, "Rear ejector recess", new(-width * 0.5f - 0.15f, 1.14f, -0.91f), new(0.09f, opening, opening), dark, false);
            Box(frame, "Loading sill", new(0, 0.0375f, front - 0.09f), new(interiorWidth - 0.04f, 0.075f, 0.24f), brass);
            Box(frame, "Numberplate mount", new(0, 2.48f, front - 0.12f), new(width - 0.36f, 0.30f, 0.10f), dark, false);
            var ownership = Text(frame, "Carriage ownership", new(0, 2.48f, front - 0.18f), new(width - 0.40f, 0.28f), 2.35f);
            ownership.color = active ? new Color(0.94f, 0.77f, 0.46f) : Color.gray;
            ownership.text = active ? "" : "CLOSED";
            if (i < CarCount - 1)
                Box(frame, "Tram coupler", new(CarSpacing * 0.5f, 0.18f, 0), new(CarSpacing - width + 0.18f, 0.22f, 0.38f), dark, false);
            var doors = new Transform[2];
            foreach (var side in new[] { -1, 1 })
            {
                Box(frame, "Carriage end wall", new(side * (width / 2f - endThickness * 0.5f), 1.46f, 0), new(endThickness, 2.95f, 3.45f), enamel);
                var jamb = side * (width / 2f - 0.46f);
                Box(frame, "Baggage door jamb", new(jamb, 1.415f, front), new(0.64f, 2.89f, 0.18f), enamel);
                Box(frame, "Carriage brass stripe", new(jamb, 0.78f, front - 0.10f), new(0.60f, 0.10f, 0.035f), brass, false);
                var leaf = Node(frame, "Sliding baggage door", new(side * (width / 2f - 0.32f), 1.30f, front + 0.08f));
                Box(leaf, "Door panel", Vector3.zero, new((width - 1.55f) / 2f - 0.018f, 2.44f, 0.13f), enamel);
                Box(leaf, "Door handle", new(-side * 0.25f, 0.04f, -0.09f), new(0.09f, 0.36f, 0.09f), brass, false);
                Box(leaf, "Door accent", new(0, -0.48f, -0.071f), new((width - 1.55f) / 2f, 0.10f, 0.028f), brass, false);
                doors[side > 0 ? 1 : 0] = leaf;
                Box(frame, "Marker light", new(side * (width / 2f - 0.23f), 2.51f, front - 0.12f), new(0.19f, 0.17f, 0.08f), side > 0 ? red : lens, false);
            }
            Lamp(new(0, 2.45f, 0.23f), new Color(1f, 0.81f, 0.58f), 5.2f, frame).intensity = 1.8f;
            var safety = SafeLoadArea(frame, new Vector3(interiorWidth, LoadSize.y - TramDeckHeight, LoadSize.z), TramDeckHeight);
            safety.enabled = active;
            tramCars.Add(new TramCar(frame, doors, ownership, safety, width) { Active = active });
        }

        foreach (var side in new[] { -1, 1 })
            BuildRailTunnel(side, trim);
        foreach (var side in new[] { -1, 1 })
            Box(transform, "Flush tram rail", new(0, 0.012f, DeckZ + side * 0.82f), new(14.28f, 0.024f, 0.082f), brass, false);
        Box(transform, "Stay behind line", new(0, 0.008f, DeckZ - 2.04f), new(12.95f, 0.016f, 0.10f), brass, false);
        passengers = gameObject.AddComponent<BaggagePassengerEjection>();
        MoveTram(0f);
    }

    private void BuildRailTunnel(int side, Material trim)
    {
        var mouth = Node(transform, side > 0 ? "Recessed departure tunnel" : "Recessed entry tunnel",
            new(side * BackWallFace, 0f, DeckZ));
        mouth.localRotation = Quaternion.LookRotation(side > 0 ? Vector3.right : Vector3.left);
        var black = DarkPassageMaterial();
        var width = 2f * RailOpeningHalfWidth;
        var middle = RailTunnelDepth * 0.5f;
        Box(mouth, "Black rail tunnel floor", new(0f, -0.032f, middle),
            new(width, 0.08f, RailTunnelDepth), black);
        Box(mouth, "Black rail tunnel ceiling", new(0f, RailOpeningHeight + 0.028f, middle),
            new(width, 0.056f, RailTunnelDepth), black, false);
        var backing = Box(mouth, "Black rail tunnel backing", new(0f, RailOpeningHeight * 0.5f, RailTunnelDepth),
            new(width + 0.10f, RailOpeningHeight, 0.08f), black, collision: side < 0);
        if (side > 0)
            departureTunnelBacking = backing.GetComponent<BoxCollider>();
        Box(mouth, "Rail tunnel head beam", new(0f, RailOpeningHeight + 0.21f, -0.42f),
            new(width + 0.36f, 0.42f, 0.93f), trim);
        foreach (var edge in new[] { -1, 1 })
        {
            Box(mouth, "Black rail tunnel lining", new(edge * (RailOpeningHalfWidth + 0.035f), RailOpeningHeight * 0.5f, middle),
                new(0.07f, RailOpeningHeight, RailTunnelDepth), black, false);
            Box(mouth, "Rail tunnel return", new(edge * (RailOpeningHalfWidth + 0.14f), RailOpeningHeight * 0.5f, -0.42f),
                new(0.28f, RailOpeningHeight, 0.98f), trim);
        }
    }

    internal void LabelTram(int[] actors)
    {
        for (var i = 0; i < tramCars.Count; i++)
        {
            var side = i < actors.Length ? RivalsBridge.CrewSide(actors[i]) : 0;
            var car = tramCars[i];
            car.Active = i < actors.Length && actors[i] > 0;
            car.Safety.enabled = car.Active && !car.InTransit;
            car.Sign.text = side switch { 1 => "ALLIED EXTRACTION", 2 => "RIVAL EXTRACTION", _ => "CLOSED" };
            car.Sign.color = side switch { 1 => new Color(0.56f, 0.96f, 0.71f), 2 => new Color(1f, 0.49f, 0.33f), _ => Color.gray };
        }
        MoveTram(0f);
    }

    private static float TramDistance(float elapsed) => TrackTravel * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.80f, Travel, elapsed));

    internal void OpenBoardingDoors(float seconds)
    {
        PlayTramBoarding(seconds);
        SetTramDoors(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(seconds / 0.9f)));
    }

    private void MoveTram(float elapsed)
    {
        if (!tramRoot)
            return;
        PlayTramDeparture(elapsed);
        if (elapsed > 0f)
            SetTramDoors(Mathf.Clamp01(elapsed / TramDoorClosure));
        else if (LevelGenerator.Instance && LevelGenerator.Instance.Generated)
            OpenBoardingDoors(MissionClock.Elapsed);
        else
            SetTramDoors(0f);
        var move = TramDistance(elapsed);
        if (elapsed >= TramDoorClosure && !tramPassengersCaptured && passengers)
        {
            // Set the final door pose first, even if a frame skipped the end of the closing animation.
            tramPassengersCaptured = true;
            var boarding = tramCars.Where(car => car.Active)
                .Select(car => new BaggagePassengerEjection.Carriage(car.Frame,
                    new Vector3(car.Safety.size.x, TramClearanceHeight, LoadSize.z), (car.Width + 0.06f) * 0.5f)).ToArray();
            passengers!.Begin(boarding);
        }
        tramBody!.MovePosition(machinery.TransformPoint(new Vector3(move, 0, DeckZ)));
        if (passengers)
            passengers!.Advance(move, TramExitPlane, tramPassengerOutlet!);
        for (var i = 0; i < tramCars.Count; i++)
        {
            var car = tramCars[i];
            if (move > 0f)
            {
                if (!car.InTransit)
                {
                    car.Safety.enabled = false;
                    car.InTransit = true;
                }
                if (TramCarReachedTunnel(i))
                    car.Frame.gameObject.SetActive(false);
            }
        }
        if (move > 0f && departureTunnelBacking && !departureTunnelBacking!.enabled &&
            tramCars.All(car => !car.Frame.gameObject.activeSelf))
            departureTunnelBacking.enabled = true;
    }

    private void SetTramDoors(float closed)
    {
        foreach (var car in tramCars)
        for (var i = 0; i < car.Doors.Length; i++)
        {
            var door = car.Doors[i];
            var side = i == 0 ? -1 : 1;
            door.localPosition = new Vector3(side * Mathf.Lerp(car.Width / 2f - 0.32f, (car.Width - 1.55f) / 4f, car.Active ? closed : 1f),
                door.localPosition.y, door.localPosition.z);
        }
    }

    private sealed class TramCar(Transform frame, Transform[] doors, TextMeshPro sign, BoxCollider safety, float width)
    {
        internal Transform Frame { get; } = frame;
        internal Transform[] Doors { get; } = doors;
        internal TextMeshPro Sign { get; } = sign;
        internal BoxCollider Safety { get; } = safety;
        internal float Width { get; } = width;
        internal bool Active { get; set; }
        internal bool InTransit { get; set; }
    }
}
