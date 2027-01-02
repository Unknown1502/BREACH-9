using System;
using System.Reflection;
using UnityEngine;

namespace Breach.Core
{
    // Everything that decides how the game feels, in one place. The defaults are the values it shipped with,
    // and each component keeps its own copy of them, so the game plays the same without this asset.
    [CreateAssetMenu(menuName = "BREACH-9/Game Feel", fileName = "GameFeel")]
    public sealed class GameFeelSettings : ScriptableObject
    {
        [Header("Combo")]
        [Tooltip("Seconds between kills before the streak is lost. Changes scores, not only looks.")]
        [Range(0.5f, 10f)] public float comboWindowSeconds = 4f;
        [Tooltip("Off: the combo is plain text and the screen edge never lights up.")]
        public bool comboEscalation = true;
        [Tooltip("Kills in a row that reach each step.")]
        [Range(2, 50)] public int comboWarm = 3;
        [Range(2, 50)] public int comboHot = 5;
        [Range(2, 50)] public int comboBlazing = 8;
        [Tooltip("Opacity of the screen edge at the highest step. 0 keeps the text but not the edge.")]
        [Range(0f, 0.4f)] public float comboPulseStrength = 0.3f;
        [Range(0.05f, 1f)] public float comboPulseSeconds = 0.45f;
        [Tooltip("How much larger the combo text is at the highest step.")]
        [Range(0f, 0.25f)] public float comboTextGrowth = 0.25f;

        [Header("Gun")]
        [Tooltip("Degrees up per shot.")]
        [Range(0f, 7f)] public float recoilDegrees = 2.2f;
        [Tooltip("Degrees to the side per shot, left and right in turn.")]
        [Range(0f, 3f)] public float recoilSideDegrees = 0.9f;
        [Range(0f, 15f)] public float recoilMaxDegrees = 7f;
        [Tooltip("How fast the view climbs to the recoil.")]
        [Range(5f, 60f)] public float recoilRise = 30f;
        [Tooltip("Degrees per second the recoil falls back.")]
        [Range(1f, 60f)] public float recoilReturn = 7f;
        [Tooltip("Added to that for every degree still to go.")]
        [Range(0f, 30f)] public float recoilReturnSpring = 9f;
        [Tooltip("0 is silent.")]
        [Range(0f, 1f)] public float missTickVolume = 0.6f;

        [Header("Presses that come too early")]
        [Tooltip("A click this long before the gun is ready still fires.")]
        [Range(0f, 0.5f)] public float fireBufferSeconds = 0.15f;
        [Tooltip("The same for a click during a reload.")]
        [Range(0f, 1.5f)] public float reloadFireBufferSeconds = 0.5f;
        [Range(0f, 0.5f)] public float kickBufferSeconds = 0.2f;
        [Range(0f, 0.5f)] public float jumpBufferSeconds = 0.12f;
        [Tooltip("A jump still counts this long after walking off an edge.")]
        [Range(0f, 0.5f)] public float coyoteSeconds = 0.1f;

        [Header("Doors and hit-stop")]
        [Tooltip("From pressing Q to the boot meeting the door.")]
        [Range(0f, 0.3f)] public float doorKickDelaySeconds = 0.12f;
        [Range(0f, 1f)] public float doorShakeSeconds = 0.28f;
        [Range(0f, 4f)] public float doorShakeDegrees = 1.4f;
        [Range(0f, 0.1f)] public float doorHitStopSeconds = 0.06f;
        [Range(0f, 0.1f)] public float killHitStopSeconds = 0.03f;
        [Range(0f, 0.1f)] public float knockoutHitStopSeconds = 0.1f;
        [Tooltip("Blending in and out of the slow motion after a door.")]
        [Range(0.01f, 0.5f)] public float slowMotionBlendSeconds = 0.18f;

        [Header("Screen")]
        [Tooltip("The coloured edge for a kill, a penalty and a door.")]
        [Range(0.01f, 1f)] public float flashSeconds = 0.22f;
        [Range(0f, 0.5f)] public float flashOpacity = 0.16f;
        [Range(0f, 3f)] public float knockoutBeatSeconds = 1.1f;
        [Tooltip("Keys do nothing on the results for this long.")]
        [Range(0f, 2f)] public float replayGuardSeconds = 0.6f;
        [Range(0.3f, 3f)] public float restartHoldSeconds = 1f;
        [Tooltip("After PLAY AGAIN, how long the way back to the contracts is shown. 0 hides it.")]
        [Range(0f, 15f)] public float contractHintSeconds = 5f;

        // Raised when a value is changed in the Inspector, so it can be felt while playing.
        public event Action OnChanged;

        private void OnEnable()
        {
            Clamp();
        }

        private void OnValidate()
        {
            Clamp();
            if (OnChanged != null)
            {
                OnChanged();
            }
        }

        // The Inspector keeps every value in its range. A file edited by hand may not.
        public void Clamp()
        {
            KeepInRange(this);
            comboHot = Mathf.Max(comboHot, comboWarm);
            comboBlazing = Mathf.Max(comboBlazing, comboHot);
        }

        internal static void KeepInRange(ScriptableObject settings)
        {
            foreach (FieldInfo field in settings.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var range = (RangeAttribute)Attribute.GetCustomAttribute(field, typeof(RangeAttribute));
                if (range == null)
                {
                    continue;
                }

                if (field.FieldType == typeof(int))
                {
                    field.SetValue(settings, Mathf.Clamp((int)field.GetValue(settings), (int)range.min, (int)range.max));
                }
                else
                {
                    float value = (float)field.GetValue(settings);
                    field.SetValue(settings, float.IsNaN(value) ? range.min : Mathf.Clamp(value, range.min, range.max));
                }
            }
        }
    }

    // A component that takes its feel from the settings. Without them it keeps its own values.
    public interface IFeelTuned
    {
        void ApplyFeel(GameFeelSettings settings);
    }
}
