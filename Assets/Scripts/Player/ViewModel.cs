using Breach.Feedback;
using Breach.VFX;
using UnityEngine;

namespace Breach.Player
{
    // First-person arms, revolver and kicking leg. Built small and close so it cannot clip walls.
    [DisallowMultipleComponent]
    public sealed class ViewModel : MonoBehaviour
    {
        [SerializeField] private PlayerController controller;
        [SerializeField] private PlayerWeapon weapon;
        [SerializeField] private PlayerMelee melee;
        [SerializeField] private Transform gunArm;
        [SerializeField] private Transform offArm;
        [SerializeField] private Transform leg;
        [SerializeField] private Renderer muzzleFlash;
        [SerializeField] private Transform drum;

        private Vector3 _gunRest;
        private Vector3 _offRest;
        private Quaternion _gunRestRotation;
        private Vector3 _drumRest;
        private Vector3 _sway;
        private float _recoil;
        private float _recoilSettle;
        private bool _casingsOut;
        private float _kickTime;
        private float _throwTime;
        private float _flashTime;
        private int _flashFrame;

        private const float KickDuration = 0.34f;
        private static readonly Color Brass = new Color(0.9f, 0.68f, 0.25f);

        private void Awake()
        {
            _gunRest = gunArm.localPosition;
            _gunRestRotation = gunArm.localRotation;
            _offRest = offArm.localPosition;
            _drumRest = drum.localPosition;
            ResetPose();
        }

        private void OnEnable()
        {
            weapon.OnPulseFired += HandleFired;
            melee.OnKick += HandleKick;
            melee.OnThrow += HandleThrow;
        }

        private void OnDisable()
        {
            weapon.OnPulseFired -= HandleFired;
            melee.OnKick -= HandleKick;
            melee.OnThrow -= HandleThrow;
        }

        public void ResetPose()
        {
            _recoil = 0f;
            _recoilSettle = 0f;
            _casingsOut = false;
            _kickTime = 0f;
            _throwTime = 0f;
            _flashTime = 0f;
            drum.localPosition = _drumRest;
            leg.gameObject.SetActive(false);
            muzzleFlash.gameObject.SetActive(false);
        }

        private void HandleFired()
        {
            _recoil = 1f;
            _recoilSettle = 1f;
            _flashTime = 0.05f;
            _flashFrame = Time.frameCount;
            // The spikes are children of the flash, so toggle the whole object.
            muzzleFlash.gameObject.SetActive(true);
            muzzleFlash.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }

        private void HandleKick()
        {
            _kickTime = KickDuration;
            leg.gameObject.SetActive(true);
        }

        private void HandleThrow()
        {
            _throwTime = 0.25f;
        }

        private void LateUpdate()
        {
            float dt = PlayerController.PlayerDeltaTime;
            // A hard kick straight back, then a slower settle as the muzzle comes down.
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 11f);
            _recoilSettle = Mathf.MoveTowards(_recoilSettle, 0f, dt * 4.5f);
            _throwTime = Mathf.Max(0f, _throwTime - dt);
            // A slow frame must not switch the flash off before it has been drawn once.
            if (Time.frameCount > _flashFrame && _flashTime > 0f && (_flashTime -= Time.unscaledDeltaTime) <= 0f)
            {
                muzzleFlash.gameObject.SetActive(false);
            }

            Vector3 sway = new Vector3(-controller.LookDelta.x, -controller.LookDelta.y, 0f) * 0.004f;
            _sway = Vector3.Lerp(_sway, Vector3.ClampMagnitude(sway, 0.03f), 1f - Mathf.Exp(-10f * dt));
            float stride = Mathf.Clamp01(controller.Velocity.magnitude / controller.WalkSpeed);
            float amount = controller.IsSprinting ? 2f : 1f;
            Vector3 bob = new Vector3(Mathf.Cos(controller.BobPhase) * 0.008f,
                Mathf.Sin(controller.BobPhase * 2f) * 0.006f, 0f) * (stride * amount);
            bob.y -= controller.LandingOffset * 0.5f;

            // Reload: tip the gun up, swing the cylinder out, dump the brass, feed it, snap it shut.
            float progress = weapon.IsReloading ? 1f - weapon.ReloadRemaining / weapon.ReloadDuration : 0f;
            float reload = Mathf.SmoothStep(0f, 1f, Mathf.Min(progress / 0.18f, (1f - progress) / 0.18f));
            float open = weapon.IsReloading
                ? Mathf.SmoothStep(0f, 1f, Mathf.Min((progress - 0.1f) / 0.12f, (0.88f - progress) / 0.08f))
                : 0f;
            drum.localPosition = _drumRest + new Vector3(-0.034f, -0.006f, 0f) * open;
            if (weapon.IsReloading && progress > 0.26f && !_casingsOut)
            {
                _casingsOut = true;
                Sfx.Play(AudioCue.ShellDrop);
                if (VFXPool.Instance != null)
                {
                    VFXPool.Instance.Burst(drum.position, -drum.up, Brass, 8, 0.7f, 0.012f);
                }
            }
            else if (!weapon.IsReloading)
            {
                _casingsOut = false;
            }

            float feed = Mathf.Sin(Mathf.Clamp01((progress - 0.42f) / 0.4f) * Mathf.PI);
            float sprint = controller.IsSprinting ? 1f : 0f;

            gunArm.localPosition = _gunRest + _sway + bob +
                                   new Vector3(-reload * 0.05f, reload * 0.018f - sprint * 0.025f + _recoilSettle * 0.008f,
                                       -_recoil * 0.05f + reload * 0.03f);
            gunArm.localRotation = _gunRestRotation *
                                   Quaternion.Euler(-_recoil * 9f - _recoilSettle * 9f + reload * -24f,
                                       sprint * -22f - reload * 34f, reload * 28f);

            bool holding = melee.Held != null;
            bool offVisible = holding || progress > 0.3f && progress < 0.95f || _throwTime > 0f;
            offArm.gameObject.SetActive(offVisible);
            if (offVisible)
            {
                // While reloading the other hand brings rounds up to the open cylinder.
                Vector3 offset = holding ? Vector3.zero : new Vector3(0.13f * feed, -0.14f + 0.14f * feed, 0f);
                offset.z += Mathf.Sin(_throwTime / 0.25f * Mathf.PI) * 0.12f;
                offArm.localPosition = _offRest + _sway + bob + offset;
            }

            if (_kickTime > 0f)
            {
                _kickTime -= dt;
                float extend = Mathf.Sin(Mathf.Clamp01(1f - _kickTime / KickDuration) * Mathf.PI);
                leg.localRotation = Quaternion.Euler(Mathf.Lerp(55f, -4f, extend), 0f, 0f);
                if (_kickTime <= 0f)
                {
                    leg.gameObject.SetActive(false);
                }
            }
        }
    }
}
