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
        ObjectiveSecured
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
                default: throw new ArgumentOutOfRangeException("cue");
            }
        }

        private static float CreateBreachSample(float progress, float time, ref uint noiseState)
        {
            float envelope = (1f - progress) * (1f - progress);
            float thump = (float)Math.Sin(2.0 * Math.PI * (48f - 18f * progress) * time) *
                          (float)Math.Exp(-progress * 13f) * 0.9f;
            float noise = NextNoise(ref noiseState) * progress * (1f - progress) * 1.7f;
            return (thump + noise) * envelope;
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

        private static float NextNoise(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state / (float)uint.MaxValue) * 2f - 1f;
        }
    }
}