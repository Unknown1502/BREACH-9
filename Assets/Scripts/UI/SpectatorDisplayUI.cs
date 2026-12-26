using System.Globalization;
using System.Text;
using Breach.Core;
using TMPro;
using UnityEngine;

namespace Breach.UI
{
    [DisallowMultipleComponent]
    public sealed class SpectatorDisplayUI : MonoBehaviour
    {
        [SerializeField] private bool showOnSecondaryDisplay = true;
        [SerializeField] private Canvas spectatorCanvas;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text leaderboardText;
        [SerializeField] private TMP_Text bestReactionText;
        [SerializeField, Min(0.1f)] private float refreshInterval = 0.5f;

        private float _refreshRemaining;
        private bool _displayAvailable;

        private void Awake()
        {
            if (spectatorCanvas == null)
            {
                spectatorCanvas = GetComponent<Canvas>();
            }

            if (gameManager == null)
            {
                gameManager = FindObjectOfType<GameManager>();
            }

            if (spectatorCanvas == null)
            {
                Debug.LogError("SpectatorDisplayUI requires a Canvas reference.", this);
                return;
            }

            spectatorCanvas.enabled = false;
            if (!showOnSecondaryDisplay || Display.displays.Length <= 1)
            {
                return;
            }

            Display.displays[1].Activate();
            spectatorCanvas.targetDisplay = 1;
            spectatorCanvas.enabled = true;
            _displayAvailable = true;
            RefreshDisplay();
        }

        private void OnEnable()
        {
            if (_displayAvailable && gameManager != null)
            {
                gameManager.OnLeaderboardChanged += HandleLeaderboardChanged;
            }
        }

        private void OnDisable()
        {
            if (gameManager != null)
            {
                gameManager.OnLeaderboardChanged -= HandleLeaderboardChanged;
            }
        }

        private void Update()
        {
            if (!_displayAvailable)
            {
                return;
            }

            _refreshRemaining -= Time.unscaledDeltaTime;
            if (_refreshRemaining > 0f)
            {
                return;
            }

            _refreshRemaining = Mathf.Max(0.1f, refreshInterval);
            RefreshStatus();
        }

        private void RefreshDisplay()
        {
            RefreshStatus();
            RefreshLeaderboard();
        }

        private void RefreshStatus()
        {
            if (gameManager == null)
            {
                if (statusText != null)
                {
                    statusText.text = "NEXT CHALLENGER READY";
                }

                if (bestReactionText != null)
                {
                    bestReactionText.text = "BEST REACTION TODAY: -- ms";
                }

                return;
            }

            if (statusText != null)
            {
                statusText.text = gameManager.CurrentRun.State == GameState.Playing
                    ? "LIVE BREACH IN PROGRESS"
                    : "NEXT CHALLENGER READY";
            }

            if (bestReactionText != null)
            {
                long bestReaction = gameManager.BestReactionTodayMs;
                bestReactionText.text = bestReaction >= 0L
                    ? "BEST REACTION TODAY: " + bestReaction.ToString(CultureInfo.InvariantCulture) + " ms"
                    : "BEST REACTION TODAY: -- ms";
            }
        }

        private void RefreshLeaderboard()
        {
            if (leaderboardText == null)
            {
                return;
            }

            leaderboardText.text = gameManager == null
                ? "OFFLINE TOP 10\nNO RUNS SAVED"
                : BuildLeaderboardText();
        }

        private void HandleLeaderboardChanged()
        {
            if (_displayAvailable)
            {
                RefreshLeaderboard();
            }
        }

        private string BuildLeaderboardText()
        {
            var builder = new StringBuilder("OFFLINE TOP 10\n");
            var entries = gameManager.GetTopEntries();
            if (entries.Count == 0)
            {
                builder.Append("NO RUNS SAVED");
                return builder.ToString();
            }

            int visibleCount = Mathf.Min(LeaderboardManager.MaximumEntries, entries.Count);
            for (int i = 0; i < visibleCount; i++)
            {
                LeaderboardEntry entry = entries[i];
                builder.Append((i + 1).ToString("00", CultureInfo.InvariantCulture));
                builder.Append("  ");
                builder.Append(entry.playerTag);
                builder.Append("  ");
                builder.Append(entry.score.ToString("N0", CultureInfo.InvariantCulture));
                builder.AppendLine();
            }

            return builder.ToString();
        }
    }
}