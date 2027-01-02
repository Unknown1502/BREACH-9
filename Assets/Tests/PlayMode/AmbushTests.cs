using System.Collections;
using System.Collections.Generic;
using Breach.Analytics;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    public sealed class AmbushTests : BreachTestBase
    {
        private AmbushDirector Director { get { return Object.FindObjectOfType<AmbushDirector>(); } }

        private void Configure(bool automatic)
        {
            AmbushSettings settings = Director.Settings;
            settings.ChancePerRoom = 1f;
            settings.QuietRooms = 0;
            settings.DelayMinSeconds = 0.6f;
            settings.DelayMaxSeconds = 0.6f;
            settings.CooldownSeconds = 0f;
            Director.Reseed(1234);
            Director.Automatic = automatic;
        }

        // Enter the casino and stand near its south side, looking north.
        private IEnumerator EnterRoom(bool automatic)
        {
            Configure(automatic);
            yield return Breach(KeyCode.Q, false);
            Player.Teleport(new Vector3(0f, 0.05f, -4f));
            Player.LookAtPoint(new Vector3(0f, 1.6f, 9f));
            Health.Invulnerable = true;
            yield return Seconds(0.1f);
            // The room's own hostiles hold still, so the only threats are the ambush's.
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                Rooms.CurrentRoom.Active(i).StandDown();
            }
        }

        private List<EnemyAI> Living(int from = 0)
        {
            var list = new List<EnemyAI>();
            RoomTemplate room = Rooms.CurrentRoom;
            for (int i = from; i < room.ActiveCount; i++)
            {
                if (room.Active(i).Actor.IsAlive)
                {
                    list.Add(room.Active(i));
                }
            }

            return list;
        }

        private static void Graze(EnemyAI enemy)
        {
            enemy.Actor.ApplyDamage(new DamageInfo(1f, enemy.transform.position + Vector3.up, Vector3.zero,
                DamageSource.Bullet, false));
        }

        private static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }

            Assert.IsTrue(done(), what);
        }

        [UnityTest]
        public IEnumerator AnAmbushHoldsTheExit_ArrivesFairly_AndOnlyThenCanTheRoomBeCleared()
        {
            yield return EnterRoom(true);
            int planned = Rooms.CurrentRoom.ActiveCount;
            yield return ClearRoom();
            Assert.IsTrue(Director.IsPending, "no ambush was scheduled");
            Assert.IsNull(Rooms.ArmedDoor, "the exit armed with an ambush still to come");
            Assert.AreEqual(0, Run.RoomsCleared);

            yield return Until(() => Director.IsActive, 5f, "the ambush never arrived");
            Assert.Greater(Rooms.CurrentRoom.ActiveCount, planned);
            Assert.AreEqual(Living(planned).Count, Rooms.RemainingHostiles);
            Camera view = Player.ViewCamera;
            foreach (EnemyAI enemy in Living(planned))
            {
                Vector3 offset = enemy.transform.position - Player.transform.position;
                offset.y = 0f;
                Assert.GreaterOrEqual(offset.magnitude, Director.Settings.MinimumDistance - 0.6f, "spawned on the player");
                bool visible = !Physics.Linecast(view.transform.position, enemy.transform.position + Vector3.up * 1.2f,
                    GameLayers.SightMask, QueryTriggerInteraction.Ignore);
                Assert.IsFalse(visible && Vector3.Angle(Player.transform.forward, offset) < Director.Settings.FrontHalfAngle,
                    "appeared dead ahead");
                Assert.AreNotEqual(EnemyAI.State.Attacking, enemy.Current, "attacked on arrival");
            }

            yield return ClearRoom();
            Assert.AreEqual(1, Run.RoomsCleared);
            Assert.AreSame(Rooms.CurrentRoom.Exit, Rooms.ArmedDoor);
        }

        [UnityTest]
        public IEnumerator AnAmbushWithNowhereToGoIsCancelled_AndTheRoomStillClears()
        {
            yield return EnterRoom(true);
            Director.Settings.MinimumDistance = 500f;
            int planned = Rooms.CurrentRoom.ActiveCount;
            yield return ClearRoom();
            yield return Until(() => Rooms.ArmedDoor != null, 8f, "the room could never be cleared");
            Assert.IsFalse(Director.IsPending);
            Assert.AreEqual(planned, Rooms.CurrentRoom.ActiveCount);
        }

        [UnityTest]
        public IEnumerator NoAmbushOutsideAFight()
        {
            Configure(false);
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "ambush on the title screen");
            Input.Press(KeyCode.Q);
            yield return Seconds(0.2f);
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "ambush while the door was opening");
            yield return Until(() => Rooms.RoomsEntered == 1, 4f, "the breach did not finish");
            Player.Teleport(new Vector3(0f, 0.05f, -4f));
            Player.LookAtPoint(new Vector3(0f, 1.6f, 9f));
            Health.Invulnerable = true;
            Run.Tick(200f, false);
            yield return Seconds(0.2f);
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "ambush on the end screen");
            yield return BackToTitle();
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "ambush after a reset");
        }

        [UnityTest]
        public IEnumerator OnlyOneAmbushAtATime_AndTheCooldownSpacesThem()
        {
            yield return EnterRoom(false);
            Director.Settings.CooldownSeconds = 60f;
            Assert.IsTrue(Director.Trigger(AmbushPattern.Flank), "no valid flank in the casino");
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "two ambushes at once");
            yield return ClearRoom();
            yield return null;
            Assert.IsFalse(Director.IsActive);
            Assert.AreEqual(1, Game.Analytics.Summarize().Ambushes);
        }

        [UnityTest]
        public IEnumerator EveryPatternCanHappenInTheCasino()
        {
            yield return EnterRoom(false);
            foreach (AmbushPattern pattern in System.Enum.GetValues(typeof(AmbushPattern)))
            {
                int before = Rooms.CurrentRoom.ActiveCount;
                Assert.IsTrue(Director.Trigger(pattern), pattern + " found no valid spawn");
                Assert.Greater(Rooms.CurrentRoom.ActiveCount, before, pattern.ToString());
                foreach (EnemyAI enemy in Living(before))
                {
                    Slay(enemy.Actor);
                    // Back to the pool, so one room can show all five.
                    enemy.Actor.Despawn();
                }

                yield return Seconds(0.1f);
            }
        }

        // Every room must be able to surprise a player standing in the middle of it.
        [UnityTest]
        public IEnumerator EveryRoomCanAmbushFromTheMiddleOfTheFloor()
        {
            Configure(false);
            yield return Breach(KeyCode.E, false);
            var failures = new List<string>();
            for (int i = 0; i < Rooms.Rooms.Length; i++)
            {
                RoomTemplate room = Rooms.CurrentRoom;
                Health.Invulnerable = true;
                Player.Teleport(room.transform.position + new Vector3(0f, 0.05f, 0.9f));
                Player.LookAtPoint(room.transform.position + new Vector3(9f, 1.6f, 0.9f));
                yield return null;
                if (!Director.Trigger(AmbushPattern.Reinforcement))
                {
                    failures.Add(room.DisplayName + " reinforcement");
                }

                yield return ClearRoom();
                yield return null;
                yield return null;
                Assert.IsNotNull(Rooms.ArmedDoor, room.DisplayName + " did not clear");
                if (i + 1 < Rooms.Rooms.Length)
                {
                    yield return BreachArmedDoor(KeyCode.E);
                    Rooms.CombatEnabled = true;
                }
            }

            Assert.IsEmpty(failures, string.Join(", ", failures));
        }

        [UnityTest]
        public IEnumerator ReactionIsTimedFromTheReveal_PaysOnce_AndShowsOnTheHud()
        {
            yield return EnterRoom(false);
            int planned = Rooms.CurrentRoom.ActiveCount;
            Assert.IsTrue(Director.Trigger(AmbushPattern.Doorway));
            EnemyAI ambusher = Rooms.CurrentRoom.Active(planned);
            yield return null;
            StringAssert.Contains("AMBUSH", Text("AmbushAlert"));
            long score = Run.TotalScore;
            yield return Seconds(0.5f);

            Graze(Rooms.CurrentRoom.Active(0));
            Assert.AreEqual(score, Run.TotalScore, "hitting someone else paid a reaction bonus");
            Graze(ambusher);
            ThreatRecord record = null;
            foreach (ThreatRecord candidate in Game.Analytics.Tracker.Records)
            {
                if (candidate.DuringAmbush && candidate.Outcome == ThreatOutcome.Answered)
                {
                    record = candidate;
                }
            }

            Assert.IsNotNull(record, "the ambusher's threat was not answered");
            Assert.IsFalse(record.DamagedBeforeResponse, "shooting the ambusher counted as being hurt");
            Assert.That(record.ReactionMs, Is.InRange(480.0, 900.0));
            long expected = Game.ReactionBonus.PointsFor(record.ReactionMs);
            Assert.Greater(expected, 0L);
            Assert.AreEqual(score + expected, Run.TotalScore);
            Assert.AreEqual(1, Run.Combo, "a reaction bonus changed the combo");
            Graze(ambusher);
            Assert.AreEqual(score + expected, Run.TotalScore, "paid twice");
            yield return null;
            StringAssert.Contains("REACTION:", Text("ReactionReadout"));
            yield return Seconds(2f);
            Assert.AreEqual(string.Empty, Text("ReactionReadout"), "the readout never left");
            Assert.AreEqual(string.Empty, Text("AmbushAlert"), "the alert never left");
        }

        [UnityTest]
        public IEnumerator AMissedShotIsTimed_ButIsNotAResponse()
        {
            yield return EnterRoom(false);
            Assert.IsTrue(Director.Trigger(AmbushPattern.Doorway));
            Player.LookAtPoint(Player.transform.position + Vector3.back);
            yield return Seconds(0.3f);
            long score = Run.TotalScore;
            Input.Click();
            yield return Seconds(0.1f);

            Assert.AreEqual(1, Run.ShotsFired, "the shot never left the gun");
            ThreatRecord record = Game.Analytics.Tracker.Records[0];
            Assert.That(record.FirstShotMs, Is.InRange(250.0, 800.0), "time to first shot was not recorded");
            Assert.AreEqual(ThreatOutcome.Open, record.Outcome);
            Assert.Less(record.FirstHitMs, 0.0);
            Assert.AreEqual(score, Run.TotalScore, "a miss paid a bonus");
        }

        [UnityTest]
        public IEnumerator SlowMotionDoesNotStretchTheMeasurement()
        {
            yield return EnterRoom(false);
            int planned = Rooms.CurrentRoom.ActiveCount;
            Assert.IsTrue(Director.Trigger(AmbushPattern.Reinforcement));
            Time.timeScale = 0.2f;
            yield return Seconds(0.5f);
            Graze(Rooms.CurrentRoom.Active(planned));
            Time.timeScale = 1f;
            ThreatRecord answered = null;
            foreach (ThreatRecord record in Game.Analytics.Tracker.Records)
            {
                if (record.Outcome == ThreatOutcome.Answered)
                {
                    answered = record;
                }
            }

            Assert.IsNotNull(answered);
            Assert.That(answered.ReactionMs, Is.InRange(480.0, 800.0), "measured in game time, not real time");
        }

        [UnityTest]
        public IEnumerator EnemiesThatAimOnTheirOwnAreThreatsToo()
        {
            yield return Breach(KeyCode.Q, false);
            WakeEveryone();
            Player.Teleport(new Vector3(0f, 0.05f, -6f));
            Health.Invulnerable = true;
            yield return Until(() => Game.Analytics.Tracker.Records.Count > 0, 10f, "no enemy attack was recorded");
            Assert.IsFalse(Game.Analytics.Tracker.Records[0].DuringAmbush);
        }

        [UnityTest]
        public IEnumerator BeingHurtFirstIsRecordedOnTheThreat()
        {
            yield return Breach(KeyCode.Q, false);
            WakeEveryone();
            Player.Teleport(new Vector3(0f, 0.05f, -6f));
            float end = Time.realtimeSinceStartup + 25f;
            bool recorded = false;
            while (!recorded && Time.realtimeSinceStartup < end)
            {
                Health.ResetHealth();
                foreach (ThreatRecord record in Game.Analytics.Tracker.Records)
                {
                    recorded |= record.DamagedBeforeResponse;
                }

                yield return null;
            }

            Assert.IsTrue(recorded, "an enemy hit the player and no threat says so");
        }

        [UnityTest]
        public IEnumerator ResetMidAmbushLeavesNothing_AndCyclesDoNotAccumulate()
        {
            int objects = -1;
            for (int cycle = 0; cycle < 3; cycle++)
            {
                yield return EnterRoom(false);
                Assert.IsTrue(Director.Trigger(AmbushPattern.Crossfire), "cycle " + cycle);
                Assert.IsTrue(Director.IsActive);
                yield return Seconds(0.3f);
                yield return HoldToRestart();
                yield return Seconds(0.4f);

                Assert.IsFalse(Director.IsActive);
                Assert.IsFalse(Director.IsPending);
                Assert.AreEqual(0, Game.Analytics.Tracker.Records.Count);
                Assert.AreEqual(0, Game.Analytics.Summarize().Ambushes);
                Assert.AreEqual(0, Object.FindObjectsOfType<Actor>().Length, "enemies survived the reset");
                int count = Object.FindObjectsOfType<Transform>(true).Length;
                if (objects >= 0)
                {
                    Assert.AreEqual(objects, count, "object count grew between runs");
                }

                objects = count;
            }
        }

        [UnityTest]
        public IEnumerator EndScreenReportsTheRun()
        {
            yield return EnterRoom(false);
            Assert.IsTrue(Director.Trigger(AmbushPattern.Flank));
            yield return Seconds(0.3f);
            yield return ClearRoom();
            Run.Tick(200f, false);
            yield return Seconds(0.3f);
            Assert.AreEqual(GameState.EndScreen, Run.State);
            StringAssert.Contains("--", Text("AverageReaction"), "one response is not enough for an average");
            StringAssert.Contains("ms", Text("FastestReaction"));
            StringAssert.Contains("1", Text("Ambushes"));
            StringAssert.Contains("100%", Text("Ambushes"));
            StringAssert.Contains(" s", Text("Takedown"));
            StringAssert.Contains("--", Text("BestRoom"), "one response does not make a best room");
        }

        private static string Text(string name)
        {
            foreach (TextMeshProUGUI label in Object.FindObjectsOfType<TextMeshProUGUI>(true))
            {
                if (label.name == name)
                {
                    return label.text;
                }
            }

            Assert.Fail("no HUD text called " + name);
            return null;
        }
    }
}
