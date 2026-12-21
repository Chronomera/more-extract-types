using UnityEngine;
using UnityEngine.InputSystem;

namespace MoreExtractTypes;

internal static class SoloExtractionTest
{
    private static LevelGenerator? attemptedLevel;
    private static LevelGenerator? reportWhenGenerated;
    private static ExtractionKind? queued;
    private static int choice = Array.IndexOf(InspectionMode.Kinds, ExtractionKind.Weighted);
    private static bool pickerOpen;
    private static string notice = "";
    private static float noticeUntil;

    internal static bool Attempted(LevelGenerator level) => attemptedLevel == level;

    internal static bool TryTake(LevelGenerator level, out ExtractionKind kind)
    {
        kind = default;
        if (Attempted(level) || queued is not { } requested || SemiFunc.IsMultiplayer() || !level.Level ||
            !SemiFunc.RunIsLevel(level.Level) || SemiFunc.RunIsTutorial())
            return false;
        ClearPending();
        attemptedLevel = level;
        kind = requested;
        return true;
    }

    internal static void Report(LevelGenerator level, ExtractionKind kind, string? failure = null)
    {
        var name = InspectionMode.Name(kind);
        notice = failure is null ? $"{name} placed in this solo mission." : $"Could not place {name}: {failure}";
        noticeUntil = 0f;
        reportWhenGenerated = level;
        Plugin.Log.LogInfo(notice);
    }

    internal static void ClearPending()
    {
        queued = null;
        pickerOpen = false;
        reportWhenGenerated = null;
        noticeUntil = 0f;
    }

    internal static void Arm(ExtractionKind kind)
    {
        var index = Array.IndexOf(InspectionMode.Kinds, kind);
        if (index < 0)
            return;
        InspectionMode.ClearPending();
        choice = index;
        queued = kind;
        pickerOpen = false;
        ShowNotice($"{InspectionMode.Name(kind)} armed for the next solo mission.");
    }

    internal static void Update()
    {
        if (reportWhenGenerated && reportWhenGenerated!.Generated)
        {
            reportWhenGenerated = null;
            noticeUntil = Time.unscaledTime + 10f;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null || !SemiFunc.NoTextInputsActive())
            return;
        if (keyboard.f5Key.wasPressedThisFrame)
        {
            if (keyboard.ctrlKey.isPressed)
            {
                ClearPending();
                ShowNotice("Single extraction test cancelled.");
            }
            else
                pickerOpen = !pickerOpen;
            return;
        }
        if (!pickerOpen)
            return;

        var kinds = InspectionMode.Kinds;
        if (keyboard.leftArrowKey.wasPressedThisFrame)
            choice = (choice + kinds.Length - 1) % kinds.Length;
        else if (keyboard.rightArrowKey.wasPressedThisFrame)
            choice = (choice + 1) % kinds.Length;
        else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            Arm(kinds[choice]);
    }

    internal static void Draw()
    {
        var width = Mathf.Min(510f, Screen.width - 24f);
        if (pickerOpen)
        {
            GUI.Box(new Rect(12f, 78f, width, 75f), "");
            GUI.Label(new Rect(22f, 83f, width - 20f, 22f), "Next solo mission · bonus extraction");
            GUI.Label(new Rect(22f, 105f, width - 20f, 22f), $"‹  {InspectionMode.Name(InspectionMode.Kinds[choice])}  ›");
            GUI.Label(new Rect(22f, 127f, width - 20f, 20f), "← → Choose   Enter Arm   F5 Close   Ctrl+F5 Cancel");
        }
        else if (queued is { } kind)
            GUI.Box(new Rect(12f, 78f, width, 28f), $"Next solo mission: {InspectionMode.Name(kind)} · Ctrl+F5 to cancel");
        else if (Time.unscaledTime < noticeUntil)
            GUI.Box(new Rect(12f, 78f, width, 28f), notice);
    }

    private static void ShowNotice(string message)
    {
        reportWhenGenerated = null;
        notice = message;
        noticeUntil = Time.unscaledTime + 5f;
        Plugin.Log.LogInfo(message);
    }
}
