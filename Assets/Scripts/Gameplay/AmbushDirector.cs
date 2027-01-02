using System;
using System.Collections.Generic;
using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using Breach.Player;
using Breach.VFX;
using UnityEngine;
using UnityEngine.AI;

namespace Breach.Gameplay
{
    // Decides whether a room holds a surprise, waits for a fair moment and brings reserves in.
    // All waiting is counted in game time by Update, so a reset or a results screen simply stops it.
    [DisallowMultipleComponent]
    public sealed class AmbushDirector : MonoBehaviour
    {
        private static readonly AmbushPattern[] AllPatterns =
        {
            AmbushPattern.Doorway, AmbushPattern.Flank, AmbushPattern.BruiserRush, AmbushPattern.Crossfire,
            AmbushPattern.Reinforcement
        };

        [SerializeField] private RoomManager roomManager;
        [SerializeField] private PlayerController player;
        [SerializeField] private DualDoorBreach breachController;
        [SerializeField] private AmbushSettings settings = new AmbushSettings();

        private readonly List<AmbushPointInfo> _points = new List<AmbushPointInfo>(48);
        private readonly List<Transform> _transforms = new List<Transform>(48);
        private readonly List<AmbushSpawn> _plan = new List<AmbushSpawn>(2);
        private readonly List<EnemyAI> _ambushers = new List<EnemyAI>(8);
        private readonly AmbushPattern[] _single = new AmbushPattern[1];
        private System.Random _random;
        private NavMeshPath _path;
        private int _active;
        private bool _pending;
        private float _delay;
        private float _waited;
        private float _retry;
        private float _sinceAmbush;

        // Raised once per arriving enemy, with where it appeared.
        public event Action<AmbushPattern, EnemyAI> OnArrival;
        // Raised once per ambush, after its enemies are in.
        public event Action<AmbushPattern> OnAmbush;

        public AmbushSettings Settings { get { return settings; } }
        // Off, ambushes only happen when Trigger is called.
        public bool Automatic { get; set; }
        // How often, 0 to 1, a due ambush tries the hardest patterns first. Never how many or how soon.
        public float HardBias { get; set; }
        public bool IsPending { get { return _pending; } }
        public bool IsActive { get { return _active > 0; } }

        private void Awake()
        {
            Automatic = true;
            _path = new NavMeshPath();
            Reseed(settings.Seed);
            ResetState();
        }

        private void OnEnable()
        {
            roomManager.OnRoomPopulated += HandleRoomPopulated;
            breachController.OnBreachReset += ResetState;
        }

        private void OnDisable()
        {
            roomManager.OnRoomPopulated -= HandleRoomPopulated;
            breachController.OnBreachReset -= ResetState;
        }

        public void Reseed(int seed)
        {
            _random = new System.Random(seed != 0 ? seed : Environment.TickCount);
        }

        // Bring an ambush in now. Every fairness rule and state guard still applies.
        public bool Trigger(AmbushPattern pattern)
        {
            _single[0] = pattern;
            return CanAmbush() && Spawn(_single);
        }

        private bool CanAmbush()
        {
            return settings.Enabled && roomManager.IsFightOn && _active < settings.MaxActiveAmbushes &&
                   _sinceAmbush >= settings.CooldownSeconds;
        }

        private void ResetState()
        {
            _pending = false;
            _active = 0;
            _ambushers.Clear();
            // The first ambush of a run is not held back by a cooldown.
            _sinceAmbush = float.MaxValue;
        }

        private void HandleRoomPopulated()
        {
            // Reserves from the last room went away with it.
            _ambushers.Clear();
            _active = 0;
            _pending = false;
            if (!Automatic || !settings.Enabled || roomManager.RoomsEntered < settings.QuietRooms ||
                _random.NextDouble() >= settings.ChancePerRoom)
            {
                return;
            }

            _pending = true;
            _delay = Mathf.Lerp(settings.DelayMinSeconds, settings.DelayMaxSeconds, (float)_random.NextDouble());
            _waited = 0f;
            _retry = 0f;
            roomManager.HoldExit();
        }

        private void Update()
        {
            // Nothing counts down on the title or results screens, or while a door is moving.
            if (!roomManager.CombatEnabled || roomManager.IsDoorOpening)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_sinceAmbush < float.MaxValue)
            {
                _sinceAmbush += dt;
            }

            if (_active > 0 && !AnyAlive())
            {
                _active = 0;
                _ambushers.Clear();
            }

            if (!_pending || !roomManager.IsFightOn)
            {
                return;
            }

            bool roomEmpty = roomManager.RemainingHostiles == 0;
            // An emptied room is not left waiting out a long delay.
            _delay -= dt;
            if (roomEmpty && _delay > 0.8f)
            {
                _delay = 0.8f;
            }

            // While there is still a fight, a running cooldown is simply waited out.
            if (_delay > 0f || (!roomEmpty && _sinceAmbush < settings.CooldownSeconds))
            {
                return;
            }

            _retry -= dt;
            if (_retry <= 0f && CanAmbush())
            {
                _retry = 0.25f;
                if (Spawn(AllPatterns))
                {
                    _pending = false;
                    roomManager.ReleaseExit();
                    return;
                }
            }

            _waited += dt;
            if (_waited >= settings.GiveUpSeconds)
            {
                _pending = false;
                roomManager.ReleaseExit();
            }
        }

        private bool AnyAlive()
        {
            for (int i = 0; i < _ambushers.Count; i++)
            {
                if (_ambushers[i].Actor.IsAlive)
                {
                    return true;
                }
            }

            return false;
        }

        private bool Spawn(IList<AmbushPattern> patterns)
        {
            RoomTemplate room = roomManager.CurrentRoom;
            GatherPoints(room);
            AmbushPattern pattern;
            Vector3 position = player.transform.position;
            if (!AmbushRules.TryPlan(settings, _random, _points, position, player.transform.forward, patterns, _plan,
                    out pattern, HardBias))
            {
                return false;
            }

            int arrived = 0;
            for (int i = 0; i < _plan.Count; i++)
            {
                Transform point = _transforms[_plan[i].Point];
                Vector3 toPlayer = position - point.position;
                toPlayer.y = 0f;
                Vector3 step = IsDoorway(point) ? point.forward : toPlayer.normalized;
                EnemyAI enemy = roomManager.Reinforce(_plan[i].Kind, point.position,
                    Quaternion.LookRotation(toPlayer.sqrMagnitude > 0.1f ? toPlayer : Vector3.forward));
                if (enemy == null)
                {
                    continue;
                }

                // Never less than half a second before anything can be thrown at the player.
                enemy.Arrive(step, Mathf.Max(0.5f, settings.ReactionWindowSeconds) + _plan[i].ExtraDelay);
                _ambushers.Add(enemy);
                if (arrived++ == 0)
                {
                    _active++;
                    _sinceAmbush = 0f;
                    if (OnAmbush != null)
                    {
                        OnAmbush(pattern);
                    }
                }

                Telegraph(pattern, enemy);
            }

            return arrived > 0;
        }

        private void Telegraph(AmbushPattern pattern, EnemyAI enemy)
        {
            Vector3 at = enemy.transform.position + Vector3.up * 1.4f;
            Sfx.PlayAt(AudioCue.AmbushSting, at);
            if (enemy.Kind == EnemyKind.Bruiser)
            {
                Sfx.PlayAt(AudioCue.ChargeRoar, at);
            }

            if (VFXPool.Instance != null)
            {
                VFXPool.Instance.Flash(at, new Color(1f, 0.25f, 0.1f), 5f);
            }

            if (OnArrival != null)
            {
                OnArrival(pattern, enemy);
            }
        }

        private void GatherPoints(RoomTemplate room)
        {
            _points.Clear();
            _transforms.Clear();
            AddPoints(room.AmbushPoints);
            AddPoints(room.SpawnPoints);
        }

        private void AddPoints(Transform[] candidates)
        {
            Vector3 eye = player.ViewCamera.transform.position;
            Vector3 feet = player.transform.position;
            NavMeshHit to;
            bool grounded = NavMesh.SamplePosition(feet, out to, 2f, NavMesh.AllAreas);
            for (int i = 0; i < candidates.Length; i++)
            {
                Vector3 position = candidates[i].position;
                NavMeshHit from;
                bool reachable = grounded && NavMesh.SamplePosition(position, out from, 0.6f, NavMesh.AllAreas) &&
                                 NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, _path) &&
                                 _path.status == NavMeshPathStatus.PathComplete;
                _points.Add(new AmbushPointInfo
                {
                    Position = position,
                    Doorway = IsDoorway(candidates[i]),
                    // Head or chest showing counts as seen.
                    Visible = !Physics.Linecast(eye, position + Vector3.up * 1.6f, GameLayers.SightMask,
                                  QueryTriggerInteraction.Ignore) ||
                              !Physics.Linecast(eye, position + Vector3.up * 1f, GameLayers.SightMask,
                                  QueryTriggerInteraction.Ignore),
                    Reachable = reachable,
                    Clear = !Physics.CheckCapsule(position + Vector3.up * 0.5f, position + Vector3.up * 1.4f, 0.4f,
                        GameLayers.LevelMask | (1 << GameLayers.Actor) | (1 << GameLayers.Prop),
                        QueryTriggerInteraction.Ignore)
                });
                _transforms.Add(candidates[i]);
            }
        }

        private static bool IsDoorway(Transform point)
        {
            return point.name.StartsWith("Door", StringComparison.Ordinal);
        }
    }
}
