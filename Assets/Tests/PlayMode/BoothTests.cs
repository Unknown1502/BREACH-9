using System.Collections;
using Breach.Booth;
using Breach.Core;
using Breach.Feedback;
using Breach.Enemies;
using Breach.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    public class BoothSpectatorTests : BreachTestBase
    {
        private SpectatorDisplayController Screen { get { return Object.FindObjectOfType<SpectatorDisplayController>(); } }
        private BoothBroadcastState Broadcast { get { return Object.FindObjectOfType<BoothBroadcastState>(); } }
        private SpectatorMapController Map { get { return Object.FindObjectOfType<SpectatorMapController>(true); } }

        [UnityTest]
        public IEnumerator OneDisplayShowsACompactPanelAwayFromTheCrosshair()
        {
            Assert.IsNotNull(Screen, "no spectator controller in the scene");
            Screen.ApplyDisplays(1);
            yield return Breach(KeyCode.Q);

            Assert.IsFalse(Screen.BroadcastVisible, "the full broadcast would cover the game");
            Assert.IsTrue(Screen.CompactVisible, "nothing for spectators on a single screen");
            var corners = new Vector3[4];
            Screen.CompactPanel.GetWorldCorners(corners);
            Vector2 centre = new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height) * 0.5f;
            Assert.Less(corners[2].x, centre.x - UnityEngine.Screen.width * 0.2f, "the panel reaches into the aiming area");
        }

        [UnityTest]
        public IEnumerator ASecondDisplayGetsTheBroadcastAndTheHudStaysClean()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);

            Assert.IsTrue(Screen.BroadcastVisible);
            Assert.AreEqual(1, Screen.BroadcastCanvas.targetDisplay);
            Assert.IsFalse(Screen.CompactVisible, "the compact panel is only the one-screen fallback");
        }

        [UnityTest]
        public IEnumerator TheOperatorCanPreviewTheBroadcastOnOneScreen()
        {
            Screen.ApplyDisplays(1);
            Input.Press(KeyCode.F4);
            yield return null;
            yield return null;
            Assert.IsTrue(Screen.BroadcastVisible);
            Assert.AreEqual(0, Screen.BroadcastCanvas.targetDisplay);

            Input.Press(KeyCode.F4);
            yield return null;
            yield return null;
            Assert.IsFalse(Screen.BroadcastVisible);
        }

        // One screen has to be the crowd's between visitors and the player's during a run.
        [UnityTest]
        public IEnumerator TheCrowdScreenGivesWayToAVisitorAndComesBackAfterwards()
        {
            Screen.ApplyDisplays(1);
            Input.Press(KeyCode.F4);
            yield return Seconds(0.1f);
            Assert.IsTrue(Screen.BroadcastVisible);
            StringAssert.Contains("STEP UP", Screen.AttractText);

            yield return Breach(KeyCode.Q);
            Assert.IsFalse(Screen.BroadcastVisible, "the visitor is playing behind the crowd's screen");
            Assert.IsTrue(Screen.CompactVisible);

            yield return HoldToRestart();
            yield return Seconds(0.3f);
            Assert.IsTrue(Screen.BroadcastVisible, "the attract screen did not come back");
            StringAssert.Contains("STEP UP", Screen.AttractText);
            Assert.IsEmpty(Screen.ReportText);

            // Switched off by the operator, it stays off.
            Input.Press(KeyCode.F4);
            yield return Seconds(0.1f);
            yield return Breach(KeyCode.Q);
            yield return BackToTitle();
            Assert.IsFalse(Screen.BroadcastVisible);
        }

        [UnityTest]
        public IEnumerator TheOperatorCanStillLookAtTheCrowdScreenDuringARun()
        {
            Screen.ApplyDisplays(1);
            yield return Breach(KeyCode.Q);
            Input.Press(KeyCode.F4);
            yield return Seconds(0.1f);
            Assert.IsTrue(Screen.BroadcastVisible);
            Input.Press(KeyCode.F4);
            yield return Seconds(0.1f);
            Assert.IsFalse(Screen.BroadcastVisible);
            yield return BackToTitle();
            Assert.IsFalse(Screen.BroadcastVisible, "a look during a run is not the attract screen");
        }

        [UnityTest]
        public IEnumerator TheMapPutsThePlayerWhereTheyStandInTheRoom()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            Vector3 centre = Rooms.CurrentRoom.transform.position;
            Player.Teleport(centre + new Vector3(4.5f, 0.05f, -4.5f));
            Player.LookAtPoint(Player.transform.position + new Vector3(5f, 1.62f, 0f));
            yield return Seconds(0.25f);

            float side = Map.Size;
            RectTransform marker = Map.PlayerMarker;
            Assert.AreEqual(side * 0.25f, marker.anchoredPosition.x, side * 0.02f, "east of centre");
            Assert.AreEqual(-side * 0.25f, marker.anchoredPosition.y, side * 0.02f, "south of centre");
            // Facing +X is a quarter turn clockwise from the top of the map.
            Assert.AreEqual(270f, marker.localEulerAngles.z, 3f);
        }

        [UnityTest]
        public IEnumerator TheMapShowsEveryLivingCharacterAndReusesItsMarkers()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            yield return Seconds(0.25f);
            RoomTemplate room = Rooms.CurrentRoom;
            int hostiles = room.ActiveCount;
            Assert.AreEqual(hostiles, Map.Count(MapMarker.Hostile));
            Assert.AreEqual(1, Map.Count(MapMarker.Civilian), "FAST entry fields one civilian");

            Slay(room.Active(0).Actor);
            yield return Seconds(0.25f);
            Assert.AreEqual(hostiles - 1, Map.Count(MapMarker.Hostile), "the dead stay off the map");

            int objects = Map.GetComponentsInChildren<Transform>(true).Length;
            yield return BackToTitle();
            Assert.AreEqual(0, Map.Count(MapMarker.Hostile), "a reset empties the map");
            yield return Breach(KeyCode.E);
            yield return Seconds(0.25f);
            Assert.AreEqual(objects, Map.GetComponentsInChildren<Transform>(true).Length, "markers are pooled");
        }

        [UnityTest]
        public IEnumerator TheBroadcastReportsTheRunAndEachKillOnce()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            RoomTemplate room = Rooms.CurrentRoom;
            string kind = room.Active(0).Kind.ToString().ToUpperInvariant();
            Slay(room.Active(0).Actor);
            yield return Seconds(0.3f);

            Assert.AreEqual(1, Broadcast.Feed.Count);
            StringAssert.Contains(kind + " ELIMINATED", Broadcast.Feed[0].Text);
            StringAssert.Contains("+" + Run.TotalScore.ToString("N0"), Broadcast.Feed[0].Text);
            StringAssert.Contains(Run.TotalScore.ToString("N0"), Screen.ScoreText);
            StringAssert.Contains(room.DisplayName.ToUpperInvariant(), Screen.RoomText);
            StringAssert.Contains("LIVE BREACH", Screen.StatusText);
        }

        [UnityTest]
        public IEnumerator ResettingAndReplayingNeverDoublesAListener()
        {
            Screen.ApplyDisplays(2);
            for (int run = 0; run < 3; run++)
            {
                Broadcast.enabled = false;
                Broadcast.enabled = true;
                yield return Breach(KeyCode.Q);
                Assert.AreEqual(0, Broadcast.Feed.Count, "the last run's feed survived a reset");
                Slay(Rooms.CurrentRoom.Active(0).Actor);
                yield return null;
                Assert.AreEqual(1, Broadcast.Feed.Count, "run " + run);
                yield return BackToTitle();
            }
        }

        [UnityTest]
        public IEnumerator AnAmbushIsAnnouncedToTheCrowd()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q, false);
            Health.Invulnerable = true;
            AmbushDirector ambushes = Object.FindObjectOfType<AmbushDirector>();
            float limit = Time.realtimeSinceStartup + 4f;
            while (!ambushes.Trigger(AmbushPattern.Reinforcement) && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            yield return Seconds(0.2f);
            StringAssert.Contains("AMBUSH", Broadcast.AmbushWarning);
            StringAssert.Contains("AMBUSH", Screen.AlertText);
        }
    }

    public class CrowdContractTests : BreachTestBase
    {
        private CrowdContractManager Contracts { get { return Object.FindObjectOfType<CrowdContractManager>(); } }

        // The base class plays without contracts, so that its score assertions stay exact.
        [UnitySetUp]
        public IEnumerator OfferContracts()
        {
            yield return null;
            Contracts.Enabled = true;
        }

        private IEnumerator Choose(KeyCode key)
        {
            Input.Press(key);
            yield return null;
            yield return null;
        }

        private IEnumerator ResetRun()
        {
            return BackToTitle();
        }

        private int Posted(string text)
        {
            int count = 0;
            var feed = Object.FindObjectOfType<BoothBroadcastState>().Feed;
            for (int i = 0; i < feed.Count; i++)
            {
                count += feed[i].Text.Contains(text) ? 1 : 0;
            }

            return count;
        }

        [UnityTest]
        public IEnumerator OneChoicePerRunAndItStands()
        {
            yield return Choose(KeyCode.F3);
            Assert.AreEqual(ContractKind.ProtectVip, Contracts.Selected);
            yield return Choose(KeyCode.F1);
            Assert.AreEqual(ContractKind.ProtectVip, Contracts.Selected);
            yield return Breach(KeyCode.Q);
            Assert.AreEqual(ContractKind.ProtectVip, Contracts.Selected);
        }

        [UnityTest]
        public IEnumerator WithNoChoiceTheContractsTakeTurns()
        {
            var expected = new[]
            {
                ContractKind.BountyHunt, ContractKind.RushHour, ContractKind.ProtectVip, ContractKind.BountyHunt
            };
            foreach (ContractKind kind in expected)
            {
                yield return Breach(KeyCode.Q);
                Assert.AreEqual(kind, Contracts.Selected);
                yield return ResetRun();
                Assert.AreEqual(ContractKind.None, Contracts.Selected, "a reset keeps no contract");
            }
        }

        [UnityTest]
        public IEnumerator TheCountdownWaitsForAVisitorThenChoosesForThem()
        {
            Contracts.SelectionSeconds = 0.5f;
            yield return Seconds(0.8f);
            Assert.AreEqual(ContractKind.None, Contracts.Selected, "an empty booth chooses nothing");
            // The scripted input only reports the mouse as "any input".
            Input.Click();
            yield return Seconds(0.8f);
            Assert.AreEqual(ContractKind.BountyHunt, Contracts.Selected);
        }

        [UnityTest]
        public IEnumerator TheBountyPaysOnceOnTopOfTheKill()
        {
            yield return Choose(KeyCode.F1);
            yield return Breach(KeyCode.Q);
            Actor target = Contracts.BountyTarget;
            Assert.IsNotNull(target, "nobody was marked");
            Assert.AreEqual(Faction.Hostile, target.Faction);

            long before = Run.TotalScore;
            long killed = 0L;
            System.Action<KillReport> listen = report => killed = report.Points;
            Game.OnKillReport += listen;
            Slay(target);
            yield return null;
            Game.OnKillReport -= listen;
            Assert.Greater(killed, 0L);
            Assert.AreEqual(before + killed + Contracts.Bonus(ContractKind.BountyHunt), Run.TotalScore);
            Assert.IsTrue(Contracts.Completed);
            Assert.IsNull(Contracts.BountyTarget);
            Assert.AreEqual(1, Posted("BOUNTY CLAIMED"));
            Assert.IsFalse(Run.RegisterContractBonus(500), "paid twice");
        }

        // Switching every booth component off and on, run after run, must leave each listening exactly once.
        [UnityTest]
        public IEnumerator RepeatedVisitsNeverPayOrCelebrateTwice()
        {
            for (int visit = 0; visit < 4; visit++)
            {
                foreach (MonoBehaviour part in Object.FindObjectsOfType<MonoBehaviour>())
                {
                    if (part.GetType().Namespace == "Breach.Booth")
                    {
                        part.enabled = false;
                        part.enabled = true;
                    }
                }

                yield return Choose(KeyCode.F1);
                yield return Breach(KeyCode.Q);
                Actor target = Contracts.BountyTarget;
                target.ApplyDamage(new DamageInfo(1000f, target.transform.position + Vector3.up, Vector3.forward,
                    DamageSource.Bullet, true));
                yield return null;
                Assert.AreEqual(1, Posted("ELIMINATED"), "visit " + visit);
                Assert.AreEqual(1, Posted("BOUNTY CLAIMED"), "visit " + visit);
                Assert.AreEqual(20f, Object.FindObjectOfType<BoothHypeSystem>().Value, "visit " + visit);
                Assert.AreEqual(Contracts.Bonus(ContractKind.BountyHunt), Run.ContractBonusPaid);
                yield return ResetRun();
            }
        }

        [UnityTest]
        public IEnumerator AMissedBountyCostsNothing()
        {
            Contracts.BountySeconds = 0.5f;
            yield return Choose(KeyCode.F1);
            yield return Breach(KeyCode.Q);
            Actor target = Contracts.BountyTarget;
            yield return Seconds(1f);
            Assert.IsTrue(Contracts.Failed);
            Assert.IsNull(Contracts.BountyTarget);
            Assert.AreEqual(0L, Run.TotalScore);
            Slay(target);
            yield return null;
            Assert.AreEqual(Run.LastAward, Run.TotalScore, "only the kill itself scored");
        }

        [UnityTest]
        public IEnumerator RushHourAddsOneRunnerToTheFirstRoomOnly()
        {
            yield return Choose(KeyCode.F2);
            yield return Breach(KeyCode.Q);
            RoomTemplate room = Rooms.CurrentRoom;
            EnemyKind[] plan = EncounterPlan.Build(0, true);
            Assert.AreEqual(plan.Length + 1, room.ActiveCount);
            int runners = 0;
            for (int i = 0; i < room.ActiveCount; i++)
            {
                runners += room.Active(i).Kind == EnemyKind.Runner ? 1 : 0;
                for (int j = 0; j < i; j++)
                {
                    Assert.Greater(Vector3.Distance(room.Active(i).transform.position, room.Active(j).transform.position),
                        0.6f, "two hostiles share a spawn");
                }
            }

            Assert.AreEqual(System.Array.FindAll(plan, k => k == EnemyKind.Runner).Length + 1, runners);

            Assert.IsFalse(Contracts.Completed);
            yield return ClearRoom();
            yield return Seconds(0.2f);
            Assert.IsTrue(Contracts.Completed);
            Assert.AreEqual(1, Posted("RUSH HOUR BEATEN"));

            yield return BreachArmedDoor(KeyCode.Q);
            Assert.AreEqual(EncounterPlan.Build(1, true).Length, Rooms.CurrentRoom.ActiveCount);
        }

        [UnityTest]
        public IEnumerator AnUnhurtVipPaysAndAHurtOneDoesNot()
        {
            yield return Choose(KeyCode.F3);
            yield return Breach(KeyCode.Q);
            Assert.IsNotNull(Contracts.VipTarget);
            Assert.AreEqual(Faction.Civilian, Contracts.VipTarget.Faction);
            yield return ClearRoom();
            yield return Seconds(0.2f);
            Assert.IsTrue(Contracts.Completed);
            Assert.AreEqual(1, Posted("VIP PROTECTED"));

            yield return ResetRun();
            yield return Choose(KeyCode.F3);
            yield return Breach(KeyCode.Q);
            Slay(Contracts.VipTarget);
            yield return null;
            Assert.IsTrue(Contracts.Failed);
            yield return ClearRoom();
            yield return Seconds(0.2f);
            Assert.IsFalse(Contracts.Completed);
            Assert.AreEqual(0, Posted("VIP PROTECTED"));
        }

        [UnityTest]
        public IEnumerator TheCrowdCanReadAllThreeOffersBeforeARun()
        {
            var screen = Object.FindObjectOfType<SpectatorDisplayController>();
            screen.ApplyDisplays(2);
            yield return Seconds(0.3f);
            StringAssert.Contains("F1", screen.OffersText);
            StringAssert.Contains("BOUNTY HUNT", screen.OffersText);
            StringAssert.Contains("RUSH HOUR", screen.OffersText);
            StringAssert.Contains("PROTECT THE VIP", screen.OffersText);
        }
    }

    public class BoothHypeTests : BreachTestBase
    {
        private BoothHypeSystem Hype { get { return Object.FindObjectOfType<BoothHypeSystem>(); } }

        private void Kill(int slot, DamageSource source = DamageSource.Bullet, bool head = false)
        {
            Actor actor = Rooms.CurrentRoom.Active(slot).Actor;
            actor.ApplyDamage(new DamageInfo(1000f, actor.transform.position + Vector3.up, Vector3.forward, source, head));
        }

        [UnityTest]
        public IEnumerator SkilfulPlayFillsTheMeterAndFriendlyFireDrainsIt()
        {
            yield return Breach(KeyCode.Q);
            Kill(0, DamageSource.Bullet, true);
            Assert.AreEqual(20f, Hype.Value, "head shot");
            Kill(1);
            Assert.AreEqual(38f, Hype.Value, "a kill, chained");
            Actor civilian = Rooms.CurrentRoom.Civilians[0].GetComponent<Actor>();
            Slay(civilian);
            Assert.AreEqual(13f, Hype.Value, "friendly fire");

            yield return Seconds(4.6f);
            Kill(2, DamageSource.Kick);
            Assert.AreEqual(31f, Hype.Value, "kick finish");
            yield return Seconds(4.6f);
            Kill(3, DamageSource.Prop);
            Assert.AreEqual(53f, Hype.Value, "furniture kill");
        }

        [UnityTest]
        public IEnumerator AFullMeterIsOneShowtimeWithNoScoreAttached()
        {
            var screen = Object.FindObjectOfType<SpectatorDisplayController>();
            screen.ApplyDisplays(2);
            Hype.CelebrationSeconds = 1f;
            int stings = 0;
            System.Action<AudioCue> listen =
                cue => stings += cue == AudioCue.ShowtimeSting ? 1 : 0;
            Sfx.Requested += listen;
            long points = 0L;
            System.Action<KillReport> add = report => points += report.Points;
            Game.OnKillReport += add;
            System.Action<long, string> bonus = (amount, label) => points += amount;
            Game.OnBonus += bonus;

            yield return Breach(KeyCode.Q);
            for (int i = 0; i < 4; i++)
            {
                Kill(i, DamageSource.Bullet, true);
            }

            yield return Seconds(0.3f);
            Assert.IsTrue(Hype.IsShowtime);
            Assert.AreEqual(1, Hype.Showtimes);
            StringAssert.Contains("HOUSE GOES WILD", screen.BannerText);
            StringAssert.Contains("HOUSE GOES WILD", Object.FindObjectOfType<BoothHud>().BannerText);
            Kill(4, DamageSource.Bullet, true);
            Assert.AreEqual(1, Hype.Showtimes, "retriggered while celebrating");
            Assert.AreEqual(1, stings);
            Assert.AreEqual(points, Run.TotalScore, "showtime is spectacle only");

            yield return Seconds(1.2f);
            Assert.IsFalse(Hype.IsShowtime);
            Assert.AreEqual(0f, Hype.Value);
            Assert.AreEqual(string.Empty, screen.BannerText);
            Sfx.Requested -= listen;
            Game.OnKillReport -= add;
            Game.OnBonus -= bonus;
        }

        [UnityTest]
        public IEnumerator ACleanRoomCountsAndAResetEmptiesTheMeter()
        {
            yield return Breach(KeyCode.E);
            RoomTemplate room = Rooms.CurrentRoom;
            Assert.AreEqual(3, room.ActiveCount);
            for (int i = 0; i < 3; i++)
            {
                Kill(i);
            }

            yield return Seconds(0.3f);
            // 8, then 8 + 10 twice for the chain, then 15 for leaving the room spotless.
            Assert.AreEqual(59f, Hype.Value);
            yield return BackToTitle();
            Assert.AreEqual(0f, Hype.Value);
            Assert.AreEqual(0, Hype.Showtimes);
        }

        [UnityTest]
        public IEnumerator AQuickAnswerToAnAmbushCounts()
        {
            yield return Breach(KeyCode.Q, false);
            Health.Invulnerable = true;
            AmbushDirector ambushes = Object.FindObjectOfType<AmbushDirector>();
            float limit = Time.realtimeSinceStartup + 4f;
            while (!ambushes.Trigger(AmbushPattern.Reinforcement) && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Actor ambusher = Rooms.CurrentRoom.Active(Rooms.CurrentRoom.ActiveCount - 1).Actor;
            // Faster than this the analytics calls it a guess, not a response.
            yield return Seconds(0.2f);
            float before = Hype.Value;
            ambusher.ApplyDamage(new DamageInfo(1f, ambusher.transform.position + Vector3.up, Vector3.forward,
                DamageSource.Bullet, false));
            Assert.AreEqual(before + 15f, Hype.Value);
        }
    }

    public class BoothRunTests : BreachTestBase
    {
        private SpectatorDisplayController Screen { get { return Object.FindObjectOfType<SpectatorDisplayController>(); } }
        private BoothHud Hud { get { return Object.FindObjectOfType<BoothHud>(); } }
        private CrowdContractManager Contracts { get { return Object.FindObjectOfType<CrowdContractManager>(); } }

        [Test]
        public void RanksClimbWithTheScore()
        {
            Assert.AreEqual("HOUSE GUEST", RaidReport.Rank(0));
            Assert.AreEqual("CARD SHARK", RaidReport.Rank(3000));
            Assert.AreEqual("HIGH ROLLER", RaidReport.Rank(8000));
            Assert.AreEqual("PIT BOSS", RaidReport.Rank(16000));
            Assert.AreEqual("HOUSE BREAKER", RaidReport.Rank(30000));
        }

        [UnityTest]
        public IEnumerator TheRaidReportTellsTheWholeRun()
        {
            Contracts.Enabled = true;
            Screen.ApplyDisplays(2);
            Input.Press(KeyCode.F1);
            yield return null;
            yield return null;
            yield return Breach(KeyCode.Q);
            yield return ClearRoom();
            Run.Tick(200f, false);
            yield return Seconds(0.4f);
            Assert.AreEqual(GameState.EndScreen, Run.State);

            string rank = RaidReport.Rank(Run.TotalScore);
            foreach (string line in new[]
            {
                "RAID REPORT", rank, Run.TotalScore.ToString("N0"), "ELIMINATIONS", "BEST COMBO", "ACCURACY", "ROOMS",
                "AVG REACTION", "FASTEST", "BOUNTY HUNT", "HYPE", "#1", "CAN YOU BEAT THE HOUSE RECORD?"
            })
            {
                StringAssert.Contains(line, Screen.ReportText);
            }

            StringAssert.Contains(rank, Hud.ReportText);
            StringAssert.Contains("BOUNTY HUNT", Hud.ReportText);
            StringAssert.Contains("#1", Hud.ReportText);
        }

        [UnityTest]
        public IEnumerator TheBoothResetsButKeepsItsRecords()
        {
            Contracts.Enabled = true;
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            Slay(Rooms.CurrentRoom.Active(0).Actor);
            Run.Tick(200f, false);
            yield return null;
            Assert.IsTrue(Game.SaveCurrentRun("ABC"));
            string best = Run.TotalScore.ToString("N0");

            yield return BackToTitle();
            yield return Seconds(0.1f);
            Assert.AreEqual(ContractKind.None, Contracts.Selected);
            Assert.AreEqual(0f, Object.FindObjectOfType<BoothHypeSystem>().Value);
            Assert.AreEqual(0, Object.FindObjectOfType<BoothBroadcastState>().Feed.Count);
            Assert.AreEqual(1, Game.GetTopEntries().Count, "a reset must not wipe the leaderboard");

            StringAssert.Contains("STEAL THE HOUSE", Screen.AttractText.Replace('\n', ' '));
            StringAssert.Contains("ABC", Screen.AttractText);
            StringAssert.Contains(best, Screen.AttractText);
            StringAssert.Contains("ABC", Hud.TodayText);
            Assert.AreEqual(string.Empty, Screen.ReportText);
        }

        [UnityTest]
        public IEnumerator AnUnattendedResultsScreenGoesBackToAttract()
        {
            Screen.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            Run.Tick(200f, false);
            yield return Seconds(RunState.AutoResetSeconds + 1.5f);
            Assert.AreEqual(GameState.Idle, Run.State);
            Assert.IsNull(Rooms.CurrentRoom);
            StringAssert.Contains("STEAL THE HOUSE", Screen.AttractText.Replace('\n', ' '));
        }

        [UnityTest]
        public IEnumerator AChoiceNobodyUsesIsOfferedAgain()
        {
            Contracts.Enabled = true;
            Contracts.IdleReopenSeconds = 0.5f;
            Input.Press(KeyCode.F2);
            yield return null;
            yield return null;
            Assert.AreEqual(ContractKind.RushHour, Contracts.Selected);
            yield return Seconds(1f);
            Assert.AreEqual(ContractKind.None, Contracts.Selected);
        }
    }
}
