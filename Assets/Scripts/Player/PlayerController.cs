using Breach.Core;
using Breach.Feedback;
using UnityEngine;

namespace Breach.Player
{
    // First-person movement and look. Combat lives in PlayerWeapon / PlayerMelee.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour, IFeelTuned
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField, Min(0f)] private float mouseSensitivity = 2f;
        // 0 turns the camera on the same frame as the mouse; raise it only to soften a jittery device.
        [SerializeField, Min(0f)] private float lookSmoothTime = 0f;
        [SerializeField, Range(1f, 89f)] private float maxLookAngle = 80f;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float walkSpeed = 4.3f;
        [SerializeField, Min(0f)] private float sprintSpeed = 6.6f;
        [SerializeField, Min(0f)] private float acceleration = 32f;
        [SerializeField, Min(0f)] private float deceleration = 38f;
        [SerializeField, Range(0f, 1f)] private float airControl = 0.35f;
        [SerializeField, Min(0f)] private float jumpSpeed = 5.2f;
        [SerializeField, Min(0f)] private float gravity = 17f;
        // A jump still works this long after walking off a ledge, or this long before landing.
        [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
        [SerializeField, Min(0f)] private float jumpBuffer = 0.12f;

        [Header("Camera")]
        [SerializeField, Min(0f)] private float walkBob = 0.028f;
        [SerializeField, Min(0f)] private float sprintBob = 0.045f;
        [SerializeField, Range(0f, 3f)] private float strafeTilt = 0.6f;
        [SerializeField, Range(0f, 20f)] private float sprintFovBoost = 6f;
        // Metres the view dips for each m/s of fall speed on landing.
        [SerializeField, Min(0f)] private float landingDip = 0.012f;
        [SerializeField, Min(0f)] private float recoilMaxDegrees = 7f;
        [SerializeField, Min(1f)] private float recoilRise = 30f;
        // Degrees per second it falls back, and how many more for each degree still to go.
        [SerializeField, Min(1f)] private float recoilReturn = 7f;
        [SerializeField, Min(0f)] private float recoilReturnSpring = 9f;

        private CharacterController _body;
        private Vector3 _spawnPosition;
        private float _spawnYaw;
        private float _eyeHeight;
        private Vector2 _targetAngles;
        private Vector2 _currentAngles;
        private Vector2 _lookVelocity;
        private Vector3 _planarVelocity;
        private float _verticalVelocity;
        private float _shakeTimeRemaining;
        private float _shakeDuration;
        private float _shakeMagnitude;
        // Up and sideways. Only the camera moves: the player keeps facing where they aimed.
        private Vector2 _recoil;
        private Vector2 _recoilTarget;
        private float _bobPhase;
        private float _bobWeight;
        private float _baseFov;
        private float _tilt;
        private float _dip;
        private float _dipVelocity;
        private float _sinceGrounded;
        private float _jumpQueued;
        private bool _jumpPressed;
        private float _fallSpeed;
        private Vector3 _push;
        private bool _wasGrounded = true;
        private int _step;
        private float _vaultTime;
        private Vector3 _vaultStart;
        private Vector3 _vaultEnd;
        private bool _cursorLocked;
        private bool _collapsing;
        private float _fall;

        private const float VaultDuration = 0.38f;
        private const float FallSeconds = 0.7f;
        // Where a knocked out player ends up: an eye just off the floor, looking along it.
        private const float FallenEyeHeight = 0.35f;
        private const float FallenRoll = 65f;
        private const float FallenPitch = -10f;

        public bool ControlsEnabled { get; set; }
        public bool LookEnabled { get; set; }
        public Camera ViewCamera { get { return viewCamera; } }
        public Vector3 Velocity { get { return _planarVelocity; } }
        public bool IsSprinting { get; private set; }
        public bool IsGrounded { get { return _body != null && _body.isGrounded; } }
        public bool IsVaulting { get { return _vaultTime > 0f; } }
        public bool CursorCaptured { get { return _cursorLocked; } }
        public Vector2 LookDelta { get; private set; }
        public float BobPhase { get { return _bobPhase; } }
        public float WalkSpeed { get { return walkSpeed; } }
        // How far the view is currently pressed down by a landing.
        public float LandingOffset { get { return _dip; } }

        // Player time slows less than the world during breach slow motion.
        public static float PlayerDeltaTime
        {
            get
            {
                if (Time.timeScale <= 0f)
                {
                    return 0f;
                }

                return Mathf.Min(0.05f, Time.unscaledDeltaTime * Mathf.Lerp(Mathf.Min(1f, Time.timeScale), 1f, 0.5f));
            }
        }

        public void ApplyFeel(GameFeelSettings settings)
        {
            jumpBuffer = settings.jumpBufferSeconds;
            coyoteTime = settings.coyoteSeconds;
            recoilMaxDegrees = settings.recoilMaxDegrees;
            recoilRise = settings.recoilRise;
            recoilReturn = settings.recoilReturn;
            recoilReturnSpring = settings.recoilReturnSpring;
        }

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            if (viewCamera == null)
            {
                viewCamera = GetComponentInChildren<Camera>();
            }

            _spawnPosition = transform.position;
            _spawnYaw = transform.eulerAngles.y;
            _eyeHeight = viewCamera.transform.localPosition.y;
            _baseFov = viewCamera.fieldOfView;
            LookEnabled = true;
            ResetLook();
        }

        private void Update()
        {
            IBreachInput input = BreachInput.Current;
            if (input.GetKeyDown(KeyCode.Escape))
            {
                SetCursorLocked(false);
                return;
            }

            if (!_cursorLocked && ControlsEnabled && input.GetMouseButtonDown(0))
            {
                SetCursorLocked(true);
            }

            float dt = PlayerDeltaTime;
            UpdateLook(input);
            // Turn the body now, so movement and the crosshair use this frame's aim.
            transform.rotation = Quaternion.Euler(0f, _spawnYaw + _currentAngles.y, 0f);
            viewCamera.transform.localRotation = Quaternion.Euler(_currentAngles.x - _recoil.x, _recoil.y, 0f);
            UpdateMovement(input, dt);
        }

        private void LateUpdate()
        {
            float real = Time.unscaledDeltaTime;
            float dt = PlayerDeltaTime;
            Vector3 shake = UpdateCameraShake();

            // Recoil climbs over a few frames and settles back, instead of snapping.
            _recoilTarget = Vector2.MoveTowards(_recoilTarget, Vector2.zero,
                real * (recoilReturn + _recoilTarget.magnitude * recoilReturnSpring));
            _recoil = Vector2.Lerp(_recoil, _recoilTarget, 1f - Mathf.Exp(-recoilRise * real));
            if (_recoilTarget == Vector2.zero && _recoil.sqrMagnitude < 0.000001f)
            {
                // All the way, not merely close to it.
                _recoil = Vector2.zero;
            }

            float speed = IsGrounded ? _planarVelocity.magnitude : 0f;
            float running = Mathf.InverseLerp(walkSpeed, sprintSpeed, speed);
            _bobWeight = Mathf.MoveTowards(_bobWeight, Mathf.Clamp01(speed / walkSpeed), dt * 5f);
            _bobPhase += speed * dt * 1.9f;
            float bob = Mathf.Sin(_bobPhase * 2f) * Mathf.Lerp(walkBob, sprintBob, running) * _bobWeight;

            // One footfall at the bottom of each bob.
            int step = Mathf.FloorToInt((_bobPhase * 2f + Mathf.PI * 0.5f) / (Mathf.PI * 2f));
            if (step != _step)
            {
                _step = step;
                if (speed > 1.2f)
                {
                    Sfx.Play(AudioCue.Footstep);
                }
            }

            // Landing dip: a damped spring back to eye height.
            _dipVelocity += (-_dip * 180f - _dipVelocity * 20f) * dt;
            _dip += _dipVelocity * dt;

            float strafe = Vector3.Dot(_planarVelocity, transform.right) / Mathf.Max(0.1f, sprintSpeed);
            _tilt = Mathf.Lerp(_tilt, -strafe * strafeTilt, 1f - Mathf.Exp(-9f * real));

            float fallen = UpdateFall(real);
            transform.rotation = Quaternion.Euler(0f, _spawnYaw + _currentAngles.y, 0f);
            viewCamera.transform.localRotation =
                Quaternion.Euler(Mathf.Lerp(_currentAngles.x - _recoil.x, FallenPitch, fallen), _recoil.y * (1f - fallen),
                    Mathf.Lerp(_tilt, FallenRoll, fallen)) * Quaternion.Euler(shake);
            viewCamera.transform.localPosition =
                new Vector3(0f, Mathf.Lerp(_eyeHeight + bob - _dip, FallenEyeHeight, fallen), 0f);

            float fov = _baseFov + (IsSprinting && speed > walkSpeed ? sprintFovBoost : 0f);
            viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, fov, 1f - Mathf.Exp(-8f * real));
        }

        private void OnDisable()
        {
            SetCursorLocked(false);
        }

        // Knocked out: the view drops to the floor and rolls over, until ResetLook.
        public void Collapse()
        {
            _collapsing = true;
        }

        private float UpdateFall(float real)
        {
            // Waits for hit-stop, so the last blow lands before the player does.
            if (_collapsing && _fall < 1f && Time.timeScale > 0f)
            {
                _fall = Mathf.MoveTowards(_fall, 1f, real / FallSeconds);
                if (_fall >= 1f)
                {
                    PlayBreachShake(0.2f, 1.2f);
                }
            }

            return _fall * _fall;
        }

        public void PlayBreachShake(float duration, float magnitude)
        {
            _shakeDuration = Mathf.Max(0f, duration);
            _shakeTimeRemaining = _shakeDuration;
            _shakeMagnitude = Mathf.Max(0f, magnitude);
        }

        public void AddRecoil(float degrees)
        {
            AddRecoil(degrees, 0f);
        }

        // Positive is to the right.
        public void AddRecoil(float degrees, float sideways)
        {
            _recoilTarget = new Vector2(
                Mathf.Min(recoilMaxDegrees, _recoilTarget.x + degrees),
                Mathf.Clamp(_recoilTarget.y + sideways, -recoilMaxDegrees, recoilMaxDegrees));
        }

        // A short shake for an impact. A stronger shake already running is not replaced.
        public void Shake(float duration, float magnitude)
        {
            float running = _shakeDuration > 0f ? _shakeMagnitude * (_shakeTimeRemaining / _shakeDuration) : 0f;
            if (magnitude > running)
            {
                PlayBreachShake(duration, magnitude);
            }
        }

        // Knocks the player along the floor, for a charging bruiser.
        public void Push(Vector3 velocity)
        {
            _push = new Vector3(velocity.x, 0f, velocity.z);
        }

        // Full reset: back to the start position, facing the first door.
        public void ResetLook()
        {
            if (_body == null)
            {
                return;
            }

            _targetAngles = Vector2.zero;
            _currentAngles = Vector2.zero;
            _lookVelocity = Vector2.zero;
            _planarVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _shakeTimeRemaining = 0f;
            _shakeDuration = 0f;
            _recoil = Vector2.zero;
            _recoilTarget = Vector2.zero;
            _vaultTime = 0f;
            _push = Vector3.zero;
            _dip = 0f;
            _dipVelocity = 0f;
            _tilt = 0f;
            _bobWeight = 0f;
            _jumpQueued = 0f;
            _jumpPressed = false;
            _fallSpeed = 0f;
            _wasGrounded = true;
            _collapsing = false;
            _fall = 0f;
            viewCamera.fieldOfView = _baseFov;
            Teleport(_spawnPosition);
            transform.rotation = Quaternion.Euler(0f, _spawnYaw, 0f);
            viewCamera.transform.localRotation = Quaternion.identity;
            viewCamera.transform.localPosition = new Vector3(0f, _eyeHeight, 0f);
        }

        public void Teleport(Vector3 position)
        {
            _body.enabled = false;
            transform.position = position;
            _body.enabled = true;
        }

        // Aim the view at a world point. Used by tests and screenshot capture.
        public void LookAtPoint(Vector3 worldPoint)
        {
            Vector3 eye = transform.position + Vector3.up * _eyeHeight;
            Vector3 direction = worldPoint - eye;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg - _spawnYaw;
            float pitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
            _targetAngles = new Vector2(pitch, yaw);
            _currentAngles = _targetAngles;
            _lookVelocity = Vector2.zero;
            _recoil = Vector2.zero;
            _recoilTarget = Vector2.zero;
            transform.rotation = Quaternion.Euler(0f, _spawnYaw + yaw, 0f);
            viewCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        public void SetCursorLocked(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void UpdateLook(IBreachInput input)
        {
            LookDelta = Vector2.zero;
            if (!LookEnabled)
            {
                return;
            }

            if (_cursorLocked)
            {
                LookDelta = new Vector2(input.GetAxisRaw("Mouse X"), input.GetAxisRaw("Mouse Y"));
                _targetAngles.y += LookDelta.x * mouseSensitivity;
                _targetAngles.x = Mathf.Clamp(_targetAngles.x - LookDelta.y * mouseSensitivity, -maxLookAngle, maxLookAngle);
            }

            _currentAngles = lookSmoothTime <= 0f
                ? _targetAngles
                : Vector2.SmoothDamp(_currentAngles, _targetAngles, ref _lookVelocity, lookSmoothTime,
                    Mathf.Infinity, Time.unscaledDeltaTime);
        }

        private void UpdateMovement(IBreachInput input, float dt)
        {
            // Latched, so a tap during hit-stop acts as soon as time moves again.
            _jumpPressed = ControlsEnabled && (_jumpPressed || input.GetKeyDown(KeyCode.Space));
            if (dt <= 0f)
            {
                return;
            }

            if (_vaultTime > 0f)
            {
                _vaultTime = Mathf.Max(0f, _vaultTime - dt);
                float progress = 1f - _vaultTime / VaultDuration;
                Vector3 position = Vector3.Lerp(_vaultStart, _vaultEnd, progress);
                position.y += Mathf.Sin(progress * Mathf.PI) * 0.75f;
                transform.position = position;
                if (_vaultTime <= 0f)
                {
                    _body.enabled = true;
                }

                return;
            }

            Vector2 move = Vector2.zero;
            if (ControlsEnabled)
            {
                if (input.GetKey(KeyCode.W)) move.y += 1f;
                if (input.GetKey(KeyCode.S)) move.y -= 1f;
                if (input.GetKey(KeyCode.D)) move.x += 1f;
                if (input.GetKey(KeyCode.A)) move.x -= 1f;
            }

            move = Vector2.ClampMagnitude(move, 1f);
            IsSprinting = move.y > 0.1f && input.GetKey(KeyCode.LeftShift);
            float speed = IsSprinting ? sprintSpeed : walkSpeed;
            Vector3 wish = (transform.right * move.x + transform.forward * move.y) * speed;
            float rate = wish.sqrMagnitude > 0.01f ? acceleration : deceleration;
            bool grounded = _body.isGrounded;
            if (!grounded)
            {
                rate *= airControl;
            }

            _planarVelocity = Vector3.MoveTowards(_planarVelocity, wish, rate * dt);

            _sinceGrounded = grounded ? 0f : _sinceGrounded + dt;
            _jumpQueued -= dt;
            if (_jumpPressed)
            {
                _jumpPressed = false;
                if (grounded && TryStartVault())
                {
                    return;
                }

                // Never nothing, or switching the buffer off would switch jumping off.
                _jumpQueued = Mathf.Max(jumpBuffer, 0.001f);
            }

            if (grounded)
            {
                if (!_wasGrounded && _fallSpeed > 3f)
                {
                    _dipVelocity += _fallSpeed * landingDip * 14f;
                    Sfx.Play(AudioCue.Land);
                }

                _verticalVelocity = -2f;
                _fallSpeed = 0f;
            }

            _wasGrounded = grounded;
            if (_jumpQueued > 0f && _sinceGrounded <= coyoteTime && ControlsEnabled)
            {
                _verticalVelocity = jumpSpeed;
                _jumpQueued = 0f;
                _sinceGrounded = coyoteTime + 1f;
            }

            _verticalVelocity -= gravity * dt;
            _fallSpeed = Mathf.Max(_fallSpeed, -_verticalVelocity);
            CollisionFlags flags = _body.Move((_planarVelocity + _push + Vector3.up * _verticalVelocity) * dt);
            _push = Vector3.MoveTowards(_push, Vector3.zero, 24f * dt);
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }
        }

        // Vault a waist-high obstacle when the far side is clear.
        private bool TryStartVault()
        {
            Vector3 feet = transform.position;
            Vector3 forward = transform.forward;
            int mask = (1 << GameLayers.Level) | (1 << GameLayers.Prop);
            RaycastHit hit;
            if (!Physics.Raycast(feet + Vector3.up * 0.45f, forward, out hit, 0.9f, mask, QueryTriggerInteraction.Ignore) ||
                Physics.Raycast(feet + Vector3.up * 1.35f, forward, 2.4f, mask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            Vector3 landing = feet + forward * (hit.distance + 1.4f);
            if (Physics.CheckCapsule(landing + Vector3.up * 0.45f, landing + Vector3.up * 1.45f, 0.35f, mask,
                    QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            _vaultStart = feet;
            _vaultEnd = landing;
            _vaultTime = VaultDuration;
            _body.enabled = false;
            return true;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody body = hit.collider.attachedRigidbody;
            if (body != null && !body.isKinematic && hit.moveDirection.y > -0.3f)
            {
                body.AddForceAtPosition(hit.moveDirection * Mathf.Min(2f, _planarVelocity.magnitude * 0.3f),
                    hit.point, ForceMode.Impulse);
            }
        }

        private Vector3 UpdateCameraShake()
        {
            if (_shakeTimeRemaining <= 0f || _shakeDuration <= 0f)
            {
                return Vector3.zero;
            }

            _shakeTimeRemaining = Mathf.Max(0f, _shakeTimeRemaining - Time.unscaledDeltaTime);
            float progress = 1f - (_shakeTimeRemaining / _shakeDuration);
            float envelope = 1f - progress;
            float time = progress * 35f;

            return new Vector3(
                Mathf.Sin(time * 1.3f) * _shakeMagnitude * envelope,
                Mathf.Sin(time * 1.8f) * _shakeMagnitude * envelope,
                Mathf.Sin(time * 1.1f) * _shakeMagnitude * envelope * 0.5f);
        }
    }
}
