using System.Collections.Generic;

namespace Breach.Analytics
{
    public struct GroupStats
    {
        public int Answered;
        public int Unanswered;
        public double AverageMs;
    }

    // Everything the end screen says about how the player met attacks. A value is only meaningful
    // when its Has flag (or a count) says so; nothing is filled in with zero.
    public sealed class CombatSummary
    {
        public int TotalThreats;
        public int Answered;
        public int Unanswered;
        public bool HasAverage;
        public double AverageMs;
        public double MedianMs;
        public double FastestMs;
        public double SlowestMs;
        public bool HasElimination;
        public double AverageEliminationMs;
        public int Ambushes;
        public bool HasSurvival;
        public double SurvivalPercent;
        public float AmbushDamage;
        // Null until some room has enough responses.
        public string BestRoom;
        public double BestRoomMs;
        public readonly Dictionary<string, GroupStats> ByRoom = new Dictionary<string, GroupStats>();
        public readonly Dictionary<string, GroupStats> ByArchetype = new Dictionary<string, GroupStats>();
    }

    // One run's attack responses and ambushes.
    public sealed class PlayerCombatAnalytics
    {
        private readonly ReactionTimeTracker _tracker = new ReactionTimeTracker();
        private readonly List<double> _times = new List<double>(64);
        private int _ambushes;
        private int _ambushesLost;
        private float _ambushDamage;

        public PlayerCombatAnalytics()
        {
            MinimumSamples = 3;
            MinimumRoomSamples = 2;
        }

        public ReactionTimeTracker Tracker { get { return _tracker; } }
        // Fewer responses than this and no average or median is shown.
        public int MinimumSamples { get; set; }
        public int MinimumRoomSamples { get; set; }

        public void AmbushStarted()
        {
            _ambushes++;
        }

        // The player was knocked out while an ambush was on.
        public void AmbushLost()
        {
            if (_ambushesLost < _ambushes)
            {
                _ambushesLost++;
            }
        }

        public void DamageTaken(float amount, bool duringAmbush)
        {
            if (duringAmbush && amount > 0f)
            {
                _ambushDamage += amount;
            }
        }

        public void Reset()
        {
            _tracker.Reset();
            _ambushes = 0;
            _ambushesLost = 0;
            _ambushDamage = 0f;
        }

        public CombatSummary Summarize()
        {
            var summary = new CombatSummary { Ambushes = _ambushes, AmbushDamage = _ambushDamage };
            if (_ambushes > 0)
            {
                summary.HasSurvival = true;
                summary.SurvivalPercent = 100d * (_ambushes - _ambushesLost) / _ambushes;
            }

            _times.Clear();
            double total = 0d;
            double eliminationTotal = 0d;
            int eliminations = 0;
            for (int i = 0; i < _tracker.Records.Count; i++)
            {
                ThreatRecord record = _tracker.Records[i];
                summary.TotalThreats++;
                if (record.EliminationMs >= 0d)
                {
                    eliminationTotal += record.EliminationMs;
                    eliminations++;
                }

                if (record.Outcome == ThreatOutcome.Answered)
                {
                    summary.Answered++;
                    total += record.ReactionMs;
                    _times.Add(record.ReactionMs);
                }
                else if (record.Outcome == ThreatOutcome.Unanswered)
                {
                    summary.Unanswered++;
                }

                Add(summary.ByRoom, record.Room, record);
                Add(summary.ByArchetype, record.Archetype, record);
            }

            if (eliminations > 0)
            {
                summary.HasElimination = true;
                summary.AverageEliminationMs = eliminationTotal / eliminations;
            }

            int count = _times.Count;
            if (count > 0)
            {
                _times.Sort();
                summary.FastestMs = _times[0];
                summary.SlowestMs = _times[count - 1];
                summary.HasAverage = count >= MinimumSamples;
                if (summary.HasAverage)
                {
                    summary.AverageMs = total / count;
                    summary.MedianMs = count % 2 == 1
                        ? _times[count / 2]
                        : (_times[count / 2 - 1] + _times[count / 2]) * 0.5d;
                }
            }

            foreach (KeyValuePair<string, GroupStats> room in summary.ByRoom)
            {
                if (room.Value.Answered >= MinimumRoomSamples &&
                    (summary.BestRoom == null || room.Value.AverageMs < summary.BestRoomMs))
                {
                    summary.BestRoom = room.Key;
                    summary.BestRoomMs = room.Value.AverageMs;
                }
            }

            return summary;
        }

        private static void Add(Dictionary<string, GroupStats> groups, string key, ThreatRecord record)
        {
            GroupStats stats;
            groups.TryGetValue(key ?? string.Empty, out stats);
            if (record.Outcome == ThreatOutcome.Answered)
            {
                stats.AverageMs = (stats.AverageMs * stats.Answered + record.ReactionMs) / (stats.Answered + 1);
                stats.Answered++;
            }
            else if (record.Outcome == ThreatOutcome.Unanswered)
            {
                stats.Unanswered++;
            }

            groups[key ?? string.Empty] = stats;
        }
    }
}
