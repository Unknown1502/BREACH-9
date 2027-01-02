using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Breach.Booth;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using Breach.UI;
using Breach.VFX;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    public abstract class HouseTestBase : BreachTestBase
    {
        protected HouseHeatController Heat { get { return Object.FindObjectOfType<HouseHeatController>(); } }
        protected HouseAlarm Alarm { get { return Object.FindObjectOfType<HouseAlarm>(); } }
        protected AmbushDirector Director { get { return Object.FindObjectOfType<AmbushDirector>(); } }
        protected BoothBroadcastState Broadcast { get { return Object.FindObjectOfType<BoothBroadcastState>(); } }
        protected SpectatorDisplayController Screen { get { return Object.FindObjectOfType<SpectatorDisplayController>(); } }
        protected BoothHud Hud { get { return Object.FindObjectOfType<BoothHud>(); } }
        protected CrowdContractManager Contracts { get { return Object.FindObjectOfType<CrowdContractManager>(); } }

        protected void HeatTo(HeatStage stage)
        {
            for (int i = 0; i < 60 && Heat.Stage < stage; i++)
            {
                Heat.Report(HeatSource.Alarm);
            }

            Assert.AreEqual(stage, Heat.Stage, "heat never got there");
        }

        protected IEnumerator ResetRun()
        {
            return BackToTitle();
        }

        protected void Kill(int slot, DamageSource source = DamageSource.Bullet, bool head = false)
        {
            Actor actor = Rooms.CurrentRoom.Active(slot).Actor;
            actor.ApplyDamage(new DamageInfo(1000f, actor.transform.position + Vector3.up, Vector3.forward, source, head));
        }

        protected int Posted(string text)
        {
            int count = 0;
            for (int i = 0; i < Broadcast.Feed.Count; i++)
            {
                count += Broadcast.Feed[i].Text.Contains(text) ? 1 : 0;
            }

            return count;
        }
    }

    public sealed class HouseHeatTests : HouseTestBase
    {
        [UnityTest]
        public IEnumerator LoudPlayRaisesTheHeat()
        {
            yield return Breach(KeyCode.Q);
            float heat = Heat.PointsFor(HeatSource.Alarm);
            Assert.AreEqual(heat, Heat.Value, 0.001f, "a kicked door trips an alarm");

            Stage(Rooms.CurrentRoom.Active(0).Actor, 4f);
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 8f, 1f));
            Input.Click();
            yield return Seconds(0.2f);
            Assert.AreEqual(1, Run.ShotsFired);
            Assert.AreEqual(heat += Heat.PointsFor(HeatSource.Gunfire), Heat.Value, 0.001f, "gunfire");

            Kill(0);
            Assert.AreEqual(heat += Heat.PointsFor(HeatSource.Kill), Heat.Value, 0.001f, "a kill");
            Kill(1, DamageSource.Prop);
            Assert.AreEqual(heat += Heat.PointsFor(HeatSource.Kill) + Heat.PointsFor(HeatSource.Destruction), Heat.Value,
                0.001f, "a kill with the furniture");

            yield return Seconds(0.5f);
            Assert.AreEqual(heat, Heat.Value, 0.001f, "heat rose with nothing happening");
        }

        [UnityTest]
        public IEnumerator BreakingThePlaceIsLoud()
        {
            yield return Breach(KeyCode.E);
            Assert.AreEqual(0f, Heat.Value, "easing in is silent");
            PhysicsProp bottle = null;
            foreach (PhysicsProp prop in Rooms.CurrentRoom.Props)
            {
                prop.Shot(prop.Center, Vector3.forward);
                if (prop.IsBroken)
                {
                    bottle = prop;
                    break;
                }
            }

            Assert.IsNotNull(bottle, "nothing in the first room breaks");
            Assert.AreEqual(Heat.PointsFor(HeatSource.Destruction), Heat.Value, 0.001f);
        }

        [UnityTest]
        public IEnumerator EachStageIsEnteredOnceAtItsThreshold()
        {
            yield return Breach(KeyCode.E);
            var stages = new List<HeatStage>();
            var values = new List<float>();
            System.Action<HeatStage> listen = stage => { stages.Add(stage); values.Add(Heat.Value); };
            Heat.OnStageChanged += listen;
            float last = 0f;
            for (int i = 0; i < 300; i++)
            {
                Heat.Report(HeatSource.Gunfire);
                Assert.GreaterOrEqual(Heat.Value, last);
                last = Heat.Value;
            }

            Heat.OnStageChanged -= listen;
            CollectionAssert.AreEqual(new[] { HeatStage.Alert, HeatStage.Lockdown, HeatStage.LastCall }, stages);
            Assert.AreEqual(25f, values[0], 0.5f);
            Assert.AreEqual(50f, values[1], 0.5f);
            Assert.AreEqual(75f, values[2], 0.5f);
            Assert.AreEqual(100f, Heat.Value, "heat is capped");
        }

        [UnityTest]
        public IEnumerator HeatOnlyRisesDuringARunAndEveryRunStartsCold()
        {
            Heat.Report(HeatSource.Alarm);
            Assert.AreEqual(0f, Heat.Value, "heat rose on the title screen");

            yield return Breach(KeyCode.Q);
            HeatTo(HeatStage.Lockdown);
            Run.Tick(200f, false);
            yield return null;
            Assert.AreEqual(GameState.EndScreen, Run.State);
            float reached = Heat.Value;
            Assert.Greater(reached, 0f, "the results need the heat that was reached");
            Heat.Report(HeatSource.Alarm);
            Assert.AreEqual(reached, Heat.Value, "heat rose on the results screen");

            // Nobody signs the book: the booth goes back to attract by itself.
            Run.Tick(Run.EndScreenSecondsRemaining - 0.1f, false);
            yield return Seconds(0.5f);
            Assert.AreEqual(GameState.Idle, Run.State);
            yield return Breach(KeyCode.E);
            Assert.AreEqual(0f, Heat.Value, "the last run's heat was carried over");
            Assert.AreEqual(HeatStage.Quiet, Heat.Stage);

            HeatTo(HeatStage.LastCall);
            yield return ResetRun();
            Assert.AreEqual(0f, Heat.Value, "R must clear the heat");
            Assert.AreEqual(HeatStage.Quiet, Heat.Stage);
            Assert.AreEqual(1f, Rooms.RestScale);
            Assert.AreEqual(0f, Director.HardBias);
        }

        [UnityTest]
        public IEnumerator HeatNeverChangesTheScore()
        {
            var scores = new long[2];
            for (int run = 0; run < 2; run++)
            {
                yield return Breach(KeyCode.Q);
                if (run == 1)
                {
                    HeatTo(HeatStage.LastCall);
                }

                Kill(0, DamageSource.Bullet, true);
                Kill(1, DamageSource.Kick);
                Kill(2, DamageSource.Prop);
                scores[run] = Run.TotalScore;
                Assert.AreEqual(3, Run.Chain);
                yield return ResetRun();
            }

            Assert.Greater(scores[0], 0L);
            Assert.AreEqual(scores[0], scores[1]);
        }

        [UnityTest]
        public IEnumerator AHurtVipRaisesTheHeat()
        {
            Contracts.Enabled = true;
            Input.Press(KeyCode.F3);
            yield return null;
            yield return null;
            yield return Breach(KeyCode.E);
            Slay(Contracts.VipTarget);
            Assert.AreEqual(Heat.PointsFor(HeatSource.VipLost), Heat.Value, 0.001f);
            Assert.Greater(Heat.Value, 0f);
        }

        // Pressure may shorten the next pause. It must not touch an attack already under way.
        [UnityTest]
        public IEnumerator EscalationShortensRestsButNeverAnAttackInProgress()
        {
            yield return Breach(KeyCode.Q, false);
            WakeEveryone();
            Health.Invulnerable = true;
            EnemyAI attacker = null;
            float limit = Time.realtimeSinceStartup + 8f;
            while (attacker == null && Time.realtimeSinceStartup < limit)
            {
                yield return null;
                for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
                {
                    if (Rooms.CurrentRoom.Active(i).Current == EnemyAI.State.Aiming)
                    {
                        attacker = Rooms.CurrentRoom.Active(i);
                    }
                }
            }

            Assert.IsNotNull(attacker, "nobody attacked");
            float health = attacker.Actor.Health;
            int hostiles = Rooms.RemainingHostiles;
            Assert.AreEqual(1f, attacker.RestScale);
            HeatTo(HeatStage.LastCall);
            Assert.AreEqual(EnemyAI.State.Aiming, attacker.Current, "the attack was interrupted");
            Assert.AreEqual(health, attacker.Actor.Health);
            Assert.AreEqual(hostiles, Rooms.RemainingHostiles, "heat brought in more enemies");
            Assert.Less(attacker.RestScale, 1f);
            Assert.GreaterOrEqual(attacker.RestScale, 0.6f, "too little rest to be fair");
        }

        [Test]
        public void HeatOnlyChangesWhichAmbushIsTriedFirst()
        {
            var settings = new AmbushSettings();
            var points = new List<AmbushPointInfo>();
            for (int i = 0; i < 12; i++)
            {
                points.Add(new AmbushPointInfo
                {
                    Position = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 8f,
                    Doorway = i % 3 == 0,
                    Reachable = true,
                    Clear = true
                });
            }

            var patterns = new[]
            {
                AmbushPattern.Doorway, AmbushPattern.Flank, AmbushPattern.BruiserRush, AmbushPattern.Crossfire,
                AmbushPattern.Reinforcement
            };
            int calm = 0;
            int hot = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                AmbushPattern chosen;
                AmbushPattern same;
                var plan = new List<AmbushSpawn>();
                Assert.IsTrue(AmbushRules.TryPlan(settings, new System.Random(seed), points, Vector3.zero, Vector3.forward,
                    patterns, plan, out chosen));
                AmbushRules.TryPlan(settings, new System.Random(seed), points, Vector3.zero, Vector3.forward, patterns, plan,
                    out same, 0f);
                Assert.AreEqual(chosen, same, "a calm house changed the draw");
                calm += AmbushRules.IsHard(chosen) ? 1 : 0;
                Assert.IsTrue(AmbushRules.TryPlan(settings, new System.Random(seed), points, Vector3.zero, Vector3.forward,
                    patterns, plan, out chosen, 1f));
                hot += AmbushRules.IsHard(chosen) ? 1 : 0;
                Assert.LessOrEqual(plan.Count, 2);
            }

            Assert.AreEqual(60, hot);
            Assert.Less(calm, 45);
        }

        [UnityTest]
        public IEnumerator AHotHouseStillKeepsEveryAmbushRule()
        {
            AmbushSettings settings = Director.Settings;
            float chance = settings.ChancePerRoom;
            float cooldown = settings.CooldownSeconds;
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "ambush on the title screen");
            Input.Press(KeyCode.Q);
            yield return null;
            yield return null;
            Assert.IsTrue(Rooms.IsDoorOpening);
            HeatTo(HeatStage.LastCall);
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "ambush through an opening door");
            yield return Seconds(1f);
            Health.Invulnerable = true;
            float limit = Time.realtimeSinceStartup + 4f;
            while (!Director.Trigger(AmbushPattern.Reinforcement) && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.IsTrue(Director.IsActive);
            int hostiles = Rooms.RemainingHostiles;
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "two ambushes at once");
            Assert.AreEqual(hostiles, Rooms.RemainingHostiles);
            Assert.AreEqual(chance, settings.ChancePerRoom, "heat made ambushes more frequent");
            Assert.AreEqual(cooldown, settings.CooldownSeconds);
            Assert.AreEqual(1, settings.MaxActiveAmbushes);

            yield return ResetRun();
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "ambush after a reset");
            yield return Breach(KeyCode.Q, false);
            HeatTo(HeatStage.LastCall);
            Run.Tick(200f, false);
            yield return null;
            Assert.IsFalse(Director.Trigger(AmbushPattern.Reinforcement), "ambush on the results screen");
        }

        [UnityTest]
        public IEnumerator TheLightsTurnAndComeBackExactly()
        {
            yield return Breach(KeyCode.E);
            Color ambient = RenderSettings.ambientSkyColor;
            Color fog = RenderSettings.fogColor;
            Light lamp = Rooms.CurrentRoom.GetComponentInChildren<Light>();
            Color colour = lamp.color;
            int lights = Object.FindObjectsOfType<Light>().Length;
            HeatTo(HeatStage.Lockdown);
            yield return Seconds(1.2f);
            Assert.Greater(Alarm.Level, 0f);
            Assert.AreNotEqual(ambient, RenderSettings.ambientSkyColor);
            Assert.AreNotEqual(colour, lamp.color);
            Assert.LessOrEqual(Object.FindObjectsOfType<Light>().Length, lights, "warning lights must not add real lights");

            yield return ResetRun();
            yield return Seconds(1.2f);
            Assert.AreEqual(0f, Alarm.Level);
            Assert.AreEqual(ambient, RenderSettings.ambientSkyColor);
            Assert.AreEqual(fog, RenderSettings.fogColor);
            Assert.AreEqual(colour, lamp.color);
        }

        [UnityTest]
        public IEnumerator LastCallSoundsOnceInTheFinalTenSeconds()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.E);
            int calls = 0;
            var seconds = new List<int>();
            System.Action call = () => calls++;
            System.Action<int> second = value => seconds.Add(value);
            Heat.OnFinalCall += call;
            Game.OnFinalSecond += second;
            float heat = Heat.Value;
            Run.Tick(Run.TimeRemaining - 11.5f, false);
            yield return Seconds(0.3f);
            Assert.AreEqual(0, calls, "too early");
            Assert.AreEqual(string.Empty, Screen.CountdownText);

            Run.Tick(Run.TimeRemaining - 9.8f, false);
            yield return Seconds(0.2f);
            Assert.AreEqual(1, calls);
            Assert.IsTrue(Heat.FinalCall);
            Assert.AreEqual(10, seconds[0]);
            Assert.AreEqual("LAST CALL", Broadcast.Headline);
            Assert.AreEqual(Mathf.CeilToInt(Run.TimeRemaining).ToString(), Screen.CountdownText);
            Assert.AreEqual(heat, Heat.Value, "the clock is not heat");

            // A kill buys two seconds: the countdown steps back, the call is not repeated.
            Kill(0);
            Kill(1);
            yield return Seconds(0.3f);
            Assert.Greater(Run.TimeRemaining, 10f);
            Assert.AreEqual(string.Empty, Screen.CountdownText);
            Run.Tick(Run.TimeRemaining - 5f, false);
            yield return Seconds(0.2f);
            Assert.AreEqual(1, calls, "last call repeated");
            Heat.OnFinalCall -= call;
            Game.OnFinalSecond -= second;
            yield return ResetRun();
            Assert.IsFalse(Heat.FinalCall);
            Assert.AreEqual(string.Empty, Screen.CountdownText);
        }

        // Every listener off and on again, run after run, must still hear each thing once.
        [UnityTest]
        public IEnumerator RepeatedRunsNeverDoubleTheHeat()
        {
            for (int visit = 0; visit < 3; visit++)
            {
                foreach (MonoBehaviour part in new MonoBehaviour[] { Heat, Alarm, Broadcast, Hud, Screen })
                {
                    part.enabled = false;
                    part.enabled = true;
                }

                yield return Breach(KeyCode.Q);
                Assert.AreEqual(Heat.PointsFor(HeatSource.Alarm), Heat.Value, 0.001f, "visit " + visit);
                Kill(0);
                Assert.AreEqual(Heat.PointsFor(HeatSource.Alarm) + Heat.PointsFor(HeatSource.Kill), Heat.Value, 0.001f,
                    "visit " + visit);
                HeatTo(HeatStage.Alert);
                Assert.AreEqual(1, Posted("SECURITY ALERT"), "visit " + visit);
                yield return ResetRun();
            }
        }
    }

    public sealed class HouseBroadcastTests : HouseTestBase
    {
        [UnityTest]
        public IEnumerator MajorMomentsBecomeHeadlines()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            Kill(0, DamageSource.Bullet, true);
            Assert.AreEqual("HEADSHOT", Broadcast.Headline);
            yield return Seconds(0.2f);
            Assert.AreEqual("HEADSHOT", Screen.HeadlineText.Split('\n')[0]);
            Kill(1, DamageSource.Prop);
            Assert.AreEqual("ENVIRONMENTAL ELIMINATION", Broadcast.Headline);
            Kill(2);
            Kill(3);
            Kill(4);
            // The fifth kill also trips the first alert, so the two share the screen in turn.
            bool streak = false;
            float end = Time.realtimeSinceStartup + 6f;
            while (Broadcast.Headline.Length > 0 && Time.realtimeSinceStartup < end)
            {
                streak |= Broadcast.Headline == "FIVE KILL STREAK";
                yield return null;
            }

            Assert.IsTrue(streak);
            yield return null;
            Assert.AreEqual(string.Empty, Broadcast.Headline, "headlines are brief");
            Assert.AreEqual(string.Empty, Screen.HeadlineText);
        }

        [UnityTest]
        public IEnumerator TheHouseAnnouncesEachStageOverSmallerNews()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            HeatTo(HeatStage.Alert);
            Assert.AreEqual("SECURITY ALERT", Broadcast.Headline);
            Kill(0, DamageSource.Bullet, true);
            Assert.AreEqual("SECURITY ALERT", Broadcast.Headline, "a head shot hid the alert");
            yield return Seconds(0.2f);
            StringAssert.Contains("ALERT", Screen.HeatText);
            StringAssert.Contains("ALERT", Hud.HeatText);
            StringAssert.Contains("SECURITY ALERT", Hud.BannerText);

            // Two big moments at once: the second waits its turn instead of being lost.
            HeatTo(HeatStage.Lockdown);
            HeatTo(HeatStage.LastCall);
            var seen = new List<string>();
            float end = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < end && Broadcast.Headline.Length > 0)
            {
                if (seen.Count == 0 || seen[seen.Count - 1] != Broadcast.Headline)
                {
                    seen.Add(Broadcast.Headline);
                }

                yield return null;
            }

            CollectionAssert.AreEqual(new[] { "SECURITY ALERT", "CASINO LOCKDOWN", "THE HOUSE IS COMING" }, seen);
            StringAssert.Contains("LAST CALL", Screen.HeatText);
        }

        [UnityTest]
        public IEnumerator TheEndOfARunIsAHeadlineAndAResetClearsIt()
        {
            yield return Breach(KeyCode.Q);
            Run.Tick(200f, false);
            yield return null;
            yield return null;
            Assert.AreEqual("RAID COMPLETE", Broadcast.Headline);
            yield return ResetRun();
            Assert.AreEqual(string.Empty, Broadcast.Headline);
        }

        [UnityTest]
        public IEnumerator ShowtimeAndAChargingBruiserAreHeadlines()
        {
            yield return Breach(KeyCode.Q, false);
            WakeEveryone();
            Health.Invulnerable = true;
            bool charged = false;
            float limit = Time.realtimeSinceStartup + 15f;
            while (!charged && Time.realtimeSinceStartup < limit)
            {
                Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5.5f));
                yield return null;
                charged = Broadcast.Headline == "BRUISER CHARGING";
            }

            Assert.IsTrue(charged, "no bruiser charge was broadcast");
            Rooms.CombatEnabled = false;
            for (int i = 0; i < 5; i++)
            {
                Kill(i, DamageSource.Bullet, true);
            }

            Assert.IsTrue(Object.FindObjectOfType<BoothHypeSystem>().IsShowtime);
            Assert.AreEqual("SHOWTIME", Broadcast.Headline);
        }

        [UnityTest]
        public IEnumerator TheCrowdSeesTheWholeRunAtAGlance()
        {
            Game.CurrentRun.StartRun();
            Run.Tick(200f, false);
            Assert.IsTrue(Game.SaveCurrentRun("ACE"));
            yield return ResetRun();
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            Kill(0);
            Kill(1);
            yield return Seconds(0.3f);
            StringAssert.Contains("KILLS  2", Screen.StatsText);
            StringAssert.Contains("STREAK  x2", Screen.StatsText);
            StringAssert.Contains("THREATS  " + Rooms.RemainingHostiles, Screen.StatsText);
            StringAssert.Contains(Rooms.CurrentRoom.DisplayName.ToUpperInvariant(), Screen.RoomText);
            StringAssert.Contains(Run.TotalScore.ToString("N0"), Screen.ScoreText);
            StringAssert.Contains(Mathf.RoundToInt(Heat.Value).ToString(), Screen.HeatText);
            StringAssert.Contains("QUIET", Screen.HeatText);
            StringAssert.Contains("NEW HOUSE RECORD", Screen.RecordText, "any score beats ACE's zero");
        }

        [UnityTest]
        public IEnumerator EachContractNamesItsPersonAndItsResult()
        {
            Contracts.Enabled = true;
            KeyCode[] keys = { KeyCode.F1, KeyCode.F2, KeyCode.F3 };
            string[] headlines = { "BOUNTY TARGET IDENTIFIED", "RUSH HOUR", "PROTECT THE VIP" };
            string[] markers = { "BOUNTY", "EXTRA RUNNER", "VIP" };
            string[] results = { "BOUNTY CLAIMED", "RUSH HOUR BEATEN", "VIP PROTECTED" };
            for (int i = 0; i < 3; i++)
            {
                Input.Press(keys[i]);
                yield return null;
                yield return null;
                yield return Breach(KeyCode.Q);
                Assert.AreEqual(headlines[i], Broadcast.Headline);
                yield return null;
                Assert.AreEqual(markers[i], Contracts.MarkerText);
                if (i == 1)
                {
                    Assert.AreEqual(EnemyKind.Runner, Contracts.ExtraRunner.GetComponent<EnemyAI>().Kind);
                }

                long paid = 0L;
                System.Action<long, string> bonus = (points, label) => paid += label == results[i] ? points : 0L;
                Game.OnBonus += bonus;
                yield return ClearRoom();
                yield return Seconds(0.2f);
                Game.OnBonus -= bonus;
                Assert.AreEqual(Contracts.Bonus(Contracts.Selected), paid, results[i]);
                Assert.AreEqual(string.Empty, Contracts.MarkerText);
                Run.Tick(200f, false);
                yield return Seconds(0.2f);
                StringAssert.Contains(i == 2 ? "VIP SURVIVED" : "COMPLETED", Hud.ReportText);
                yield return ResetRun();
            }
        }
    }

    public sealed class HouseScreenTests : HouseTestBase
    {
        private string TitleText()
        {
            string all = string.Empty;
            foreach (TMP_Text label in GameObject.Find("HUD/Idle").GetComponentsInChildren<TMP_Text>())
            {
                all += label.text + "\n";
            }

            return all;
        }

        [UnityTest]
        public IEnumerator TheTitleTeachesFiveControlsAndNamesTheChampion()
        {
            Screen.ApplyDisplays(2);
            yield return Seconds(0.2f);
            string title = TitleText();
            foreach (string line in new[]
            {
                "BREACH-9: ZERO HOUR", "STEAL THE HOUSE.  SURVIVE 60 SECONDS.", "MOVE", "AIM", "SHOOT", "KICK", "LEFT CLICK",
                "R / T", "RELOAD"
            })
            {
                StringAssert.Contains(line, title);
            }

            foreach (string late in new[] { "THROW", "SPRINT", "FULL RESET" })
            {
                StringAssert.DoesNotContain(late, title);
            }

            StringAssert.DoesNotContain("ACE", Hud.ChampionText);
            StringAssert.Contains("STEAL THE HOUSE", Screen.AttractText.Replace('\n', ' '));

            yield return Breach(KeyCode.Q);
            Kill(0);
            long score = Run.TotalScore;
            Run.Tick(200f, false);
            yield return null;
            Assert.IsTrue(Game.SaveCurrentRun("ACE"));
            yield return ResetRun();
            StringAssert.Contains("ACE", Hud.ChampionText);
            StringAssert.Contains(score.ToString("N0"), Hud.ChampionText);
            StringAssert.Contains("HOUSE CHAMPION", Screen.AttractText.Replace('\n', ' '));
            StringAssert.Contains("ACE", Screen.AttractText);
        }

        [UnityTest]
        public IEnumerator SecondaryControlsAppearOnlyWhenTheyHelp()
        {
            var ui = Object.FindObjectOfType<UIManager>();
            yield return Breach(KeyCode.Q);
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5.5f));
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 12f, 1f));
            yield return Seconds(0.4f);
            Assert.AreEqual(string.Empty, ui.PromptText);

            while (Weapon.Ammo > 2)
            {
                Input.Click();
                yield return Seconds(0.25f);
            }

            yield return Seconds(0.3f);
            StringAssert.Contains("[R]", ui.PromptText);
            StringAssert.Contains("[T]", ui.PromptText);
            StringAssert.Contains("RELOAD", ui.PromptText);
            Input.Press(KeyCode.T);
            yield return Seconds(1.6f);
            Assert.AreEqual(string.Empty, ui.PromptText);

            PhysicsProp chair = null;
            foreach (PhysicsProp prop in Rooms.CurrentRoom.Props)
            {
                chair = prop.Grabbable ? prop : chair;
            }

            Player.Teleport(new Vector3(chair.Center.x, 0.05f, chair.Center.z) + (Rooms.CurrentRoom.transform.position - chair.Center).normalized * 1.3f);
            Player.LookAtPoint(chair.Center);
            yield return Seconds(0.4f);
            Assert.IsTrue(Melee.CanGrab, "nothing in reach");
            StringAssert.Contains("PICK UP", ui.PromptText);
            Input.Press(KeyCode.G);
            yield return Seconds(0.4f);
            Assert.IsNotNull(Melee.Held);
            StringAssert.Contains("THROW", ui.PromptText);
            yield return ClearRoom();
            yield return Seconds(0.3f);
            StringAssert.DoesNotContain("PICK UP", ui.PromptText);
        }

        [UnityTest]
        public IEnumerator TheResultsSetTheNextChallenge()
        {
            Screen.ApplyDisplays(2);
            long first = 0L;
            for (int run = 0; run < 4; run++)
            {
                yield return Breach(KeyCode.Q);
                // Each visitor does worse than the last.
                for (int i = 0; i < 4 - run; i++)
                {
                    Kill(i);
                }

                HeatTo(HeatStage.Lockdown);
                long score = Run.TotalScore;
                Run.Tick(200f, false);
                yield return Seconds(0.3f);
                string expected = run < 3 ? "HOUSE CHAMPION!" : "THE HOUSE STILL STANDS.  NEXT CHALLENGER?";
                Assert.AreEqual(expected, Hud.VerdictText, "run " + run);
                StringAssert.Contains(expected, Screen.ReportText);
                StringAssert.Contains("LOCKDOWN", Hud.ReportText);
                StringAssert.Contains("LOCKDOWN", Screen.ReportText);
                if (run == 0)
                {
                    first = score;
                    StringAssert.Contains("NO RECORD YET", Hud.PreviousText);
                }
                else
                {
                    StringAssert.Contains("PL0", Hud.PreviousText);
                    StringAssert.Contains(first.ToString("N0"), Hud.PreviousText);
                }

                string previous = Hud.PreviousText;
                Assert.IsTrue(Game.SaveCurrentRun("PL" + run));
                yield return Seconds(0.2f);
                Assert.AreEqual(previous, Hud.PreviousText, "saving rewrote who held the record before");
                Assert.AreEqual(expected, Hud.VerdictText);
                yield return ResetRun();
            }

            Assert.AreEqual(4, Game.GetTopEntries().Count);
        }

        [UnityTest]
        public IEnumerator TheResultsNameTheScoreToBeat()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            Kill(0);
            Kill(1);
            long best = Run.TotalScore;
            Run.Tick(200f, false);
            yield return Seconds(0.3f);
            // Not signed in yet, but it is already the score to beat.
            StringAssert.Contains("BEAT " + best.ToString("N0"), Hud.ChallengeText);
            Assert.IsTrue(Game.SaveCurrentRun("ACE"));
            yield return Seconds(0.2f);
            StringAssert.Contains("BEAT ACE  " + best.ToString("N0"), Hud.ChallengeText);
            StringAssert.Contains("BEAT ACE  " + best.ToString("N0"), Screen.ReportText);
            yield return ResetRun();

            yield return Breach(KeyCode.Q);
            Kill(0);
            long gap = best - Run.TotalScore;
            Assert.Greater(gap, 0L);
            Run.Tick(200f, false);
            yield return Seconds(0.3f);
            StringAssert.Contains(gap.ToString("N0") + " SHORT", Hud.ChallengeText);
            StringAssert.Contains("BEAT ACE  " + best.ToString("N0"), Hud.ChallengeText);
            StringAssert.Contains("CAN YOU BEAT THE HOUSE RECORD?", Hud.ChallengeText);
        }

        [UnityTest]
        public IEnumerator RoomNamesReadAsWordsOnScreen()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            yield return ClearRoom();
            yield return Seconds(0.3f);
            yield return BreachArmedDoor(KeyCode.Q);
            yield return Seconds(0.3f);
            Assert.AreEqual("VipLounge", Rooms.CurrentRoom.DisplayName, "saved statistics are kept under this name");
            string[] shown = Object.FindObjectsOfType<TMPro.TMP_Text>().Select(t => t.text).ToArray();
            Assert.IsTrue(shown.Any(t => t.Contains("VIP LOUNGE")), "the crowd's screen does not name the room");
            Assert.IsFalse(shown.Any(t => t.Contains("VIPLOUNGE")), "a room name runs together");
        }

        [UnityTest]
        public IEnumerator NobodyIsChampionWithNothing()
        {
            yield return Breach(KeyCode.Q);
            Run.Tick(200f, false);
            yield return Seconds(0.2f);
            Assert.AreEqual("THE HOUSE STILL STANDS.  NEXT CHALLENGER?", Hud.VerdictText);
        }

        [UnityTest]
        public IEnumerator OneMonitorStillGetsTheHeatAndTheHeadlines()
        {
            Screen.ApplyDisplays(1);
            yield return Breach(KeyCode.Q);
            Assert.IsFalse(Screen.BroadcastVisible);
            HeatTo(HeatStage.Lockdown);
            yield return Seconds(0.2f);
            StringAssert.Contains("LOCKDOWN", Hud.HeatText);
            StringAssert.Contains("SECURITY ALERT", Hud.BannerText);
            // The second announcement waits for the first to be read.
            yield return Seconds(1.8f);
            StringAssert.Contains("LOCKDOWN", Hud.BannerText);
        }

        private static Rect Area(string path)
        {
            GameObject found = GameObject.Find(path);
            Assert.IsNotNull(found, path);
            var corners = new Vector3[4];
            ((RectTransform)found.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static Rect Row(string path)
        {
            GameObject found = GameObject.Find(path);
            Assert.IsNotNull(found, path);
            var rect = (RectTransform)found.transform;
            Vector2 size = rect.sizeDelta;
            Vector2 centre = Vector2.Scale(rect.anchorMin, new Vector2(1920f, 1080f)) + rect.anchoredPosition;
            return new Rect(centre - Vector2.Scale(size, rect.pivot), size);
        }

        [UnityTest]
        public IEnumerator HeadlinesNeverCoverTheMap()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            HeatTo(HeatStage.Alert);
            // Past the strip's entrance, when it is at its resting size.
            yield return Seconds(0.5f);
            Transform map = Object.FindObjectOfType<SpectatorMapController>().transform;
            var corners = new Vector3[4];
            ((RectTransform)map).GetWorldCorners(corners);
            Rect plan = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            string canvas = map.root.name;
            Assert.IsFalse(plan.Overlaps(Area(canvas + "/Headline")), "the strip hides people on the map");
            Assert.IsFalse(Area(canvas + "/Objective").Overlaps(Area(canvas + "/Headline")), "the strip hides the objective");
        }

        [UnityTest]
        public IEnumerator TheRaidReportNeverPrintsOverItself()
        {
            yield return Breach(KeyCode.Q);
            Run.Tick(200f, false);
            yield return Seconds(0.3f);
            // Measured on the 16:9 layout: a test window of another shape would move the rows apart.
            string[] lines = { "HUD/Verdict", "HUD/Rank", "HUD/Previous", "HUD/Summary", "HUD/EndScreen/TotalKills",
                "HUD/EndScreen/BoardTitle", "HUD/EndScreen/SaveStatus", "HUD/Challenge" };
            for (int i = 0; i < lines.Length; i++)
            {
                for (int j = i + 1; j < lines.Length; j++)
                {
                    Assert.IsFalse(Row(lines[i]).Overlaps(Row(lines[j])), lines[i] + " prints over " + lines[j]);
                }
            }
        }

        [UnityTest]
        public IEnumerator TheLongestRaidReportStaysOnItsCard()
        {
            Contracts.Enabled = true;
            Screen.ApplyDisplays(2);
            foreach (bool saved in new[] { false, true })
            {
                Input.Press(KeyCode.F3);
                yield return null;
                yield return null;
                yield return Breach(KeyCode.Q);
                if (saved)
                {
                    yield return ClearRoom();
                    yield return Seconds(0.2f);
                }

                Run.Tick(200f, false);
                yield return Seconds(0.3f);
                var text = GameObject.Find("SpectatorDisplay/Report/Text").GetComponent<TextMeshProUGUI>();
                StringAssert.Contains(saved ? "VIP SURVIVED" : "THE HOUSE STILL STANDS", text.text);
                text.ForceMeshUpdate();
                Assert.LessOrEqual(text.textBounds.size.x, text.rectTransform.rect.width + 1f, "spills over the side cards");
                Assert.LessOrEqual(text.textBounds.size.y, text.rectTransform.rect.height + 1f, "spills off the card");
                yield return ResetRun();
            }
        }

        [UnityTest]
        public IEnumerator TheContractLabelGivesWayToTheNameplate()
        {
            Contracts.Enabled = true;
            Input.Press(KeyCode.F1);
            yield return null;
            yield return null;
            yield return Breach(KeyCode.Q);
            var label = GameObject.Find("ContractLabel").GetComponent<TextMeshPro>();
            Actor bounty = Contracts.BountyTarget;
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 12f, 1f));
            yield return Seconds(2f);
            Assert.IsTrue(label.enabled, "the bounty is unmarked");
            Player.Teleport(bounty.transform.position + bounty.transform.forward * 2f + Vector3.up * 0.05f);
            for (int i = 0; i < 20 && Weapon.Aimed != bounty; i++)
            {
                Player.LookAtPoint(bounty.transform.position + Vector3.up * 1.1f);
                yield return null;
            }

            Assert.AreEqual(bounty, Weapon.Aimed, "never got the bounty in the sights");
            // The plate reads the aim one frame, the label follows at the end of it.
            yield return null;
            yield return null;
            Assert.IsFalse(label.enabled, "two names on one person");
            Assert.AreEqual("BOUNTY", Contracts.MarkerText, "the gem still marks them");
        }
    }
}
