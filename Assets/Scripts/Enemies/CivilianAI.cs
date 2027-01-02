using Breach.Player;
using UnityEngine;

namespace Breach.Enemies
{
    // Civilians raise their hands, cower when the player is close and edge away.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Actor))]
    public sealed class CivilianAI : MonoBehaviour
    {
        private Actor _actor;
        private PlayerController _player;

        private void Awake()
        {
            _actor = GetComponent<Actor>();
        }

        public void Prepare(PlayerController player)
        {
            _player = player;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_player == null || !_actor.IsAlive || _actor.IsStunned || dt <= 0f)
            {
                return;
            }

            Vector3 toPlayer = _player.transform.position - transform.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            _actor.Rig.Current = distance < 4f ? CharacterRig.Pose.Crouch : CharacterRig.Pose.HandsUp;
            if (distance < 10f && toPlayer.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(toPlayer), 180f * dt);
            }

            if (distance < 2.5f)
            {
                _actor.Walk(-toPlayer.normalized * 1.4f, dt);
            }
        }
    }
}
