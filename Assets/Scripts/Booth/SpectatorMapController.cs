using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Breach.Booth
{
    public enum MapMarker
    {
        Hostile,
        Civilian,
        Vip,
        Bounty,
        Threat,
        Exit
    }

    // A flat tactical view of the current room, drawn with pooled UI markers: no second camera.
    // The top of the map is world +Z; positions are relative to the room's centre.
    [DisallowMultipleComponent]
    public sealed class SpectatorMapController : MonoBehaviour
    {
        // Rooms are square, this far from centre to wall.
        public const float RoomHalf = 9f;
        private const float RefreshSeconds = 1f / 15f;

        private static readonly Color[] Colors =
        {
            new Color(1f, 0.24f, 0.2f), new Color(0.3f, 0.72f, 1f), new Color(1f, 0.85f, 0.2f),
            new Color(1f, 0.85f, 0.2f, 0.55f), new Color(1f, 0.55f, 0.1f), new Color(0.3f, 1f, 0.5f)
        };

        // Enough for the largest room plus every reserve.
        private static readonly int[] PoolSizes = { 12, 3, 1, 1, BoothBroadcastState.ThreatSlots, 1 };
        private static readonly float[] Sizes = { 30f, 26f, 30f, 62f, 40f, 34f };

        [SerializeField] private GameManager game;
        [SerializeField] private BoothBroadcastState broadcast;
        [SerializeField] private RectTransform playerMarker;

        private RectTransform[][] _pool;
        private Image _exit;
        private int[] _used;
        private float _refreshRemaining;

        public float Size { get { return ((RectTransform)transform).sizeDelta.x; } }
        public RectTransform PlayerMarker { get { return playerMarker; } }
        // Set by the crowd contracts.
        public Actor Bounty { get; set; }
        public Actor Vip { get; set; }

        public int Count(MapMarker kind)
        {
            return _used == null ? 0 : _used[(int)kind];
        }

        private void Awake()
        {
            _pool = new RectTransform[PoolSizes.Length][];
            _used = new int[PoolSizes.Length];
            // Rings and arrivals sit under the characters they mark.
            var order = new[]
            {
                MapMarker.Exit, MapMarker.Threat, MapMarker.Bounty, MapMarker.Civilian, MapMarker.Hostile, MapMarker.Vip
            };
            foreach (MapMarker kind in order)
            {
                int k = (int)kind;
                _pool[k] = new RectTransform[PoolSizes[k]];
                for (int i = 0; i < PoolSizes[k]; i++)
                {
                    var marker = new GameObject(kind.ToString(), typeof(RectTransform), typeof(Image));
                    var rect = (RectTransform)marker.transform;
                    rect.SetParent(transform, false);
                    rect.sizeDelta = Vector2.one * Sizes[k];
                    if (kind == MapMarker.Civilian || kind == MapMarker.Threat)
                    {
                        rect.localEulerAngles = new Vector3(0f, 0f, 45f);
                    }

                    var image = marker.GetComponent<Image>();
                    image.color = Colors[k];
                    image.raycastTarget = false;
                    marker.SetActive(false);
                    _pool[k][i] = rect;
                }
            }

            _exit = _pool[(int)MapMarker.Exit][0].GetComponent<Image>();
            playerMarker.SetAsLastSibling();
            playerMarker.gameObject.SetActive(false);
        }

        private void Update()
        {
            _refreshRemaining -= Time.unscaledDeltaTime;
            if (_refreshRemaining > 0f)
            {
                return;
            }

            _refreshRemaining = RefreshSeconds;
            Refresh();
        }

        private void Refresh()
        {
            for (int k = 0; k < _used.Length; k++)
            {
                _used[k] = 0;
            }

            RoomTemplate room = game.Rooms.CurrentRoom;
            if (room != null)
            {
                Vector3 centre = room.transform.position;
                playerMarker.anchoredPosition = ToMap(game.Player.transform.position, centre);
                playerMarker.localEulerAngles = new Vector3(0f, 0f, -game.Player.transform.eulerAngles.y);

                for (int i = 0; i < room.ActiveCount; i++)
                {
                    Actor actor = room.Active(i).Actor;
                    if (actor.IsAlive)
                    {
                        Place(actor == Bounty ? MapMarker.Bounty : MapMarker.Hostile, actor.transform.position, centre);
                        if (actor == Bounty)
                        {
                            Place(MapMarker.Hostile, actor.transform.position, centre);
                        }
                    }
                }

                for (int i = 0; i < room.Civilians.Length; i++)
                {
                    Actor actor = room.Civilians[i].GetComponent<Actor>();
                    if (actor.gameObject.activeSelf && actor.IsAlive)
                    {
                        Place(actor == Vip ? MapMarker.Vip : MapMarker.Civilian, actor.transform.position, centre);
                    }
                }

                Vector3 threat;
                for (int i = 0; i < BoothBroadcastState.ThreatSlots; i++)
                {
                    if (broadcast.TryGetThreat(i, out threat))
                    {
                        Place(MapMarker.Threat, threat, centre);
                    }
                }

                if (room.Exit != null)
                {
                    Place(MapMarker.Exit, room.Exit.transform.position, centre);
                    Color exit = Colors[(int)MapMarker.Exit];
                    // Dim until the door is armed: then it is the objective.
                    exit.a = game.Rooms.ArmedDoor == room.Exit ? 1f : 0.3f;
                    _exit.color = exit;
                }
            }

            playerMarker.gameObject.SetActive(room != null);
            for (int k = 0; k < _pool.Length; k++)
            {
                for (int i = 0; i < _pool[k].Length; i++)
                {
                    bool on = i < _used[k];
                    if (_pool[k][i].gameObject.activeSelf != on)
                    {
                        _pool[k][i].gameObject.SetActive(on);
                    }
                }
            }
        }

        private void Place(MapMarker kind, Vector3 world, Vector3 centre)
        {
            int k = (int)kind;
            if (_used[k] < _pool[k].Length)
            {
                _pool[k][_used[k]++].anchoredPosition = ToMap(world, centre);
            }
        }

        private Vector2 ToMap(Vector3 world, Vector3 centre)
        {
            float x = Mathf.Clamp((world.x - centre.x) / (RoomHalf * 2f), -0.5f, 0.5f);
            float y = Mathf.Clamp((world.z - centre.z) / (RoomHalf * 2f), -0.5f, 0.5f);
            return new Vector2(x, y) * Size;
        }
    }
}
