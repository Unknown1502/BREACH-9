using System;
using Breach.Gameplay;

namespace Breach.Core
{
    public enum GameState
    {
        Idle,
        Playing,
        EndScreen
    }

    public sealed class RunState
    {
        public const float StartingTimeSeconds = 60f;
        public const float AutoResetSeconds = 15f;
        public const long KillBasePoints = 250L;
        public const long RoomClearBasePoints = 500L;
        public const long LootBasePoints = 300L;

        private double _reactionTimeTotalMs;
        private int _reactionCount;
        private int _successfulHits;
        private bool _roomClearPending;
        private bool _timerHeld;

        public GameState State { get; private set; }
        public float TimeRemaining { get; private set; }
        public long TotalScore { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int RoomsCleared { get; private set; }
        public int FriendlyFireCount { get; private set; }
        public int DecoyCount { get; private set; }
        public int ShotsFired { get; private set; }
        public int HostileHits { get; private set; }
        public float EntryMultiplier { get; private set; }
        public float EndScreenSecondsRemaining { get; private set; }
        public float ComboTimeRemaining { get; private set; }
        public long LastAward { get; private set; }
        public long ContractBonusPaid { get; private set; }
        // The run ended with a blow, not with the clock, and this much was still on it.
        public bool KnockedOut { get; private set; }
        public float SecondsLeft { get; private set; }

        // Booth tuning. These survive Reset() on purpose.
        public float ComboWindowSeconds { get; set; }
        public float MaximumTimeSeconds { get; set; }
        public long HeadshotBonus { get; set; }

        public int Kills
        {
            get { return HostileHits; }
        }

        // Combo is the multiplier the NEXT kill earns, so the chain achieved is one less.
        public int BestChain
        {
            get { return BestCombo - 1; }
        }

        public int Chain
        {
            get { return Combo - 1; }
        }

        public double AverageReactionMs
        {
            get { return _reactionCount == 0 ? 0d : _reactionTimeTotalMs / _reactionCount; }
        }

        public float AccuracyPercent
        {
            get { return ShotsFired == 0 ? 0f : _successfulHits * 100f / ShotsFired; }
        }

        public RunState()
        {
            ComboWindowSeconds = 4f;
            MaximumTimeSeconds = 90f;
            HeadshotBonus = 100L;
            Reset();
        }

        public bool StartRun()
        {
            if (State != GameState.Idle)
            {
                return false;
            }

            Reset();
            State = GameState.Playing;
            TimeRemaining = StartingTimeSeconds;
            return true;
        }

        public bool SetEntryMultiplier(float multiplier)
        {
            if (State != GameState.Playing || float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f)
            {
                return false;
            }

            EntryMultiplier = multiplier;
            _roomClearPending = true;
            return true;
        }

        public void RegisterShot()
        {
            if (State == GameState.Playing)
            {
                ShotsFired++;
            }
        }

        public bool RecordTargetResolved(TargetType targetType, bool isValidHit, long reactionMs)
        {
            if (State != GameState.Playing)
            {
                return false;
            }

            bool expectedValidHit = targetType == TargetType.HostileDrone || targetType == TargetType.DataCore;
            if (isValidHit != expectedValidHit)
            {
                return false;
            }

            if (isValidHit)
            {
                _successfulHits++;
            }

            switch (targetType)
            {
                case TargetType.HostileDrone:
                    ApplyKill(false, reactionMs);
                    return true;
                case TargetType.FriendlyUnit:
                    BreakCombo();
                    FriendlyFireCount++;
                    AddTime(-3f);
                    return true;
                case TargetType.HoloDecoy:
                    BreakCombo();
                    DecoyCount++;
                    AddTime(-1f);
                    return true;
                case TargetType.DataCore:
                    return true;
                default:
                    return false;
            }
        }

        // A confirmed death, by any means. Accuracy is tracked separately by RegisterHit.
        public bool RegisterKill(bool headshot, long reactionMs)
        {
            if (State != GameState.Playing)
            {
                return false;
            }

            ApplyKill(headshot, reactionMs);
            return true;
        }

        public void RegisterHit()
        {
            if (State == GameState.Playing && _successfulHits < ShotsFired)
            {
                _successfulHits++;
            }
        }

        public bool RegisterLoot()
        {
            if (State != GameState.Playing)
            {
                return false;
            }

            LastAward = CalculateScore(LootBasePoints, 1, EntryMultiplier);
            TotalScore += LastAward;
            return true;
        }

        // The crowd contract's bonus: flat, and paid at most once a run.
        public bool RegisterContractBonus(long points)
        {
            if (State != GameState.Playing || points <= 0L || ContractBonusPaid > 0L)
            {
                return false;
            }

            ContractBonusPaid = points;
            TotalScore += points;
            return true;
        }

        // Flat points beside the kill score: no combo, no multiplier.
        public bool RegisterReactionBonus(long points)
        {
            if (State != GameState.Playing || points <= 0L)
            {
                return false;
            }

            TotalScore += points;
            return true;
        }

        public void HoldTimer()
        {
            _timerHeld = true;
        }

        public void ReleaseTimer()
        {
            _timerHeld = false;
        }

        public void EndRun()
        {
            EndRun(false);
        }

        public void EndRun(bool knockedOut)
        {
            if (State == GameState.Playing)
            {
                KnockedOut = knockedOut;
                EnterEndScreen();
            }
        }

        private void ApplyKill(bool headshot, long reactionMs)
        {
            LastAward = CalculateScore(KillBasePoints, Combo, EntryMultiplier);
            if (headshot)
            {
                LastAward += CalculateScore(HeadshotBonus, 1, EntryMultiplier);
            }

            TotalScore += LastAward;
            Combo++;
            BestCombo = Math.Max(BestCombo, Combo);
            ComboTimeRemaining = ComboWindowSeconds;
            HostileHits++;
            if (reactionMs >= 0L)
            {
                _reactionTimeTotalMs += reactionMs;
                _reactionCount++;
            }

            AddTime(2f);
        }

        private void BreakCombo()
        {
            Combo = 1;
            ComboTimeRemaining = 0f;
        }

        public bool RegisterRoomCleared()
        {
            if (State != GameState.Playing || !_roomClearPending)
            {
                return false;
            }

            _roomClearPending = false;
            LastAward = CalculateScore(RoomClearBasePoints, 1, EntryMultiplier);
            TotalScore += LastAward;
            RoomsCleared++;
            AddTime(3f);
            return true;
        }

        public void Tick(float unscaledDeltaSeconds, bool anyInput)
        {
            if (float.IsNaN(unscaledDeltaSeconds) || float.IsInfinity(unscaledDeltaSeconds) || unscaledDeltaSeconds <= 0f)
            {
                return;
            }

            if (State == GameState.Playing)
            {
                if (_timerHeld)
                {
                    return;
                }

                if (ComboTimeRemaining > 0f)
                {
                    ComboTimeRemaining = Math.Max(0f, ComboTimeRemaining - unscaledDeltaSeconds);
                    if (ComboTimeRemaining <= 0f)
                    {
                        Combo = 1;
                    }
                }

                TimeRemaining = Math.Max(0f, TimeRemaining - unscaledDeltaSeconds);
                if (TimeRemaining <= 0f)
                {
                    EnterEndScreen();
                }

                return;
            }

            if (State != GameState.EndScreen)
            {
                return;
            }

            if (anyInput)
            {
                EndScreenSecondsRemaining = AutoResetSeconds;
                return;
            }

            EndScreenSecondsRemaining = Math.Max(0f, EndScreenSecondsRemaining - unscaledDeltaSeconds);
            if (EndScreenSecondsRemaining <= 0f)
            {
                Reset();
            }
        }

        public void Reset()
        {
            State = GameState.Idle;
            TimeRemaining = 0f;
            TotalScore = 0L;
            Combo = 1;
            BestCombo = 1;
            RoomsCleared = 0;
            FriendlyFireCount = 0;
            DecoyCount = 0;
            ShotsFired = 0;
            HostileHits = 0;
            EntryMultiplier = 1f;
            EndScreenSecondsRemaining = 0f;
            _reactionTimeTotalMs = 0d;
            _reactionCount = 0;
            _successfulHits = 0;
            _roomClearPending = false;
            _timerHeld = false;
            ComboTimeRemaining = 0f;
            LastAward = 0L;
            ContractBonusPaid = 0L;
            KnockedOut = false;
            SecondsLeft = 0f;
        }

        private void AddTime(float seconds)
        {
            TimeRemaining = Math.Min(MaximumTimeSeconds, Math.Max(0f, TimeRemaining + seconds));
            if (TimeRemaining <= 0f)
            {
                EnterEndScreen();
            }
        }

        private void EnterEndScreen()
        {
            if (State != GameState.Playing)
            {
                return;
            }

            SecondsLeft = TimeRemaining;
            TimeRemaining = 0f;
            EndScreenSecondsRemaining = AutoResetSeconds;
            State = GameState.EndScreen;
        }

        private static long CalculateScore(long basePoints, int combo, float multiplier)
        {
            double result = basePoints * (double)combo * multiplier;
            if (result >= long.MaxValue)
            {
                return long.MaxValue;
            }

            return (long)Math.Round(result, MidpointRounding.AwayFromZero);
        }
    }
}