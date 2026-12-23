using BepInEx.Configuration;
using UnityEngine.InputSystem;

namespace MoreExtractTypes;

internal sealed class TestHotkeys(ConfigFile config)
{
    private readonly ConfigEntry<Key> requiredTestCase = Bind(config, "RequiredTestCase", Key.F4,
        "Prepare a case in required inspection. Hold Shift for surplus or a test bag.");
    private readonly ConfigEntry<Key> soloTest = Bind(config, "SoloTest", Key.F5,
        "Open or close the single-extraction test picker. Hold Ctrl to cancel the armed test.");
    private readonly ConfigEntry<Key> inspection = Bind(config, "Inspection", Key.F6,
        "Arm or cancel the bonus inspection tour. Hold Shift for required inspection.");
    private readonly ConfigEntry<Key> roomVisit = Bind(config, "RoomVisit", Key.F10,
        "Visit the next inspection room. Hold Shift to return or Ctrl to start the inspection tram timer.");
    private readonly ConfigEntry<Key> pickerPrevious = Bind(config, "PickerPrevious", Key.LeftArrow,
        "Select the previous extraction in the solo test picker.");
    private readonly ConfigEntry<Key> pickerNext = Bind(config, "PickerNext", Key.RightArrow,
        "Select the next extraction in the solo test picker.");
    private readonly ConfigEntry<Key> pickerConfirm = Bind(config, "PickerConfirm", Key.Enter,
        "Arm the selected extraction in the solo test picker.");
    private readonly ConfigEntry<Key> pickerAlternateConfirm = Bind(config, "PickerAlternateConfirm", Key.NumpadEnter,
        "Alternate key for arming the selected extraction in the solo test picker.");

    internal Key RequiredTestCase => requiredTestCase.Value;
    internal Key SoloTest => soloTest.Value;
    internal Key Inspection => inspection.Value;
    internal Key RoomVisit => roomVisit.Value;
    internal Key PickerPrevious => pickerPrevious.Value;
    internal Key PickerNext => pickerNext.Value;
    internal Key PickerConfirm => pickerConfirm.Value;
    internal Key PickerAlternateConfirm => pickerAlternateConfirm.Value;

    internal static bool Pressed(Keyboard keyboard, Key key) =>
        (int)key > 0 && (int)key <= keyboard.allKeys.Count && keyboard[key].wasPressedThisFrame;

    private static ConfigEntry<Key> Bind(ConfigFile config, string setting, Key defaultKey, string description) =>
        config.Bind("Hotkeys", setting, defaultKey, description + " Use None to disable this key.");
}
