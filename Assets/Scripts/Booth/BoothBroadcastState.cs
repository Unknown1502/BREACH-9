using System;
using System.Collections.Generic;
using System.Globalization;
using Breach.Core;
using Breach.Gameplay;
using UnityEngine;

namespace Breach.Booth
{
    public enum FeedStyle
    {
        Kill,
        Headshot,
        Environmental,
        Bonus,
        Penalty,
        Alert
    }

    public struct FeedEntry
    {
        public string Text;
        public FeedStyle Style;
    }

    // What the crowd is being told, kept apart from how it is drawn. Filled by game events only.
    [DisallowMultipleComponent]
    public sealed class BoothBroadcastState : MonoBehaviour
    {
        public const int FeedLines = 6;
        public const int ThreatSlots = 3;
        private const float WarningSeconds = 2.5f;
        private const float ThreatSeconds = 2f;
        private const float MajorSeconds = 1.7f;
        private const float MinorSeconds = 1.1f;
        private const int WaitingHeadlines = 3;

        [SerializeField] private GameManager game;
        [SerializeField] private HouseHeatController heat;

        private readonly List<FeedEntry> _feed = new List<FeedEntry>(FeedLines + 1);
        private readonly Vector3[] _threatPosition = new Vector3[ThreatSlots];
        private readonly float[] _threatRemaining = new float[ThreatSlots];
        private int _nextThreat;
        private float _warningRemaining;
        private bool _ambushOn;
        private int _challenger;
        private readonly Queue<KeyValuePair<string, string>> _waiting = new Queue<KeyValuePair<string, string>>(WaitingHeadlines);
        private float _headlineRemaining;

        public IReadOnlyList<FeedEntry> Feed { get { return _feed; } }
        // Bumped on every change, so views rebuild their text only when needed.
        public int Version { get; private set; }
        public string AmbushWarning { get; private set; }
        // The one big thing the crowd should know right now. Empty between moments.
        public string Headline { get; private set; }
        public string Subline { get; private set; }
        public bool HeadlineIsMajor { get; private set; }
        // Bumped for every new headline, so a view can animate it in.
        public int HeadlineVersion { get; private set; }
        public double LastReactionMs { get; private set; }
        public string PlayerTag
        {
            get { return "CHALLENGER " + Mathf.Max(1, _challenger).ToString("00", CultureInfo.InvariantCulture); }
        }

        private void Awake()
        {
            if (game == null)
            {
                game = FindObjectOfType<GameManager>();
            }

            Clear();
        }

        private void OnEnable()
        {
            game.OnKillReport += HandleKill;
            game.OnBonus += HandleBonus;
            game.OnReaction += HandleReaction;
            game.OnRunEnded += HandleRunEnded;
            game.Rooms.OnEnemyThreat += HandleThreat;
            heat.OnStageChanged += HandleHeatStage;
            heat.OnFinalCall += HandleFinalCall;
            game.Breach.OnBreachStarted += HandleBreachStarted;
            game.Breach.OnBreachReset += Clear;
            game.Ambushes.OnAmbush += HandleAmbush;
            game.Ambushes.OnArrival += HandleArrival;
        }

        private void OnDisable()
        {
            if (heat != null)
            {
                heat.OnStageChanged -= HandleHeatStage;
                heat.OnFinalCall -= HandleFinalCall;
            }

            if (game == null)
            {
                return;
            }

            game.OnKillReport -= HandleKill;
            game.OnBonus -= HandleBonus;
            game.OnReaction -= HandleReaction;
            game.OnRunEnded -= HandleRunEnded;
            if (game.Rooms != null)
            {
                game.Rooms.OnEnemyThreat -= HandleThreat;
            }

            if (game.Breach != null)
            {
                game.Breach.OnBreachStarted -= HandleBreachStarted;
                game.Breach.OnBreachReset -= Clear;
            }

            if (game.Ambushes != null)
            {
                game.Ambushes.OnAmbush -= HandleAmbush;
                game.Ambushes.OnArrival -= HandleArrival;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_warningRemaining > 0f && (_warningRemaining -= dt) <= 0f)
            {
                AmbushWarning = string.Empty;
                Version++;
            }

            if (_headlineRemaining > 0f && (_headlineRemaining -= dt) <= 0f)
            {
                if (_waiting.Count > 0)
                {
                    KeyValuePair<string, string> next = _waiting.Dequeue();
                    Show(next.Key, next.Value, true);
                }
                else
                {
                    Show(string.Empty, string.Empty, false);
                }
            }

            for (int i = 0; i < ThreatSlots; i++)
            {
                _threatRemaining[i] = Mathf.Max(0f, _threatRemaining[i] - dt);
            }

            if (_ambushOn && !game.Ambushes.IsActive)
            {
                _ambushOn = false;
                if (game.CurrentRun.State == GameState.Playing)
                {
                    Post(LastReactionMs >= 0d ? "AMBUSH SURVIVED — " + Milliseconds(LastReactionMs) : "AMBUSH SURVIVED",
                        FeedStyle.Alert);
                }
            }
        }

        // Where a recent ambusher appeared, while it is still news.
        public bool TryGetThreat(int slot, out Vector3 position)
        {
            position = _threatPosition[slot];
            return _threatRemaining[slot] > 0f;
        }

        // A major headline pushes a minor one aside, and waits its turn behind another major one.
        public void Announce(string headline, string subline, bool major)
        {
            if (_headlineRemaining > 0f && HeadlineIsMajor)
            {
                if (major && _waiting.Count < WaitingHeadlines)
                {
                    _waiting.Enqueue(new KeyValuePair<string, string>(headline, subline));
                }

                return;
            }

            Show(headline, subline, major);
        }

        // For news that is worthless a second later.
        private void Interrupt(string headline, string subline)
        {
            _waiting.Clear();
            Show(headline, subline, true);
        }

        private void Show(string headline, string subline, bool major)
        {
            Headline = headline;
            Subline = subline;
            HeadlineIsMajor = major;
            _headlineRemaining = headline.Length == 0 ? 0f : major ? MajorSeconds : MinorSeconds;
            HeadlineVersion++;
        }

        public void Post(string text, FeedStyle style)
        {
            _feed.Insert(0, new FeedEntry { Text = text, Style = style });
            if (_feed.Count > FeedLines)
            {
                _feed.RemoveAt(FeedLines);
            }

            Version++;
        }

        public void Clear()
        {
            _feed.Clear();
            AmbushWarning = string.Empty;
            LastReactionMs = -1d;
            _warningRemaining = 0f;
            _ambushOn = false;
            _waiting.Clear();
            Show(string.Empty, string.Empty, false);
            Array.Clear(_threatRemaining, 0, ThreatSlots);
            Version++;
        }

        private void HandleBreachStarted(EntryType entry)
        {
            // The first door of a run is a new challenger. A reset has already cleared the last one.
            if (game.Rooms.RoomsEntered == 0 && game.CurrentRun.State != GameState.EndScreen)
            {
                _challenger++;
            }
        }

        private void HandleKill(KillReport kill)
        {
            string lead = string.Empty;
            FeedStyle style = FeedStyle.Kill;
            if (kill.Headshot)
            {
                lead = "HEADSHOT — ";
                style = FeedStyle.Headshot;
            }
            else if (kill.Source == Enemies.DamageSource.Kick)
            {
                lead = "KICK FINISH — ";
            }
            else if (kill.Environmental)
            {
                lead = "ENVIRONMENTAL — ";
                style = FeedStyle.Environmental;
            }

            Post(lead + kill.Archetype + " ELIMINATED  +" + Number(kill.Points) +
                 (kill.ReactionMs >= 0d ? "  " + Milliseconds(kill.ReactionMs) : string.Empty), style);
            if (kill.Chain > 0 && kill.Chain % 5 == 0)
            {
                Announce(kill.Chain == 5 ? "FIVE KILL STREAK" : kill.Chain.ToString(CultureInfo.InvariantCulture) + " KILL STREAK",
                    kill.Archetype + "  +" + Number(kill.Points), true);
            }
            else if (kill.Headshot || kill.Environmental)
            {
                Announce(kill.Headshot ? "HEADSHOT" : "ENVIRONMENTAL ELIMINATION",
                    kill.Archetype + "  +" + Number(kill.Points), false);
            }
        }

        private void HandleHeatStage(HeatStage stage)
        {
            if (stage == HeatStage.Quiet)
            {
                return;
            }

            string headline = stage == HeatStage.Alert ? "SECURITY ALERT"
                : stage == HeatStage.Lockdown ? "CASINO LOCKDOWN"
                : "THE HOUSE IS COMING";
            Post(headline, FeedStyle.Alert);
            Announce(headline, stage == HeatStage.Alert ? "THE HOUSE HEARD THAT"
                : stage == HeatStage.Lockdown ? "THE HOUSE FIGHTS BACK"
                : "EVERY GUARD ON THE FLOOR", true);
        }

        private void HandleFinalCall()
        {
            Post("LAST CALL", FeedStyle.Alert);
            Interrupt("LAST CALL", "TEN SECONDS LEFT");
        }

        private void HandleRunEnded()
        {
            Interrupt(game.CurrentRun.KnockedOut ? "KNOCKED OUT" : "RAID COMPLETE",
                "FINAL SCORE  " + Number(game.CurrentRun.TotalScore));
        }

        private void HandleThreat(Enemies.EnemyAI enemy)
        {
            if (enemy.IsCharging && game.CurrentRun.State == GameState.Playing)
            {
                Announce("BRUISER CHARGING", "GET OUT OF THE WAY", false);
            }
        }

        private void HandleBonus(long points, string label)
        {
            if (points > 0L)
            {
                Post(label + "  +" + Number(points), FeedStyle.Bonus);
            }
            else
            {
                Post(label, FeedStyle.Penalty);
            }
        }

        private void HandleReaction(double reactionMs, long points)
        {
            LastReactionMs = reactionMs;
            Version++;
        }

        private void HandleAmbush(AmbushPattern pattern)
        {
            AmbushWarning = "AMBUSH — " + Describe(pattern);
            _warningRemaining = WarningSeconds;
            _ambushOn = true;
            Version++;
        }

        private void HandleArrival(AmbushPattern pattern, Enemies.EnemyAI enemy)
        {
            int slot = _nextThreat++ % ThreatSlots;
            _threatPosition[slot] = enemy.transform.position;
            _threatRemaining[slot] = ThreatSeconds;
        }

        private static string Describe(AmbushPattern pattern)
        {
            switch (pattern)
            {
                case AmbushPattern.Doorway: return "SIDE DOOR";
                case AmbushPattern.Flank: return "FLANK";
                case AmbushPattern.BruiserRush: return "BRUISER RUSH";
                case AmbushPattern.Crossfire: return "CROSSFIRE";
                default: return "REINFORCEMENTS";
            }
        }

        private static string Number(long value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static string Milliseconds(double value)
        {
            return value.ToString("F0", CultureInfo.InvariantCulture) + " MS";
        }
    }
}
