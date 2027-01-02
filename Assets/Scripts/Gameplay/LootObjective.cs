using System;
using Breach.Player;
using UnityEngine;

namespace Breach.Gameplay
{
    // Optional vault briefcase (the former DataCore). Walk up to it to grab it.
    [DisallowMultipleComponent]
    public sealed class LootObjective : MonoBehaviour
    {
        [SerializeField] private GameObject visual;
        [SerializeField, Min(0.5f)] private float pickupRadius = 1.6f;

        private PlayerController _player;
        private bool _available;

        public event Action<Vector3> OnSecured;

        private void Update()
        {
            if (!_available || _player == null || !_player.ControlsEnabled)
            {
                return;
            }

            Vector3 offset = _player.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude <= pickupRadius * pickupRadius)
            {
                _available = false;
                visual.SetActive(false);
                if (OnSecured != null)
                {
                    OnSecured(visual.transform.position);
                }
            }
        }

        public void Arm(PlayerController player)
        {
            _player = player;
            _available = true;
            visual.SetActive(true);
        }

        public void Disarm()
        {
            _available = false;
            visual.SetActive(true);
        }
    }
}
