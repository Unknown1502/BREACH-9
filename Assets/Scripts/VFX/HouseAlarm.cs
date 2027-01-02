using System.Collections;
using Breach.Core;
using Breach.Feedback;
using Breach.Gameplay;
using UnityEngine;

namespace Breach.VFX
{
    // Turns the casino's own lights red as the heat climbs, and sounds the sirens.
    // Adds no lights and no cameras: it recolours what is already drawn. Nothing runs while the house is quiet.
    [DisallowMultipleComponent]
    public sealed class HouseAlarm : MonoBehaviour
    {
        [SerializeField] private GameManager game;
        [SerializeField] private HouseHeatController heat;
        [SerializeField] private RoomManager rooms;
        [Header("Per stage: Quiet, Alert, Lockdown, Last Call")]
        [SerializeField] private float[] redness = { 0f, 0.16f, 0.42f, 0.55f };
        [SerializeField] private float[] swing = { 0f, 0f, 0.22f, 0.3f };
        // Slow on purpose: a sweep, never a strobe.
        [SerializeField] private float[] sweepsPerSecond = { 0f, 0f, 0.5f, 0.8f };
        [SerializeField] private float[] sirenEverySeconds = { 0f, 0f, 7f, 4f };
        [SerializeField, Min(0.1f)] private float fadePerSecond = 1f;

        private Light[][] _lamps;
        private Color[][] _lampColours;
        private Color _sky;
        private Color _equator;
        private Color _ground;
        private Color _fog;
        private HeatStage _mood;
        private float _base;
        private float _phase;
        private float _sirenIn;
        private Coroutine _glow;

        // How red the lights are now, 0 to 1.
        public float Level { get; private set; }

        private void Awake()
        {
            _sky = RenderSettings.ambientSkyColor;
            _equator = RenderSettings.ambientEquatorColor;
            _ground = RenderSettings.ambientGroundColor;
            _fog = RenderSettings.fogColor;
            _lamps = new Light[rooms.Rooms.Length][];
            _lampColours = new Color[_lamps.Length][];
            for (int i = 0; i < _lamps.Length; i++)
            {
                _lamps[i] = rooms.Rooms[i].Lamps;
                _lampColours[i] = new Color[_lamps[i].Length];
                for (int j = 0; j < _lamps[i].Length; j++)
                {
                    _lampColours[i][j] = _lamps[i][j].color;
                }
            }
        }

        private void OnEnable()
        {
            heat.OnStageChanged += HandleStage;
            heat.OnFinalCall += HandleFinalCall;
            game.OnFinalSecond += HandleFinalSecond;
            game.OnRunEnded += HandleRunEnded;
        }

        private void OnDisable()
        {
            if (heat != null)
            {
                heat.OnStageChanged -= HandleStage;
                heat.OnFinalCall -= HandleFinalCall;
            }

            if (game != null)
            {
                game.OnFinalSecond -= HandleFinalSecond;
                game.OnRunEnded -= HandleRunEnded;
            }

            // Disabling stops the coroutine, so the lights are put back by hand.
            _glow = null;
            _mood = HeatStage.Quiet;
            _base = 0f;
            Paint(0f);
        }

        private void HandleStage(HeatStage stage)
        {
            if (stage == HeatStage.Alert)
            {
                Sfx.Play(AudioCue.SecurityChime);
            }

            Follow(heat.Mood);
        }

        private void HandleFinalCall()
        {
            Sfx.Play(AudioCue.LastCallBell);
            Follow(heat.Mood);
        }

        private void HandleFinalSecond(int second)
        {
            Sfx.Play(AudioCue.CountdownTick);
        }

        private void HandleRunEnded()
        {
            Follow(HeatStage.Quiet);
        }

        private void Follow(HeatStage mood)
        {
            if (mood == _mood)
            {
                return;
            }

            _mood = mood;
            _sirenIn = 0f;
            if (_glow == null)
            {
                _glow = StartCoroutine(Glow());
            }
        }

        // Runs only while the lights are moving: a steady stage lets it end.
        private IEnumerator Glow()
        {
            while (true)
            {
                float dt = Time.unscaledDeltaTime;
                int mood = (int)_mood;
                _base = Mathf.MoveTowards(_base, redness[mood], fadePerSecond * dt);
                _phase = swing[mood] > 0f ? _phase + sweepsPerSecond[mood] * dt : 0f;
                Paint(_base + swing[mood] * (0.5f - 0.5f * Mathf.Cos(_phase * Mathf.PI * 2f)));
                if (sirenEverySeconds[mood] > 0f && (_sirenIn -= dt) <= 0f)
                {
                    _sirenIn = sirenEverySeconds[mood];
                    Sfx.Play(AudioCue.Siren);
                }

                if (_base == redness[mood] && swing[mood] <= 0f)
                {
                    _glow = null;
                    yield break;
                }

                yield return null;
            }
        }

        private void Paint(float level)
        {
            Level = level;
            RenderSettings.ambientSkyColor = Redden(_sky, level);
            RenderSettings.ambientEquatorColor = Redden(_equator, level);
            RenderSettings.ambientGroundColor = Redden(_ground, level);
            RenderSettings.fogColor = Redden(_fog, level);
            for (int i = 0; i < _lamps.Length; i++)
            {
                for (int j = 0; j < _lamps[i].Length; j++)
                {
                    if (_lamps[i][j] != null)
                    {
                        _lamps[i][j].color = Redden(_lampColours[i][j], level);
                    }
                }
            }
        }

        // Keeps the brightness, so enemies stay as easy to see as they were.
        private static Color Redden(Color colour, float level)
        {
            if (level <= 0f)
            {
                return colour;
            }

            float bright = colour.maxColorComponent;
            return Color.Lerp(colour, new Color(bright * 1.25f, bright * 0.2f, bright * 0.16f, colour.a), level);
        }
    }
}
