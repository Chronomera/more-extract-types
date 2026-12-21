using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const int CrankTeeth = 30;
    private const int RecordedSampleRate = 24_000;
    private AudioClip[] crankRatchet = [];
    private AudioClip[] crankChain = [];
    private int crankTooth;
    private float driveGain;
    private float driveTarget;
    private bool driveFollowsSuction;
    private AudioClip? arrival;
    private AudioSource alarm = null!;
    private AudioSource engagement = null!;
    private AudioSource? controlAudio;
    private AudioClip? buttonClick;
    private AudioClip? relay;
    private AudioClip? drawerDock;
    private AudioClip? drawerUndock;
    private bool calibrationSound;
    private float nextButtonSound;
    private float nextCalibrationSound;
    private AudioClip? tramBoarding;
    private bool tramDoorOpened;
    private bool tramDoorClosed;
    private bool tramRolling;

    private void AddAudio(ExtractionKind kind)
    {
        if (kind == ExtractionKind.Balanced)
        {
            AddCrankAudio();
            AddWarningAudio(kind);
            return;
        }

        var design = kind switch
        {
            ExtractionKind.Quantity => new MachineAudio("QuantityEngage", "QuantityMotion", "QuantityVent", "WeightLatch", 0.34f),
            ExtractionKind.ValuePrecision => new("ValueEngage", "ValueMotion", "ValueSet", "WeightLatch", 0.27f),
            ExtractionKind.WeightPrecision => new("WeightEngage", "WeightMotion", "WeightLatch", "WeightLatch", 0.40f),
            ExtractionKind.Gilded => new("GildedOpen", "GildedMotion", null, "GildedClose", 0.60f),
            ExtractionKind.ConveyorChutes => new("Relay", "ConveyorMotion", "ConveyorFinish", null, 0.18f),
            ExtractionKind.Expiring => new("ExpiringSignal", "ExpiringMotion", null, "ExpiringDoor", 0.48f),
            _ => new("WeightedEngage", "WeightedMotion", "WeightedSettle", "WeightLatch", 0.44f)
        };

        var tram = kind == ExtractionKind.Expiring;
        var driveAt = kind switch
        {
            ExtractionKind.Expiring => new Vector3(0f, 0.32f, 0f),
            ExtractionKind.Gilded => new Vector3(0f, 4.75f, DeckZ),
            ExtractionKind.ConveyorChutes => new Vector3(0f, 0.8f, DrawerSlotZ + 1.4f),
            ExtractionKind.Quantity => new Vector3(0f, 1.2f, DeckZ + 1.25f),
            _ => new Vector3(0f, 2.9f, DeckZ)
        };
        var effectsAt = kind switch
        {
            ExtractionKind.Expiring => new Vector3(0f, 2.15f, DeckZ - 2.1f),
            ExtractionKind.ConveyorChutes => new Vector3(5.7f, 1.35f, 3.6f),
            ExtractionKind.Gilded => new Vector3(0f, 4.5f, DeckZ),
            _ => new Vector3(0f, 2.05f, DeckZ)
        };
        // The station cue stays on the platform after the carriage has left.
        effects = CreateMachineSource(transform, "Extraction mechanism cues", effectsAt, tram ? 0.49f : 0.41f);
        motor = CreateMachineSource(tram && tramRoot ? tramRoot! : machinery, "Extraction mechanism motion", driveAt, design.Gain);
        driveGain = design.Gain;
        driveFollowsSuction = kind == ExtractionKind.Gilded;
        motor.dopplerLevel = tram ? 0.35f : 0f;
        motor.loop = !tram;
        if (motor.loop)
            motor.volume = 0f;
        motor.clip = LoadRecordedClip("Machines", design.Motion);
        warning = LoadRecordedClip("Machines", design.Warning);
        latch = design.Latch is { } closing ? LoadRecordedClip("Machines", closing) : null;
        arrival = design.Arrival == design.Latch ? latch :
            design.Arrival is { } arriving ? LoadRecordedClip("Machines", arriving) : null;
        finish = LoadRecordedClip("Machines", "Confirm");
        relay = design.Warning == "Relay" ? warning : LoadRecordedClip("Machines", "Relay");
        calibrationSound = kind is ExtractionKind.ValuePrecision or ExtractionKind.WeightPrecision;
        if (controlButton || kind == ExtractionKind.ConveyorChutes)
        {
            controlAudio = CreateMachineSource(machinery, "Local extraction controls", Vector3.zero, 0.28f, 0.9f, 8f);
            buttonClick = LoadRecordedClip("Machines", "ButtonPress");
        }
        if (kind == ExtractionKind.ConveyorChutes)
        {
            drawerDock = LoadRecordedClip("Machines", "ConveyorDock");
            drawerUndock = LoadRecordedClip("Machines", "ConveyorUndock");
        }
        if (tram)
            tramBoarding = LoadRecordedClip("Machines", "ExpiringOpen");
        AddWarningAudio(kind);
    }

    private void AddCrankAudio()
    {
        motor = CreateMachineSource(machinery, "Crank gearbox sound", new Vector3(3.56f, 1.28f, -2.82f), 0.24f, 1.2f, 9f);
        effects = CreateMachineSource(machinery, "Cradle shaft sound", new Vector3(0f, 5.3f, DeckZ), 0.29f);
        crankRatchet = [Balanced("Ratchet1"), Balanced("Ratchet2"), Balanced("Ratchet3"), Balanced("Ratchet4")];
        crankChain = [Balanced("Chain1"), Balanced("Chain2"), Balanced("Chain3")];
        warning = Balanced("Stop");
        finish = Balanced("Settle");

        AudioClip Balanced(string name) => LoadRecordedClip("Balanced", name);
    }

    private void AddWarningAudio(ExtractionKind kind)
    {
        var at = kind switch
        {
            ExtractionKind.ConveyorChutes => new Vector3(0f, 2.35f, DrawerSlotZ - 2f),
            ExtractionKind.Expiring => new Vector3(0f, 2.45f, DeckZ - 2.1f),
            _ => new Vector3(0f, 2.4f, -2.6f)
        };
        alarm = CreateMachineSource(transform, "Extraction safety warning", at, 0.65f, 3.2f, 22f);
        alarm.clip = BuildWarningClip(kind);
        engagement = CreateMachineSource(effects.transform, "Extraction mechanism engage", Vector3.zero,
            effects.volume * 0.74f, effects.minDistance, effects.maxDistance);
        engagement.clip = warning;
    }

    private AudioClip BuildWarningClip(ExtractionKind kind)
    {
        var spacing = kind switch
        {
            ExtractionKind.Expiring => 0.90f,
            ExtractionKind.Balanced or ExtractionKind.ConveyorChutes => 0.33f,
            _ => 0.39f
        };
        var recorded = ReadRecordedSamples("Machines", "Caution");
        var pulseStart = Mathf.RoundToInt(0.09f * RecordedSampleRate);
        var pulseLength = Mathf.RoundToInt(0.255f * RecordedSampleRate);
        var step = Mathf.RoundToInt(spacing * RecordedSampleRate);
        var samples = new float[2 * step + pulseLength];
        for (var frame = 0; frame < pulseLength; frame++)
        {
            var attack = frame / (0.012f * RecordedSampleRate);
            var release = (pulseLength - 1 - frame) / (0.070f * RecordedSampleRate);
            var sample = recorded[pulseStart + frame] * Mathf.Min(1f, Mathf.Min(attack, release));
            samples[frame] = sample;
            samples[step + frame] = sample * 0.92f;
            samples[2 * step + frame] = sample * 0.96f;
        }
        return CreateAudioClip("Extraction caution pulses", samples);
    }

    private static float[] ReadRecordedSamples(string collection, string name)
    {
        // The edited recordings are mono, signed 16-bit little-endian PCM at 24 kHz.
        using var stream = typeof(LiftRoom).Assembly.GetManifestResourceStream($"MoreExtractTypes.{collection}.{name}.pcm")
            ?? throw new InvalidOperationException($"Missing extraction audio resource {collection}/{name}.");
        using var reader = new BinaryReader(stream);
        var samples = new float[(int)stream.Length / sizeof(short)];
        for (var i = 0; i < samples.Length; i++)
            samples[i] = reader.ReadInt16() / 32768f;
        return samples;
    }

    private AudioClip LoadRecordedClip(string collection, string name) =>
        CreateAudioClip($"{collection} {name}", ReadRecordedSamples(collection, name));

    private AudioClip CreateAudioClip(string name, float[] samples)
    {
        var clip = AudioClip.Create(name, samples.Length, 1, RecordedSampleRate, false);
        clip.SetData(samples, 0);
        clips.Add(clip);
        return clip;
    }

    internal void BeginWarning()
    {
        if (alarm.isPlaying)
            return;
        alarm.Play();
        engagement.PlayDelayed(0.08f);
    }

    internal void CancelWarning()
    {
        alarm.Stop();
        engagement.Stop();
        if (relay)
            effects.PlayOneShot(relay, 0.36f);
    }

    internal void MotionEnded()
    {
        if (arrival)
            effects.PlayOneShot(arrival);
    }

    internal void LockHatch()
    {
        if (latch)
            effects.PlayOneShot(latch);
    }

    internal void CompleteAudio() => effects.PlayOneShot(finish);

    internal void PlayButton(int slot) =>
        PlayControlSound(slot < 0 ? controlButton?.transform.position : drawerSlots[slot].Controls.Button.transform.position,
            buttonClick, 1f, 0.16f, ref nextButtonSound);

    private void PlayCalibration()
    {
        if (calibrationSound)
            PlayControlSound(controlButton?.transform.position, relay, 0.36f, 0.7f, ref nextCalibrationSound);
    }

    private void PlayControlSound(Vector3? position, AudioClip? clip, float volume, float cooldown, ref float nextSound)
    {
        if (!position.HasValue || !controlAudio || !clip || Time.unscaledTime < nextSound)
            return;
        nextSound = Time.unscaledTime + cooldown;
        controlAudio!.transform.position = position.Value;
        controlAudio.PlayOneShot(clip, volume);
    }

    private void PlayDrawerHandling(Vector3 socket, bool seated)
    {
        if (!controlAudio)
            return;
        controlAudio!.transform.position = machinery.TransformPoint(socket);
        controlAudio.PlayOneShot(seated ? drawerDock : drawerUndock, seated ? 0.75f : 0.58f);
    }

    private void PlayTramBoarding(float seconds)
    {
        if (!motor || !tramBoarding || tramDoorOpened || seconds <= 0f || seconds >= 0.8f)
            return;
        tramDoorOpened = true;
        motor.PlayOneShot(tramBoarding, 0.62f);
    }

    private void PlayTramDeparture(float elapsed)
    {
        if (!motor || elapsed <= 0f || elapsed >= Travel)
            return;
        if (!tramDoorClosed)
        {
            tramDoorClosed = true;
            if (elapsed < 0.80f && latch)
                motor.PlayOneShot(latch, 0.8f);
        }
        if (!tramRolling && elapsed > 0.8f)
        {
            tramRolling = true;
            motor.PlayOneShot(motor.clip);
        }
    }

    internal void Drive(bool running)
    {
        if (motor.loop && !driveFollowsSuction)
            SetDriveVolume(running ? driveGain : 0f);
    }

    internal void PlayCrankMovement(float height)
    {
        var position = height * (CrankTeeth / Travel);
        var previous = crankTooth;
        var offset = position - previous;
        // Leave some play between teeth so rocking near a boundary can't chatter.
        if (Mathf.Abs(offset) < 0.6f)
            return;
        if (offset > 0f)
        {
            crankTooth = Mathf.FloorToInt(position + 0.4f);
            motor.PlayOneShot(crankRatchet[crankTooth % crankRatchet.Length]);
        }
        else
        {
            crankTooth = Mathf.CeilToInt(position - 0.4f);
            if (crankTooth / 2 != previous / 2)
                motor.PlayOneShot(crankChain[(crankTooth / 2) % crankChain.Length], 0.62f);
        }
    }

    private void SetSuctionAudio(float strength)
    {
        if (!motor || !driveFollowsSuction)
            return;
        motor.pitch = 0.91f + 0.13f * strength;
        SetDriveVolume(driveGain * strength);
    }

    private void SetDriveVolume(float target)
    {
        driveTarget = target;
        if (target > 0f && !motor.isPlaying)
        {
            motor.volume = 0f;
            motor.Play();
        }
    }

    private void LateUpdate()
    {
        if (!motor || !motor.loop || !motor.isPlaying)
            return;
        var seconds = driveTarget > motor.volume ? 0.18f : 0.34f;
        motor.volume = Mathf.MoveTowards(motor.volume, driveTarget, Time.deltaTime * driveGain / seconds);
        if (driveTarget == 0f && motor.volume == 0f)
            motor.Stop();
    }

    private static AudioSource CreateMachineSource(Transform parent, string name, Vector3 position, float volume,
        float near = 1.65f, float far = 16f)
    {
        var source = Node(parent, name, position).gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = near;
        source.maxDistance = far;
        source.volume = volume;
        if (AudioManager.instance)
            source.outputAudioMixerGroup = AudioManager.instance.SoundMasterGroup;
        return source;
    }

    private readonly record struct MachineAudio(string Warning, string Motion, string? Arrival, string? Latch, float Gain);
}
