using System.Collections;
using System.Collections.Generic;
using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using Breach.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    public sealed class BreachPlayTests : BreachTestBase
    {
        [UnityTest]
        public IEnumerator TitleScreenIgnoresMovement_AndFirstDoorDoesNotCostTime()
        {
            Assert.AreEqual(GameState.Idle, Run.State);
            Vector3 start = Player.transform.position;
            Input.Hold(KeyCode.W);
            yield return Seconds(0.4f);
            Assert.Less(Vector3.Distance(start, Player.transform.position), 0.15f, "moved on the title screen");
            Input.ReleaseAll();

            Input.Press(KeyCode.Q);
            yield return Seconds(0.25f);
            Assert.AreEqual(GameState.Playing, Run.State);
            Assert.AreEqual(60f, Run.TimeRemaining, 0.001f, "timer ran during the first door");
            yield return Seconds(1f);
            Assert.Less(Run.TimeRemaining, 60f, "timer never started");
        }

        [UnityTest]
        public IEnumerator PlayerWalksThroughTheDoor_Sprints_Looks_AndWallsBlock()
        {
            yield return Breach(KeyCode.Q);
            Input.Hold(KeyCode.W);
            // Usually there within 2 s. A stalled frame moves the player at most 0.05 s, so allow for a few.
            float limit = Time.realtimeSinceStartup + 5f;
            while ((Player.transform.position.z <= -7.5f || Time.timeScale < 1f) && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.Greater(Player.transform.position.z, -7.5f, "could not walk through the breached door");
            float walk = Player.Velocity.magnitude;
            Input.ReleaseAll();
            yield return Seconds(0.8f);
            Assert.Less(Player.Velocity.magnitude, 0.2f, "did not decelerate");

            Player.Teleport(new Vector3(0f, 0.05f, -5f));
            Player.LookAtPoint(new Vector3(0f, 1.6f, 9f));
            Input.Hold(KeyCode.W);
            Input.Hold(KeyCode.LeftShift);
            yield return Seconds(0.5f);
            Assert.IsTrue(Player.IsSprinting);
            Assert.Greater(Player.Velocity.magnitude, walk + 1f, "sprint is not faster");
            Input.ReleaseAll();

            float yaw = Player.transform.eulerAngles.y;
            Input.MouseDelta = new Vector2(3f, 0f);
            yield return null;
            yield return null;
            Input.MouseDelta = Vector2.zero;
            yield return Seconds(0.3f);
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(yaw, Player.transform.eulerAngles.y)), 3f, "mouse look did nothing");

            Player.Teleport(new Vector3(7f, 0.05f, 7f));
            Player.LookAtPoint(new Vector3(7f, 1.6f, 30f));
            Input.Hold(KeyCode.W);
            yield return Seconds(1.2f);
            Assert.Less(Player.transform.position.z, 8.4f, "walked through a wall");
        }

        [UnityTest]
        public IEnumerator EverySpawnPointIsReachableFromItsRoomEntrance()
        {
            yield return null;
            // Entrance just inside each room, in loop order.
            Vector3[] entries =
            {
                new Vector3(0f, 0f, -7.6f), new Vector3(0f, 0f, 10.4f), new Vector3(10.4f, 0f, 18f),
                new Vector3(28.4f, 0f, 18f), new Vector3(46.4f, 0f, 18f), new Vector3(54f, 0f, 7.6f),
                new Vector3(25.6f, 0f, 0f)
            };
            Assert.AreEqual(entries.Length, Rooms.Rooms.Length);
            var path = new NavMeshPath();
            var failures = new List<string>();
            for (int r = 0; r < Rooms.Rooms.Length; r++)
            {
                RoomTemplate room = Rooms.Rooms[r];
                var points = new List<Transform>();
                foreach (Transform point in room.transform.Find("SpawnPoints"))
                {
                    points.Add(point);
                }

                Assert.GreaterOrEqual(points.Count, 10, room.DisplayName);
                Assert.GreaterOrEqual(room.AmbushPoints.Length, 3, room.DisplayName + " has too few ambush entrances");
                points.AddRange(room.AmbushPoints);
                foreach (Transform point in points)
                {
                    NavMeshHit from;
                    NavMeshHit to;
                    if (!NavMesh.SamplePosition(entries[r], out from, 1f, NavMesh.AllAreas) ||
                        !NavMesh.SamplePosition(point.position, out to, 0.6f, NavMesh.AllAreas) ||
                        !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) ||
                        path.status != NavMeshPathStatus.PathComplete)
                    {
                        failures.Add(room.DisplayName + " " + point.name + " unreachable " + point.position);
                    }

                    if (Physics.CheckCapsule(point.position + Vector3.up * 0.5f, point.position + Vector3.up * 1.4f, 0.34f,
                            GameLayers.LevelMask, QueryTriggerInteraction.Ignore))
                    {
                        failures.Add(room.DisplayName + " " + point.name + " is inside furniture " + point.position);
                    }
                }
            }

            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest]
        public IEnumerator ShootingKills_ScoresOncePerDeath_WithComboOnFast()
        {
            yield return Breach(KeyCode.Q);
            Assert.AreEqual(5, Rooms.RemainingHostiles);
            float time = Run.TimeRemaining;

            Actor first = Rooms.CurrentRoom.Active(0).Actor;
            Stage(first, 3f);
            yield return ShootUntilDead(first);
            Assert.AreEqual(500L, Run.TotalScore);
            Assert.AreEqual(1, Run.Kills);
            Assert.AreEqual(4, Rooms.RemainingHostiles);
            Assert.Greater(Run.TimeRemaining, time, "kill did not add time");

            Slay(first);
            Assert.AreEqual(500L, Run.TotalScore, "a corpse scored again");

            Actor second = Rooms.CurrentRoom.Active(1).Actor;
            Stage(second, 3f);
            yield return ShootUntilDead(second);
            Assert.AreEqual(1500L, Run.TotalScore);
            Assert.AreEqual(2, Run.BestChain);
            Assert.Greater(Run.AccuracyPercent, 99f);
        }

        [UnityTest]
        public IEnumerator SafeEntryIsSmallerAndScoresSingle_AndHeadshotsPayMore()
        {
            yield return Breach(KeyCode.E);
            Assert.AreEqual(3, Rooms.RemainingHostiles);
            Actor first = Rooms.CurrentRoom.Active(0).Actor;
            Stage(first, 3f);
            yield return ShootUntilDead(first);
            Assert.AreEqual(250L, Run.TotalScore);

            Actor second = Rooms.CurrentRoom.Active(1).Actor;
            Stage(second, 3f);
            Player.LookAtPoint(second.transform.position + Vector3.up * 1.7f);
            Input.Click();
            yield return Seconds(0.3f);
            Assert.IsFalse(second.IsAlive, "one head shot should drop a runner");
            Assert.AreEqual(250L + 500L + 100L, Run.TotalScore);
        }

        [UnityTest]
        public IEnumerator ReloadAndMagazine()
        {
            yield return Breach(KeyCode.E);
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 5f, 1f));
            Input.Click();
            yield return Seconds(0.3f);
            Assert.AreEqual(Weapon.MagazineSize - 1, Weapon.Ammo);
            Input.Press(KeyCode.T);
            yield return Seconds(0.2f);
            Assert.IsTrue(Weapon.IsReloading);
            yield return Seconds(1.5f);
            Assert.AreEqual(Weapon.MagazineSize, Weapon.Ammo);
        }

        [UnityTest]
        public IEnumerator KickKnocksBack_AndBodiesChain()
        {
            yield return Breach(KeyCode.Q);
            Actor front = Rooms.CurrentRoom.Active(0).Actor;
            Actor behind = Rooms.CurrentRoom.Active(2).Actor;
            Vector3 at = Stage(front, 1.4f);
            behind.Spawn(at + Vector3.forward * 1.1f, Quaternion.LookRotation(Vector3.back));
            Physics.SyncTransforms();
            Input.Press(KeyCode.F);
            yield return Seconds(1f);
            Assert.AreEqual(front.MaxHealth - 35f - 0f, front.Health, 0.01f, "kick damage");
            Assert.Greater(front.transform.position.z - at.z, 0.4f, "no knockback");
            Assert.Less(behind.Health, behind.MaxHealth, "the kicked body did not hurt the one behind");
        }

        [UnityTest]
        public IEnumerator KickedAndThrownPropsDamageEnemies()
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Rooms.CurrentRoom.Active(3).Actor;
            Assert.AreEqual(240f, enemy.MaxHealth);
            Stage(enemy, 4.5f);
            PhysicsProp chair = FindProp("Chair");
            Move(chair, Player.transform.position + Vector3.forward * 1.3f);
            yield return Seconds(0.4f);
            Input.Press(KeyCode.F);
            yield return Seconds(1f);
            float afterKick = enemy.Health;
            Assert.Less(afterKick, enemy.MaxHealth, "kicked chair never hit");

            Stage(enemy, 4f);
            PhysicsProp crate = FindProp("Chair", chair);
            Move(crate, Player.transform.position + Vector3.forward * 1.2f);
            yield return Seconds(0.4f);
            Player.LookAtPoint(crate.Center);
            Input.Press(KeyCode.G);
            yield return Seconds(0.2f);
            Assert.AreSame(crate, Melee.Held, "G did not pick the prop up");
            Player.LookAtPoint(enemy.transform.position + Vector3.up * 1.1f);
            float before = enemy.Health;
            Input.Press(KeyCode.G);
            yield return Seconds(1f);
            Assert.IsNull(Melee.Held);
            Assert.Less(enemy.Health, before, "thrown prop never hit");
        }

        [UnityTest]
        public IEnumerator CivilianHitCostsTimeAndBreaksCombo_WithoutPoints()
        {
            yield return Breach(KeyCode.Q);
            yield return Seconds(0.1f);
            Actor first = Rooms.CurrentRoom.Active(0).Actor;
            Stage(first, 3f);
            yield return ShootUntilDead(first);
            long score = Run.TotalScore;
            float time = Run.TimeRemaining;

            Actor civilian = Rooms.CurrentRoom.Civilians[0].GetComponent<Actor>();
            Assert.IsTrue(civilian.gameObject.activeSelf);
            Stage(civilian, 3f);
            // Hit-stop and slow motion stretch the fire cooldown left over from the kill.
            yield return Seconds(0.4f);
            Input.Click();
            yield return Seconds(0.3f);
            Assert.AreEqual(score, Run.TotalScore);
            Assert.AreEqual(1, Run.FriendlyFireCount, "civilian not hit: hp " + civilian.Health + " ammo " + Weapon.Ammo +
                " captured " + Player.CursorCaptured + " at " + civilian.transform.position);
            Assert.AreEqual(1, Run.Combo);
            Assert.Less(Run.TimeRemaining, time - 2.9f);
            Input.Click();
            yield return Seconds(0.3f);
            Assert.AreEqual(1, Run.FriendlyFireCount, "one civilian penalised twice");
        }

        [UnityTest]
        public IEnumerator SevenRoomsLoopBackToTheCasinoWithoutReloading()
        {
            yield return Breach(KeyCode.E);
            var visited = new List<string>();
            for (int i = 0; i < 7; i++)
            {
                visited.Add(Rooms.CurrentRoom.DisplayName);
                Assert.IsNull(Rooms.ArmedDoor, "exit armed before the room was clear");
                yield return ClearRoom();
                Assert.AreEqual(i + 1, Run.RoomsCleared);
                Assert.AreSame(Rooms.CurrentRoom.Exit, Rooms.ArmedDoor);
                yield return BreachArmedDoor(KeyCode.E);
            }

            CollectionAssert.AreEqual(new[]
            {
                "Casino", "VipLounge", "HotelSuites", "GamblingDen", "BackOffice", "LoadingArea", "KitchenVault"
            }, visited);
            Assert.AreEqual("Casino", Rooms.CurrentRoom.DisplayName);
            Assert.AreEqual(3, Rooms.RemainingHostiles);
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                Assert.IsTrue(Rooms.CurrentRoom.Active(i).Actor.IsAlive, "a corpse was reused without reset");
            }

            // 21 SAFE kills never expiring the combo: 250 x (1..21) plus seven room bonuses.
            Assert.AreEqual(250L * 231L + 7L * 500L, Run.TotalScore);
        }

        [UnityTest]
        public IEnumerator EnemyTypesBehaveDifferently()
        {
            var shots = new int[1];
            System.Action<AudioCue> listen = cue => { if (cue == AudioCue.EnemyShot) shots[0]++; };
            Sfx.Requested += listen;
            yield return Breach(KeyCode.Q, false);
            WakeEveryone();
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -6f));
            RoomTemplate room = Rooms.CurrentRoom;
            var last = new Vector3[room.ActiveCount];
            var peak = new Dictionary<EnemyKind, float>();
            var closest = new Dictionary<EnemyKind, float>();
            for (int i = 0; i < room.ActiveCount; i++)
            {
                last[i] = room.Active(i).transform.position;
            }

            float hurt = 0f;
            Health.OnDamaged += (amount, from) => hurt += amount;
            float end = Time.realtimeSinceStartup + 12f;
            float sampled = Time.time;
            while (Time.realtimeSinceStartup < end)
            {
                yield return Seconds(0.2f);
                Health.ResetHealth();
                float dt = Time.time - sampled;
                sampled = Time.time;
                for (int i = 0; i < room.ActiveCount; i++)
                {
                    EnemyAI enemy = room.Active(i);
                    Vector3 now = enemy.transform.position;
                    float speed = Vector3.Distance(now, last[i]) / Mathf.Max(0.01f, dt);
                    last[i] = now;
                    float distance = Vector3.Distance(now, Player.transform.position);
                    peak[enemy.Kind] = Mathf.Max(peak.ContainsKey(enemy.Kind) ? peak[enemy.Kind] : 0f, speed);
                    closest[enemy.Kind] = Mathf.Min(closest.ContainsKey(enemy.Kind) ? closest[enemy.Kind] : 99f, distance);
                }
            }

            Sfx.Requested -= listen;
            string report = string.Format("peak R{0:F1} B{1:F1} G{2:F1}; closest R{3:F1} B{4:F1} G{5:F1}; shots {6}; damage {7}",
                peak[EnemyKind.Runner], peak[EnemyKind.Bruiser], peak[EnemyKind.Gunman], closest[EnemyKind.Runner],
                closest[EnemyKind.Bruiser], closest[EnemyKind.Gunman], shots[0], hurt);
            Debug.Log(report);
            Assert.Greater(shots[0], 0, "gunmen never fired: " + report);
            Assert.Less(closest[EnemyKind.Bruiser], 2.2f, "bruiser never reached melee: " + report);
            Assert.Less(closest[EnemyKind.Runner], 2.2f, "runner never closed in: " + report);
            Assert.Greater(peak[EnemyKind.Runner], peak[EnemyKind.Gunman] + 1f, "runner is not faster: " + report);
            Assert.Greater(hurt, 0f, report);
        }

        [UnityTest]
        public IEnumerator ResetRestoresEverything_AndRepeatedRunsDoNotAccumulate()
        {
            Vector3 spawn = Player.transform.position;
            int objects = -1;
            for (int cycle = 0; cycle < 3; cycle++)
            {
                yield return Breach(KeyCode.Q);
                Actor enemy = Rooms.CurrentRoom.Active(0).Actor;
                Stage(enemy, 3f);
                yield return ShootUntilDead(enemy);
                Assert.AreEqual(500L, Run.TotalScore, "duplicate subscription in cycle " + cycle);
                yield return ClearRoom();
                Assert.AreEqual(1, Run.RoomsCleared);

                yield return HoldToRestart();
                yield return Seconds(0.3f);
                Assert.AreEqual(0L, Run.TotalScore);
                Assert.AreEqual(1f, Time.timeScale);
                Assert.Less(Vector3.Distance(spawn, Player.transform.position), 0.2f);
                Assert.AreEqual(Weapon.MagazineSize, Weapon.Ammo);
                foreach (Doorway door in Rooms.Doorways)
                {
                    Assert.IsTrue(door.IsClosed, door.name + " left open");
                }

                Assert.AreEqual(0, Object.FindObjectsOfType<Actor>().Length, "characters left active");
                int count = Object.FindObjectsOfType<Transform>(true).Length;
                if (objects >= 0)
                {
                    Assert.AreEqual(objects, count, "object count grew between runs");
                }

                objects = count;
            }
        }

        [UnityTest]
        public IEnumerator TimerExpiry_EndScreen_LeaderboardPersists_ThenReturnsToIdle()
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Rooms.CurrentRoom.Active(0).Actor;
            Slay(enemy);
            Run.Tick(200f, false);
            yield return Seconds(0.3f);
            Assert.AreEqual(GameState.EndScreen, Run.State);
            Assert.IsFalse(Weapon.CanShoot);
            Assert.IsTrue(Game.SaveCurrentRun("ZZ9"));
            Assert.IsFalse(Game.SaveCurrentRun("ZZ9"), "same run saved twice");

            // R goes straight into the next run, and a reset back to the title. Neither touches the board.
            yield return Seconds(0.5f);
            Input.Press(KeyCode.R);
            yield return Seconds(0.2f);
            Assert.AreEqual(GameState.Playing, Run.State);
            yield return BackToTitle();
            var board = new LeaderboardManager(System.IO.Path.Combine(DataDirectory, "leaderboard.json")).GetTopEntries();
            Assert.AreEqual(1, board.Count, "R wiped or never wrote the leaderboard");
            Assert.AreEqual(500L, board[0].score);

            yield return Breach(KeyCode.E);
            Run.Tick(200f, false);
            yield return null;
            Run.Tick(RunState.AutoResetSeconds + 0.1f, false);
            yield return Seconds(0.2f);
            Assert.AreEqual(GameState.Idle, Run.State);
        }

        [UnityTest]
        public IEnumerator KnockoutEndsTheRun()
        {
            yield return Breach(KeyCode.Q);
            Health.TakeDamage(500f, Vector3.zero);
            yield return null;
            yield return null;
            Assert.AreEqual(GameState.EndScreen, Run.State);
            Assert.IsFalse(Weapon.CanShoot, "could still shoot on the end screen");
            Assert.IsFalse(Player.CursorCaptured, "cursor still locked, initials cannot be typed");
        }

        [UnityTest]
        public IEnumerator KillWhileTheDoorIsStillOpeningCounts()
        {
            Input.Press(KeyCode.Q);
            yield return null;
            yield return null;
            Assert.AreEqual(0, Rooms.RoomsEntered, "door finished too early to test");
            Rooms.CombatEnabled = false;
            Slay(Rooms.CurrentRoom.Active(0).Actor);
            yield return Seconds(1f);
            Assert.AreEqual(1, Rooms.RoomsEntered);
            Assert.AreEqual(500L, Run.TotalScore, "kill during the door swing not scored");
            Assert.AreEqual(4, Rooms.RemainingHostiles);
            for (int i = 1; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                Slay(Rooms.CurrentRoom.Active(i).Actor);
            }

            yield return null;
            Assert.AreSame(Rooms.CurrentRoom.Exit, Rooms.ArmedDoor, "room can never be cleared");
        }

        [UnityTest]
        public IEnumerator CarriedPropDoesNotFollowThePlayerThroughTheNextDoor()
        {
            yield return Breach(KeyCode.E);
            PhysicsProp chair = FindProp("Chair");
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5.5f));
            Move(chair, Player.transform.position + Vector3.forward * 1.2f);
            yield return Seconds(0.4f);
            Player.LookAtPoint(chair.Center);
            Input.Press(KeyCode.G);
            yield return Seconds(0.2f);
            Assert.AreSame(chair, Melee.Held);
            yield return ClearRoom();
            yield return BreachArmedDoor(KeyCode.E);
            Assert.IsNull(Melee.Held);
            Assert.IsFalse(chair.transform.IsChildOf(Player.transform), "chair stuck to the camera");
            foreach (Collider collider in chair.GetComponentsInChildren<Collider>())
            {
                Assert.IsTrue(collider.enabled, "chair left without collision");
            }
        }

        private PhysicsProp FindProp(string prefix, PhysicsProp except = null)
        {
            foreach (PhysicsProp prop in Rooms.CurrentRoom.Props)
            {
                if (prop != except && prop.name.StartsWith(prefix))
                {
                    return prop;
                }
            }

            Assert.Fail("no prop " + prefix);
            return null;
        }

        private static void Move(PhysicsProp prop, Vector3 position)
        {
            var body = prop.GetComponent<Rigidbody>();
            position.y = 0.02f;
            body.position = position;
            prop.transform.SetPositionAndRotation(position, Quaternion.identity);
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }
    }
}
