using Breach.Core;
using Breach.Gameplay;
using TMPro;
using UnityEngine;

namespace Breach.Booth
{
    // The player's own view of the booth: the contract offers before a run, its progress during one,
    // and the showtime banner.
    [DisallowMultipleComponent]
    public sealed class BoothHud : MonoBehaviour, IFeelTuned
    {
        [SerializeField] private GameManager game;
        [SerializeField] private CrowdContractManager contracts;
        [SerializeField] private GameObject offers;
        [SerializeField] private TMP_Text headline;
        [SerializeField] private TMP_Text[] cards;
        [SerializeField] private TMP_Text status;
        [SerializeField] private GameObject statusBack;
        [SerializeField] private BoothHypeSystem hype;
        [SerializeField] private TMP_Text banner;
        [SerializeField] private TMP_Text today;
        [SerializeField] private TMP_Text rank;
        [SerializeField] private TMP_Text summary;
        [SerializeField] private TMP_Text challenge;
        [SerializeField] private BoothBroadcastState broadcast;
        [SerializeField] private HouseHeatController heat;
        [SerializeField] private TMP_Text heatText;
        [SerializeField] private RectTransform heatFill;
        [SerializeField] private UnityEngine.UI.Image heatBar;
        [SerializeField] private GameObject heatRoot;
        [SerializeField] private TMP_Text champion;
        [SerializeField] private TMP_Text verdict;
        [SerializeField] private TMP_Text previous;
        [SerializeField] private TMP_Text nextContract;
        [SerializeField] private TMP_Text contractHint;
        [SerializeField, Min(0f)] private float contractHintSeconds = 5f;

        private float _refreshRemaining;
        private GameState _state;
        private bool _ended;
        private bool _composed;
        private float _hintRemaining;

        public string BannerText { get { return banner.text; } }
        public string ReportText { get { return rank.text + "\n" + summary.text; } }
        public string TodayText { get { return today.text; } }
        public string HeatText { get { return heatText.text; } }
        public string ChampionText { get { return champion.text; } }
        public string VerdictText { get { return verdict.text; } }
        public string PreviousText { get { return previous.text; } }
        public string ChallengeText { get { return challenge.text; } }

        public void ApplyFeel(GameFeelSettings settings)
        {
            contractHintSeconds = settings.contractHintSeconds;
        }

        private void OnEnable()
        {
            game.OnLeaderboardChanged += Recompose;
            game.OnRunEnded += Recompose;
            heat.OnChanged += DrawHeat;
            DrawHeat();
        }

        private void OnDisable()
        {
            if (game != null)
            {
                game.OnLeaderboardChanged -= Recompose;
                game.OnRunEnded -= Recompose;
            }

            if (heat != null)
            {
                heat.OnChanged -= DrawHeat;
            }
        }

        private void DrawHeat()
        {
            Color tint = StageColor(heat.Stage);
            Set(heatText, "HEAT  " + RaidReport.StageName(heat.Stage));
            heatText.color = tint;
            heatBar.color = tint;
            heatFill.localScale = new Vector3(heat.Value / HouseHeatController.Maximum, 1f, 1f);
        }

        // Shared with the crowd's screen, so both read the same at a glance.
        public static Color StageColor(HeatStage stage)
        {
            switch (stage)
            {
                case HeatStage.Alert: return new Color(1f, 0.76f, 0.2f);
                case HeatStage.Lockdown: return new Color(1f, 0.42f, 0.12f);
                case HeatStage.LastCall: return new Color(1f, 0.16f, 0.14f);
                default: return new Color(0.45f, 1f, 0.82f);
            }
        }

        private void Recompose()
        {
            _composed = false;
        }

        // Title and results text: built once per state, not every frame.
        private void Compose(GameState state)
        {
            // A knockout has its moment first; the report comes up with the results.
            bool ended = game.ResultsReady;
            if (_state != state)
            {
                // A replay skips the title, and the contracts are chosen there.
                _hintRemaining = _state == GameState.EndScreen && state == GameState.Playing && contracts.Enabled
                    ? contractHintSeconds : 0f;
            }

            _state = state;
            _ended = ended;
            _composed = true;
            _refreshRemaining = 0f;
            Set(today, state == GameState.Idle ? RaidReport.Today(game.GetTopEntries()) : string.Empty);
            Set(rank, ended ? "RANK: " + RaidReport.Rank(game.CurrentRun.TotalScore) + "     " +
                              RaidReport.Standing(game.GetTopEntries(), game.CurrentRun.TotalScore) : string.Empty);
            Set(summary, ended ? RaidReport.ContractLine(contracts, game.CurrentRun) + "     " +
                                 RaidReport.HeatLine(heat) + "     " + RaidReport.HypeLine(hype)
                : string.Empty);
            long score = game.CurrentRun.TotalScore;
            heatRoot.SetActive(state == GameState.Playing);
            Set(champion, state == GameState.Idle ? "HOUSE CHAMPION\n<size=150%><color=#FFF0CC>" +
                                                    RaidReport.Champion(game.GetTopEntries()) + "</color></size>" : string.Empty);
            Set(verdict, ended ? RaidReport.Verdict(game.GetTopEntries(), score) : string.Empty);
            verdict.color = ended && RaidReport.IsChampion(game.GetTopEntries(), score)
                ? new Color(1f, 0.85f, 0.29f) : new Color(1f, 0.32f, 0.6f);
            Set(previous, ended ? RaidReport.Previous(game.ChampionBefore) : string.Empty);
            Set(challenge, ended ? "<size=135%><color=#FFD84A>" + RaidReport.Target(game.GetTopEntries(), score) +
                                   "</color></size>\n" + RaidReport.Challenge : string.Empty);
            ContractKind next = ended ? contracts.Upcoming : ContractKind.None;
            Set(nextContract, next != ContractKind.None
                ? "NEXT: <color=#FFD84A>" + contracts.Title(next) + "</color>  —  TO CHOOSE, WAIT FOR THE TITLE" : string.Empty);
        }

        private void Update()
        {
            if (!_composed || game.CurrentRun.State != _state || game.ResultsReady != _ended)
            {
                Compose(game.CurrentRun.State);
            }

            if (banner.text.Length > 0)
            {
                banner.rectTransform.localScale = Vector3.one * (1f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f)) * 0.08f);
            }

            _hintRemaining -= Time.unscaledDeltaTime;
            _refreshRemaining -= Time.unscaledDeltaTime;
            if (_refreshRemaining > 0f)
            {
                return;
            }

            _refreshRemaining = 0.1f;
            GameState state = game.CurrentRun.State;
            bool offering = contracts.Enabled && state == GameState.Idle;
            if (offers.activeSelf != offering)
            {
                offers.SetActive(offering);
            }

            if (offering)
            {
                Set(headline, contracts.Headline);
                for (int i = 0; i < cards.Length; i++)
                {
                    Set(cards[i], contracts.Card(i));
                }
            }

            // Only over a fight: on the results it would lie across the rank.
            Set(banner, state != GameState.Playing ? string.Empty
                : hype.IsShowtime ? "SHOWTIME!  THE HOUSE GOES WILD"
                : broadcast.HeadlineIsMajor ? broadcast.Headline : string.Empty);
            Set(status, state == GameState.Playing ? contracts.Status : string.Empty);
            Set(contractHint, _hintRemaining > 0f ? "HOLD [R] TO CHOOSE THE CONTRACT" : string.Empty);
            bool backed = status.text.Length > 0;
            if (statusBack.activeSelf != backed)
            {
                statusBack.SetActive(backed);
            }
        }

        private static void Set(TMP_Text label, string value)
        {
            if (!string.Equals(label.text, value))
            {
                label.text = value;
            }
        }
    }
}
