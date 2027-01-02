using UnityEngine;

namespace Breach.Enemies
{
    // Drives a skinned character's Animator from what CharacterRig says it is doing. Base layer:
    // legs and whole-body clips, melee attacks included. Arms: the pistol. React: flinches laid
    // over the top. Clips never move the character (root motion is off) and carry no animation events.
    [DisallowMultipleComponent]
    public sealed class HumanoidBody : MonoBehaviour
    {
        private const int Base = 0;
        private const int Arms = 1;
        private const int React = 2;
        // Longer than the rig's own reaction timers so the clips can be read: presentation only.
        private const float FireSeconds = 0.4f;
        private const float HitSeconds = 0.3f;
        private const float KickSeconds = 0.15f;

        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int Gait = Animator.StringToHash("Gait");
        private static readonly int Locomotion = Animator.StringToHash("Locomotion");
        private static readonly int Crouch = Animator.StringToHash("Crouch");
        private static readonly int Fall = Animator.StringToHash("Fall");
        private static readonly int Death = Animator.StringToHash("Death");
        private static readonly int Ready = Animator.StringToHash("Ready");
        private static readonly int Aim = Animator.StringToHash("Aim");
        private static readonly int Fire = Animator.StringToHash("Fire");
        private static readonly int Reload = Animator.StringToHash("Reload");
        private static readonly int None = Animator.StringToHash("None");
        private static readonly int Flinch = Animator.StringToHash("Hit");
        private static readonly int Stagger = Animator.StringToHash("Stagger");
        private static readonly int Windup = Animator.StringToHash("Windup");
        private static readonly int Strike = Animator.StringToHash("Strike");
        private static readonly int Charge = Animator.StringToHash("Charge");

        [SerializeField] private Animator animator;
        // A gunman raises the Arms layer; a melee fighter attacks on the Base layer instead.
        [SerializeField] private bool armed = true;
        // Where in the attack clip the wind-up ends and the strike picks up.
        [SerializeField] private float cockSeconds;

        private Transform _spine;
        private Quaternion _posed;
        private Quaternion _leaned;
        private Transform[] _bones;
        private Vector3[] _positions;
        private Quaternion[] _rotations;
        private int _base;
        private int _arms;
        private int _react;
        private float _fire;
        private float _hit;

        private void Awake()
        {
            Cache();
        }

        // A pooled character comes back standing, whatever state the ragdoll left its bones in.
        public void Restore()
        {
            Cache();
            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i].localPosition = _positions[i];
                _bones[i].localRotation = _rotations[i];
            }

            _fire = 0f;
            _hit = 0f;
            _leaned = default(Quaternion);
            _base = Locomotion;
            _arms = Ready;
            _react = None;
            animator.enabled = true;
            if (!animator.isActiveAndEnabled)
            {
                return;
            }

            animator.Rebind();
            animator.SetFloat(Speed, 0f);
            animator.SetFloat(Gait, 1f);
            animator.SetLayerWeight(Arms, 0f);
            animator.SetLayerWeight(React, 0f);
            animator.Play(Locomotion, Base, 0f);
            animator.Play(Ready, Arms, 0f);
            animator.Play(None, React, 0f);
            animator.Update(0f);
        }

        public void Fired()
        {
            _fire = FireSeconds;
            _arms = Fire;
            animator.CrossFadeInFixedTime(Fire, 0.04f, Arms, 0f);
        }

        public void Hit()
        {
            _hit = HitSeconds;
            _react = Flinch;
            animator.CrossFadeInFixedTime(Flinch, 0.05f, React, 0f);
        }

        public void PlayDeath()
        {
            _base = Death;
            animator.CrossFadeInFixedTime(Death, 0.08f, Base, 0f);
        }

        // Tips the trunk forwards over whatever the clip has posed, leaving the legs on the floor.
        // Call after the Animator has run. Safe whether or not it re-posed the spine this frame.
        public void Lean(float degrees)
        {
            Cache();
            if (_spine == null)
            {
                return;
            }

            if (_spine.localRotation == _leaned)
            {
                _spine.localRotation = _posed;
            }

            _posed = _spine.localRotation;
            _spine.rotation = Quaternion.AngleAxis(degrees, transform.right) * _spine.rotation;
            _leaned = _spine.localRotation;
        }

        // While the death clip plays, the gun arm and any flinch hand over to it.
        public void Dying(float dt)
        {
            Weigh(Arms, 0f, 12f, dt);
            Weigh(React, 0f, 12f, dt);
        }

        // The ragdoll owns the bones from here.
        public void Release()
        {
            animator.enabled = false;
        }

        public void Drive(CharacterRig.AnimState state, CharacterRig.Pose pose, float speed, float forward, float dt)
        {
            _fire -= dt;
            _hit -= dt;
            bool down = state == CharacterRig.AnimState.Knockback || state == CharacterRig.AnimState.Fall;

            animator.SetFloat(Speed, speed);
            // There are no backwards clips: the walk runs in reverse. The direction is held while
            // the body slows to a stop (forward is 0 once it no longer moves), and reset at rest.
            if (speed <= 0.05f)
            {
                animator.SetFloat(Gait, 1f);
            }
            else if (speed > 0.25f && forward != 0f)
            {
                animator.SetFloat(Gait, forward < -0.5f ? -1f : 1f);
            }

            DriveBase(down, pose);
            DriveArms(down, pose, dt);
            DriveReactions(state, down, dt);
        }

        private void DriveBase(bool down, CharacterRig.Pose pose)
        {
            int wanted = down ? Fall
                : !armed && pose == CharacterRig.Pose.Windup ? Windup
                : !armed && pose == CharacterRig.Pose.Strike ? Strike
                : !armed && pose == CharacterRig.Pose.Charge ? Charge
                : pose == CharacterRig.Pose.Crouch ? Crouch
                : Locomotion;
            if (wanted == _base)
            {
                return;
            }

            // A blow arrives fast and is followed through slowly.
            float fade = wanted == Strike ? 0.05f : _base == Strike ? 0.3f : 0.18f;
            _base = wanted;
            animator.CrossFadeInFixedTime(wanted, fade, Base, wanted == Strike ? cockSeconds : 0f);
        }

        private void DriveArms(bool down, CharacterRig.Pose pose, float dt)
        {
            if (!armed)
            {
                return;
            }

            // The recoil plays out unless the gun is now empty: then it only gets its kick.
            bool recoiling = _fire > (pose == CharacterRig.Pose.Reload ? FireSeconds - KickSeconds : 0f);
            int arms = down ? Ready
                : recoiling ? Fire
                : pose == CharacterRig.Pose.Aim ? Aim
                : pose == CharacterRig.Pose.Reload ? Reload
                : Ready;
            Change(ref _arms, arms, Arms, 0.18f);
            // At ease the arms belong to the legs' clip, the pistol hanging in the hand, so that
            // raising it to aim reads clearly. In cover it is held up, ready.
            float held = down ? 0f : arms != Ready || pose == CharacterRig.Pose.Crouch ? 1f : 0f;
            Weigh(Arms, held, 6f, dt);
        }

        private void DriveReactions(CharacterRig.AnimState state, bool down, float dt)
        {
            bool staggered = state == CharacterRig.AnimState.Stagger;
            bool struck = _hit > 0f && !down;
            if (staggered)
            {
                Change(ref _react, Stagger, React, 0.08f);
            }
            else if (struck)
            {
                Change(ref _react, Flinch, React, 0.08f);
            }

            bool flinching = staggered || struck;
            // Forget the finished reaction, so the next one starts its clip from the beginning.
            if (!flinching)
            {
                _react = None;
            }

            Weigh(React, flinching ? 1f : 0f, flinching ? 14f : 6f, dt);
        }

        private void Change(ref int current, int wanted, int layer, float fade)
        {
            if (current != wanted)
            {
                current = wanted;
                animator.CrossFadeInFixedTime(wanted, fade, layer, 0f);
            }
        }

        private void Weigh(int layer, float target, float rate, float dt)
        {
            animator.SetLayerWeight(layer, Mathf.MoveTowards(animator.GetLayerWeight(layer), target, rate * dt));
        }

        private void Cache()
        {
            if (_bones != null)
            {
                return;
            }

            // A limb that is slightly inside the floor when physics takes over is eased out of it,
            // not launched.
            foreach (Rigidbody part in animator.GetComponentsInChildren<Rigidbody>(true))
            {
                part.maxDepenetrationVelocity = 1f;
            }

            _spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            _bones = animator.GetComponentsInChildren<Transform>(true);
            _positions = new Vector3[_bones.Length];
            _rotations = new Quaternion[_bones.Length];
            for (int i = 0; i < _bones.Length; i++)
            {
                _positions[i] = _bones[i].localPosition;
                _rotations[i] = _bones[i].localRotation;
            }
        }
    }
}
