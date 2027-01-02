using System;
using System.Collections.Generic;
using System.Globalization;
using Breach.Analytics;
using Breach.Core;
using Breach.Gameplay;

namespace Breach.Booth
{
    // The words of the end-of-run card and the attract screen, shared by both screens.
    public static class RaidReport
    {
        public const string Challenge = "CAN YOU BEAT THE HOUSE RECORD?";

        public const string Won = "HOUSE CHAMPION!";
        public const string Lost = "THE HOUSE STILL STANDS.  NEXT CHALLENGER?";
        private const int ChampionPlaces = 3;

        public static string StageName(HeatStage stage)
        {
            switch (stage)
            {
                case HeatStage.Alert: return "ALERT";
                case HeatStage.Lockdown: return "LOCKDOWN";
                case HeatStage.LastCall: return "LAST CALL";
                default: return "QUIET";
            }
        }

        public static string HeatLine(HouseHeatController heat)
        {
            return "HOUSE HEAT " + Math.Round(heat.Value).ToString("F0", CultureInfo.InvariantCulture) + "% — " +
                   StageName(heat.Stage);
        }

        // A place in the top three, with something to show for it.
        public static bool IsChampion(List<LeaderboardEntry> entries, long score)
        {
            return score > 0L && Position(entries, score) <= ChampionPlaces;
        }

        public static string Verdict(List<LeaderboardEntry> entries, long score)
        {
            return IsChampion(entries, score) ? Won : Lost;
        }

        public static string Champion(List<LeaderboardEntry> entries)
        {
            return entries.Count == 0 ? "NOBODY YET" : entries[0].playerTag + "  " + Number(entries[0].score);
        }

        // Who the challenger had to beat, whether or not this run has been signed in since.
        public static string Previous(LeaderboardEntry before)
        {
            return before == null ? "NO RECORD YET BEFORE THIS RUN"
                : "PREVIOUS CHAMPION  " + before.playerTag + "  " + Number(before.score);
        }

        // The name and number the next visitor walks up to. A run counts before it has been signed in.
        public static string Target(List<LeaderboardEntry> entries, long score)
        {
            LeaderboardEntry top = entries.Count > 0 ? entries[0] : null;
            if (top == null || score > top.score)
            {
                return score > 0L ? "NEXT UP:  BEAT " + Number(score) : "NEXT UP:  ANY SCORE TAKES THE HOUSE";
            }

            return (score < top.score ? Number(top.score - score) + " SHORT.  " : string.Empty) +
                   "NEXT UP:  BEAT " + top.playerTag + "  " + Number(top.score);
        }

        public static string Rank(long score)
        {
            return score >= 30000L ? "HOUSE BREAKER"
                : score >= 16000L ? "PIT BOSS"
                : score >= 8000L ? "HIGH ROLLER"
                : score >= 3000L ? "CARD SHARK"
                : "HOUSE GUEST";
        }

        // Where this score stands, whether or not it has been signed into the book yet.
        public static string Standing(List<LeaderboardEntry> entries, long score)
        {
            int position = Position(entries, score);
            return position <= LeaderboardManager.MaximumEntries
                ? "LEADERBOARD #" + position.ToString(CultureInfo.InvariantCulture)
                : "OFF THE BOARD";
        }

        private static int Position(List<LeaderboardEntry> entries, long score)
        {
            int position = 1;
            for (int i = 0; i < entries.Count; i++)
            {
                position += entries[i].score > score ? 1 : 0;
            }

            return position;
        }

        // Entries arrive sorted by score, so the first one dated today is today's best.
        public static LeaderboardEntry TodaysBest(List<LeaderboardEntry> entries)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                DateTime when;
                if (DateTime.TryParse(entries[i].timestamp, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind,
                        out when) && when.ToLocalTime().Date == DateTime.Now.Date)
                {
                    return entries[i];
                }
            }

            return null;
        }

        public static string ContractLine(CrowdContractManager contracts, RunState run)
        {
            if (contracts.Selected == ContractKind.None)
            {
                return "NO CONTRACT";
            }

            string title = contracts.Title(contracts.Selected);
            if (contracts.Selected == ContractKind.ProtectVip)
            {
                return contracts.Completed ? "VIP SURVIVED  +" + Number(run.ContractBonusPaid)
                    : contracts.Failed ? "VIP HURT" : "VIP NOT ESCORTED IN TIME";
            }

            return contracts.Completed
                ? title + " COMPLETED  +" + Number(run.ContractBonusPaid)
                : title + " MISSED";
        }

        public static string HypeLine(BoothHypeSystem hype)
        {
            return hype.Showtimes > 0
                ? "HOUSE HYPE: SHOWTIME x" + hype.Showtimes.ToString(CultureInfo.InvariantCulture)
                : "HOUSE HYPE: PEAK " + Math.Round(hype.Peak).ToString("F0", CultureInfo.InvariantCulture) + "%";
        }

        public static string Card(GameManager game, CrowdContractManager contracts, BoothHypeSystem hype,
            HouseHeatController heat)
        {
            CultureInfo invariant = CultureInfo.InvariantCulture;
            RunState run = game.CurrentRun;
            CombatSummary threats = game.Analytics.Summarize();
            List<LeaderboardEntry> board = game.GetTopEntries();
            bool champion = IsChampion(board, run.TotalScore);
            return "<size=130%><color=#FF5299>RAID REPORT</color></size>\n" +
                   "<size=250%>" + Number(run.TotalScore) + "</size>\n" +
                   "<size=" + (champion ? "200" : "135") + "%><color=#FFD84A>" + Verdict(board, run.TotalScore) + "</color></size>\n" +
                   Rank(run.TotalScore) + "     " + Standing(board, run.TotalScore) + "\n" +
                   "<color=#FF9BC4>" + Previous(game.ChampionBefore) + "</color>\n\n" +
                   "ELIMINATIONS " + run.Kills.ToString(invariant) +
                   "     BEST COMBO x" + run.BestChain.ToString(invariant) + "\n" +
                   "ACCURACY " + run.AccuracyPercent.ToString("F0", invariant) + "%" +
                   "     ROOMS " + run.RoomsCleared.ToString(invariant) + "\n" +
                   "AVG REACTION " + (threats.HasAverage ? threats.AverageMs.ToString("F0", invariant) + " MS" : "--") +
                   "     FASTEST " + (threats.Answered > 0 ? threats.FastestMs.ToString("F0", invariant) + " MS" : "--") + "\n" +
                   "<color=#FFC24D>" + ContractLine(contracts, run) + "</color>\n" +
                   HeatLine(heat) + "\n" + HypeLine(hype) + "\n\n" +
                   "<size=150%><color=#FFD84A>" + Target(board, run.TotalScore) + "</color></size>\n" + Challenge;
        }

        // Dates and the time zone are first needed when the title shows its first record, which could
        // hold both screens for a third of a second. Asking once while loading avoids that.
        public static void WarmUp()
        {
            Today(new List<LeaderboardEntry>
            {
                new LeaderboardEntry { timestamp = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) }
            });
        }

        public static string Today(List<LeaderboardEntry> entries)
        {
            LeaderboardEntry best = TodaysBest(entries);
            return best == null ? "TODAY'S BEST:  BE THE FIRST" : "TODAY'S BEST:  " + best.playerTag + "  " + Number(best.score);
        }

        private static string Number(long value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }
    }
}
