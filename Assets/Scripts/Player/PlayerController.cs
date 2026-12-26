using System;
using Breach.Gameplay;
using UnityEngine;

namespace Breach.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float mouseSensitivity = 2f;
        [SerializeField, Min(0.001f)] private float lookSmoothTime = 0.05f;
        [SerializeField, Range(1f, 89f)] private float maxLookAngle = 80f;
        [SerializeField, Min(0f)] private float hitRange = 100f;
        [SerializeField] private LayerMask hitLayers = Physics.DefaultRaycastLayers;
        [SerializeField, Min(0f)] private float tracerDuration = 0.12f;

        private Camera _viewCamera;
        private Quaternion _initialLocalRotation;
        private Vector2 _targetAngles;
        private Vector2 _currentAngles;
        private Vector2 _lookVelocity;
        private float _shakeTimeRemaining;
        private float _shakeDuration;
        private float _shakeMagnitude;
        private bool _initialized;
        private bool _cursorLocked;
        private bool _cursorManaged;

        public event Action OnPulseFired;
        public bool CanShoot { get; set; } = true;

        private void Awake()
        {
            _viewCamera = GetComponent<Camera>();
            _initialLocalRotation = transform.localRotation;
            _initialized = true;
        }

        private void Start()
        {
            if (!_cursorManaged)
            {
                SetCursorLocked(true);
            }
        }

        private void OnEnable()
        {
            if (_initialized && !_cursorManaged)
            {
                SetCursorLocked(true);
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                SetCursorLocked(false);
                return;
            }

            if (!_cursorLocked)
            {
                if (CanShoot && Input.GetMouseButtonDown(0))
                {
                    SetCursorLocked(true);
                }

                return;
            }

            UpdateLook();

            if (CanShoot && Input.GetMouseButtonDown(0))
            {
                FireHitscan();
            }
        }

        private void LateUpdate()
        {
            if (!_initialized)
            {
                return;
            }

            Vector3 shakeAngles = UpdateCameraShake();
            Quaternion lookRotation = Quaternion.Euler(_currentAngles.x, _currentAngles.y, 0f);
            Quaternion shakeRotation = Quaternion.Euler(shakeAngles);
            transform.localRotation = _initialLocalRotation * lookRotation * shakeRotation;
        }

        private void OnDisable()
        {
            _cursorLocked = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void PlayBreachShake(float duration, float magnitude)
        {
            _shakeDuration = Mathf.Max(0f, duration);
            _shakeTimeRemaining = _shakeDuration;
            _shakeMagnitude = Mathf.Max(0f, magnitude);
        }

        public void ResetLook()
        {
            if (!_initialized)
            {
                return;
            }

            _targetAngles = Vector2.zero;
            _currentAngles = Vector2.zero;
            _lookVelocity = Vector2.zero;
            _shakeTimeRemaining = 0f;
            _shakeDuration = 0f;
            _shakeMagnitude = 0f;
            transform.localRotation = _initialLocalRotation;
        }

        public void SetCursorLocked(bool locked)
        {
            _cursorManaged = true;
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void UpdateLook()
        {
            _targetAngles.y += Input.GetAxisRaw("Mouse X") * mouseSensitivity;
            _targetAngles.x -= Input.GetAxisRaw("Mouse Y") * mouseSensitivity;
            _targetAngles.x = Mathf.Clamp(_targetAngles.x, -maxLookAngle, maxLookAngle);

            _currentAngles = Vector2.SmoothDamp(
                _currentAngles,
                _targetAngles,
                ref _lookVelocity,
                lookSmoothTime,
                Mathf.Infinity,
                Time.unscaledDeltaTime);
        }

        private void FireHitscan()
        {
            OnPulseFired?.Invoke();
            Ray ray = _viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 tracerEnd = ray.origin + ray.direction * hitRange;

            if (Physics.Raycast(ray, out RaycastHit hit, hitRange, hitLayers, QueryTriggerInteraction.Ignore))
            {
                tracerEnd = hit.point;
                Debug.Log($"Hitscan hit {hit.collider.gameObject.name} at {hit.distance:F1}m.", hit.collider.gameObject);
                hit.collider.GetComponent<TargetEntity>()?.OnPulseHit(hit.point);
            }

            Debug.DrawLine(ray.origin, tracerEnd, Color.cyan, tracerDuration);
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