using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private static readonly Vector3 QuantityCartPickup = new(5.22f, 0f, -0.15f);
    private static readonly Vector3 WeightCartPickup = new(5.28f, 0f, -4.52f);
    private static readonly Vector3 TramCartPickup = new(4.77f, 0f, -1.83f);
    private const float CartOpeningHalfWidth = 1.03f;
    private const float CartOpeningHeight = 1.67f;
    private const float TramCartRecessDepth = 0.45f;
    private static readonly Action<PhysGrabber, int, float> ReleaseCartGrab =
        AccessTools.MethodDelegate<Action<PhysGrabber, int, float>>(AccessTools.DeclaredMethod(typeof(PhysGrabber), "ReleaseObject"));
    private readonly List<CartReturn> cartReturns = new();
    private Transform? cartBay;
    private bool cartReturnsStarted;
    private Material? darkPassage;

    internal bool HasQueuedCarts => cartReturns.Count != 0 && !cartReturnsStarted;

    private void BuildCartBay(Material steel, Material accent)
    {
        if (ReturnsOnDeck || roomKind is ExtractionKind.ConveyorChutes or ExtractionKind.Gilded)
            return;
        var (at, direction, feed) = roomKind switch
        {
            ExtractionKind.Quantity => (QuantityCartPickup, Vector3.left, 1.12f),
            ExtractionKind.WeightPrecision => (WeightCartPickup, Vector3.left, 1.06f),
            ExtractionKind.ValuePrecision => (new Vector3(-5.00f, 0f, 1.83f), Vector3.right, 1.12f),
            ExtractionKind.Expiring => (TramCartPickup, Vector3.left, BackWallFace - TramCartPickup.x),
            _ => (new Vector3(5.14f, 0f, -1.35f), Vector3.left, 1.84f)
        };
        cartBay = Node(transform, "Cart pickup bay", at);
        cartBay.localRotation = Quaternion.LookRotation(direction);
        cartBayFeed = feed;
        cartBayWallDistance = (BackWallFace - Mathf.Abs(at.x)) / Mathf.Abs(direction.x);
        Box(cartBay, "Recessed cart pickup mat", new(0f, 0.01f, 0f), new(1.60f, 0.02f, 2.45f), steel, false);
        var recess = Node(cartBay, "Recessed cart passage", new(0f, 0f, -feed));
        var shadow = DarkPassageMaterial();
        const float halfOpening = CartOpeningHalfWidth;
        const float headroom = CartOpeningHeight;
        var wallMounted = roomKind == ExtractionKind.Expiring;
        var depth = wallMounted ? TramCartRecessDepth : Mathf.Min(cartBayWallDistance - feed - 0.07f, 0.39f);
        foreach (var side in new[] { -1, 1 })
        {
            Box(cartBay, "Painted cart guide", new(side * 0.77f, 0.014f, 0f), new(0.08f, 0.014f, 2.40f), accent, false);
            Box(recess, "Cart return portal jamb", new(side * (halfOpening + 0.07f), headroom * 0.5f, 0f),
                new(0.14f, headroom, 0.19f), steel, false);
            Box(recess, "Black passage side", new(side * (halfOpening + 0.025f), headroom * 0.5f, -depth * 0.5f),
                new(0.05f, headroom, depth), shadow, false);
        }
        Box(recess, "Cart return portal header", new(0f, headroom + 0.07f, 0f),
            new(2f * halfOpening + 0.28f, 0.14f, 0.19f), steel, false);
        Box(recess, "Black passage ceiling", new(0f, headroom + 0.025f, -depth * 0.5f),
            new(2f * halfOpening, 0.05f, depth), shadow, false);
        Box(recess, "Black passage floor", new(0f, 0.008f, -depth * 0.5f),
            new(2f * halfOpening, 0.014f, depth), shadow, false);
        // The shadow screen hides the surrounding scenery. The blocker sits farther back, beyond the chassis clearance.
        Box(recess, "Black passage backing", new(0f, headroom * 0.5f, -depth),
            new(2f * halfOpening + 0.10f, headroom, 0.06f), shadow, false);
        var end = at - direction * cartBayWallDistance;
        var blockerX = BackWallFace + (wallMounted ? depth + 0.05f : -0.075f);
        var blocker = Box(transform, "Inset cart passage wall", new(Mathf.Sign(at.x) * blockerX, headroom * 0.5f, end.z),
            new(0.07f, headroom, 2f * halfOpening + 0.10f), shadow);
        blocker.GetComponent<Renderer>().enabled = false;
    }

    private float cartBayFeed;
    private float cartBayWallDistance;

    private Material DarkPassageMaterial()
    {
        if (darkPassage)
            return darkPassage!;
        var shader = Shader.Find("Unlit/Color");
        if (!shader)
        {
            var black = Material(Color.black);
            foreach (var property in new[] { "_Glossiness", "_Smoothness", "_SpecularHighlights", "_GlossyReflections", "_EnvironmentReflections" })
                if (black.HasProperty(property))
                    black.SetFloat(property, 0f);
            black.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            black.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            black.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return darkPassage = black;
        }
        darkPassage = new Material(shader) { color = Color.black };
        materials.Add(darkPassage);
        return darkPassage;
    }

    internal void QueueCartReturn(PhysGrabObject physical, IEnumerable<PhysGrabObject>? contents, int actor)
    {
        if (cartReturns.Any(entry => entry.Cart.Physical == physical) || (!ReturnsOnDeck && !cartBay))
            return;
        if (CreateCartReturn(physical, contents, actor, cartReturns.Count * 2.31f) is { } delivery)
            cartReturns.Add(delivery);
    }

    private CartReturn? CreateCartReturn(PhysGrabObject physical, IEnumerable<PhysGrabObject>? contents, int actor, float parkingOffset)
    {
        var body = physical.rb;
        var shapes = physical.GetComponentsInChildren<Collider>()
            .Where(shape => shape.enabled && !shape.isTrigger && shape.attachedRigidbody == body).ToArray();
        if (shapes.Length == 0)
            return null;
        var foot = shapes.Min(shape => shape.bounds.min.y);
        var localGrab = PhysGrabber.instance;
        if (localGrab && localGrab.grabbed && localGrab.grabbedObjectTransform == physical.transform)
            ReleaseCartGrab(localGrab, -1, 0f);
        var basket = physical.GetComponentInChildren<PhysGrabInCart>()?.GetComponent<Collider>();
        var members = contents?.Where(item => item && item.rb && !item.grabbed && !item.grabbedLocal && !item.rb.isKinematic)
            .Where(item => basket && basket!.bounds.Contains(item.rb.worldCenterOfMass))
            .Distinct().Select(item => new CartReturnBody(item, body.position, body.rotation)).ToArray() ?? [];
        var bayPosition = Vector3.zero;
        var bayRotation = Quaternion.identity;
        var feed = 0f;
        if (cartBay)
        {
            var bay = cartBay!;
            // Additional carriages share the portal and park further along the approach.
            bayPosition = bay.position + bay.forward * parkingOffset + bay.up * (body.position.y - foot + 0.075f);
            bayRotation = bay.rotation * Quaternion.Euler(0f, 180f, 0f);
            var outside = transform.right * Mathf.Sign(bay.localPosition.x);
            var projectedWall = body.rotation * (Quaternion.Inverse(bayRotation) * outside);
            var rear = shapes.Max(shape => Vector3.Dot(shape.bounds.center - body.position, projectedWall) +
                Vector3.Dot(shape.bounds.extents, new Vector3(Mathf.Abs(projectedWall.x), Mathf.Abs(projectedWall.y), Mathf.Abs(projectedWall.z))));
            var recess = roomKind == ExtractionKind.Expiring ? TramCartRecessDepth : 0f;
            feed = Mathf.Clamp(cartBayWallDistance + recess - (rear + 0.15f) / Mathf.Abs(Vector3.Dot(bay.forward, transform.right)), 0f, cartBayFeed);
        }
        return new CartReturn(new CartReturnBody(physical, body.position, body.rotation), members,
            LoadFrame.InverseTransformPoint(body.position), Quaternion.Inverse(LoadFrame.rotation) * body.rotation,
            bayPosition, bayRotation, feed, actor);
    }

    internal void StartCartReturns()
    {
        if (!HasQueuedCarts)
            return;
        cartReturnsStarted = true;
        if (ReturnsOnDeck)
            StartDeckReturn(null);
    }

    private void UpdateCartReturns(float delta)
    {
        if (!cartReturnsStarted)
            return;
        for (var i = 0; i < cartReturns.Count; i++)
        {
            var delivery = cartReturns[i];
            if (delivery.Delivered)
                continue;
            if (ReturnsOnDeck)
            {
                delivery.Move(LoadFrame.TransformPoint(delivery.DeckPosition), LoadFrame.rotation * delivery.DeckRotation, !deckReturning);
                continue;
            }
            if (i > 0 && !cartReturns[i - 1].Delivered)
                continue;
            AdvanceCartBay(delivery, delta);
        }
    }

    private void AdvanceCartBay(CartReturn delivery, float delta)
    {
        delivery.Elapsed += delta;
        var bay = cartBay!;
        var path = bay.InverseTransformPoint(delivery.BayPosition).z + delivery.Feed;
        var remaining = Mathf.Max(0f, path - delivery.Elapsed * 2.75f);
        delivery.Move(delivery.BayPosition - bay.forward * remaining, delivery.BayRotation, remaining == 0f);
    }

    private CartReturn? CartForBag(int actor) => roomKind is ExtractionKind.Gilded or ExtractionKind.ConveyorChutes ? null :
        cartReturns.FirstOrDefault(delivery => delivery.Actor == actor && delivery.Cart.Physical && !delivery.BagAssigned);

    private PhysGrabObject? CartAtPickup(CartReturn? delivery)
    {
        if (delivery is not { Delivered: true } || !delivery.Cart.Physical)
            return null;
        var cart = delivery.Cart.Physical;
        var target = ReturnsOnDeck ? LoadFrame.TransformPoint(delivery.DeckPosition) : delivery.BayPosition;
        return Vector3.ProjectOnPlane(cart.transform.position - target, transform.up).sqrMagnitude < 0.85f * 0.85f ?
            cart : null;
    }

    private static Vector3 BasketOpening(PhysGrabObject cart)
    {
        var basket = cart.GetComponentInChildren<PhysGrabInCart>();
        if (basket && basket!.TryGetComponent<BoxCollider>(out var trigger))
        {
            var at = trigger.transform.TransformPoint(trigger.center);
            // The native membership trigger extends above the rim to keep tracking a typical stack.
            var rim = cart.GetComponentsInChildren<Collider>().Where(shape =>
                shape.enabled && !shape.isTrigger && shape.attachedRigidbody == cart.rb)
                .Select(shape => shape.bounds.max.y).DefaultIfEmpty(at.y + 0.31f).Max();
            return new Vector3(at.x, rim, at.z);
        }
        return cart.transform.position + Vector3.up * 0.57f;
    }

    private sealed class CartReturn(CartReturnBody cart, CartReturnBody[] cargo, Vector3 deckPosition,
        Quaternion deckRotation, Vector3 bayPosition, Quaternion bayRotation, float feed, int actor)
    {
        internal CartReturnBody Cart { get; } = cart;
        internal Vector3 DeckPosition { get; } = deckPosition;
        internal Quaternion DeckRotation { get; } = deckRotation;
        internal Vector3 BayPosition { get; } = bayPosition;
        internal Quaternion BayRotation { get; } = bayRotation;
        internal float Feed { get; } = feed;
        internal int Actor { get; } = actor;
        internal float Elapsed { get; set; }
        internal bool Delivered { get; private set; }
        internal bool BagAssigned { get; set; }

        internal void Move(Vector3 at, Quaternion rotation, bool finished)
        {
            Cart.Move(at, rotation, finished);
            foreach (var member in cargo)
                member.Move(at, rotation, finished);
            Delivered = finished;
        }

        internal void Restore()
        {
            if (Delivered)
                return;
            Cart.Restore();
            foreach (var member in cargo)
                member.Restore();
        }
    }

    private sealed class CartReturnBody
    {
        internal PhysGrabObject Physical { get; }
        private readonly Vector3 offset;
        private readonly Quaternion orientation;
        private readonly bool collisions;

        internal CartReturnBody(PhysGrabObject physical, Vector3 parentPosition, Quaternion parentRotation)
        {
            Physical = physical;
            var body = physical.rb;
            var inverse = Quaternion.Inverse(parentRotation);
            offset = inverse * (body.position - parentPosition);
            orientation = inverse * body.rotation;
            collisions = body.detectCollisions;
            physical.OverrideGrabDisable(0.15f);
            body.isKinematic = true;
            body.detectCollisions = false;
        }

        internal void Move(Vector3 at, Quaternion rotation, bool finished)
        {
            if (!Physical || !Physical.rb)
                return;
            var body = Physical.rb;
            var position = at + rotation * offset;
            var angle = rotation * orientation;
            if (!finished)
            {
                Physical.OverrideGrabDisable(0.12f);
                body.MovePosition(position);
                body.MoveRotation(angle);
                return;
            }
            body.position = position;
            body.rotation = angle;
            Restore();
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        internal void Restore() => ReleaseBagGuide(Physical, collisions);
    }
}
