using System.Collections.Generic;

namespace Breach.Analytics
{
    public enum ThreatOutcome
    {
        Open,
        Answered,
        Unanswered,
        // Hit too soon after the cue to have been a response to it.
        Anticipated
    }

    // One attack the player was warned about. Times are milliseconds from the cue; -1 means "never".
    public sealed class ThreatRecord
    {
        public int Id { get; internal set; }
        public int AttackerId { get; internal set; }
        public string Room { get; internal set; }
        public string Archetype { get; internal set; }
        public bool DuringAmbush { get; internal set; }
        public double CueSeconds { get; internal set; }
        public ThreatOutcome Outcome { get; internal set; }
        public double ReactionMs { get; internal set; }
        public double FirstShotMs { get; internal set; }
        public double FirstHitMs { get; internal set; }
        // Set once per attacker, on its first threat: first cue to death.
        public double EliminationMs { get; internal set; }
        public bool Eliminated { get; internal set; }
        public bool DamagedBeforeResponse { get; internal set; }
    }

    // Measured gameplay response latency: the gap between an attack's first observable cue and the
    // first damaging hit or kick on that attacker. It is not a measure of thinking speed.
    // Callers pass a monotonic clock in seconds that time scale does not touch.
    public sealed class ReactionTimeTracker
    {
        private sealed class Attacker
        {
            public readonly List<ThreatRecord> Threats = new List<ThreatRecord>(4);
            public double LastHit = double.NegativeInfinity;
        }

        private readonly List<ThreatRecord> _records = new List<ThreatRecord>(64);
        private readonly List<ThreatRecord> _open = new List<ThreatRecord>(8);
        private readonly Dictionary<int, Attacker> _attackers = new Dictionary<int, Attacker>(32);
        // Never goes back, so a record from an earlier run cannot be confused with a new one.
        private int _nextId = 1;

        public ReactionTimeTracker(double responseWindowSeconds = 4.0, double minimumValidSeconds = 0.1,
            double engagedSeconds = 1.0)
        {
            ResponseWindowSeconds = responseWindowSeconds;
            MinimumValidSeconds = minimumValidSeconds;
            EngagedSeconds = engagedSeconds;
        }

        public double ResponseWindowSeconds { get; set; }
        public double MinimumValidSeconds { get; set; }
        // A cue from an attacker hit this recently is part of a fight already under way.
        public double EngagedSeconds { get; set; }

        public IReadOnlyList<ThreatRecord> Records { get { return _records; } }

        // Returns the new record, or null when this is not a new threat.
        public ThreatRecord Cue(int attackerId, string room, string archetype, bool duringAmbush, double now)
        {
            Update(now);
            Attacker attacker = Find(attackerId, true);
            if (OpenFor(attackerId) != null || now - attacker.LastHit < EngagedSeconds)
            {
                return null;
            }

            var record = new ThreatRecord
            {
                Id = _nextId++,
                AttackerId = attackerId,
                Room = room,
                Archetype = archetype,
                DuringAmbush = duringAmbush,
                CueSeconds = now,
                ReactionMs = -1d,
                FirstShotMs = -1d,
                FirstHitMs = -1d,
                EliminationMs = -1d
            };
            _records.Add(record);
            _open.Add(record);
            attacker.Threats.Add(record);
            return record;
        }

        public void Shot(double now)
        {
            Update(now);
            for (int i = 0; i < _open.Count; i++)
            {
                if (_open[i].FirstShotMs < 0d)
                {
                    _open[i].FirstShotMs = Since(_open[i], now);
                }
            }
        }

        // A damaging hit or kick by the player. Returns the record this hit answered, if any.
        public ThreatRecord Hit(int attackerId, bool bullet, double now)
        {
            Update(now);
            Attacker attacker = Find(attackerId, true);
            attacker.LastHit = now;
            if (attacker.Threats.Count == 0)
            {
                return null;
            }

            ThreatRecord latest = attacker.Threats[attacker.Threats.Count - 1];
            if (latest.Outcome == ThreatOutcome.Unanswered)
            {
                return null;
            }

            if (bullet && latest.FirstHitMs < 0d)
            {
                latest.FirstHitMs = Since(latest, now);
            }

            if (latest.Outcome != ThreatOutcome.Open)
            {
                return null;
            }

            _open.Remove(latest);
            double elapsed = now - latest.CueSeconds;
            if (elapsed < MinimumValidSeconds)
            {
                latest.Outcome = ThreatOutcome.Anticipated;
                return null;
            }

            latest.Outcome = ThreatOutcome.Answered;
            latest.ReactionMs = elapsed * 1000d;
            return latest;
        }

        public void AttackerHurtPlayer(int attackerId, double now)
        {
            Update(now);
            ThreatRecord open = OpenFor(attackerId);
            if (open != null)
            {
                open.DamagedBeforeResponse = true;
            }
        }

        public void Eliminated(int attackerId, double now)
        {
            Update(now);
            Attacker attacker = Find(attackerId, false);
            if (attacker == null)
            {
                return;
            }

            for (int i = 0; i < attacker.Threats.Count; i++)
            {
                ThreatRecord record = attacker.Threats[i];
                record.Eliminated = true;
                if (i == 0)
                {
                    record.EliminationMs = Since(record, now);
                }

                if (record.Outcome == ThreatOutcome.Open)
                {
                    record.Outcome = ThreatOutcome.Unanswered;
                    _open.Remove(record);
                }
            }

            _attackers.Remove(attackerId);
        }

        // Threats left alone past the response window are unanswered, not slow.
        public void Update(double now)
        {
            for (int i = _open.Count - 1; i >= 0; i--)
            {
                if (now - _open[i].CueSeconds > ResponseWindowSeconds)
                {
                    _open[i].Outcome = ThreatOutcome.Unanswered;
                    _open.RemoveAt(i);
                }
            }
        }

        // End of a room or a run: nothing still open can be answered, and pooled enemies start afresh.
        public void CloseAll(double now)
        {
            Update(now);
            for (int i = 0; i < _open.Count; i++)
            {
                _open[i].Outcome = ThreatOutcome.Unanswered;
            }

            _open.Clear();
            _attackers.Clear();
        }

        public void Reset()
        {
            _records.Clear();
            _open.Clear();
            _attackers.Clear();
        }

        private static double Since(ThreatRecord record, double now)
        {
            return (now - record.CueSeconds) * 1000d;
        }

        private Attacker Find(int attackerId, bool create)
        {
            Attacker attacker;
            if (!_attackers.TryGetValue(attackerId, out attacker) && create)
            {
                attacker = new Attacker();
                _attackers.Add(attackerId, attacker);
            }

            return attacker;
        }

        private ThreatRecord OpenFor(int attackerId)
        {
            for (int i = 0; i < _open.Count; i++)
            {
                if (_open[i].AttackerId == attackerId)
                {
                    return _open[i];
                }
            }

            return null;
        }
    }
}
