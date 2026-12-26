using System;
using UnityEngine;

namespace Breach.Gameplay
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class TargetEntity : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private TargetType targetType = TargetType.HostileDrone;
        [SerializeField] private Renderer[] targetRenderers;
        [SerializeField] private Collider[] targetColliders;
        [SerializeField] private Color hostileColor = new Color(1f, 0.04f, 0.02f, 1f);
        [SerializeField] private Color friendlyColor = new Color(0.02f, 0.35f, 1f, 1f);
        [SerializeField] private Color decoyColor = new Color(1f, 0.62f, 0.02f, 1f);
        [SerializeField] private Color coreColor = new Color(0.02f, 1f, 1f, 1f);
        [SerializeField, Min(0f)] private float coreEmissionIntensity = 1.5f;
        [SerializeField, Min(0f)] private float friendlyFlashDuration = 0.2f;
        [SerializeField, Min(0f)] private float decoyFlickerFrequency = 7f;

        public event Action<TargetType, bool, long> OnTargetResolved;
        public event Action<TargetType> OnTargetPenalty;

        public TargetType Type => targetType;
        public bool IsRoomActive => _roomActive;
        public Vector3 LastImpactPosition { get; private set; }

        private bool[] _initialRendererEnabled;
        private bool[] _initialColliderEnabled;
        private MaterialPropertyBlock _propertyBlock;
        private int _colorPropertyId = ColorId;
        private float _feedbackTimeRemaining;
        private float _flickerOffset;
        private double _activationRealtime;
        private bool _roomActive;
        private bool _resolved;
        private bool _coreUnlocked;
        private bool _initialized;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            if (!_roomActive)
            {
                return;
            }

            if (_feedbackTimeRemaining > 0f)
            {
                _feedbackTimeRemaining = Mathf.Max(0f, _feedbackTimeRemaining - Time.unscaledDeltaTime);
                if (_feedbackTimeRemaining <= 0f)
                {
                    ApplyTypeColor();
                }
            }

            if (targetType == TargetType.HoloDecoy && !_resolved)
            {
                float shimmer = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * decoyFlickerFrequency + _flickerOffset);
                ApplyColor(decoyColor * shimmer);
            }
        }

        public void ConfigureForRoom(TargetType type, double activationRealtime, bool coreUnlocked)
        {
            EnsureInitialized();
            ResetTarget();

            targetType = type;
            _activationRealtime = activationRealtime;
            _coreUnlocked = type != TargetType.DataCore || coreUnlocked;
            _resolved = false;
            _roomActive = true;
            _feedbackTimeRemaining = 0f;
            _flickerOffset = GetInstanceID() * 0.173f;

            gameObject.SetActive(true);
            RestoreComponentStates();
            ApplyTypeColor();
        }

        public void SetCoreUnlocked(bool unlocked)
        {
            if (_roomActive && targetType == TargetType.DataCore)
            {
                _coreUnlocked = unlocked;
            }
        }

        public void SetInteractionsEnabled(bool isEnabled)
        {
            EnsureInitialized();
            for (int i = 0; i < targetColliders.Length; i++)
            {
                if (targetColliders[i] != null)
                {
                    targetColliders[i].enabled = isEnabled && _initialColliderEnabled[i];
                }
            }
        }

        public void OnPulseHit()
        {
            OnPulseHit(transform.position);
        }

        public void OnPulseHit(Vector3 impactPosition)
        {
            if (!_roomActive || _resolved ||
                (targetType == TargetType.DataCore && !_coreUnlocked))
            {
                return;
            }

            _resolved = true;
            LastImpactPosition = impactPosition;
            switch (targetType)
            {
                case TargetType.HostileDrone:
                    DisableTarget();
                    long reactionMs = RoomState.ReactionMilliseconds(
                        _activationRealtime,
                        Time.realtimeSinceStartupAsDouble);
                    OnTargetResolved?.Invoke(targetType, true, reactionMs);
                    break;
                case TargetType.FriendlyUnit:
                    _feedbackTimeRemaining = friendlyFlashDuration;
                    if (_feedbackTimeRemaining > 0f)
                    {
                        ApplyColor(Color.red);
                    }
                    else
                    {
                        ApplyTypeColor();
                    }
                    OnTargetResolved?.Invoke(targetType, false, 0L);
                    OnTargetPenalty?.Invoke(targetType);
                    break;
                case TargetType.HoloDecoy:
                    ApplyTypeColor();
                    OnTargetResolved?.Invoke(targetType, false, 0L);
                    OnTargetPenalty?.Invoke(targetType);
                    break;
                case TargetType.DataCore:
                    SetInteractionsEnabled(false);
                    ApplyColor(coreColor * 1.2f);
                    OnTargetResolved?.Invoke(targetType, true, 0L);
                    break;
            }
        }

        public void ResetTarget()
        {
            EnsureInitialized();
            _roomActive = false;
            _resolved = false;
            _coreUnlocked = false;
            _feedbackTimeRemaining = 0f;
            _activationRealtime = 0d;
            LastImpactPosition = Vector3.zero;

            for (int i = 0; i < targetRenderers.Length; i++)
            {
                if (targetRenderers[i] != null)
                {
                    targetRenderers[i].SetPropertyBlock(null);
                    targetRenderers[i].enabled = _initialRendererEnabled[i];
                }
            }

            RestoreComponentStates();
            gameObject.SetActive(false);
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            if (targetRenderers == null || targetRenderers.Length == 0)
            {
                targetRenderers = GetComponentsInChildren<Renderer>(true);
            }

            if (targetColliders == null || targetColliders.Length == 0)
            {
                targetColliders = GetComponentsInChildren<Collider>(true);
            }

            _initialRendererEnabled = new bool[targetRenderers.Length];
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer targetRenderer = targetRenderers[i];
                if (targetRenderer == null)
                {
                    continue;
                }

                _initialRendererEnabled[i] = targetRenderer.enabled;
                Material sharedMaterial = targetRenderer.sharedMaterial;
                if (sharedMaterial != null && sharedMaterial.HasProperty(BaseColorId))
                {
                    _colorPropertyId = BaseColorId;
                }
            }

            _initialColliderEnabled = new bool[targetColliders.Length];
            for (int i = 0; i < targetColliders.Length; i++)
            {
                if (targetColliders[i] != null)
                {
                    _initialColliderEnabled[i] = targetColliders[i].enabled;
                }
            }

            _propertyBlock = new MaterialPropertyBlock();
            _initialized = true;
        }

        private void RestoreComponentStates()
        {
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                if (targetRenderers[i] != null)
                {
                    targetRenderers[i].enabled = _initialRendererEnabled[i];
                }
            }

            for (int i = 0; i < targetColliders.Length; i++)
            {
                if (targetColliders[i] != null)
                {
                    targetColliders[i].enabled = _initialColliderEnabled[i];
                }
            }
        }

        private void DisableTarget()
        {
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                if (targetRenderers[i] != null)
                {
                    targetRenderers[i].enabled = false;
                }
            }

            SetInteractionsEnabled(false);
        }

        private void ApplyTypeColor()
        {
            Color typeColor;
            switch (targetType)
            {
                case TargetType.HostileDrone:
                    typeColor = hostileColor;
                    break;
                case TargetType.FriendlyUnit:
                    typeColor = friendlyColor;
                    break;
                case TargetType.HoloDecoy:
                    typeColor = decoyColor;
                    break;
                case TargetType.DataCore:
                    typeColor = coreColor;
                    break;
                default:
                    typeColor = Color.white;
                    break;
            }

            ApplyColor(typeColor);
        }

        private void ApplyColor(Color color)
        {
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer targetRenderer = targetRenderers[i];
                if (targetRenderer == null)
                {
                    continue;
                }

                targetRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(_colorPropertyId, color);

                Material sharedMaterial = targetRenderer.sharedMaterial;
                if (sharedMaterial != null && sharedMaterial.HasProperty(EmissionColorId))
                {
                    Color emission = targetType == TargetType.DataCore ? color * coreEmissionIntensity : Color.black;
                    _propertyBlock.SetColor(EmissionColorId, emission);
                }

                targetRenderer.SetPropertyBlock(_propertyBlock);
            }
        }
    }
}