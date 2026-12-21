using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const string StockExtractionModule = "level/arctic/modules/module - arctic - e - 1 - bath extract";
    private static readonly AccessTools.FieldRef<ExtractionPoint, Sound> NativeAlarm =
        AccessTools.FieldRefAccess<ExtractionPoint, Sound>("soundAlarm");
    private static readonly Color WarningRed = new(1f, 0.055f, 0.032f);
    private readonly List<WarningFixture> warningFixtures = new(2);
    private readonly List<AudioSource> stockWarningVoices = new(3);
    private Material? redWarningLens;
    private Sound? stockWarning;

    private void AddWarningFixture(Transform lens, Material idle)
    {
        redWarningLens ??= Material(WarningRed, emissive: true);
        var lamp = Lamp(lens.localPosition + new Vector3(0f, 0.025f, -0.075f), WarningRed, 1.55f, lens.parent);
        lamp.intensity = 0f;
        lamp.enabled = false;
        warningFixtures.Add(new(lens.GetComponent<Renderer>(), idle, lamp));
    }

    private void SetWarningFixtures(float beat)
    {
        if (warningFixtures.Count == 0)
            return;
        var steady = beat >= 0f && GameplayManager.instance && SemiFunc.Photosensitivity();
        var lit = beat >= 0f && (steady || beat < 0.245f);
        var intensity = !lit ? 0f : steady ? 0.46f : Mathf.Lerp(0.92f, 0.32f, beat / 0.245f);
        foreach (var fixture in warningFixtures)
        {
            if (fixture.Lens)
            {
                var material = lit ? redWarningLens : fixture.Idle;
                if (fixture.Lens.sharedMaterial != material)
                    fixture.Lens.sharedMaterial = material;
            }
            if (fixture.Lamp)
            {
                fixture.Lamp.enabled = lit;
                fixture.Lamp.intensity = intensity;
            }
        }
    }

    private bool PrepareStockWarning()
    {
        if (!AudioManager.instance)
            return false;
        foreach (var point in FindObjectsByType<ExtractionPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (point && point.gameObject.scene == gameObject.scene && CopyStockWarning(NativeAlarm(point)))
                return true;
        }

        var module = Resources.Load<GameObject>(StockExtractionModule);
        var stockPoint = module ? module.GetComponentInChildren<ExtractionPoint>(true) : null;
        return stockPoint && CopyStockWarning(NativeAlarm(stockPoint!));
    }

    private bool CopyStockWarning(Sound? source)
    {
        if (source is not { Sounds: { Length: > 0 } } || !source.Sounds.All(clip => clip))
            return false;

        // Use the game's installed clips and Sound.Play with a separate voice for each room.
        var playback = new Sound();
        Sound.CopySound(source, playback);
        playback.Source = null!;
        playback.FalloffMultiplier = source.FalloffMultiplier;
        playback.OffscreenVolume = source.OffscreenVolume;
        playback.OffscreenFalloff = source.OffscreenFalloff;
        stockWarning = playback;
        return true;
    }

    private bool PlayStockWarning(Vector3 position)
    {
        if (!AudioManager.instance || stockWarning?.Play(position, 1f, 1f, 1f, 1f) is not { } voice || !voice)
            return false;
        stockWarningVoices.Add(voice);
        return true;
    }

    private void ReleaseStockWarning()
    {
        foreach (var voice in stockWarningVoices)
        {
            if (!voice)
                continue;
            voice.Stop();
            Object.Destroy(voice.gameObject);
        }
        stockWarningVoices.Clear();
        stockWarning = null;
    }

    private readonly record struct WarningFixture(Renderer Lens, Material Idle, Light Lamp);
}
