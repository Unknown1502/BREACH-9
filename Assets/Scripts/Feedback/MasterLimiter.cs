using UnityEngine;

namespace Breach.Feedback
{
    // Sits on the listener, after everything else has been mixed. Gunfire, a door and a siren together
    // add up to more than the speakers can take; those few moments are turned down just far enough and
    // let back up. Anything quieter goes through unchanged. Runs on the audio thread.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioListener))]
    public sealed class MasterLimiter : MonoBehaviour
    {
        // One decibel below full scale: converters can overshoot between samples.
        public const float Ceiling = 0.89f;

        private float _ceiling = Ceiling;
        private float _gain = 1f;
        private float _release;

        private void Awake()
        {
            Configure(Ceiling, 0.25f);
        }

        // The ceiling can be set lower, never higher.
        public void Configure(float ceiling, float releaseSeconds)
        {
            _ceiling = Mathf.Clamp(ceiling, 0.01f, Ceiling);
            _release = 1f / (Mathf.Max(0.01f, releaseSeconds) * AudioSettings.outputSampleRate);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            Process(data, channels);
        }

        public void Process(float[] data, int channels)
        {
            float gain = _gain;
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float level = data[i + c] < 0f ? -data[i + c] : data[i + c];
                    // Not a number, or endless: one such sample could damage a speaker, and would never fade.
                    if (!(level <= float.MaxValue))
                    {
                        data[i + c] = 0f;
                        continue;
                    }

                    if (level > peak)
                    {
                        peak = level;
                    }
                }

                gain += _release;
                if (gain > 1f)
                {
                    gain = 1f;
                }

                // Down at once, so that not one sample gets past.
                if (peak * gain > _ceiling)
                {
                    gain = _ceiling / peak;
                }

                if (gain < 1f)
                {
                    for (int c = 0; c < channels; c++)
                    {
                        data[i + c] *= gain;
                    }
                }
            }

            _gain = gain;
        }
    }
}
