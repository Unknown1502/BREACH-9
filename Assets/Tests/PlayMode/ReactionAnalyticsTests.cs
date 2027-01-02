using System.Collections.Generic;
using Breach.Analytics;
using Breach.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Breach.PlayTests
{
    // Pure logic: every time is passed in, so these need no scene and no waiting.
    public sealed class ReactionAnalyticsTests
    {
        private const int Alice = 1;
        private const int Bob = 2;

        private static ThreatRecord Cue(ReactionTimeTracker tracker, int attacker, double now, string room = "Casino",
            string kind = "Gunman", bool ambush = false)
        {
            return tracker.Cue(attacker, room, kind, ambush, now);
        }

        // A run saved with 0 had too few responses to average; it must not outrank a measured one.
        [Test]
        public void ARunWithNoAverageDoesNotWinAScoreTie()
        {
            string path = System.IO.Path.Combine(Application.temporaryCachePath,
                "breach-tie-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var board = new Breach.Core.LeaderboardManager(path);
                Assert.IsTrue(board.SaveRun("NON", 1000, 0d, 3));
                Assert.IsTrue(board.SaveRun("SLO", 1000, 900d, 1));
                Assert.IsTrue(board.SaveRun("FST", 1000, 500d, 1));
                List<Breach.Core.LeaderboardEntry> top = board.GetTopEntries();
                Assert.AreEqual("FST", top[0].playerTag);
                Assert.AreEqual("SLO", top[1].playerTag);
                Assert.AreEqual("NON", top[2].playerTag);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void ReactionRunsFromTheCueToTheFirstHit_AndShotAndTakedownAreSeparate()
        {
            var tracker = new ReactionTimeTracker();
            ThreatRecord threat = Cue(tracker, Alice, 10.0);
            tracker.Shot(10.3);
            tracker.Shot(10.5);
            Assert.AreSame(threat, tracker.Hit(Alice, true, 10.62));
            tracker.Eliminated(Alice, 11.4);

            Assert.AreEqual(ThreatOutcome.Answered, threat.Outcome);
            Assert.AreEqual(620.0, threat.ReactionMs, 0.01);
            Assert.AreEqual(300.0, threat.FirstShotMs, 0.01);
            Assert.AreEqual(620.0, threat.FirstHitMs, 0.01);
            Assert.AreEqual(1400.0, threat.EliminationMs, 0.01);
            Assert.IsTrue(threat.Eliminated);
        }

        [Test]
        public void AKickAnswersAThreat_ButTheFirstBulletHitIsTimedOnItsOwn()
        {
            var tracker = new ReactionTimeTracker();
            ThreatRecord threat = Cue(tracker, Alice, 0.0);
            Assert.IsNotNull(tracker.Hit(Alice, false, 0.5));
            Assert.AreEqual(500.0, threat.ReactionMs, 0.01);
            Assert.Less(threat.FirstHitMs, 0.0);
            Assert.IsNull(tracker.Hit(Alice, true, 0.9), "one threat was answered twice");
            Assert.AreEqual(900.0, threat.FirstHitMs, 0.01);
            Assert.AreEqual(500.0, threat.ReactionMs, 0.01);
        }

        [Test]
        public void UnrelatedHitsAndRepeatedCuesDoNotCount()
        {
            var tracker = new ReactionTimeTracker();
            ThreatRecord threat = Cue(tracker, Alice, 0.0);
            Assert.IsNull(Cue(tracker, Alice, 0.4), "the same attack was counted twice");
            tracker.Shot(0.5);
            Assert.IsNull(tracker.Hit(Bob, true, 0.6));
            Assert.AreEqual(1, tracker.Records.Count);
            Assert.AreEqual(ThreatOutcome.Open, threat.Outcome);
        }

        [Test]
        public void SimultaneousThreatsAreTimedSeparately_AndIgnoredOnesStayUnanswered()
        {
            var tracker = new ReactionTimeTracker(4.0);
            ThreatRecord first = Cue(tracker, Alice, 0.0);
            ThreatRecord second = Cue(tracker, Bob, 0.2);
            Assert.AreNotEqual(first.Id, second.Id);
            tracker.Hit(Bob, true, 0.9);
            tracker.Update(5.0);

            Assert.AreEqual(700.0, second.ReactionMs, 0.01);
            Assert.AreEqual(ThreatOutcome.Unanswered, first.Outcome);
            Assert.Less(first.ReactionMs, 0.0, "an unanswered threat must not be given a time");
            Assert.IsNull(tracker.Hit(Alice, true, 5.1), "an expired threat was answered");
        }

        [Test]
        public void DamageBeforeTheResponseIsRecorded()
        {
            var tracker = new ReactionTimeTracker();
            ThreatRecord slow = Cue(tracker, Alice, 0.0);
            ThreatRecord quick = Cue(tracker, Bob, 0.0);
            tracker.Hit(Bob, true, 0.5);
            tracker.AttackerHurtPlayer(Alice, 0.8);
            tracker.AttackerHurtPlayer(Bob, 0.8);
            Assert.IsTrue(slow.DamagedBeforeResponse);
            Assert.IsFalse(quick.DamagedBeforeResponse);
        }

        [Test]
        public void HitsTooFastToBeAResponse_AndCuesFromAnEnemyAlreadyUnderFire_AreNotStatistics()
        {
            var tracker = new ReactionTimeTracker();
            ThreatRecord early = Cue(tracker, Alice, 0.0);
            Assert.IsNull(tracker.Hit(Alice, true, 0.05));
            Assert.AreEqual(ThreatOutcome.Anticipated, early.Outcome);
            Assert.IsNull(Cue(tracker, Alice, 0.5), "an enemy the player is already shooting is not a new threat");
            Assert.IsNotNull(Cue(tracker, Alice, 2.0));
        }

        [Test]
        public void ResetForgetsEverything_AndOldAttackersCannotAnswerNewThreats()
        {
            var tracker = new ReactionTimeTracker();
            ThreatRecord old = Cue(tracker, Alice, 0.0);
            tracker.Reset();
            Assert.AreEqual(0, tracker.Records.Count);
            Assert.IsNull(tracker.Hit(Alice, true, 0.5));
            tracker.Eliminated(Alice, 0.6);
            Assert.IsFalse(old.Eliminated, "an old record changed after the reset");
            Assert.Greater(Cue(tracker, Alice, 1.0).Id, old.Id, "threat ids were reused");
        }

        [Test]
        public void SummaryUsesOnlyCompletedMeasurements_AndNeedsAMinimumSample()
        {
            var analytics = new PlayerCombatAnalytics();
            ReactionTimeTracker tracker = analytics.Tracker;
            Cue(tracker, 1, 0.0, "Casino", "Gunman");
            tracker.Hit(1, true, 0.4);
            Assert.IsFalse(analytics.Summarize().HasAverage, "one sample is not an average");

            Cue(tracker, 2, 0.0, "Casino", "Runner", true);
            tracker.Hit(2, true, 0.6);
            tracker.Eliminated(2, 2.0);
            Cue(tracker, 3, 0.0, "GamblingDen", "Bruiser", true);
            tracker.Hit(3, true, 1.4);
            tracker.Eliminated(3, 3.0);
            Cue(tracker, 4, 0.0, "GamblingDen", "Gunman");
            tracker.CloseAll(5.0);
            analytics.AmbushStarted();
            analytics.AmbushStarted();
            analytics.AmbushStarted();
            analytics.AmbushStarted();
            analytics.AmbushLost();
            analytics.DamageTaken(8f, true);
            analytics.DamageTaken(24f, false);

            CombatSummary summary = analytics.Summarize();
            Assert.AreEqual(4, summary.TotalThreats);
            Assert.AreEqual(3, summary.Answered);
            Assert.AreEqual(1, summary.Unanswered);
            Assert.IsTrue(summary.HasAverage);
            Assert.AreEqual(800.0, summary.AverageMs, 0.01);
            Assert.AreEqual(600.0, summary.MedianMs, 0.01);
            Assert.AreEqual(400.0, summary.FastestMs, 0.01);
            Assert.AreEqual(1400.0, summary.SlowestMs, 0.01);
            Assert.AreEqual(2500.0, summary.AverageEliminationMs, 0.01);
            Assert.AreEqual(4, summary.Ambushes);
            Assert.AreEqual(75.0, summary.SurvivalPercent, 0.01);
            Assert.AreEqual(8f, summary.AmbushDamage);
            Assert.AreEqual("Casino", summary.BestRoom);
            Assert.AreEqual(500.0, summary.BestRoomMs, 0.01);
            Assert.AreEqual(2, summary.ByRoom["Casino"].Answered);
            Assert.AreEqual(1, summary.ByRoom["GamblingDen"].Unanswered);
            Assert.AreEqual(400.0, summary.ByArchetype["Gunman"].AverageMs, 0.01);

            analytics.Reset();
            CombatSummary empty = analytics.Summarize();
            Assert.AreEqual(0, empty.TotalThreats);
            Assert.AreEqual(0, empty.Ambushes);
            Assert.IsFalse(empty.HasAverage);
            Assert.IsFalse(empty.HasSurvival);
        }

        [Test]
        public void ReactionBonusFollowsTheThresholds_AndCanBeSwitchedOff()
        {
            var bonus = new ReactionBonusSettings();
            Assert.AreEqual(150L, bonus.PointsFor(399.0));
            Assert.AreEqual(100L, bonus.PointsFor(400.0));
            Assert.AreEqual(100L, bonus.PointsFor(699.0));
            Assert.AreEqual(50L, bonus.PointsFor(700.0));
            Assert.AreEqual(50L, bonus.PointsFor(999.0));
            Assert.AreEqual(0L, bonus.PointsFor(1000.0));
            Assert.AreEqual(0L, bonus.PointsFor(-1.0));
            bonus.Enabled = false;
            Assert.AreEqual(0L, bonus.PointsFor(200.0));
        }

        private static AmbushPointInfo Point(float x, float z, bool visible = false, bool doorway = false,
            bool reachable = true, bool clear = true)
        {
            return new AmbushPointInfo
            {
                Position = new Vector3(x, 0f, z),
                Visible = visible,
                Doorway = doorway,
                Reachable = reachable,
                Clear = clear
            };
        }

        [Test]
        public void SpawnRulesKeepEnemiesOutOfThePlayersFaceAndOutOfWalls()
        {
            var settings = new AmbushSettings();
            Vector3 player = Vector3.zero;
            Vector3 forward = Vector3.forward;
            System.Func<AmbushPointInfo, AmbushPattern, bool> allowed =
                (point, pattern) => AmbushRules.IsAllowed(settings, pattern, point, player, forward);

            Assert.IsFalse(allowed(Point(0f, -2f), AmbushPattern.Reinforcement), "too close");
            Assert.IsFalse(allowed(Point(0f, 9f, true), AmbushPattern.Reinforcement), "visible dead ahead");
            Assert.IsFalse(allowed(Point(0f, 9f), AmbushPattern.Reinforcement), "reinforcements never come from dead ahead");
            Assert.IsTrue(allowed(Point(0f, -9f, true), AmbushPattern.Reinforcement), "behind");
            Assert.IsTrue(allowed(Point(9f, 0f, true), AmbushPattern.Flank), "the side");
            Assert.IsFalse(allowed(Point(6f, 7f, true), AmbushPattern.Flank), "visible inside the view");
            Assert.IsTrue(allowed(Point(6f, 7f, true, true), AmbushPattern.Doorway), "a doorway at the edge of view is telegraphed");
            Assert.IsFalse(allowed(Point(0f, -9f, false, false, false), AmbushPattern.Flank), "no path");
            Assert.IsFalse(allowed(Point(0f, -9f, false, false, true, false), AmbushPattern.Flank), "inside furniture");
        }

        [Test]
        public void TheSameSeedPlansTheSameAmbush_AndEveryPlanObeysTheRules()
        {
            var settings = new AmbushSettings();
            var points = new List<AmbushPointInfo>();
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8f;
                float radius = i % 3 == 0 ? 3f : 8f;
                points.Add(Point(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius, i % 2 == 0, i % 4 == 1));
            }

            var patterns = new[]
            {
                AmbushPattern.Doorway, AmbushPattern.Flank, AmbushPattern.BruiserRush, AmbushPattern.Crossfire,
                AmbushPattern.Reinforcement
            };
            var seen = new HashSet<AmbushPattern>();
            var first = new List<AmbushSpawn>();
            var second = new List<AmbushSpawn>();
            for (int seed = 1; seed <= 200; seed++)
            {
                AmbushPattern a;
                AmbushPattern b;
                Assert.IsTrue(AmbushRules.TryPlan(settings, new System.Random(seed), points, Vector3.zero, Vector3.forward,
                    patterns, first, out a));
                Assert.IsTrue(AmbushRules.TryPlan(settings, new System.Random(seed), points, Vector3.zero, Vector3.forward,
                    patterns, second, out b));
                Assert.AreEqual(a, b);
                CollectionAssert.AreEqual(first, second, "seed " + seed + " was not repeatable");
                seen.Add(a);
                var used = new HashSet<int>();
                foreach (AmbushSpawn spawn in first)
                {
                    Assert.IsTrue(used.Add(spawn.Point), "two enemies in one spot");
                    Assert.IsTrue(AmbushRules.IsAllowed(settings, a, points[spawn.Point], Vector3.zero, Vector3.forward),
                        "seed " + seed + " broke a rule with " + a);
                }

                if (a == AmbushPattern.Crossfire)
                {
                    Assert.AreEqual(2, first.Count);
                    float apart = Vector3.Angle(points[first[0].Point].Position, points[first[1].Point].Position);
                    Assert.That(apart, Is.InRange(60f, 150f), "crossfire angle leaves no way to face both");
                    Assert.Greater(first[1].ExtraDelay, 0f, "both crossfire enemies would attack at once");
                }
            }

            Assert.AreEqual(5, seen.Count, "some patterns never happen");
        }

        [Test]
        public void NoValidPointMeansNoAmbush()
        {
            var settings = new AmbushSettings { MinimumDistance = 50f };
            var points = new List<AmbushPointInfo> { Point(0f, -9f), Point(9f, 0f) };
            var plan = new List<AmbushSpawn>();
            AmbushPattern pattern;
            Assert.IsFalse(AmbushRules.TryPlan(settings, new System.Random(1), points, Vector3.zero, Vector3.forward,
                new[] { AmbushPattern.Flank, AmbushPattern.Reinforcement }, plan, out pattern));
            Assert.AreEqual(0, plan.Count);
        }
    }
}
