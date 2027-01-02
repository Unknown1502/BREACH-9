using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Breach.Booth;
using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using Breach.Gameplay;
using Breach.UI;
using Breach.VFX;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Breach.PlayTests
{
    // What a stranger at the booth ran into in the first three minutes.
    public abstract class VisitorTestBase : BreachTestBase
    {
        protected BoothHud Hud { get { return Object.FindObjectOfType<BoothHud>(); } }
        protected SpectatorDisplayController Crowd { get { return Object.FindObjectOfType<SpectatorDisplayController>(); } }
        protected BoothHypeSystem Hype { get { return Object.FindObjectOfType<BoothHypeSystem>(); } }

        // How strongly a part of the HUD is drawn: its own opacity times every group it sits in.
        protected static float Opacity(string path)
        {
            GameObject part = GameObject.Find(path);
            Assert.IsNotNull(part, path + " is missing");
            var graphic = part.GetComponent<Graphic>();
            float alpha = graphic == null ? 1f : graphic.enabled ? graphic.color.a : 0f;
            foreach (CanvasGroup group in part.GetComponentsInParent<CanvasGroup>())
            {
                alpha *= group.alpha;
            }

            return alpha;
        }

        protected static string Words(string path)
        {
            GameObject part = GameObject.Find(path);
            Assert.IsNotNull(part, path + " is missing");
            return part.GetComponent<TMP_Text>().text;
        }

        protected void Headshot(int slot)
        {
            Actor actor = Rooms.CurrentRoom.Active(slot).Actor;
            actor.ApplyDamage(new DamageInfo(1000f, actor.transform.position + Vector3.up * 1.6f, Vector3.forward,
                DamageSource.Bullet, true));
        }

        protected IEnumerator UntilSettled()
        {
            float limit = Time.realtimeSinceStartup + 5f;
            while (Game.Breach.IsTransitioning && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.IsFalse(Game.Breach.IsTransitioning, "the breach never finished");
        }

        protected IEnumerator UntilReplay()
        {
            float limit = Time.realtimeSinceStartup + 4f;
            while (!Game.CanReplay && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.IsTrue(Game.CanReplay, "the results never took a key");
            yield return null;
        }

        protected IEnumerator Tap(KeyCode key)
        {
            Input.Press(key);
            yield return null;
            yield return null;
        }

        protected IEnumerator UntilInside()
        {
            float limit = Time.realtimeSinceStartup + 4f;
            while (Rooms.RoomsEntered == 0 && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.AreEqual(1, Rooms.RoomsEntered, "the first door never opened");
            Rooms.CombatEnabled = false;
        }

        // The share of the picture that is clearly different.
        protected static float Changed(Color[] before, Color[] after)
        {
            int changed = 0;
            for (int i = 0; i < before.Length; i++)
            {
                if (Mathf.Abs(before[i].grayscale - after[i].grayscale) > 0.005f)
                {
                    changed++;
                }
            }

            return changed / (float)before.Length;
        }
    }

    public sealed class BoothReplayTests : VisitorTestBase
    {
        [UnityTest]
        public IEnumerator TheResultsSayHowToPlayAgain()
        {
            yield return Breach(KeyCode.Q);
            Run.Tick(200f, false);
            yield return UntilReplay();
            Assert.AreEqual("[R] / [SPACE] PLAY AGAIN", Words("HUD/EndScreen/Replay/Text"));
            Assert.Greater(Opacity("HUD/EndScreen/Replay"), 0.95f);
            Assert.Greater(Opacity("HUD/EndScreen/Replay/Text"), 0.95f);
        }

        [UnityTest]
        public IEnumerator EitherKeyOnTheResultsStartsTheNextRun()
        {
            yield return Breach(KeyCode.Q);
            foreach (KeyCode key in new[] { KeyCode.R, KeyCode.Space })
            {
                Slay(Rooms.CurrentRoom.Active(0).Actor);
                Assert.Greater(Run.TotalScore, 0L);
                Run.Tick(200f, false);
                yield return UntilReplay();
                Assert.IsTrue(Game.SaveCurrentRun("ACE"));
                int saved = Game.GetTopEntries().Count;

                yield return Tap(key);
                Assert.AreEqual(GameState.Playing, Run.State, key + " did not start a run");
                Assert.IsTrue(Rooms.IsDoorOpening, key + " left the player in front of a closed door");
                Assert.AreEqual(0L, Run.TotalScore);
                Assert.AreEqual(0, Run.Kills);
                Assert.AreEqual(2f, Run.EntryMultiplier, "the last run opened with Q");
                Assert.AreEqual(100f, Health.Health);
                Assert.AreEqual(Weapon.MagazineSize, Weapon.Ammo);
                Assert.IsTrue(Player.CursorCaptured, "the mouse does not aim");
                Assert.AreEqual(saved, Game.GetTopEntries().Count, "a replay touched the leaderboard");
                Assert.AreEqual(0f, Hype.Value);
                Assert.Less(Opacity("HUD/EndScreen/Over"), 0.05f, "the results stayed up");
                Assert.AreEqual(string.Empty, Hud.VerdictText);

                float highest = 0f;
                float end = Time.realtimeSinceStartup + 0.4f;
                while (Time.realtimeSinceStartup < end)
                {
                    highest = Mathf.Max(highest, Player.transform.position.y);
                    yield return null;
                }

                Assert.Less(highest, 0.15f, key + " also made the player jump");
                yield return UntilInside();
            }
        }

        [UnityTest]
        public IEnumerator AReplayOpensTheFirstDoorTheSameWay()
        {
            yield return Breach(KeyCode.E);
            Run.Tick(200f, false);
            yield return UntilReplay();
            yield return Tap(KeyCode.R);
            Assert.AreEqual(GameState.Playing, Run.State);
            Assert.AreEqual(1f, Run.EntryMultiplier, "an eased door became a kicked one");
            yield return UntilInside();
            Assert.AreEqual(3, Rooms.CurrentRoom.ActiveCount);
        }

        // The run can end in the middle of a jump or a reload.
        [UnityTest]
        public IEnumerator KeysStillBeingHammeredDoNotSkipTheResults()
        {
            foreach (bool knockedOut in new[] { false, true })
            {
                yield return Breach(KeyCode.Q);
                if (knockedOut)
                {
                    Health.TakeDamage(500f, Vector3.zero);
                }
                else
                {
                    Run.Tick(200f, false);
                }

                float end = Time.realtimeSinceStartup + (knockedOut ? 1.3f : 0.4f);
                while (Time.realtimeSinceStartup < end)
                {
                    Input.Press(KeyCode.Space);
                    Input.Press(KeyCode.R);
                    yield return null;
                    Assert.AreEqual(GameState.EndScreen, Run.State, "the results were skipped");
                }

                yield return UntilReplay();
                yield return BackToTitle();
            }
        }

        [UnityTest]
        public IEnumerator TheMouseKeepsTheResultsUpAndNeverBlocksAReplay()
        {
            yield return Breach(KeyCode.Q);
            Run.Tick(200f, false);
            yield return Seconds(2f);
            Assert.Less(Run.EndScreenSecondsRemaining, 14f);
            Input.MouseDelta = new Vector2(1f, 0f);
            yield return Seconds(0.1f);
            Assert.Greater(Run.EndScreenSecondsRemaining, 14.8f, "moving the mouse");
            Input.MouseDelta = Vector2.zero;
            yield return Seconds(0.8f);
            Assert.Less(Run.EndScreenSecondsRemaining, 14.5f);
            Input.Click();
            yield return null;
            yield return null;
            Assert.Greater(Run.EndScreenSecondsRemaining, 14.8f, "clicking");

            Input.MouseDelta = new Vector2(1f, 0f);
            Input.Click();
            yield return Tap(KeyCode.R);
            Input.MouseDelta = Vector2.zero;
            Assert.AreEqual(GameState.Playing, Run.State, "a moving mouse blocked the replay");
        }

        private static void ClickOn(string path)
        {
            var click = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, GameObject.Find(path).transform.position)
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(click, hits);
            Assert.IsNotEmpty(hits, "a click on " + path + " reaches nothing");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, click, ExecuteEvents.pointerClickHandler);
        }

        // It looks like a button, and most people have the mouse in their hand.
        [UnityTest]
        public IEnumerator PlayAgainCanBeClicked()
        {
            yield return Breach(KeyCode.Q);
            Run.Tick(200f, false);
            yield return null;
            yield return null;
            ClickOn("HUD/EndScreen/Replay");
            yield return null;
            Assert.AreEqual(GameState.EndScreen, Run.State, "a stray click skipped the results");

            yield return UntilReplay();
            ClickOn("HUD/EndScreen/Replay");
            yield return null;
            Assert.AreEqual(GameState.Playing, Run.State, "the box ignores the mouse");
            yield return UntilInside();
        }

        [UnityTest]
        public IEnumerator InitialsAreTypedAndNotObeyed()
        {
            var field = Object.FindObjectOfType<TMP_InputField>();
            yield return Breach(KeyCode.Q);
            Run.Tick(200f, false);
            yield return UntilReplay();
            field.ActivateInputField();
            yield return Seconds(0.1f);
            Assert.IsTrue(field.isFocused, "the name field took no focus");
            yield return Tap(KeyCode.R);
            Assert.AreEqual(GameState.EndScreen, Run.State, "an R in somebody's name started a run");
            Assert.Less(Opacity("HUD/EndScreen/Replay/Text"), 0.6f, "the prompt promises a key that is being typed");

            // Someone walks off in the middle of their name: the next visitor needs the keyboard back.
            Run.Tick(Run.EndScreenSecondsRemaining - 0.05f, false);
            yield return Seconds(0.3f);
            Assert.AreEqual(GameState.Idle, Run.State);
            Assert.IsFalse(field.isFocused, "the name field still has the keyboard");
            Assert.IsFalse(Game.Breach.ResetKeySuppressed);
            Assert.IsFalse(EventSystem.current.sendNavigationEvents, "Space would also press whatever was clicked last, such as SAVE");
        }

        [UnityTest]
        public IEnumerator ShowtimeNeverCoversTheResults()
        {
            Crowd.ApplyDisplays(2);
            Hype.CelebrationSeconds = 4f;
            yield return Breach(KeyCode.Q);
            for (int i = 0; i < 4; i++)
            {
                Headshot(i);
            }

            yield return Seconds(0.3f);
            StringAssert.Contains("HOUSE GOES WILD", Hud.BannerText);
            StringAssert.Contains("HOUSE GOES WILD", Crowd.BannerText);
            Run.Tick(200f, false);
            yield return null;
            yield return null;
            Assert.IsTrue(Hype.IsShowtime, "nothing to hide");
            float end = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < end)
            {
                Assert.AreEqual(string.Empty, Hud.BannerText, "the banner lies over the rank");
                yield return null;
            }

            Assert.AreEqual(string.Empty, Crowd.BannerText, "the banner lies over the crowd's report");
        }
    }

    public sealed class BoothRestartKeyTests : VisitorTestBase
    {
        private const string Bar = "HUD/Playing/Restart";

        [UnityTest]
        public IEnumerator RAndTBothReload()
        {
            yield return Breach(KeyCode.E);
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 5f, 1f));
            foreach (KeyCode key in new[] { KeyCode.R, KeyCode.T })
            {
                Input.Click();
                yield return Seconds(0.3f);
                Assert.AreEqual(Weapon.MagazineSize - 1, Weapon.Ammo);
                yield return Tap(key);
                Assert.IsTrue(Weapon.IsReloading, key + " does not reload");
                yield return Seconds(1.5f);
                Assert.AreEqual(Weapon.MagazineSize, Weapon.Ammo);
                Assert.AreEqual(GameState.Playing, Run.State, key + " ended the run");
            }
        }

        [UnityTest]
        public IEnumerator ReloadingWithRNeverRestarts()
        {
            yield return Breach(KeyCode.E);
            Slay(Rooms.CurrentRoom.Active(0).Actor);
            long score = Run.TotalScore;
            yield return UntilSettled();
            for (int i = 0; i < 5; i++)
            {
                Input.Press(KeyCode.R);
                Input.Hold(KeyCode.R);
                float end = Time.realtimeSinceStartup + 0.13f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    Assert.Less(Opacity(Bar), 0.05f, "a reload flashes the restart bar");
                }

                Input.Release(KeyCode.R);
                yield return Seconds(0.1f);
            }

            Assert.AreEqual(GameState.Playing, Run.State);
            Assert.AreEqual(score, Run.TotalScore);
            Assert.AreEqual(1, Rooms.RoomsEntered);
        }

        [UnityTest]
        public IEnumerator HoldingRForASecondRestarts()
        {
            yield return Breach(KeyCode.Q);
            Slay(Rooms.CurrentRoom.Active(0).Actor);
            yield return UntilSettled();
            Input.Press(KeyCode.R);
            Input.Hold(KeyCode.R);
            yield return null;
            float started = Time.realtimeSinceStartup;
            float shown = -1f;
            float last = 0f;
            while (Run.State == GameState.Playing && Time.realtimeSinceStartup < started + 2f)
            {
                yield return null;
                if (Run.State != GameState.Playing)
                {
                    break;
                }

                Assert.GreaterOrEqual(Game.Breach.RestartProgress, last, "the bar ran backwards");
                last = Game.Breach.RestartProgress;
                if (shown < 0f && Opacity(Bar) > 0.9f)
                {
                    shown = Time.realtimeSinceStartup - started;
                    StringAssert.Contains("RESTART", Words(Bar + "/Text"));
                    float fill = GameObject.Find(Bar + "/fill").transform.localScale.x;
                    Assert.AreEqual(last, fill, 0.1f, "the bar does not show how long is left");
                }
            }

            float took = Time.realtimeSinceStartup - started;
            Input.Release(KeyCode.R);
            Assert.AreEqual(GameState.Idle, Run.State, "holding R did nothing");
            Assert.That(took, Is.InRange(0.9f, 1.3f));
            Assert.That(shown, Is.InRange(0.1f, 0.5f), "no bar to show what is about to happen");
            Assert.AreEqual(0L, Run.TotalScore);
            yield return Seconds(0.3f);
            Assert.AreEqual(0f, Game.Breach.RestartProgress);
            Assert.Less(Opacity(Bar), 0.05f);
            Assert.AreEqual(GameState.Idle, Run.State, "the same hold went on to do something else");
        }

        [UnityTest]
        public IEnumerator LettingGoCancelsTheRestart()
        {
            yield return Breach(KeyCode.Q);
            yield return UntilSettled();
            for (int i = 0; i < 2; i++)
            {
                Input.Press(KeyCode.R);
                Input.Hold(KeyCode.R);
                yield return Seconds(0.7f);
                Assert.Greater(Game.Breach.RestartProgress, 0.5f);
                Assert.Greater(Opacity(Bar), 0.9f);
                Input.Release(KeyCode.R);
                yield return null;
                yield return null;
                Assert.AreEqual(0f, Game.Breach.RestartProgress, "the hold was not forgotten");
                Assert.Less(Opacity(Bar), 0.05f);
            }

            yield return Seconds(0.5f);
            Assert.AreEqual(GameState.Playing, Run.State, "two short holds added up");
        }

        [UnityTest]
        public IEnumerator NothingRestartsWhileADoorOpensOrTimeIsSlow()
        {
            yield return Tap(KeyCode.Q);
            Rooms.CombatEnabled = false;
            Assert.IsTrue(Game.Breach.IsTransitioning, "a door is opening");
            Input.Press(KeyCode.R);
            Input.Hold(KeyCode.R);
            float limit = Time.realtimeSinceStartup + 5f;
            while (Game.Breach.IsTransitioning && Time.realtimeSinceStartup < limit)
            {
                yield return null;
                Assert.AreEqual(0f, Game.Breach.RestartProgress, "the hold counted during the breach");
                Assert.AreEqual(GameState.Playing, Run.State);
            }

            Assert.AreEqual(1f, Time.timeScale, 0.001f, "time is still slow");
            yield return Seconds(1.3f);
            Assert.AreEqual(GameState.Playing, Run.State, "a hold from the breach counted after it");
            Input.Release(KeyCode.R);

            // The other way round: the next door is kicked in the middle of a hold.
            yield return ClearRoom();
            Doorway door = Rooms.ArmedDoor;
            Player.Teleport(door.transform.position - door.transform.forward * 3f + Vector3.up * 0.05f);
            yield return Seconds(0.1f);
            Input.Press(KeyCode.R);
            Input.Hold(KeyCode.R);
            yield return Seconds(0.6f);
            Assert.Greater(Game.Breach.RestartProgress, 0.4f);
            yield return Tap(KeyCode.Q);
            Assert.AreEqual(0f, Game.Breach.RestartProgress, "the breach did not cancel the hold");
            yield return Seconds(0.9f);
            Assert.AreEqual(GameState.Playing, Run.State);
            Input.Release(KeyCode.R);
            yield return HoldToRestart();
        }
    }

    // The view as it is drawn: scripts go on moving it until the end of LateUpdate.
    [DefaultExecutionOrder(30000)]
    public sealed class ViewWitness : MonoBehaviour
    {
        public float Eye { get; private set; }
        public float Roll { get; private set; }

        private void LateUpdate()
        {
            Transform view = Camera.main.transform;
            Eye = view.localPosition.y;
            Roll = Mathf.DeltaAngle(0f, view.localEulerAngles.z);
        }
    }

    public sealed class BoothKnockoutTests : VisitorTestBase
    {
        private const string Headline = "HUD/EndScreen/Over";

        [UnityTest]
        public IEnumerator AKnockoutHasItsOwnMoment()
        {
            int booms = 0;
            System.Action<AudioCue> listen = cue => booms += cue.ToString() == "Knockout" ? 1 : 0;
            Sfx.Requested += listen;
            var view = new GameObject("Witness").AddComponent<ViewWitness>();
            yield return Breach(KeyCode.Q);
            yield return UntilSettled();
            float standing = view.Eye;
            Assert.Greater(standing, 1f);
            float left = Run.TimeRemaining;

            Health.TakeDamage(500f, Vector3.zero);
            Assert.AreEqual(GameState.EndScreen, Run.State);
            Assert.IsTrue(Run.KnockedOut);
            Assert.AreEqual(left, Run.SecondsLeft, 0.01f);
            Assert.AreEqual(0f, Time.timeScale, "the last blow does not land");
            yield return null;
            yield return null;
            Assert.AreEqual("KNOCKED OUT", Words("HUD/Knockout/Title"));
            Assert.Greater(Opacity("HUD/Knockout/Title"), 0.9f);
            StringAssert.Contains(Mathf.CeilToInt(left) + " SECONDS LEFT", Words("HUD/Knockout/Left"));
            Assert.Less(Opacity(Headline), 0.05f, "the report covers the moment");
            Assert.AreEqual(string.Empty, Hud.VerdictText);
            Assert.AreEqual("KNOCKED OUT", Object.FindObjectOfType<BoothBroadcastState>().Headline, "the crowd is told something else");

            yield return Seconds(0.8f);
            Assert.AreEqual(1f, Time.timeScale, "time never came back");
            Assert.Less(view.Eye, standing * 0.6f, "the player is still on their feet");
            Assert.Greater(Mathf.Abs(view.Roll), 25f);

            yield return UntilReplay();
            Assert.Less(Opacity("HUD/Knockout/Title"), 0.05f);
            Assert.Greater(Opacity(Headline), 0.9f);
            Assert.IsNotEmpty(Hud.VerdictText);
            Assert.AreEqual(1, booms);

            yield return Tap(KeyCode.R);
            yield return null;
            Sfx.Requested -= listen;
            Assert.AreEqual(standing, view.Eye, 0.06f, "the next run starts on the floor");
            Assert.AreEqual(0f, view.Roll, 2f);
        }

        [UnityTest]
        public IEnumerator TheReportSaysHowTheRunEnded()
        {
            Crowd.ApplyDisplays(2);
            yield return Breach(KeyCode.Q);
            Health.TakeDamage(500f, Vector3.zero);
            yield return UntilReplay();
            StringAssert.Contains("KNOCKED OUT", Words(Headline));
            StringAssert.Contains("RAID REPORT", Words(Headline));
            StringAssert.DoesNotContain("CALLS TIME", Words(Headline));
            Assert.AreEqual("KNOCKED OUT", Crowd.StatusText, "the crowd is told the raid was completed");

            yield return Tap(KeyCode.Space);
            yield return UntilInside();
            Run.Tick(200f, false);
            yield return null;
            yield return null;
            Assert.IsFalse(Run.KnockedOut);
            StringAssert.Contains("THE HOUSE CALLS TIME", Words(Headline));
            StringAssert.Contains("RAID REPORT", Words(Headline));
            Assert.Greater(Opacity(Headline), 0.9f, "nothing to wait for when the clock runs out");
            Assert.Less(Opacity("HUD/Knockout/Title"), 0.05f);
            Assert.AreEqual("RAID COMPLETE", Object.FindObjectOfType<BoothBroadcastState>().Headline);
            yield return Seconds(0.2f);
            Assert.AreEqual("RAID COMPLETE", Crowd.StatusText);
        }

        // The HUD as the player sees it, drawn over the room by the player's own camera.
        private Color[] WithHud()
        {
            var canvas = GameObject.Find("HUD").GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Player.ViewCamera;
            canvas.planeDistance = 0.021f;
            Canvas.ForceUpdateCanvases();
            Color[] picture = Photograph(Player.ViewCamera);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            return picture;
        }

        // How much redder one picture is than another, over the middle third or over the corners.
        private static float Redder(Color[] before, Color[] after, bool middle)
        {
            const int width = 480;
            const int height = 270;
            float sum = 0f;
            int count = 0;
            for (int i = 0; i < before.Length; i++)
            {
                float x = Mathf.Abs(i % width / (float)width - 0.5f) * 2f;
                float y = Mathf.Abs(i / width / (float)height - 0.5f) * 2f;
                if (middle ? x < 0.33f && y < 0.33f : x > 0.9f && y > 0.9f)
                {
                    sum += after[i].r - before[i].r - (after[i].g - before[i].g);
                    count++;
                }
            }

            return sum / count;
        }

        private static float Luminance(Color color)
        {
            Color linear = color.linear;
            return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
        }

        private static float Contrast(Color a, Color b)
        {
            float high = Mathf.Max(Luminance(a), Luminance(b));
            float low = Mathf.Min(Luminance(a), Luminance(b));
            return (high + 0.05f) / (low + 0.05f);
        }

        [UnityTest]
        public IEnumerator HitMarkersStandOutWhenTheScreenIsRed()
        {
            yield return Breach(KeyCode.Q);
            yield return UntilSettled();
            Player.ViewCamera.GetComponent<CameraGrade>().enabled = false;
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5.5f));
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 12f, 1f));
            yield return Seconds(1.2f);
            Color[] healthy = WithHud();
            Health.TakeDamage(92f, Vector3.zero);
            yield return null;
            yield return null;
            Color[] hurt = WithHud();
            Assert.Greater(Redder(healthy, hurt, false), 0.01f, "low health no longer shows");
            Assert.Less(Redder(healthy, hurt, true), 0.004f, "the red lies over the fight");

            var marker = GameObject.Find("HUD/Playing/HitMarker").GetComponent<TMP_Text>();
            Color tint = GameObject.Find("HUD/Damage").GetComponent<Image>().color;
            Actor enemy = Rooms.CurrentRoom.Active(0).Actor;
            var raise = (System.Action<Actor, bool, bool>)typeof(Breach.Player.PlayerWeapon)
                .GetField("OnTargetHit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(Weapon);
            foreach (bool head in new[] { false, true })
            {
                foreach (bool lethal in new[] { false, true })
                {
                    raise(enemy, head, lethal);
                    yield return null;
                    Assert.Greater(marker.alpha, 0.9f);
                    Assert.Greater(Contrast(marker.color, tint), 3f,
                        (lethal ? "a kill" : head ? "a head shot" : "a hit") + " is red on red");
                }
            }

            Assert.Greater(marker.fontSharedMaterial.GetFloat(ShaderUtilities.ID_OutlineWidth), 0.05f,
                "nothing separates the marker from a bright wall");
        }
    }

    public sealed class BoothDoorTests : VisitorTestBase
    {
        // A door can open for the player's body and still be drawn shut: then it fills the whole
        // screen of whoever walks through it.
        [UnityTest]
        public IEnumerator EveryDoorIsSeenToOpen()
        {
            Player.ViewCamera.GetComponent<CameraGrade>().enabled = false;
            foreach (RoomTemplate room in Rooms.Rooms)
            {
                room.SetShown(true);
            }

            var drawnShut = new List<string>();
            foreach (Doorway door in Rooms.Doorways)
            {
                Player.Teleport(door.transform.position - door.transform.forward * 2.5f + Vector3.up * 0.05f);
                Player.LookAtPoint(door.transform.position + Vector3.up * 1.5f);
                yield return null;
                yield return null;
                Color[] shut = Photograph(Player.ViewCamera);
                door.LeftLeaf.localRotation *= Quaternion.Euler(0f, -100f, 0f);
                door.RightLeaf.localRotation *= Quaternion.Euler(0f, 100f, 0f);
                Color[] open = Photograph(Player.ViewCamera);
                float changed = Changed(shut, open);
                Debug.Log("[door] " + door.name + " " + changed.ToString("0.00"));
                if (changed < 0.1f)
                {
                    drawnShut.Add(door.name);
                }

                door.SnapClosed();
            }

            Assert.IsEmpty(drawnShut, "open, but still drawn shut: " + string.Join(", ", drawnShut));
        }

        private static int Chips()
        {
            return VFXPool.Instance.GetComponentsInChildren<MeshRenderer>().Count(r => r.name == "Chip");
        }

        [UnityTest]
        public IEnumerator AKickedDoorLandsAHit()
        {
            int thumps = 0;
            System.Action<AudioCue> listen = cue => thumps += cue.ToString() == "DoorKick" ? 1 : 0;
            Sfx.Requested += listen;
            foreach (KeyCode key in new[] { KeyCode.Q, KeyCode.E })
            {
                thumps = 0;
                Doorway door = Rooms.ArmedDoor;
                int objects = Object.FindObjectsOfType<Transform>(true).Length;
                Input.Press(key);
                yield return null;
                float pressed = Time.realtimeSinceStartup;
                float froze = -1f;
                int chips = 0;
                bool early = false;
                while (Rooms.RoomsEntered == 0 && Time.realtimeSinceStartup < pressed + 3f)
                {
                    if (froze < 0f && Time.timeScale == 0f)
                    {
                        froze = Time.realtimeSinceStartup - pressed;
                    }

                    early |= froze < 0f && !door.IsClosed;
                    chips = Mathf.Max(chips, Chips());
                    yield return null;
                }

                Rooms.CombatEnabled = false;
                Assert.AreEqual(1, Rooms.RoomsEntered);
                if (key == KeyCode.Q)
                {
                    Assert.That(froze, Is.InRange(0.03f, 0.25f), "no freeze as the boot lands");
                    Assert.IsFalse(early, "the door gave way before the boot reached it");
                    Assert.AreEqual(1, thumps, "no thump");
                    Assert.GreaterOrEqual(chips, 20, "nothing breaks");
                }
                else
                {
                    Assert.Less(froze, 0f, "an eased door has nothing to freeze on");
                    Assert.AreEqual(0, thumps);
                    Assert.AreEqual(0, chips);
                }

                Assert.AreEqual(objects, Object.FindObjectsOfType<Transform>(true).Length, "the splinters are not pooled");
                yield return BackToTitle();
            }

            Sfx.Requested -= listen;
        }

        // The most of the picture that what flies off a kicked door ever takes up.
        private IEnumerator WatchSplinters()
        {
            _splinters = 0f;
            yield return Tap(KeyCode.Q);
            float end = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < end)
            {
                MeshRenderer[] chips = VFXPool.Instance.GetComponentsInChildren<MeshRenderer>();
                if (chips.Length > 0)
                {
                    Color[] with = Photograph(Player.ViewCamera);
                    foreach (MeshRenderer chip in chips)
                    {
                        chip.enabled = false;
                    }

                    _splinters = Mathf.Max(_splinters, Changed(with, Photograph(Player.ViewCamera)));
                    foreach (MeshRenderer chip in chips)
                    {
                        chip.enabled = true;
                    }
                }

                yield return null;
            }

            Rooms.CombatEnabled = false;
        }

        private float _splinters;

        // Every run starts four metres back, and has to see the door break from there. Right up
        // against a door, the same splinters must not hide the room.
        [UnityTest]
        public IEnumerator SplintersAreSeenButNeverInTheWay()
        {
            Player.ViewCamera.GetComponent<CameraGrade>().enabled = false;
            yield return WatchSplinters();
            float far = _splinters;
            yield return ClearRoom();
            yield return UntilSettled();
            Doorway door = Rooms.ArmedDoor;
            Player.Teleport(door.transform.position - door.transform.forward * 1.3f + Vector3.up * 0.05f);
            Player.LookAtPoint(door.transform.position + door.transform.forward * 6f + Vector3.up * 1.6f);
            yield return Seconds(0.2f);
            yield return WatchSplinters();
            Debug.Log("[chips] first door " + far.ToString("0.0000") + ", arm's length " + _splinters.ToString("0.0000"));
            Assert.Greater(far, 0.003f, "hardly anybody would see it break");
            Assert.Less(_splinters, 0.1f, "the splinters hide the room");
        }

        // The share of the picture taken up by the leaves. Their shadows stay, so only they differ.
        private float Covered(Doorway door)
        {
            Renderer[] leaves = door.LeftLeaf.GetComponentsInChildren<Renderer>()
                .Concat(door.RightLeaf.GetComponentsInChildren<Renderer>()).ToArray();
            ShadowCastingMode[] modes = leaves.Select(r => r.shadowCastingMode).ToArray();
            Color[] with = Photograph(Player.ViewCamera);
            foreach (Renderer leaf in leaves)
            {
                leaf.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }

            Color[] without = Photograph(Player.ViewCamera);
            for (int i = 0; i < leaves.Length; i++)
            {
                leaves[i].shadowCastingMode = modes[i];
            }

            return Changed(with, without);
        }

        // Nose against the door, which is where people stand when they want to kick it in.
        [UnityTest]
        public IEnumerator ADoorOpenedAtArmsLengthClearsTheView()
        {
            Player.ViewCamera.GetComponent<CameraGrade>().enabled = false;
            var log = new System.Text.StringBuilder();
            foreach (KeyCode key in new[] { KeyCode.Q, KeyCode.E })
            {
                foreach (bool walking in new[] { false, true })
                {
                    yield return Breach(KeyCode.Q);
                    yield return ClearRoom();
                    yield return UntilSettled();
                    Doorway door = Rooms.ArmedDoor;
                    Player.Teleport(door.transform.position - door.transform.forward * 1.3f + Vector3.up * 0.05f);
                    Player.LookAtPoint(door.transform.position + door.transform.forward * 6f + Vector3.up * 1.6f);
                    Input.Hold(KeyCode.W);
                    yield return Seconds(0.5f);
                    if (!walking)
                    {
                        Input.ReleaseAll();
                    }

                    // The rest is the player's own gun.
                    Assert.Greater(Covered(door), 0.7f, "not up against the door");
                    yield return Tap(key);
                    Rooms.CombatEnabled = false;
                    float pressed = Time.realtimeSinceStartup;
                    float blocked = 0f;
                    log.Append(key).Append(walking ? " walking:" : " standing:");
                    while (Time.realtimeSinceStartup < pressed + 2.4f)
                    {
                        float share = Covered(door);
                        float at = Time.realtimeSinceStartup - pressed;
                        log.Append(' ').Append(at.ToString("0.00")).Append('=').Append(share.ToString("0.00"));
                        if (share > 0.4f)
                        {
                            blocked = at;
                        }

                        yield return Seconds(0.06f);
                    }

                    log.Append('\n');
                    Input.ReleaseAll();
                    Assert.Less(blocked, key == KeyCode.Q ? 0.5f : 0.75f,
                        "the door filled the view for " + blocked.ToString("0.00") + " s\n" + log);
                    yield return BackToTitle();
                }
            }

            Debug.Log("[view]\n" + log);
        }

        [UnityTest]
        public IEnumerator AnOpeningDoorIsNotAClearedRoom()
        {
            Crowd.ApplyDisplays(2);
            var ui = Object.FindObjectOfType<UIManager>();
            for (int room = 0; room < 2; room++)
            {
                if (room == 1)
                {
                    yield return ClearRoom();
                    Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5f));
                    yield return Seconds(0.3f);
                    Assert.AreEqual("ROOM CLEAR - FIND THE NEXT DOOR", ui.PromptText);
                    StringAssert.Contains("NEXT DOOR", Crowd.ObjectiveText);
                    Doorway door = Rooms.ArmedDoor;
                    Player.Teleport(door.transform.position - door.transform.forward * 3f + Vector3.up * 0.05f);
                    yield return Seconds(0.1f);
                    StringAssert.Contains("[Q]  FAST ENTRY", ui.PromptText);
                }

                yield return Tap(KeyCode.Q);
                Rooms.CombatEnabled = false;
                Input.Hold(KeyCode.W);
                var seen = new HashSet<string>();
                float end = Time.realtimeSinceStartup + 1.2f;
                while (Time.realtimeSinceStartup < end)
                {
                    seen.Add(ui.PromptText);
                    yield return null;
                    // The crowd's screen is redrawn a few times a second.
                    if (Time.realtimeSinceStartup > end - 0.9f)
                    {
                        seen.Add(Crowd.ObjectiveText);
                    }
                }

                Input.ReleaseAll();
                Assert.AreEqual(room + 1, Rooms.RoomsEntered);
                string all = "door " + (room + 1) + ": " + string.Join(" | ", seen);
                StringAssert.DoesNotContain("ROOM CLEAR", all);
                StringAssert.DoesNotContain("NEXT DOOR", all);
                StringAssert.DoesNotContain("FAST ENTRY", all, "the choice has been made");
            }
        }
    }

    public sealed class BoothFirstRoomTests : VisitorTestBase
    {
        private readonly List<float> _woke = new List<float>();
        private readonly List<EnemyKind> _order = new List<EnemyKind>();

        private static bool IsUp(EnemyAI enemy)
        {
            return enemy.Actor.IsAlive && enemy.Current != EnemyAI.State.Reacting && enemy.Current != EnemyAI.State.Dormant;
        }

        private int Fighting()
        {
            int up = 0;
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                up += IsUp(Rooms.CurrentRoom.Active(i)) ? 1 : 0;
            }

            return up;
        }

        // When each hostile starts to act, in game seconds after the door has opened.
        private IEnumerator Watch()
        {
            RoomTemplate room = Rooms.CurrentRoom;
            var awake = new bool[room.ActiveCount];
            _woke.Clear();
            _order.Clear();
            float opened = Time.time;
            float limit = Time.realtimeSinceStartup + 14f;
            while (_woke.Count < awake.Length && Time.realtimeSinceStartup < limit)
            {
                if (!Game.Breach.IsTransitioning)
                {
                    // Nothing below depends on real time, so a long wait need not take long.
                    Time.timeScale = 4f;
                }

                for (int i = 0; i < awake.Length; i++)
                {
                    if (!awake[i] && IsUp(room.Active(i)))
                    {
                        awake[i] = true;
                        _woke.Add(Time.time - opened);
                        _order.Add(room.Active(i).Kind);
                    }
                }

                yield return null;
            }

            Time.timeScale = 1f;
            Debug.Log("[wake] " + room.DisplayName + " " +
                      string.Join(" ", _woke.Select((t, i) => _order[i] + " " + t.ToString("0.00"))));
            Assert.AreEqual(awake.Length, _woke.Count, "somebody never woke up");
        }

        // In game seconds, and well inside the time the next one would have taken on their own.
        private IEnumerator UntilFighting(int count, float within, string otherwise)
        {
            float started = Time.time;
            while (Fighting() < count && Time.time - started < within)
            {
                yield return null;
            }

            Assert.AreEqual(count, Fighting(), otherwise);
        }

        [UnityTest]
        public IEnumerator TheFirstKickedRoomWakesUpOneAtATime()
        {
            yield return Breach(KeyCode.Q, false);
            Health.Invulnerable = true;
            Assert.AreEqual(5, Rooms.CurrentRoom.ActiveCount, "Q still means a full room");
            Assert.AreEqual(2f, Run.EntryMultiplier, "and still pays double");
            yield return Watch();
            Assert.That(_woke[0], Is.InRange(0.9f, 1.6f), "no time to look around, or nothing to do");
            for (int i = 1; i < _woke.Count; i++)
            {
                Assert.That(_woke[i] - _woke[i - 1], Is.InRange(3f, 5f), "number " + (i + 1) + " did not wait its turn");
            }

            Assert.AreEqual(EnemyKind.Bruiser, _order[4], "the one that hits hardest is for whoever has found the trigger");

            // Only the first: whoever clears it gets the real thing.
            Rooms.CombatEnabled = false;
            yield return ClearRoom();
            yield return UntilSettled();
            Rooms.CombatEnabled = true;
            Doorway door = Rooms.ArmedDoor;
            Player.Teleport(door.transform.position - door.transform.forward * 3f + Vector3.up * 0.05f);
            yield return Seconds(0.1f);
            yield return Breach(KeyCode.Q, false);
            Health.Invulnerable = true;
            yield return Watch();
            Assert.Less(_woke[_woke.Count - 1], 1.1f, "the second room has gone soft too");
        }

        // Somebody quick is never left waiting for the next one.
        [UnityTest]
        public IEnumerator WhoeverFallsBringsInTheNext()
        {
            yield return Breach(KeyCode.Q, false);
            Health.Invulnerable = true;
            RoomTemplate room = Rooms.CurrentRoom;
            yield return UntilFighting(1, 2f, "nobody started");
            Slay(room.Active(0).Actor);
            Assert.AreEqual(0, Fighting());
            yield return UntilFighting(1, 0.9f, "nobody took their place");

            // The one who was just called in is shot before they get there: the one after them comes.
            Slay(room.Active(1).Actor);
            Slay(room.Active(2).Actor);
            yield return UntilFighting(1, 0.9f, "the line stopped at somebody who had fallen");

            Slay(room.Active(4).Actor);
            yield return UntilFighting(1, 0.9f, "the last one never came");
            Assert.IsTrue(IsUp(room.Active(3)), "the bruiser was not the last");
        }

        // Body shots never interrupt a bruiser, so it has to be told that the fight has found it.
        [UnityTest]
        public IEnumerator ABruiserThatIsShotStopsWaiting()
        {
            yield return Breach(KeyCode.Q, false);
            Health.Invulnerable = true;
            RoomTemplate room = Rooms.CurrentRoom;
            EnemyAI bruiser = Enumerable.Range(0, room.ActiveCount).Select(room.Active).Single(e => e.Kind == EnemyKind.Bruiser);
            float started = Time.time;
            while (!IsUp(bruiser) && Time.time - started < 2f)
            {
                // Faster than it takes to react: being hit again must not start the wait again.
                bruiser.Actor.ApplyDamage(new DamageInfo(1f, bruiser.transform.position + Vector3.up, Vector3.forward,
                    DamageSource.Bullet, false));
                yield return Seconds(0.1f);
            }

            Assert.IsTrue(IsUp(bruiser), "it stood there and took it");
            Assert.Less(Time.time - started, 0.9f);
        }

        [UnityTest]
        public IEnumerator AnEasedFirstDoorPlaysAsBefore()
        {
            yield return Breach(KeyCode.E, false);
            Health.Invulnerable = true;
            Assert.AreEqual(3, Rooms.CurrentRoom.ActiveCount);
            Assert.AreEqual(1f, Run.EntryMultiplier);
            yield return Watch();
            Assert.That(_woke[0], Is.InRange(0.6f, 1.4f));
            Assert.Less(_woke[2], 1.5f);
        }
    }
}
