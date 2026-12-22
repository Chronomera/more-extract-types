using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private const int CrankTeeth = 30;
    private const int RecordedSampleRate = 24_000;
    private const float AlarmPeak = 0.78f;
    private const float AlarmGain = 0.94f;
    private const float StockWarningCadence = 1f;
    internal const float FreightWarningSeconds = 3f;
    private AudioClip[] crankRatchet = [];
    private AudioClip[] crankChain = [];
    private int crankTooth;
    private bool crankAboveBottom;
    private float driveGain;
    private float driveTarget;
    private bool driveFollowsSuction;
    private AudioClip? arrival;
    private AudioSource alarm = null!;
    private AudioSource engagement = null!;
    private double warningStart;
    private float warningDuration;
    private float warningCadence;
    private bool warningActive;
    private bool useStockAlarm;
    private int lastWarningBeat;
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
            var fadeDistance = RoomWidth * 1.5f;
            motor.rolloffMode = AudioRolloffMode.Custom;
            motor.maxDistance = fadeDistance;
            motor.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(
                new Keyframe(0f, 1f, 0f, 0f),
                new Keyframe(motor.minDistance / fadeDistance, 1f, 0f, 0f),
                new Keyframe(RoomWidth * 0.25f / fadeDistance, 0.50f, 0f, 0f),
                new Keyframe(RoomWidth * 0.50f / fadeDistance, 0.27f, 0f, 0f),
                new Keyframe(RoomWidth / fadeDistance, 0.10f, 0f, 0f),
                new Keyframe(1f, 0f, 0f, 0f)));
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
            ExtractionKind.ConveyorChutes => new Vector3(0f, 2.35f, DrawerSlotZ - 3.3f),
            ExtractionKind.Expiring => new Vector3(0f, 2.45f, DeckZ - 2.1f),
            _ => new Vector3(0f, 2.4f, -2.6f)
        };
        var tone = WarningTone(kind);
        warningCadence = tone.Spacing;
        alarm = CreateMachineSource(transform, "Extraction safety warning", at, AlarmGain, 5.2f, 24f);
        alarm.clip = CreateAudioClip($"{kind} safety horn", SynthesizeWarning(kind));
        engagement = CreateMachineSource(effects.transform, "Extraction mechanism engage", Vector3.zero,
            effects.volume * 0.74f, effects.minDistance, effects.maxDistance);
        engagement.clip = warning;
    }

    // These horns cover rooms where the game cannot supply the stock warning.
    private static AlarmTone WarningTone(ExtractionKind kind) => kind switch
    {
        ExtractionKind.Quantity => new(351f, -0.09f, 1f, 0.277f, 0.23f, 0.36f, 0.17f, 0.88f),
        ExtractionKind.ValuePrecision => new(416f, 0.17f, 1f, 0.254f, 0.14f, 0.13f, 0.37f, 1.08f),
        ExtractionKind.WeightPrecision => new(236f, -0.07f, 1f, 0.310f, 0.40f, 0.17f, 0.38f, 0.94f),
        ExtractionKind.Gilded => new(271f, 0.09f, 0.411f, 0.322f, 0.40f, 0.20f, 0.23f, 1.11f),
        ExtractionKind.ConveyorChutes => new(379f, -0.12f, 0.315f, 0.230f, 0.18f, 0.24f, 0.31f, 0.91f),
        ExtractionKind.Balanced => new(302f, -0.17f, 0.356f, 0.283f, 0.30f, 0.12f, 0.43f, 0.84f),
        ExtractionKind.Expiring => new(216f, 0.06f, 0.950f, 0.340f, 0.49f, 0.29f, 0.13f, 0.79f),
        _ => new(287f, -0.16f, 1f, 0.307f, 0.35f, 0.22f, 0.27f, 0.95f)
    };

    private static float[] SynthesizeWarning(ExtractionKind kind)
    {
        var tone = WarningTone(kind);
        var pulse = Mathf.RoundToInt(tone.Length * RecordedSampleRate);
        var stride = Mathf.RoundToInt(tone.Spacing * RecordedSampleRate);
        var samples = new float[2 * stride + pulse];
        var noise = new System.Random(4_831 + (int)kind * 83);
        WriteAlarmStrike(samples, 0, pulse, tone, tone.Frequency, 1f, noise);
        WriteAlarmStrike(samples, stride, pulse, tone, tone.Frequency * 0.975f, 0.86f, noise);
        WriteAlarmStrike(samples, 2 * stride, pulse, tone, tone.Frequency * tone.FinalPitch, 0.96f, noise);
        return samples;
    }

    private static void WriteAlarmStrike(float[] samples, int start, int length, AlarmTone tone, float frequency,
        float accent, System.Random noise)
    {
        const float cycle = 2f * MathF.PI;
        var fastAir = 0f;
        var slowAir = 0f;
        var peak = 0f;
        for (var frame = 0; frame < length; frame++)
        {
            var seconds = frame / (float)RecordedSampleRate;
            var progress = frame / (float)(length - 1);
            var phase = cycle * frequency * seconds * (1f + 0.5f * tone.Sweep * progress) +
                0.17f * MathF.Sin(cycle * 8.2f * seconds);
            var horn = 0.62f * MathF.Sin(phase) + 0.20f * MathF.Sin(2f * phase + 0.22f) +
                0.27f * MathF.Sin(3f * phase + 0.11f) + 0.10f * MathF.Sin(4f * phase + 0.33f) +
                0.08f * MathF.Sin(5f * phase + 0.54f);
            var housing = tone.Body * (0.63f * MathF.Sin(0.74f * phase + 0.27f) + 0.37f * MathF.Sin(1.48f * phase));
            var grain = (float)(2.0 * noise.NextDouble() - 1.0);
            fastAir += (grain - fastAir) * 0.36f;
            slowAir += (fastAir - slowAir) * 0.075f;
            var breath = tone.Air * (fastAir - slowAir);
            var metal = tone.Metal * MathF.Exp(-22f * seconds) *
                (0.62f * MathF.Sin(3.27f * phase) + 0.38f * MathF.Sin(5.42f * phase));
            var attack = seconds / 0.018f;
            var release = (length - 1 - frame) / (0.050f * RecordedSampleRate);
            var envelope = MathF.Min(1f, MathF.Min(attack, release));
            var sample = envelope * MathF.Tanh(1.95f * (horn + housing + breath + metal));
            samples[start + frame] = sample;
            peak = MathF.Max(peak, MathF.Abs(sample));
        }

        var level = AlarmPeak * accent / peak;
        for (var frame = 0; frame < length; frame++)
            samples[start + frame] *= level;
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

    internal void BeginWarning() => BeginWarningAt(0f);

    private bool UsesStockCountdown => freightDeck || roomKind == ExtractionKind.Expiring;

    internal void BeginWarningAt(float elapsed)
    {
        if (warningActive)
            return;
        var weighted = roomKind == ExtractionKind.Weighted;
        warningDuration = freightDeck ? FreightWarningSeconds : alarm.clip.length;
        if (elapsed >= warningDuration)
            return;
        warningStart = Time.timeAsDouble - elapsed;
        warningActive = true;
        useStockAlarm = PrepareStockWarning();
        if (useStockAlarm)
            warningDuration = UsesStockCountdown ? FreightWarningSeconds : stockWarning!.Sounds.Max(clip => clip.length);
        ShowLoadBoundary(elapsed < warningDuration);
        var beat = Mathf.FloorToInt(elapsed / StockWarningCadence);
        lastWarningBeat = elapsed - beat * StockWarningCadence < 0.18f ? beat - 1 : beat;
        if (!useStockAlarm)
            PlayWarningHorn(elapsed);
        if (!freightDeck && elapsed < 0.18f)
            engagement.PlayDelayed(Mathf.Max(0f, 0.08f - elapsed));
        else if (freightDeck && !weighted && elapsed < 0.18f)
            PlayCalibration();
        UpdateWarningAudio();
    }

    private void PlayWarningHorn(float elapsed)
    {
        if (elapsed >= alarm.clip.length)
            return;
        alarm.time = elapsed;
        alarm.Play();
    }

    private void UpdateWarningAudio()
    {
        if (!warningActive)
            return;
        var elapsed = (float)(Time.timeAsDouble - warningStart);
        if (elapsed >= warningDuration)
        {
            EndWarning();
            return;
        }

        SetWarningFixtures(useStockAlarm && !UsesStockCountdown
            ? elapsed : elapsed % (useStockAlarm ? StockWarningCadence : warningCadence));
        if (!useStockAlarm && !freightDeck)
            return;
        var beat = Mathf.FloorToInt(elapsed / StockWarningCadence);
        if (beat <= lastWarningBeat || useStockAlarm && !UsesStockCountdown && beat > 0)
            return;
        lastWarningBeat = beat;
        if (useStockAlarm && !PlayStockWarning(alarm.transform.position))
        {
            useStockAlarm = false;
            warningDuration = freightDeck ? FreightWarningSeconds : alarm.clip.length;
            PlayWarningHorn(elapsed);
        }
        if (freightDeck && roomKind != ExtractionKind.Weighted && latch)
            effects.PlayOneShot(latch, 0.65f);
    }

    internal void EndWarning()
    {
        ShowLoadBoundary(false);
        if (!warningActive)
            return;
        warningActive = false;
        alarm.Stop();
        ReleaseStockWarning();
        SetWarningFixtures(-1f);
    }

    internal void BeginFreightMotion()
    {
        EndWarning();
        engagement.Play();
        var strength = roomKind switch
        {
            ExtractionKind.Quantity => 9f,
            ExtractionKind.Weighted => 7.5f,
            ExtractionKind.WeightPrecision => 6.8f,
            _ => 5.2f
        };
        ShakeLoadingBay(strength);
    }

    internal void CancelWarning()
    {
        EndWarning();
        engagement.Stop();
        if (relay)
            effects.PlayOneShot(relay, 0.36f);
    }

    internal void MotionEnded()
    {
        if (arrival)
            effects.PlayOneShot(arrival);
        if (freightDeck)
            ShakeLoadingBay(roomKind == ExtractionKind.WeightPrecision ? 8.2f : 5.5f);
    }

    private void ShakeLoadingBay(float strength)
    {
        if (!GameDirector.instance || !GameDirector.instance.CameraImpact)
            return;
        var position = machinery.TransformPoint(new Vector3(0f, 0.25f, DeckZ));
        GameDirector.instance.CameraImpact.ShakeDistance(strength, 2.6f, 9f, position, 0.11f);
        if (GameDirector.instance.CameraShake)
            GameDirector.instance.CameraShake.ShakeDistance(strength * 0.55f, 2.6f, 9f, position, 0.24f);
    }

    internal void LockHatch()
    {
        if (latch)
            effects.PlayOneShot(latch);
    }

    internal void CompleteAudio()
    {
        ShowLoadBoundary(false);
        effects.PlayOneShot(finish);
    }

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
        if (motor.loop && !driveFollowsSuction && roomKind != ExtractionKind.ConveyorChutes)
            SetDriveVolume(running ? driveGain : 0f);
    }

    internal void PlayCrankMovement(float height)
    {
        if (height <= 0f)
        {
            if (crankAboveBottom)
            {
                motor.PlayOneShot(warning);
                ShakeLoadingBay(7.2f);
            }
            crankAboveBottom = false;
            crankTooth = 0;
            return;
        }
        crankAboveBottom = true;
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
        UpdateWarningAudio();
        if (roomKind == ExtractionKind.ConveyorChutes)
        {
            MoveBelt();
            if (motor && !motor.isPlaying)
                SetDriveVolume(driveGain);
        }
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
    private readonly record struct AlarmTone(float Frequency, float Sweep, float Spacing, float Length,
        float Body, float Air, float Metal, float FinalPitch);
}
