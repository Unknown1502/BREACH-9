#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    // Saves what the Game view shows of the hostiles: the gunman as stills and a numbered frame
    // sequence for a video, the melee pair as stills. Run by name in a windowed editor.
    public sealed class HumanoidTour : BreachTestBase
    {
        private static string Folder
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../Screenshots/Humanoid")); }
        }

        private Actor _gunman;
        private Vector3 _centre;
        private int _frame;
        private readonly List<string> _chapters = new List<string>();

        private IEnumerator Still(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), shot.EncodeToPNG());
            Object.Destroy(shot);
        }

        private IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        // One game frame written to the video per step, running `drive` first.
        private IEnumerator Record(int count, System.Action drive = null)
        {
            for (int i = 0; i < count; i++)
            {
                Health.ResetHealth();
                if (drive != null)
                {
                    drive();
                }

                yield return new WaitForEndOfFrame();
                Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(Folder, "frames", _frame++.ToString("D5") + ".jpg"), shot.EncodeToJPG(90));
                Object.Destroy(shot);
                yield return null;
            }
        }

        private void Chapter(string title)
        {
            _chapters.Add(_frame + " " + title);
        }

        // The gunman at a spot relative to the player, facing the given way.
        private void Place(Vector3 offset, Vector3 facing, Vector3 lookOffset)
        {
            Vector3 stand = _centre + new Vector3(0f, 0.05f, -5.5f);
            Player.Teleport(stand);
            Vector3 at = stand + offset;
            at.y = 0.02f;
            _gunman.Spawn(at, Quaternion.LookRotation(facing));
            _gunman.GetComponent<EnemyAI>().StandDown();
            Physics.SyncTransforms();
            Player.LookAtPoint(stand + lookOffset);
        }

        private IEnumerator Shoot()
        {
            foreach (Transform child in _gunman.GetComponentsInChildren<Transform>())
            {
                if (child.name == "chest")
                {
                    Player.LookAtPoint(child.position);
                }
            }

            Input.Click();
            yield return null;
        }

        private void Walk(Vector3 velocity)
        {
            _gunman.Walk(velocity, Time.deltaTime);
        }

        // The three side by side, then each melee fighter through its poses and its death.
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator MeleeFighters()
        {
            PlayModeWindow.SetCustomRenderingResolution(1600, 900, "Breach");
            yield return Seconds(0.5f);
            yield return Breach(KeyCode.Q);
            yield return Seconds(2.5f);
            _centre = Rooms.CurrentRoom.transform.position;
            var cast = new Dictionary<EnemyKind, Actor>();
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                cast[Rooms.CurrentRoom.Active(i).Kind] = Rooms.CurrentRoom.Active(i).Actor;
                Rooms.CurrentRoom.Active(i).Actor.Despawn();
            }

            Directory.CreateDirectory(Folder);
            Time.captureFramerate = 30;
            Vector3 stand = _centre + new Vector3(0f, 0.05f, -5.5f);
            float x = -1.3f;
            foreach (EnemyKind kind in new[] { EnemyKind.Bruiser, EnemyKind.Gunman, EnemyKind.Runner })
            {
                _gunman = cast[kind];
                Place(new Vector3(x, 0f, 3.4f), Vector3.back, new Vector3(0f, 1.05f, 3.4f));
                x += 1.3f;
            }

            yield return Frames(30);
            yield return Still("melee-00-lineup");
            foreach (Actor actor in cast.Values)
            {
                actor.Despawn();
            }

            foreach (EnemyKind kind in new[] { EnemyKind.Bruiser, EnemyKind.Runner })
            {
                _gunman = cast[kind];
                string name = "melee-" + kind.ToString().ToLowerInvariant() + "-";
                Vector3 chest = new Vector3(0f, 1.05f, 2.4f);
                Place(new Vector3(0f, 0f, 2.4f), Vector3.back, chest);
                yield return Frames(30);
                yield return Still(name + "01-front");
                Place(new Vector3(0f, 0f, 2.4f), Vector3.right, chest);
                yield return Frames(20);
                yield return Still(name + "02-side");
                Place(new Vector3(0f, 0f, 2.4f), Vector3.forward, chest);
                yield return Frames(20);
                yield return Still(name + "03-back");
                Place(new Vector3(0f, 0f, 1.3f), Vector3.back, new Vector3(0f, kind == EnemyKind.Bruiser ? 1.75f : 1.5f, 1.3f));
                yield return Frames(20);
                yield return Still(name + "04-face");

                Place(new Vector3(-2.2f, 0f, 3.6f), Vector3.right, new Vector3(0f, 1f, 3.6f));
                yield return Frames(5);
                for (int i = 0; i < 36; i++)
                {
                    Walk(Vector3.right * (kind == EnemyKind.Bruiser ? 2.4f : 5.3f));
                    yield return null;
                }

                yield return Still(name + "05-moving-side");

                // A three-quarter view, so the swing has depth.
                Place(new Vector3(0f, 0f, 2.6f), new Vector3(0.7f, 0f, -0.7f), new Vector3(0f, 1.1f, 2.6f));
                yield return Frames(15);
                _gunman.Rig.Current = CharacterRig.Pose.Windup;
                yield return Frames(kind == EnemyKind.Bruiser ? 16 : 10);
                yield return Still(name + "06-windup");
                _gunman.Rig.Current = CharacterRig.Pose.Strike;
                yield return Frames(kind == EnemyKind.Bruiser ? 5 : 4);
                yield return Still(name + "07-strike");
                _gunman.Rig.Current = CharacterRig.Pose.Idle;
                yield return Frames(20);

                if (kind == EnemyKind.Bruiser)
                {
                    _gunman.Rig.Current = CharacterRig.Pose.Charge;
                    yield return Frames(20);
                    yield return Still(name + "08-charge-tell");
                }

                Place(new Vector3(-2.6f, 0f, 3.6f), Vector3.right, new Vector3(0f, 1f, 3.6f));
                yield return Frames(5);
                _gunman.Rig.Current = kind == EnemyKind.Bruiser ? CharacterRig.Pose.Rush : CharacterRig.Pose.Idle;
                for (int i = 0; i < (kind == EnemyKind.Bruiser ? 9 : 13); i++)
                {
                    Walk(Vector3.right * (kind == EnemyKind.Bruiser ? 8.5f : 6.2f));
                    yield return null;
                }

                yield return Still(name + "09-rush-side");

                Place(new Vector3(0f, 0f, 3f), Vector3.back, new Vector3(0f, 1.1f, 3f));
                yield return Frames(10);
                _gunman.Rig.Stagger(1f);
                yield return Frames(10);
                yield return Still(name + "10-stagger");
                Place(new Vector3(0f, 0f, 3f), Vector3.back, new Vector3(0f, 0.8f, 3f));
                yield return Frames(15);
                _gunman.ApplyDamage(new DamageInfo(500f, _gunman.transform.position + Vector3.up * 1.2f,
                    Vector3.forward * 3.5f, DamageSource.Bullet, false));
                yield return Frames(6);
                yield return Still(name + "11-death-clip");
                yield return Frames(70);
                yield return Still(name + "12-ragdoll-rest");
                _gunman.Despawn();
            }

            Time.captureFramerate = 0;
        }

        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator Gunman()
        {
            PlayModeWindow.SetCustomRenderingResolution(1600, 900, "Breach");
            yield return Seconds(0.5f);
            yield return Breach(KeyCode.Q);
            yield return Seconds(2.5f);
            _centre = Rooms.CurrentRoom.transform.position;
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                if (Rooms.CurrentRoom.Active(i).Kind == EnemyKind.Gunman)
                {
                    _gunman = Rooms.CurrentRoom.Active(i).Actor;
                }

                Rooms.CurrentRoom.Active(i).Actor.Despawn();
            }

            Assert.IsNotNull(_gunman, "no gunman");
            if (Directory.Exists(Folder))
            {
                Directory.Delete(Folder, true);
            }

            Directory.CreateDirectory(Path.Combine(Folder, "frames"));
            Time.captureFramerate = 30;

            Vector3 chest = new Vector3(0f, 1.05f, 2.4f);
            Place(new Vector3(0f, 0f, 2.4f), Vector3.back, chest);
            yield return Frames(30);
            yield return Still("01-idle-front");
            Place(new Vector3(0f, 0f, 2.4f), Vector3.right, chest);
            yield return Frames(20);
            yield return Still("02-idle-side");
            Place(new Vector3(0f, 0f, 2.4f), Vector3.forward, chest);
            yield return Frames(20);
            yield return Still("03-idle-back");
            Place(new Vector3(0f, 0f, 1.25f), Vector3.back, new Vector3(0f, 1.55f, 1.25f));
            yield return Frames(20);
            yield return Still("04-face");

            Place(new Vector3(0f, 0f, 3f), Vector3.back, new Vector3(0f, 1.1f, 3f));
            Chapter("Idle");
            yield return Record(45);

            Place(new Vector3(-2.6f, 0f, 3.6f), Vector3.right, new Vector3(0f, 1f, 3.6f));
            yield return Frames(5);
            Chapter("Walking");
            yield return Record(48, () => Walk(Vector3.right * 1.5f));
            yield return Still("05-walk-side");
            yield return Record(30, () => Walk(Vector3.right * 1.5f));

            Place(new Vector3(-3.6f, 0f, 4.2f), Vector3.right, new Vector3(0f, 1f, 4.2f));
            yield return Frames(5);
            Chapter("Running");
            yield return Record(24, () => Walk(Vector3.right * 4.6f));
            yield return Still("06-run-side");
            yield return Record(20, () => Walk(Vector3.right * 4.6f));

            Place(new Vector3(0f, 0f, 3f), Vector3.back, new Vector3(0f, 1.1f, 3f));
            yield return Frames(10);
            Chapter("Aiming");
            _gunman.Rig.Current = CharacterRig.Pose.Aim;
            yield return Record(30);
            yield return Still("07-aim-front");
            Chapter("Shooting");
            for (int shot = 0; shot < 3; shot++)
            {
                _gunman.Rig.Fire();
                yield return Record(3);
                if (shot == 0)
                {
                    yield return Still("08-fire");
                }

                yield return Record(14);
            }

            Chapter("Taking damage");
            yield return Shoot();
            yield return Record(3);
            yield return Still("09-hit");
            yield return Record(22);
            yield return Shoot();
            yield return Record(26);

            Chapter("Staggering");
            _gunman.Rig.Current = CharacterRig.Pose.Idle;
            _gunman.Rig.Stagger(1f);
            yield return Record(10);
            yield return Still("10-stagger");
            yield return Record(32);

            Chapter("Knocked down and getting up");
            _gunman.ApplyDamage(new DamageInfo(20f, _gunman.transform.position + Vector3.up,
                Vector3.forward * 9f, DamageSource.Kick, false));
            yield return Record(20);
            yield return Still("11-knockdown");
            yield return Record(55);

            Place(new Vector3(0f, 0f, 3f), Vector3.back, new Vector3(0f, 0.8f, 3f));
            yield return Frames(15);
            Chapter("Death");
            _gunman.ApplyDamage(new DamageInfo(500f, _gunman.transform.position + Vector3.up * 1.2f,
                Vector3.forward * 3.5f, DamageSource.Bullet, false));
            yield return Record(6);
            yield return Still("12-death-clip");
            yield return Record(6);
            Chapter("Ragdoll");
            yield return Still("13-ragdoll-handoff");
            yield return Record(60);
            yield return Still("14-ragdoll-rest");

            Place(new Vector3(0f, 0f, 3f), Vector3.back, new Vector3(0f, 0.9f, 3f));
            yield return Frames(10);
            _gunman.Rig.Current = CharacterRig.Pose.Crouch;
            yield return Frames(30);
            yield return Still("15-crouch-front");
            _gunman.Rig.Current = CharacterRig.Pose.Reload;
            yield return Frames(22);
            _gunman.Rig.Current = CharacterRig.Pose.Reload;
            yield return Still("16-reload");

            Place(new Vector3(0f, 0f, 7f), Vector3.back, new Vector3(0f, 1.2f, 7f));
            Rooms.CombatEnabled = false;
            EnemyAI ai = _gunman.GetComponent<EnemyAI>();
            ai.Prepare(Player, Health, null);
            ai.Alert(0.05f);
            Chapter("Under AI control");
            yield return Record(150);
            yield return Still("17-ai-controlled");

            Time.captureFramerate = 0;
            File.WriteAllLines(Path.Combine(Folder, "chapters.txt"), _chapters.ToArray());
        }
    }
}
#endif
