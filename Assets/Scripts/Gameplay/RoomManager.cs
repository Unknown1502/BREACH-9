using System;
using System.Collections.Generic;
using Breach.Core;
using Breach.Enemies;
using Breach.Player;
using Breach.VFX;
using UnityEngine;
using UnityEngine.AI;

namespace Breach.Gameplay
{
    // Walks the player round the room loop: arm a door, populate the room behind it,
    // confirm every hostile is dead, arm the next door.
    [DisallowMultipleComponent]
    public sealed class RoomManager : MonoBehaviour
    {
        private const float DoorRange = 5.5f;
        // How far past the door someone has to be to count as inside.
        private const float DoorStep = 0.8f;
        // From somebody falling, or being shot while they wait, to joining the fight.
        private const float JoinSeconds = 0.5f;

        [SerializeField] private DualDoorBreach breachController;
        [SerializeField] private PlayerController player;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerMelee playerMelee;
        [SerializeField] private Doorway lobbyDoor;
        [SerializeField] private Doorway[] doorways;
        [SerializeField] private RoomTemplate[] rooms;
        [SerializeField] private GameObject lobbyLights;
        // Whoever kicks the first door in has only just found the trigger. That room is as full as any
        // other and pays as much, but its people join in one at a time, the bruiser last.
        [SerializeField, Min(0f)] private float firstRoomDelay = 1.1f;
        [Tooltip("Game seconds until the next one joins in. Somebody falling brings them in at once.")]
        [SerializeField, Min(0f)] private float firstRoomStagger = 4f;

        // slot-independent notifications for GameManager
        public event Action<Actor, DamageInfo, long> OnEnemyKilled;
        public event Action<Actor, DamageInfo> OnCivilianHit;
        public event Action<Actor, DamageInfo> OnDecoyHit;
        public event Action<Vector3> OnLootSecured;
        public event Action OnRoomCleared;
        public event Action<Actor, DamageInfo> OnEnemyDamaged;
        public event Action<EnemyAI> OnEnemyThreat;
        public event Action<EnemyAI> OnEnemyAttackLanded;
        // A room has just been filled, before its door has finished opening.
        public event Action OnRoomPopulated;
        // Lets a crowd contract adjust who is waiting behind the next door.
        public Func<EnemyKind[], EnemyKind[]> PlanModifier { get; set; }

        private readonly RoomState _roomState = new RoomState();
        private readonly List<Actor> _actors = new List<Actor>(96);
        // Cached: during scene unload the actors may already be destroyed when we unsubscribe.
        private readonly List<EnemyAI> _enemies = new List<EnemyAI>(64);
        private Doorway _armed;
        private Doorway _trailing;
        // Swinging shut behind the player; what is beyond it goes dark once it has closed.
        private Doorway _shutting;
        private RoomTemplate _room;
        private RoomTemplate _previous;
        private NavMeshDataInstance _navMesh;
        private double _activationRealtime;
        private int _visit;
        // How many are taking turns to join in: everybody in the first kicked room, nobody elsewhere.
        private int _queued;
        private bool _combatEnabled;
        private bool _doorOpening;
        private bool _doorInReach;
        private bool _exitHeld;
        private float _restScale = 1f;

        public int RemainingHostiles { get { return _roomState.RemainingHostiles; } }
        public bool IsRoomActive { get { return _roomState.IsActive && !_roomState.IsRoomCleared; } }
        public RoomTemplate CurrentRoom { get { return _room; } }
        public Doorway ArmedDoor { get { return _armed; } }
        public RoomTemplate[] Rooms { get { return rooms; } }
        public Doorway[] Doorways { get { return doorways; } }
        public int RoomsEntered { get { return _visit; } }
        public bool IsDoorOpening { get { return _doorOpening; } }
        // The next door is waiting to be chosen. ArmedDoor alone is also set while it swings open.
        public bool IsExitReady { get { return _armed != null && !_doorOpening; } }
        // Inside a populated room whose exit is not yet open.
        public bool IsFightOn { get { return _room != null && !_doorOpening && _armed == null && _combatEnabled; } }
        // Over the moment a door is chosen, whichever script asks first.
        public bool DoorChoiceAvailable { get { return _doorInReach && !_doorOpening; } }
        // Pressure from the house: how much of their usual pause enemies take between attacks.
        public float RestScale
        {
            get { return _restScale; }
            set
            {
                _restScale = value;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    _enemies[i].RestScale = value;
                }
            }
        }


        // False on the title and results screens: enemies stop acting.
        public bool CombatEnabled
        {
            get { return _combatEnabled; }
            set
            {
                if (_combatEnabled == value)
                {
                    return;
                }

                _combatEnabled = value;
                if (!value && _room != null)
                {
                    for (int i = 0; i < _room.ActiveCount; i++)
                    {
                        _room.Active(i).StandDown();
                    }
                }
            }
        }

        private void Awake()
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                RoomTemplate room = rooms[i];
                for (int j = 0; j < room.Enemies.Length; j++)
                {
                    _actors.Add(room.Enemies[j].GetComponent<Actor>());
                    _enemies.Add(room.Enemies[j]);
                }

                for (int j = 0; j < room.Civilians.Length; j++)
                {
                    _actors.Add(room.Civilians[j].GetComponent<Actor>());
                }

                for (int j = 0; j < room.Decoys.Length; j++)
                {
                    _actors.Add(room.Decoys[j]);
                }
            }

            BuildNavMesh();
        }

        private void Start()
        {
            SceneWarmup.Run(player.ViewCamera, rooms);
            ResetRooms();
        }

        private void OnEnable()
        {
            breachController.OnBreachStarted += HandleBreachStarted;
            breachController.OnBreachComplete += HandleBreachComplete;
            breachController.OnBreachReset += ResetRooms;
            for (int i = 0; i < _actors.Count; i++)
            {
                _actors[i].OnDied += HandleDied;
                _actors[i].OnDamaged += HandleDamaged;
            }

            for (int i = 0; i < _enemies.Count; i++)
            {
                _enemies[i].OnThreatCue += HandleThreatCue;
                _enemies[i].OnAttackLanded += HandleAttackLanded;
            }

            for (int i = 0; i < rooms.Length; i++)
            {
                if (rooms[i].Loot != null)
                {
                    rooms[i].Loot.OnSecured += HandleLoot;
                }
            }
        }

        private void OnDisable()
        {
            breachController.OnBreachStarted -= HandleBreachStarted;
            breachController.OnBreachComplete -= HandleBreachComplete;
            breachController.OnBreachReset -= ResetRooms;
            for (int i = 0; i < _actors.Count; i++)
            {
                _actors[i].OnDied -= HandleDied;
                _actors[i].OnDamaged -= HandleDamaged;
            }

            for (int i = 0; i < _enemies.Count; i++)
            {
                _enemies[i].OnThreatCue -= HandleThreatCue;
                _enemies[i].OnAttackLanded -= HandleAttackLanded;
            }

            for (int i = 0; i < rooms.Length; i++)
            {
                if (rooms[i].Loot != null)
                {
                    rooms[i].Loot.OnSecured -= HandleLoot;
                }
            }
        }

        private void OnDestroy()
        {
            _navMesh.Remove();
        }

        private void Update()
        {
            _doorInReach = false;
            if (IsExitReady)
            {
                float depth = _armed.DepthOf(player.transform.position);
                Vector3 local = _armed.transform.InverseTransformPoint(player.transform.position);
                _doorInReach = _armed.IsClosed && depth < 0f && depth > -DoorRange && Mathf.Abs(local.x) < 3.5f;
            }

            breachController.DoorwayInRange = DoorChoiceAvailable;

            // Shut the door behind the player once they, and everyone they have to beat, are inside.
            if (_trailing != null && _trailing.DepthOf(player.transform.position) > 2.6f && !IsAnyoneOutside(_trailing))
            {
                _trailing.Close();
                _shutting = _trailing;
                _trailing = null;
            }

            if (_shutting != null && _shutting.IsClosed)
            {
                BringIn(_shutting);
                _shutting = null;
                Show(_room, null, false);
                for (int i = 0; i < rooms.Length; i++)
                {
                    rooms[i].PutCastAway(_room);
                }
            }
        }

        // An enemy that followed the player out must be able to come back, or the room never clears.
        private bool IsAnyoneOutside(Doorway door)
        {
            for (int i = 0; i < _room.ActiveCount; i++)
            {
                Actor actor = _room.Active(i).Actor;
                if (actor.IsAlive && door.DepthOf(actor.transform.position) < DoorStep)
                {
                    return true;
                }
            }

            return false;
        }

        // Someone who darted back out while the door was swinging comes in with it.
        private void BringIn(Doorway door)
        {
            for (int i = 0; i < _room.ActiveCount; i++)
            {
                Actor actor = _room.Active(i).Actor;
                Vector3 local = door.transform.InverseTransformPoint(actor.transform.position);
                if (actor.IsAlive && local.z < 0.5f)
                {
                    actor.MoveTo(door.transform.TransformPoint(new Vector3(Mathf.Clamp(local.x, -1f, 1f), 0.05f, 1f)));
                }
            }
        }

        // The only rooms that can be seen: the one the player is in, and one through an open door.
        private void Show(RoomTemplate here, RoomTemplate beyond, bool lobby)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                rooms[i].SetShown(rooms[i] == here || rooms[i] == beyond);
            }

            if (lobbyLights != null)
            {
                lobbyLights.SetActive(lobby);
            }
        }

        public void ResetRooms()
        {
            _roomState.Reset();
            _visit = 0;
            _queued = 0;
            _room = null;
            _previous = null;
            _trailing = null;
            _shutting = null;
            _activationRealtime = 0d;
            _doorOpening = false;
            _exitHeld = false;
            for (int i = 0; i < doorways.Length; i++)
            {
                doorways[i].SnapClosed();
            }

            for (int i = 0; i < rooms.Length; i++)
            {
                rooms[i].Clear(0);
            }

            Show(null, null, true);

            playerMelee.ResetMelee();
            _armed = lobbyDoor;
            breachController.BindDoorway(_armed.LeftLeaf, _armed.RightLeaf);
        }

        private void HandleBreachStarted(EntryType entryType)
        {
            bool fast = entryType == EntryType.FastEntry;
            int index = _visit % rooms.Length;
            _previous = _room;
            _room = rooms[index];
            _roomState.Reset();
            _queued = 0;
            _exitHeld = false;

            _shutting = null;
            Show(_room, _previous, _previous == null);
            playerMelee.ResetMelee();
            Vector3 entry = _armed.transform.position;
            EnemyKind[] plan = EncounterPlan.Build(index, fast);
            if (PlanModifier != null)
            {
                plan = PlanModifier(plan);
            }

            _room.Populate(plan, fast, _visit / rooms.Length + _visit, entry, player, playerHealth);
            // Count kills from now: enemies can be shot while the door is still swinging.
            if (_room.ActiveCount > 0)
            {
                _roomState.Activate(_room.ActiveCount);
            }

            _doorOpening = true;
            _activationRealtime = Time.realtimeSinceStartupAsDouble;
            playerMelee.PlayDoorKick();
            if (OnRoomPopulated != null)
            {
                OnRoomPopulated();
            }
        }

        private void HandleBreachComplete(EntryType entryType)
        {
            if (_room == null || _room.ActiveCount == 0)
            {
                return;
            }

            _doorOpening = false;
            _activationRealtime = Time.realtimeSinceStartupAsDouble;
            _trailing = _armed;
            _armed = null;
            _visit++;
            if (_roomState.IsRoomCleared)
            {
                TryArmExit();
                return;
            }

            if (!_combatEnabled)
            {
                return;
            }

            bool fast = entryType == EntryType.FastEntry;
            if (fast && _visit == 1)
            {
                _queued = _room.ActiveCount;
                float turn = firstRoomDelay;
                for (int i = 0; i < _queued; i++)
                {
                    // Somebody shot through the opening door takes no turn.
                    if (InTurn(i).Actor.IsAlive)
                    {
                        InTurn(i).Alert(turn);
                        turn += firstRoomStagger;
                    }
                }

                return;
            }

            float delay = fast ? 0.35f : 0.7f;
            for (int i = 0; i < _room.ActiveCount; i++)
            {
                _room.Active(i).Alert(delay + UnityEngine.Random.Range(0f, 0.6f) * _restScale);
            }
        }

        // The order they join in: as they came, but bruisers last.
        private EnemyAI InTurn(int turn)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < _queued; i++)
                {
                    EnemyAI enemy = _room.Active(i);
                    bool last = enemy.Kind == EnemyKind.Bruiser;
                    if (last == (pass == 1) && turn-- == 0)
                    {
                        return enemy;
                    }
                }
            }

            return null;
        }

        private void HandleDied(Actor actor, DamageInfo info)
        {
            if (actor.Faction != Faction.Hostile || _room == null)
            {
                return;
            }

            int slot = -1;
            for (int i = 0; i < _room.ActiveCount; i++)
            {
                if (_room.Active(i).Actor == actor)
                {
                    slot = i;
                }
            }

            if (!_roomState.TryRegisterKill(slot))
            {
                return;
            }

            long reactionMs = (long)Math.Max(0d, (Time.realtimeSinceStartupAsDouble - _activationRealtime) * 1000d);
            if (OnEnemyKilled != null)
            {
                OnEnemyKilled(actor, info, reactionMs);
            }

            // Whoever falls brings in the next.
            for (int i = 0; i < _queued; i++)
            {
                if (InTurn(i).Hurry(JoinSeconds))
                {
                    break;
                }
            }

            // The exit is armed once the entrance has finished opening.
            TryArmExit();
        }

        // An ambush still to come keeps the room from counting as cleared.
        public void HoldExit()
        {
            _exitHeld = true;
        }

        public void ReleaseExit()
        {
            _exitHeld = false;
            TryArmExit();
        }

        // Add one hostile to the fight in progress. It must be alerted by the caller.
        public EnemyAI Reinforce(EnemyKind kind, Vector3 position, Quaternion rotation)
        {
            if (!IsFightOn)
            {
                return null;
            }

            EnemyAI enemy = _room.Reinforce(kind, position, rotation, player, playerHealth);
            if (enemy != null)
            {
                _roomState.Reinforce();
            }

            return enemy;
        }

        private void TryArmExit()
        {
            if (_room != null && _armed == null && !_doorOpening && !_exitHeld && _roomState.IsRoomCleared)
            {
                ArmExit();
            }
        }

        private void HandleThreatCue(EnemyAI enemy)
        {
            if (_combatEnabled && OnEnemyThreat != null)
            {
                OnEnemyThreat(enemy);
            }
        }

        private void HandleAttackLanded(EnemyAI enemy)
        {
            if (OnEnemyAttackLanded != null)
            {
                OnEnemyAttackLanded(enemy);
            }
        }

        private void HandleDamaged(Actor actor, DamageInfo info)
        {
            // Nobody is shot at and goes on waiting. A bruiser would: body shots do not interrupt it.
            for (int i = 0; i < _queued; i++)
            {
                if (_room.Active(i).Actor == actor)
                {
                    _room.Active(i).Hurry(JoinSeconds);
                }
            }

            if (actor.Faction == Faction.Hostile && OnEnemyDamaged != null)
            {
                OnEnemyDamaged(actor, info);
            }
            else if (actor.Faction == Faction.Civilian && OnCivilianHit != null)
            {
                OnCivilianHit(actor, info);
            }
            else if (actor.Faction == Faction.Decoy && OnDecoyHit != null)
            {
                OnDecoyHit(actor, info);
            }
        }

        private void HandleLoot(Vector3 position)
        {
            if (OnLootSecured != null)
            {
                OnLootSecured(position);
            }
        }

        private void ArmExit()
        {
            _armed = _room.Exit;
            _armed.SnapClosed();
            breachController.BindDoorway(_armed.LeftLeaf, _armed.RightLeaf);
            if (OnRoomCleared != null)
            {
                OnRoomCleared();
            }
        }

        // Baked at load from the static level colliders; no navigation package needed.
        private void BuildNavMesh()
        {
            var sources = new List<NavMeshBuildSource>();
            var bounds = new Bounds(new Vector3(27f, 1f, 4f), new Vector3(84f, 8f, 60f));
            NavMeshBuilder.CollectSources(bounds, GameLayers.LevelMask, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.45f;
            settings.agentClimb = 0.25f;
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            _navMesh = NavMesh.AddNavMeshData(data);
        }
    }
}
