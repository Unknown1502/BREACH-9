using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using Breach.Gameplay;
using Breach.VFX;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Breach.PlayTests
{
    // What keeps the frame rate steady at the booth: nothing unseen is drawn, and nothing slow
    // (disk, first-time set-up, making sounds) happens in the middle of a fight.
    public sealed class ReleaseTests : BreachTestBase
    {
        private sealed class FormatProbe : MonoBehaviour
        {
            public RenderTextureFormat Format;

            private void OnRenderImage(RenderTexture source, RenderTexture destination)
            {
                Format = source.format;
                Graphics.Blit(source, destination);
            }
        }

        private static int Drawn(RoomTemplate room)
        {
            return room.GetComponentsInChildren<Renderer>().Count(r => r.enabled && !r.forceRenderingOff);
        }

        private static int Total(RoomTemplate room)
        {
            return room.GetComponentsInChildren<Renderer>().Count(r => r.enabled);
        }

        private static bool Lit(RoomTemplate room)
        {
            return room.Lamps.Any(l => l.isActiveAndEnabled);
        }

        private static int LobbyLamps()
        {
            return GameObject.Find("Lobby").GetComponentsInChildren<Light>().Count(l => l.isActiveAndEnabled);
        }

        private void WalkIn()
        {
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -4f));
        }

        // Every solid surface the player could look at from here must actually be drawn.
        private void AssertNoHoles(string where)
        {
            Vector3 eye = Player.ViewCamera.transform.position;
            // Off centre, so no ray slips through the crack between two closed door leaves.
            for (int yaw = 3; yaw < 360; yaw += 6)
            {
                for (int pitch = -40; pitch <= 40; pitch += 10)
                {
                    RaycastHit hit;
                    if (!Physics.Raycast(eye, Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward, out hit, 60f, GameLayers.SightMask))
                    {
                        continue;
                    }

                    Renderer seen = hit.collider.GetComponentInChildren<Renderer>();
                    if (seen != null)
                    {
                        Assert.IsFalse(seen.forceRenderingOff, where + ": a hole where " + seen.name + " should be, yaw " + yaw);
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator RoomsBehindClosedDoorsAreNotDrawnOrLit()
        {
            RoomTemplate casino = Rooms.Rooms[0];
            RoomTemplate vip = Rooms.Rooms[1];
            foreach (RoomTemplate room in Rooms.Rooms)
            {
                Assert.Less(Drawn(room), Total(room) / 3, room.DisplayName + " is drawn behind a closed door");
                Assert.IsFalse(Lit(room), room.DisplayName + " is lit behind a closed door");
            }

            Assert.Greater(LobbyLamps(), 0, "the lobby is dark on the title screen");

            Input.Press(KeyCode.Q);
            yield return Seconds(0.25f);
            Assert.AreEqual(Total(casino), Drawn(casino), "the casino must be there as the door opens");
            Assert.IsTrue(Lit(casino));
            Assert.Greater(LobbyLamps(), 0, "the lobby went dark while the player was still in it");
            yield return Seconds(2f);
            WalkIn();
            yield return Seconds(1f);
            Assert.AreEqual(0, LobbyLamps(), "the lobby is still lit behind the closed door");
            Assert.AreEqual(Total(casino), Drawn(casino));

            yield return ClearRoom();
            yield return Seconds(0.3f);
            Assert.IsFalse(Lit(vip), "the next room is lit before its door opens");
            yield return BreachArmedDoor(KeyCode.Q);
            Assert.AreEqual(Total(vip), Drawn(vip));
            Assert.IsTrue(Lit(casino), "the room behind went dark with its door open");
            WalkIn();
            yield return Seconds(1f);
            Assert.IsFalse(Lit(casino), "the room behind is still lit");
            Assert.Less(Drawn(casino), Total(casino) / 3, "the room behind is still drawn");
            Assert.AreEqual(Total(vip), Drawn(vip));
        }

        [UnityTest]
        public IEnumerator HidingARoomNeverLeavesAHole()
        {
            AssertNoHoles("lobby");
            for (int i = 0; i < Rooms.Rooms.Length; i++)
            {
                yield return i == 0 ? Breach(KeyCode.Q) : BreachArmedDoor(KeyCode.Q);
                AssertNoHoles("doorway of " + Rooms.CurrentRoom.DisplayName);
                WalkIn();
                yield return Seconds(1f);
                AssertNoHoles(Rooms.CurrentRoom.DisplayName);
                yield return ClearRoom();
                yield return Seconds(0.3f);
            }
        }

        [UnityTest]
        public IEnumerator WhatIsThrownIntoTheNextRoomStaysVisible()
        {
            yield return Breach(KeyCode.Q);
            PhysicsProp prop = Rooms.CurrentRoom.Props[0];
            Actor body = Rooms.CurrentRoom.Active(0).Actor;
            WalkIn();
            yield return Seconds(1f);
            yield return ClearRoom();
            yield return Seconds(0.3f);
            yield return BreachArmedDoor(KeyCode.Q);
            Vector3 vip = Rooms.CurrentRoom.transform.position;
            prop.transform.position = vip + new Vector3(2f, 1f, 0f);
            WalkIn();
            yield return Seconds(1f);
            Assert.IsTrue(prop.GetComponentsInChildren<Renderer>().All(r => !r.forceRenderingOff), "the prop vanished");
            Assert.IsTrue(body.GetComponentsInChildren<Renderer>().All(r => r.forceRenderingOff), "a body behind the closed door is still drawn");

            yield return BackToTitle();
            yield return Breach(KeyCode.Q);
            Assert.AreEqual(Total(Rooms.Rooms[0]), Drawn(Rooms.Rooms[0]), "part of the casino stayed hidden after a reset");
        }

        [UnityTest]
        public IEnumerator NobodyIsKeptRunningBehindAClosedDoor()
        {
            yield return Breach(KeyCode.Q);
            RoomTemplate casino = Rooms.CurrentRoom;
            Actor thrown = casino.Active(0).Actor;
            Actor left = casino.Active(1).Actor;
            WalkIn();
            yield return Seconds(1f);
            yield return ClearRoom();
            yield return Seconds(0.3f);
            Assert.IsTrue(left.gameObject.activeSelf, "a body vanished while the player could still see it");
            yield return BreachArmedDoor(KeyCode.Q);
            Assert.IsTrue(left.gameObject.activeSelf, "a body vanished while the door was open");
            // The body flies; the character it belongs to stays marked where it died.
            Rigidbody[] parts = thrown.Rig.Ragdoll.Bodies;
            Vector3 flight = Rooms.CurrentRoom.transform.position + new Vector3(2f, 0.5f, 0f) - parts[0].position;
            Vector3[] landed = parts.Select(b => b.transform.position + flight).ToArray();
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].isKinematic = true;
                parts[i].transform.position = landed[i];
            }

            // One of the new room's enemies came out to meet the player and died in the casino.
            Actor follower = Rooms.CurrentRoom.Active(0).Actor;
            follower.Spawn(casino.transform.position + new Vector3(1f, 0.02f, 5f), Quaternion.identity);
            Slay(follower);
            yield return Seconds(0.2f);
            long score = Run.TotalScore;
            WalkIn();
            yield return Seconds(1f);
            Assert.IsTrue(thrown.gameObject.activeSelf, "a body in this room vanished");
            Assert.IsTrue(thrown.GetComponentsInChildren<Renderer>().All(r => !r.forceRenderingOff), "a body in this room is not drawn");
            Assert.AreEqual(1, casino.GetComponentsInChildren<Actor>().Length, "the closed room still has its cast running");
            Assert.IsFalse(follower.gameObject.activeSelf, "a body on the far side of the closed door is still running");
            Assert.AreEqual(Rooms.CurrentRoom.ActiveCount - 1, Rooms.RemainingHostiles);
            Assert.AreEqual(score, Run.TotalScore, "putting the cast away changed the score");
        }

        [UnityTest]
        public IEnumerator AnEnemyIsNeverShutOutOfItsOwnRoom()
        {
            yield return Breach(KeyCode.Q);
            Doorway door = Rooms.Doorways[0];
            for (int i = 1; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                Slay(Rooms.CurrentRoom.Active(i).Actor);
            }

            // It ran out after the player, who slips past it into the room.
            EnemyAI chaser = Rooms.CurrentRoom.Active(0);
            chaser.Actor.Spawn(door.transform.position - door.transform.forward * 2.5f + Vector3.up * 0.02f, door.transform.rotation);
            chaser.Prepare(Player, Health, Rooms.CurrentRoom.SpawnPoints);
            WalkIn();
            yield return Seconds(1f);
            Assert.IsFalse(door.IsClosed, "the door shut with a living enemy outside: the room could never be cleared");

            Rooms.CombatEnabled = true;
            chaser.Alert(0f);
            float limit = Time.realtimeSinceStartup + 10f;
            while (!door.IsClosed && Time.realtimeSinceStartup < limit)
            {
                Health.ResetHealth();
                yield return null;
            }

            Assert.IsTrue(door.IsClosed, "the door never shut behind the enemy");
            // Whoever stepped back out during the swing is brought in on the frame after it latches.
            yield return null;
            Assert.Greater(door.DepthOf(chaser.transform.position), 0f, "the enemy is on the wrong side");
            Slay(chaser.Actor);
            yield return Seconds(0.3f);
            Assert.IsNotNull(Rooms.ArmedDoor, "the exit never opened");
        }

        [UnityTest]
        public IEnumerator AnEnemyThatDartsOutAsTheDoorSwingsIsBroughtBack()
        {
            yield return Breach(KeyCode.Q);
            Doorway door = Rooms.Doorways[0];
            Actor runner = Rooms.CurrentRoom.Active(0).Actor;
            WalkIn();
            yield return null;
            yield return null;
            Assert.IsFalse(door.IsClosed);
            runner.ApplyDamage(new DamageInfo(1f, runner.transform.position + Vector3.up, Vector3.zero, DamageSource.Bullet, false));
            float health = runner.Health;
            runner.MoveTo(door.transform.position - door.transform.forward * 2f + Vector3.up * 0.02f);
            yield return Seconds(1f);
            Assert.IsTrue(door.IsClosed, "the door was already swinging");
            Assert.Greater(door.DepthOf(runner.transform.position), 0.3f, "an enemy is shut out of its own room");
            Assert.IsTrue(runner.IsAlive);
            Assert.AreEqual(health, runner.Health, "being brought in must not heal or hurt");
        }

        [UnityTest]
        public IEnumerator AFastReactionIsNotSavedToDiskUntilTheRunEnds()
        {
            string file = Path.Combine(DataDirectory, "daily-reaction.json");
            yield return Breach(KeyCode.Q);
            Actor enemy = Rooms.CurrentRoom.Active(0).Actor;
            Game.Analytics.Tracker.Cue(enemy.GetInstanceID(), "Casino", "Gunman", false, Time.realtimeSinceStartupAsDouble);
            yield return Seconds(0.2f);
            Slay(enemy);
            yield return null;
            long best = Game.BestReactionTodayMs;
            Assert.Greater(best, 0L, "the reaction was not measured");
            Assert.IsFalse(File.Exists(file), "the game wrote to disk in the middle of a fight");
            Health.TakeDamage(10000f, Player.transform.position + Vector3.forward);
            yield return Seconds(0.3f);
            Assert.AreEqual(GameState.EndScreen, Run.State);
            Assert.IsFalse(File.Exists(file), "a slow disk would freeze the knockout half-way");
            float limit = Time.realtimeSinceStartup + 3f;
            while (!Game.ResultsReady && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            yield return null;
            Assert.IsTrue(File.Exists(file), "the best reaction was never saved");
            Assert.AreEqual(best, new DailyReactionTracker(file).GetBestReactionMs(DateTime.Now));
        }

        [Test]
        public void TheWholeGameFolderIsReadAtLaunchEvenWithALockedFileInIt()
        {
            string folder = Path.Combine(DataDirectory, "game");
            Directory.CreateDirectory(Path.Combine(folder, "Data"));
            File.WriteAllBytes(Path.Combine(folder, "game.exe"), new byte[70000]);
            File.WriteAllBytes(Path.Combine(folder, "Data", "level0"), new byte[1234]);
            string locked = Path.Combine(folder, "Data", "locked");
            File.WriteAllBytes(locked, new byte[10]);
            using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.AreEqual(71234L, DiskWarmup.ReadAll(folder));
            }
        }

        private static class Cold
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static double A(int n)
            {
                double x = n;
                for (int i = 0; i < n; i++) { x = x * 2.5 + i; if (x > 1e6) x -= 1e6; else if (x < -1e6) x += 1e6; }
                for (int i = n; i > 0; i -= 2) { x = x / 3.5 - i; if (i % 3 == 0) x += 7.0; else if (i % 5 == 0) x -= 9.0; }
                switch (n % 7) { case 0: x += 1.0; break; case 1: x -= 2.0; break; case 2: x *= 3.0; break; default: x /= 4.0; break; }
                return x;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static double B(int n)
            {
                double x = n;
                for (int i = 0; i < n; i++) { x = x * 3.5 + i; if (x > 1e6) x -= 1e6; else if (x < -1e6) x += 1e6; }
                for (int i = n; i > 0; i -= 2) { x = x / 3.5 - i; if (i % 3 == 0) x += 7.0; else if (i % 5 == 0) x -= 9.0; }
                switch (n % 7) { case 0: x += 1.0; break; case 1: x -= 2.0; break; case 2: x *= 3.0; break; default: x /= 4.0; break; }
                return x;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static double C(int n)
            {
                double x = n;
                for (int i = 0; i < n; i++) { x = x * 4.5 + i; if (x > 1e6) x -= 1e6; else if (x < -1e6) x += 1e6; }
                for (int i = n; i > 0; i -= 2) { x = x / 3.5 - i; if (i % 3 == 0) x += 7.0; else if (i % 5 == 0) x -= 9.0; }
                switch (n % 7) { case 0: x += 1.0; break; case 1: x -= 2.0; break; case 2: x *= 3.0; break; default: x /= 4.0; break; }
                return x;
            }
        }

        private static class Warm
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static double A(int n)
            {
                double x = n;
                for (int i = 0; i < n; i++) { x = x * 2.5 + i; if (x > 1e6) x -= 1e6; else if (x < -1e6) x += 1e6; }
                for (int i = n; i > 0; i -= 2) { x = x / 3.5 - i; if (i % 3 == 0) x += 7.0; else if (i % 5 == 0) x -= 9.0; }
                switch (n % 7) { case 0: x += 1.0; break; case 1: x -= 2.0; break; case 2: x *= 3.0; break; default: x /= 4.0; break; }
                return x;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static double B(int n)
            {
                double x = n;
                for (int i = 0; i < n; i++) { x = x * 3.5 + i; if (x > 1e6) x -= 1e6; else if (x < -1e6) x += 1e6; }
                for (int i = n; i > 0; i -= 2) { x = x / 3.5 - i; if (i % 3 == 0) x += 7.0; else if (i % 5 == 0) x -= 9.0; }
                switch (n % 7) { case 0: x += 1.0; break; case 1: x -= 2.0; break; case 2: x *= 3.0; break; default: x /= 4.0; break; }
                return x;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static double C(int n)
            {
                double x = n;
                for (int i = 0; i < n; i++) { x = x * 4.5 + i; if (x > 1e6) x -= 1e6; else if (x < -1e6) x += 1e6; }
                for (int i = n; i > 0; i -= 2) { x = x / 3.5 - i; if (i % 3 == 0) x += 7.0; else if (i % 5 == 0) x -= 9.0; }
                switch (n % 7) { case 0: x += 1.0; break; case 1: x -= 2.0; break; case 2: x *= 3.0; break; default: x /= 4.0; break; }
                return x;
            }
        }

        private static double FirstCall(Func<int, double> method)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            method(1);
            return (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1e6 / System.Diagnostics.Stopwatch.Frequency;
        }

        // Compiling a hundred methods on the first kick was the one frame the first door of the day lost.
        [Test]
        public void CodeIsCompiledAtLaunchAndNotOnTheFirstKick()
        {
            CodeWarmup.Compile(typeof(Warm));
            FirstCall(n => n);
            // The quickest of three, so an interruption by Windows does not count.
            double cold = Math.Min(FirstCall(Cold.A), Math.Min(FirstCall(Cold.B), FirstCall(Cold.C)));
            double warm = Math.Min(FirstCall(Warm.A), Math.Min(FirstCall(Warm.B), FirstCall(Warm.C)));
            Debug.Log("first call, microseconds: cold " + cold.ToString("F1") + " warm " + warm.ToString("F1"));
            Assert.Less(warm, cold * 0.3, "still compiled on first use");
        }

        [Test]
        public void EveryMethodOfTheGameCanBeCompiledAhead()
        {
            int compiled = CodeWarmup.Compile(typeof(GameManager).Assembly.GetTypes());
            Assert.Greater(compiled, 700, "most of the game would still be compiled during play");
            Assert.AreEqual(GameState.Idle, Run.State, "compiling must not run anything");
        }

        private static float[] Noise(int count, float peak)
        {
            var random = new System.Random(4);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                data[i] = ((float)random.NextDouble() * 2f - 1f) * peak;
            }

            return data;
        }

        [Test]
        public void TheLoudestMomentNeverClipsTheSpeakers()
        {
            var limiter = Object.FindObjectOfType<MasterLimiter>();
            // Twice full scale: further over than anything measured in a fight.
            float[] loud = Noise(4096, 2f);
            float[] before = (float[])loud.Clone();
            limiter.Process(loud, 2);
            Assert.LessOrEqual(loud.Max(v => Mathf.Abs(v)), MasterLimiter.Ceiling + 1e-5f);
            Assert.Less(MasterLimiter.Ceiling, 1f);
            for (int i = 0; i < loud.Length; i += 2)
            {
                // Both ears are turned down together, so nothing jumps sideways.
                Assert.AreEqual(before[i] * loud[i + 1], before[i + 1] * loud[i], 1e-4f, "left and right were treated differently");
            }

        }

        [Test]
        public void NormalSoundPassesTheLimiterUntouched()
        {
            var limiter = Object.FindObjectOfType<MasterLimiter>();
            float[] data = Noise(4096, 0.8f);
            float[] before = (float[])data.Clone();
            limiter.Process(data, 2);
            CollectionAssert.AreEqual(before, data);

            // After a peak the level comes all the way back.
            limiter.Process(Noise(4096, 2f), 2);
            for (int i = 0; i < 40; i++)
            {
                limiter.Process(new float[2048], 2);
            }

            limiter.Process(data, 2);
            CollectionAssert.AreEqual(before, data);
            Assert.That(() => limiter.Process(data, 2), Is.Not.AllocatingGCMemory());
        }

        [UnityTest]
        public IEnumerator TheLimiterIsTheLastThingBeforeTheSpeakers()
        {
            var ears = Object.FindObjectsOfType<AudioListener>();
            Assert.AreEqual(1, ears.Length);
            Assert.AreEqual(1, ears[0].GetComponents<MasterLimiter>().Length, "the mix is not limited");
            yield break;
        }

        private static string Evidence(string folder)
        {
            return Directory.Exists(folder)
                ? string.Concat(Directory.GetFiles(folder).Select(File.ReadAllText))
                : string.Empty;
        }

        [UnityTest]
        public IEnumerator AFreezeIsWrittenDownWithWhatWasHappening()
        {
            string folder = Path.Combine(DataDirectory, "evidence");
            StallWatchdog dog = StallWatchdog.Begin(folder, DataDirectory);
            try
            {
                yield return Breach(KeyCode.Q);
                yield return Seconds(0.3f);
                Assert.That(() => dog.Observe(0.016f), Is.Not.AllocatingGCMemory());

                Thread.Sleep(400);
                yield return null;
                yield return Seconds(1f);
                string text = Evidence(folder);
                StringAssert.Contains("STALL", text);
                foreach (string part in new[] { "scene Main", "state Playing", "GC heap", "door kicked", Rooms.CurrentRoom.ScreenName })
                {
                    StringAssert.Contains(part, text);
                }

                // Someone may close a frozen game before it ever draws another frame.
                Thread.Sleep(2700);
                StringAssert.Contains("NOT RESPONDING", Evidence(folder), "nothing is written until the freeze is over");
            }
            finally
            {
                Object.DestroyImmediate(dog.gameObject);
            }

            StringAssert.Contains("session ended", Evidence(folder));
        }

        [UnityTest]
        public IEnumerator TheStallLogMovesWhenTheGameFolderIsReadOnly()
        {
            // A file where the folder should be: nothing can be written there.
            string blocked = Path.Combine(DataDirectory, "blocked");
            File.WriteAllText(blocked, string.Empty);
            string fallback = Path.Combine(DataDirectory, "fallback");
            StallWatchdog dog = StallWatchdog.Begin(blocked, fallback);
            yield return Seconds(0.2f);
            Object.DestroyImmediate(dog.gameObject);
            StringAssert.Contains("session ended", Evidence(fallback));
        }

        [UnityTest]
        public IEnumerator AResetKeepsTheBestReactionOfTheDay()
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Rooms.CurrentRoom.Active(0).Actor;
            Game.Analytics.Tracker.Cue(enemy.GetInstanceID(), "Casino", "Gunman", false, Time.realtimeSinceStartupAsDouble);
            yield return Seconds(0.2f);
            Slay(enemy);
            yield return null;
            long best = Game.BestReactionTodayMs;
            yield return BackToTitle();
            Assert.AreEqual(best, Game.BestReactionTodayMs);
            Assert.AreEqual(best, new DailyReactionTracker(Path.Combine(DataDirectory, "daily-reaction.json"))
                .GetBestReactionMs(DateTime.Now));
        }

        [UnityTest]
        public IEnumerator EverythingIsReadyBeforeTheFirstVisitor()
        {
            var made = new HashSet<string>(Resources.FindObjectsOfTypeAll<AudioClip>().Select(c => c.name));
            foreach (AudioCue cue in Enum.GetValues(typeof(AudioCue)))
            {
                Assert.IsTrue(made.Contains("BREACH-9 " + cue), cue + " would be made in the middle of a run");
            }

            foreach (RoomTemplate room in Rooms.Rooms)
            {
                foreach (Actor actor in room.GetComponentsInChildren<Actor>(true))
                {
                    Assert.IsNotNull(actor.DisplayName, room.DisplayName + ": " + actor.name + " is not set up yet");
                    Assert.IsFalse(actor.gameObject.activeSelf, actor.name + " was left standing in " + room.DisplayName);
                }
            }

            yield break;
        }

        [UnityTest]
        public IEnumerator FixedSceneryIsBatchedAndTrimCastsNoShadow()
        {
            string[] trim = { "wainscot", "rail", "skirting", "crown", "trim", "panel", "beam" };
            foreach (RoomTemplate room in Rooms.Rooms)
            {
                Transform[] leaves = { room.Exit.LeftLeaf, room.Exit.RightLeaf };
                MeshRenderer[] fixedParts = room.GetComponentsInChildren<MeshRenderer>()
                    .Where(r => r.enabled && r.GetComponentInParent<PhysicsProp>() == null && r.GetComponent<TMPro.TMP_Text>() == null &&
                                r.GetComponentInParent<LootObjective>() == null && !leaves.Any(r.transform.IsChildOf)).ToArray();
                Assert.IsFalse(leaves.SelectMany(l => l.GetComponentsInChildren<MeshRenderer>(true)).Any(r => r.isPartOfStaticBatch),
                    "the exit of " + room.DisplayName + " would be drawn shut when it opens");
                int batched = fixedParts.Count(r => r.isPartOfStaticBatch);
                Assert.Greater(batched, fixedParts.Length * 9 / 10, room.DisplayName + " draws its scenery piece by piece");
                Assert.IsFalse(room.Props.SelectMany(p => p.GetComponentsInChildren<MeshRenderer>(true)).Any(r => r.isPartOfStaticBatch),
                    "a prop that has to move is fixed in " + room.DisplayName);
                Assert.IsFalse(fixedParts.Any(r => trim.Contains(r.name) && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off),
                    "flat trim is drawn into the shadow maps of " + room.DisplayName);
                Assert.IsTrue(fixedParts.Where(r => r.name == "wall").All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On),
                    "walls must stop light reaching the next room");
            }

            yield break;
        }

        [UnityTest]
        public IEnumerator DrawingTheLampsTogetherLooksTheSame()
        {
            Camera camera = Player.ViewCamera;
            var pass = camera.GetComponent<LampPass>();
            // The grain moves; compare the lighting itself.
            camera.GetComponent<CameraGrade>().enabled = false;
            for (int i = 0; i < Rooms.Rooms.Length; i++)
            {
                yield return i == 0 ? Breach(KeyCode.Q) : BreachArmedDoor(KeyCode.Q);
                WalkIn();
                yield return Seconds(1f);
                Time.timeScale = 0f;
                for (int view = 0; view < 2; view++)
                {
                    Vector3 centre = Rooms.CurrentRoom.transform.position;
                    Player.LookAtPoint(centre + new Vector3(view == 0 ? 2f : -6f, 1.4f, view == 0 ? 8f : -2f));
                    yield return null;
                    Color[] together = Photograph(camera);
                    int drawn = pass.Drawn;
                    Assert.Greater(drawn, 1, "no lamps in view");
                    Assert.Less(drawn, LampPass.MostLamps);
                    pass.enabled = false;
                    Color[] apart = Photograph(camera);
                    Light[] lamps = UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.enabled && l.shadows == LightShadows.None).ToArray();
                    foreach (Light lamp in lamps) lamp.enabled = false;
                    Color[] dark = Photograph(camera);
                    foreach (Light lamp in lamps) lamp.enabled = true;
                    pass.enabled = true;
                    double difference = 0d;
                    double light = 0d;
                    float worst = 0f;
                    for (int p = 0; p < together.Length; p++)
                    {
                        // As the eye sees it: on a monitor's scale, not the camera's linear one.
                        Color a = together[p].gamma;
                        Color b = apart[p].gamma;
                        float d = Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
                        difference += d;
                        worst = Mathf.Max(worst, d);
                        light += Mathf.Abs(b.r - dark[p].gamma.r);
                    }

                    difference /= together.Length;
                    light /= together.Length;
                    Debug.Log("LAMPS " + Rooms.CurrentRoom.DisplayName + " view " + view + " lamps " + drawn + " mean difference " +
                              (difference * 255d).ToString("F3") + "/255 worst " + (worst * 255f).ToString("F1") + " lamps add " + (light * 255d).ToString("F1"));
                    Assert.Greater(light * 255d, 2d, "the comparison has no lamp light in it");
                    Assert.Less(difference * 255d, 0.3d, Rooms.CurrentRoom.DisplayName + " is lit differently");
                }

                Time.timeScale = 1f;
                yield return ClearRoom();
                yield return Seconds(0.3f);
            }
        }

        [UnityTest]
        public IEnumerator TheCameraUsesTheCompactHdrFormat()
        {
            var probe = Player.ViewCamera.gameObject.AddComponent<FormatProbe>();
            Player.ViewCamera.Render();
            Assert.AreEqual(RenderTextureFormat.RGB111110Float, probe.Format);
            yield break;
        }
    }
}
