using UnityEngine;

namespace MoreExtractTypes;

internal sealed partial class LiftRoom
{
    private AudioClip driveLoop = null!;
    private AudioClip? driveStart;
    private AudioClip? unwindLoop;
    private bool driveFollowsSuction;
    private double crankAudioStopAt;

    private void AddAudio(ExtractionKind kind)
    {
        var design = kind switch
        {
            ExtractionKind.Quantity => PneumaticAudio(),
            ExtractionKind.ValuePrecision => MeterAudio(),
            ExtractionKind.WeightPrecision => CageAudio(),
            ExtractionKind.Gilded => VaultAudio(),
            ExtractionKind.ConveyorChutes => ConveyorAudio(),
            ExtractionKind.Balanced => WinchAudio(),
            ExtractionKind.Expiring => TramAudio(),
            _ => ChainAudio()
        };

        var motorParent = kind == ExtractionKind.Expiring && tramRoot ? tramRoot! : machinery;
        var motorLocation = kind switch
        {
            ExtractionKind.Expiring => new Vector3(0f, 0.32f, 0f),
            ExtractionKind.Gilded => new Vector3(0f, 4.7f, DeckZ),
            ExtractionKind.Balanced => new Vector3(3.56f, 1.28f, -2.82f),
            ExtractionKind.ConveyorChutes => new Vector3(0f, 0.8f, DrawerSlotZ + 1.4f),
            _ => new Vector3(0f, 1.35f, DeckZ)
        };
        // One-shots outlive the departing tram's machinery so its exit chime can finish.
        effects = CreateMachineSource(transform, design.Name + " cues", new Vector3(0f, 2.0f, DeckZ), 0.62f);
        motor = CreateMachineSource(motorParent, design.Name + " motion", motorLocation, 0.48f);
        driveFollowsSuction = kind == ExtractionKind.Gilded;
        motor.dopplerLevel = kind == ExtractionKind.Expiring ? 0.35f : 0f;
        motor.loop = true;
        driveLoop = BakeMachineClip(design.Name + " travel", design.Travel, loop: true);
        motor.clip = driveLoop;
        warning = BakeMachineClip(design.Name + " warning", design.Warning);
        latch = BakeMachineClip(design.Name + " latch", design.Latch);
        finish = BakeMachineClip(design.Name + " completion", design.Finish);
        if (design.Start is { } start)
            driveStart = BakeMachineClip(design.Name + " startup", start);
        if (design.Unwind is { } unwind)
            unwindLoop = BakeMachineClip(design.Name + " unwind", unwind, loop: true);
    }

    internal void BeginWarning() => effects.PlayOneShot(warning);
    internal void LockHatch() => effects.PlayOneShot(latch);
    internal void CompleteAudio() => effects.PlayOneShot(finish);

    internal void Drive(bool running)
    {
        if (!driveFollowsSuction)
        {
            crankAudioStopAt = 0d;
            SetDrive(running, driveLoop);
        }
    }

    internal void DriveCrank(float signedTravel)
    {
        if (Mathf.Abs(signedTravel) <= 0.0003f)
            return;
        crankAudioStopAt = AudioSettings.dspTime + 0.20d;
        SetDrive(true, signedTravel < 0f ? unwindLoop ?? driveLoop : driveLoop);
    }

    private void SetSuctionAudio(float strength)
    {
        if (!motor || !driveFollowsSuction)
            return;
        motor.volume = 0.60f * strength;
        motor.pitch = 0.78f + 0.29f * strength;
        SetDrive(strength > 0.01f, driveLoop);
    }

    private void LateUpdate()
    {
        if (crankAudioStopAt == 0d || AudioSettings.dspTime < crankAudioStopAt)
            return;
        crankAudioStopAt = 0d;
        SetDrive(false, driveLoop);
    }

    private void SetDrive(bool running, AudioClip clip)
    {
        if (!motor)
            return;
        if (!running)
        {
            if (motor.isPlaying)
                motor.Stop();
            return;
        }
        if (motor.clip == clip && motor.isPlaying)
            return;
        motor.clip = clip;
        motor.Play();
        if (driveStart is { } startup && startup)
            motor.PlayOneShot(startup);
    }

    private static AudioSource CreateMachineSource(Transform parent, string name, Vector3 position, float volume)
    {
        var source = Node(parent, name, position).gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 1.65f;
        source.maxDistance = 16f;
        source.volume = volume;
        return source;
    }

    private AudioClip BakeMachineClip(string name, MachineCue cue, bool loop = false)
    {
        var seed = 23;
        foreach (var character in name)
            seed = unchecked(seed * 31 + character);
        var sound = new MachineSound(cue.Duration, loop, seed);
        cue.Render(sound);
        var clip = sound.ToClip(name);
        clips.Add(clip);
        return clip;
    }

    private static MachineAudio ChainAudio() => new("Chain freight",
        Warning: new(0.52f, sound =>
        {
            sound.Impact(0f, 94f, 0.17f);
            sound.Tone(0.07f, 0.18f, 440f, 425f, 0.22f);
            sound.Tone(0.28f, 0.20f, 440f, 425f, 0.18f);
        }),
        Travel: new(1.37f, sound =>
        {
            sound.Bed(51f, 0.19f, 330f, 1550f, 0.16f);
            foreach (var at in new[] { 0.05f, 0.19f, 0.38f, 0.52f, 0.79f, 0.93f, 1.12f, 1.26f })
                sound.Impact(at, 275f + at * 73f, 0.105f);
        }),
        Latch: new(0.41f, sound => { sound.Impact(0f, 66f, 0.63f); sound.Impact(0.105f, 194f, 0.17f); }),
        Finish: new(0.43f, sound => { sound.Impact(0f, 52f, 0.31f); sound.Bell(0.085f, 395f, 0.16f, 0.33f); }));

    private static MachineAudio PneumaticAudio() => new("Pneumatic sorter",
        Warning: new(0.85f, sound =>
        {
            sound.Impact(0f, 170f, 0.20f);
            sound.Tone(0.07f, 0.18f, 630f, 610f, 0.11f);
            sound.Noise(0.20f, 0.59f, 450f, 4200f, 0.35f, attack: 0.074f, release: 0.25f);
        }),
        Travel: new(1.16f, sound =>
        {
            sound.Bed(44f, 0.14f, 390f, 3100f, 0.25f);
            for (var pump = 0; pump < 4; pump++)
            {
                var at = 0.035f + pump * 0.287f;
                sound.Noise(at, 0.19f, 630f, 3800f, 0.14f, attack: 0.03f, release: 0.13f);
                sound.Impact(at, 83f, 0.125f);
            }
        }),
        Latch: new(0.42f, sound => { sound.Noise(0f, 0.26f, 580f, 5300f, 0.29f); sound.Impact(0.09f, 126f, 0.27f); }),
        Finish: new(0.52f, sound =>
        {
            sound.Noise(0f, 0.45f, 840f, 6200f, 0.42f, attack: 0.012f, release: 0.34f);
            sound.Impact(0.15f, 92f, 0.19f);
        }));

    private static MachineAudio MeterAudio() => new("Value calibration meter",
        Warning: new(0.66f, sound =>
        {
            sound.Tone(0.018f, 0.10f, 510f, 510f, 0.15f);
            sound.Tone(0.15f, 0.12f, 690f, 690f, 0.17f);
            sound.Tone(0.31f, 0.20f, 930f, 930f, 0.18f);
            sound.Impact(0.50f, 215f, 0.16f);
        }),
        Travel: new(1.41f, sound =>
        {
            sound.Bed(61f, 0.105f, 250f, 1350f, 0.095f);
            sound.Tone(0f, sound.Continuous, 178f, 179f, 0.065f);
            sound.Tone(0.32f, 0.16f, 460f, 365f, 0.04f);
            sound.Tone(1.07f, 0.14f, 470f, 350f, 0.035f);
        }),
        Latch: new(0.26f, sound => { sound.Impact(0f, 211f, 0.26f); sound.Tone(0.09f, 0.14f, 495f, 470f, 0.09f); }),
        Finish: new(0.59f, sound =>
        {
            sound.Tone(0.01f, 0.20f, 523f, 523f, 0.18f);
            sound.Tone(0.18f, 0.36f, 783f, 783f, 0.15f, decay: 0.14f);
            sound.Tone(0.21f, 0.28f, 1046f, 1044f, 0.065f, decay: 0.10f);
        }));

    private static MachineAudio CageAudio() => new("Precision freight cage",
        Warning: new(0.71f, sound =>
        {
            sound.Impact(0f, 188f, 0.37f);
            sound.Impact(0.075f, 325f, 0.20f);
            sound.Bell(0.32f, 482f, 0.16f, 0.36f);
        }),
        Travel: new(1.56f, sound =>
        {
            sound.Bed(70f, 0.12f, 190f, 1710f, 0.14f);
            foreach (var at in new[] { 0.11f, 0.41f, 0.78f, 1.07f, 1.40f })
            {
                sound.Impact(at, 154f, 0.15f);
                sound.Impact(at + 0.048f, 356f, 0.095f);
            }
            sound.Tone(0.48f, 0.48f, 114f, 152f, 0.05f, decay: 0.22f);
        }),
        Latch: new(0.52f, sound => { sound.Impact(0f, 100f, 0.49f); sound.Impact(0.13f, 302f, 0.25f); }),
        Finish: new(0.67f, sound => { sound.Impact(0f, 72f, 0.43f); sound.Bell(0.14f, 346f, 0.15f, 0.5f); }));

    private static MachineAudio VaultAudio() => new("Bullion vault iris",
        Warning: new(1.18f, sound =>
        {
            sound.Impact(0f, 84f, 0.37f);
            sound.Noise(0.09f, 0.87f, 130f, 1580f, 0.33f, attack: 0.15f, release: 0.31f);
            foreach (var at in new[] { 0.21f, 0.31f, 0.44f, 0.63f, 0.88f })
                sound.Impact(at, 205f + at * 75f, 0.16f);
            sound.Bell(0.88f, 218f, 0.13f, 0.30f);
        }),
        Travel: new(1.9f, sound =>
        {
            // Air resonance only. The iris opens a suction shaft with no spinning motor or fan.
            sound.Noise(0f, sound.Continuous, 72f, 810f, 0.49f, ripple: 1.41f);
            sound.Noise(0f, sound.Continuous, 580f, 4800f, 0.23f, ripple: 0.78f);
        }),
        Latch: new(0.54f, sound => { sound.Impact(0f, 77f, 0.57f); sound.Impact(0.12f, 235f, 0.22f); }),
        Finish: new(0.76f, sound =>
        {
            sound.Noise(0f, 0.45f, 230f, 5100f, 0.21f, attack: 0.035f, release: 0.34f);
            sound.Bell(0.15f, 277f, 0.25f, 0.59f);
        }),
        Start: new(0.65f, sound =>
        {
            sound.Noise(0f, 0.58f, 70f, 1170f, 0.60f, attack: 0.24f, release: 0.31f);
            sound.Noise(0.09f, 0.48f, 690f, 4850f, 0.33f, attack: 0.20f, release: 0.19f);
        }));

    private static MachineAudio ConveyorAudio() => new("Switchback conveyor",
        Warning: new(0.49f, sound => { sound.Impact(0f, 169f, 0.33f); sound.Tone(0.10f, 0.24f, 490f, 490f, 0.18f); }),
        Travel: new(1.53f, sound =>
        {
            sound.Bed(54f, 0.15f, 210f, 2350f, 0.21f);
            for (var roller = 0; roller < 13; roller++)
                sound.Impact(0.035f + roller * 0.115f, roller % 3 == 0 ? 112f : 195f, roller % 3 == 0 ? 0.13f : 0.078f);
        }),
        Latch: new(0.33f, sound =>
        {
            sound.Noise(0f, 0.21f, 320f, 2080f, 0.19f, attack: 0.03f, release: 0.12f);
            sound.Impact(0.12f, 172f, 0.45f);
            sound.Impact(0.17f, 382f, 0.13f);
        }),
        Finish: new(0.51f, sound =>
        {
            sound.Impact(0f, 108f, 0.34f);
            sound.Impact(0.14f, 147f, 0.19f);
            sound.Tone(0.20f, 0.22f, 703f, 690f, 0.16f);
        }),
        Start: new(0.49f, sound => { sound.Impact(0f, 143f, 0.33f); sound.Tone(0.03f, 0.41f, 60f, 125f, 0.18f, decay: 0.23f); }));

    private static MachineAudio WinchAudio() => new("Hand-cranked cradle",
        Warning: new(0.56f, sound => { sound.Impact(0f, 106f, 0.52f); sound.Impact(0.105f, 278f, 0.17f); }),
        Travel: new(1.20f, sound =>
        {
            sound.Noise(0f, sound.Continuous, 150f, 1450f, 0.12f, ripple: 2.2f);
            for (var tooth = 0; tooth < 8; tooth++)
                sound.Impact(0.035f + tooth * 0.144f, tooth % 4 == 0 ? 116f : 245f, tooth % 4 == 0 ? 0.26f : 0.16f);
        }),
        Latch: new(0.45f, sound => { sound.Impact(0f, 66f, 0.48f); sound.Impact(0.11f, 107f, 0.20f); }),
        Finish: new(0.59f, sound => { sound.Impact(0f, 63f, 0.34f); sound.Bell(0.15f, 294f, 0.16f, 0.43f); }),
        Unwind: new(1.33f, sound =>
        {
            sound.Noise(0f, sound.Continuous, 110f, 1540f, 0.28f, ripple: 4.2f);
            sound.Tone(0f, sound.Continuous, 100f, 77f, 0.09f);
            foreach (var groove in new[] { 0.09f, 0.26f, 0.39f, 0.53f, 0.66f, 0.98f, 1.13f })
                sound.Impact(groove, 139f + groove * 28f, 0.14f);
        }));

    private static MachineAudio TramAudio() => new("Baggage tram",
        Warning: new(1.07f, sound =>
        {
            sound.Bell(0f, 604f, 0.37f, 0.93f);
            sound.Bell(0.37f, 608f, 0.29f, 0.69f);
        }),
        Travel: new(1.64f, sound =>
        {
            sound.Bed(34f, 0.22f, 105f, 1920f, 0.28f);
            foreach (var joint in new[] { 0.08f, 0.58f, 1.12f })
            {
                sound.Impact(joint, 62f, 0.21f);
                sound.Impact(joint + 0.081f, 93f, 0.15f);
            }
            sound.Tone(0.96f, 0.40f, 460f, 618f, 0.047f, attack: 0.06f, decay: 0.15f);
        }),
        Latch: new(0.47f, sound => { sound.Impact(0f, 144f, 0.31f); sound.Impact(0.15f, 103f, 0.40f); }),
        Finish: new(0.87f, sound => { sound.Bell(0.03f, 372f, 0.27f, 0.81f); sound.Impact(0.04f, 57f, 0.21f); }),
        Start: new(0.84f, sound =>
        {
            sound.Noise(0f, 0.62f, 210f, 3500f, 0.34f, attack: 0.035f, release: 0.32f);
            sound.Impact(0.20f, 108f, 0.39f);
            sound.Impact(0.37f, 78f, 0.22f);
        }));

    private readonly record struct MachineAudio(string Name, MachineCue Warning, MachineCue Travel, MachineCue Latch,
        MachineCue Finish, MachineCue? Start = null, MachineCue? Unwind = null);

    private readonly record struct MachineCue(float Duration, Action<MachineSound> Render);

    private sealed class MachineSound
    {
        private const int SampleRate = 24_000;
        private const int BlendSamples = 720;
        private const float Tau = 2f * MathF.PI;
        private readonly int outputSamples;
        private readonly int overlap;
        private readonly float[] samples;
        private readonly System.Random random;

        internal MachineSound(float seconds, bool loop, int seed)
        {
            outputSamples = (int)(seconds * SampleRate);
            overlap = loop ? BlendSamples : 0;
            samples = new float[outputSamples + overlap];
            random = new System.Random(seed);
        }

        internal float Continuous => (float)samples.Length / SampleRate;

        internal void Bed(float frequency, float tone, float low, float high, float grit)
        {
            Tone(0f, Continuous, frequency, frequency, tone);
            Tone(0f, Continuous, frequency * 2.05f, frequency * 2.05f, tone * 0.45f);
            Noise(0f, Continuous, low, high, grit, ripple: 1.65f);
        }

        internal void Impact(float at, float pitch, float gain)
        {
            Tone(at, 0.24f, pitch * 1.17f, pitch * 0.76f, gain * 0.58f, attack: 0.001f, decay: 0.052f);
            Tone(at, 0.19f, pitch * 2.53f, pitch * 2.34f, gain * 0.24f, attack: 0.001f, decay: 0.032f);
            Noise(at, 0.15f, 420f, 5900f, gain * 0.67f, attack: 0.001f, release: 0.07f, decay: 0.026f);
        }

        internal void Bell(float at, float frequency, float gain, float seconds)
        {
            Tone(at, seconds, frequency, frequency, gain * 0.70f, decay: seconds * 0.47f);
            Tone(at, seconds, frequency * 1.54f, frequency * 1.54f, gain * 0.31f, decay: seconds * 0.28f);
            Tone(at, seconds, frequency * 2.21f, frequency * 2.21f, gain * 0.22f, decay: seconds * 0.16f);
            Tone(at, seconds, frequency * 3.03f, frequency * 3.03f, gain * 0.12f, decay: seconds * 0.08f);
        }

        internal void Tone(float at, float seconds, float startHz, float endHz, float gain,
            float attack = 0.008f, float decay = 0f)
        {
            var offset = (int)(at * SampleRate);
            var limit = Math.Min((int)(seconds * SampleRate), samples.Length - offset);
            var sweep = (endHz - startHz) / (2f * seconds);
            for (var i = 0; i < limit; i++)
            {
                var t = (float)i / SampleRate;
                var phase = Tau * (startHz + sweep * t) * t;
                samples[offset + i] += MathF.Sin(phase) * gain * Envelope(t, seconds, attack, 0.04f, decay);
            }
        }

        internal void Noise(float at, float seconds, float low, float high, float gain,
            float attack = 0.018f, float release = 0.07f, float decay = 0f, float ripple = 0f)
        {
            var offset = (int)(at * SampleRate);
            var limit = Math.Min((int)(seconds * SampleRate), samples.Length - offset);
            var slowCoefficient = 1f - MathF.Exp(-Tau * low / SampleRate);
            var fastCoefficient = 1f - MathF.Exp(-Tau * high / SampleRate);
            var slow = 0f;
            var fast = 0f;
            for (var i = 0; i < limit; i++)
            {
                var t = (float)i / SampleRate;
                var white = (float)(random.NextDouble() * 2d - 1d);
                slow += (white - slow) * slowCoefficient;
                fast += (white - fast) * fastCoefficient;
                var flutter = ripple > 0f ? 0.80f + 0.20f * MathF.Sin(Tau * ripple * t) : 1f;
                samples[offset + i] += (fast - slow) * gain * flutter * Envelope(t, seconds, attack, release, decay);
            }
        }

        private static float Envelope(float t, float duration, float attack, float release, float decay)
        {
            var ends = Math.Clamp(t / attack, 0f, 1f) * Math.Clamp((duration - t) / release, 0f, 1f);
            return decay > 0f ? ends * MathF.Exp(-t / decay) : ends;
        }

        internal AudioClip ToClip(string name)
        {
            for (var i = 0; i < overlap; i++)
            {
                // Blend the tail continuation over the start to avoid a pop on each repeat.
                var amount = (float)i / (overlap - 1);
                samples[i] = samples[outputSamples + i] * (1f - amount) + samples[i] * amount;
            }

            var output = new float[outputSamples];
            var peak = 0f;
            for (var i = 0; i < outputSamples; i++)
                peak = Math.Max(peak, Math.Abs(samples[i]));
            var headroom = peak > 0.85f ? 0.85f / peak : 1f;
            for (var i = 0; i < outputSamples; i++)
            {
                var fade = overlap > 0 ? 1f : Math.Clamp((outputSamples - i - 1) / 120f, 0f, 1f);
                output[i] = samples[i] * headroom * fade;
            }

            var clip = AudioClip.Create(name, output.Length, 1, SampleRate, false);
            clip.SetData(output, 0);
            return clip;
        }
    }
}
