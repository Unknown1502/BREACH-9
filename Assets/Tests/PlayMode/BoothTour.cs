#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Breach.Booth;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    // Plays one booth visit and saves both screens. Run by name in a windowed editor.
    // With one monitor the spectator screen is captured through the operator's F4 preview.
    public sealed class BoothTour : BreachTestBase
    {
        private static string Folder
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../Screenshots/Booth")); }
        }

        private IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), shot.EncodeToPNG());
            Debug.Log("SHOT " + name + " " + shot.width + "x" + shot.height);
            Object.Destroy(shot);
        }

        private IEnumerator Hold(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                Health.ResetHealth();
                yield return null;
            }
        }

        private IEnumerator Both(string name)
        {
            yield return Capture(name + "-player");
            yield return Press(KeyCode.F4);
            yield return Hold(0.3f);
            yield return Capture(name + "-spectator");
            yield return Press(KeyCode.F4);
        }

        private IEnumerator Press(KeyCode key)
        {
            Input.Press(key);
            yield return null;
            yield return null;
        }

        private void Aim(Actor actor)
        {
            Player.LookAtPoint(actor.transform.position + Vector3.up * 1.2f);
        }

        private void Headshot(Actor actor)
        {
            actor.ApplyDamage(new DamageInfo(1000f, actor.transform.position + Vector3.up * 1.6f, Vector3.forward,
                DamageSource.Bullet, true));
        }

        private void HeatTo(HeatStage stage)
        {
            var heat = Object.FindObjectOfType<HouseHeatController>();
            for (int i = 0; i < 60 && heat.Stage < stage; i++)
            {
                heat.Report(HeatSource.Alarm);
            }
        }

        // The house waking up, stage by stage, then a champion and a challenger who falls short.
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator TheHouseFightsBack()
        {
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "Booth 1080p");
            Object.FindObjectOfType<CrowdContractManager>().Enabled = true;
            yield return Press(KeyCode.F2);
            yield return Breach(KeyCode.Q);
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5.5f));
            Aim(Object.FindObjectOfType<CrowdContractManager>().ExtraRunner);
            yield return Hold(0.4f);
            yield return Both("20-quiet-rush-hour");
            yield return Hold(2f);
            HeatStage[] stages = { HeatStage.Alert, HeatStage.Lockdown, HeatStage.LastCall };
            string[] names = { "21-security-alert", "22-casino-lockdown", "23-house-is-coming" };
            for (int i = 0; i < stages.Length; i++)
            {
                HeatTo(stages[i]);
                yield return Hold(i == 0 ? 0.5f : 0.9f);
                yield return Both(names[i]);
                yield return Hold(2f);
            }

            Headshot(Rooms.CurrentRoom.Active(0).Actor);
            yield return Hold(0.2f);
            yield return Both("24-headshot");
            yield return Hold(1.5f);
            Run.Tick(Run.TimeRemaining - 8.6f, false);
            yield return Hold(0.4f);
            yield return Both("25-last-call");
            for (int i = 1; i < 4; i++)
            {
                Headshot(Rooms.CurrentRoom.Active(i).Actor);
            }

            string[] tags = { "ACE", "KAT", "ROX" };
            for (int run = 0; run < 4; run++)
            {
                Run.Tick(200f, false);
                yield return Hold(2.2f);
                if (run == 1 || run == 3)
                {
                    yield return Both(run == 1 ? "26-house-champion" : "27-house-still-stands");
                }

                if (run < 3)
                {
                    Assert.IsTrue(Game.SaveCurrentRun(tags[run]));
                }

                yield return BackToTitle();
                yield return Hold(0.5f);
                if (run == 2)
                {
                    yield return Both("28-attract-champion");
                }

                if (run == 3)
                {
                    yield break;
                }

                yield return Breach(KeyCode.Q);
                for (int i = 0; i < 3 - run; i++)
                {
                    Headshot(Rooms.CurrentRoom.Active(i).Actor);
                }
            }
        }

        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator Visit()
        {
            CrowdContractManager contracts = Object.FindObjectOfType<CrowdContractManager>();
            contracts.Enabled = true;
            // The booth's screens are 1080p, whatever size the editor window happens to be.
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "Booth 1080p");
            yield return Hold(1.5f);
            yield return Both("01-attract");

            Input.Click();
            yield return Hold(2.2f);
            yield return Both("02-contract-selection");
            yield return Press(KeyCode.F1);
            yield return Hold(0.3f);
            yield return Both("03-contract-locked");

            yield return Breach(KeyCode.Q);
            Actor target = contracts.BountyTarget;
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5.5f));
            Aim(target);
            yield return Hold(0.5f);
            yield return Capture("04-gameplay-bounty-player");

            AmbushDirector ambushes = Object.FindObjectOfType<AmbushDirector>();
            float limit = Time.realtimeSinceStartup + 4f;
            Rooms.CombatEnabled = true;
            while (!ambushes.Trigger(AmbushPattern.Reinforcement) && Time.realtimeSinceStartup < limit)
            {
                Health.ResetHealth();
                yield return null;
            }

            yield return Hold(0.4f);
            Rooms.CombatEnabled = false;
            Aim(target);
            yield return Both("05-map-and-ambush");

            Headshot(target);
            yield return Hold(0.25f);
            yield return Both("06-bounty-kill");

            RoomTemplate room = Rooms.CurrentRoom;
            for (int i = 0; i < room.ActiveCount && !Object.FindObjectOfType<BoothHypeSystem>().IsShowtime; i++)
            {
                if (room.Active(i).Actor.IsAlive)
                {
                    Aim(room.Active(i).Actor);
                    Headshot(room.Active(i).Actor);
                    yield return Hold(0.15f);
                }
            }

            Assert.IsTrue(Object.FindObjectOfType<BoothHypeSystem>().IsShowtime, "the tour never reached showtime");
            yield return Hold(0.4f);
            yield return Both("07-showtime");

            yield return Hold(4.5f);
            Run.Tick(200f, false);
            yield return Hold(0.6f);
            yield return Both("08-results");

            Assert.IsTrue(Game.SaveCurrentRun("ACE"));
            yield return Hold(1.2f);
            yield return Both("09-leaderboard-results");
            yield return BackToTitle();
            yield return Hold(1.5f);
            yield return Both("10-attract-with-record");

            yield return Press(KeyCode.F3);
            yield return Breach(KeyCode.Q);
            Vector3 vip = contracts.VipTarget.transform.position;
            Player.Teleport(vip + (Rooms.CurrentRoom.transform.position - vip).normalized * 4f + Vector3.up * 0.05f);
            Player.LookAtPoint(vip + Vector3.up * 1.6f);
            yield return Hold(0.5f);
            yield return Both("11-vip");
        }
    }
}
#endif
