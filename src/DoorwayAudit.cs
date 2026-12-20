using UnityEngine;
using UnityEngine.AI;

namespace MoreExtractTypes;

internal readonly record struct DoorwayResult(int MissingFloor, int BlockedSamples, int HingeSamples, float LargestStep, bool? NativePath,
    string Blockers)
{
    internal bool Clear => MissingFloor == 0 && BlockedSamples == 0 && LargestStep <= 0.07f && NativePath != false;
    internal string Short => !Clear ? "check threshold (see log)" : HingeSamples > 0 ? "threshold clear, hinged door" : "threshold clear";

    internal string Description => FormattableString.Invariant(
        $"{MissingFloor} missing floor samples, {BlockedSamples} fixed clearance hits, {HingeSamples} hinged-door samples, {LargestStep * 100:0.#} cm largest step; native NavMesh {(NativePath.HasValue ? (NativePath.Value ? "connected" : "gap") : "not applicable")}") +
        (string.IsNullOrEmpty(Blockers) ? "" : $"; clearance hits: {Blockers}");
}

internal static class DoorwayAudit
{
    internal static DoorwayResult Check(Transform room, bool nativeDoorway)
    {
        var edge = -LiftRoom.RoomWidth * 0.5f;
        var missing = 0;
        var blocked = 0;
        var hinged = 0;
        var step = 0f;
        var hits = new Collider[32];
        var blockers = new HashSet<string>(StringComparer.Ordinal);
        var hingeLayer = LayerMask.NameToLayer("PhysGrabObjectHinge");
        foreach (var lane in new[] { -0.65f, 0f, 0.65f })
        {
            Vector3? previous = null;
            for (var i = -10; i <= 10; i++)
            {
                var point = room.TransformPoint(new Vector3(lane, 0f, edge + i * 0.12f));
                if (!TryFloor(point, out var floor))
                {
                    missing++;
                    previous = null;
                    continue;
                }
                if (previous is { } last)
                    step = Mathf.Max(step, Mathf.Abs(floor.y - last.y));
                var hitCount = Physics.OverlapBoxNonAlloc(floor + Vector3.up * 0.96f, new Vector3(0.16f, 0.80f, 0.06f),
                    hits, room.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                var fixedHit = false;
                var hingeHit = false;
                for (var j = 0; j < hitCount; j++)
                {
                    var collider = hits[j];
                    var layer = collider.gameObject.layer;
                    if (layer == hingeLayer && collider.attachedRigidbody)
                        hingeHit = true;
                    else
                    {
                        fixedHit = true;
                        if (blockers.Count < 6)
                            blockers.Add($"{collider.name} ({LayerMask.LayerToName(layer)})");
                    }
                }
                if (fixedHit)
                    blocked++;
                if (hingeHit)
                    hinged++;
                previous = floor;
            }
        }

        var outside = room.TransformPoint(new Vector3(0f, 0f, edge - 1.2f));
        var inside = room.TransformPoint(new Vector3(0f, 0f, edge + 1.2f));
        bool? path = nativeDoorway ? DirectPath(outside, inside) : null;
        return new DoorwayResult(missing, blocked, hinged, step, path,
            string.Join(", ", blockers.OrderBy(name => name, StringComparer.Ordinal)));
    }

    internal static bool TryFloor(Vector3 point, out Vector3 floor)
    {
        var found = Physics.Raycast(point + Vector3.up * 0.4f, Vector3.down, out var hit, 0.64f,
            Physics.AllLayers, QueryTriggerInteraction.Ignore) && hit.normal.y >= 0.7f;
        floor = found ? hit.point : point;
        return found;
    }

    internal static bool Blocked(Vector3 floor, Quaternion orientation, float halfWidth = 0.35f, float halfDepth = 0.35f) =>
        Physics.CheckBox(floor + Vector3.up * 0.96f, new Vector3(halfWidth, 0.80f, halfDepth), orientation,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);

    private static bool DirectPath(Vector3 outside, Vector3 inside) =>
        NavMesh.SamplePosition(outside, out var start, 0.42f, NavMesh.AllAreas) &&
        NavMesh.SamplePosition(inside, out var end, 0.42f, NavMesh.AllAreas) &&
        !NavMesh.Raycast(start.position, end.position, out _, NavMesh.AllAreas);
}
