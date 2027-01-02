using System;
using UnityEngine;

namespace Breach.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float regenDelay = 3.5f;
        [SerializeField, Min(0f)] private float regenPerSecond = 14f;

        private float _sinceDamage;

        public event Action<float, Vector3> OnDamaged;
        public event Action OnKnockedOut;

        public float Health { get; private set; }
        public float Normalized { get { return Health / maxHealth; } }
        public bool Invulnerable { get; set; }

        private void Awake()
        {
            ResetHealth();
        }

        private void Update()
        {
            _sinceDamage += Time.deltaTime;
            if (Health > 0f && _sinceDamage >= regenDelay)
            {
                Health = Mathf.Min(maxHealth, Health + regenPerSecond * Time.deltaTime);
            }
        }

        public bool TakeDamage(float amount, Vector3 from)
        {
            if (Invulnerable || Health <= 0f || amount <= 0f)
            {
                return false;
            }

            Health = Mathf.Max(0f, Health - amount);
            _sinceDamage = 0f;
            Action<float, Vector3> damaged = OnDamaged;
            if (damaged != null)
            {
                damaged(amount, from);
            }

            if (Health <= 0f && OnKnockedOut != null)
            {
                OnKnockedOut();
            }

            return true;
        }

        public void ResetHealth()
        {
            Health = maxHealth;
            _sinceDamage = 0f;
        }
    }
}
