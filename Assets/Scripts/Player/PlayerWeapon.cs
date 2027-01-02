using System;
using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using Breach.Gameplay;
using Breach.VFX;
using UnityEngine;

namespace Breach.Player
{
    // Hitscan revolver with magazine, reload and recoil.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerWeapon : MonoBehaviour, IFeelTuned
    {
        [SerializeField] private Transform muzzle;
        [SerializeField, Min(1)] private int magazineSize = 8;
        [SerializeField, Min(0.05f)] private float fireInterval = 0.19f;
        [SerializeField, Min(0.1f)] private float reloadDuration = 1.05f;
        // Each character multiplies this for head shots.
        [SerializeField, Min(1f)] private float damage = 40f;
        [SerializeField, Min(1f)] private float range = 80f;
        // A click this long before the gun is ready still fires.
        [SerializeField, Min(0f)] private float fireBuffer = 0.15f;
        // The same for a click during a reload. Not the whole reload: a shot that comes a second after it was
        // asked for goes wherever the player is looking by then.
        [SerializeField, Min(0f)] private float reloadFireBuffer = 0.5f;
        [SerializeField, Min(0f)] private float recoilDegrees = 2.2f;
        [SerializeField, Min(0f)] private float recoilSideDegrees = 0.9f;

        // Shares of the sideways recoil, one per round left: unpredictable enough to feel alive, the same every
        // cylinder, and close to nothing when added up.
        private static readonly float[] SideKick = { -0.6f, 0.8f, -1f, 0.5f, -0.8f, 1f, -0.5f, 0.7f };

        // Big enough for every hit volume a room can stack in one line: a full buffer drops hits at random.
        private readonly RaycastHit[] _ray = new RaycastHit[128];
        private float _buffered;
        private bool _firePressed;
        private bool _reloadPressed;

        private PlayerController _controller;
        private float _cooldown;

        public event Action OnPulseFired;
        public event Action<bool> OnShotHit;
        // Victim, head shot, lethal.
        public event Action<Actor, bool, bool> OnTargetHit;
        public event Action OnReloadStarted;
        // The shot reached nobody.
        public event Action OnShotMissed;

        public bool CanShoot { get; set; }
        public int Ammo { get; private set; }
        public int MagazineSize { get { return magazineSize; } }
        public float ReloadRemaining { get; private set; }
        public float ReloadDuration { get { return reloadDuration; } }
        public bool IsReloading { get { return ReloadRemaining > 0f; } }
        // The character under the crosshair, for the health readout.
        public Actor Aimed { get; private set; }

        public void ApplyFeel(GameFeelSettings settings)
        {
            fireBuffer = settings.fireBufferSeconds;
            reloadFireBuffer = settings.reloadFireBufferSeconds;
            recoilDegrees = settings.recoilDegrees;
            recoilSideDegrees = settings.recoilSideDegrees;
        }

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            ResetWeapon();
        }

        private void Update()
        {
            float dt = PlayerController.PlayerDeltaTime;
            _cooldown -= dt;
            if (IsReloading)
            {
                ReloadRemaining = Mathf.Max(0f, ReloadRemaining - dt);
                if (!IsReloading)
                {
                    Ammo = magazineSize;
                    Sfx.Play(AudioCue.ReloadClose);
                }
            }

            if (!CanShoot)
            {
                _buffered = 0f;
                _firePressed = false;
                _reloadPressed = false;
                Aimed = null;
                return;
            }

            // Read presses even while hit-stop has time frozen, or they are lost.
            IBreachInput input = BreachInput.Current;
            if (input.GetMouseButtonDown(0) && _controller.CursorCaptured)
            {
                _firePressed = true;
                _buffered = IsReloading ? Mathf.Max(fireBuffer, reloadFireBuffer) : fireBuffer;
            }

            _reloadPressed |= input.GetKeyDown(KeyCode.R) || input.GetKeyDown(KeyCode.T);
            if (dt <= 0f)
            {
                return;
            }

            if (_reloadPressed)
            {
                _reloadPressed = false;
                Reload();
            }

            // A fresh click counts even with the buffers switched off.
            if (_firePressed || _buffered > 0f)
            {
                _firePressed = false;
                if (_cooldown <= 0f && !IsReloading)
                {
                    _buffered = 0f;
                    Fire();
                }
                else
                {
                    _buffered -= dt;
                }
            }

            Aimed = FindAimed();
        }

        public void Reload()
        {
            if (IsReloading || Ammo >= magazineSize)
            {
                return;
            }

            ReloadRemaining = reloadDuration;
            Sfx.Play(AudioCue.Reload);
            if (OnReloadStarted != null)
            {
                OnReloadStarted();
            }
        }

        public void ResetWeapon()
        {
            Ammo = magazineSize;
            ReloadRemaining = 0f;
            _cooldown = 0f;
            _buffered = 0f;
            _firePressed = false;
            _reloadPressed = false;
            Aimed = null;
        }

        private void Fire()
        {
            if (Ammo <= 0)
            {
                Reload();
                return;
            }

            Ammo--;
            _cooldown = fireInterval;
            if (OnPulseFired != null)
            {
                OnPulseFired();
            }

            Camera view = _controller.ViewCamera;
            Ray ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            float spread = _controller.IsSprinting ? 0.035f : _controller.Velocity.magnitude * 0.0015f;
            ray.direction = (ray.direction + UnityEngine.Random.insideUnitSphere * spread).normalized;

            Sfx.Play(AudioCue.Gunshot);
            _controller.AddRecoil(recoilDegrees, recoilSideDegrees * SideKick[Ammo % SideKick.Length]);
            Vector3 tracerStart = muzzle != null ? muzzle.position : ray.origin;
            Vector3 end = ray.origin + ray.direction * range;
            VFXPool vfx = VFXPool.Instance;
            if (vfx != null)
            {
                vfx.Flash(tracerStart, new Color(1f, 0.72f, 0.35f), 4f);
            }

            RaycastHit hit;
            bool reached = false;
            if (Trace(ray, out hit))
            {
                end = hit.point;
                reached = Resolve(hit, ray.direction);
            }

            if (!reached)
            {
                Sfx.Play(AudioCue.MissTick);
                if (OnShotMissed != null)
                {
                    OnShotMissed();
                }
            }

            if (vfx != null)
            {
                vfx.Tracer(tracerStart, end);
            }

            Debug.DrawLine(ray.origin, end, Color.yellow, 0.1f);
            if (Ammo == 0)
            {
                Reload();
            }
        }

        // Nearest thing a bullet stops on. Characters are hit through the volumes on their body
        // parts, not their movement capsules; any other trigger is not solid and is passed through.
        private bool Trace(Ray ray, out RaycastHit nearest)
        {
            int mask = Physics.DefaultRaycastLayers & ~((1 << GameLayers.Actor) | (1 << GameLayers.Corpse));
            int count = Physics.RaycastNonAlloc(ray, _ray, range, mask, QueryTriggerInteraction.Collide);
            nearest = default(RaycastHit);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider collider = _ray[i].collider;
                if (_ray[i].distance < best && (!collider.isTrigger || collider.GetComponent<Hitbox>() != null))
                {
                    best = _ray[i].distance;
                    nearest = _ray[i];
                }
            }

            return best < float.MaxValue;
        }

        private Actor FindAimed()
        {
            Transform view = _controller.ViewCamera.transform;
            RaycastHit hit;
            if (!Trace(new Ray(view.position, view.forward), out hit))
            {
                return null;
            }

            Actor actor = hit.collider.GetComponentInParent<Actor>();
            return actor != null && actor.IsAlive ? actor : null;
        }

        // True when there was somebody there, whoever it was.
        private bool Resolve(RaycastHit hit, Vector3 direction)
        {
            VFXPool vfx = VFXPool.Instance;
            Actor actor = hit.collider.GetComponentInParent<Actor>();
            if (actor != null)
            {
                Hitbox part = hit.collider.GetComponent<Hitbox>();
                bool head = part != null && part.IsHead;
                var info = new DamageInfo(damage, hit.point, direction * 3.5f, DamageSource.Bullet, head);
                if (actor.ApplyDamage(info) && actor.Faction == Faction.Hostile)
                {
                    Sfx.Play(head ? AudioCue.Headshot : AudioCue.HitTick);
                    if (OnShotHit != null)
                    {
                        OnShotHit(!actor.IsAlive);
                    }

                    if (OnTargetHit != null)
                    {
                        OnTargetHit(actor, head, !actor.IsAlive);
                    }
                }

                return true;
            }

            Sfx.PlayAt(AudioCue.Ricochet, hit.point);
            PhysicsProp prop = hit.collider.GetComponentInParent<PhysicsProp>();
            if (prop != null)
            {
                prop.Shot(hit.point, direction);
            }

            if (vfx != null)
            {
                vfx.Burst(hit.point, hit.normal, new Color(0.75f, 0.62f, 0.45f), 8, 2.8f, 0.03f);
                vfx.Flash(hit.point + hit.normal * 0.05f, new Color(1f, 0.8f, 0.5f), 1.6f);
            }

            return false;
        }
    }
}
