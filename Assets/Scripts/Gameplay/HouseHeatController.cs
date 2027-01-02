using System;
using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using UnityEngine;

namespace Breach.Gameplay
{
    public enum HeatStage
    {
        Quiet,
        Alert,
        Lockdown,
        LastCall
    }

    public enum HeatSource
    {
        Gunfire,
        Kill,
        Destruction,
        Alarm,
        VipLost
    }

    // How roused the casino is, 0 to 100. Noise raises it, nothing but a new run lowers it.
    // It steers pacing and presentation only: score, enemy numbers, damage and ambush limits are not touched.
    [DisallowMultipleComponent]
    public sealed class HouseHeatController : MonoBehaviour
    {
        public const float Maximum = 100f;
        private static readonly float[] Thresholds = { 0f, 25f, 50f, 75f };

        [SerializeField] private GameManager game;
        [Header("Heat added by each event")]
        [SerializeField, Min(0f)] private float gunfire = 0.5f;
        [SerializeField, Min(0f)] private float kill = 4f;
        [SerializeField, Min(0f)] private float destruction = 3f;
        [Tooltip("A door kicked in, or an ambush called.")]
        [SerializeField, Min(0f)] private float alarm = 5f;
        [SerializeField, Min(0f)] private float vipLost = 8f;
        [Header("Per stage: Quiet, Alert, Lockdown, Last Call")]
        [Tooltip("Length of the pauses between enemy attacks. Wind-ups never change.")]
        [SerializeField] private float[] restScale = { 1f, 0.9f, 0.8f, 0.65f };
        [Tooltip("How often a due ambush tries the hardest patterns first.")]
        [SerializeField] private float[] hardBias = { 0f, 0f, 0.6f, 0.85f };

        // A new stage was reached, or a reset brought the house back to Quiet.
        public event Action<HeatStage> OnStageChanged;
        public event Action OnChanged;
        // The last ten seconds have begun. Once a run, whatever the heat.
        public event Action OnFinalCall;

        public float Value { get; private set; }
        public HeatStage Stage { get; private set; }
        public bool FinalCall { get; private set; }
        // What the lights and sirens should be doing: the last ten seconds always look like last call.
        public HeatStage Mood { get { return FinalCall ? HeatStage.LastCall : Stage; } }

        private void Awake()
        {
            if (game == null)
            {
                game = FindObjectOfType<GameManager>();
            }
        }

        private void OnEnable()
        {
            Sfx.Requested += HandleSound;
            game.OnPulseFired += HandleShot;
            game.OnKillReport += HandleKill;
            game.OnFinalSecond += HandleFinalSecond;
            game.Breach.OnBreachComplete += HandleBreachComplete;
            game.Breach.OnBreachReset += Cool;
            game.Ambushes.OnAmbush += HandleAmbush;
        }

        private void OnDisable()
        {
            Sfx.Requested -= HandleSound;
            if (game == null)
            {
                return;
            }

            game.OnPulseFired -= HandleShot;
            game.OnKillReport -= HandleKill;
            game.OnFinalSecond -= HandleFinalSecond;
            if (game.Breach != null)
            {
                game.Breach.OnBreachComplete -= HandleBreachComplete;
                game.Breach.OnBreachReset -= Cool;
            }

            if (game.Ambushes != null)
            {
                game.Ambushes.OnAmbush -= HandleAmbush;
            }
        }

        public float PointsFor(HeatSource source)
        {
            switch (source)
            {
                case HeatSource.Gunfire: return gunfire;
                case HeatSource.Kill: return kill;
                case HeatSource.Destruction: return destruction;
                case HeatSource.Alarm: return alarm;
                default: return vipLost;
            }
        }

        // Ignored on the title and results screens.
        public void Report(HeatSource source)
        {
            if (game.CurrentRun.State != GameState.Playing || Value >= Maximum)
            {
                return;
            }

            Value = Mathf.Min(Maximum, Value + PointsFor(source));
            // One stage at a time, so none can be skipped or announced twice.
            while (Stage < HeatStage.LastCall && Value >= Thresholds[(int)Stage + 1])
            {
                Enter(Stage + 1);
            }

            Changed();
        }

        private void Enter(HeatStage stage)
        {
            Stage = stage;
            game.Rooms.RestScale = restScale[(int)stage];
            game.Ambushes.HardBias = hardBias[(int)stage];
            if (OnStageChanged != null)
            {
                OnStageChanged(stage);
            }
        }

        private void Changed()
        {
            if (OnChanged != null)
            {
                OnChanged();
            }
        }

        private void Cool()
        {
            Value = 0f;
            FinalCall = false;
            Enter(HeatStage.Quiet);
            Changed();
        }

        private void HandleShot()
        {
            Report(HeatSource.Gunfire);
        }

        private void HandleKill(KillReport report)
        {
            Report(HeatSource.Kill);
            if (report.Environmental)
            {
                Report(HeatSource.Destruction);
            }
        }

        private void HandleSound(AudioCue cue)
        {
            // Only breaking props make this sound.
            if (cue == AudioCue.Shatter)
            {
                Report(HeatSource.Destruction);
            }
        }

        private void HandleBreachComplete(EntryType entry)
        {
            if (entry == EntryType.FastEntry)
            {
                Report(HeatSource.Alarm);
            }
        }

        private void HandleAmbush(AmbushPattern pattern)
        {
            Report(HeatSource.Alarm);
        }

        private void HandleFinalSecond(int second)
        {
            if (FinalCall)
            {
                return;
            }

            FinalCall = true;
            if (OnFinalCall != null)
            {
                OnFinalCall();
            }
        }
    }
}
