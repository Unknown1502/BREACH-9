using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Breach.Booth;
using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    public abstract class FeelTestBase : VisitorTestBase
    {
        private readonly List<GameFeelSettings> _made = new List<GameFeelSettings>();

        protected GameFeel Feel { get { return UnityEngine.Object.FindObjectOfType<GameFeel>(); } }

        protected GameFeelSettings Tuned(Action<GameFeelSettings> change)
        {
            var settings = ScriptableObject.CreateInstance<GameFeelSettings>();
            change(settings);
            _made.Add(settings);
            Feel.Use(settings);
            return settings;
        }

        [TearDown]
        public void DropSettings()
        {
            foreach (GameFeelSettings settings in _made)
            {
                UnityEngine.Object.Destroy(settings);
            }

            _made.Clear();
        }

        // Inside a quiet first room, looking over everybody's head.
        protected IEnumerator Ready()
        {
            yield return Breach(KeyCode.Q);
            yield return UntilSettled();
            LookAway();
            yield return Seconds(0.3f);
        }

        protected void LookAway()
        {
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5.5f));
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 6f, 4f));
        }

        protected static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.IsTrue(done(), what);
        }
    }

    public sealed class FeelGunTests : FeelTestBase
    {
        private static float Signed(float degrees)
        {
            return Mathf.DeltaAngle(0f, degrees);
        }

        [UnityTest]
        public IEnumerator AShotThatReachesNobodyTicks_AHitDoesNot()
        {
            yield return Ready();
            var heard = new List<AudioCue>();
            int missed = 0;
            Action<AudioCue> listen = heard.Add;
            Action counted = () => missed++;
            Sfx.Requested += listen;
            Weapon.OnShotMissed += counted;
            try
            {
                Input.Click();
                yield return Seconds(0.3f);
                Assert.AreEqual(1, heard.Count(c => c == AudioCue.MissTick), "a shot into the ceiling");
                Assert.AreEqual(0, heard.Count(c => c == AudioCue.HitTick));
                Assert.AreEqual(1, missed);

                heard.Clear();
                Actor enemy = Rooms.CurrentRoom.Active(0).Actor;
                Stage(enemy, 3f);
                yield return Seconds(0.5f);
                Stage(enemy, 3f);
                Input.Click();
                yield return Seconds(0.3f);
                Assert.AreEqual(1, heard.Count(c => c == AudioCue.HitTick || c == AudioCue.Headshot), "the hit made no sound");
                Assert.AreEqual(0, heard.Count(c => c == AudioCue.MissTick), "a hit sounded like a miss");
                Assert.AreEqual(1, missed);
            }
            finally
            {
                Sfx.Requested -= listen;
                Weapon.OnShotMissed -= counted;
            }
        }

        private static float Loudest(float[] samples, int from, int to)
        {
            float loudest = 0f;
            for (int i = from; i < to; i++)
            {
                loudest = Mathf.Max(loudest, Mathf.Abs(samples[i]));
            }

            return loudest;
        }

        // How often the wave crosses zero while it can be heard: a stand-in for how high it sounds.
        private static float Pitch(float[] samples, int rate)
        {
            float loudest = Loudest(samples, 0, samples.Length);
            int crossings = 0;
            int heard = 0;
            for (int i = 1; i < samples.Length; i++)
            {
                if (Mathf.Abs(samples[i]) < loudest * 0.1f)
                {
                    continue;
                }

                heard++;
                crossings += samples[i - 1] * samples[i] < 0f ? 1 : 0;
            }

            return crossings * 0.5f * rate / Mathf.Max(1, heard);
        }

        // By the numbers only: whether it is pleasant is for an ear to say.
        [Test]
        public void TheMissTickIsLowerAndQuieterThanAHit_AndComesAfterTheShot()
        {
            const int rate = 22050;
            float[] miss = ProceduralAudioSynth.CreateSamples(AudioCue.MissTick, rate);
            float[] hit = ProceduralAudioSynth.CreateSamples(AudioCue.HitTick, rate);
            Assert.Less(Loudest(miss, 0, miss.Length), Loudest(hit, 0, hit.Length));
            Assert.Less(Pitch(miss, rate), Pitch(hit, rate) * 0.6f, "a miss is pitched like a hit");
            int crack = (int)(0.04f * rate);
            Assert.Less(Loudest(miss, 0, crack), 0.02f, "the gunshot covers it");
            Assert.Greater(Loudest(miss, crack, miss.Length), 0.2f, "nothing to hear");
        }

        [UnityTest]
        public IEnumerator RecoilGoesSidewaysAndComesAllTheWayBack()
        {
            yield return Ready();
            Transform view = Player.ViewCamera.transform;
            float body = Player.transform.eulerAngles.y;
            float pitch = Signed(view.localEulerAngles.x);
            float left = 0f;
            float right = 0f;
            for (int shot = 0; shot < 6; shot++)
            {
                Input.Click();
                float end = Time.realtimeSinceStartup + 0.3f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    float side = Signed(view.localEulerAngles.y);
                    left = Mathf.Min(left, side);
                    right = Mathf.Max(right, side);
                }
            }

            Debug.Log("[feel] recoil side " + left.ToString("F2") + " to " + right.ToString("F2"));
            Assert.Less(left, -0.15f, "never to the left");
            Assert.Greater(right, 0.15f, "never to the right");
            Assert.Greater(left, -1.5f, "too much to aim through");
            Assert.Less(right, 1.5f, "too much to aim through");

            yield return Seconds(1f);
            Assert.AreEqual(0f, Signed(view.localEulerAngles.y), 0.001f, "the view stayed to one side");
            Assert.AreEqual(pitch, Signed(view.localEulerAngles.x), 0.001f, "the view stayed up");
            Assert.AreEqual(body, Player.transform.eulerAngles.y, 0.001f, "recoil turned the player");
        }

        private IEnumerator Reload()
        {
            Input.Click();
            yield return Seconds(0.35f);
            Assert.AreEqual(Weapon.MagazineSize - 1, Weapon.Ammo);
            Input.Press(KeyCode.T);
            yield return Until(() => Weapon.IsReloading, 1f, "no reload");
        }

        [UnityTest]
        public IEnumerator AClickLateInAReloadFiresOnceWhenItEnds()
        {
            yield return Ready();
            yield return Reload();
            yield return Until(() => Weapon.ReloadRemaining < 0.35f, 2f, "the reload never got on");
            Assert.IsTrue(Weapon.IsReloading);
            int shots = 0;
            Action counted = () => shots++;
            Weapon.OnPulseFired += counted;
            Input.Click();
            yield return null;
            yield return null;
            Assert.AreEqual(0, shots, "fired with an open cylinder");
            yield return Seconds(1f);
            Weapon.OnPulseFired -= counted;
            Assert.AreEqual(1, shots);
            Assert.AreEqual(Weapon.MagazineSize - 1, Weapon.Ammo);
        }

        // A shot a whole second after it was asked for goes wherever the player is looking by then.
        [UnityTest]
        public IEnumerator AClickAtTheStartOfAReloadIsForgotten()
        {
            yield return Ready();
            yield return Reload();
            Input.Click();
            yield return Seconds(1.5f);
            Assert.IsFalse(Weapon.IsReloading);
            Assert.AreEqual(Weapon.MagazineSize, Weapon.Ammo);
        }

        [UnityTest]
        public IEnumerator AClickIsNotCarriedIntoTheNextRun()
        {
            yield return Ready();
            yield return Reload();
            yield return Until(() => Weapon.ReloadRemaining < 0.35f, 2f, "the reload never got on");
            Input.Click();
            yield return null;
            yield return null;
            Weapon.ResetWeapon();
            yield return Seconds(0.6f);
            Assert.AreEqual(Weapon.MagazineSize, Weapon.Ammo);
        }

        // R with a click waiting still only reloads, and holding it still restarts.
        [UnityTest]
        public IEnumerator AWaitingClickLeavesTheReloadKeysAlone()
        {
            yield return Ready();
            Input.Click();
            yield return Seconds(0.35f);
            Input.Press(KeyCode.R);
            yield return Until(() => Weapon.IsReloading && Weapon.ReloadRemaining < 0.35f, 2f, "R did not reload");
            Input.Click();
            yield return Seconds(0.8f);
            Assert.AreEqual(GameState.Playing, Run.State);
            Assert.AreEqual(Weapon.MagazineSize - 1, Weapon.Ammo);
            Input.Click();
            yield return HoldToRestart();
        }

        [UnityTest]
        public IEnumerator AKickAskedForALittleEarlyStillComes()
        {
            yield return Ready();
            yield return Reload();
            int kicks = 0;
            Action counted = () => kicks++;
            Melee.OnKick += counted;
            Input.Press(KeyCode.F);
            yield return Seconds(0.48f);
            Assert.AreEqual(1, kicks);
            Input.Press(KeyCode.F);
            yield return Seconds(0.5f);
            Assert.AreEqual(2, kicks, "the second kick was lost");

            // But not one asked for long before the leg is back.
            yield return Seconds(0.7f);
            Input.Press(KeyCode.F);
            yield return Seconds(0.1f);
            Input.Press(KeyCode.F);
            yield return Seconds(1f);
            Melee.OnKick -= counted;
            Assert.AreEqual(3, kicks);
        }

        [UnityTest]
        public IEnumerator TheTuningAssetIsInCharge()
        {
            Assert.IsNotNull(Feel, "nothing hands out the settings");
            Assert.IsNotNull(Feel.Settings, "the scene has no tuning asset");
            Tuned(s =>
            {
                s.comboWindowSeconds = 2f;
                s.recoilSideDegrees = 0f;
                s.reloadFireBufferSeconds = 0f;
                s.fireBufferSeconds = 0f;
                s.kickBufferSeconds = 0f;
                s.jumpBufferSeconds = 0f;
                s.restartHoldSeconds = 2.5f;
            });
            yield return Ready();
            Assert.AreEqual(2f, Run.ComboWindowSeconds);
            Transform view = Player.ViewCamera.transform;
            float side = 0f;
            Input.Click();
            float end = Time.realtimeSinceStartup + 0.35f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                side = Mathf.Max(side, Mathf.Abs(Signed(view.localEulerAngles.y)));
            }

            Assert.AreEqual(0f, side, 0.001f, "sideways recoil is switched off");
            Assert.AreEqual(Weapon.MagazineSize - 1, Weapon.Ammo, "without a buffer the gun does not fire at all");
            float floor = Player.transform.position.y;
            Input.Press(KeyCode.Space);
            yield return Seconds(0.2f);
            Assert.Greater(Player.transform.position.y, floor + 0.2f, "without a buffer there is no jump at all");
            int kicks = 0;
            Action counted = () => kicks++;
            Melee.OnKick += counted;
            Input.Press(KeyCode.F);
            yield return Seconds(0.2f);
            Melee.OnKick -= counted;
            Assert.AreEqual(1, kicks, "without a buffer there is no kick at all");
            Input.Press(KeyCode.T);
            yield return Until(() => Weapon.IsReloading && Weapon.ReloadRemaining < 0.3f, 2f, "no reload");
            Input.Click();
            yield return Seconds(0.8f);
            Assert.AreEqual(Weapon.MagazineSize, Weapon.Ammo, "buffering is switched off");

            Input.Press(KeyCode.R);
            Input.Hold(KeyCode.R);
            yield return Seconds(1.5f);
            Input.Release(KeyCode.R);
            Assert.AreEqual(GameState.Playing, Run.State, "the restart still takes one second");
        }

        [UnityTest]
        public IEnumerator WithoutTheAssetNothingIsLost()
        {
            Feel.Use(null);
            Assert.IsNull(Feel.Settings);
            yield return Ready();
            Assert.AreEqual(4f, Run.ComboWindowSeconds);
            yield return Reload();
            yield return Until(() => Weapon.ReloadRemaining < 0.35f, 2f, "the reload never got on");
            Input.Click();
            yield return Seconds(0.8f);
            Assert.AreEqual(Weapon.MagazineSize - 1, Weapon.Ammo);
        }

#if UNITY_EDITOR
        // What the Inspector does when somebody drags a slider with the game running.
        [UnityTest]
        public IEnumerator AChangeInTheInspectorIsFeltAtOnce()
        {
            GameFeelSettings settings = Tuned(s => { });
            yield return Ready();
            Assert.AreEqual(4f, Run.ComboWindowSeconds);
            var inspector = new UnityEditor.SerializedObject(settings);
            inspector.FindProperty("comboWindowSeconds").floatValue = 6f;
            inspector.ApplyModifiedProperties();
            yield return null;
            Assert.AreEqual(6f, Run.ComboWindowSeconds);
        }
#endif

        // Whoever edits the file by hand must not be able to stop the game.
        [Test]
        public void ImpossibleValuesAreBroughtIntoRange()
        {
            var settings = ScriptableObject.CreateInstance<GameFeelSettings>();
            settings.comboWindowSeconds = -3f;
            settings.recoilDegrees = 400f;
            settings.comboPulseStrength = 1f;
            settings.killHitStopSeconds = float.NaN;
            settings.comboWarm = 9;
            settings.comboHot = 4;
            settings.comboBlazing = 2;
            settings.Clamp();
            Assert.AreEqual(0.5f, settings.comboWindowSeconds);
            Assert.AreEqual(7f, settings.recoilDegrees);
            Assert.AreEqual(0.4f, settings.comboPulseStrength);
            Assert.AreEqual(0f, settings.killHitStopSeconds);
            Assert.AreEqual(9, settings.comboHot, "the steps must climb");
            Assert.AreEqual(9, settings.comboBlazing);
            UnityEngine.Object.DestroyImmediate(settings);
        }
    }

    public sealed class FeelHudTests : FeelTestBase
    {
        private const string Edge = "HUD/ComboPulse";
        private const string Label = "HUD/Playing/Combo";

        // One real kill that brings the streak to this many.
        private IEnumerator Streak(int length)
        {
            while (Run.Chain < length - 1)
            {
                Run.RegisterKill(false, 0L);
            }

            Headshot(_next++);
            Assert.AreEqual(length, Run.Chain);
            yield return null;
        }

        private int _next;

        [SetUp]
        public void FirstSlot()
        {
            _next = 0;
        }

        private IEnumerator Inside()
        {
            yield return Ready();
            // Kills set off a full-screen flash and a freeze of their own; neither is about the streak.
            Run.HoldTimer();
        }

        // The coloured flash for time won or lost.
        private static float Flash()
        {
            return GameObject.Find("BREACH-9 Feedback Overlay").GetComponentInChildren<UnityEngine.UI.Image>().color.a;
        }

        // Gold over the green of a time bonus makes mud: a kill in a streak shows one or the other.
        [UnityTest]
        public IEnumerator AStreakTakesThePlaceOfTheGreenFlash()
        {
            yield return Inside();
            yield return Streak(1);
            Assert.Greater(Flash(), 0.05f, "an ordinary kill");
            yield return Seconds(0.5f);
            yield return Streak(3);
            Assert.Greater(Opacity(Edge), 0.03f);
            Assert.AreEqual(0f, Flash(), 0.001f, "both at once");
            StringAssert.Contains("+2.0", Words("HUD/Playing/TimeFeedback"), "the time won must still be told");
            yield return Seconds(0.5f);
            Tuned(s => s.comboEscalation = false);
            yield return Streak(6);
            Assert.Greater(Flash(), 0.05f, "without the streak effects the green flash is back");
        }

        // The middle of the picture, where the fight is, stays clean.
        [UnityTest]
        public IEnumerator ThePulseKeepsToTheEdge()
        {
            yield return null;
            Sprite sprite = GameObject.Find(Edge).GetComponent<UnityEngine.UI.Image>().sprite;
            Texture2D texture = sprite.texture;
            Assert.Greater(texture.GetPixelBilinear(0.5f, 0.995f).a, 0.8f);
            Assert.Greater(texture.GetPixelBilinear(0.005f, 0.5f).a, 0.8f);
            foreach (float at in new[] { 0.2f, 0.35f, 0.5f, 0.65f, 0.8f })
            {
                Assert.Less(texture.GetPixelBilinear(at, 0.5f).a, 0.01f, "across at " + at);
                Assert.Less(texture.GetPixelBilinear(0.5f, at).a, 0.01f, "up at " + at);
            }
        }

        private static float Size()
        {
            return GameObject.Find(Label).transform.localScale.x;
        }

        [UnityTest]
        public IEnumerator TheEdgePulsesHarderAsTheStreakGrows()
        {
            yield return Inside();
            yield return Streak(2);
            Assert.AreEqual(0f, Opacity(Edge), 0.001f, "two kills are not a streak yet");
            yield return Streak(3);
            float warm = Opacity(Edge);
            Assert.Greater(warm, 0.03f, "nothing at three");
            yield return Seconds(0.6f);
            Assert.AreEqual(0f, Opacity(Edge), 0.001f, "the edge stayed lit");
            yield return Streak(5);
            float hot = Opacity(Edge);
            yield return Seconds(0.6f);
            Debug.Log("[feel] pulse " + warm.ToString("F3") + " " + hot.ToString("F3"));
            Assert.Greater(hot, warm * 1.3f, "five looks like three");
        }

        [UnityTest]
        public IEnumerator ALongStreakNeverGoesPastTheCap()
        {
            yield return Inside();
            yield return Streak(8);
            float blazing = Opacity(Edge);
            Assert.That(blazing, Is.InRange(0.15f, Feel.Settings.comboPulseStrength + 0.001f));
            yield return Seconds(0.5f);
            float size = Size();
            yield return Streak(40);
            Assert.LessOrEqual(Opacity(Edge), Feel.Settings.comboPulseStrength + 0.001f);
            yield return Seconds(0.6f);
            Assert.LessOrEqual(Size(), 1f + Feel.Settings.comboTextGrowth + 0.001f);
            Assert.Greater(size, 1.1f);
        }

        // Being hurt is the more urgent news, and it is told at the same edge of the screen.
        [UnityTest]
        public IEnumerator DamageIsNeverHiddenByAStreak()
        {
            yield return Inside();
            yield return Streak(8);
            Assert.Greater(Opacity(Edge), 0.1f);
            Health.TakeDamage(20f, Player.transform.position + Vector3.forward);
            yield return null;
            yield return null;
            Assert.Greater(Opacity("HUD/Damage"), 0.25f);
            Assert.Less(Opacity(Edge), 0.03f, "gold over red");
            Assert.Less(GameObject.Find(Edge).transform.GetSiblingIndex(),
                GameObject.Find("HUD/Damage").transform.GetSiblingIndex(), "the pulse is drawn over the damage");
            Assert.IsFalse(GameObject.Find(Edge).GetComponent<UnityEngine.UI.Image>().raycastTarget);
        }

        [UnityTest]
        public IEnumerator TheTextEscalatesAndStaysClearOfItsNeighbours()
        {
            yield return Inside();
            yield return Streak(1);
            yield return Seconds(0.4f);
            var label = GameObject.Find(Label).GetComponent<TMP_Text>();
            Color calm = label.color;
            Assert.AreEqual(1f, Size(), 0.001f);
            var seen = new List<Color> { calm };
            float last = 1f;
            foreach (int length in new[] { 3, 5 })
            {
                yield return Streak(length);
                yield return Seconds(0.6f);
                Assert.Greater(Size(), last + 0.03f, "no larger at " + length);
                last = Size();
                Assert.IsFalse(seen.Any(c => c == label.color), "the same colour at " + length);
                seen.Add(label.color);
            }

            // At its largest it must still leave the bar below and the score above it alone.
            while (Run.Chain < 28)
            {
                Run.RegisterKill(false, 0L);
            }

            yield return Seconds(0.1f);
            Rect text = Drawn(label);
            Assert.IsFalse(text.Overlaps(Frame("HUD/Playing/ComboBar")), "over the combo bar");
            Assert.IsFalse(text.Overlaps(Drawn(GameObject.Find("HUD/Playing/Multiplier").GetComponent<TMP_Text>())), "over the entry multiplier");
        }

        [UnityTest]
        public IEnumerator ItCanBeSwitchedOff()
        {
            Tuned(s => s.comboEscalation = false);
            yield return Inside();
            yield return Streak(1);
            Color calm = GameObject.Find(Label).GetComponent<TMP_Text>().color;
            yield return Streak(12);
            Assert.AreEqual(0f, Opacity(Edge), 0.001f);
            Assert.AreEqual(1f, Size(), 0.001f);
            Assert.AreEqual(calm, GameObject.Find(Label).GetComponent<TMP_Text>().color);
            Assert.AreEqual("COMBO x12", Words(Label), "the combo itself must stay");
        }

        [UnityTest]
        public IEnumerator NothingOfAStreakOutlivesIt()
        {
            yield return Inside();
            yield return Streak(8);
            Game.Breach.ResetBreach();
            yield return null;
            yield return null;
            Assert.AreEqual(GameState.Idle, Run.State);
            Assert.AreEqual(0f, Opacity(Edge), 0.001f, "the title is lit");
            yield return Breach(KeyCode.Q);
            yield return null;
            Assert.AreEqual(1f, Size(), 0.001f, "the next run starts with large text");
        }

        // ---- The next contract ---------------------------------------------------------

        private CrowdContractManager Contracts
        {
            get { return UnityEngine.Object.FindObjectOfType<CrowdContractManager>(); }
        }

        private const string NextLine = "HUD/NextContract";
        private const string HintLine = "HUD/ContractHint";

        private IEnumerator Results()
        {
            Run.Tick(200f, false);
            yield return UntilReplay();
            yield return Seconds(0.2f);
        }

        [UnityTest]
        public IEnumerator TheResultsNameTheContractThatAReplayWillBring()
        {
            Contracts.Enabled = true;
            yield return Breach(KeyCode.Q);
            Assert.AreEqual(string.Empty, Words(NextLine), "over a fight");
            for (int run = 0; run < 4; run++)
            {
                yield return Results();
                ContractKind next = Contracts.Upcoming;
                Assert.AreNotEqual(ContractKind.None, next);
                StringAssert.Contains(Contracts.Title(next), Words(NextLine));
                StringAssert.Contains("TITLE", Words(NextLine), "it does not say where contracts are chosen");
                yield return Tap(KeyCode.R);
                yield return UntilInside();
                Assert.AreEqual(next, Contracts.Selected, "the results promised another contract");
                Assert.AreEqual(string.Empty, Words(NextLine));
            }
        }

        [UnityTest]
        public IEnumerator AReplayBrieflySaysHowToGetBackToTheChoice()
        {
            Contracts.Enabled = true;
            yield return Breach(KeyCode.Q);
            yield return Seconds(0.3f);
            Assert.AreEqual(string.Empty, Words(HintLine), "someone who came from the title has just seen the choice");
            yield return Results();
            yield return Tap(KeyCode.R);
            yield return Seconds(0.3f);
            StringAssert.Contains("HOLD [R]", Words(HintLine));
            yield return Seconds(Feel.Settings.contractHintSeconds + 0.3f);
            Assert.AreEqual(string.Empty, Words(HintLine), "it is not brief");
            yield return HoldToRestart();
            yield return Seconds(0.2f);
            Assert.IsTrue(GameObject.Find("HUD/ContractOffers") != null, "the way back does not lead to the choice");
        }

        [UnityTest]
        public IEnumerator AContractThatIsOffIsNeverPromised()
        {
            Contracts.Enabled = true;
            Contracts.Contracts[1].enabled = false;
            yield return Breach(KeyCode.Q);
            Assert.AreEqual(ContractKind.BountyHunt, Contracts.Selected);
            Assert.AreEqual(ContractKind.ProtectVip, Contracts.Upcoming);
            Assert.AreEqual(ContractKind.ProtectVip, Contracts.Upcoming, "asking must not use up a turn");
            Contracts.Enabled = false;
            Assert.AreEqual(ContractKind.None, Contracts.Upcoming);
            yield return Results();
            Assert.AreEqual(string.Empty, Words(NextLine));
            yield return Tap(KeyCode.R);
            yield return Seconds(0.3f);
            Assert.AreEqual(string.Empty, Words(HintLine));
        }

        private static Rect Frame(string path)
        {
            var corners = new Vector3[4];
            ((RectTransform)GameObject.Find(path).transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        // The letters, not the box they may use.
        private static Rect Drawn(TMP_Text label)
        {
            label.ForceMeshUpdate();
            Bounds bounds = label.textBounds;
            Vector3 low = label.transform.TransformPoint(bounds.min);
            Vector3 high = label.transform.TransformPoint(bounds.max);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        private static void Apart(string path, params string[] others)
        {
            TMP_Text label = GameObject.Find(path).GetComponent<TMP_Text>();
            Assert.Greater(label.text.Length, 0, path + " is empty");
            Assert.IsFalse(label.isTextTruncated, path + " does not fit its box");
            Rect mine = Drawn(label);
            foreach (string other in others)
            {
                GameObject part = GameObject.Find(other);
                Assert.IsNotNull(part, other + " is missing");
                var text = part.GetComponent<TMP_Text>();
                Rect theirs = text != null ? Drawn(text) : Frame(other);
                Assert.IsFalse(mine.Overlaps(theirs), path + " " + mine + " lies over " + other + " " + theirs);
            }
        }

        [UnityTest]
        public IEnumerator NeitherHintLiesOverAnythingElse()
        {
            Contracts.Enabled = true;
            yield return Breach(KeyCode.Q);
            // A full leaderboard, and a saved run, is the most crowded the results get.
            for (int i = 0; i < 10; i++)
            {
                yield return Results();
                Assert.IsTrue(Game.SaveCurrentRun("AA" + i));
                if (i < 9)
                {
                    Game.Breach.ResetBreach();
                    yield return null;
                    yield return Breach(KeyCode.Q);
                    Run.RegisterKill(true, 0L);
                }
            }

            GameObject.Find("HUD/EndScreen/SaveStatus").GetComponent<TMP_Text>().text = "SAVE FAILED — TRY AGAIN";
            yield return Seconds(1.2f);
            Apart(NextLine, "HUD/EndScreen/Board", "HUD/EndScreen/Replay", "HUD/EndScreen/AutoReset", "HUD/Challenge",
                "HUD/EndScreen/SaveStatus", "HUD/EndScreen/Ambushes", "HUD/EndScreen/BoardTitle");

            yield return Tap(KeyCode.R);
            yield return UntilInside();
            yield return Seconds(0.3f);
            Assert.Greater(Words("HUD/ContractStatus").Length, 0);
            Apart(HintLine, "HUD/ContractStatus", "HUD/ContractBack", "HUD/Playing/ComboBar", "HUD/Showtime",
                "HUD/Playing/Timer");
            GameObject inset = GameObject.Find("SpectatorInset/panel");
            if (inset != null)
            {
                Apart(HintLine, "SpectatorInset/panel");
            }
        }
    }
}
