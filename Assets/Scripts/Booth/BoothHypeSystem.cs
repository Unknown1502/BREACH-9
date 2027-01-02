using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using Breach.VFX;
using UnityEngine;

namespace Breach.Booth
{
    // The crowd's excitement. Skilful play fills it; full, the house goes wild for a few seconds.
    // Spectacle only: it never touches score, time or combat.
    [DisallowMultipleComponent]
    public sealed class BoothHypeSystem : MonoBehaviour
    {
        public const float Threshold = 100f;
        private const float FlashEverySeconds = 0.18f;

        [SerializeField] private GameManager game;
        [SerializeField] private BoothBroadcastState broadcast;
        [SerializeField, Min(0.5f)] private float celebrationSeconds = 4f;
        [Header("Points towards showtime")]
        [SerializeField] private float kill = 8f;
        [SerializeField] private float headshot = 20f;
        [SerializeField] private float kickFinish = 18f;
        [SerializeField] private float environmental = 22f;
        [SerializeField] private float chainBonus = 10f;
        [SerializeField] private float ambushAnswer = 15f;
        [SerializeField] private float fastAnswerMs = 600f;
        [SerializeField] private float cleanRoom = 15f;
        [SerializeField] private float disciplineBonus = 10f;
        [SerializeField, Min(1)] private int disciplineStreak = 5;
        [SerializeField] private float friendlyFirePenalty = 25f;

        private float _remaining;
        private float _flashIn;
        private int _flashes;
        private int _disciplined;
        private bool _cleanRoom;

        public float Value { get; private set; }
        // Highest the meter reached this run.
        public float Peak { get; private set; }
        public int Showtimes { get; private set; }
        public bool IsShowtime { get { return _remaining > 0f; } }
        public float CelebrationSeconds { get { return celebrationSeconds; } set { celebrationSeconds = value; } }

        private void Awake()
        {
            if (game == null)
            {
                game = FindObjectOfType<GameManager>();
            }
        }

        private void OnEnable()
        {
            game.OnKillReport += HandleKill;
            game.OnReaction += HandleReaction;
            game.Rooms.OnCivilianHit += HandleCivilianHit;
            game.Rooms.OnRoomPopulated += HandleRoomPopulated;
            game.Rooms.OnRoomCleared += HandleRoomCleared;
            game.Health.OnDamaged += HandleDamaged;
            game.Breach.OnBreachReset += ResetHype;
        }

        private void OnDisable()
        {
            if (game == null)
            {
                return;
            }

            game.OnKillReport -= HandleKill;
            game.OnReaction -= HandleReaction;
            if (game.Rooms != null)
            {
                game.Rooms.OnCivilianHit -= HandleCivilianHit;
                game.Rooms.OnRoomPopulated -= HandleRoomPopulated;
                game.Rooms.OnRoomCleared -= HandleRoomCleared;
            }

            if (game.Health != null)
            {
                game.Health.OnDamaged -= HandleDamaged;
            }

            if (game.Breach != null)
            {
                game.Breach.OnBreachReset -= ResetHype;
            }
        }

        public void ResetHype()
        {
            Value = 0f;
            Peak = 0f;
            Showtimes = 0;
            _remaining = 0f;
            _disciplined = 0;
            _cleanRoom = false;
        }

        private void Update()
        {
            if (_remaining <= 0f)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            _remaining -= dt;
            if (_remaining <= 0f)
            {
                Value = 0f;
                return;
            }

            _flashIn -= dt;
            if (_flashIn <= 0f && VFXPool.Instance != null)
            {
                _flashIn = FlashEverySeconds;
                // Marquee lights circling the challenger.
                float angle = ++_flashes * 2.2f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * 2.6f, 2.4f, Mathf.Sin(angle) * 2.6f);
                VFXPool.Instance.Flash(game.Player.transform.position + offset,
                    Color.HSVToRGB(Mathf.Repeat(_flashes * 0.17f, 1f), 0.75f, 1f), 6f);
            }
        }

        private void Add(float points)
        {
            if (IsShowtime || game.CurrentRun.State != GameState.Playing)
            {
                return;
            }

            Value = Mathf.Clamp(Value + points, 0f, Threshold);
            Peak = Mathf.Max(Peak, Value);
            if (Value < Threshold)
            {
                return;
            }

            _remaining = celebrationSeconds;
            _flashIn = 0f;
            Showtimes++;
            Sfx.Play(AudioCue.ShowtimeSting);
            broadcast.Post("SHOWTIME — THE HOUSE GOES WILD", FeedStyle.Alert);
            broadcast.Announce("SHOWTIME", "THE HOUSE GOES WILD", true);
        }

        private void HandleKill(KillReport report)
        {
            float points = report.Headshot ? headshot
                : report.Source == DamageSource.Kick ? kickFinish
                : report.Environmental ? environmental
                : kill;
            if (report.Chain >= 2)
            {
                points += chainBonus;
            }

            if (++_disciplined % disciplineStreak == 0)
            {
                points += disciplineBonus;
            }

            Add(points);
        }

        private void HandleReaction(double reactionMs, long bonus)
        {
            if (game.Ambushes.IsActive && reactionMs < fastAnswerMs)
            {
                Add(ambushAnswer);
            }
        }

        private void HandleCivilianHit(Actor actor, DamageInfo info)
        {
            _cleanRoom = false;
            _disciplined = 0;
            Add(-friendlyFirePenalty);
        }

        private void HandleDamaged(float amount, Vector3 from)
        {
            _cleanRoom = false;
        }

        private void HandleRoomPopulated()
        {
            _cleanRoom = true;
        }

        private void HandleRoomCleared()
        {
            if (_cleanRoom)
            {
                _cleanRoom = false;
                Add(cleanRoom);
            }
        }
    }
}
