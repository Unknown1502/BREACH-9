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
        private const float ReleaseSeconds = 0.25f;

        private float _gain = 1f;
        private float _release;

        private void Awake()
        {
            _release = 1f / (ReleaseSeconds * AudioSettings.outputSampleRate);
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
                if (peak * gain > Ceiling)
                {
                    gain = Ceiling / peak;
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
