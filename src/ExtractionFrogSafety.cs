using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal static class ExtractionFrogSafety
{
    private static readonly HashSet<BoxCollider> Areas = new();
    private static readonly HashSet<PhysGrabObject> Committed = new();
    private static readonly System.Reflection.FieldInfo NativeCart = AccessTools.DeclaredField(typeof(PhysGrabObjectImpactDetector), "inCart");
    private static readonly AccessTools.FieldRef<PhysGrabObjectImpactDetector, bool> InCart =
        AccessTools.FieldRefAccess<PhysGrabObjectImpactDetector, bool>(NativeCart);
    private static readonly AccessTools.FieldRef<Trap, bool> Active = AccessTools.FieldRefAccess<Trap, bool>("trapActive");
    private static readonly Action<FrogTrap> Stop = AccessTools.MethodDelegate<Action<FrogTrap>>(
        AccessTools.DeclaredMethod(typeof(FrogTrap), "TrapStop"));

    internal static void Install(Harmony patches)
    {
        var safety = new HarmonyMethod(typeof(ExtractionFrogSafety), nameof(UseExtractionArea));
        patches.Patch(AccessTools.DeclaredMethod(typeof(FrogTrap), "Update"),
            prefix: new HarmonyMethod(typeof(ExtractionFrogSafety), nameof(StopOnDeck)), transpiler: safety);
        patches.Patch(AccessTools.DeclaredMethod(typeof(FrogTrap), "FrogJump"), transpiler: safety);
    }

    internal static void AddArea(BoxCollider area) => Areas.Add(area);
    internal static void RemoveArea(BoxCollider area) => Areas.Remove(area);
    internal static void Commit(PhysGrabObject cargo) => Committed.Add(cargo);
    internal static void Release(PhysGrabObject? cargo)
    {
        if (cargo is not null)
            Committed.Remove(cargo);
    }

    private static void StopOnDeck(FrogTrap __instance)
    {
        if (Active(__instance) && __instance.TryGetComponent<PhysGrabObject>(out var physical) && OnExtract(physical))
            Stop(__instance);
    }

    private static IEnumerable<CodeInstruction> UseExtractionArea(IEnumerable<CodeInstruction> source)
    {
        var safe = AccessTools.DeclaredMethod(typeof(ExtractionFrogSafety), nameof(IsCarried));
        foreach (var instruction in source)
        {
            if (instruction.LoadsField(NativeCart))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = safe;
            }
            yield return instruction;
        }
    }

    private static bool IsCarried(PhysGrabObjectImpactDetector detector) => InCart(detector) ||
        (detector.TryGetComponent<PhysGrabObject>(out var physical) && OnExtract(physical));

    private static bool OnExtract(PhysGrabObject physical)
    {
        // The committed body stops receiving trigger events before it is consumed.
        if (Committed.Contains(physical))
            return true;
        if (!physical.rb || physical.grabbed || physical.grabbedLocal)
            return false;
        var position = physical.rb.worldCenterOfMass;
        foreach (var area in Areas)
        {
            if (!area || !area.enabled || !area.gameObject.activeInHierarchy || area.gameObject.scene != physical.gameObject.scene)
                continue;
            var point = area.transform.InverseTransformPoint(position) - area.center;
            var half = area.size * 0.5f;
            if (Mathf.Abs(point.x) <= half.x && Mathf.Abs(point.z) <= half.z && point.y <= half.y &&
                point.y >= -half.y - 0.06f)
                return true;
        }
        return false;
    }
}
