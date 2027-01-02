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

    // What the R key does to the run. During one it also reloads, so there a restart has to be held.
    public enum ResetKeyMode
    {
        Tap,
        Hold,
        Off
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public sealed class DualDoorBreach : MonoBehaviour, IFeelTuned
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
        // How long the boot takes to reach a kicked door. It does not move before that.
        [SerializeField, Range(0f, 0.3f)] private float kickImpactDelay = 0.12f;
        [SerializeField, Min(0.1f)] private float restartHoldSeconds = 1f;

        public event Action<EntryType> OnBreachComplete;
        public event Action<EntryType> OnBreachStarted;
        public event Action OnBreachReset;
        public event Action OnSlowMotionEntered;
        public event Action OnSlowMotionExited;
        // The boot has met the door: FAST entry only.
        public event Action OnDoorKicked;

        public float CurrentScoreMultiplier { get; private set; } = 1f;
        public bool EntryInputEnabled { get; set; } = true;
        // Set by RoomManager: Q/E only work when the player is at the armed door.
        public bool DoorwayInRange { get; set; }
        // Set by the UI while the player types initials, so "R" does not wipe the run.
        public bool ResetKeySuppressed { get; set; }
        // Set by GameManager for the title, a run and the results.
        public ResetKeyMode ResetKey { get; set; }
        // How far a held R has got towards restarting the run, 0 to 1.
        public float RestartProgress
        {
            get { return _restartCounting ? Mathf.Clamp01(_restartHeld / restartHoldSeconds) : 0f; }
        }

        // A door is swinging, or time is still slow behind it.
        public bool IsTransitioning
        {
            get { return _state != BreachState.Ready && _state != BreachState.Complete; }
        }

        private PlayerController _playerController;
        private bool _quitting;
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
        private bool _prepareNextEntry;
        private bool _doorsInitialized;
        private float _hitStopRemaining;
        private float _scaleBeforeHitStop = 1f;
        private bool _kickLanded;
        private bool _restartCounting;
        private float _restartHeld;

        public void ApplyFeel(GameFeelSettings settings)
        {
            cameraShakeDuration = settings.doorShakeSeconds;
            cameraShakeMagnitude = settings.doorShakeDegrees;
            slowMotionTransitionDuration = settings.slowMotionBlendSeconds;
            kickImpactDelay = settings.doorKickDelaySeconds;
            restartHoldSeconds = settings.restartHoldSeconds;
        }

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
            if (UpdateResetKey())
            {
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

            // A newly armed door takes a choice even while the last breach's slow motion is still running.
            bool canChoose = _state == BreachState.Ready || (_prepareNextEntry && _state != BreachState.Opening);
            if (canChoose && EntryInputEnabled && DoorwayInRange)
            {
                if (BreachInput.Current.GetKeyDown(KeyCode.Q))
                {
                    BeginBreach(EntryType.FastEntry);
                    return;
                }

                if (BreachInput.Current.GetKeyDown(KeyCode.E))
                {
                    BeginBreach(EntryType.SafeEntry);
                    return;
                }
            }

            if (_state == BreachState.Ready)
            {
                return;
            }

            float deltaTime = Time.unscaledDeltaTime;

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

        // True when R has just reset the breach.
        private bool UpdateResetKey()
        {
            bool pressed = BreachInput.Current.GetKeyDown(KeyCode.R);
            if (ResetKey == ResetKeyMode.Tap && pressed && !ResetKeySuppressed)
            {
                ResetBreach();
                return true;
            }

            if (ResetKey != ResetKeyMode.Hold || ResetKeySuppressed || IsTransitioning ||
                !(pressed || BreachInput.Current.GetKey(KeyCode.R)))
            {
                _restartCounting = false;
                return false;
            }

            // Only a fresh press counts, so a key still down from before the breach does nothing.
            if (pressed)
            {
                _restartCounting = true;
                _restartHeld = 0f;
            }
            else if (_restartCounting)
            {
                // Real time, so hit-stop does not stretch it. Capped, so a stall cannot finish it.
                _restartHeld += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                if (_restartHeld >= restartHoldSeconds)
                {
                    ResetBreach();
                    return true;
                }
            }

            return false;
        }

        // Opens the armed door without a key, for a replay.
        public bool TryBreach(EntryType entryType)
        {
            if (!isActiveAndEnabled || !_doorsInitialized || !EntryInputEnabled || _state != BreachState.Ready)
            {
                return false;
            }

            BeginBreach(entryType);
            return true;
        }

        private void OnApplicationQuit()
        {
            _quitting = true;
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
            _prepareNextEntry = false;
            _hitStopRemaining = 0f;
            _scaleBeforeHitStop = 1f;
            _restartCounting = false;
            Time.timeScale = 1f;

            if (_doorsInitialized && leftDoor != null && rightDoor != null)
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

            // Listeners touch other scene objects, which may already be gone during unload.
            if (gameObject.scene.isLoaded && !_quitting)
            {
                OnBreachReset?.Invoke();
            }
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

        // Point the breach at another closed double door and accept a new Q/E choice.
        public void BindDoorway(Transform left, Transform right)
        {
            if (left == null || right == null)
            {
                return;
            }

            leftDoor = left;
            rightDoor = right;
            _leftClosedPosition = left.localPosition;
            _leftClosedRotation = left.localRotation;
            _rightClosedPosition = right.localPosition;
            _rightClosedRotation = right.localRotation;
            _doorsInitialized = true;

            if (_state == BreachState.Complete)
            {
                _state = BreachState.Ready;
            }
            else if (_state != BreachState.Ready)
            {
                _prepareNextEntry = true;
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
            if (_state != BreachState.Ready)
            {
                Time.timeScale = 1f;
                OnSlowMotionExited?.Invoke();
            }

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
            _restartCounting = false;
            _kickLanded = entryType != EntryType.FastEntry;
            if (_kickLanded)
            {
                _playerController.PlayBreachShake(cameraShakeDuration, cameraShakeMagnitude);
            }

            OnBreachStarted?.Invoke(entryType);
        }

        private void UpdateDoorOpening(float deltaTime)
        {
            _elapsed += deltaTime;
            float progress = Mathf.Clamp01(_elapsed / _breachDuration);
            float easedProgress = SmoothStep(progress);
            if (_activeEntry == EntryType.FastEntry)
            {
                if (_elapsed < kickImpactDelay)
                {
                    return;
                }

                if (!_kickLanded)
                {
                    _kickLanded = true;
                    _playerController.PlayBreachShake(cameraShakeDuration, cameraShakeMagnitude);
                    OnDoorKicked?.Invoke();
                }

                // Flies open from the kick and slows down, where an eased door does the reverse.
                float left = 1f - Mathf.InverseLerp(kickImpactDelay, _breachDuration, _elapsed);
                easedProgress = 1f - left * left * left;
            }

            _activeDoor.localPosition = Vector3.Lerp(_activeDoorStartPosition, _activeDoorTargetPosition, easedProgress);
            _activeDoor.localRotation = Quaternion.Slerp(_activeDoorStartRotation, _activeDoorTargetRotation, easedProgress);
            SwingPartnerDoor(easedProgress * easedProgress);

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

        // The chosen leaf leads; its partner is dragged open behind it so the player can walk through.
        private void SwingPartnerDoor(float amount)
        {
            bool fast = _activeEntry == EntryType.FastEntry;
            Transform partner = fast ? rightDoor : leftDoor;
            Quaternion closed = fast ? _rightClosedRotation : _leftClosedRotation;
            partner.localRotation = closed * Quaternion.Euler(0f, (fast ? rightOpenAngle : leftOpenAngle) * amount, 0f);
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
                _state = _prepareNextEntry ? BreachState.Ready : BreachState.Complete;
                OnSlowMotionExited?.Invoke();
            }
        }

        private static float SmoothStep(float value)
        {
            return value * value * (3f - 2f * value);
        }
    }
}