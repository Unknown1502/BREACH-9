using System;

namespace Breach.Feedback
{
    public enum AudioCue
    {
        DoorBreach,
        SlowMotionEnter,
        SlowMotionExit,
        HostileNeutralized,
        Penalty,
        ObjectiveSecured,
        Gunshot,
        EnemyShot,
        Kick,
        Impact,
        Reload,
        Hurt,
        Shatter,
        Footstep,
        Land,
        HitTick,
        Headshot,
        EnemyHurt,
        EnemyDeath,
        AimWarning,
        ChargeRoar,
        RunnerDash,
        Ricochet,
        MeleeImpact,
        ShellDrop,
        ReloadClose,
        PropImpact,
        AmbushSting,
        ShowtimeSting,
        SecurityChime,
        Siren,
        LastCallBell,
        CountdownTick,
        DoorKick,
        Knockout,
        MissTick
    }

    public static class ProceduralAudioSynth
    {
        public const int DefaultSampleRate = 22050;

        public static float[] CreateSamples(AudioCue cue, int sampleRate = DefaultSampleRate)
        {
            if (sampleRate < 8000 || sampleRate > 96000)
            {
                throw new ArgumentOutOfRangeException("sampleRate");
            }

            float duration = GetDuration(cue);
            int sampleCount = (int)(duration * sampleRate);
            float[] samples = new float[sampleCount];
            uint noiseState = 0x9E3779B9u ^ (uint)cue;

            for (int i = 0; i < samples.Length; i++)
            {
                float progress = (float)i / samples.Length;
                float time = (float)i / sampleRate;
                float sample;

                switch (cue)
                {
                    case AudioCue.DoorBreach:
                        sample = CreateBreachSample(progress, time, ref noiseState);
                        break;
                    case AudioCue.AmbushSting:
                        // Two clashing rising tones: unlike anything else in the mix.
                        sample = CreateSweepSample(progress, time, 330f, 760f, 0.3f) +
                                 CreateSweepSample(progress, time, 350f, 805f, 0.3f);
                        break;
                    case AudioCue.ShowtimeSting:
                        sample = CreateFanfareSample(time);
                        break;
                    case AudioCue.SecurityChime:
                        sample = CreateChimeSample(time);
                        break;
                    case AudioCue.Siren:
                        sample = CreateSirenSample(progress, time);
                        break;
                    case AudioCue.LastCallBell:
                        sample = CreateBellSample(progress, time);
                        break;
                    case AudioCue.CountdownTick:
                        sample = CreateHitSample(progress, time, 880f, 14f, 0.05f, ref noiseState);
                        break;
                    case AudioCue.DoorKick:
                        sample = CreateDoorKickSample(progress, time, ref noiseState);
                        break;
                    case AudioCue.Knockout:
                        sample = CreateKnockoutSample(progress, time, ref noiseState);
                        break;
                    case AudioCue.MissTick:
                        sample = CreateMissSample(time, ref noiseState);
                        break;
                    case AudioCue.SlowMotionEnter:
                        sample = CreateSweepSample(progress, time, 620f, 280f, 0.34f);
                        break;
                    case AudioCue.SlowMotionExit:
                        sample = CreateSweepSample(progress, time, 240f, 720f, 0.28f);
                        break;
                    case AudioCue.HostileNeutralized:
                        sample = CreatePopSample(progress, time, ref noiseState);
                        break;
                    case AudioCue.Penalty:
                        sample = CreatePenaltySample(progress, time);
                        break;
                    case AudioCue.ObjectiveSecured:
                        sample = CreateChordSample(progress, time);
                        break;
                    case AudioCue.Gunshot:
                        sample = CreateGunshotSample(progress, time, ref noiseState);
                        break;
                    case AudioCue.EnemyShot:
                        sample = CreateHitSample(progress, time, 170f, 18f, 0.5f, ref noiseState);
                        break;
                    case AudioCue.Kick:
                        sample = CreateHitSample(progress, time, 70f, 11f, 0.25f, ref noiseState);
                        break;
                    case AudioCue.Impact:
                        sample = CreateHitSample(progress, time, 150f, 30f, 0.35f, ref noiseState);
                        break;
                    case AudioCue.Reload:
                        sample = CreateClickSample(progress, ref noiseState);
                        break;
                    case AudioCue.Hurt:
                        sample = CreateSweepSample(progress, time, 210f, 90f, 0.5f);
                        break;
                    case AudioCue.Shatter:
                        sample = CreateHitSample(progress, time, 2100f, 12f, 0.6f, ref noiseState);
                        break;
                    case AudioCue.Footstep:
                        sample = CreateHitSample(progress, time, 95f, 29f, 0.22f, ref noiseState) * 0.55f;
                        break;
                    case AudioCue.Land:
                        sample = CreateHitSample(progress, time, 62f, 13f, 0.3f, ref noiseState);
                        break;
                    case AudioCue.HitTick:
                        sample = CreateHitSample(progress, time, 1500f, 36f, 0.12f, ref noiseState) * 0.8f;
                        break;
                    case AudioCue.Headshot:
                        sample = CreateDingSample(progress, time);
                        break;
                    case AudioCue.EnemyHurt:
                        sample = CreateHitSample(progress, time, 210f, 18f, 0.55f, ref noiseState);
                        break;
                    case AudioCue.EnemyDeath:
                        sample = CreateSweepSample(progress, time, 200f, 65f, 0.55f) +
                                 NextNoise(ref noiseState) * 0.25f * (1f - progress) * (1f - progress);
                        break;
                    case AudioCue.AimWarning:
                        sample = CreateSweepSample(progress, time, 700f, 1500f, 0.3f);
                        break;
                    case AudioCue.ChargeRoar:
                        sample = CreateRoarSample(progress, time, ref noiseState);
                        break;
                    case AudioCue.RunnerDash:
                        sample = NextNoise(ref noiseState) * (float)Math.Sin(Math.PI * progress) * progress * 0.55f;
                        break;
                    case AudioCue.Ricochet:
                        sample = CreateSweepSample(progress, time, 2600f, 1100f, 0.22f) +
                                 NextNoise(ref noiseState) * (float)Math.Exp(-progress * 30f) * 0.45f;
                        break;
                    case AudioCue.MeleeImpact:
                        sample = CreateHitSample(progress, time, 55f, 11f, 0.55f, ref noiseState);
                        break;
                    case AudioCue.ShellDrop:
                        sample = CreateShellSample(progress, time);
                        break;
                    case AudioCue.ReloadClose:
                        sample = CreateHitSample(progress, time, 320f, 24f, 0.5f, ref noiseState);
                        break;
                    case AudioCue.PropImpact:
                        sample = CreateHitSample(progress, time, 115f, 16f, 0.6f, ref noiseState);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException("cue");
                }

                samples[i] = Math.Max(-1f, Math.Min(1f, sample));
            }

            return samples;
        }

        private static float GetDuration(AudioCue cue)
        {
            switch (cue)
            {
                case AudioCue.DoorBreach: return 0.62f;
                case AudioCue.SlowMotionEnter: return 0.24f;
                case AudioCue.SlowMotionExit: return 0.24f;
                case AudioCue.HostileNeutralized: return 0.2f;
                case AudioCue.Penalty: return 0.32f;
                case AudioCue.ObjectiveSecured: return 0.8f;
                case AudioCue.Gunshot: return 0.34f;
                case AudioCue.EnemyShot: return 0.28f;
                case AudioCue.Kick: return 0.22f;
                case AudioCue.Impact: return 0.16f;
                case AudioCue.Reload: return 0.5f;
                case AudioCue.Hurt: return 0.26f;
                case AudioCue.Shatter: return 0.35f;
                case AudioCue.Footstep: return 0.13f;
                case AudioCue.Land: return 0.18f;
                case AudioCue.HitTick: return 0.13f;
                case AudioCue.Headshot: return 0.25f;
                case AudioCue.EnemyHurt: return 0.13f;
                case AudioCue.EnemyDeath: return 0.42f;
                case AudioCue.AimWarning: return 0.22f;
                case AudioCue.ChargeRoar: return 0.7f;
                case AudioCue.RunnerDash: return 0.22f;
                case AudioCue.Ricochet: return 0.2f;
                case AudioCue.MeleeImpact: return 0.22f;
                case AudioCue.ShellDrop: return 0.35f;
                case AudioCue.ReloadClose: return 0.13f;
                case AudioCue.PropImpact: return 0.2f;
                case AudioCue.AmbushSting: return 0.45f;
                case AudioCue.ShowtimeSting: return 0.95f;
                case AudioCue.SecurityChime: return 0.9f;
                case AudioCue.Siren: return 1.5f;
                case AudioCue.LastCallBell: return 1.2f;
                case AudioCue.CountdownTick: return 0.16f;
                case AudioCue.DoorKick: return 0.5f;
                case AudioCue.Knockout: return 1.1f;
                case AudioCue.MissTick: return 0.2f;
                default: throw new ArgumentOutOfRangeException("cue");
            }
        }

        // A short original fanfare: four rising notes of a major chord, the last one ringing on.
        private static float CreateFanfareSample(float time)
        {
            int step = Math.Min(3, (int)(time / 0.13f));
            float pitch = step == 0 ? 523.25f : step == 1 ? 659.25f : step == 2 ? 783.99f : 1046.5f;
            float local = time - step * 0.13f;
            float envelope = Math.Max(0f, 1f - local / (step < 3 ? 0.22f : 0.56f));
            float phase = 2f * (float)Math.PI * pitch * time;
            return ((float)Math.Sin(phase) + 0.45f * (float)Math.Sin(phase * 2f) + 0.2f * (float)Math.Sin(phase * 3f)) * envelope * 0.2f;
        }

        // The two falling notes of a public address chime.
        private static float CreateChimeSample(float time)
        {
            int step = time < 0.32f ? 0 : 1;
            float local = time - step * 0.32f;
            float pitch = step == 0 ? 783.99f : 587.33f;
            float envelope = Math.Min(1f, local * 60f) * (float)Math.Exp(-local * 6f);
            float phase = 2f * (float)Math.PI * pitch * time;
            return ((float)Math.Sin(phase) + 0.3f * (float)Math.Sin(phase * 2f)) * envelope * 0.4f;
        }

        // One slow rise and fall. The phase is the integral of the pitch, so the sweep is smooth.
        private static float CreateSirenSample(float progress, float time)
        {
            const float sweep = 1.5f;
            float turns = 520f * time - 160f * sweep / (2f * (float)Math.PI) * (float)Math.Sin(2.0 * Math.PI * progress);
            float phase = 2f * (float)Math.PI * turns;
            float envelope = (float)Math.Min(1.0, Math.Sin(Math.PI * progress) * 2.5);
            return ((float)Math.Sin(phase) + 0.35f * (float)Math.Sin(phase * 3f)) * envelope * 0.32f;
        }

        // A closing-time hand bell: six quick strikes.
        private static float CreateBellSample(float progress, float time)
        {
            float local = time % 0.15f;
            float strike = time < 0.9f ? (float)Math.Exp(-local * 14f) : (float)Math.Exp(-(0.15f + time - 0.9f) * 9f);
            float ring = (float)Math.Sin(2.0 * Math.PI * 1318.5f * time) + 0.6f * (float)Math.Sin(2.0 * Math.PI * 2489f * time) +
                         0.3f * (float)Math.Sin(2.0 * Math.PI * 3951f * time);
            return ring * strike * (1f - progress) * 0.3f;
        }

        private static float CreateBreachSample(float progress, float time, ref uint noiseState)
        {
            // The bass comes first and leaves quickly; a little creaking follows it.
            float phase = 2f * (float)Math.PI * (52f * time + 34f * (1f - (float)Math.Exp(-time * 22f)) / 22f);
            float thump = ((float)Math.Sin(phase) + 0.35f * (float)Math.Sin(phase * 2f)) * (float)Math.Exp(-time * 17f) * 0.64f;
            float wood = (float)Math.Exp(-time * 70f) * 0.2f + (float)Math.Exp(-time * 12f) * 0.05f;
            return (thump + NextNoise(ref noiseState) * wood) * (1f - progress);
        }

        // A boot through a locked door: a short bass thump that drops to 48 Hz, and wood that splits in four cracks.
        // The phase is the integral of the pitch, and the overtone is what small speakers can play of it.
        private static float CreateDoorKickSample(float progress, float time, ref uint noiseState)
        {
            float phase = 2f * (float)Math.PI * (48f * time + 62f * (1f - (float)Math.Exp(-time * 24f)) / 24f);
            float thump = ((float)Math.Sin(phase) + 0.4f * (float)Math.Sin(phase * 2f)) * (float)Math.Exp(-time * 13f) * 0.8f;
            float crack = Splinter(time, 0f) * 0.9f + Splinter(time, 0.024f) * 0.63f +
                          Splinter(time, 0.051f) * 0.5f + Splinter(time, 0.086f) * 0.32f;
            // Rounded off rather than cut off: dense and heavy, and never past full scale.
            return (float)Math.Tanh(1.8f * (thump + NextNoise(ref noiseState) * crack)) * 0.93f * (1f - progress);
        }

        private static float Splinter(float time, float at)
        {
            return time < at ? 0f : (float)Math.Exp(-(time - at) * 150f);
        }

        // Lights out: the blow, and a tone that sinks away under it.
        private static float CreateKnockoutSample(float progress, float time, ref uint noiseState)
        {
            float blow = (float)Math.Sin(2.0 * Math.PI * (54f - 16f * progress) * time) * (float)Math.Exp(-time * 4.5f) * 0.7f;
            float phase = 2f * (float)Math.PI * (215f - 70f * time) * time;
            float sinking = ((float)Math.Sin(phase) + 0.4f * (float)Math.Sin(phase * 2f)) * Math.Min(1f, time * 10f) * 0.26f;
            return (blow + sinking + NextNoise(ref noiseState) * (float)Math.Exp(-time * 45f) * 0.5f) * (1f - progress);
        }

        private static float CreateSweepSample(float progress, float time, float startFrequency, float endFrequency, float amplitude)
        {
            float frequency = startFrequency + (endFrequency - startFrequency) * progress;
            float envelope = (float)Math.Sin(Math.PI * progress) * (1f - 0.35f * progress);
            return (float)Math.Sin(2.0 * Math.PI * frequency * time) * envelope * amplitude;
        }

        private static float CreatePopSample(float progress, float time, ref uint noiseState)
        {
            float envelope = (float)Math.Exp(-progress * 19f);
            float tone = (float)Math.Sin(2.0 * Math.PI * 920f * time) * 0.7f;
            float transient = NextNoise(ref noiseState) * (float)Math.Exp(-progress * 48f) * 0.45f;
            return (tone + transient) * envelope;
        }

        private static float CreatePenaltySample(float progress, float time)
        {
            float envelope = (float)Math.Sin(Math.PI * progress) * (1f - 0.45f * progress);
            float fundamental = (float)Math.Sin(2.0 * Math.PI * 118f * time);
            float harmonic = (float)Math.Sin(2.0 * Math.PI * 236f * time) * 0.45f;
            float modulation = 0.8f + 0.2f * (float)Math.Sin(2.0 * Math.PI * 7f * time);
            return (fundamental + harmonic) * envelope * modulation * 0.42f;
        }

        private static float CreateChordSample(float progress, float time)
        {
            float attack = Math.Min(1f, progress * 12f);
            float envelope = attack * (float)Math.Pow(1f - progress, 1.3);
            float chord = (float)Math.Sin(2.0 * Math.PI * 440f * time) +
                          (float)Math.Sin(2.0 * Math.PI * 554.37f * time) +
                          (float)Math.Sin(2.0 * Math.PI * 659.25f * time);
            return chord * envelope * 0.23f;
        }

        // Gunshots, kicks and breakage: a pitched thud plus a fast-decaying noise crack.
        private static float CreateHitSample(float progress, float time, float frequency, float decay, float noiseAmount, ref uint noiseState)
        {
            float envelope = (float)Math.Exp(-progress * decay) * (1f - progress);
            float tone = (float)Math.Sin(2.0 * Math.PI * frequency * time) * 0.65f;
            return (tone + NextNoise(ref noiseState) * noiseAmount) * envelope;
        }

        // A dull knock, as on a wooden table: nothing like the bright tick of a hit. It waits for the crack of the
        // gunshot to pass, or nobody would hear it.
        private static float CreateMissSample(float time, ref uint noiseState)
        {
            float noise = NextNoise(ref noiseState);
            float local = time - 0.055f;
            if (local < 0f)
            {
                return 0f;
            }

            float body = (float)Math.Sin(2.0 * Math.PI * 430f * local) * 0.3f + (float)Math.Sin(2.0 * Math.PI * 655f * local) * 0.11f;
            return (body * (float)Math.Exp(-local * 62f) + noise * 0.08f * (float)Math.Exp(-local * 260f)) *
                   Math.Min(1f, local * 2000f);
        }

        // A crack on top of a low thump with a short room tail.
        private static float CreateGunshotSample(float progress, float time, ref uint noiseState)
        {
            float noise = NextNoise(ref noiseState);
            float crack = noise * (float)Math.Exp(-progress * 38f) * 1.1f;
            float thump = (float)Math.Sin(2.0 * Math.PI * (105f - 55f * progress) * time) *
                          (float)Math.Exp(-progress * 9f) * 0.8f;
            float tail = noise * (float)Math.Exp(-progress * 7f) * 0.28f;
            return (crack + thump + tail) * (1f - progress);
        }

        private static float CreateDingSample(float progress, float time)
        {
            float envelope = (float)Math.Exp(-progress * 7f) * (1f - progress);
            float tone = (float)Math.Sin(2.0 * Math.PI * 1760f * time) +
                         (float)Math.Sin(2.0 * Math.PI * 2637f * time) * 0.6f;
            return tone * envelope * 0.34f;
        }

        private static float CreateRoarSample(float progress, float time, ref uint noiseState)
        {
            float envelope = (float)Math.Sin(Math.PI * progress);
            float growl = (float)Math.Sin(2.0 * Math.PI * (78f + 40f * progress) * time) +
                          (float)Math.Sin(2.0 * Math.PI * (157f + 80f * progress) * time) * 0.5f;
            float rasp = 0.6f + 0.4f * (float)Math.Sin(2.0 * Math.PI * 27f * time);
            return (growl * 0.4f + NextNoise(ref noiseState) * 0.18f) * envelope * rasp;
        }

        // Three casings hitting the floor.
        private static float CreateShellSample(float progress, float time)
        {
            float sum = 0f;
            for (int i = 0; i < 3; i++)
            {
                float since = progress - i * 0.24f;
                if (since > 0f)
                {
                    sum += (float)Math.Sin(2.0 * Math.PI * (3100f + i * 420f) * time) * (float)Math.Exp(-since * 34f);
                }
            }

            return sum * 0.2f * (1f - progress);
        }

        private static float CreateClickSample(float progress, ref uint noiseState)
        {
            float click = (progress > 0.05f && progress < 0.11f) || (progress > 0.7f && progress < 0.78f) ? 0.4f : 0f;
            return NextNoise(ref noiseState) * click;
        }

        private static float NextNoise(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state / (float)uint.MaxValue) * 2f - 1f;
        }
    }
}