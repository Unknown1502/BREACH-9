using System.Globalization;
using System.Text;
using Breach.Analytics;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using Breach.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Breach.UI
{
    [DisallowMultipleComponent]
    public sealed class UIManager : MonoBehaviour, IFeelTuned
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private CanvasGroup idlePanel;
        [SerializeField] private CanvasGroup playingPanel;
        [SerializeField] private CanvasGroup endScreenPanel;
        [SerializeField] private TextMeshProUGUI idleTitleText;
        [SerializeField] private TextMeshProUGUI idlePromptText;
        [SerializeField] private TextMeshProUGUI idleLeaderboardText;
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private TextMeshProUGUI scoreText;
        [SerializeField] private TextMeshProUGUI comboText;
        [SerializeField] private TextMeshProUGUI entryMultiplierText;
        [SerializeField] private TextMeshProUGUI remainingHostilesText;
        [SerializeField] private TextMeshProUGUI crosshairText;
        [SerializeField] private TextMeshProUGUI timeFeedbackText;
        [SerializeField] private TextMeshProUGUI finalScoreText;
        [SerializeField] private TextMeshProUGUI averageReactionText;
        [SerializeField] private TextMeshProUGUI accuracyText;
        [SerializeField] private TextMeshProUGUI roomsClearedText;
        [SerializeField] private TextMeshProUGUI endLeaderboardText;
        [SerializeField] private TextMeshProUGUI autoResetText;
        [SerializeField] private TextMeshProUGUI saveStatusText;
        [SerializeField] private TMP_InputField initialsInputField;
        [SerializeField] private Button saveButton;
        [SerializeField] private Color positiveTimeColor = new Color(0.25f, 1f, 0.45f, 1f);
        [SerializeField] private Color negativeTimeColor = new Color(1f, 0.2f, 0.2f, 1f);
        [SerializeField] private TextMeshProUGUI killsText;
        [SerializeField] private TextMeshProUGUI ammoText;
        [SerializeField] private TextMeshProUGUI healthText;
        [SerializeField] private TextMeshProUGUI killPopupText;
        [SerializeField] private TextMeshProUGUI killFeedText;
        [SerializeField] private TextMeshProUGUI breachPromptText;
        [SerializeField] private TextMeshProUGUI hitMarkerText;
        [SerializeField] private TextMeshProUGUI totalKillsText;
        [SerializeField] private TextMeshProUGUI bestComboText;
        [SerializeField] private RectTransform healthFill;
        [SerializeField] private RectTransform comboFill;
        [SerializeField] private Image damageOverlay;
        [SerializeField] private TextMeshProUGUI hitLabelText;
        [SerializeField] private CanvasGroup targetPanel;
        [SerializeField] private TextMeshProUGUI targetNameText;
        [SerializeField] private RectTransform targetFill;
        [SerializeField] private TextMeshProUGUI ambushAlertText;
        [SerializeField] private TextMeshProUGUI reactionText;
        // Chevrons that circle the crosshair and point at where an ambush came from.
        [SerializeField] private CanvasGroup[] threatMarkers;
        [SerializeField] private TextMeshProUGUI fastestReactionText;
        [SerializeField] private TextMeshProUGUI takedownText;
        [SerializeField] private TextMeshProUGUI bestRoomText;
        [SerializeField] private TextMeshProUGUI ambushStatsText;
        [SerializeField] private TextMeshProUGUI endHeadlineText;
        [SerializeField] private CanvasGroup replayPanel;
        [SerializeField] private Button replayButton;
        [SerializeField] private CanvasGroup knockoutPanel;
        [SerializeField] private TextMeshProUGUI knockoutTimeText;
        [SerializeField] private CanvasGroup restartPanel;
        [SerializeField] private RectTransform restartFill;
        // The edge of the screen, under everything else on it.
        [SerializeField] private Image comboPulse;
        [SerializeField] private Image comboBar;
        [SerializeField] private bool comboEscalation = true;
        // Kills in a row that reach each step.
        [SerializeField, Min(2)] private int comboWarm = 3;
        [SerializeField, Min(2)] private int comboHot = 5;
        [SerializeField, Min(2)] private int comboBlazing = 8;
        [SerializeField, Range(0f, 0.4f)] private float comboPulseStrength = 0.3f;
        [SerializeField, Min(0.05f)] private float comboPulseSeconds = 0.45f;
        [SerializeField, Range(0f, 0.25f)] private float comboTextGrowth = 0.25f;

        private const int ComboSteps = 3;
        // Pink, gold, orange, white-hot. Never red, which means being hurt.
        private static readonly Color[] ComboColors =
        {
            new Color(1f, 0.32f, 0.6f), new Color(1f, 0.8f, 0.25f), new Color(1f, 0.55f, 0.12f), new Color(1f, 0.97f, 0.82f)
        };
        private static readonly Color PulseColor = new Color(1f, 0.74f, 0.2f);
        private static readonly Color HostileAim = new Color(1f, 0.3f, 0.22f);
        private static readonly Color FriendlyAim = new Color(0.35f, 0.8f, 1f);
        private static readonly Color NeutralAim = new Color(1f, 0.95f, 0.85f);
        private static readonly Color HeadColor = new Color(1f, 0.85f, 0.15f);
        // The health readout stays up this long after the crosshair leaves or a hit lands.
        private const float TargetHoldSeconds = 1.2f;
        private const float AlertSeconds = 1.5f;
        private const float ReadoutSeconds = 1.4f;
        private const float MarkerRadius = 250f;
        private const int LowAmmo = 2;
        // Long enough that reloading never flashes the restart bar.
        private const float RestartBarFrom = 0.2f;
        private const float KnockoutSlamSeconds = 0.16f;

        private readonly Vector3[] _markerSource = new Vector3[2];
        private readonly float[] _markerRemaining = new float[2];
        private int _nextMarker;
        private float _alertRemaining;
        private float _readoutRemaining;

        private Actor _target;
        private float _targetRemaining;
        private float _hitLabelRemaining;
        private float _markerScale = 1f;

        private readonly StringBuilder _leaderboardBuilder = new StringBuilder(512);
        private GameState _displayedState;
        private bool _resultsShown;
        private float _knockoutAge;
        private float _leaderboardRefreshRemaining;
        private float _feedbackRemaining;
        private float _crosshairPulseRemaining;
        private int _lastTimerTenth = -1;
        private long _lastDisplayedScore = -1L;
        private int _lastDisplayedCombo = -1;
        private int _lastDisplayedHostiles = -1;
        private int _lastAutoResetSecond = -1;
        private float _lastDisplayedMultiplier = -1f;
        private bool _endStatsRendered;
        private bool _crosshairPulsed;
        private bool? _saveButtonWasInteractable;
        private readonly string[] _feed = new string[4];
        private readonly float[] _feedTime = new float[4];
        private float _popupRemaining;
        private float _hitMarkerRemaining;
        private float _damageFlash;
        private int _lastKills = -1;
        private int _lastAmmo = -1;
        private int _lastHealth = -1;
        private bool _feedDirty;
        private float _grabCheck;
        private bool _canGrab;
        // Anyone who has thrown something once knows how.
        private bool _hasThrown;
        private Color _timerColor;
        private bool _finalSeconds;
        private float _timerPulse;
        private int _comboStep;
        private float _comboScale = 1f;
        private float _comboPulse;

        // Whoever the nameplate over the crosshair is about, if it is showing.
        public Actor Named { get { return _targetRemaining > 0f ? _target : null; } }
        public string PromptText { get { return breachPromptText.text; } }

        public void ApplyFeel(GameFeelSettings settings)
        {
            comboEscalation = settings.comboEscalation;
            comboWarm = settings.comboWarm;
            comboHot = settings.comboHot;
            comboBlazing = settings.comboBlazing;
            comboPulseStrength = settings.comboPulseStrength;
            comboPulseSeconds = settings.comboPulseSeconds;
            comboTextGrowth = settings.comboTextGrowth;
            _lastDisplayedCombo = -1;
        }

        private void Awake()
        {
            if (gameManager == null)
            {
                gameManager = FindObjectOfType<GameManager>();
            }

            if (idleTitleText != null)
            {
                idleTitleText.text = "BREACH-9: ZERO HOUR";
            }

            if (idlePromptText != null)
            {
                idlePromptText.text = "PRESS  Q  TO KICK THE DOOR IN  (SCORE x2)     OR  E  TO EASE IN  (x1)";
            }

            if (crosshairText != null)
            {
                crosshairText.text = "+";
            }

            if (timerText != null)
            {
                _timerColor = timerText.color;
            }

            if (timeFeedbackText != null)
            {
                timeFeedbackText.text = string.Empty;
                timeFeedbackText.gameObject.SetActive(false);
            }

            UpdatePanelVisibility(GameState.Idle);
        }

        private void OnEnable()
        {
            if (gameManager == null)
            {
                gameManager = FindObjectOfType<GameManager>();
            }

            if (gameManager != null)
            {
                gameManager.OnTimeFeedback += HandleTimeFeedback;
                gameManager.OnPulseFired += HandlePulseFired;
                gameManager.OnKillConfirmed += HandleKill;
                gameManager.OnBonus += HandleBonus;
                gameManager.OnReaction += HandleReaction;
                gameManager.OnFinalSecond += HandleFinalSecond;
                if (gameManager.Ambushes != null)
                {
                    gameManager.Ambushes.OnArrival += HandleArrival;
                }
                if (gameManager.Weapon != null)
                {
                    gameManager.Weapon.OnTargetHit += HandleTargetHit;
                }

                if (gameManager.Melee != null)
                {
                    gameManager.Melee.OnKickLanded += HandleKickLanded;
                    gameManager.Melee.OnThrow += HandleThrow;
                }
                if (gameManager.Health != null)
                {
                    gameManager.Health.OnDamaged += HandleDamaged;
                }
            }

            if (saveButton != null)
            {
                saveButton.onClick.AddListener(HandleSaveClicked);
            }

            if (replayButton != null)
            {
                replayButton.onClick.AddListener(HandleReplayClicked);
            }
        }

        private void OnDisable()
        {
            if (gameManager != null)
            {
                gameManager.OnTimeFeedback -= HandleTimeFeedback;
                gameManager.OnPulseFired -= HandlePulseFired;
                gameManager.OnKillConfirmed -= HandleKill;
                gameManager.OnBonus -= HandleBonus;
                gameManager.OnReaction -= HandleReaction;
                gameManager.OnFinalSecond -= HandleFinalSecond;
                if (gameManager.Ambushes != null)
                {
                    gameManager.Ambushes.OnArrival -= HandleArrival;
                }
                if (gameManager.Weapon != null)
                {
                    gameManager.Weapon.OnTargetHit -= HandleTargetHit;
                }

                if (gameManager.Melee != null)
                {
                    gameManager.Melee.OnKickLanded -= HandleKickLanded;
                    gameManager.Melee.OnThrow -= HandleThrow;
                }
                if (gameManager.Health != null)
                {
                    gameManager.Health.OnDamaged -= HandleDamaged;
                }
            }

            if (saveButton != null)
            {
                saveButton.onClick.RemoveListener(HandleSaveClicked);
            }

            if (replayButton != null)
            {
                replayButton.onClick.RemoveListener(HandleReplayClicked);
            }
        }

        private void Update()
        {
            if (gameManager == null)
            {
                return;
            }

            RunState run = gameManager.CurrentRun;
            if (run.State != _displayedState)
            {
                // A replay goes from the results straight into the next run, with no title in between.
                bool leavingResults = _displayedState == GameState.EndScreen;
                _displayedState = run.State;
                _resultsShown = gameManager.ResultsReady;
                UpdatePanelVisibility(_displayedState);
                ResetDisplayCaches();
                _leaderboardRefreshRemaining = 0f;

                if (_displayedState == GameState.Idle || leavingResults)
                {
                    ClearTransientFeedback();
                }

                if (leavingResults && initialsInputField != null)
                {
                    // Or the next visitor's keys would still be typed into it.
                    initialsInputField.DeactivateInputField();
                }

                if (_displayedState == GameState.EndScreen)
                {
                    BeginEndScreen(run);
                }
            }
            else if (gameManager.ResultsReady != _resultsShown)
            {
                _resultsShown = gameManager.ResultsReady;
                UpdatePanelVisibility(_displayedState);
            }

            if (run.State == GameState.Playing)
            {
                UpdatePlayingHud(run);
            }
            else if (run.State == GameState.EndScreen)
            {
                if (_resultsShown)
                {
                    UpdateEndScreen(run);
                }
                else
                {
                    UpdateKnockout();
                }
            }
            else
            {
                UpdateIdleScreen();
            }

            // "R" must be typeable as an initial.
            if (gameManager.Breach != null)
            {
                gameManager.Breach.ResetKeySuppressed = run.State == GameState.EndScreen &&
                    initialsInputField != null && initialsInputField.isFocused;
            }

            UpdateFeedback(Time.unscaledDeltaTime);
            UpdateCrosshair(Time.unscaledDeltaTime);
            UpdateTarget(Time.unscaledDeltaTime, run.State == GameState.Playing);
            UpdateEffects(Time.unscaledDeltaTime);
            UpdateThreats(Time.unscaledDeltaTime, run.State == GameState.Playing);
            UpdatePrompt(run);
            UpdateTimerPulse(run);
        }

        private void BeginEndScreen(RunState run)
        {
            if (initialsInputField != null && string.IsNullOrWhiteSpace(initialsInputField.text))
            {
                initialsInputField.text = "C9F";
            }

            if (saveStatusText != null)
            {
                saveStatusText.text = string.Empty;
            }

            if (endHeadlineText != null)
            {
                endHeadlineText.text = (run.KnockedOut ? "KNOCKED OUT" : "THE HOUSE CALLS TIME") + "  —  RAID REPORT";
            }

            if (knockoutTimeText != null)
            {
                int left = Mathf.CeilToInt(run.SecondsLeft);
                knockoutTimeText.text = left.ToString(CultureInfo.InvariantCulture) +
                    (left == 1 ? " SECOND" : " SECONDS") + " LEFT ON THE CLOCK";
            }

            _knockoutAge = 0f;
        }

        // Slams in, then holds still to be read.
        private void UpdateKnockout()
        {
            if (knockoutPanel == null)
            {
                return;
            }

            _knockoutAge += Time.unscaledDeltaTime;
            knockoutPanel.transform.localScale =
                Vector3.one * (1f + 0.4f * Mathf.Clamp01(1f - _knockoutAge / KnockoutSlamSeconds));
        }

        private void HandleThrow()
        {
            _hasThrown = true;
        }

        private void HandleFinalSecond(int second)
        {
            _finalSeconds = true;
            _timerPulse = 1f;
        }

        // The last ten seconds turn the clock red and make it beat.
        private void UpdateTimerPulse(RunState run)
        {
            if (!_finalSeconds || timerText == null)
            {
                return;
            }

            _finalSeconds = run.State == GameState.Playing && run.TimeRemaining <= GameManager.FinalSeconds;
            _timerPulse = Mathf.Max(0f, _timerPulse - Time.unscaledDeltaTime * 3f);
            timerText.color = _finalSeconds ? new Color(1f, 0.22f, 0.16f) : _timerColor;
            timerText.rectTransform.localScale = Vector3.one * (_finalSeconds ? 1.12f + 0.28f * _timerPulse : 1f);
        }

        private void UpdatePlayingHud(RunState run)
        {
            int timerTenth = Mathf.CeilToInt(run.TimeRemaining * 10f);
            if (timerTenth != _lastTimerTenth && timerText != null)
            {
                timerText.text = (timerTenth / 10f).ToString("F1", CultureInfo.InvariantCulture) + "s";
                _lastTimerTenth = timerTenth;
            }

            if (_lastDisplayedScore != run.TotalScore && scoreText != null)
            {
                scoreText.text = "SCORE  " + run.TotalScore.ToString("N0", CultureInfo.InvariantCulture);
                _lastDisplayedScore = run.TotalScore;
            }

            if (_lastDisplayedCombo != run.Combo && comboText != null)
            {
                comboText.text = run.Chain > 0 ? "COMBO x" + run.Chain.ToString(CultureInfo.InvariantCulture) : string.Empty;
                _lastDisplayedCombo = run.Combo;
                _comboStep = ComboStep(run.Chain);
                comboText.color = ComboColors[_comboStep];
                if (comboBar != null)
                {
                    comboBar.color = ComboColors[_comboStep];
                }
            }

            if (entryMultiplierText != null && _lastDisplayedMultiplier != run.EntryMultiplier)
            {
                entryMultiplierText.text = "ENTRY  x" + run.EntryMultiplier.ToString("0.##", CultureInfo.InvariantCulture);
                _lastDisplayedMultiplier = run.EntryMultiplier;
            }

            if (_lastDisplayedHostiles != gameManager.RemainingHostiles && remainingHostilesText != null)
            {
                remainingHostilesText.text = "HOSTILES  " + gameManager.RemainingHostiles.ToString(CultureInfo.InvariantCulture);
                _lastDisplayedHostiles = gameManager.RemainingHostiles;
            }

            if (killsText != null && _lastKills != run.Kills)
            {
                killsText.text = "KILLS  " + run.Kills.ToString(CultureInfo.InvariantCulture);
                _lastKills = run.Kills;
            }

            if (comboFill != null)
            {
                comboFill.localScale = new Vector3(
                    Mathf.Clamp01(run.ComboTimeRemaining / run.ComboWindowSeconds), 1f, 1f);
            }

            PlayerWeapon weapon = gameManager.Weapon;
            int ammo = weapon.IsReloading ? -2 : weapon.Ammo;
            if (ammoText != null && ammo != _lastAmmo)
            {
                ammoText.text = weapon.IsReloading
                    ? "RELOADING"
                    : weapon.Ammo.ToString(CultureInfo.InvariantCulture) + " / " + weapon.MagazineSize.ToString(CultureInfo.InvariantCulture);
                _lastAmmo = ammo;
            }

            if (restartPanel != null)
            {
                float held = gameManager.Breach.RestartProgress;
                restartPanel.alpha = held >= RestartBarFrom ? 1f : 0f;
                restartFill.localScale = new Vector3(held, 1f, 1f);
            }

            int health = Mathf.CeilToInt(gameManager.Health.Health);
            if (healthFill != null)
            {
                healthFill.localScale = new Vector3(gameManager.Health.Normalized, 1f, 1f);
            }

            if (healthText != null && health != _lastHealth)
            {
                healthText.text = "HEALTH  " + health.ToString(CultureInfo.InvariantCulture);
                _lastHealth = health;
            }
        }

        private void UpdateEndScreen(RunState run)
        {
            if (!_endStatsRendered)
            {
                if (finalScoreText != null)
                {
                    finalScoreText.text = "FINAL SCORE  " + run.TotalScore.ToString("N0", CultureInfo.InvariantCulture);
                }

                RenderThreatStats(gameManager.Analytics.Summarize());

                if (accuracyText != null)
                {
                    accuracyText.text = "ACCURACY  " + run.AccuracyPercent.ToString("F1", CultureInfo.InvariantCulture) + "%";
                }

                if (roomsClearedText != null)
                {
                    roomsClearedText.text = "ROOMS CLEARED  " + run.RoomsCleared.ToString(CultureInfo.InvariantCulture);
                }

                if (totalKillsText != null)
                {
                    totalKillsText.text = "TOTAL ELIMINATIONS  " + run.Kills.ToString(CultureInfo.InvariantCulture);
                }

                if (bestComboText != null)
                {
                    bestComboText.text = "BEST COMBO  x" + run.BestChain.ToString(CultureInfo.InvariantCulture);
                }

                _endStatsRendered = true;
            }

            int resetSecond = Mathf.CeilToInt(run.EndScreenSecondsRemaining);
            if (autoResetText != null && resetSecond != _lastAutoResetSecond)
            {
                autoResetText.text = "Auto-reset in " + resetSecond.ToString(CultureInfo.InvariantCulture) + "s...";
                _lastAutoResetSecond = resetSecond;
            }

            if (replayPanel != null)
            {
                bool ready = gameManager.CanReplay;
                replayPanel.alpha = ready ? 1f : 0.35f;
                replayPanel.transform.localScale =
                    Vector3.one * (ready ? 1f + 0.02f * Mathf.Sin(Time.unscaledTime * 5f) : 1f);
            }

            bool saveButtonInteractable = !gameManager.HasSavedRun;
            if (saveButton != null && _saveButtonWasInteractable != saveButtonInteractable)
            {
                saveButton.interactable = saveButtonInteractable;
                _saveButtonWasInteractable = saveButtonInteractable;
            }

            RefreshLeaderboardIfDue(Time.unscaledDeltaTime, false);
        }

        // A figure with too little behind it is shown as dashes, never as zero.
        private void RenderThreatStats(CombatSummary summary)
        {
            CultureInfo invariant = CultureInfo.InvariantCulture;
            if (averageReactionText != null)
            {
                averageReactionText.text = summary.HasAverage
                    ? "AVG REACTION  " + summary.AverageMs.ToString("F0", invariant) + " ms"
                    : "AVG REACTION  --  (needs " + gameManager.Analytics.MinimumSamples.ToString(invariant) + ")";
            }

            if (fastestReactionText != null)
            {
                fastestReactionText.text = "FASTEST  " +
                    (summary.Answered > 0 ? summary.FastestMs.ToString("F0", invariant) + " ms" : "--");
            }

            if (takedownText != null)
            {
                takedownText.text = "AVG TAKEDOWN  " + (summary.HasElimination
                    ? (summary.AverageEliminationMs / 1000d).ToString("F1", invariant) + " s"
                    : "--");
            }

            if (bestRoomText != null)
            {
                bestRoomText.text = "BEST ROOM  " + (summary.BestRoom != null
                    ? RoomTemplate.Title(summary.BestRoom) + "  " + summary.BestRoomMs.ToString("F0", invariant) + " ms"
                    : "--");
            }

            if (ambushStatsText != null)
            {
                ambushStatsText.text = "AMBUSHES  " + summary.Ambushes.ToString(invariant) + "    SURVIVED  " +
                    (summary.HasSurvival ? summary.SurvivalPercent.ToString("F0", invariant) + "%" : "--");
            }
        }

        private void HandleReaction(double reactionMs, long points)
        {
            if (reactionText == null)
            {
                return;
            }

            reactionText.text = "REACTION: " + reactionMs.ToString("F0", CultureInfo.InvariantCulture) + " MS" +
                (points > 0L ? "   +" + points.ToString("N0", CultureInfo.InvariantCulture) : string.Empty);
            _readoutRemaining = ReadoutSeconds;
        }

        private void HandleArrival(AmbushPattern pattern, EnemyAI enemy)
        {
            if (gameManager.CurrentRun.State != GameState.Playing)
            {
                return;
            }

            Vector3 source = enemy.transform.position;
            string side = Side(source);
            if (ambushAlertText != null)
            {
                // Two arrivals in the same moment share one line.
                ambushAlertText.text = _alertRemaining > AlertSeconds - 0.1f
                    ? (ambushAlertText.text.Contains(side) ? ambushAlertText.text : ambushAlertText.text + " + " + side)
                    : "AMBUSH!  " + side;
                _alertRemaining = AlertSeconds;
            }

            if (threatMarkers != null && threatMarkers.Length > 0)
            {
                int index = _nextMarker++ % Mathf.Min(threatMarkers.Length, _markerSource.Length);
                _markerSource[index] = source;
                _markerRemaining[index] = AlertSeconds + 0.3f;
            }
        }

        // Signed angle from where the camera looks to the source, flattened.
        private float Bearing(Vector3 source)
        {
            Transform view = gameManager.Player.ViewCamera.transform;
            Vector3 to = source - view.position;
            Vector3 forward = view.forward;
            to.y = 0f;
            forward.y = 0f;
            return Vector3.SignedAngle(forward, to, Vector3.up);
        }

        private string Side(Vector3 source)
        {
            float bearing = Bearing(source);
            if (Mathf.Abs(bearing) < 45f)
            {
                return "AHEAD";
            }

            if (Mathf.Abs(bearing) > 135f)
            {
                return "BEHIND";
            }

            return bearing > 0f ? "RIGHT" : "LEFT";
        }

        private void UpdateThreats(float dt, bool playing)
        {
            _alertRemaining = playing ? Mathf.Max(0f, _alertRemaining - dt) : 0f;
            if (ambushAlertText != null)
            {
                ambushAlertText.alpha = Mathf.Clamp01(_alertRemaining * 3f);
                if (_alertRemaining <= 0f && ambushAlertText.text.Length > 0)
                {
                    ambushAlertText.text = string.Empty;
                }
            }

            _readoutRemaining = playing ? Mathf.Max(0f, _readoutRemaining - dt) : 0f;
            if (reactionText != null)
            {
                reactionText.alpha = Mathf.Clamp01(_readoutRemaining * 3f);
                if (_readoutRemaining <= 0f && reactionText.text.Length > 0)
                {
                    reactionText.text = string.Empty;
                }
            }

            if (threatMarkers == null)
            {
                return;
            }

            for (int i = 0; i < threatMarkers.Length && i < _markerRemaining.Length; i++)
            {
                _markerRemaining[i] = playing ? Mathf.Max(0f, _markerRemaining[i] - dt) : 0f;
                threatMarkers[i].alpha = Mathf.Clamp01(_markerRemaining[i] * 2f) * 0.85f;
                if (_markerRemaining[i] <= 0f)
                {
                    continue;
                }

                float bearing = Bearing(_markerSource[i]);
                var rect = (RectTransform)threatMarkers[i].transform;
                float radians = bearing * Mathf.Deg2Rad;
                rect.anchoredPosition = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * MarkerRadius;
                rect.localEulerAngles = new Vector3(0f, 0f, -bearing);
            }
        }

        private void UpdateIdleScreen()
        {
            RefreshLeaderboardIfDue(Time.unscaledDeltaTime, true);
        }

        private void RefreshLeaderboardIfDue(float deltaTime, bool attract)
        {
            _leaderboardRefreshRemaining -= deltaTime;
            if (_leaderboardRefreshRemaining > 0f)
            {
                return;
            }

            _leaderboardRefreshRemaining = 1f;
            if (attract && idleLeaderboardText != null)
            {
                idleLeaderboardText.text = BuildLeaderboardText(3);
            }
            else if (!attract && endLeaderboardText != null)
            {
                endLeaderboardText.text = BuildLeaderboardText(LeaderboardManager.MaximumEntries);
            }
        }

        private string BuildLeaderboardText(int count)
        {
            _leaderboardBuilder.Length = 0;
            var entries = gameManager.GetTopEntries();
            int visibleCount = Mathf.Min(count, entries.Count);
            if (visibleCount == 0)
            {
                return "NO RUNS YET";
            }

            for (int i = 0; i < visibleCount; i++)
            {
                LeaderboardEntry entry = entries[i];
                _leaderboardBuilder.Append((i + 1).ToString("00", CultureInfo.InvariantCulture))
                    .Append("  ").Append(entry.playerTag)
                    .Append("  ").Append(entry.score.ToString("N0", CultureInfo.InvariantCulture))
                    .Append("  ").Append(entry.avgReactionMs > 0d
                        ? entry.avgReactionMs.ToString("F0", CultureInfo.InvariantCulture) + "ms"
                        : "--")
                    .Append("  ").Append(entry.roomsCleared.ToString(CultureInfo.InvariantCulture)).Append(" rooms");
                if (i + 1 < visibleCount)
                {
                    _leaderboardBuilder.AppendLine();
                }
            }

            return _leaderboardBuilder.ToString();
        }

        private void HandleReplayClicked()
        {
            if (gameManager != null)
            {
                gameManager.Replay();
            }
        }

        private void HandleSaveClicked()
        {
            if (gameManager == null)
            {
                return;
            }

            string playerTag = initialsInputField == null ? "C9F" : initialsInputField.text;
            bool saved = gameManager.SaveCurrentRun(playerTag);
            if (saveStatusText != null)
            {
                saveStatusText.text = saved ? "RUN SAVED OFFLINE" :
                    (gameManager.HasSavedRun ? "RUN ALREADY SAVED" : "SAVE FAILED — TRY AGAIN");
            }

            if (saved)
            {
                _leaderboardRefreshRemaining = 0f;
                RefreshLeaderboardIfDue(0f, false);
            }
        }

        private void HandleTimeFeedback(float seconds)
        {
            if (timeFeedbackText == null)
            {
                return;
            }

            string sign = seconds > 0f ? "+" : string.Empty;
            timeFeedbackText.text = sign + seconds.ToString("F1", CultureInfo.InvariantCulture) + "s";
            timeFeedbackText.color = seconds >= 0f ? positiveTimeColor : negativeTimeColor;
            timeFeedbackText.gameObject.SetActive(true);
            _feedbackRemaining = 0.9f;
        }

        private void HandlePulseFired()
        {
            _crosshairPulseRemaining = 0.12f;
        }

        private void UpdateFeedback(float deltaTime)
        {
            if (timeFeedbackText == null || _feedbackRemaining <= 0f)
            {
                return;
            }

            _feedbackRemaining = Mathf.Max(0f, _feedbackRemaining - deltaTime);
            Color color = timeFeedbackText.color;
            color.a = _feedbackRemaining / 0.9f;
            timeFeedbackText.color = color;
            if (_feedbackRemaining <= 0f)
            {
                timeFeedbackText.gameObject.SetActive(false);
            }
        }

        private void UpdateCrosshair(float deltaTime)
        {
            if (crosshairText == null)
            {
                return;
            }

            _crosshairPulseRemaining = Mathf.Max(0f, _crosshairPulseRemaining - deltaTime);
            bool pulsed = _crosshairPulseRemaining > 0f;
            if (_crosshairPulsed != pulsed)
            {
                crosshairText.text = pulsed ? "*" : "+";
                _crosshairPulsed = pulsed;
            }
        }

        private void UpdatePanelVisibility(GameState state)
        {
            SetPanelVisible(idlePanel, state == GameState.Idle);
            SetPanelVisible(playingPanel, state == GameState.Playing);
            SetPanelVisible(endScreenPanel, state == GameState.EndScreen && _resultsShown);
            SetPanelVisible(knockoutPanel, state == GameState.EndScreen && !_resultsShown &&
                                           gameManager.CurrentRun.KnockedOut);
        }

        private static void SetPanelVisible(CanvasGroup panel, bool visible)
        {
            if (panel == null)
            {
                return;
            }

            panel.alpha = visible ? 1f : 0f;
            panel.interactable = visible;
            panel.blocksRaycasts = visible;
        }

        private void HandleKill(long points, int chain, string victim)
        {
            ShowPopup(victim + " DOWN  +" + points.ToString("N0", CultureInfo.InvariantCulture) +
                      (chain > 1 ? "  x" + chain.ToString(CultureInfo.InvariantCulture) : string.Empty));
            PushFeed(victim + "  +" + points.ToString("N0", CultureInfo.InvariantCulture));
            if (ComboStep(chain) > 0)
            {
                _comboPulse = 1f;
            }
        }

        // 0 is a plain combo, 3 the highest there is.
        private int ComboStep(int chain)
        {
            return !comboEscalation || chain < comboWarm ? 0 : chain < comboHot ? 1 : chain < comboBlazing ? 2 : 3;
        }

        // The text settles at the size of its step; the edge lights up with each kill and fades.
        private void UpdateCombo(float dt)
        {
            bool playing = gameManager.CurrentRun.State == GameState.Playing;
            if (!playing)
            {
                _comboStep = 0;
                _comboPulse = 0f;
            }

            if (comboText != null)
            {
                float size = 1f + comboTextGrowth * _comboStep / ComboSteps;
                _comboScale = playing ? Mathf.MoveTowards(_comboScale, size, dt * 1.5f) : 1f;
                comboText.rectTransform.localScale = new Vector3(_comboScale, _comboScale, 1f);
            }

            if (comboPulse != null)
            {
                _comboPulse = Mathf.Max(0f, _comboPulse - dt / comboPulseSeconds);
                // Steps aside while the same edge says that the player is hurt.
                float hurt = damageOverlay == null ? 0f : damageOverlay.color.a;
                Color color = PulseColor;
                color.a = comboPulseStrength * _comboStep / ComboSteps * _comboPulse * (1f - Mathf.Clamp01(hurt * 5f));
                comboPulse.color = color;
            }
        }

        private void HandleBonus(long points, string label)
        {
            PushFeed(points > 0L ? label + "  +" + points.ToString("N0", CultureInfo.InvariantCulture) : label);
        }

        private void HandleTargetHit(Actor actor, bool head, bool lethal)
        {
            ShowHit(actor, head, lethal, head ? "HEADSHOT" : (lethal ? "KILL" : string.Empty));
        }

        private void HandleKickLanded(Actor actor, bool lethal)
        {
            ShowHit(actor, false, lethal, lethal ? "KILL" : "BOOT");
        }

        // Body hit, head shot and kill each look different.
        private void ShowHit(Actor actor, bool head, bool lethal, string label)
        {
            _hitMarkerRemaining = lethal ? 0.4f : (head ? 0.24f : 0.14f);
            _markerScale = lethal ? 1.6f : (head ? 1.3f : 1f);
            // A red mark is lost while the screen is red, so there a kill is white.
            bool red = damageOverlay != null && damageOverlay.color.a > 0.05f;
            Color color = lethal && !red ? HostileAim : (head && !lethal ? HeadColor : Color.white);
            if (hitMarkerText != null)
            {
                hitMarkerText.color = color;
            }

            if (hitLabelText != null)
            {
                hitLabelText.text = label;
                hitLabelText.color = color;
                _hitLabelRemaining = label.Length > 0 ? 0.55f : 0f;
            }

            _target = actor;
            _targetRemaining = TargetHoldSeconds;
        }

        private void UpdateTarget(float dt, bool playing)
        {
            Actor aimed = playing && gameManager.Weapon != null ? gameManager.Weapon.Aimed : null;
            if (aimed != null && aimed.Faction == Faction.Hostile)
            {
                _target = aimed;
                _targetRemaining = TargetHoldSeconds;
            }
            else
            {
                _targetRemaining = Mathf.Max(0f, _targetRemaining - dt);
            }

            if (crosshairText != null)
            {
                crosshairText.color = aimed == null
                    ? NeutralAim
                    : (aimed.Faction == Faction.Civilian ? FriendlyAim : HostileAim);
            }

            if (targetPanel == null)
            {
                return;
            }

            bool visible = playing && _target != null && _target.isActiveAndEnabled && _targetRemaining > 0f;
            targetPanel.alpha = visible ? 1f : 0f;
            if (!visible)
            {
                return;
            }

            float health = Mathf.Clamp01(_target.Health / _target.MaxHealth);
            if (targetFill != null)
            {
                targetFill.localScale = new Vector3(health, 1f, 1f);
            }

            if (targetNameText != null)
            {
                string name = _target.DisplayName;
                if (!string.Equals(targetNameText.text, name))
                {
                    targetNameText.text = name;
                }
            }
        }

        private void HandleDamaged(float amount, Vector3 from)
        {
            // Only the rim of the screen turns red, so it can be strong without hiding the fight.
            _damageFlash = Mathf.Min(0.6f, _damageFlash + amount * 0.02f);
        }

        private void ShowPopup(string text)
        {
            if (killPopupText != null)
            {
                killPopupText.text = text;
                _popupRemaining = 0.9f;
            }
        }

        private void PushFeed(string line)
        {
            for (int i = _feed.Length - 1; i > 0; i--)
            {
                _feed[i] = _feed[i - 1];
                _feedTime[i] = _feedTime[i - 1];
            }

            _feed[0] = line;
            _feedTime[0] = 3f;
            _feedDirty = true;
        }

        private void UpdateEffects(float dt)
        {
            if (killPopupText != null)
            {
                _popupRemaining = Mathf.Max(0f, _popupRemaining - dt);
                float age = 0.9f - _popupRemaining;
                killPopupText.alpha = Mathf.Clamp01(_popupRemaining * 2.5f);
                killPopupText.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, 0.18f - age) * 3f);
            }

            if (hitMarkerText != null)
            {
                _hitMarkerRemaining = Mathf.Max(0f, _hitMarkerRemaining - dt);
                hitMarkerText.alpha = _hitMarkerRemaining > 0f ? 1f : 0f;
                _markerScale = Mathf.MoveTowards(_markerScale, 1f, dt * 2.5f);
                hitMarkerText.rectTransform.localScale = Vector3.one * _markerScale;
            }

            if (hitLabelText != null)
            {
                _hitLabelRemaining = Mathf.Max(0f, _hitLabelRemaining - dt);
                hitLabelText.alpha = Mathf.Clamp01(_hitLabelRemaining * 4f);
            }

            if (damageOverlay != null)
            {
                _damageFlash = Mathf.Max(0f, _damageFlash - dt);
                // Stays up through a knockout, until the results cover it.
                float low = gameManager.CurrentRun.State == GameState.Idle || _resultsShown
                    ? 0f
                    : Mathf.Clamp01((0.45f - gameManager.Health.Normalized) * 2f) * 0.6f;
                Color color = damageOverlay.color;
                color.a = Mathf.Max(_damageFlash, low);
                damageOverlay.color = color;
            }

            UpdateCombo(dt);
            for (int i = 0; i < _feedTime.Length; i++)
            {
                if (_feed[i] != null && (_feedTime[i] -= dt) <= 0f)
                {
                    _feed[i] = null;
                    _feedDirty = true;
                }
            }

            if (_feedDirty && killFeedText != null)
            {
                _leaderboardBuilder.Length = 0;
                for (int i = 0; i < _feed.Length; i++)
                {
                    if (_feed[i] != null)
                    {
                        _leaderboardBuilder.AppendLine(_feed[i]);
                    }
                }

                killFeedText.text = _leaderboardBuilder.ToString();
                _feedDirty = false;
            }
        }

        private void UpdatePrompt(RunState run)
        {
            if (breachPromptText == null || gameManager.Rooms == null)
            {
                return;
            }

            string prompt = string.Empty;
            if (run.State == GameState.Playing && gameManager.Rooms.DoorChoiceAvailable)
            {
                prompt = "[Q]  FAST ENTRY  x2          [E]  SAFE ENTRY  x1";
            }
            else if (run.State == GameState.Playing && gameManager.Rooms.IsExitReady)
            {
                prompt = "ROOM CLEAR - FIND THE NEXT DOOR";
            }
            else if (run.State == GameState.Playing && !gameManager.Rooms.IsDoorOpening)
            {
                // Lesser controls are taught at the moment they are useful, one at a time.
                if (gameManager.Melee.Held != null)
                {
                    prompt = "[G]  THROW IT";
                }
                else if (gameManager.Weapon.Ammo <= LowAmmo && !gameManager.Weapon.IsReloading)
                {
                    prompt = "[R] / [T]  RELOAD";
                }
                else if (!_hasThrown && CanGrab())
                {
                    prompt = "[G]  PICK UP";
                }
            }

            if (!string.Equals(breachPromptText.text, prompt))
            {
                breachPromptText.text = prompt;
            }
        }

        // A physics query, so only five times a second.
        private bool CanGrab()
        {
            _grabCheck -= Time.unscaledDeltaTime;
            if (_grabCheck <= 0f)
            {
                _grabCheck = 0.2f;
                _canGrab = gameManager.Melee.CanGrab;
            }

            return _canGrab;
        }

        private void ResetDisplayCaches()
        {
            _lastKills = -1;
            _lastAmmo = -1;
            _lastHealth = -1;
            _lastTimerTenth = -1;
            _lastDisplayedScore = -1L;
            _lastDisplayedCombo = -1;
            _lastDisplayedHostiles = -1;
            _lastDisplayedMultiplier = -1f;
            _lastAutoResetSecond = -1;
            _endStatsRendered = false;
            _saveButtonWasInteractable = null;
        }

        private void ClearTransientFeedback()
        {
            _hasThrown = false;
            _canGrab = false;
            _feedbackRemaining = 0f;
            _crosshairPulseRemaining = 0f;
            _crosshairPulsed = false;
            _popupRemaining = 0f;
            _hitMarkerRemaining = 0f;
            _hitLabelRemaining = 0f;
            _targetRemaining = 0f;
            _target = null;
            _damageFlash = 0f;
            _alertRemaining = 0f;
            _readoutRemaining = 0f;
            _nextMarker = 0;
            _markerRemaining[0] = 0f;
            _markerRemaining[1] = 0f;
            if (targetPanel != null)
            {
                targetPanel.alpha = 0f;
            }
            for (int i = 0; i < _feed.Length; i++)
            {
                _feed[i] = null;
            }

            _feedDirty = true;
            if (timeFeedbackText != null)
            {
                timeFeedbackText.text = string.Empty;
                timeFeedbackText.gameObject.SetActive(false);
            }

            if (crosshairText != null)
            {
                crosshairText.text = "+";
            }
        }
    }
}