using System;
using Breach.Player;
using UnityEngine;

namespace Breach.Core
{
    public enum EntryType
    {
        FastEntry,
        SafeEntry
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public sealed class DualDoorBreach : MonoBehaviour
    {
        private const float FastBreachDuration = 0.45f;
        private const float FastScoreMultiplier = 2f;
        private const float FastSlowMotionDuration = 1.2f;
        private const float FastSlowMotionScale = 0.35f;
        private const float SafeBreachDuration = 0.7f;
        private const float SafeScoreMultiplier = 1f;
        private const float SafeSlowMotionDuration = 1.8f;
        private const float SafeSlowMotionScale = 0.45f;

        private enum BreachState
        {
            Ready,
            Opening,
            SlowMotionBlendingIn,
            SlowMotionHold,
            SlowMotionBlendingOut,
            Complete
        }

        [SerializeField] private Transform leftDoor;
        [SerializeField] private Transform rightDoor;
        [SerializeField] private float leftOpenAngle = 105f;
        [SerializeField] private float rightOpenAngle = -105f;
        [SerializeField, Min(0f)] private float doorSlideDistance = 0.25f;
        [SerializeField, Min(0f)] private float cameraShakeDuration = 0.28f;
        [SerializeField, Min(0f)] private float cameraShakeMagnitude = 0.45f;
        [SerializeField, Min(0.01f)] private float slowMotionTransitionDuration = 0.18f;

        public event Action<EntryType> OnBreachComplete;
        public event Action<EntryType> OnBreachStarted;
        public event Action OnBreachReset;
        public event Action OnSlowMotionEntered;
        public event Action OnSlowMotionExited;

        public float CurrentScoreMultiplier { get; private set; } = 1f;
        public bool EntryInputEnabled { get; set; } = true;

        private PlayerController _playerController;
        private Vector3 _leftClosedPosition;
        private Quaternion _leftClosedRotation;
        private Vector3 _rightClosedPosition;
        private Quaternion _rightClosedRotation;
        private Transform _activeDoor;
        private Vector3 _activeDoorStartPosition;
        private Quaternion _activeDoorStartRotation;
        private Vector3 _activeDoorTargetPosition;
        private Quaternion _activeDoorTargetRotation;
        private BreachState _state;
        private EntryType _activeEntry;
        private float _elapsed;
        private float _breachDuration;
        private float _slowMotionDuration;
        private float _slowMotionScale;
        private float _scaleBeforeRestore;
        private Vector3 _leftClosingStartPosition;
        private Quaternion _leftClosingStartRotation;
        private Vector3 _rightClosingStartPosition;
        private Quaternion _rightClosingStartRotation;
        private float _closeElapsed;
        private const float DoorCloseDuration = 0.3f;
        private bool _closingDoors;
        private bool _prepareNextEntry;
        private bool _doorsInitialized;
        private float _hitStopRemaining;
        private float _scaleBeforeHitStop = 1f;

        private void Start()
        {
            _playerController = GetComponent<PlayerController>();

            if (!ValidateDoorReferences())
            {
                enabled = false;
                return;
            }

            _leftClosedPosition = leftDoor.localPosition;
            _leftClosedRotation = leftDoor.localRotation;
            _rightClosedPosition = rightDoor.localPosition;
            _rightClosedRotation = rightDoor.localRotation;
            _doorsInitialized = true;
            _state = BreachState.Ready;
            CurrentScoreMultiplier = 1f;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetBreach();
                return;
            }

            if (!_doorsInitialized)
            {
                return;
            }

            if (_hitStopRemaining > 0f)
            {
                _hitStopRemaining = Mathf.Max(0f, _hitStopRemaining - Time.unscaledDeltaTime);
                Time.timeScale = 0f;
                if (_hitStopRemaining <= 0f)
                {
                    Time.timeScale = _scaleBeforeHitStop;
                }

                return;
            }

            if (_state == BreachState.Ready)
            {
                if (!EntryInputEnabled || _closingDoors)
                {
                    return;
                }

                if (Input.GetKeyDown(KeyCode.Q))
                {
                    BeginBreach(EntryType.FastEntry);
                }
                else if (Input.GetKeyDown(KeyCode.E))
                {
                    BeginBreach(EntryType.SafeEntry);
                }

                return;
            }

            float deltaTime = Time.unscaledDeltaTime;
            if (_closingDoors)
            {
                UpdateDoorClosing(deltaTime);
            }

            switch (_state)
            {
                case BreachState.Opening:
                    UpdateDoorOpening(deltaTime);
                    break;
                case BreachState.SlowMotionBlendingIn:
                    UpdateSlowMotionBlendIn(deltaTime);
                    break;
                case BreachState.SlowMotionHold:
                    UpdateSlowMotionHold(deltaTime);
                    break;
                case BreachState.SlowMotionBlendingOut:
                    UpdateSlowMotionBlendOut(deltaTime);
                    break;
            }
        }

        private void OnDisable()
        {
            ResetBreach();
        }

        public void ResetBreach()
        {
            _elapsed = 0f;
            _state = BreachState.Ready;
            _activeDoor = null;
            _breachDuration = 0f;
            _slowMotionDuration = 0f;
            _slowMotionScale = 1f;
            CurrentScoreMultiplier = 1f;
            EntryInputEnabled = true;
            _closingDoors = false;
            _prepareNextEntry = false;
            _closeElapsed = 0f;
            _hitStopRemaining = 0f;
            _scaleBeforeHitStop = 1f;
            Time.timeScale = 1f;

            if (_doorsInitialized)
            {
                leftDoor.localPosition = _leftClosedPosition;
                leftDoor.localRotation = _leftClosedRotation;
                rightDoor.localPosition = _rightClosedPosition;
                rightDoor.localRotation = _rightClosedRotation;
            }

            if (_playerController != null)
            {
                _playerController.ResetLook();
            }

            OnBreachReset?.Invoke();
        }

        public void RequestHitStop(float duration)
        {
            if (!isActiveAndEnabled || !_doorsInitialized || float.IsNaN(duration) ||
                float.IsInfinity(duration) || duration <= 0f)
            {
                return;
            }

            duration = Mathf.Min(duration, 0.1f);
            if (_hitStopRemaining <= 0f)
            {
                _scaleBeforeHitStop = Time.timeScale;
            }

            _hitStopRemaining = Mathf.Max(_hitStopRemaining, duration);
            Time.timeScale = 0f;
        }

        public void CancelHitStop()
        {
            if (_hitStopRemaining <= 0f)
            {
                return;
            }

            _hitStopRemaining = 0f;
            Time.timeScale = _scaleBeforeHitStop;
        }

        public void CloseForNextEntry()
        {
            if (!_doorsInitialized || _prepareNextEntry)
            {
                return;
            }

            _prepareNextEntry = true;
            _closingDoors = true;
            _closeElapsed = 0f;
            _leftClosingStartPosition = leftDoor.localPosition;
            _leftClosingStartRotation = leftDoor.localRotation;
            _rightClosingStartPosition = rightDoor.localPosition;
            _rightClosingStartRotation = rightDoor.localRotation;

            if (_state == BreachState.Complete)
            {
                _state = BreachState.Ready;
            }
        }

        private bool ValidateDoorReferences()
        {
            if (_playerController == null)
            {
                Debug.LogError("DualDoorBreach requires a PlayerController on the same GameObject.", this);
                return false;
            }

            if (leftDoor == null || rightDoor == null)
            {
                Debug.LogError("Assign both leftDoor and rightDoor in the Inspector.", this);
                return false;
            }

            if (leftDoor == rightDoor || leftDoor.IsChildOf(rightDoor) || rightDoor.IsChildOf(leftDoor))
            {
                Debug.LogError("Left and right doors must be distinct, unrelated transform roots.", this);
                return false;
            }

            if (leftDoor == transform || rightDoor == transform ||
                leftDoor.IsChildOf(transform) || rightDoor.IsChildOf(transform) ||
                transform.IsChildOf(leftDoor) || transform.IsChildOf(rightDoor))
            {
                Debug.LogError("Door references must be outside the player camera hierarchy.", this);
                return false;
            }

            return true;
        }

        private void BeginBreach(EntryType entryType)
        {
            _prepareNextEntry = false;
            _activeEntry = entryType;
            if (entryType == EntryType.FastEntry)
            {
                _activeDoor = leftDoor;
                _breachDuration = FastBreachDuration;
                _slowMotionDuration = FastSlowMotionDuration;
                _slowMotionScale = FastSlowMotionScale;
                CurrentScoreMultiplier = FastScoreMultiplier;
            }
            else
            {
                _activeDoor = rightDoor;
                _breachDuration = SafeBreachDuration;
                _slowMotionDuration = SafeSlowMotionDuration;
                _slowMotionScale = SafeSlowMotionScale;
                CurrentScoreMultiplier = SafeScoreMultiplier;
            }

            _activeDoorStartPosition = _activeDoor.localPosition;
            _activeDoorStartRotation = _activeDoor.localRotation;
            Vector3 slideDirection = entryType == EntryType.FastEntry ? Vector3.left : Vector3.right;
            _activeDoorTargetPosition = _activeDoorStartPosition + slideDirection * doorSlideDistance;
            float openAngle = entryType == EntryType.FastEntry ? leftOpenAngle : rightOpenAngle;
            _activeDoorTargetRotation = _activeDoorStartRotation * Quaternion.Euler(0f, openAngle, 0f);
            _elapsed = 0f;
            _state = BreachState.Opening;
            _playerController.PlayBreachShake(cameraShakeDuration, cameraShakeMagnitude);
            OnBreachStarted?.Invoke(entryType);
        }

        private void UpdateDoorClosing(float deltaTime)
        {
            _closeElapsed += deltaTime;
            float progress = Mathf.Clamp01(_closeElapsed / DoorCloseDuration);
            float easedProgress = SmoothStep(progress);
            leftDoor.localPosition = Vector3.Lerp(_leftClosingStartPosition, _leftClosedPosition, easedProgress);
            leftDoor.localRotation = Quaternion.Slerp(_leftClosingStartRotation, _leftClosedRotation, easedProgress);
            rightDoor.localPosition = Vector3.Lerp(_rightClosingStartPosition, _rightClosedPosition, easedProgress);
            rightDoor.localRotation = Quaternion.Slerp(_rightClosingStartRotation, _rightClosedRotation, easedProgress);

            if (progress >= 1f)
            {
                leftDoor.localPosition = _leftClosedPosition;
                leftDoor.localRotation = _leftClosedRotation;
                rightDoor.localPosition = _rightClosedPosition;
                rightDoor.localRotation = _rightClosedRotation;
                _closingDoors = false;
                if (_state == BreachState.Complete)
                {
                    _state = BreachState.Ready;
                }
            }
        }

        private void UpdateDoorOpening(float deltaTime)
        {
            _elapsed += deltaTime;
            float progress = Mathf.Clamp01(_elapsed / _breachDuration);
            float easedProgress = SmoothStep(progress);
            _activeDoor.localPosition = Vector3.Lerp(_activeDoorStartPosition, _activeDoorTargetPosition, easedProgress);
            _activeDoor.localRotation = Quaternion.Slerp(_activeDoorStartRotation, _activeDoorTargetRotation, easedProgress);

            if (progress >= 1f)
            {
                _activeDoor.localPosition = _activeDoorTargetPosition;
                _activeDoor.localRotation = _activeDoorTargetRotation;
                _state = BreachState.SlowMotionBlendingIn;
                _elapsed = 0f;
                OnSlowMotionEntered?.Invoke();
                OnBreachComplete?.Invoke(_activeEntry);
            }
        }

        private void UpdateSlowMotionBlendIn(float deltaTime)
        {
            _elapsed += deltaTime;
            float progress = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, slowMotionTransitionDuration));
            Time.timeScale = Mathf.Lerp(1f, _slowMotionScale, SmoothStep(progress));

            if (progress >= 1f)
            {
                Time.timeScale = _slowMotionScale;
                _elapsed = 0f;
                _state = BreachState.SlowMotionHold;
            }
        }

        private void UpdateSlowMotionHold(float deltaTime)
        {
            Time.timeScale = _slowMotionScale;
            _elapsed += deltaTime;

            if (_elapsed >= _slowMotionDuration)
            {
                _elapsed = 0f;
                _scaleBeforeRestore = Time.timeScale;
                _state = BreachState.SlowMotionBlendingOut;
            }
        }

        private void UpdateSlowMotionBlendOut(float deltaTime)
        {
            _elapsed += deltaTime;
            float progress = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, slowMotionTransitionDuration));
            Time.timeScale = Mathf.Lerp(_scaleBeforeRestore, 1f, SmoothStep(progress));

            if (progress >= 1f)
            {
                Time.timeScale = 1f;
                _state = _prepareNextEntry && !_closingDoors ? BreachState.Ready : BreachState.Complete;
                OnSlowMotionExited?.Invoke();
            }
        }

        private static float SmoothStep(float value)
        {
            return value * value * (3f - 2f * value);
        }
    }
}