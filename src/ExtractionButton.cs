using Photon.Pun;
using UnityEngine;

namespace MoreExtractTypes;

internal sealed class ExtractionButton : MonoBehaviour
{
    private int slot;

    internal static void Add(Collider collider, int slot = -1)
    {
        var target = collider.gameObject;
        target.tag = "Phys Grab Object";
        target.layer = LayerMask.NameToLayer("StaticGrabObject");
        target.AddComponent<PhotonView>();
        var beam = target.AddComponent<StaticGrabObject>();
        beam.colliderTransform = target.transform;
        beam.uiPosition = target.transform;
        target.AddComponent<ExtractionButton>().slot = slot;
    }

    internal static void OnGrab(PhysGrabber __instance, RaycastHit __0, PhysGrabObject? __1)
    {
        if (__1 || !__instance.isLocal || !__instance.grabbed || !__0.collider ||
            __instance.grabbedObjectTransform != __0.collider.transform ||
            !__0.collider.TryGetComponent<ExtractionButton>(out var button))
            return;
        button.Press();
    }

    internal static void ReadInspectionInteraction()
    {
        if (!SemiFunc.InputDown(InputKey.Interact))
            return;
        var camera = SemiFunc.MainCamera();
        if (camera && Physics.Raycast(camera.transform.position, camera.transform.forward, out var hit, 3f,
            Physics.AllLayers, QueryTriggerInteraction.Ignore) && hit.collider.TryGetComponent<ExtractionButton>(out var button) &&
            button.slot is LiftRoom.InspectionTestBagButton or LiftRoom.InspectionTestCartButton)
            button.Press();
    }

    private void Press()
    {
        var lift = GetComponentInParent<CargoLift>();
        if (lift)
            lift.TryActivate(slot);
    }
}
