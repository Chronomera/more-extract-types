using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed class InspectionTestBag : MonoBehaviour;

internal sealed partial class LiftRoom
{
    internal const int InspectionTestBagButton = -3;
    internal const int InspectionTestCartButton = -4;
    private Transform? inspectionControls;
    private Transform? inspectionDeckPickup;
    private CartReturn? inspectionCartReturn;
    internal bool InspectionTestActive { get; private set; }

    internal void BuildInspectionTests()
    {
        BuildRequiredReturns();
        inspectionControls = Node(transform, "Inspection test controls", new Vector3(3.45f, 1.32f, -7.10f));
        inspectionControls.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var housing = WornMetal(new Color32(49, 57, 61, 255));
        Box(inspectionControls, "Test controls housing", Vector3.zero, new Vector3(1.76f, 0.43f, 0.16f), housing, false);
        BuildInspectionControl("TEST BAG", InspectionTestBagButton, -0.43f, new Color32(58, 111, 77, 255));
        BuildInspectionControl("TEST CART", InspectionTestCartButton, 0.43f, new Color32(55, 91, 127, 255));
        if (ReturnsOnDeck)
            inspectionDeckPickup = Node(transform, "Inspection floor pickup", new Vector3(0f, 0.5f, -3.85f));
    }

    private void BuildInspectionControl(string label, int slot, float x, Color32 color)
    {
        var button = Box(inspectionControls!, label, new Vector3(x, 0f, -0.12f),
            new Vector3(0.75f, 0.29f, 0.10f), Material(color, true)).GetComponent<Collider>();
        ExtractionButton.Add(button, slot);
        var text = Text(inspectionControls!, label + " label", new Vector3(x, 0f, -0.18f), new Vector2(0.72f, 0.27f), 1.8f);
        text.text = label;
        text.color = new Color(0.95f, 0.94f, 0.83f);
    }

    internal void StartInspectionTest(bool cart)
    {
        if (!inspectionControls || !machinery || !machinery.gameObject.activeInHierarchy ||
            !LevelGenerator.Instance || !LevelGenerator.Instance.Generated)
            return;
        if (InspectionTestActive || deckReturning || tubeBag || carrierMoving || inspectionConveyorBag ||
            returnBeltCargo.Count != 0 || selectedReturn is not null || cartReturns.Any(entry => !entry.Delivered))
        {
            InspectionMode.ShowNotice("Wait for the current delivery to clear.");
            return;
        }
        // A completed deck can be parked behind its sealed hatch. Use the room-side floor then.
        var onDeck = ReturnsOnDeck && LoadFrame.position.y - transform.position.y < 1f;
        var pickup = onDeck ? LoadFrame.position : InspectionFloorPickup();
        if (cart && FindInspectionCart(pickup))
        {
            InspectionMode.ShowNotice("Move the cart off the pickup before requesting another.");
            return;
        }
        if (cart && Physics.OverlapBox(pickup + transform.up * 0.45f, new Vector3(0.68f, 0.5f, 0.72f),
            transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore)
            .Any(shape => shape.GetComponentInParent<PhysGrabObject>() || shape.GetComponentInParent<PlayerAvatar>()))
        {
            InspectionMode.ShowNotice("Clear the cart pickup first.");
            return;
        }
        InspectionTestActive = true;
        StartCoroutine(RunInspectionTest(cart, pickup));
    }

    private Vector3 InspectionFloorPickup() => roomKind switch
    {
        ExtractionKind.ConveyorChutes => transform.TransformPoint(new Vector3(5.58f, 0f, -2.06f)),
        ExtractionKind.Gilded => LoadFrame.position,
        _ => cartBay ? cartBay!.position : transform.TransformPoint(new Vector3(0f, 0f, -3.85f))
    };

    private PhysGrabObject? FindInspectionCart(Vector3 pickup)
    {
        foreach (var cart in UnityEngine.Object.FindObjectsByType<PhysGrabCart>(FindObjectsSortMode.None))
        {
            var offset = transform.InverseTransformVector(cart.transform.position - pickup);
            if (Mathf.Abs(offset.y) < 1.2f && new Vector2(offset.x, offset.z).sqrMagnitude < 1.25f * 1.25f &&
                cart.TryGetComponent<PhysGrabObject>(out var physical) && physical.rb && !physical.rb.isKinematic)
                return physical;
        }
        return null;
    }

    private IEnumerator RunInspectionTest(bool cart, Vector3 pickup)
    {
        try
        {
            yield return cart ? RunInspectionCart(pickup) : RunInspectionBag(pickup);
        }
        finally
        {
            InspectionTestActive = false;
        }
    }

    private IEnumerator RunInspectionCart(Vector3 pickup)
    {
        var prefab = Resources.Load<GameObject>("items/item cart medium");
        if (!prefab)
        {
            InspectionMode.ShowNotice("Stock cart unavailable.");
            yield break;
        }
        var staging = new GameObject("Inspection cart staging");
        staging.SetActive(false);
        var rotation = cartBay ? cartBay!.rotation * Quaternion.Euler(0f, 180f, 0f) : transform.rotation;
        var at = pickup + transform.up * 0.53f + (cartBay ? cartBay!.forward * 1.4f : Vector3.zero);
        var instance = Instantiate(prefab, at, rotation, staging.transform);
        var stagedRenderers = cartBay ? instance.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();
        foreach (var renderer in stagedRenderers)
            renderer.forceRenderingOff = true;
        // The stock body and basket work without shop purchase, item-volume or map bindings.
        if (instance.TryGetComponent<ItemAttributes>(out var attributes))
            Destroy(attributes);
        if (instance.TryGetComponent<MapCustom>(out var map))
            Destroy(map);
        if (instance.GetComponentInChildren<ItemVolume>(true) is { } volume && volume)
            volume.gameObject.SetActive(false);
        yield return null;
        instance.transform.SetParent(LevelGenerator.Instance.LevelParent.transform, true);
        Destroy(staging);
        var physical = instance.GetComponent<PhysGrabObject>();
        var deadline = Time.time + 1.5f;
        do
        {
            yield return new WaitForFixedUpdate();
        }
        while (physical && (!physical.rb || physical.rb.isKinematic) && Time.time < deadline);
        if (cartBay && physical && physical.rb && CreateCartReturn(physical, null, 0, 0f) is { } delivery)
        {
            inspectionCartReturn = delivery;
            AdvanceCartBay(delivery, Time.fixedDeltaTime);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            foreach (var renderer in stagedRenderers)
                renderer.forceRenderingOff = false;
            while (physical && !delivery.Delivered)
            {
                AdvanceCartBay(delivery, Time.fixedDeltaTime);
                yield return new WaitForFixedUpdate();
            }
            inspectionCartReturn = null;
        }
        else
            foreach (var renderer in stagedRenderers)
                renderer.forceRenderingOff = false;
        yield return new WaitForSeconds(0.4f);
    }

    private IEnumerator RunInspectionBag(Vector3 pickup)
    {
        var dollars = UnityEngine.Random.Range(1000, 13501);
        var field = dollars <= 5000 ? "surplusValuableSmall" : dollars <= 10000 ? "surplusValuableMedium" : "surplusValuableBig";
        var prefab = AssetManager.instance ? AccessTools.Field(typeof(AssetManager), field).GetValue(AssetManager.instance) as GameObject : null;
        if (!prefab)
        {
            InspectionMode.ShowNotice("Stock money bag unavailable.");
            yield break;
        }
        // Only the closed, unowned end wagon occupies the return lane while the solo tram is parked.
        var endCar = roomKind == ExtractionKind.Expiring ? tramCars[^1].Frame : null;
        var moveCar = endCar && endCar!.gameObject.activeSelf;
        var home = moveCar ? endCar!.localPosition : Vector3.zero;
        if (moveCar)
        {
            yield return MoveInspectionCarriage(endCar!, home + Vector3.right * 5f);
            endCar!.gameObject.SetActive(false);
        }
        var outlet = ReturnsOnDeck ? inspectionDeckPickup! : ArmSurplusReturn(UnityEngine.Random.Range(0, SurplusOutletCount));
        if (ReturnsOnDeck)
        {
            var cart = FindInspectionCart(pickup);
            outlet.position = cart ? BasketOpening(cart!) + transform.up * 0.35f : pickup + transform.up * 0.45f;
        }
        if (roomKind == ExtractionKind.Gilded)
            yield return new WaitForSeconds(0.28f);
        var instance = Instantiate(prefab!, outlet.position, outlet.rotation, LevelGenerator.Instance.LevelParent.transform);
        instance.AddComponent<InspectionTestBag>();
        AccessTools.Field(typeof(ValuableObject), "dollarValueOverride").SetValue(instance.GetComponent<ValuableObject>(), dollars);
        var bag = instance.GetComponent<PhysGrabObject>();
        bag.OverrideIndestructible(1.35f);
        var deadline = Time.time + 1.5f;
        do
        {
            yield return new WaitForFixedUpdate();
        }
        while (bag && (!bag.rb || bag.rb.isKinematic || !ValuableData.TryRead(bag, out _)) && Time.time < deadline);
        if (bag && bag.rb)
        {
            if (bag)
                ReleaseIssuedBag(bag, outlet, null, inspectionTest: true);
            yield return new WaitForSeconds(roomKind == ExtractionKind.Expiring ? 1.7f : 0.6f);
            while (bag && (tubeBag == bag || carrierMoving || returnBeltCargo.Contains(bag) || selectedReturn is not null))
                yield return new WaitForFixedUpdate();
        }
        if (moveCar)
        {
            endCar!.gameObject.SetActive(true);
            yield return MoveInspectionCarriage(endCar, home);
        }
    }

    private static IEnumerator MoveInspectionCarriage(Transform car, Vector3 target)
    {
        while (car && car.localPosition != target)
        {
            car.localPosition = Vector3.MoveTowards(car.localPosition, target, 9f * Time.fixedDeltaTime);
            yield return new WaitForFixedUpdate();
        }
    }
}
