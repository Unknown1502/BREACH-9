using System.Globalization;
using System.Text;
using Breach.Core;
using Breach.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Breach.Booth
{
    // Shows the run to the crowd: a full broadcast on a second display, or, with one display,
    // a small inset clear of the crosshair. F4 previews the full broadcast for the operator.
    [DisallowMultipleComponent]
    public sealed class SpectatorDisplayController : MonoBehaviour
    {
        private const float RefreshSeconds = 0.1f;

        [SerializeField] private bool showOnSecondaryDisplay = true;
        [SerializeField] private GameManager game;
        [SerializeField] private BoothBroadcastState broadcast;
        [SerializeField] private SpectatorMapController map;
        [SerializeField] private Canvas broadcastCanvas;
        [SerializeField] private Camera secondCamera;
        [SerializeField] private RectTransform broadcastMapSlot;
        [SerializeField] private Canvas compactCanvas;
        [SerializeField] private RectTransform compactPanel;
        [SerializeField] private RectTransform compactMapSlot;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text tagText;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text statsText;
        [SerializeField] private TMP_Text roomText;
        [SerializeField] private TMP_Text objectiveText;
        [SerializeField] private TMP_Text alertText;
        [SerializeField] private TMP_Text feedText;
        [SerializeField] private TMP_Text leaderboardText;
        [SerializeField] private TMP_Text bestReactionText;
        [SerializeField] private TMP_Text compactText;
        [SerializeField] private CrowdContractManager contracts;
        [SerializeField] private GameObject offersPanel;
        [SerializeField] private TMP_Text offersHeadline;
        [SerializeField] private TMP_Text[] offerCards;
        [SerializeField] private TMP_Text contractText;
        [SerializeField] private BoothHypeSystem hype;
        [SerializeField] private RectTransform hypeFill;
        [SerializeField] private RectTransform compactHypeFill;
        [SerializeField] private TMP_Text hypeText;
        [SerializeField] private TMP_Text bannerText;
        [SerializeField] private GameObject attractPanel;
        [SerializeField] private TMP_Text attractText;
        [SerializeField] private GameObject reportPanel;
        [SerializeField] private TMP_Text reportText;
        [SerializeField] private GameObject legend;
        [SerializeField] private HouseHeatController heat;
        [SerializeField] private TMP_Text heatText;
        [SerializeField] private RectTransform heatFill;
        // The meter, the map's walls and the masthead rule: the whole screen shows the stage.
        [SerializeField] private Image[] stageTints;
        [SerializeField] private Image headlineBack;
        [SerializeField] private TMP_Text headlineText;
        [SerializeField] private TMP_Text countdownText;
        [SerializeField] private TMP_Text recordText;

        private readonly StringBuilder _builder = new StringBuilder(512);
        private bool _second;
        private bool _preview;
        // The preview was up on the title, and goes back up there when the visitor is done.
        private bool _previewOnTitle;
        private float _refreshRemaining;
        private int _feedVersion = -1;
        private GameState _state;
        private bool _stateShown;
        private int _headlineVersion = -1;
        private float _headlineAge;
        private int _countdown;
        private float _countdownAge;
        private LeaderboardEntry _record;

        public bool BroadcastVisible { get { return broadcastCanvas.enabled; } }
        public bool CompactVisible { get { return compactCanvas.enabled; } }
        public Canvas BroadcastCanvas { get { return broadcastCanvas; } }
        public RectTransform CompactPanel { get { return compactPanel; } }
        public string StatusText { get { return statusText.text; } }
        public string ScoreText { get { return scoreText.text; } }
        public string RoomText { get { return roomText.text; } }
        public string ObjectiveText { get { return objectiveText.text; } }
        public string AlertText { get { return alertText.text; } }
        public string BannerText { get { return bannerText.text; } }
        public string StatsText { get { return statsText.text; } }
        public string HeadlineText { get { return headlineBack.enabled ? headlineText.text : string.Empty; } }
        public string HeatText { get { return heatText.text; } }
        public string CountdownText { get { return countdownText.text; } }
        public string RecordText { get { return recordText.text; } }
        public string ReportText { get { return reportPanel.activeSelf ? reportText.text : string.Empty; } }
        public string AttractText { get { return attractPanel.activeSelf ? attractText.text : string.Empty; } }
        public string OffersText
        {
            get
            {
                _builder.Length = 0;
                _builder.Append(offersHeadline.text);
                for (int i = 0; i < offerCards.Length; i++)
                {
                    _builder.Append('\n').Append(offerCards[i].text);
                }

                return _builder.ToString();
            }
        }

        private void Awake()
        {
            if (game == null)
            {
                game = FindObjectOfType<GameManager>();
            }

            RaidReport.WarmUp();
            ApplyDisplays(Display.displays.Length);
        }

        private void OnEnable()
        {
            game.OnLeaderboardChanged += HandleLeaderboardChanged;
            game.OnRunEnded += HandleLeaderboardChanged;
            game.OnFinalSecond += HandleFinalSecond;
            heat.OnChanged += DrawHeat;
        }

        private void OnDisable()
        {
            if (game != null)
            {
                game.OnLeaderboardChanged -= HandleLeaderboardChanged;
                game.OnRunEnded -= HandleLeaderboardChanged;
                game.OnFinalSecond -= HandleFinalSecond;
            }

            if (heat != null)
            {
                heat.OnChanged -= DrawHeat;
            }
        }

        private void Start()
        {
            HandleLeaderboardChanged();
            DrawHeat();
        }

        private void HandleLeaderboardChanged()
        {
            RefreshLeaderboard();
            ComposeCards();
        }

        private void HandleFinalSecond(int second)
        {
            _countdown = second;
            _countdownAge = 0f;
            Set(countdownText, second.ToString(CultureInfo.InvariantCulture));
        }

        private void DrawHeat()
        {
            Color tint = BoothHud.StageColor(heat.Stage);
            Set(heatText, "<size=52%><color=#FFC24D>HOUSE HEAT  " +
                          Mathf.RoundToInt(heat.Value).ToString(CultureInfo.InvariantCulture) + "%</color></size>\n" +
                          RaidReport.StageName(heat.Stage));
            heatText.color = tint;
            heatFill.localScale = new Vector3(heat.Value / HouseHeatController.Maximum, 1f, 1f);
            for (int i = 0; i < stageTints.Length; i++)
            {
                stageTints[i].color = tint;
            }
        }

        // Every frame while the crowd's screen is up: the parts that move.
        private void Animate(float dt)
        {
            if (_headlineVersion != broadcast.HeadlineVersion)
            {
                _headlineVersion = broadcast.HeadlineVersion;
                _headlineAge = 0f;
                bool any = broadcast.Headline.Length > 0;
                headlineBack.enabled = any;
                Set(headlineText, any ? broadcast.Headline + "\n<size=46%>" + broadcast.Subline + "</size>" : string.Empty);
                headlineBack.color = broadcast.HeadlineIsMajor ? new Color(0.78f, 0.05f, 0.08f) : new Color(1f, 0.76f, 0.3f);
                headlineText.color = broadcast.HeadlineIsMajor ? Color.white : new Color(0.1f, 0.02f, 0.03f);
            }

            if (headlineBack.enabled)
            {
                _headlineAge += dt;
                // Slams in, then holds still to be read.
                headlineBack.rectTransform.localScale = Vector3.one * (1f + 0.35f * Mathf.Clamp01(1f - _headlineAge / 0.16f));
            }

            if (_countdown > 0)
            {
                _countdownAge += dt;
                if (game.CurrentRun.State != GameState.Playing || game.CurrentRun.TimeRemaining > GameManager.FinalSeconds)
                {
                    _countdown = 0;
                    Set(countdownText, string.Empty);
                }
                else
                {
                    countdownText.rectTransform.localScale = Vector3.one * (1f + 0.3f * Mathf.Clamp01(1f - _countdownAge / 0.25f));
                }
            }
        }

        // The attract and report cards only change with the run state and the leaderboard.
        private void ComposeCards()
        {
            GameState state = game.CurrentRun.State;
            attractPanel.SetActive(state == GameState.Idle);
            reportPanel.SetActive(state == GameState.EndScreen);
            legend.SetActive(state == GameState.Playing);
            if (state == GameState.EndScreen)
            {
                reportText.text = RaidReport.Card(game, contracts, hype, heat);
            }
            else if (state == GameState.Idle)
            {
                attractText.text = "<size=165%><color=#FFD84A>STEAL\nTHE HOUSE.\nSURVIVE\n60 SECONDS.</color></size>\n\n" +
                                   "<color=#FF9BC4>HOUSE CHAMPION</color>\n<size=150%>" +
                                   RaidReport.Champion(game.GetTopEntries()) + "</size>\n\n" +
                                   RaidReport.Today(game.GetTopEntries()).Replace(":  ", "\n") +
                                   "\n\n<size=130%><color=#FF5299>STEP UP.\nPRESS  Q</color></size>";
            }
        }

        // Lays out for the number of displays the machine has.
        public void ApplyDisplays(int count)
        {
            _second = showOnSecondaryDisplay && count > 1;
            _preview = false;
            _previewOnTitle = false;
            if (_second && Display.displays.Length > 1)
            {
                Display.displays[1].Activate();
            }

            Layout();
        }

        // With one screen, the crowd's view may cover the title but never a visitor's game.
        private void HandOver(GameState next)
        {
            if (next == GameState.Playing && _preview)
            {
                _preview = false;
                _previewOnTitle = true;
            }
            else if (next == GameState.Idle && _previewOnTitle)
            {
                _preview = true;
                _previewOnTitle = false;
            }
        }

        private void Layout()
        {
            bool full = _second || _preview;
            broadcastCanvas.enabled = full;
            broadcastCanvas.targetDisplay = _second ? 1 : 0;
            // A display with no camera is never cleared.
            secondCamera.enabled = _second;
            compactCanvas.enabled = !full && game.CurrentRun != null && game.CurrentRun.State == GameState.Playing;

            // The one map moves to whichever view is showing.
            RectTransform slot = full ? broadcastMapSlot : compactMapSlot;
            var rect = (RectTransform)map.transform;
            if (rect.parent != slot)
            {
                rect.SetParent(slot, false);
                rect.anchoredPosition = Vector2.zero;
            }

            rect.localScale = Vector3.one * (slot.sizeDelta.x / map.Size);
            _refreshRemaining = 0f;
            _feedVersion = -1;
        }

        private void Update()
        {
            if (!_second && BreachInput.Current.GetKeyDown(KeyCode.F4))
            {
                _preview = !_preview;
                Layout();
                RefreshLeaderboard();
            }

            GameState state = game.CurrentRun.State;
            if (!_stateShown || state != _state)
            {
                HandOver(state);
                _state = state;
                _stateShown = true;
                Layout();
                HandleLeaderboardChanged();
            }

            if (!broadcastCanvas.enabled && !compactCanvas.enabled)
            {
                return;
            }

            Animate(Time.unscaledDeltaTime);
            if (hype.IsShowtime)
            {
                float beat = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7f));
                bannerText.rectTransform.localScale = Vector3.one * (1f + beat * 0.12f);
                bannerText.color = Color.Lerp(new Color(1f, 0.82f, 0.25f), new Color(1f, 0.32f, 0.6f), beat);
            }

            _refreshRemaining -= Time.unscaledDeltaTime;
            if (_refreshRemaining <= 0f)
            {
                _refreshRemaining = RefreshSeconds;
                Refresh();
            }
        }

        // TextMeshPro only rebuilds a mesh when the string actually changes.
        private static void Set(TMP_Text label, string value)
        {
            if (!string.Equals(label.text, value))
            {
                label.text = value;
            }
        }

        private void Refresh()
        {
            CultureInfo invariant = CultureInfo.InvariantCulture;
            RunState run = game.CurrentRun;
            bool playing = run.State == GameState.Playing;
            RoomTemplate room = game.Rooms.CurrentRoom;
            string time = playing ? Mathf.CeilToInt(run.TimeRemaining).ToString(invariant) : "--";

            bool ended = run.State == GameState.EndScreen;
            Set(statusText, playing ? "● LIVE BREACH IN PROGRESS"
                : !ended ? "NEXT CHALLENGER READY"
                : run.KnockedOut ? "KNOCKED OUT" : "RAID COMPLETE");
            Set(timerText, time);
            Set(tagText, broadcast.PlayerTag);
            Set(scoreText, run.TotalScore.ToString("N0", invariant));
            Set(statsText, "KILLS  " + run.Kills.ToString(invariant) +
                           "\nSTREAK  x" + Mathf.Max(0, run.Chain).ToString(invariant) +
                           "\nTHREATS  " + game.RemainingHostiles.ToString(invariant) +
                           "\nREACTION  " + (broadcast.LastReactionMs >= 0d
                               ? broadcast.LastReactionMs.ToString("F0", invariant) + " MS"
                               : "--"));
            Set(recordText, !playing ? string.Empty
                : _record == null ? "SET THE FIRST RECORD"
                : run.TotalScore > _record.score ? "NEW HOUSE RECORD!"
                : "TO BEAT  " + _record.playerTag + "  " + _record.score.ToString("N0", invariant));
            Set(roomText, room != null ? "CAM " + (game.Rooms.RoomsEntered + (game.Rooms.IsDoorOpening ? 1 : 0))
                .ToString("00", invariant) + "  —  " + room.ScreenName : "CAM 00  —  LOBBY");
            Set(objectiveText, !playing ? "AWAITING BREACH"
                : game.Rooms.IsExitReady ? "OBJECTIVE: BREACH THE NEXT DOOR"
                : "OBJECTIVE: CLEAR THE ROOM");
            Set(alertText, broadcast.AmbushWarning);

            long best = game.BestReactionTodayMs;
            Set(bestReactionText, best >= 0L
                ? "BEST REACTION TODAY: " + best.ToString(invariant) + " MS"
                : "BEST REACTION TODAY: -- MS");
            string contract = playing ? contracts.Status : ended ? RaidReport.ContractLine(contracts, run) : string.Empty;
            Set(contractText, contract.Length == 0 ? "NO CONTRACT" : ended ? contract : "CONTRACT\n" + contract);
            // The inset repeats nothing the player's own HUD already says.
            Set(compactText, broadcast.AmbushWarning.Length > 0 ? broadcast.AmbushWarning
                : "HOUSE CAM" + (room != null ? "\n" + room.ScreenName : string.Empty));

            var meter = new Vector3(Mathf.Clamp01(hype.Value / BoothHypeSystem.Threshold), 1f, 1f);
            hypeFill.localScale = meter;
            compactHypeFill.localScale = meter;
            Set(hypeText, hype.IsShowtime ? "HOUSE HYPE  —  SHOWTIME!" : "HOUSE HYPE  " +
                Mathf.RoundToInt(hype.Value).ToString(invariant) + "%");
            Set(bannerText, playing && hype.IsShowtime ? "HOUSE GOES WILD" : string.Empty);

            bool offering = contracts.Enabled && run.State == GameState.Idle;
            if (offersPanel.activeSelf != offering)
            {
                offersPanel.SetActive(offering);
            }

            if (offering)
            {
                Set(offersHeadline, contracts.Headline);
                for (int i = 0; i < offerCards.Length; i++)
                {
                    Set(offerCards[i], contracts.Card(i));
                }
            }

            if (_feedVersion != broadcast.Version)
            {
                _feedVersion = broadcast.Version;
                _builder.Length = 0;
                for (int i = 0; i < broadcast.Feed.Count; i++)
                {
                    FeedEntry entry = broadcast.Feed[i];
                    _builder.Append("<color=").Append(Tint(entry.Style)).Append('>').Append(entry.Text)
                        .Append("</color>\n");
                }

                feedText.text = _builder.ToString();
            }
        }

        private static string Tint(FeedStyle style)
        {
            switch (style)
            {
                case FeedStyle.Headshot: return "#FFD84A";
                case FeedStyle.Environmental: return "#6CF0C2";
                case FeedStyle.Bonus: return "#FFC24D";
                case FeedStyle.Penalty: return "#FF6A5A";
                case FeedStyle.Alert: return "#FF8A2A";
                default: return "#FAEDCC";
            }
        }

        private void RefreshLeaderboard()
        {
            var entries = game.GetTopEntries();
            _record = entries.Count > 0 ? entries[0] : null;
            _builder.Length = 0;
            if (entries.Count == 0)
            {
                _builder.Append("NO RUNS YET\nSET THE FIRST RECORD");
            }

            for (int i = 0; i < Mathf.Min(3, entries.Count); i++)
            {
                _builder.Append(i + 1).Append(".  ").Append(entries[i].playerTag).Append("   ")
                    .Append(entries[i].score.ToString("N0", CultureInfo.InvariantCulture)).Append('\n');
            }

            leaderboardText.text = _builder.ToString();
        }
    }
}
