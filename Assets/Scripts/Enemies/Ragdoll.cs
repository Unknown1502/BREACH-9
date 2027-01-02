using Breach.Core;
using UnityEngine;

namespace Breach.Enemies
{
    // The hit volumes on the joints double as the ragdoll: kinematic triggers while alive,
    // jointed physics bodies after death, restored when the pooled character respawns.
    [DisallowMultipleComponent]
    public sealed class Ragdoll : MonoBehaviour
    {
        private const float SettleSeconds = 3f;

        [SerializeField] private Rigidbody[] bodies;
        [SerializeField] private Collider[] volumes;

        private Vector3[] _restPosition;
        private Quaternion[] _restRotation;
        private float _settle;

        public bool IsActive { get; private set; }
        public Rigidbody[] Bodies { get { return bodies; } }

        private void Awake()
        {
            // Corpses collide with the room and furniture, never with the living or each other.
            Physics.IgnoreLayerCollision(GameLayers.Corpse, GameLayers.Corpse, true);
            Physics.IgnoreLayerCollision(GameLayers.Corpse, GameLayers.Actor, true);
            Physics.IgnoreLayerCollision(GameLayers.Corpse, GameLayers.Hitbox, true);
            Physics.IgnoreLayerCollision(GameLayers.Corpse, GameLayers.Player, true);

            _restPosition = new Vector3[bodies.Length];
            _restRotation = new Quaternion[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
            {
                _restPosition[i] = bodies[i].transform.localPosition;
                _restRotation[i] = bodies[i].transform.localRotation;
            }
        }

        // The dead stop blocking bullets at once, even while a death clip is still playing.
        public void Disarm()
        {
            for (int i = 0; i < volumes.Length; i++)
            {
                volumes[i].gameObject.layer = GameLayers.Corpse;
            }
        }

        // A body handed over mid-clip is still upright: push the trunk down so the knees give way.
        // The first two bodies are the hips and chest.
        public void Slump(float speed)
        {
            for (int i = 0; i < bodies.Length && i < 2; i++)
            {
                bodies[i].velocity += Vector3.down * speed;
            }
        }

        // Power is the speed in m/s given to the part that was struck.
        public void Activate(Vector3 point, Vector3 direction, float power)
        {
            IsActive = true;
            _settle = SettleSeconds;
            for (int i = 0; i < volumes.Length; i++)
            {
                volumes[i].isTrigger = false;
                volumes[i].gameObject.layer = GameLayers.Corpse;
            }

            Physics.SyncTransforms();
            Vector3 shove = new Vector3(direction.x, 0f, direction.z).normalized;
            int struck = 0;
            float nearest = float.MaxValue;
            for (int i = 0; i < bodies.Length; i++)
            {
                float distance = (volumes[i].bounds.center - point).sqrMagnitude;
                if (distance < nearest)
                {
                    nearest = distance;
                    struck = i;
                }

                bodies[i].isKinematic = false;
                bodies[i].velocity = shove * (power * 0.45f) + Vector3.up * (power * 0.1f);
                bodies[i].angularVelocity = Vector3.zero;
            }

            bodies[struck].velocity += shove * power + Vector3.up * (power * 0.3f);
        }

        public void Restore()
        {
            if (_restPosition == null)
            {
                return;
            }

            IsActive = false;
            _settle = 0f;
            for (int i = 0; i < bodies.Length; i++)
            {
                Freeze(bodies[i]);
                volumes[i].isTrigger = true;
                volumes[i].gameObject.layer = GameLayers.Hitbox;
                bodies[i].transform.localPosition = _restPosition[i];
                bodies[i].transform.localRotation = _restRotation[i];
            }
        }

        private void Update()
        {
            if (_settle <= 0f)
            {
                return;
            }

            _settle -= Time.deltaTime;
            if (_settle <= 0f)
            {
                // Stop simulating once the body has come to rest.
                for (int i = 0; i < bodies.Length; i++)
                {
                    Freeze(bodies[i]);
                }
            }
        }

        private static void Freeze(Rigidbody body)
        {
            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
        }
    }
}
