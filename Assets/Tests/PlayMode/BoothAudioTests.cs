using System;
using System.Collections;
using System.Linq;
using Breach.Core;
using Breach.Feedback;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Is = UnityEngine.TestTools.Constraints.Is;
using UnityEngine.TestTools.Constraints;

namespace Breach.PlayTests
{
    public sealed class OutputMeter : MonoBehaviour
    {
        public float Peak { get; private set; }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i++)
            {
                Peak = Mathf.Max(Peak, Mathf.Abs(data[i]));
            }
        }
    }

    // By the numbers only: whether it sounds good is for an ear to say.
    public sealed class BoothAudioTests : VisitorTestBase
    {
        private const int Rate = 22050;
        private BoothAudioSettings _made;

        private static FeedbackManager Feedback { get { return UnityEngine.Object.FindObjectOfType<FeedbackManager>(); } }

        private void Mixed(Action<BoothAudioSettings> change)
        {
            _made = ScriptableObject.CreateInstance<BoothAudioSettings>();
            change(_made);
            Feedback.UseMix(_made);
        }

        [TearDown]
        public void DropSettings()
        {
            if (_made != null)
            {
                UnityEngine.Object.Destroy(_made);
            }
        }

        private static AudioSource Source(AudioCue cue)
        {
            return Feedback.GetComponentsInChildren<AudioSource>()
                .Single(s => s.isPlaying && s.clip != null && s.clip.name == "BREACH-9 " + cue);
        }

        private static float[] Sound(AudioCue cue)
        {
            return ProceduralAudioSynth.CreateSamples(cue, Rate);
        }

        private static float Loudest(float[] samples)
        {
            return samples.Max(v => Mathf.Abs(v));
        }

        // The share of a sound that is over by a given time.
        private static float Spent(float[] samples, float seconds)
        {
            return samples.Take((int)(seconds * Rate)).Sum(v => v * v) / samples.Sum(v => v * v);
        }

        // Energy above a frequency, by taking the sound through a second order high-pass.
        private static float Above(float[] samples, float frequency)
        {
            float w = 2f * Mathf.PI * frequency / Rate;
            float alpha = Mathf.Sin(w) / 1.4142f;
            float cos = Mathf.Cos(w);
            float a0 = 1f + alpha;
            float x1 = 0f, x2 = 0f, y1 = 0f, y2 = 0f, energy = 0f;
            foreach (float x in samples)
            {
                float y = ((1f + cos) * 0.5f * (x - 2f * x1 + x2) + 2f * cos * y1 - (1f - alpha) * y2) / a0;
                x2 = x1;
                x1 = x;
                y2 = y1;
                y1 = y;
                energy += y * y;
            }

            return energy;
        }

        private static float[] KillWithHeadshot(int streak, float highest)
        {
            float[] kill = Sound(AudioCue.HostileNeutralized);
            float[] ding = Sound(AudioCue.Headshot);
            float pitch = FeedbackManager.KillPitch(streak, highest);
            var mix = new float[Mathf.Max(ding.Length, kill.Length)];
            for (int i = 0; i < mix.Length; i++)
            {
                float at = i * pitch;
                int whole = (int)at;
                mix[i] = i < ding.Length ? ding[i] * FeedbackManager.HitLevel(streak) : 0f;
                mix[i] += whole + 1 < kill.Length ? Mathf.Lerp(kill[whole], kill[whole + 1], at - whole) : 0f;
            }

            return mix;
        }

        [Test]
        public void EverySoundHasAPlace_AndNoPressOfThePlayersIsSwallowed()
        {
            Assert.AreEqual(AudioBus.Weapons, AudioMix.BusOf(AudioCue.Gunshot));
            Assert.AreEqual(AudioBus.BreachBass, AudioMix.BusOf(AudioCue.DoorKick));
            Assert.AreEqual(AudioBus.Combo, AudioMix.BusOf(AudioCue.HostileNeutralized));
            Assert.AreEqual(AudioBus.Ambient, AudioMix.BusOf(AudioCue.Siren));
            Assert.AreEqual(AudioBus.Sfx, AudioMix.BusOf(AudioCue.PropImpact));
            foreach (AudioCue cue in Enum.GetValues(typeof(AudioCue)))
            {
                Assert.Less((int)AudioMix.BusOf(cue), AudioMix.BusCount);
                // The gun fires every 0.19 s.
                Assert.That(AudioMix.Cooldown(cue), NUnit.Framework.Is.InRange(0.03f, 0.1f), cue + " could go unheard");
            }
        }

        [UnityTest]
        public IEnumerator ABrawlNeverUsesMoreVoicesThanItMay()
        {
            Mixed(s => s.maxVoices = 7);
            int most = 0;
            for (int round = 0; round < 6; round++)
            {
                foreach (AudioCue cue in Enum.GetValues(typeof(AudioCue)))
                {
                    Sfx.PlayAt(cue, Player.transform.position);
                    Sfx.Play(cue);
                    most = Mathf.Max(most, Feedback.ActiveVoices);
                }

                yield return Seconds(0.05f);
            }

            Assert.That(most, NUnit.Framework.Is.InRange(5, 7));
        }

        // What really leaves for the speakers, measured behind the limiter.
        [UnityTest]
        public IEnumerator TheLoudestBrawlStaysUnderTheCeiling()
        {
            var meter = UnityEngine.Object.FindObjectOfType<AudioListener>().gameObject.AddComponent<OutputMeter>();
            var loud = new[]
            {
                AudioCue.DoorKick, AudioCue.Gunshot, AudioCue.Headshot, AudioCue.HostileNeutralized, AudioCue.EnemyDeath,
                AudioCue.ShowtimeSting, AudioCue.Siren, AudioCue.LastCallBell, AudioCue.Shatter, AudioCue.Knockout
            };
            for (int round = 0; round < 8; round++)
            {
                foreach (AudioCue cue in loud)
                {
                    Sfx.Play(cue);
                }

                Sfx.PlayAt(AudioCue.EnemyShot, Player.transform.position);
                Sfx.PlayAt(AudioCue.ChargeRoar, Player.transform.position);
                yield return Seconds(0.19f);
            }

            Debug.Log("Loudest after the limiter: " + meter.Peak);
            Assert.Greater(meter.Peak, 0.5f, "nothing was heard, so nothing was measured");
            Assert.LessOrEqual(meter.Peak, MasterLimiter.Ceiling + 1e-4f);
        }

        [UnityTest]
        public IEnumerator WhenItIsBusyTheLeastImportantSoundGivesWay()
        {
            Mixed(s => s.maxVoices = 4);
            Sfx.Play(AudioCue.ShowtimeSting);
            Sfx.Play(AudioCue.LastCallBell);
            Sfx.Play(AudioCue.DoorKick);
            Sfx.PlayAt(AudioCue.Ricochet, Player.transform.position);
            Sfx.PlayAt(AudioCue.AimWarning, Player.transform.position);
            Assert.AreEqual(1, Feedback.VoicesOf(AudioCue.AimWarning), "nobody heard the warning");
            Assert.AreEqual(0, Feedback.VoicesOf(AudioCue.Ricochet));
            Sfx.Play(AudioCue.Footstep);
            Assert.AreEqual(0, Feedback.VoicesOf(AudioCue.Footstep));
            Assert.AreEqual(1, Feedback.VoicesOf(AudioCue.ShowtimeSting), "a footstep cut the fanfare");
            Assert.AreEqual(4, Feedback.ActiveVoices);
            yield break;
        }

        [UnityTest]
        public IEnumerator FallingDebrisIsOneSoundNotTen()
        {
            for (int i = 0; i < 10; i++)
            {
                Sfx.PlayAt(AudioCue.PropImpact, Player.transform.position);
            }

            Assert.AreEqual(1, Feedback.VoicesOf(AudioCue.PropImpact));
            // An enemy's reload must not swallow the player's.
            Sfx.PlayAt(AudioCue.Reload, Player.transform.position);
            Sfx.Play(AudioCue.Reload);
            Assert.AreEqual(2, Feedback.VoicesOf(AudioCue.Reload));
            yield return Seconds(0.12f);
            Sfx.PlayAt(AudioCue.PropImpact, Player.transform.position);
            Assert.AreEqual(2, Feedback.VoicesOf(AudioCue.PropImpact), "it stays silent");
        }

        [UnityTest]
        public IEnumerator AKickedDoorMakesRoom_AndNeverHidesAWarning()
        {
            Mixed(s => { });
            Sfx.Play(AudioCue.Siren);
            Sfx.PlayAt(AudioCue.ChargeRoar, Player.transform.position);
            float siren = Source(AudioCue.Siren).volume;
            float roar = Source(AudioCue.ChargeRoar).volume;
            Sfx.Play(AudioCue.DoorKick);
            yield return null;
            yield return null;
            Assert.Less(Source(AudioCue.Siren).volume, siren * 0.75f, "the siren plays over the door");
            Assert.AreEqual(roar, Source(AudioCue.ChargeRoar).volume, 1e-4f, "the warning was turned down");
            Assert.AreEqual(1f, Feedback.BusGain(AudioBus.BreachBass), 1e-4f);
            Assert.Greater(Feedback.BusGain(AudioBus.Weapons), 0.5f, "that is a hole, not a dip");
            yield return Seconds(0.7f);
            Assert.AreEqual(siren, Source(AudioCue.Siren).volume, 1e-4f, "it never came back");

            Mixed(s => s.breachDuck = 0f);
            Sfx.Play(AudioCue.DoorKick);
            Assert.AreEqual(1f, Feedback.BusGain(AudioBus.Sfx), 1e-4f, "it cannot be switched off");
        }

        [UnityTest]
        public IEnumerator FiveInARowMakesRoom_ButNotForTheGun()
        {
            yield return Breach(KeyCode.Q);
            yield return UntilSettled();
            Mixed(s => { });
            yield return Seconds(0.6f);
            for (int i = 0; i < 4; i++)
            {
                Headshot(i);
                yield return Seconds(0.05f);
            }

            Assert.AreEqual(4, Run.Chain);
            Assert.AreEqual(1f, Feedback.BusGain(AudioBus.Sfx), 1e-4f, "four is not a streak yet");
            Headshot(4);
            Assert.AreEqual(5, Run.Chain);
            Assert.AreEqual(0.8f, Feedback.BusGain(AudioBus.Sfx), 0.02f);
            Assert.AreEqual(1f, Feedback.BusGain(AudioBus.Weapons), 1e-4f);
        }

        [Test]
        public void ALongStreakRisesWithoutGettingShrill()
        {
            const float highest = 1.35f;
            Assert.Greater(FeedbackManager.KillPitch(5, highest), FeedbackManager.KillPitch(1, highest) * 1.1f, "a streak no longer climbs");
            Assert.Greater(FeedbackManager.KillPitch(8, highest), FeedbackManager.KillPitch(5, highest));
            Assert.LessOrEqual(FeedbackManager.KillPitch(40, highest), highest);
            float single = Above(KillWithHeadshot(1, highest), 1500f);
            foreach (int streak in new[] { 5, 8, 15 })
            {
                float energy = Above(KillWithHeadshot(streak, highest), 1500f);
                Assert.Less(energy, single * 0.75f, streak + " in a row is as sharp as a single kill");
            }
        }

        [Test]
        public void ADoorHitsAtOnceAndIsGone()
        {
            foreach (AudioCue cue in new[] { AudioCue.DoorKick, AudioCue.DoorBreach })
            {
                float[] door = Sound(cue);
                Assert.Less(Loudest(door), 0.96f, cue + " is clipped before it reaches the mix");
                Assert.Greater(Loudest(door), 0.6f, cue + " has no punch");
                Assert.Greater(Spent(door, 0.11f), 0.9f, cue + " rumbles on");
                Assert.Less(Above(door, 200f), door.Sum(v => v * v) * 0.5f, cue + " has no bass");
                Assert.Greater(Above(door, 1000f), door.Sum(v => v * v) * 0.02f, cue + " has no splinters");
            }
        }

        // The boot alone measured 336 before it was made shorter.
        [Test]
        public void TheBootIsNotWeakerForBeingShorter()
        {
            float[] boot = Sound(AudioCue.DoorKick).Take((int)(0.06f * Rate)).ToArray();
            float all = boot.Sum(v => v * v);
            Assert.Greater(all, 300f, "the kick lost its weight");
            Assert.Greater(Above(boot, 2000f) / all, 0.05f, "the splinters are gone");
        }

        [Test]
        public void AMissIsLikeNothingThatRewards()
        {
            float[] miss = Sound(AudioCue.MissTick);
            float share = Above(miss, 800f) / Above(miss, 20f);
            foreach (AudioCue cue in new[] { AudioCue.HitTick, AudioCue.Headshot, AudioCue.HostileNeutralized })
            {
                float[] reward = Sound(cue);
                Assert.Less(share, Above(reward, 800f) / Above(reward, 20f) * 0.5f, cue + " is as dull as a miss");
                Assert.Less(Loudest(miss), Loudest(reward));
            }
        }

        [Test]
        public void TheLimiterStopsBrokenSamples_AndCanOnlyBeSetLower()
        {
            var limiter = UnityEngine.Object.FindObjectOfType<MasterLimiter>();
            var broken = new[] { 0.1f, 0.1f, float.NaN, 0.2f, float.PositiveInfinity, float.NegativeInfinity, 0.1f, 0.1f };
            limiter.Process(broken, 2);
            foreach (float sample in broken)
            {
                Assert.IsTrue(Mathf.Abs(sample) <= MasterLimiter.Ceiling, "sent " + sample + " to the speakers");
            }

            Assert.AreEqual(0.1f, broken[7], 0.01f, "one broken sample silences the rest");
            limiter.Configure(0.5f, 0.25f);
            var loud = new[] { 2f, -2f, 0.7f, 0.7f };
            limiter.Process(loud, 2);
            Assert.LessOrEqual(Loudest(loud), 0.5f + 1e-5f);
            limiter.Configure(4f, 0.25f);
            loud = new[] { 2f, -2f, 3f, 3f };
            limiter.Process(loud, 2);
            Assert.LessOrEqual(Loudest(loud), MasterLimiter.Ceiling + 1e-5f);
        }

        [UnityTest]
        public IEnumerator WithoutItsAssetItSoundsTheSame_AndNothingIsAllocated()
        {
            Assert.IsNotNull(Feedback.Mix, "the scene has no audio settings");
            Mixed(s => { });
            Sfx.Play(AudioCue.Gunshot);
            float withAsset = Source(AudioCue.Gunshot).volume;
            yield return Seconds(0.5f);
            Feedback.UseMix(null);
            Sfx.Play(AudioCue.Gunshot);
            Assert.AreEqual(withAsset, Source(AudioCue.Gunshot).volume, 1e-4f);
            yield return Seconds(0.2f);
            Vector3 at = Player.transform.position;
            Assert.That(() =>
            {
                Sfx.Play(AudioCue.Gunshot);
                Sfx.Play(AudioCue.DoorKick);
                Sfx.PlayAt(AudioCue.EnemyShot, at);
                Sfx.PlayAt(AudioCue.PropImpact, at);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
