using System;
using System.Collections.Generic;
using System.IO;
using Breach.Gameplay;
using Breach.Feedback;
using Breach.Player;
using UnityEngine;

namespace Breach.Core
{
    [DisallowMultipleComponent]
    public sealed class GameManager : MonoBehaviour
    {
        [SerializeField] private DualDoorBreach breachController;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private RoomManager roomManager;

        private readonly RunState _runState = new RunState();
        private LeaderboardManager _leaderboardManager;
        private DailyReactionTracker _dailyReactionTracker;
        private DateTime _dailyReactionDate;
        private long _bestReactionTodayMs;
        private bool _lastTargetResolutionAccepted;
        private bool _runSaved;
        private bool _hasAppliedState;
        private GameState _lastAppliedState;

        public event Action<float> OnTimeFeedback;
        public event Action OnPulseFired;
        public event Action<TargetType, bool, long, Vector3, int> OnAcceptedTargetImpact;
        public event Action OnRoomObjectiveCompleted;
        public event Action OnLeaderboardChanged;

        public RunState CurrentRun => _runState;
        public int RemainingHostiles => roomManager == null ? 0 : roomManager.RemainingHostiles;
        public bool HasSavedRun => _runSaved;
        public long BestReactionTodayMs => _bestReactionTodayMs;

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

            _leaderboardManager = new LeaderboardManager(
                Path.Combine(Application.persistentDataPath, "leaderboard.json"));
            _dailyReactionTracker = new DailyReactionTracker(
                Path.Combine(Application.persistentDataPath, "daily-reaction.json"));
            _dailyReactionDate = DateTime.Now.Date;
            _bestReactionTodayMs = _dailyReactionTracker.GetBestReactionMs(_dailyReactionDate);

            if (breachController == null || playerController == null || roomManager == null)
            {
                Debug.LogError("GameManager requires DualDoorBreach, PlayerController, and RoomManager references.", this);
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

            if (playerController != null)
            {
                playerController.OnPulseFired += HandlePulseFired;
            }

            if (roomManager != null)
            {
                roomManager.OnTargetResolved += HandleTargetResolved;
                roomManager.OnTargetResolvedWithImpact += HandleTargetResolvedWithImpact;
                roomManager.OnRoomCleared += HandleRoomCleared;
            }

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

            if (playerController != null)
            {
                playerController.OnPulseFired -= HandlePulseFired;
            }

            if (roomManager != null)
            {
                roomManager.OnTargetResolved -= HandleTargetResolved;
                roomManager.OnTargetResolvedWithImpact -= HandleTargetResolvedWithImpact;
                roomManager.OnRoomCleared -= HandleRoomCleared;
            }

            _runState.Reset();
            _lastTargetResolutionAccepted = false;
            _runSaved = false;
        }

        private void Update()
        {
            RefreshDailyReactionDate();
            GameState previousState = _runState.State;
            _runState.Tick(Time.unscaledDeltaTime, HasInputThisFrame());

            if (previousState != _runState.State)
            {
                if (previousState == GameState.EndScreen && _runState.State == GameState.Idle && breachController != null)
                {
                    breachController.ResetBreach();
                }

                ApplyControlState(true);
            }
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

            _runSaved = _leaderboardManager.SaveRun(
                playerTag,
                _runState.TotalScore,
                _runState.AverageReactionMs,
                _runState.RoomsCleared);
            if (_runSaved)
            {
                OnLeaderboardChanged?.Invoke();
            }

            return _runSaved;
        }

        private void HandleBreachStarted(EntryType entryType)
        {
            if (_runState.State == GameState.Idle && !_runState.StartRun())
            {
                return;
            }

            if (_runState.State != GameState.Playing)
            {
                return;
            }

            _runSaved = false;
            _runState.SetEntryMultiplier(breachController.CurrentScoreMultiplier);
            ApplyControlState(true);
        }

        private void HandleBreachComplete(EntryType entryType)
        {
            if (_runState.State == GameState.Playing && breachController != null)
            {
                _runState.SetEntryMultiplier(breachController.CurrentScoreMultiplier);
            }
        }

        private void HandleBreachReset()
        {
            _lastTargetResolutionAccepted = false;
            if (_runState.State != GameState.Idle)
            {
                _runState.Reset();
            }

            _runSaved = false;
            ApplyControlState(true);
        }

        private void HandleTargetResolved(TargetType targetType, bool isValidHit, long reactionMs)
        {
            _lastTargetResolutionAccepted = false;
            if (!_runState.RecordTargetResolved(targetType, isValidHit, reactionMs))
            {
                return;
            }

            _lastTargetResolutionAccepted = true;
            if (targetType == TargetType.HostileDrone && reactionMs >= 0L && _dailyReactionTracker != null)
            {
                DateTime localNow = DateTime.Now;
                _dailyReactionDate = localNow.Date;
                _dailyReactionTracker.RecordReaction(reactionMs, localNow);
                _bestReactionTodayMs = _dailyReactionTracker.GetBestReactionMs(localNow);
            }

            switch (targetType)
            {
                case TargetType.HostileDrone:
                    OnTimeFeedback?.Invoke(2f);
                    break;
                case TargetType.FriendlyUnit:
                    OnTimeFeedback?.Invoke(-3f);
                    break;
                case TargetType.HoloDecoy:
                    OnTimeFeedback?.Invoke(-1f);
                    break;
            }

            ApplyControlState(false);
        }

        private void HandleTargetResolvedWithImpact(
            TargetType targetType,
            bool isValidHit,
            long reactionMs,
            Vector3 impactPosition)
        {
            if (!_lastTargetResolutionAccepted)
            {
                return;
            }

            _lastTargetResolutionAccepted = false;
            OnAcceptedTargetImpact?.Invoke(
                targetType,
                isValidHit,
                reactionMs,
                impactPosition,
                _runState.Combo);
        }

        private void HandleRoomCleared()
        {
            if (!_runState.RegisterRoomCleared())
            {
                return;
            }

            OnTimeFeedback?.Invoke(3f);
            OnRoomObjectiveCompleted?.Invoke();
            if (roomManager != null)
            {
                roomManager.ResetRoom();
            }

            if (breachController != null)
            {
                breachController.CloseForNextEntry();
            }
        }

        private void HandlePulseFired()
        {
            if (_runState.State != GameState.Playing)
            {
                return;
            }

            _runState.RegisterShot();
            OnPulseFired?.Invoke();
        }

        private bool HasInputThisFrame()
        {
            return Input.anyKeyDown || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) ||
                   Input.GetAxisRaw("Mouse X") != 0f || Input.GetAxisRaw("Mouse Y") != 0f;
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
            }

            if (playerController != null)
            {
                playerController.CanShoot = currentState == GameState.Playing;
                if (force || stateChanged)
                {
                    playerController.SetCursorLocked(currentState == GameState.Playing);
                }
            }

            _lastAppliedState = currentState;
            _hasAppliedState = true;
        }
    }
}