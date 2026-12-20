using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

internal static class MissionClock
{
    private static readonly AccessTools.FieldRef<RunManager, int> LevelsCompleted =
        AccessTools.FieldRefAccess<RunManager, int>("levelsCompleted");
    private static LevelGenerator? current;
    private static double started;

    internal static int Level => RunManager.instance ? Math.Clamp(LevelsCompleted(RunManager.instance) + 1, 1, 1_000) : 1;

    internal static float Elapsed => current && current == LevelGenerator.Instance && current!.Generated
        ? (float)Math.Max(0d, Time.timeAsDouble - started)
        : 0f;

    internal static void AfterGeneration(LevelGenerator __instance)
    {
        if (!__instance.Generated || current == __instance)
            return;
        current = __instance;
        started = Time.timeAsDouble;
    }
}
