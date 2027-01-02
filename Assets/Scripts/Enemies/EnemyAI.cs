using System;
using Breach.Core;
using Breach.Feedback;
using Breach.Gameplay;
using Breach.Player;
using Breach.VFX;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace Breach.Enemies
{
    // Three behaviours over one steering core: Gunman (cover, aim, shoot, reload), Bruiser
    // (wind up, rush), Runner (flank, weave, dash in, slash, peel off). Every attack is announced.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Actor))]
    public sealed class EnemyAI : MonoBehaviour
    {
        public enum State
        {
            Dormant,
            Reacting,
            Moving,
            Cover,
            Aiming,
            Attacking,
            Recovering,
            Reloading
        }

        private const float GunDamage = 8f;
        private const float BruiserDamage = 24f;
        private const float RunnerDamage = 10f;
        private const float ChargeDamage = 30f;

        [SerializeField] private EnemyKind kind;
        [SerializeField, Min(0.3f)] private float aimSeconds = 0.75f;
        [SerializeField, Min(0.3f)] private float chargeWindupSeconds = 0.9f;
        [SerializeField, Min(1f)] private float chargeSpeed = 8.5f;
        [SerializeField, Min(1f)] private float acceleration = 22f;
        // Gunman only: the red line that shows where a shot is about to go.
        [SerializeField] private LineRenderer sightLine;

        private readonly Vector3[] _corners = new Vector3[16];
        private Actor _actor;
        private PlayerController _player;
        private PlayerHealth _health;
        private Transform[] _cover;
        private NavMeshPath _path;
        private Vector3 _coverPoint;
        private bool _hasCover;
        private float _timer;
        private float _repath;
        private float _orbit;
        private float _orbitDirection = 1f;
        private float _dashCooldown;
        private Vector3 _progressAnchor;
        private float _progressTimer;
        private float _sidestep;
        private float _sidestepSign = 1f;
        private float _blind;
        private int _cornerCount;
        private int _shotsLeft;
        private int _bursts;
        private Vector3 _velocity;
        private Vector3 _rushDirection;
        private float _chargeCooldown;
        private float _blocked;
        private bool _charging;
        private bool _moved;
        private bool _dashing;

        // Alternates so two runners come from opposite sides.
        private static float _nextSide = 1f;

        // Raised when an attack becomes observable, and when one is about to hurt the player.
        public event Action<EnemyAI> OnThreatCue;
        public event Action<EnemyAI> OnAttackLanded;

        private Vector3 _emergeDirection;
        private float _emerge;
        private bool _openFire;

        public EnemyKind Kind { get { return kind; } }
        public State Current { get; private set; }
        public bool IsCharging { get { return _charging; } }
        // Shortens the pauses between attacks. Wind-ups, damage, speed and aim never change.
        public float RestScale { get; set; } = 1f;
        // Pooled enemies start inactive, so Awake has not run when the room first puts them away.
        public Actor Actor { get { return _actor != null ? _actor : (_actor = GetComponent<Actor>()); } }

        private void Awake()
        {
            _actor = GetComponent<Actor>();
            _path = new NavMeshPath();
        }

        private void OnEnable()
        {
            if (_actor == null)
            {
                _actor = GetComponent<Actor>();
            }

            _actor.OnDamaged += HandleDamaged;
            _actor.OnDied += HandleDied;
        }

        private void OnDisable()
        {
            _actor.OnDamaged -= HandleDamaged;
            _actor.OnDied -= HandleDied;
            ShowSight(0f);
        }

        public void Prepare(PlayerController player, PlayerHealth health, Transform[] cover)
        {
            _player = player;
            _health = health;
            _cover = cover;
            Current = State.Dormant;
            _hasCover = false;
            _cornerCount = 0;
            _repath = 0f;
            _blind = 0f;
            _shotsLeft = 2;
            _progressAnchor = transform.position;
            _progressTimer = 0f;
            _sidestep = 0f;
            _orbit = Random.Range(0f, 360f);
            _nextSide = -_nextSide;
            _orbitDirection = _nextSide;
            _dashCooldown = Random.Range(0.8f, 2f);
            _bursts = 0;
            _velocity = Vector3.zero;
            _chargeCooldown = 0.3f;
            _charging = false;
            _dashing = false;
            _emerge = 0f;
            _openFire = false;
            ShowSight(0f);
        }

        public void Alert(float reactionDelay)
        {
            Current = State.Reacting;
            _timer = reactionDelay;
        }

        // Cuts a wait short. False if there is none to cut: fallen, already fighting, or about to.
        public bool Hurry(float within)
        {
            if (Current != State.Reacting || _timer <= within || !Actor.IsAlive)
            {
                return false;
            }

            _timer = within;
            return true;
        }

        // Ambush arrival: step out of cover, then hold for the reaction window before attacking.
        public void Arrive(Vector3 direction, float reactionDelay)
        {
            Alert(reactionDelay);
            _emergeDirection = direction;
            _emerge = 0.45f;
            _openFire = true;
        }

        public void StandDown()
        {
            Current = State.Dormant;
            _velocity = Vector3.zero;
            ShowSight(0f);
            if (_actor != null && _actor.Rig != null)
            {
                _actor.Rig.Current = CharacterRig.Pose.Idle;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Current == State.Dormant || !_actor.IsAlive || _player == null)
            {
                return;
            }

            if (_actor.IsStunned)
            {
                _velocity = Vector3.zero;
                return;
            }

            Vector3 toPlayer = _player.transform.position - transform.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            _timer -= dt;
            _repath -= dt;
            _moved = false;

            if (Current == State.Reacting)
            {
                Face(toPlayer, dt);
                if (_emerge > 0f)
                {
                    _emerge -= dt;
                    _actor.Walk(_emergeDirection * 2.4f, dt);
                }

                if (_timer <= 0f)
                {
                    Current = State.Moving;
                    // A gunman that stepped out ready goes straight to taking aim.
                    if (_openFire && kind == EnemyKind.Gunman && SeesPlayer(1.55f))
                    {
                        BeginCover();
                        _timer = 0.1f;
                    }
                }

                return;
            }

            switch (kind)
            {
                case EnemyKind.Gunman:
                    UpdateGunman(toPlayer, distance, dt);
                    break;
                case EnemyKind.Bruiser:
                    UpdateBruiser(toPlayer, distance, dt);
                    break;
                case EnemyKind.Runner:
                    UpdateRunner(toPlayer, distance, dt);
                    break;
            }

            // Coast to a stop instead of freezing in place.
            if (!_moved)
            {
                _velocity = Vector3.MoveTowards(_velocity, Vector3.zero, acceleration * dt);
                if (_velocity.sqrMagnitude > 0.05f)
                {
                    _actor.Walk(_velocity, dt);
                }
            }
        }

        // Light hits make a gunman or runner flinch out of an attack. A bruiser shrugs off body
        // shots: only a kick, thrown furniture, a collision or a head shot stops it.
        private void HandleDamaged(Actor actor, DamageInfo info)
        {
            bool heavy = info.IsHeavy;
            if (kind == EnemyKind.Bruiser && !heavy)
            {
                return;
            }

            bool attacking = Current == State.Aiming || Current == State.Attacking ||
                             Current == State.Reacting || Current == State.Reloading;
            if (attacking)
            {
                Current = State.Recovering;
                _timer = kind == EnemyKind.Bruiser ? 1.4f : (heavy ? 0.9f : 0.45f);
                _charging = false;
                _chargeCooldown = 3f;
                ShowSight(0f);
                if (actor.Rig != null)
                {
                    actor.Rig.Current = CharacterRig.Pose.Idle;
                }
            }

            if (heavy && actor.Rig != null)
            {
                actor.Rig.Stagger(attacking && kind == EnemyKind.Bruiser ? 1.1f : 0.6f);
            }
        }

        private void HandleDied(Actor actor, DamageInfo info)
        {
            _velocity = Vector3.zero;
            _charging = false;
            ShowSight(0f);
        }

        private void UpdateGunman(Vector3 toPlayer, float distance, float dt)
        {
            CharacterRig rig = _actor.Rig;
            bool sees = SeesPlayer(1.55f);
            _blind = sees ? 0f : _blind + dt;

            switch (Current)
            {
                case State.Moving:
                    rig.Current = CharacterRig.Pose.Idle;
                    if (distance < 4f && sees)
                    {
                        // Keep the gun's distance: back away while watching the player.
                        MoveTo(transform.position - toPlayer.normalized * 3f, 2.6f, dt);
                        Face(toPlayer, dt * 3f);
                        if (_timer <= -0.8f)
                        {
                            BeginCover();
                        }

                        break;
                    }

                    if (!_hasCover)
                    {
                        _hasCover = TryPickCover(out _coverPoint);
                    }

                    Vector3 goal = _hasCover && _blind < 2.5f ? _coverPoint : _player.transform.position;
                    bool arrived = (goal - transform.position).sqrMagnitude < 0.5f ||
                                   (!_hasCover && sees && distance < 10f);
                    if (arrived)
                    {
                        BeginCover();
                    }
                    else
                    {
                        MoveTo(goal, 3.1f, dt);
                    }

                    break;
                case State.Cover:
                    Face(toPlayer, dt);
                    rig.Current = _hasCover ? CharacterRig.Pose.Crouch : CharacterRig.Pose.Idle;
                    if (_timer <= 0f)
                    {
                        Current = State.Aiming;
                        rig.Current = CharacterRig.Pose.Aim;
                        _timer = aimSeconds;
                        _shotsLeft = 2;
                        Sfx.PlayAt(AudioCue.AimWarning, transform.position + Vector3.up * 1.5f);
                        RaiseThreat();
                    }

                    break;
                case State.Aiming:
                    Face(toPlayer, dt);
                    rig.Current = CharacterRig.Pose.Aim;
                    ShowSight(Mathf.Clamp01(1.05f - _timer / aimSeconds));
                    if (_timer <= 0.18f && _timer + dt > 0.18f && VFXPool.Instance != null && rig.Muzzle != null)
                    {
                        // Glint telegraphs the shot.
                        VFXPool.Instance.Flash(rig.Muzzle.position, new Color(1f, 0.2f, 0.1f), 2.5f);
                    }

                    if (_timer <= 0f)
                    {
                        if (!SeesPlayer(1.55f))
                        {
                            ShowSight(0f);
                            _hasCover = false;
                            Current = State.Moving;
                            break;
                        }

                        Shoot(distance);
                        rig.Fire();
                        _shotsLeft--;
                        _timer = 0.5f;
                        if (_shotsLeft <= 0)
                        {
                            ShowSight(0f);
                            _bursts++;
                            if (_bursts % 2 == 0)
                            {
                                // Every other burst empties the gun: an opening for the player.
                                Current = State.Reloading;
                                _timer = 1.3f;
                                rig.Current = CharacterRig.Pose.Reload;
                                Sfx.PlayAt(AudioCue.Reload, transform.position + Vector3.up * 1.2f);
                            }
                            else
                            {
                                Current = State.Recovering;
                                _timer = 0.5f;
                            }
                        }
                    }

                    break;
                default:
                    if (_timer <= 0f)
                    {
                        _hasCover = false;
                        _timer = 0f;
                        Current = State.Moving;
                    }

                    break;
            }
        }

        private void BeginCover()
        {
            Current = State.Cover;
            _timer = Random.Range(0.35f, 0.9f) * RestScale;
        }

        private void UpdateBruiser(Vector3 toPlayer, float distance, float dt)
        {
            CharacterRig rig = _actor.Rig;
            _chargeCooldown -= dt;
            switch (Current)
            {
                case State.Moving:
                    rig.Current = CharacterRig.Pose.Idle;
                    if (distance < 1.75f && SeesPlayer(1.4f))
                    {
                        Current = State.Aiming;
                        _charging = false;
                        _timer = 0.55f;
                        rig.Current = CharacterRig.Pose.Windup;
                        Sfx.PlayAt(AudioCue.ChargeRoar, transform.position + Vector3.up * 1.6f);
                        RaiseThreat();
                    }
                    else if (_chargeCooldown <= 0f && distance > 3.2f && distance < 11f && ClearRun(toPlayer, distance))
                    {
                        Current = State.Aiming;
                        _charging = true;
                        _timer = chargeWindupSeconds;
                        rig.Current = CharacterRig.Pose.Charge;
                        Sfx.PlayAt(AudioCue.ChargeRoar, transform.position + Vector3.up * 1.6f);
                        RaiseThreat();
                        if (VFXPool.Instance != null)
                        {
                            VFXPool.Instance.Flash(transform.position + Vector3.up * 2f, new Color(1f, 0.1f, 0.05f), 4f);
                        }
                    }
                    else
                    {
                        MoveTo(_player.transform.position, 2.4f, dt);
                    }

                    break;
                case State.Aiming:
                    Face(toPlayer, _charging ? dt : dt * 0.5f);
                    rig.Current = _charging ? CharacterRig.Pose.Charge : CharacterRig.Pose.Windup;
                    // A red pulse four times a second says "about to charge" from any distance.
                    if (_charging && VFXPool.Instance != null && Mathf.Repeat(_timer, 0.25f) + dt >= 0.25f)
                    {
                        VFXPool.Instance.Flash(transform.position + Vector3.up * 1.5f + transform.forward * 0.6f,
                            new Color(1f, 0.08f, 0.04f), 3.5f);
                    }
                    if (_timer <= 0f)
                    {
                        Current = State.Attacking;
                        if (_charging)
                        {
                            _timer = 1.3f;
                            _blocked = 0f;
                            _rushDirection = toPlayer.normalized;
                            rig.Current = CharacterRig.Pose.Rush;
                        }
                        else
                        {
                            _timer = 0.22f;
                            rig.Current = CharacterRig.Pose.Strike;
                            Strike(distance, 2.2f, BruiserDamage);
                        }
                    }

                    break;
                case State.Attacking:
                    if (_charging)
                    {
                        Rush(toPlayer, distance, dt);
                    }
                    else if (_timer <= 0f)
                    {
                        Current = State.Recovering;
                        _timer = 0.8f;
                    }

                    break;
                default:
                    rig.Current = CharacterRig.Pose.Idle;
                    if (_timer <= 0f)
                    {
                        Current = State.Moving;
                    }

                    break;
            }
        }

        private void Rush(Vector3 toPlayer, float distance, float dt)
        {
            CharacterRig rig = _actor.Rig;
            rig.Current = CharacterRig.Pose.Rush;
            // It can only correct its line slightly, so stepping aside works.
            _rushDirection = Vector3.RotateTowards(_rushDirection, toPlayer.normalized, 45f * Mathf.Deg2Rad * dt, 0f);
            Face(_rushDirection, dt * 2f);
            Vector3 before = transform.position;
            _moved = true;
            _velocity = _rushDirection * chargeSpeed;
            _actor.Walk(_velocity, dt);

            if (distance < 1.5f && SeesPlayer(1.4f))
            {
                Hurt(ChargeDamage, transform.position);
                _player.Push(_rushDirection * 9f);
                rig.Current = CharacterRig.Pose.Strike;
                Sfx.PlayAt(AudioCue.MeleeImpact, _player.transform.position + Vector3.up);
                EndRush(1f);
                return;
            }

            Vector3 step = transform.position - before;
            step.y = 0f;
            _blocked = step.magnitude < chargeSpeed * dt * 0.35f ? _blocked + dt : 0f;
            if (_blocked > 0.1f)
            {
                // Ran into something solid.
                rig.Stagger(1f);
                Sfx.PlayAt(AudioCue.PropImpact, transform.position + Vector3.up);
                EndRush(1.2f);
            }
            else if (_timer <= 0f)
            {
                EndRush(0.6f);
            }
        }

        private void EndRush(float recovery)
        {
            Current = State.Recovering;
            _timer = recovery;
            _charging = false;
            _velocity = Vector3.zero;
            _chargeCooldown = 4f * RestScale;
        }

        private bool ClearRun(Vector3 toPlayer, float distance)
        {
            return !Physics.SphereCast(transform.position + Vector3.up * 1.1f, 0.3f, toPlayer.normalized,
                out RaycastHit _, distance - 1f, GameLayers.SightMask, QueryTriggerInteraction.Ignore);
        }

        private void UpdateRunner(Vector3 toPlayer, float distance, float dt)
        {
            CharacterRig rig = _actor.Rig;
            _dashCooldown -= dt;
            switch (Current)
            {
                case State.Moving:
                    rig.Current = CharacterRig.Pose.Idle;
                    bool ready = _dashCooldown <= 0f;
                    if (ready && !_dashing)
                    {
                        Sfx.PlayAt(AudioCue.RunnerDash, transform.position + Vector3.up);
                        RaiseThreat();
                    }

                    _dashing = ready;
                    if (ready && distance < 1.6f)
                    {
                        Current = State.Aiming;
                        _timer = 0.35f;
                        rig.Current = CharacterRig.Pose.Windup;
                        RaiseThreat();
                        break;
                    }

                    // Work round to the player's flank, weaving, then cut in.
                    Vector3 side = Vector3.Cross(Vector3.up, toPlayer.normalized);
                    float weave = Mathf.Sin(Time.time * 7f + _orbitDirection) * (distance > 2.5f ? 1.1f : 0f);
                    Vector3 goal = _player.transform.position;
                    if (!ready)
                    {
                        Vector3 flank = Quaternion.Euler(0f, _player.transform.eulerAngles.y + _orbit + _orbitDirection * 100f, 0f) *
                                        Vector3.forward;
                        _orbit += _orbitDirection * 25f * dt;
                        goal += flank * 3.4f;
                    }

                    goal += side * weave;
                    if (!MoveTo(goal, ready ? 6.2f : 5.3f, dt))
                    {
                        _orbitDirection = -_orbitDirection;
                        _orbit = 0f;
                    }

                    break;
                case State.Aiming:
                    Face(toPlayer, dt);
                    rig.Current = CharacterRig.Pose.Windup;
                    if (_timer <= 0f)
                    {
                        Current = State.Attacking;
                        _timer = 0.16f;
                        rig.Current = CharacterRig.Pose.Strike;
                        Strike(distance, 2f, RunnerDamage);
                    }

                    break;
                case State.Attacking:
                    if (_timer <= 0f)
                    {
                        Current = State.Recovering;
                        _timer = 0.45f;
                    }

                    break;
                default:
                    // Peel away before coming round again.
                    rig.Current = CharacterRig.Pose.Idle;
                    MoveTo(transform.position - toPlayer.normalized * 3f, 4.5f, dt);
                    if (_timer <= 0f)
                    {
                        _dashCooldown = Random.Range(1.4f, 2.6f) * RestScale;
                        _orbit = 0f;
                        _dashing = false;
                        Current = State.Moving;
                    }

                    break;
            }
        }

        private void ShowSight(float intensity)
        {
            if (sightLine == null)
            {
                return;
            }

            bool visible = intensity > 0f && _player != null && _actor.Rig != null && _actor.Rig.Muzzle != null;
            sightLine.enabled = visible;
            if (!visible)
            {
                return;
            }

            Vector3 from = _actor.Rig.Muzzle.position;
            Vector3 to = _player.transform.position + Vector3.up * 1.2f;
            sightLine.SetPosition(0, from);
            // Stops short of the camera so it cannot fill the screen.
            sightLine.SetPosition(1, Vector3.Lerp(from, to, 0.72f));
            sightLine.startWidth = 0.008f + 0.022f * intensity;
            sightLine.endWidth = 0.003f + 0.006f * intensity;
        }

        private void Strike(float distance, float reach, float damage)
        {
            if (distance <= reach && SeesPlayer(1.4f))
            {
                Hurt(damage, transform.position);
            }
        }

        private void Shoot(float distance)
        {
            CharacterRig rig = _actor.Rig;
            Vector3 from = rig.Muzzle != null ? rig.Muzzle.position : transform.position + Vector3.up * 1.4f;
            Vector3 target = _player.transform.position + Vector3.up * 1.25f;
            float chance = Mathf.Lerp(0.78f, 0.35f, Mathf.InverseLerp(3f, 16f, distance));
            chance -= _player.Velocity.magnitude * 0.05f;
            bool hit = Random.value < chance;
            if (!hit)
            {
                target += Random.onUnitSphere * 0.8f;
            }

            Sfx.PlayAt(AudioCue.EnemyShot, from);
            if (VFXPool.Instance != null)
            {
                VFXPool.Instance.Flash(from, new Color(1f, 0.6f, 0.25f), 5f);
                VFXPool.Instance.Tracer(from, target);
            }

            if (hit)
            {
                Hurt(GunDamage, from);
            }
        }

        private void RaiseThreat()
        {
            if (OnThreatCue != null)
            {
                OnThreatCue(this);
            }
        }

        private void Hurt(float damage, Vector3 from)
        {
            // Announced first: a knockout ends the run from inside TakeDamage.
            if (!_health.Invulnerable && _health.Health > 0f && OnAttackLanded != null)
            {
                OnAttackLanded(this);
            }

            _health.TakeDamage(damage, from);
        }

        private bool SeesPlayer(float eyeHeight)
        {
            return !Physics.Linecast(transform.position + Vector3.up * eyeHeight,
                _player.transform.position + Vector3.up * 1.4f, GameLayers.SightMask, QueryTriggerInteraction.Ignore);
        }

        // Cover = a point the player cannot see at crouch height, at a sensible range.
        private bool TryPickCover(out Vector3 point)
        {
            point = Vector3.zero;
            if (_cover == null)
            {
                return false;
            }

            Vector3 eye = _player.transform.position + Vector3.up * 1.5f;
            float best = float.MaxValue;
            for (int i = 0; i < _cover.Length; i++)
            {
                Vector3 candidate = _cover[i].position;
                float range = Vector3.Distance(candidate, _player.transform.position);
                if (range < 3.5f || range > 14f ||
                    !Physics.Linecast(candidate + Vector3.up * 0.75f, eye, GameLayers.SightMask,
                        QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                float score = Vector3.Distance(candidate, transform.position) + Random.value * 3f;
                if (score < best)
                {
                    best = score;
                    point = candidate;
                }
            }

            return best < float.MaxValue;
        }

        private bool MoveTo(Vector3 goal, float speed, float dt)
        {
            if (_repath <= 0f || _cornerCount == 0)
            {
                _repath = 0.25f;
                _cornerCount = 0;
                NavMeshHit from;
                NavMeshHit to;
                if (NavMesh.SamplePosition(transform.position, out from, 1.5f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(goal, out to, 2.5f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, _path))
                {
                    _cornerCount = _path.GetCornersNonAlloc(_corners);
                }
            }

            Vector3 next = goal;
            for (int i = 1; i < _cornerCount; i++)
            {
                next = _corners[i];
                Vector3 offset = next - transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude > 0.2f)
                {
                    break;
                }
            }

            Vector3 direction = next - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.04f)
            {
                return false;
            }

            direction.Normalize();
            _moved = true;

            // Barely moving for half a second means something is in the way: step round it.
            _progressTimer += dt;
            if (_progressTimer >= 0.5f)
            {
                if ((transform.position - _progressAnchor).sqrMagnitude < speed * speed * 0.01f)
                {
                    _sidestep = 0.6f;
                    _sidestepSign = -_sidestepSign;
                }

                _progressAnchor = transform.position;
                _progressTimer = 0f;
            }

            if (_sidestep > 0f)
            {
                _sidestep -= dt;
                direction = Quaternion.Euler(0f, 75f * _sidestepSign, 0f) * direction;
            }

            Face(direction, dt * 2f);
            _velocity = Vector3.MoveTowards(_velocity, direction * speed, acceleration * dt);
            _actor.Walk(_velocity, dt);
            return true;
        }

        private void Face(Vector3 direction, float dt)
        {
            if (direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(direction), 540f * dt);
            }
        }
    }
}
