using System.Text;
using Breach.Enemies;
using Breach.Player;
using UnityEngine;

namespace Breach.Gameplay
{
    // One authored room: its pooled cast, spawn and cover points, props and exit.
    [DisallowMultipleComponent]
    public sealed class RoomTemplate : MonoBehaviour
    {
        [SerializeField] private string displayName;
        [SerializeField] private Doorway exit;
        [SerializeField] private GameObject lights;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private Transform[] coverPoints;
        // Side entrances an ambush can use; names starting "Door" are doorways.
        [SerializeField] private Transform[] ambushPoints;
        [SerializeField] private EnemyAI[] enemies;
        [SerializeField] private CivilianAI[] civilians;
        [SerializeField] private Actor[] decoys;
        [SerializeField] private PhysicsProp[] props;
        [SerializeField] private LootObjective loot;
        // Everything strictly inside the room's own walls. The shell stays drawn: neighbours look at it.
        [SerializeField] private Renderer[] interior;
        [SerializeField] private Bounds inside;

        private readonly EnemyAI[] _active = new EnemyAI[12];
        private string _screenName;
        private int[] _order;
        // Characters and props, which can end up in the next room.
        private Transform[] _movers;
        private Transform[] _anchors;
        private Renderer[][] _moverParts;

        // The key statistics are kept under.
        public string DisplayName { get { return displayName; } }
        public string ScreenName { get { return _screenName ?? (_screenName = Title(displayName)); } }
        public Doorway Exit { get { return exit; } }
        public EnemyAI[] Enemies { get { return enemies; } }
        public Transform[] SpawnPoints { get { return spawnPoints; } }
        public Transform[] AmbushPoints { get { return ambushPoints; } }
        public CivilianAI[] Civilians { get { return civilians; } }
        public Actor[] Decoys { get { return decoys; } }
        public PhysicsProp[] Props { get { return props; } }
        public LootObjective Loot { get { return loot; } }
        public int ActiveCount { get; private set; }
        // Every lamp of the room, lit or not.
        public Light[] Lamps
        {
            get { return lights != null ? lights.GetComponentsInChildren<Light>(true) : new Light[0]; }
        }

        // "VipLounge" as it is read off a screen.
        public static string Title(string name)
        {
            var words = new StringBuilder(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]))
                {
                    words.Append(' ');
                }

                words.Append(char.ToUpperInvariant(name[i]));
            }

            return words.ToString();
        }

        public EnemyAI Active(int slot)
        {
            return slot >= 0 && slot < ActiveCount ? _active[slot] : null;
        }

        // A room behind closed doors is neither lit nor drawn. Collisions and logic carry on.
        public void SetShown(bool on)
        {
            if (lights != null)
            {
                lights.SetActive(on);
            }

            for (int i = 0; i < interior.Length; i++)
            {
                if (interior[i] != null)
                {
                    interior[i].forceRenderingOff = !on;
                }
            }

            FindMovers();
            for (int i = 0; i < _movers.Length; i++)
            {
                // Something that has left the room stays visible where it is.
                bool hide = !on && IsInside(i);
                Renderer[] parts = _moverParts[i];
                for (int j = 0; j < parts.Length; j++)
                {
                    parts[j].forceRenderingOff = hide;
                }
            }
        }

        // The door has shut behind the player and there is no way back: anyone not in the room with
        // them stops thinking, animating and colliding until their own room is filled again.
        public void PutCastAway(RoomTemplate here)
        {
            FindMovers();
            int cast = _movers.Length - props.Length;
            for (int i = 0; i < cast; i++)
            {
                if (!_movers[i].gameObject.activeSelf || here.Holds(_anchors[i].position))
                {
                    continue;
                }

                Actor actor = _movers[i].GetComponent<Actor>();
                if (this != here || !actor.IsAlive)
                {
                    actor.Despawn();
                }
            }
        }

        // Inside these four walls, or leaning on them.
        private bool Holds(Vector3 at)
        {
            return Mathf.Abs(at.x - inside.center.x) < inside.extents.x + 0.8f &&
                   Mathf.Abs(at.z - inside.center.z) < inside.extents.z + 0.8f;
        }

        // Pooled characters set themselves up the first time they are switched on.
        public void WakeCast()
        {
            for (int i = 0; i < enemies.Length; i++)
            {
                enemies[i].gameObject.SetActive(true);
            }

            for (int i = 0; i < civilians.Length; i++)
            {
                civilians[i].gameObject.SetActive(true);
            }

            for (int i = 0; i < decoys.Length; i++)
            {
                decoys[i].gameObject.SetActive(true);
            }
        }

        // A dead body leaves its root behind, so characters are found by their hips.
        private bool IsInside(int mover)
        {
            Vector3 at = _anchors[mover].position;
            return inside.Contains(new Vector3(at.x, inside.center.y, at.z));
        }

        private void FindMovers()
        {
            if (_movers != null)
            {
                return;
            }

            _movers = new Transform[enemies.Length + civilians.Length + decoys.Length + props.Length];
            int count = 0;
            for (int i = 0; i < enemies.Length; i++) _movers[count++] = enemies[i].transform;
            for (int i = 0; i < civilians.Length; i++) _movers[count++] = civilians[i].transform;
            for (int i = 0; i < decoys.Length; i++) _movers[count++] = decoys[i].transform;
            for (int i = 0; i < props.Length; i++) _movers[count++] = props[i].transform;
            _moverParts = new Renderer[count][];
            _anchors = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                _moverParts[i] = _movers[i].GetComponentsInChildren<Renderer>(true);
                Ragdoll ragdoll = _movers[i].GetComponentInChildren<Ragdoll>(true);
                _anchors[i] = ragdoll != null ? ragdoll.Bodies[0].transform : _movers[i];
            }
        }

        // Restore props and put every pooled character away.
        public void Clear(int variation)
        {
            for (int i = 0; i < enemies.Length; i++)
            {
                enemies[i].StandDown();
                enemies[i].Actor.Despawn();
            }

            for (int i = 0; i < civilians.Length; i++)
            {
                civilians[i].GetComponent<Actor>().Despawn();
            }

            for (int i = 0; i < decoys.Length; i++)
            {
                decoys[i].Despawn();
            }

            for (int i = 0; i < props.Length; i++)
            {
                // Every other visit nudges alternate props so rooms do not replay identically.
                Vector3 offset = variation % 2 == 1 && i % 3 == 0
                    ? new Vector3(i % 2 == 0 ? 0.6f : -0.6f, 0f, 0f)
                    : Vector3.zero;
                props[i].ResetProp(offset);
            }

            if (loot != null)
            {
                loot.Disarm();
            }

            ActiveCount = 0;
        }

        // Entry point is where the player comes in; FAST packs hostiles near it, SAFE pushes them back.
        public int Populate(EnemyKind[] plan, bool fastEntry, int variation, Vector3 entryPoint,
            PlayerController player, PlayerHealth health)
        {
            Clear(variation);
            SortSpawnPoints(entryPoint, fastEntry);
            int spawn = variation % 2;

            for (int i = 0; i < plan.Length && ActiveCount < _active.Length && spawn < spawnPoints.Length; i++)
            {
                EnemyAI enemy = TakeFromPool(plan[i]);
                if (enemy == null)
                {
                    continue;
                }

                Place(enemy.Actor, spawnPoints[_order[spawn++]], entryPoint);
                enemy.Prepare(player, health, coverPoints);
                _active[ActiveCount++] = enemy;
            }

            int civilianCount = Mathf.Min(civilians.Length, fastEntry ? 1 : 2);
            for (int i = 0; i < civilianCount; i++)
            {
                int index = spawnPoints.Length - 1 - i;
                Actor actor = civilians[i].GetComponent<Actor>();
                Place(actor, spawnPoints[_order[index]], entryPoint);
                civilians[i].Prepare(player);
            }

            if (fastEntry && decoys.Length > 0 && spawn < spawnPoints.Length - civilianCount)
            {
                Place(decoys[0], spawnPoints[_order[spawn]], entryPoint);
            }

            if (loot != null)
            {
                loot.Arm(player);
            }

            return ActiveCount;
        }

        // Bring one reserve into a fight already under way. Null if that archetype is used up.
        public EnemyAI Reinforce(EnemyKind kind, Vector3 position, Quaternion rotation, PlayerController player,
            PlayerHealth health)
        {
            EnemyAI enemy = ActiveCount < _active.Length ? TakeFromPool(kind) : null;
            if (enemy == null)
            {
                return null;
            }

            enemy.Actor.Spawn(position, rotation);
            enemy.Prepare(player, health, coverPoints);
            _active[ActiveCount++] = enemy;
            return enemy;
        }

        private void SortSpawnPoints(Vector3 entryPoint, bool nearestFirst)
        {
            if (_order == null)
            {
                _order = new int[spawnPoints.Length];
            }

            for (int i = 0; i < _order.Length; i++)
            {
                _order[i] = i;
            }

            // Insertion sort by distance; a dozen points at most.
            for (int i = 1; i < _order.Length; i++)
            {
                int value = _order[i];
                float distance = (spawnPoints[value].position - entryPoint).sqrMagnitude;
                int j = i - 1;
                while (j >= 0 && ((spawnPoints[_order[j]].position - entryPoint).sqrMagnitude > distance) == nearestFirst)
                {
                    _order[j + 1] = _order[j];
                    j--;
                }

                _order[j + 1] = value;
            }
        }

        private EnemyAI TakeFromPool(EnemyKind kind)
        {
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i].Kind == kind && !enemies[i].gameObject.activeSelf)
                {
                    return enemies[i];
                }
            }

            return null;
        }

        private static void Place(Actor actor, Transform point, Vector3 lookAt)
        {
            Vector3 direction = lookAt - point.position;
            direction.y = 0f;
            actor.Spawn(point.position, Quaternion.LookRotation(direction.sqrMagnitude > 0.1f ? direction : Vector3.forward));
        }
    }
}
