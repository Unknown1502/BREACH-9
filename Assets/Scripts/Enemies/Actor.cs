using System;
using Breach.Core;
using Breach.Feedback;
using Breach.Gameplay;
using Breach.VFX;
using UnityEngine;

namespace Breach.Enemies
{
    public enum Faction
    {
        Hostile,
        Civilian,
        Decoy
    }

    public enum DamageSource
    {
        Bullet,
        Kick,
        Prop,
        Collision
    }

    public struct DamageInfo
    {
        public float Amount;
        public Vector3 Point;
        public Vector3 Force;
        public DamageSource Source;
        public bool Headshot;

        // Kicks, thrown furniture, collisions and head shots are what break an enemy's attack.
        public bool IsHeavy { get { return Source != DamageSource.Bullet || Headshot; } }

        public DamageInfo(float amount, Vector3 point, Vector3 force, DamageSource source, bool headshot)
        {
            Amount = amount;
            Point = point;
            Force = force;
            Source = source;
            Headshot = headshot;
        }
    }

    // Health, exactly-once death, knockback, knockdown and body-to-body chain hits.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class Actor : MonoBehaviour
    {
        private const float ChainSpeed = 4f;
        private const float ChainDamage = 35f;
        private const float WallSlamSpeed = 6.5f;
        private const float WallSlamDamage = 20f;

        [SerializeField] private Faction faction = Faction.Hostile;
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Range(0.1f, 1.5f)] private float knockbackScale = 1f;
        [SerializeField, Min(1f)] private float headshotMultiplier = 3f;
        [SerializeField, Min(0f)] private float bulletStun = 0.16f;
        // Planar knockback speed from a kick or prop that puts this character on the floor.
        [SerializeField, Min(0f)] private float knockdownSpeed = 5f;
        [SerializeField] private CharacterRig rig;

        private CharacterController _body;
        private Vector3 _knockback;
        private Actor _lastChained;
        private float _stun;
        private float _verticalVelocity;
        private bool _slammed;

        public event Action<Actor, DamageInfo> OnDamaged;
        public event Action<Actor, DamageInfo> OnDied;

        public Faction Faction { get { return faction; } }
        public float Health { get; private set; }
        public float MaxHealth { get { return maxHealth; } }
        public bool IsAlive { get; private set; }
        public bool Vulnerable { get; set; }
        public bool IsStunned { get { return _stun > 0f; } }
        public float KnockbackSpeed { get { return _knockback.magnitude; } }
        public CharacterRig Rig { get { return rig; } }
        public string DisplayName { get; private set; }

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            EnemyAI enemy = GetComponent<EnemyAI>();
            DisplayName = enemy != null ? enemy.Kind.ToString().ToUpperInvariant() : faction.ToString().ToUpperInvariant();
        }

        public void Spawn(Vector3 position, Quaternion rotation)
        {
            if (_body == null)
            {
                _body = GetComponent<CharacterController>();
            }

            gameObject.SetActive(true);
            _body.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _body.enabled = true;
            Health = maxHealth;
            IsAlive = true;
            Vulnerable = true;
            _knockback = Vector3.zero;
            _lastChained = null;
            _stun = 0f;
            _verticalVelocity = 0f;
            _slammed = false;
            if (rig != null)
            {
                rig.ResetPose();
            }
        }

        // Put a living character somewhere else, just as it is.
        public void MoveTo(Vector3 position)
        {
            _body.enabled = false;
            transform.position = position;
            _body.enabled = IsAlive;
        }

        public void Despawn()
        {
            IsAlive = false;
            Vulnerable = false;
            _knockback = Vector3.zero;
            _stun = 0f;
            gameObject.SetActive(false);
        }

        public bool ApplyDamage(DamageInfo info)
        {
            if (!IsAlive || !Vulnerable || info.Amount <= 0f)
            {
                return false;
            }

            if (info.Headshot)
            {
                info.Amount *= headshotMultiplier;
            }

            Health -= info.Amount;
            Push(info.Force, info.Source);
            if (rig != null)
            {
                rig.Hit(transform.InverseTransformDirection(info.Force).normalized);
            }

            Sfx.PlayAt(faction == Faction.Decoy ? AudioCue.Impact : AudioCue.EnemyHurt, info.Point);
            if (VFXPool.Instance != null)
            {
                Color color = faction == Faction.Decoy ? new Color(0.2f, 0.9f, 1f) : new Color(0.55f, 0.02f, 0.03f);
                VFXPool.Instance.Burst(info.Point, -info.Force.normalized, color, info.Headshot ? 14 : 8, 2.6f, 0.035f);
            }

            Action<Actor, DamageInfo> damaged = OnDamaged;
            if (damaged != null)
            {
                damaged(this, info);
            }

            // Civilians and decoys are penalised once, then stop taking hits.
            if (faction != Faction.Hostile)
            {
                Vulnerable = false;
                if (faction == Faction.Decoy)
                {
                    Despawn();
                }
                else if (rig != null)
                {
                    rig.KnockDown(2.5f);
                    _stun = 2.5f;
                }

                return true;
            }

            if (Health <= 0f)
            {
                Die(info);
            }

            return true;
        }

        // Planar movement from AI. Gravity and knockback are handled here.
        public void Walk(Vector3 velocity, float dt)
        {
            if (_body == null || !_body.enabled || !IsAlive)
            {
                return;
            }

            _body.Move(new Vector3(velocity.x, _verticalVelocity, velocity.z) * dt);
        }

        private void Die(DamageInfo info)
        {
            IsAlive = false;
            Vulnerable = false;
            _stun = 0f;
            _knockback = Vector3.zero;
            // Corpses must not block bullets, kicks or movement: the ragdoll moves to its own layer.
            _body.enabled = false;
            if (rig != null)
            {
                rig.Die(info.Point, info.Force, info.Source == DamageSource.Bullet ? (info.Headshot ? 3f : 2.4f) : 4.5f);
            }

            Sfx.PlayAt(AudioCue.EnemyDeath, transform.position + Vector3.up * 1.4f);

            Action<Actor, DamageInfo> died = OnDied;
            if (died != null)
            {
                died(this, info);
            }
        }

        // Walking into loose furniture pushes it aside.
        private void Shove(ControllerColliderHit hit)
        {
            Rigidbody body = hit.collider.attachedRigidbody;
            if (!IsAlive || body == null || body.isKinematic || hit.moveDirection.y < -0.3f)
            {
                return;
            }

            Vector3 away = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            body.velocity = away.normalized * 3f + Vector3.up * body.velocity.y;
        }

        private void Push(Vector3 force, DamageSource source)
        {
            Vector3 planar = new Vector3(force.x, 0f, force.z) * knockbackScale;
            _knockback += planar;
            _slammed = false;
            _lastChained = null;
            float strength = planar.magnitude;
            if (source != DamageSource.Bullet && strength >= knockdownSpeed)
            {
                _stun = Mathf.Max(_stun, 1.5f);
                if (rig != null)
                {
                    rig.KnockDown(_stun);
                }
            }
            else
            {
                _stun = Mathf.Max(_stun, source == DamageSource.Bullet ? bulletStun : 0.6f * knockbackScale);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _stun = Mathf.Max(0f, _stun - dt);
            if (_body == null || !_body.enabled || dt <= 0f)
            {
                return;
            }

            _verticalVelocity = _body.isGrounded ? -1f : _verticalVelocity - 16f * dt;
            if (_knockback.sqrMagnitude > 0.01f || !_body.isGrounded)
            {
                _body.Move((_knockback + Vector3.up * _verticalVelocity) * dt);
                _knockback = Vector3.MoveTowards(_knockback, Vector3.zero, 16f * dt);
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            float speed = _knockback.magnitude;
            if (speed < ChainSpeed)
            {
                Shove(hit);
                return;
            }

            Actor other = hit.collider.GetComponentInParent<Actor>();
            if (other != null && other != this)
            {
                if (other != _lastChained)
                {
                    _lastChained = other;
                    other._lastChained = this;
                    Vector3 carried = _knockback * 0.8f;
                    other.ApplyDamage(new DamageInfo(ChainDamage, hit.point, carried, DamageSource.Collision, false));
                    _knockback *= 0.45f;
                }

                return;
            }

            PhysicsProp prop = hit.collider.GetComponentInParent<PhysicsProp>();
            if (prop != null)
            {
                prop.Launch(_knockback * 0.8f + Vector3.up * 2f);
                return;
            }

            if (!_slammed && speed >= WallSlamSpeed && Mathf.Abs(hit.normal.y) < 0.4f)
            {
                _slammed = true;
                Vector3 bounce = hit.normal * 1.5f;
                _knockback = Vector3.zero;
                ApplyDamage(new DamageInfo(WallSlamDamage, hit.point, bounce, DamageSource.Collision, false));
            }
        }
    }
}
