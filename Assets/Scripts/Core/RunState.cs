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

        private double _reactionTimeTotalMs;
        private int _reactionCount;
        private int _successfulHits;
        private bool _roomClearPending;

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
                    TotalScore += CalculateScore(250L, Combo, EntryMultiplier);
                    Combo++;
                    BestCombo = Math.Max(BestCombo, Combo);
                    HostileHits++;
                    if (reactionMs >= 0L)
                    {
                        _reactionTimeTotalMs += reactionMs;
                        _reactionCount++;
                    }
                    AddTime(2f);
                    return true;
                case TargetType.FriendlyUnit:
                    Combo = 1;
                    FriendlyFireCount++;
                    AddTime(-3f);
                    return true;
                case TargetType.HoloDecoy:
                    Combo = 1;
                    DecoyCount++;
                    AddTime(-1f);
                    return true;
                case TargetType.DataCore:
                    return true;
                default:
                    return false;
            }
        }

        public bool RegisterRoomCleared()
        {
            if (State != GameState.Playing || !_roomClearPending)
            {
                return false;
            }

            _roomClearPending = false;
            TotalScore += CalculateScore(500L, 1, EntryMultiplier);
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
        }

        private void AddTime(float seconds)
        {
            TimeRemaining = Math.Max(0f, TimeRemaining + seconds);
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