using UnityEngine;

namespace Breach.Core
{
    // Hands the tuning asset to everything it tunes, before any of it wakes up.
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class GameFeel : MonoBehaviour
    {
        [SerializeField] private GameFeelSettings settings;
        // Each one is an IFeelTuned.
        [SerializeField] private MonoBehaviour[] tuned;

        public GameFeelSettings Settings { get { return settings; } }

        private void Awake()
        {
            Apply();
        }

        private void OnEnable()
        {
            if (settings != null)
            {
                settings.OnChanged += Apply;
            }
        }

        private void OnDisable()
        {
            if (settings != null)
            {
                settings.OnChanged -= Apply;
            }
        }

        // Null leaves every component with the values it has.
        public void Use(GameFeelSettings chosen)
        {
            OnDisable();
            settings = chosen;
            if (settings != null)
            {
                settings.Clamp();
            }

            OnEnable();
            Apply();
        }

        private void Apply()
        {
            if (settings == null || tuned == null)
            {
                return;
            }

            for (int i = 0; i < tuned.Length; i++)
            {
                var target = tuned[i] as IFeelTuned;
                if (target != null)
                {
                    target.ApplyFeel(settings);
                }
            }
        }
    }
}
