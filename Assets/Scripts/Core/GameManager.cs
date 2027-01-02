using System;
using System.Collections.Generic;
using System.IO;
using Breach.Analytics;
using Breach.Enemies;
using Breach.Gameplay;
using Breach.Feedback;
using Breach.Player;
using Breach.VFX;
using UnityEngine;

namespace Breach.Core
{
    [DisallowMultipleComponent]
    public sealed class GameManager : MonoBehaviour, IFeelTuned
    {
        [SerializeField] private DualDoorBreach breachController;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private RoomManager roomManager;
        [SerializeField] private PlayerWeapon weapon;
        [SerializeField] private PlayerMelee melee;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private AmbushDirector ambushDirector;
        [SerializeField] private ReactionBonusSettings reactionBonus = new ReactionBonusSettings();
        // A knockout has the screen to itself for this long before the results come up.
        [SerializeField, Min(0f)] private float knockoutBeatSeconds = 1.1f;
        [SerializeField, Range(0f, 0.1f)] private float knockoutHitStopSeconds = 0.1f;
        // Keys still being hammered as a run ends must not skip its results.
        [SerializeField, Min(0f)] private float replayGuardSeconds = 0.6f;

        public const int FinalSeconds = 10;

        // Tests point this at a temporary folder so they never touch the booth leaderboard.
        public static string DataDirectoryOverride;

        private readonly RunState _runState = new RunState();
        private readonly PlayerCombatAnalytics _analytics = new PlayerCombatAnalytics();
        private LeaderboardManager _leaderboardManager;
        private DailyReactionTracker _dailyReactionTracker;
        private DateTime _dailyReactionDate;
        private long _bestReactionTodayMs;
        // Kept in memory during a fight: writing to disk can stall the game for a fifth of a second.
        private long _unsavedReactionMs = -1L;
        private DateTime _unsavedReactionAt;
        private bool _runSaved;
        private bool _hasAppliedState;
        // Responses measured in the current room, so a later kill can quote its own.
        private readonly Dictionary<int, double> _answered = new Dictionary<int, double>(32);
        private GameState _lastAppliedState;
        private int _finalSecond;
        private EntryType _openingEntry;
        private float _resultsAt;

        public event Action<float> OnTimeFeedback;
        public event Action OnPulseFired;
        public event Action<TargetType, bool, long, Vector3, int> OnAcceptedTargetImpact;
        public event Action OnRoomObjectiveCompleted;
        public event Action OnLeaderboardChanged;
        // points, chain length, victim name
        public event Action<long, int, string> OnKillConfirmed;
        public event Action<KillReport> OnKillReport;
        public event Action<long, string> OnBonus;
        // measured response in milliseconds, bonus points paid
        public event Action<double, long> OnReaction;
        // The clock has reached a new whole second of the last ten.
        public event Action<int> OnFinalSecond;
        public event Action OnRunEnded;

        public PlayerCombatAnalytics Analytics => _analytics;
        public AmbushDirector Ambushes => ambushDirector;
        public ReactionBonusSettings ReactionBonus => reactionBonus;

        // Unscaled and monotonic, so slow motion and hit-stop cannot change a measurement.
        private static double Now => Time.realtimeSinceStartupAsDouble;

        public RunState CurrentRun => _runState;
        public int RemainingHostiles => roomManager == null ? 0 : roomManager.RemainingHostiles;
        public RoomManager Rooms => roomManager;
        public PlayerController Player => playerController;
        public PlayerWeapon Weapon => weapon;
        public PlayerMelee Melee => melee;
        public PlayerHealth Health => playerHealth;
        public DualDoorBreach Breach => breachController;
        public bool HasSavedRun => _runSaved;
        // The results are on screen: at once when the clock runs out, after a beat when knocked out.
        public bool ResultsReady => _runState.State == GameState.EndScreen && _lastAppliedState == GameState.EndScreen &&
                                    Time.unscaledTime >= _resultsAt;
        // R or Space would start the next run. Not while somebody is typing their initials.
        public bool CanReplay => ResultsReady && Time.unscaledTime >= _resultsAt + replayGuardSeconds &&
                                 !breachController.ResetKeySuppressed;
        // Who held the house record when this run ended. Null if nobody did.
        public LeaderboardEntry ChampionBefore { get; private set; }
        public long BestReactionTodayMs => _bestReactionTodayMs;

        public void ApplyFeel(GameFeelSettings settings)
        {
            _runState.ComboWindowSeconds = settings.comboWindowSeconds;
            knockoutBeatSeconds = settings.knockoutBeatSeconds;
            knockoutHitStopSeconds = settings.knockoutHitStopSeconds;
            replayGuardSeconds = settings.replayGuardSeconds;
        }

        private void Awake()
        {
            if (breachController == null)
            {
                breachController = GetComponent<DualDoorBreach>();
            }

            if (playerController == null)
            {
                playerController = GetComponent<PlayerController>();
            }

            if (roomManager == null)
            {
                roomManager = FindObjectOfType<RoomManager>();
            }

            if (ambushDirector == null)
            {
                ambushDirector = GetComponent<AmbushDirector>();
            }

            string dataDirectory = string.IsNullOrEmpty(DataDirectoryOverride)
                ? Application.persistentDataPath
                : DataDirectoryOverride;
            _leaderboardManager = new LeaderboardManager(Path.Combine(dataDirectory, "leaderboard.json"));
            _dailyReactionTracker = new DailyReactionTracker(Path.Combine(dataDirectory, "daily-reaction.json"));
            _dailyReactionDate = DateTime.Now.Date;
            _bestReactionTodayMs = _dailyReactionTracker.GetBestReactionMs(_dailyReactionDate);

            if (breachController == null || playerController == null || roomManager == null ||
                weapon == null || melee == null || playerHealth == null || ambushDirector == null)
            {
                Debug.LogError("GameManager requires the breach, player, weapon, melee, health, room and ambush references.", this);
            }
        }

        private void OnEnable()
        {
            if (breachController != null)
            {
                breachController.OnBreachStarted += HandleBreachStarted;
                breachController.OnBreachComplete += HandleBreachComplete;
                breachController.OnBreachReset += HandleBreachReset;
            }

            weapon.OnPulseFired += HandlePulseFired;
            weapon.OnShotHit += HandleShotHit;
            playerHealth.OnDamaged += HandlePlayerDamaged;
            playerHealth.OnKnockedOut += HandleKnockedOut;
            roomManager.OnEnemyKilled += HandleEnemyKilled;
            roomManager.OnCivilianHit += HandleCivilianHit;
            roomManager.OnDecoyHit += HandleDecoyHit;
            roomManager.OnLootSecured += HandleLootSecured;
            roomManager.OnRoomCleared += HandleRoomCleared;
            roomManager.OnEnemyDamaged += HandleEnemyDamaged;
            roomManager.OnEnemyThreat += HandleEnemyThreat;
            roomManager.OnEnemyAttackLanded += HandleAttackLanded;
            ambushDirector.OnArrival += HandleArrival;
            ambushDirector.OnAmbush += HandleAmbush;

            ApplyControlState(true);
        }

        private void OnDisable()
        {
            if (breachController != null)
            {
                breachController.OnBreachStarted -= HandleBreachStarted;
                breachController.OnBreachComplete -= HandleBreachComplete;
                breachController.OnBreachReset -= HandleBreachReset;
            }

            weapon.OnPulseFired -= HandlePulseFired;
            weapon.OnShotHit -= HandleShotHit;
            playerHealth.OnDamaged -= HandlePlayerDamaged;
            playerHealth.OnKnockedOut -= HandleKnockedOut;
            roomManager.OnEnemyKilled -= HandleEnemyKilled;
            roomManager.OnCivilianHit -= HandleCivilianHit;
            roomManager.OnDecoyHit -= HandleDecoyHit;
            roomManager.OnLootSecured -= HandleLootSecured;
            roomManager.OnRoomCleared -= HandleRoomCleared;
            roomManager.OnEnemyDamaged -= HandleEnemyDamaged;
            roomManager.OnEnemyThreat -= HandleEnemyThreat;
            roomManager.OnEnemyAttackLanded -= HandleAttackLanded;
            ambushDirector.OnArrival -= HandleArrival;
            ambushDirector.OnAmbush -= HandleAmbush;

            SaveBestReaction();
            _runState.Reset();
            _analytics.Reset();
            _runSaved = false;
        }

        private void Update()
        {
            RefreshDailyReactionDate();
            _analytics.Tracker.Update(Now);
            GameState previousState = _runState.State;
            // The countdown waits for the results to be on screen.
            bool hold = _runState.State == GameState.EndScreen && !ResultsReady;
            _runState.Tick(Time.unscaledDeltaTime, hold || BreachInput.Current.AnyInput);

            int second = _runState.State == GameState.Playing ? Mathf.CeilToInt(_runState.TimeRemaining) : 0;
            if (second != _finalSecond)
            {
                _finalSecond = second;
                if (second > 0 && second <= FinalSeconds)
                {
                    OnFinalSecond?.Invoke(second);
                }
            }

            if (previousState == GameState.EndScreen && _runState.State == GameState.Idle && breachController != null)
            {
                breachController.ResetBreach();
            }

            // A knockout ends the run from an event, so compare with what was last applied.
            if (_runState.State != _lastAppliedState)
            {
                ApplyControlState(true);
            }

            // Not before: a slow disk would freeze a knockout half-way down.
            if (ResultsReady)
            {
                SaveBestReaction();
            }
        }

        // After every Update, so the same press is not also the first jump or reload of the new run.
        private void LateUpdate()
        {
            if (BreachInput.Current.GetKeyDown(KeyCode.R) || BreachInput.Current.GetKeyDown(KeyCode.Space))
            {
                Replay();
            }
        }

        // From the results straight into the next run, through the first door, opened the same way.
        public bool Replay()
        {
            if (!CanReplay)
            {
                return false;
            }

            breachController.ResetBreach();
            return breachController.TryBreach(_openingEntry);
        }

        public List<LeaderboardEntry> GetTopEntries()
        {
            return _leaderboardManager == null
                ? new List<LeaderboardEntry>()
                : _leaderboardManager.GetTopEntries();
        }

        public bool SaveCurrentRun(string playerTag)
        {
            if (_runState.State != GameState.EndScreen || _runSaved || _leaderboardManager == null)
            {
                return false;
            }

            CombatSummary summary = _analytics.Summarize();
            _runSaved = _leaderboardManager.SaveRun(
                playerTag,
                _runState.TotalScore,
                // 0 means "too few responses to average", and is shown as dashes.
                summary.HasAverage ? summary.AverageMs : 0d,
                _runState.RoomsCleared);
            if (_runSaved)
            {
                OnLeaderboardChanged?.Invoke();
            }

            return _runSaved;
        }

        public bool AwardContractBonus(long points, string label)
        {
            if (!_runState.RegisterContractBonus(points))
            {
                return false;
            }

            OnBonus?.Invoke(points, label);
            return true;
        }

        private void HandleBreachStarted(EntryType entryType)
        {
            if (_runState.State == GameState.Idle)
            {
                if (!_runState.StartRun())
                {
                    return;
                }

                _analytics.Reset();
                _openingEntry = entryType;
            }

            if (_runState.State != GameState.Playing)
            {
                return;
            }

            _runSaved = false;
            _answered.Clear();
            // Pooled enemies come back in the next room as new attackers.
            _analytics.Tracker.CloseAll(Now);
            _runState.SetEntryMultiplier(breachController.CurrentScoreMultiplier);
            // The opening door of the first breach is free time.
            if (roomManager.RoomsEntered == 0)
            {
                _runState.HoldTimer();
                playerHealth.ResetHealth();
                weapon.ResetWeapon();
            }

            playerHealth.Invulnerable = true;
            ApplyControlState(true);
        }

        private void HandleBreachComplete(EntryType entryType)
        {
            playerHealth.Invulnerable = false;
            _runState.ReleaseTimer();
            if (_runState.State == GameState.Playing && breachController != null)
            {
                _runState.SetEntryMultiplier(breachController.CurrentScoreMultiplier);
            }
        }

        private void HandleBreachReset()
        {
            playerHealth.ResetHealth();
            playerHealth.Invulnerable = false;
            weapon.ResetWeapon();
            if (VFXPool.Instance != null)
            {
                VFXPool.Instance.Clear();
            }

            if (_runState.State != GameState.Idle)
            {
                _runState.Reset();
            }

            SaveBestReaction();
            _analytics.Reset();
            _runSaved = false;
            _answered.Clear();
            ApplyControlState(true);
        }

        private void HandleEnemyKilled(Actor actor, DamageInfo info, long reactionMs)
        {
            if (_runState.State == GameState.Playing)
            {
                _analytics.Tracker.Eliminated(actor.GetInstanceID(), Now);
            }

            if (!_runState.RegisterKill(info.Headshot, reactionMs))
            {
                return;
            }

            string victim = actor.name;
            EnemyAI enemy = actor.GetComponent<EnemyAI>();
            if (enemy != null)
            {
                victim = enemy.Kind.ToString().ToUpperInvariant();
            }

            if (info.Headshot)
            {
                victim += "  HEADSHOT";
            }
            else if (info.Source == DamageSource.Kick)
            {
                victim += "  BOOT";
            }
            else if (info.Source != DamageSource.Bullet)
            {
                victim += "  SMASHED";
            }

            OnTimeFeedback?.Invoke(2f);
            OnKillConfirmed?.Invoke(_runState.LastAward, _runState.Chain, victim);
            double response;
            var report = new KillReport
            {
                Victim = actor,
                Archetype = enemy != null ? enemy.Kind.ToString().ToUpperInvariant() : actor.name,
                Source = info.Source,
                Headshot = info.Headshot,
                Points = _runState.LastAward,
                Chain = _runState.Chain,
                ReactionMs = _answered.TryGetValue(actor.GetInstanceID(), out response) ? response : -1d
            };
            OnKillReport?.Invoke(report);
            OnAcceptedTargetImpact?.Invoke(TargetType.HostileDrone, true, reactionMs, info.Point, _runState.Combo);
        }

        private void HandleCivilianHit(Actor actor, DamageInfo info)
        {
            if (!_runState.RecordTargetResolved(TargetType.FriendlyUnit, false, 0L))
            {
                return;
            }

            OnTimeFeedback?.Invoke(-3f);
            OnBonus?.Invoke(0L, "CIVILIAN HIT - CHAIN BROKEN");
            OnAcceptedTargetImpact?.Invoke(TargetType.FriendlyUnit, false, 0L, info.Point, _runState.Combo);
        }

        private void HandleDecoyHit(Actor actor, DamageInfo info)
        {
            if (!_runState.RecordTargetResolved(TargetType.HoloDecoy, false, 0L))
            {
                return;
            }

            OnTimeFeedback?.Invoke(-1f);
            OnBonus?.Invoke(0L, "HOLOGRAM - CHAIN BROKEN");
            OnAcceptedTargetImpact?.Invoke(TargetType.HoloDecoy, false, 0L, info.Point, _runState.Combo);
        }

        private void HandleLootSecured(Vector3 position)
        {
            if (!_runState.RegisterLoot())
            {
                return;
            }

            OnBonus?.Invoke(_runState.LastAward, "VAULT CASH");
            OnAcceptedTargetImpact?.Invoke(TargetType.DataCore, true, 0L, position, _runState.Combo);
        }

        private void HandleRoomCleared()
        {
            if (!_runState.RegisterRoomCleared())
            {
                return;
            }

            OnTimeFeedback?.Invoke(3f);
            OnBonus?.Invoke(_runState.LastAward, "ROOM CLEARED");
            OnRoomObjectiveCompleted?.Invoke();
        }

        private void HandlePlayerDamaged(float amount, Vector3 from)
        {
            Sfx.Play(AudioCue.Hurt);
            if (_runState.State == GameState.Playing)
            {
                _analytics.DamageTaken(amount, ambushDirector.IsActive);
            }
        }

        private void HandleEnemyThreat(EnemyAI enemy)
        {
            Cue(enemy, false);
        }

        private void HandleArrival(AmbushPattern pattern, EnemyAI enemy)
        {
            Cue(enemy, true);
        }

        private void HandleAmbush(AmbushPattern pattern)
        {
            if (_runState.State == GameState.Playing)
            {
                _analytics.AmbushStarted();
            }
        }

        private void Cue(EnemyAI enemy, bool ambush)
        {
            if (_runState.State != GameState.Playing || roomManager.CurrentRoom == null)
            {
                return;
            }

            _analytics.Tracker.Cue(enemy.Actor.GetInstanceID(), roomManager.CurrentRoom.DisplayName,
                enemy.Kind.ToString(), ambush, Now);
        }

        // The player's own hits and kicks answer a threat; bodies colliding do not.
        private void HandleEnemyDamaged(Actor actor, DamageInfo info)
        {
            if (_runState.State != GameState.Playing || info.Source == DamageSource.Collision)
            {
                return;
            }

            ThreatRecord answered = _analytics.Tracker.Hit(actor.GetInstanceID(), info.Source == DamageSource.Bullet, Now);
            if (answered == null)
            {
                return;
            }

            _answered[actor.GetInstanceID()] = answered.ReactionMs;
            long points = reactionBonus.PointsFor(answered.ReactionMs);
            _runState.RegisterReactionBonus(points);
            DateTime localNow = DateTime.Now;
            _dailyReactionDate = localNow.Date;
            long reactionMs = (long)answered.ReactionMs;
            if (_bestReactionTodayMs < 0L || reactionMs < _bestReactionTodayMs)
            {
                _bestReactionTodayMs = reactionMs;
                _unsavedReactionMs = reactionMs;
                _unsavedReactionAt = localNow;
            }

            OnReaction?.Invoke(answered.ReactionMs, points);
        }

        private void HandleAttackLanded(EnemyAI enemy)
        {
            _analytics.Tracker.AttackerHurtPlayer(enemy.Actor.GetInstanceID(), Now);
        }

        private void HandleKnockedOut()
        {
            if (_runState.State != GameState.Playing)
            {
                return;
            }

            if (ambushDirector.IsActive)
            {
                _analytics.AmbushLost();
            }

            _runState.EndRun(true);
            // The last blow stops the world for a moment, and then the player goes down.
            breachController.RequestHitStop(knockoutHitStopSeconds);
            playerController.Collapse();
            Sfx.Play(AudioCue.Knockout);
        }

        private void HandleShotHit(bool lethal)
        {
            _runState.RegisterHit();
        }

        private void HandlePulseFired()
        {
            if (_runState.State != GameState.Playing)
            {
                return;
            }

            _runState.RegisterShot();
            _analytics.Tracker.Shot(Now);
            OnPulseFired?.Invoke();
        }

        private void SaveBestReaction()
        {
            if (_unsavedReactionMs >= 0L && _dailyReactionTracker != null)
            {
                _dailyReactionTracker.RecordReaction(_unsavedReactionMs, _unsavedReactionAt);
                _unsavedReactionMs = -1L;
            }
        }

        private void RefreshDailyReactionDate()
        {
            DateTime localDate = DateTime.Now.Date;
            if (localDate == _dailyReactionDate)
            {
                return;
            }

            _dailyReactionDate = localDate;
            _bestReactionTodayMs = _dailyReactionTracker == null
                ? 0L
                : _dailyReactionTracker.GetBestReactionMs(localDate);
        }

        private void ApplyControlState(bool force)
        {
            GameState currentState = _runState.State;
            bool stateChanged = !_hasAppliedState || currentState != _lastAppliedState;

            if (breachController != null)
            {
                breachController.EntryInputEnabled = currentState != GameState.EndScreen;
                breachController.ResetKey = currentState == GameState.Playing ? ResetKeyMode.Hold
                    : currentState == GameState.EndScreen ? ResetKeyMode.Off : ResetKeyMode.Tap;
            }

            bool playing = currentState == GameState.Playing;
            if (stateChanged && currentState == GameState.EndScreen)
            {
                _resultsAt = Time.unscaledTime + (_runState.KnockedOut ? knockoutBeatSeconds : 0f);
                _analytics.Tracker.CloseAll(Now);
                List<LeaderboardEntry> board = GetTopEntries();
                ChampionBefore = board.Count > 0 ? board[0] : null;
            }

            playerController.ControlsEnabled = playing;
            playerController.LookEnabled = currentState != GameState.EndScreen;
            weapon.CanShoot = playing;
            melee.Enabled = playing;
            roomManager.CombatEnabled = playing;
            if (force || stateChanged)
            {
                playerController.SetCursorLocked(playing);
            }

            _lastAppliedState = currentState;
            _hasAppliedState = true;
            if (stateChanged && currentState == GameState.EndScreen)
            {
                OnRunEnded?.Invoke();
            }
        }
    }
}