using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using Breach.VFX;
using UnityEngine;

namespace Breach.Gameplay
{
    // A prop that can be kicked, carried and thrown. It only hurts while "armed" by a launch.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PhysicsProp : MonoBehaviour
    {
        private const float ArmedSeconds = 2.5f;
        private const float MinimumHurtSpeed = 4f;

        [SerializeField, Min(1f)] private float impactDamage = 60f;
        [SerializeField, Min(0f)] private float radius = 0.4f;
        [SerializeField] private Vector3 centerOffset;
        [SerializeField] private bool grabbable = true;
        [SerializeField] private bool breakable;
        [SerializeField] private Color debrisColor = new Color(0.4f, 0.22f, 0.1f);

        private readonly Collider[] _hits = new Collider[12];
        private readonly Actor[] _struck = new Actor[6];
        private Rigidbody _body;
        private Collider[] _colliders;
        private Transform _homeParent;
        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private Vector3 _homeScale;
        private Vector3 _lastVelocity;
        private float _armed;
        private int _struckCount;
        private bool _initialized;

        public bool Grabbable { get { return grabbable && isActiveAndEnabled && !IsHeld; } }
        public bool IsHeld { get; private set; }
        public bool IsBroken { get { return breakable && !gameObject.activeSelf; } }
        public Vector3 Center { get { return transform.TransformPoint(centerOffset); } }

        private void Awake()
        {
            Initialize();
        }

        private void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _body = GetComponent<Rigidbody>();
            _colliders = GetComponentsInChildren<Collider>(true);
            _homeParent = transform.parent;
            _homePosition = transform.localPosition;
            _homeRotation = transform.localRotation;
            _homeScale = transform.localScale;
            _initialized = true;
        }

        public void ResetProp(Vector3 offset)
        {
            Initialize();
            IsHeld = false;
            transform.SetParent(_homeParent, false);
            transform.localPosition = _homePosition + offset;
            transform.localRotation = _homeRotation;
            transform.localScale = _homeScale;
            SetColliders(true);
            gameObject.SetActive(true);
            _body.isKinematic = false;
            _body.velocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _armed = 0f;
            _struckCount = 0;
        }

        public void PickUp(Transform anchor)
        {
            Initialize();
            IsHeld = true;
            _armed = 0f;
            _body.isKinematic = true;
            SetColliders(false);
            transform.SetParent(anchor, false);
            transform.localScale = _homeScale * 0.45f;
            transform.localRotation = Quaternion.Euler(-10f, 25f, 8f);
            transform.localPosition = -(transform.localRotation * Vector3.Scale(centerOffset, transform.localScale));
        }

        public void Release(Vector3 position)
        {
            IsHeld = false;
            transform.SetParent(_homeParent, true);
            transform.localScale = _homeScale;
            transform.position = position - transform.rotation * Vector3.Scale(centerOffset, transform.lossyScale);
            SetColliders(true);
            _body.isKinematic = false;
        }

        public void Launch(Vector3 velocity)
        {
            if (IsHeld || !gameObject.activeInHierarchy)
            {
                return;
            }

            _body.isKinematic = false;
            _body.velocity = velocity;
            _body.angularVelocity = Random.insideUnitSphere * 9f;
            _lastVelocity = velocity;
            _armed = ArmedSeconds;
            _struckCount = 0;
        }

        public void Shot(Vector3 point, Vector3 direction)
        {
            if (breakable)
            {
                Break();
                return;
            }

            _body.AddForceAtPosition(direction * 3f, point, ForceMode.Impulse);
        }

        private void FixedUpdate()
        {
            if (_armed <= 0f || IsHeld)
            {
                return;
            }

            _armed -= Time.fixedDeltaTime;
            Vector3 velocity = _body.velocity;
            float speed = Mathf.Max(velocity.magnitude, _lastVelocity.magnitude);
            _lastVelocity = velocity;
            if (speed < MinimumHurtSpeed)
            {
                _armed = velocity.magnitude < 1f ? 0f : _armed;
                return;
            }

            Vector3 center = Center;
            int count = Physics.OverlapCapsuleNonAlloc(center, center + velocity * Time.fixedDeltaTime * 1.5f,
                radius, _hits, 1 << GameLayers.Actor, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Actor actor = _hits[i].GetComponentInParent<Actor>();
                if (actor == null || AlreadyStruck(actor))
                {
                    continue;
                }

                if (_struckCount < _struck.Length)
                {
                    _struck[_struckCount++] = actor;
                }

                Vector3 direction = velocity.sqrMagnitude > 1f ? velocity.normalized : (actor.transform.position - center).normalized;
                float damage = impactDamage * Mathf.Clamp(speed / 10f, 0.6f, 1.4f);
                actor.ApplyDamage(new DamageInfo(damage, center, direction * Mathf.Min(10f, speed * 0.75f),
                    DamageSource.Prop, false));
                _body.velocity = velocity * 0.35f;
                if (breakable)
                {
                    Break();
                    return;
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            // Only a prop that was thrown or kicked: furniture settling on spawn stays quiet.
            if (_armed > 0f && collision.relativeVelocity.magnitude > 3f)
            {
                Sfx.PlayAt(AudioCue.PropImpact, Center);
            }

            if (breakable && _armed > 0f && collision.relativeVelocity.magnitude > 5f &&
                collision.collider.GetComponentInParent<Actor>() == null)
            {
                Break();
            }
        }

        private void Break()
        {
            if (!gameObject.activeSelf)
            {
                return;
            }

            Sfx.Play(AudioCue.Shatter);
            if (VFXPool.Instance != null)
            {
                VFXPool.Instance.Burst(Center, Vector3.up, debrisColor, 18, 3.5f, 0.05f);
            }

            _armed = 0f;
            gameObject.SetActive(false);
        }

        private bool AlreadyStruck(Actor actor)
        {
            for (int i = 0; i < _struckCount; i++)
            {
                if (_struck[i] == actor)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetColliders(bool enabled)
        {
            for (int i = 0; i < _colliders.Length; i++)
            {
                _colliders[i].enabled = enabled;
            }
        }
    }
}
