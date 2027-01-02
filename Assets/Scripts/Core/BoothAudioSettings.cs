using System;
using UnityEngine;

namespace Breach.Core
{
    // How loud each part of the game is, and how the loud moments make room for themselves. Without this asset the
    // game uses the same values from here.
    [CreateAssetMenu(menuName = "BREACH-9/Booth Audio", fileName = "BoothAudio")]
    public sealed class BoothAudioSettings : ScriptableObject
    {
        [Header("Levels")]
        [Tooltip("Everything together, before the limiter.")]
        [Range(0f, 1f)] public float masterLevel = 0.7f;
        [Range(0f, 1f)] public float sfxLevel = 1f;
        [Range(0f, 1f)] public float weaponsLevel = 1f;
        [Tooltip("The door thump and the knockout. Turn this down first if a subwoofer booms.")]
        [Range(0f, 1f)] public float breachBassLevel = 1f;
        [Tooltip("Hits, kills and everything else that tells the player how they are doing.")]
        [Range(0f, 1f)] public float comboLevel = 1f;
        [Tooltip("Siren, bell, chime and footsteps.")]
        [Range(0f, 1f)] public float ambientLevel = 1f;

        [Header("Limiter")]
        [Tooltip("The loudest the game can ever get. 0.89 is -1 dB, 0.5 is -6 dB. It cannot be raised above 0.89.")]
        [Range(0.2f, 0.89f)] public float limiterCeiling = 0.89f;
        [Range(0.05f, 1f)] public float limiterReleaseSeconds = 0.25f;

        [Header("Making room")]
        [Tooltip("How far the rest is turned down for a kicked door. 0 switches it off. Enemy warnings are never turned down.")]
        [Range(0f, 0.6f)] public float breachDuck = 0.35f;
        [Tooltip("The same for a kill from five in a row, for effects and ambience only.")]
        [Range(0f, 0.6f)] public float comboDuck = 0.2f;
        [Range(0f, 0.5f)] public float duckHoldSeconds = 0.12f;
        [Range(0.05f, 1f)] public float duckReleaseSeconds = 0.35f;

        [Header("Voices")]
        [Tooltip("Sounds at the same time. When they are all in use the least important one gives way.")]
        [Range(4, 16)] public int maxVoices = 12;
        [Tooltip("The highest a kill is pitched in a long streak.")]
        [Range(1f, 1.8f)] public float comboPitchMax = 1.35f;

        // Raised when a value is changed in the Inspector, so it can be heard while playing.
        public event Action OnChanged;

        private void OnEnable()
        {
            Clamp();
        }

        // The Inspector keeps every value in its range. A file edited by hand may not.
        public void Clamp()
        {
            GameFeelSettings.KeepInRange(this);
        }

        private void OnValidate()
        {
            Clamp();
            if (OnChanged != null)
            {
                OnChanged();
            }
        }
    }
}
