using UnityEngine;

namespace Breach.Enemies
{
    // What a character's body is doing. A skinned character hands that to HumanoidBody, which plays
    // clips; the jointed primitive characters have no clips and are posed here in code. Knockdowns
    // tilt the whole body in both, and death ends in physics.
    [DisallowMultipleComponent]
    public sealed class CharacterRig : MonoBehaviour
    {
        // What the AI asks for.
        public enum Pose
        {
            Idle,
            Aim,
            Windup,
            Strike,
            Crouch,
            HandsUp,
            Reload,
            Charge,
            Rush
        }

        // What the body is actually doing, after damage reactions and movement.
        public enum AnimState
        {
            Idle,
            Walk,
            Run,
            Aim,
            Fire,
            Reload,
            Windup,
            Strike,
            Charge,
            Rush,
            Crouch,
            HandsUp,
            Hit,
            Stagger,
            Knockback,
            Fall,
            Death
        }

        private const float HitSeconds = 0.25f;
        private const float FireSeconds = 0.16f;
        private const float FlashSeconds = 0.07f;
        private const float RunSpeed = 3.2f;
        // How long a shot humanoid plays its death clip before the ragdoll takes it.
        private const float DeathClipSeconds = 0.22f;
        // Downward speed given to the trunk when the clip hands over.
        private const float SlumpSpeed = 1.6f;
        // Death impulses at or above this (kicks, furniture, collisions) throw the body at once.
        private const float HeavyDeathPower = 4f;
        // Forward tip of a charging trunk, and of one sprinting faster than a gunman ever moves.
        private const float RushLean = 22f;
        private const float SprintLean = 14f;

        [SerializeField] private Transform body;
        [SerializeField] private Transform torso;
        [SerializeField] private Transform head;
        [SerializeField] private Transform armLeft;
        [SerializeField] private Transform armRight;
        [SerializeField] private Transform elbowLeft;
        [SerializeField] private Transform elbowRight;
        [SerializeField] private Transform legLeft;
        [SerializeField] private Transform legRight;
        [SerializeField] private Transform kneeLeft;
        [SerializeField] private Transform kneeRight;
        [SerializeField] private Transform muzzle;
        [SerializeField] private Ragdoll ragdoll;
        [SerializeField] private Material flashMaterial;
        // Set only on skinned characters; the joint fields above are then empty.
        [SerializeField] private HumanoidBody humanoid;

        private Renderer[] _renderers;
        private Material[][] _materials;
        private Material[][] _flashes;
        private Vector3 _deathPoint;
        private Vector3 _deathForce;
        private float _deathPower;
        private float _handoff;
        private bool _clipPlayed;
        private float _lean;
        private float _pitch;
        private Vector3 _bodyRest;
        private Vector3 _lastPosition;
        private Vector3 _hitDirection;
        private float _phase;
        private float _speed;
        private float _hit;
        private float _fire;
        private float _stagger;
        private float _flash;
        private float _down;
        private float _fall;
        private float _drop;
        private bool _dead;
        private bool _cached;

        public Pose Current { get; set; }
        public AnimState State { get; private set; }
        public Transform Muzzle { get { return muzzle; } }
        public Ragdoll Ragdoll { get { return ragdoll; } }
        public bool IsDown { get { return _down > 0f; } }
        public bool IsDead { get { return _dead; } }
        public bool IsFlashing { get { return _flash > 0f; } }

        private void Awake()
        {
            Cache();
        }

        public void ResetPose()
        {
            Cache();
            SetFlash(false);
            if (ragdoll != null)
            {
                ragdoll.Restore();
            }

            if (humanoid != null)
            {
                humanoid.Restore();
            }

            _handoff = 0f;
            _clipPlayed = false;
            _lean = 0f;
            _pitch = 0f;
            Current = Pose.Idle;
            State = AnimState.Idle;
            _dead = false;
            _down = 0f;
            _fall = 0f;
            _drop = 0f;
            _hit = 0f;
            _fire = 0f;
            _stagger = 0f;
            _flash = 0f;
            _speed = 0f;
            _lastPosition = transform.position;
            body.localPosition = _bodyRest;
            body.localRotation = Quaternion.identity;
        }

        // Reaction to being struck: a jolt away from the blow and a brief white flash.
        public void Hit(Vector3 localDirection)
        {
            _hit = HitSeconds;
            _hitDirection = localDirection;
            _flash = FlashSeconds;
            SetFlash(true);
            if (humanoid != null)
            {
                humanoid.Hit();
            }
        }

        public void Fire()
        {
            _fire = FireSeconds;
            if (humanoid != null)
            {
                humanoid.Fired();
            }
        }

        public void Stagger(float duration)
        {
            _stagger = Mathf.Max(_stagger, duration);
        }

        public void KnockDown(float duration)
        {
            _down = Mathf.Max(_down, duration);
        }

        public void Die(Vector3 point, Vector3 force, float power)
        {
            if (_dead)
            {
                return;
            }

            _dead = true;
            State = AnimState.Death;
            _deathPoint = point;
            _deathForce = force;
            _deathPower = power;

            // A shot body crumples through the start of the death clip first. One that is already
            // on the floor, or that was kicked or crushed, goes straight to physics.
            if (humanoid != null && _fall < 0.3f && power < HeavyDeathPower)
            {
                _handoff = DeathClipSeconds;
                _clipPlayed = true;
                humanoid.PlayDeath();
                if (ragdoll != null)
                {
                    ragdoll.Disarm();
                }

                return;
            }

            LetGo();
        }

        private void LetGo()
        {
            bool fromClip = _clipPlayed;
            _clipPlayed = false;
            _handoff = 0f;
            if (humanoid != null)
            {
                humanoid.Release();
            }

            if (ragdoll != null)
            {
                ragdoll.Activate(_deathPoint, _deathForce, _deathPower);
                if (fromClip)
                {
                    ragdoll.Slump(SlumpSpeed);
                }
            }
        }

        private void Cache()
        {
            if (_cached)
            {
                return;
            }

            _cached = true;
            _bodyRest = body.localPosition;
            // Body meshes only: the gunman's aiming line is a renderer too.
            var found = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                {
                    found.Add(renderer);
                }
            }

            _renderers = found.ToArray();
            _materials = new Material[_renderers.Length][];
            _flashes = new Material[_renderers.Length][];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _materials[i] = _renderers[i].sharedMaterials;
                _flashes[i] = new Material[_materials[i].Length];
                for (int m = 0; m < _flashes[i].Length; m++)
                {
                    _flashes[i][m] = flashMaterial;
                }
            }
        }

        // Swaps shared materials, so no per-character material instances are ever created.
        private void SetFlash(bool on)
        {
            if (flashMaterial == null || _renderers == null)
            {
                return;
            }

            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].sharedMaterials = on ? _flashes[i] : _materials[i];
            }
        }

        private void LateUpdate()
        {
            if (_flash > 0f)
            {
                _flash -= Time.unscaledDeltaTime;
                if (_flash <= 0f)
                {
                    SetFlash(false);
                }
            }

            float dt = Time.deltaTime;
            if (_handoff > 0f && dt > 0f)
            {
                _handoff -= dt;
                if (_handoff <= 0f)
                {
                    LetGo();
                }
                else
                {
                    humanoid.Dying(dt);
                }
            }

            // A dead body belongs to the death clip and then the ragdoll.
            if (dt <= 0f || _dead)
            {
                // Held through a hit stop, or the trunk would snap upright for those frames.
                if (!_dead && humanoid != null)
                {
                    humanoid.Lean(_pitch);
                }

                return;
            }

            Vector3 moved = transform.position - _lastPosition;
            moved.y = 0f;
            _lastPosition = transform.position;
            _speed = Mathf.Lerp(_speed, Mathf.Min(9f, moved.magnitude / dt), 1f - Mathf.Exp(-12f * dt));
            _hit = Mathf.Max(0f, _hit - dt);
            _fire = Mathf.Max(0f, _fire - dt);
            _stagger = Mathf.Max(0f, _stagger - dt);
            _down = Mathf.Max(0f, _down - dt);
            State = Resolve();

            // Get up over the last third of a second.
            float wanted = Mathf.Clamp01(_down / 0.35f);
            _fall = Mathf.MoveTowards(_fall, wanted, dt * (wanted > _fall ? 4.5f : 2.5f));
            float eased = _fall * _fall * (3f - 2f * _fall);
            if (humanoid != null)
            {
                Animate(moved, eased, dt);
                return;
            }

            body.localRotation = Quaternion.Euler(-86f * eased, 0f, 0f);

            bool limp = _fall > 0.05f;
            float stride = limp ? 0f : Mathf.Clamp01(_speed / 2f);
            float run = Mathf.Clamp01((_speed - 2f) / 3f);
            _phase += _speed * dt * Mathf.Lerp(3.4f, 2.4f, run);
            float swing = Mathf.Sin(_phase) * Mathf.Lerp(26f, 52f, run) * stride;
            float breathe = Mathf.Sin(Time.time * 2.2f) * 1.5f;

            float torsoPitch = (limp ? 0f : run * 16f) + breathe * 0.5f;
            float torsoRoll = 0f;
            float torsoYaw = -swing * 0.12f;
            Vector3 armL = new Vector3(-swing * 0.9f, 0f, -7f);
            Vector3 armR = new Vector3(swing * 0.9f, 0f, 7f);
            float elbowL = -14f - stride * 20f - run * 45f;
            float elbowR = -14f - stride * 20f - run * 45f;
            float legL = swing;
            float legR = -swing;
            float kneeL = Mathf.Max(0f, -Mathf.Sin(_phase - 0.9f)) * Mathf.Lerp(45f, 80f, run) * stride;
            float kneeR = Mathf.Max(0f, Mathf.Sin(_phase - 0.9f)) * Mathf.Lerp(45f, 80f, run) * stride;
            float drop = Mathf.Abs(Mathf.Cos(_phase)) * Mathf.Lerp(0.03f, 0.07f, run) * stride;

            if (limp)
            {
                armL = new Vector3(20f, 0f, -60f);
                armR = new Vector3(20f, 0f, 60f);
                elbowL = -35f;
                elbowR = -20f;
                legL = -22f;
                legR = 8f;
                kneeL = 40f;
                kneeR = 12f;
            }
            else if (_stagger > 0f)
            {
                float wobble = Mathf.Sin(Time.time * 17f);
                torsoPitch -= 26f;
                torsoRoll = wobble * 10f;
                armL = new Vector3(-35f + wobble * 25f, 0f, -55f);
                armR = new Vector3(-35f - wobble * 25f, 0f, 55f);
                elbowL = -30f;
                elbowR = -30f;
                legL = -28f;
                legR = 20f;
                kneeL = 30f;
                kneeR = 14f;
                drop += 0.08f;
            }
            else
            {
                switch (Current)
                {
                    case Pose.Aim:
                        armR = new Vector3(-88f, -4f, 0f);
                        armL = new Vector3(-72f, 30f, 0f);
                        elbowR = -2f;
                        elbowL = -28f;
                        torsoYaw = -10f;
                        break;
                    case Pose.Windup:
                        armR = new Vector3(-165f, 0f, 20f);
                        elbowR = -75f;
                        armL = new Vector3(-45f, 0f, -20f);
                        torsoPitch -= 14f;
                        torsoYaw = 22f;
                        break;
                    case Pose.Strike:
                        armR = new Vector3(-55f, -25f, 0f);
                        elbowR = -12f;
                        torsoPitch += 26f;
                        torsoYaw = -24f;
                        break;
                    case Pose.Charge:
                        // Hunched, arms cocked back, pawing the floor.
                        torsoPitch += 34f;
                        // Elbows flared wide, so the wind-up reads from straight ahead.
                        armL = new Vector3(20f, 0f, -72f);
                        armR = new Vector3(20f, 0f, 72f);
                        elbowL = -95f;
                        elbowR = -95f;
                        legL = -30f;
                        kneeL = 55f;
                        legR = 18f + Mathf.Sin(Time.time * 15f) * 26f;
                        kneeR = 30f;
                        drop += 0.14f;
                        break;
                    case Pose.Rush:
                        torsoPitch += 30f;
                        armL = new Vector3(-55f, 0f, -35f);
                        armR = new Vector3(-55f, 0f, 35f);
                        elbowL = -70f;
                        elbowR = -70f;
                        break;
                    case Pose.Crouch:
                        drop += 0.42f;
                        legL = -72f;
                        legR = -35f;
                        kneeL = 105f;
                        kneeR = 95f;
                        torsoPitch += 18f;
                        armR = new Vector3(-40f, 0f, 5f);
                        elbowR = -70f;
                        break;
                    case Pose.HandsUp:
                        armL = new Vector3(-10f, 0f, -150f);
                        armR = new Vector3(-10f, 0f, 150f);
                        elbowL = -25f;
                        elbowR = -25f;
                        break;
                    case Pose.Reload:
                        armR = new Vector3(-48f, -8f, 0f);
                        elbowR = -55f;
                        armL = new Vector3(-52f + Mathf.Sin(Time.time * 11f) * 8f, 36f, 0f);
                        elbowL = -80f;
                        torsoPitch += 12f;
                        break;
                }

                if (_fire > 0f)
                {
                    float kick = _fire / FireSeconds;
                    armR.x -= 26f * kick;
                    elbowR -= 18f * kick;
                    torsoPitch -= 7f * kick;
                }
            }

            float jolt = _hit / HitSeconds;
            if (!limp && jolt > 0f)
            {
                // Negative pitch leans back, away from a shot taken on the front.
                torsoPitch += _hitDirection.z * 30f * jolt;
                torsoRoll += -_hitDirection.x * 24f * jolt;
                torsoYaw += _hitDirection.x * 20f * jolt;
            }

            _drop = Mathf.Lerp(_drop, drop, 1f - Mathf.Exp(-14f * dt));
            body.localPosition = _bodyRest + Vector3.up * (0.16f * eased - _drop);

            // Reactions snap in quickly; everything else eases.
            float blend = 1f - Mathf.Exp((jolt > 0f || _fire > 0f ? -30f : -14f) * dt);
            Blend(torso, new Vector3(torsoPitch, torsoYaw, torsoRoll), blend);
            Blend(head, new Vector3(-torsoPitch * 0.6f + (jolt > 0f ? _hitDirection.z * 22f * jolt : 0f),
                -torsoYaw, 0f), blend);
            Blend(armLeft, armL, blend);
            Blend(armRight, armR, blend);
            Blend(elbowLeft, new Vector3(elbowL, 0f, 0f), blend);
            Blend(elbowRight, new Vector3(elbowR, 0f, 0f), blend);
            Blend(legLeft, new Vector3(legL, 0f, 0f), blend);
            Blend(legRight, new Vector3(legR, 0f, 0f), blend);
            Blend(kneeLeft, new Vector3(kneeL, 0f, 0f), blend);
            Blend(kneeRight, new Vector3(kneeR, 0f, 0f), blend);
        }

        // The clips do the limbs; code only tips the whole body for knockdowns, staggers and speed.
        private void Animate(Vector3 moved, float eased, float dt)
        {
            _lean = Mathf.MoveTowards(_lean, _stagger > 0f && eased <= 0f ? 1f : 0f, dt * 7f);
            float wobble = Mathf.Sin(Time.time * 17f);
            // The flinch clip is the same from every side, so the body also gives way from the blow.
            float jolt = eased > 0f ? 0f : _hit / HitSeconds;
            float tip = eased > 0f || _stagger > 0f ? 0f
                : Current == Pose.Rush ? RushLean
                : SprintLean * Mathf.Clamp01((_speed - 4f) / 2f);
            _pitch = Mathf.MoveTowards(_pitch, tip, dt * 90f);
            body.localRotation = Quaternion.Euler(
                -86f * eased - 11f * _lean + _hitDirection.z * 7f * jolt,
                0f,
                6f * wobble * _lean - _hitDirection.x * 6f * jolt);
            body.localPosition = _bodyRest + Vector3.up * (0.16f * eased);

            float forward = moved.sqrMagnitude > 1e-8f ? Vector3.Dot(moved.normalized, transform.forward) : 0f;
            humanoid.Drive(State, Current, _speed, forward, dt);
            humanoid.Lean(_pitch);
        }

        private AnimState Resolve()
        {
            if (_down > 0f)
            {
                return _speed > 1.5f ? AnimState.Knockback : AnimState.Fall;
            }

            if (_stagger > 0f) return AnimState.Stagger;
            if (_hit > 0f) return AnimState.Hit;
            if (_fire > 0f) return AnimState.Fire;

            switch (Current)
            {
                case Pose.Aim: return AnimState.Aim;
                case Pose.Reload: return AnimState.Reload;
                case Pose.Windup: return AnimState.Windup;
                case Pose.Strike: return AnimState.Strike;
                case Pose.Charge: return AnimState.Charge;
                case Pose.Rush: return AnimState.Rush;
                case Pose.Crouch: return AnimState.Crouch;
                case Pose.HandsUp: return AnimState.HandsUp;
            }

            if (_speed > RunSpeed) return AnimState.Run;
            return _speed > 0.25f ? AnimState.Walk : AnimState.Idle;
        }

        private static void Blend(Transform joint, Vector3 euler, float amount)
        {
            joint.localRotation = Quaternion.Slerp(joint.localRotation, Quaternion.Euler(euler), amount);
        }
    }
}
