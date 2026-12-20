using Photon.Pun;
using UnityEngine;
using UnityEngine.Events;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private static Transform GrabbablePiece(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        var part = Box(parent, name, position, size, material);
        part.gameObject.tag = "Phys Grab Object";
        var layer = LayerMask.NameToLayer("PhysGrabObject");
        if (layer >= 0)
            part.gameObject.layer = layer;
        part.gameObject.AddComponent<PhysGrabObjectCollider>();
        return part;
    }

    private static PhysGrabObject AddGrabbable(Transform frame, bool shared)
    {
        var view = frame.gameObject.AddComponent<PhotonView>();
        var sync = frame.gameObject.AddComponent<PhotonTransformView>();
        if (shared)
        {
            view.ObservedComponents = [sync];
            view.Synchronization = ViewSynchronization.UnreliableOnChange;
        }
        // Runtime components need the events normally deserialized by stock prefabs.
        var impacts = frame.gameObject.AddComponent<PhysGrabObjectImpactDetector>();
        impacts.destroyDisable = true;
        impacts.playerHurtDisable = true;
        impacts.particleDisable = true;
        impacts.indestructibleBreakEffects = false;
        impacts.onAllImpacts = new UnityEvent();
        impacts.onImpactLight = new UnityEvent();
        impacts.onImpactMedium = new UnityEvent();
        impacts.onImpactHeavy = new UnityEvent();
        impacts.onAllBreaks = new UnityEvent();
        impacts.onBreakLight = new UnityEvent();
        impacts.onBreakMedium = new UnityEvent();
        impacts.onBreakHeavy = new UnityEvent();
        impacts.onDestroy = new UnityEvent();
        impacts.onHurtColliderHit = new UnityEvent();
        return frame.gameObject.AddComponent<PhysGrabObject>();
    }
}
