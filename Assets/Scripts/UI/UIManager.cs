using System.Globalization;
using System.Text;
using Breach.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Breach.UI
{
    [DisallowMultipleComponent]
    public sealed class UIManager : MonoBehaviour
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

        private readonly StringBuilder _leaderboardBuilder = new StringBuilder(512);
        private GameState _displayedState;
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
                idlePromptText.text = "PRESS Q (FAST 2x) OR E (SAFE 1x) TO START";
            }

            if (crosshairText != null)
            {
                crosshairText.text = "+";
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
            }

            if (saveButton != null)
            {
                saveButton.onClick.AddListener(HandleSaveClicked);
            }
        }

        private void OnDisable()
        {
            if (gameManager != null)
            {
                gameManager.OnTimeFeedback -= HandleTimeFeedback;
                gameManager.OnPulseFired -= HandlePulseFired;
            }

            if (saveButton != null)
            {
                saveButton.onClick.RemoveListener(HandleSaveClicked);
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
                _displayedState = run.State;
                UpdatePanelVisibility(_displayedState);
                ResetDisplayCaches();
                _leaderboardRefreshRemaining = 0f;

                if (_displayedState == GameState.Idle)
                {
                    ClearTransientFeedback();
                }

                if (_displayedState == GameState.EndScreen)
                {
                    if (initialsInputField != null && string.IsNullOrWhiteSpace(initialsInputField.text))
                    {
                        initialsInputField.text = "C9F";
                    }

                    if (saveStatusText != null)
                    {
                        saveStatusText.text = string.Empty;
                    }
                }
            }

            if (run.State == GameState.Playing)
            {
                UpdatePlayingHud(run);
            }
            else if (run.State == GameState.EndScreen)
            {
                UpdateEndScreen(run);
            }
            else
            {
                UpdateIdleScreen();
            }

            UpdateFeedback(Time.unscaledDeltaTime);
            UpdateCrosshair(Time.unscaledDeltaTime);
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
                comboText.text = "COMBO  x" + run.Combo.ToString(CultureInfo.InvariantCulture);
                _lastDisplayedCombo = run.Combo;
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
        }

        private void UpdateEndScreen(RunState run)
        {
            if (!_endStatsRendered)
            {
                if (finalScoreText != null)
                {
                    finalScoreText.text = "FINAL SCORE  " + run.TotalScore.ToString("N0", CultureInfo.InvariantCulture);
                }

                if (averageReactionText != null)
                {
                    averageReactionText.text = "AVG REACTION  " + run.AverageReactionMs.ToString("F0", CultureInfo.InvariantCulture) + " ms";
                }

                if (accuracyText != null)
                {
                    accuracyText.text = "ACCURACY  " + run.AccuracyPercent.ToString("F1", CultureInfo.InvariantCulture) + "%";
                }

                if (roomsClearedText != null)
                {
                    roomsClearedText.text = "ROOMS CLEARED  " + run.RoomsCleared.ToString(CultureInfo.InvariantCulture);
                }

                _endStatsRendered = true;
            }

            int resetSecond = Mathf.CeilToInt(run.EndScreenSecondsRemaining);
            if (autoResetText != null && resetSecond != _lastAutoResetSecond)
            {
                autoResetText.text = "Auto-reset in " + resetSecond.ToString(CultureInfo.InvariantCulture) + "s...";
                _lastAutoResetSecond = resetSecond;
            }

            bool saveButtonInteractable = !gameManager.HasSavedRun;
            if (saveButton != null && _saveButtonWasInteractable != saveButtonInteractable)
            {
                saveButton.interactable = saveButtonInteractable;
                _saveButtonWasInteractable = saveButtonInteractable;
            }

            RefreshLeaderboardIfDue(Time.unscaledDeltaTime, false);
        }

        private void UpdateIdleScreen()
        {
            RefreshLeaderboardIfDue(Time.unscaledDeltaTime, true);
        }

        private void RefreshLeaderboardIfDue(float deltaTime, bool showTopFive)
        {
            _leaderboardRefreshRemaining -= deltaTime;
            if (_leaderboardRefreshRemaining > 0f)
            {
                return;
            }

            _leaderboardRefreshRemaining = 1f;
            if (showTopFive && idleLeaderboardText != null)
            {
                idleLeaderboardText.text = BuildLeaderboardText(5);
            }
            else if (!showTopFive && endLeaderboardText != null)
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
                    .Append("  ").Append(entry.avgReactionMs.ToString("F0", CultureInfo.InvariantCulture)).Append("ms")
                    .Append("  ").Append(entry.roomsCleared.ToString(CultureInfo.InvariantCulture)).Append(" rooms");
                if (i + 1 < visibleCount)
                {
                    _leaderboardBuilder.AppendLine();
                }
            }

            return _leaderboardBuilder.ToString();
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
            SetPanelVisible(endScreenPanel, state == GameState.EndScreen);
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

        private void ResetDisplayCaches()
        {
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
            _feedbackRemaining = 0f;
            _crosshairPulseRemaining = 0f;
            _crosshairPulsed = false;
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