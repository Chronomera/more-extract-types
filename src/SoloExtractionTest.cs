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

    internal static void Update(TestHotkeys hotkeys)
    {
        if (reportWhenGenerated && reportWhenGenerated!.Generated)
        {
            reportWhenGenerated = null;
            noticeUntil = Time.unscaledTime + 10f;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null || !SemiFunc.NoTextInputsActive())
            return;
        if (TestHotkeys.Pressed(keyboard, hotkeys.SoloTest))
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
        if (TestHotkeys.Pressed(keyboard, hotkeys.PickerPrevious))
            choice = (choice + kinds.Length - 1) % kinds.Length;
        else if (TestHotkeys.Pressed(keyboard, hotkeys.PickerNext))
            choice = (choice + 1) % kinds.Length;
        else if (TestHotkeys.Pressed(keyboard, hotkeys.PickerConfirm) || TestHotkeys.Pressed(keyboard, hotkeys.PickerAlternateConfirm))
            Arm(kinds[choice]);
    }

    internal static void Draw(TestHotkeys hotkeys)
    {
        var width = Mathf.Min(510f, Screen.width - 24f);
        if (pickerOpen)
        {
            GUI.Box(new Rect(12f, 78f, width, 75f), "");
            GUI.Label(new Rect(22f, 83f, width - 20f, 22f), "Next solo mission · bonus extraction");
            GUI.Label(new Rect(22f, 105f, width - 20f, 22f), $"‹  {InspectionMode.Name(InspectionMode.Kinds[choice])}  ›");
            var controls = new List<string>(4);
            var navigation = KeyLabels(hotkeys.PickerPrevious, hotkeys.PickerNext);
            var confirm = KeyLabels(hotkeys.PickerConfirm, hotkeys.PickerAlternateConfirm);
            if (navigation.Length != 0)
                controls.Add($"{navigation} Choose");
            if (confirm.Length != 0)
                controls.Add($"{confirm} Arm");
            if (hotkeys.SoloTest != Key.None)
            {
                controls.Add($"{hotkeys.SoloTest} Close");
                controls.Add($"Ctrl+{hotkeys.SoloTest} Cancel");
            }
            GUI.Label(new Rect(22f, 127f, width - 20f, 20f), string.Join("   ", controls));
        }
        else if (queued is { } kind)
            GUI.Box(new Rect(12f, 78f, width, 28f), $"Next solo mission: {InspectionMode.Name(kind)}" +
                (hotkeys.SoloTest == Key.None ? "" : $" · Ctrl+{hotkeys.SoloTest} to cancel"));
        else if (Time.unscaledTime < noticeUntil)
            GUI.Box(new Rect(12f, 78f, width, 28f), notice);
    }

    private static string KeyLabels(Key first, Key second)
    {
        if (first == Key.None)
            return second == Key.None ? "" : second.ToString();
        if (second == Key.None || first == second)
            return first.ToString();
        return $"{first}/{second}";
    }

    private static void ShowNotice(string message)
    {
        reportWhenGenerated = null;
        notice = message;
        noticeUntil = Time.unscaledTime + 5f;
        Plugin.Log.LogInfo(message);
    }
}
