using System;
using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using Breach.Gameplay;
using Breach.VFX;
using UnityEngine;

namespace Breach.Player
{
    // F kicks, G picks up and throws.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerMelee : MonoBehaviour, IFeelTuned
    {
        [SerializeField] private Transform holdAnchor;
        [SerializeField, Min(0.5f)] private float kickReach = 1.9f;
        [SerializeField, Min(1f)] private float kickDamage = 35f;
        [SerializeField, Min(0.1f)] private float kickCooldown = 0.6f;
        // A kick asked for this long before the leg is back still comes.
        [SerializeField, Min(0f)] private float kickBuffer = 0.2f;
        [SerializeField, Min(0.5f)] private float grabReach = 2.4f;
        [SerializeField, Min(1f)] private float throwSpeed = 17f;

        private readonly Collider[] _hits = new Collider[24];
        private readonly Actor[] _kicked = new Actor[8];
        private PlayerController _controller;
        private float _cooldown;
        private float _impactDelay;
        private bool _kickPressed;
        private float _kickBuffered;
        private bool _grabPressed;

        public event Action OnKick;
        public event Action OnThrow;
        // Victim and whether the kick killed.
        public event Action<Actor, bool> OnKickLanded;

        public bool Enabled { get; set; }
        public PhysicsProp Held { get; private set; }
        // Is there something to pick up in front of the player? Searches, so ask a few times a second at most.
        public bool CanGrab { get { return Enabled && Held == null && FindGrabbable() != null; } }

        public void ApplyFeel(GameFeelSettings settings)
        {
            kickBuffer = settings.kickBufferSeconds;
        }

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
        }

        private void Update()
        {
            float dt = PlayerController.PlayerDeltaTime;
            _cooldown -= dt;
            if (_impactDelay > 0f)
            {
                _impactDelay -= dt;
                if (_impactDelay <= 0f)
                {
                    ResolveKick();
                }
            }

            if (!Enabled)
            {
                _kickPressed = false;
                _kickBuffered = 0f;
                _grabPressed = false;
                return;
            }

            // Latched, so a tap during hit-stop acts as soon as time moves again.
            IBreachInput input = BreachInput.Current;
            _kickPressed |= input.GetKeyDown(KeyCode.F);
            _grabPressed |= input.GetKeyDown(KeyCode.G);
            if (dt <= 0f)
            {
                return;
            }

            bool kick = _kickPressed;
            _kickPressed = false;
            _kickBuffered = kick ? kickBuffer : _kickBuffered - dt;
            if ((kick || _kickBuffered > 0f) && _cooldown <= 0f)
            {
                _kickBuffered = 0f;
                Kick();
            }

            if (_grabPressed)
            {
                _grabPressed = false;
                if (Held != null)
                {
                    Throw();
                }
                else
                {
                    Grab();
                }
            }
        }

        public void Kick()
        {
            if (_cooldown > 0f)
            {
                return;
            }

            _cooldown = kickCooldown;
            _impactDelay = 0.1f;
            Sfx.Play(AudioCue.Kick);
            if (OnKick != null)
            {
                OnKick();
            }
        }

        // Door breaches reuse the leg animation without dealing damage.
        public void PlayDoorKick()
        {
            if (OnKick != null)
            {
                OnKick();
            }
        }

        public void Grab()
        {
            PhysicsProp best = FindGrabbable();
            if (best != null)
            {
                Held = best;
                Held.PickUp(holdAnchor);
            }
        }

        private PhysicsProp FindGrabbable()
        {
            Transform view = _controller.ViewCamera.transform;
            int count = Physics.OverlapCapsuleNonAlloc(view.position + view.forward * 0.4f,
                view.position + view.forward * grabReach, 0.55f, _hits, 1 << GameLayers.Prop, QueryTriggerInteraction.Ignore);
            PhysicsProp best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                PhysicsProp prop = _hits[i].GetComponentInParent<PhysicsProp>();
                if (prop == null || !prop.Grabbable)
                {
                    continue;
                }

                Vector3 to = prop.Center - view.position;
                float score = to.magnitude + Vector3.Angle(view.forward, to) * 0.04f;
                if (score < bestScore)
                {
                    best = prop;
                    bestScore = score;
                }
            }

            return best;
        }

        public void Throw()
        {
            if (Held == null)
            {
                return;
            }

            Transform view = _controller.ViewCamera.transform;
            PhysicsProp prop = Held;
            Held = null;
            prop.Release(view.position + view.forward * 0.8f);
            prop.Launch(view.forward * throwSpeed + Vector3.up * 1.5f);
            Sfx.Play(AudioCue.Kick);
            if (OnThrow != null)
            {
                OnThrow();
            }
        }

        public void ResetMelee()
        {
            // Send a carried prop home, or it stays stuck to the camera with no collision.
            if (Held != null)
            {
                Held.ResetProp(Vector3.zero);
                Held = null;
            }

            _cooldown = 0f;
            _impactDelay = 0f;
            _kickPressed = false;
            _kickBuffered = 0f;
            _grabPressed = false;
        }

        private void ResolveKick()
        {
            Transform view = _controller.ViewCamera.transform;
            Vector3 flat = transform.forward;
            Vector3 center = transform.position + Vector3.up * 0.9f + flat * (kickReach * 0.55f);
            int count = Physics.OverlapSphereNonAlloc(center, kickReach * 0.55f, _hits,
                (1 << GameLayers.Actor) | (1 << GameLayers.Prop), QueryTriggerInteraction.Ignore);
            int struck = 0;
            for (int i = 0; i < count; i++)
            {
                Actor actor = _hits[i].GetComponentInParent<Actor>();
                if (actor != null)
                {
                    // One kick, one hit, however many colliders the victim has in reach.
                    if (Array.IndexOf(_kicked, actor, 0, struck) >= 0 || struck >= _kicked.Length)
                    {
                        continue;
                    }

                    _kicked[struck++] = actor;
                    Vector3 chest = actor.transform.position + Vector3.up * 1.1f;
                    if (Physics.Linecast(view.position, chest, GameLayers.SightMask, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }

                    var info = new DamageInfo(kickDamage, chest, flat * 10f + Vector3.up * 2f, DamageSource.Kick, false);
                    if (actor.ApplyDamage(info))
                    {
                        Sfx.PlayAt(AudioCue.MeleeImpact, chest);
                        _controller.Shake(0.18f, 1.2f);
                        if (VFXPool.Instance != null)
                        {
                            VFXPool.Instance.Burst(chest - flat * 0.3f, -flat, new Color(1f, 0.85f, 0.5f), 12, 3.4f, 0.028f);
                        }

                        if (actor.Faction == Faction.Hostile && OnKickLanded != null)
                        {
                            OnKickLanded(actor, !actor.IsAlive);
                        }
                    }

                    continue;
                }

                PhysicsProp prop = _hits[i].GetComponentInParent<PhysicsProp>();
                if (prop != null)
                {
                    prop.Launch(flat * 13f + Vector3.up * 3.2f);
                }
            }
        }
    }
}
