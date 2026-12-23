using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace MoreExtractTypes;

[BepInPlugin(Id, "More Extract Types", "1.7.7")]
[BepInDependency("repo.rivals", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(ConfirmButtonId, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Id = "com.manaengine.weightedextract";
    private const string ConfirmButtonId = "com.github.zehsteam.ExtractionPointConfirmButton";
    internal static bool ConfirmButtonLoaded => Chainloader.PluginInfos.TryGetValue(ConfirmButtonId, out var plugin) && plugin.Instance;
    private static readonly Guid GameBuild = new("96f57d40-dcbf-47f6-9f2d-c2b21df972b3");
    private Harmony? patches;
    private TestHotkeys testHotkeys = null!;
    internal static ManualLogSource Log { get; private set; } = null!;
    internal static ConfigEntry<float> Threshold { get; private set; } = null!;
    internal static ConfigEntry<int> Appearance { get; private set; } = null!;
    internal static ConfigEntry<Region> GlobalDefault { get; private set; } = null!;
    internal static ExtractionSettings Settings { get; private set; } = null!;
    private static LevelGenerator? selectionLevel;
    private static ExtractionSelection selection = new();
    internal static ExtractionSelection Selection
    {
        get
        {
            if (selectionLevel != LevelGenerator.Instance)
            {
                selectionLevel = LevelGenerator.Instance;
                selection = new ExtractionSelection();
            }
            return selection;
        }
    }

    private void Awake()
    {
        Log = Logger;
        if (typeof(LevelGenerator).Module.ModuleVersionId != GameBuild)
        {
            Log.LogWarning("More Extract Types supports the inspected R.E.P.O. v0.5.4 build. The lift is disabled on this assembly.");
            return;
        }

        Threshold = Config.Bind("Lift", "RequiredMass", 16f,
            new ConfigDescription("Total base mass required to launch.", new AcceptableValueRange<float>(1f, 100f)));
        Appearance = Config.Bind("Placement", "ChancePercent", 100,
            new ConfigDescription("Chance in percent to look for a bonus room on each supported mission.", new AcceptableValueRange<int>(0, 100)));
        GlobalDefault = Config.Bind("Placement", "GlobalDefault", Region.None,
            "Room theme for maps without a native assignment. Choose None, Station, Museum, Academy, or Manor.");
        Settings = new ExtractionSettings(Config);
        testHotkeys = new TestHotkeys(Config);
        patches = new Harmony(Id);
        try
        {
            patches.Patch(AccessTools.DeclaredMethod(typeof(LevelGenerator), "GenerateConnectObjects"),
                prefix: new HarmonyMethod(typeof(Placement), nameof(Placement.BeforeConnections)));
            patches.Patch(AccessTools.DeclaredMethod(typeof(LevelGenerator), "GenerateDoneApply"),
                postfix: new HarmonyMethod(typeof(MissionClock), nameof(MissionClock.AfterGeneration)));
            InspectionMode.Install(patches);
            StandardExtractions.Install(patches);
            SoloRequiredRoom.Install(patches);
            ExtractionFrogSafety.Install(patches);
            GildedLandingPad.Install(patches);
            ExtractionRevival.Install(patches);
            RivalsBridge.SetBonusRevivalPending(ExtractionRevival.SharedWipeHeld);
            patches.Patch(AccessTools.DeclaredMethod(typeof(PhysGrabber), "StartGrabbingPhysObject"),
                postfix: new HarmonyMethod(typeof(LiftRoom), nameof(LiftRoom.AfterNativeGrab)));
            patches.Patch(AccessTools.DeclaredMethod(typeof(PhysGrabber), "StartGrabbingPhysObject"),
                postfix: new HarmonyMethod(typeof(ExtractionButton), nameof(ExtractionButton.OnGrab)));
            if (RivalsBridge.Available)
                patches.Patch(AccessTools.DeclaredMethod(typeof(MultiplayerPool), "Instantiate"),
                    prefix: new HarmonyMethod(typeof(RivalsLiftNetwork), nameof(RivalsLiftNetwork.CreatePrefab)));
            Log.LogInfo(RivalsBridge.Available ? "More Extract Types ready with Rivals support." : "More Extract Types ready (solo).");
        }
        catch (Exception error)
        {
            RivalsBridge.SetBonusRevivalPending(null);
            ExtractionRevival.Uninstall();
            patches.UnpatchSelf();
            patches = null;
            Log.LogError(error);
        }
    }

    private void Update()
    {
        if (patches is not null)
        {
            InspectionMode.Update(testHotkeys);
            SoloExtractionTest.Update(testHotkeys);
            RivalsLiftNetwork.Advertise();
        }
    }

    private void OnGUI()
    {
        if (patches is not null)
        {
            InspectionMode.Draw(testHotkeys);
            SoloExtractionTest.Draw(testHotkeys);
        }
    }

    private void OnDestroy()
    {
        StandardExtractions.Clear();
        SoloRequiredRoom.Clear();
        RivalsBridge.SetBonusRevivalPending(null);
        ExtractionRevival.Uninstall();
        patches?.UnpatchSelf();
    }
}


