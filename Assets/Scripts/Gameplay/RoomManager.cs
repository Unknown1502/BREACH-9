using System;
using Breach.Core;
using UnityEngine;

namespace Breach.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class RoomManager : MonoBehaviour
    {
        [SerializeField] private DualDoorBreach breachController;
        [SerializeField] private Transform roomOrigin;
        [SerializeField] private TargetEntity[] targetPool;
        [SerializeField] private bool requireClearBeforeCore = true;
        [SerializeField, Min(0.01f)] private float fastLayoutScale = 0.75f;
        [SerializeField, Min(0.01f)] private float safeLayoutScale = 1.25f;

        public event Action OnRoomCleared;
        public event Action<TargetType, bool, long> OnTargetResolved;
        public event Action<TargetType, bool, long, Vector3> OnTargetResolvedWithImpact;
        public event Action<TargetType> OnTargetPenalty;

        public int RemainingHostiles { get; private set; }
        public bool CoreSecured { get; private set; }
        public float CurrentScoreMultiplier { get; private set; } = 1f;

        private readonly RoomState _roomState = new RoomState();
        private Vector3[] _spawnOffsets;
        private Quaternion[] _spawnRotations;
        private Action<TargetType, bool, long>[] _targetResolvedHandlers;
        private double _activationRealtime;
        private bool _poolValid;
        private bool _roomClearNotified;

        private void Awake()
        {
            if (roomOrigin == null)
            {
                roomOrigin = transform;
            }

            _poolValid = ValidatePool();
            if (_poolValid)
            {
                CacheSpawnLayout();
            }

            ResetRoom();
        }

        private void OnEnable()
        {
            if (breachController == null)
            {
                breachController = GetComponent<DualDoorBreach>();
            }

            if (breachController == null)
            {
                Debug.LogError("RoomManager requires a DualDoorBreach reference.", this);
            }
            else
            {
                breachController.OnBreachComplete += HandleBreachComplete;
                breachController.OnBreachReset += HandleBreachReset;
            }

            if (targetPool == null)
            {
                return;
            }

            if (_targetResolvedHandlers == null || _targetResolvedHandlers.Length != targetPool.Length)
            {
                _targetResolvedHandlers = new Action<TargetType, bool, long>[targetPool.Length];
                for (int i = 0; i < _targetResolvedHandlers.Length; i++)
                {
                    int slotIndex = i;
                    _targetResolvedHandlers[i] = (type, isValidHit, reactionMs) =>
                        HandleTargetResolved(slotIndex, type, isValidHit, reactionMs);
                }
            }

            for (int i = 0; i < targetPool.Length; i++)
            {
                if (targetPool[i] == null)
                {
                    continue;
                }

                targetPool[i].OnTargetResolved += _targetResolvedHandlers[i];
                targetPool[i].OnTargetPenalty += HandleTargetPenalty;
            }
        }

        private void OnDisable()
        {
            if (breachController != null)
            {
                breachController.OnBreachComplete -= HandleBreachComplete;
                breachController.OnBreachReset -= HandleBreachReset;
            }

            if (targetPool != null)
            {
                for (int i = 0; i < targetPool.Length; i++)
                {
                    if (targetPool[i] == null)
                    {
                        continue;
                    }

                    if (_targetResolvedHandlers != null && i < _targetResolvedHandlers.Length)
                    {
                        targetPool[i].OnTargetResolved -= _targetResolvedHandlers[i];
                    }

                    targetPool[i].OnTargetPenalty -= HandleTargetPenalty;
                }
            }

            ResetRoom();
        }

        private bool ValidatePool()
        {
            if (targetPool == null || targetPool.Length < 7)
            {
                Debug.LogError("Assign at least seven unique TargetEntity primitives for the FAST room pool.", this);
                return false;
            }

            for (int i = 0; i < targetPool.Length; i++)
            {
                if (targetPool[i] == null)
                {
                    Debug.LogError($"Target pool slot {i} is not assigned.", this);
                    return false;
                }

                for (int j = i + 1; j < targetPool.Length; j++)
                {
                    if (targetPool[i] == targetPool[j])
                    {
                        Debug.LogError("Target pool entries must reference distinct TargetEntity objects.", this);
                        return false;
                    }
                }
            }

            return true;
        }

        private void CacheSpawnLayout()
        {
            _spawnOffsets = new Vector3[targetPool.Length];
            _spawnRotations = new Quaternion[targetPool.Length];

            for (int i = 0; i < targetPool.Length; i++)
            {
                Transform targetTransform = targetPool[i].transform;
                _spawnOffsets[i] = roomOrigin.InverseTransformPoint(targetTransform.position);
                _spawnRotations[i] = Quaternion.Inverse(roomOrigin.rotation) * targetTransform.rotation;
            }
        }

        private void HandleBreachComplete(EntryType entryType)
        {
            if (!_poolValid || (entryType != EntryType.FastEntry && entryType != EntryType.SafeEntry))
            {
                ResetRoom();
                return;
            }

            ResetRoom();
            bool fastEntry = entryType == EntryType.FastEntry;
            CurrentScoreMultiplier = breachController.CurrentScoreMultiplier;
            _activationRealtime = Time.realtimeSinceStartupAsDouble;
            _roomState.Activate(fastEntry, requireClearBeforeCore, CurrentScoreMultiplier, _activationRealtime);
            RemainingHostiles = _roomState.RemainingHostiles;

            float layoutScale = fastEntry ? fastLayoutScale : safeLayoutScale;
            for (int i = 0; i < _roomState.TargetCount; i++)
            {
                Transform targetTransform = targetPool[i].transform;
                targetTransform.position = roomOrigin.TransformPoint(_spawnOffsets[i] * layoutScale);
                targetTransform.rotation = roomOrigin.rotation * _spawnRotations[i];
                targetPool[i].ConfigureForRoom(
                    _roomState.GetTargetType(i),
                    _activationRealtime,
                    _roomState.IsCoreUnlocked);
            }

            for (int i = _roomState.TargetCount; i < targetPool.Length; i++)
            {
                targetPool[i].ResetTarget();
            }
        }

        private void HandleBreachReset()
        {
            ResetRoom();
        }

        private void HandleTargetResolved(int slotIndex, TargetType targetType, bool isValidHit, long reactionMs)
        {
            if (!_roomState.IsActive || slotIndex < 0 || slotIndex >= _roomState.TargetCount ||
                !targetPool[slotIndex].IsRoomActive)
            {
                return;
            }

            if (!_roomState.TryResolve(slotIndex, targetType, isValidHit))
            {
                return;
            }

            RemainingHostiles = _roomState.RemainingHostiles;
            CoreSecured = _roomState.CoreSecured;
            UpdateCoreUnlockState();
            OnTargetResolved?.Invoke(targetType, isValidHit, reactionMs);
            OnTargetResolvedWithImpact?.Invoke(
                targetType,
                isValidHit,
                reactionMs,
                targetPool[slotIndex].LastImpactPosition);
            NotifyRoomClearedIfReady();
        }

        private void HandleTargetPenalty(TargetType targetType)
        {
            if (_roomState.IsActive)
            {
                OnTargetPenalty?.Invoke(targetType);
            }
        }

        private void UpdateCoreUnlockState()
        {
            for (int i = 0; i < _roomState.TargetCount; i++)
            {
                targetPool[i].SetCoreUnlocked(_roomState.IsCoreUnlocked);
            }
        }

        private void NotifyRoomClearedIfReady()
        {
            if (!_roomState.IsRoomCleared || _roomClearNotified)
            {
                return;
            }

            _roomClearNotified = true;
            for (int i = 0; i < _roomState.TargetCount; i++)
            {
                targetPool[i].SetInteractionsEnabled(false);
            }

            OnRoomCleared?.Invoke();
        }

        public void ResetRoom()
        {
            _roomState.Reset();
            _activationRealtime = 0d;
            _roomClearNotified = false;
            RemainingHostiles = 0;
            CoreSecured = false;
            CurrentScoreMultiplier = 1f;

            if (targetPool == null)
            {
                return;
            }

            for (int i = 0; i < targetPool.Length; i++)
            {
                if (targetPool[i] != null)
                {
                    targetPool[i].ResetTarget();
                    if (roomOrigin != null && _spawnOffsets != null && i < _spawnOffsets.Length)
                    {
                        targetPool[i].transform.position = roomOrigin.TransformPoint(_spawnOffsets[i]);
                        targetPool[i].transform.rotation = roomOrigin.rotation * _spawnRotations[i];
                    }
                }
            }
        }
    }
}