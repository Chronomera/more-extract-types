using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class CargoLift
{
    private static readonly AccessTools.FieldRef<PhysGrabCart, List<PhysGrabObject>> CartContents =
        AccessTools.FieldRefAccess<PhysGrabCart, List<PhysGrabObject>>("itemsInCart");
    private readonly HashSet<PhysGrabCart> scannedCarts = new();
    private readonly List<PhysGrabObject> intakeCarts = new();
    private readonly HashSet<PhysGrabObject> supportedCartCargo = new();
    private readonly HashSet<PhysGrabObject> outsideCartCargo = new();

    private void ScanCarts(int count, Transform deck, bool atIntake)
    {
        scannedCarts.Clear();
        intakeCarts.Clear();
        supportedCartCargo.Clear();
        outsideCartCargo.Clear();
        for (var i = 0; i < count; i++)
        {
            var cart = hits[i].GetComponentInParent<PhysGrabCart>();
            if (!cart || !scannedCarts.Add(cart) || !cart.TryGetComponent<PhysGrabObject>(out var physical) ||
                !physical.rb || !physical.spawned)
                continue;
            var fits = Fits(physical.rb, deck, cart: true) &&
                (Kind != ExtractionKind.Balanced || atIntake || room.PlatformSupports(physical.rb));
            var contents = CartContents(cart);
            if (fits)
            {
                intakeCarts.Add(physical);
                if (contents is not null)
                    supportedCartCargo.UnionWith(contents);
            }
            else if (contents is not null)
                outsideCartCargo.UnionWith(contents);
        }
        outsideCartCargo.ExceptWith(supportedCartCargo);
    }

    private void CaptureCarts(int actor = 0)
    {
        foreach (var cart in intakeCarts)
        {
            if (!cart || !cart.rb || cart.rb.isKinematic ||
                Kind == ExtractionKind.Gilded && (cart.grabbed || cart.grabbedLocal))
                continue;
            var contents = CartContents(cart.GetComponent<PhysGrabCart>());
            room.QueueCartReturn(cart, contents?.Where(item => item && !arrived.Contains(
                ValuableData.TryRead(item, out var valuable) ? CargoId(valuable) : 0)), actor);
        }
    }
}
