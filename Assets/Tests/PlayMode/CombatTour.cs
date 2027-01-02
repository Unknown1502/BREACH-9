#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Breach.Enemies;
using Breach.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    // Stages each combat moment and saves what the Game view shows. Run by name in a windowed editor.
    public sealed class CombatTour : BreachTestBase
    {
        private static string Folder { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../Screenshots/Combat")); } }

        private IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), shot.EncodeToPNG());
            Debug.Log("SHOT " + name + " speed " + Player.Velocity.magnitude.ToString("F1") + " fov " +
                      Player.ViewCamera.fieldOfView.ToString("F1"));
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

        private Actor Enemy(EnemyKind kind)
        {
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                if (Rooms.CurrentRoom.Active(i).Kind == kind)
                {
                    return Rooms.CurrentRoom.Active(i).Actor;
                }
            }

            return null;
        }

        private static Transform Part(Actor actor, string name)
        {
            foreach (Transform child in actor.GetComponentsInChildren<Transform>())
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return actor.transform;
        }

        // Put every enemy out of the way, then bring back the one being demonstrated.
        private void Clear()
        {
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                Rooms.CurrentRoom.Active(i).Actor.Despawn();
            }
        }

        private IEnumerator Shoot(Actor actor, string part)
        {
            Player.LookAtPoint(Part(actor, part).position);
            yield return null;
            Player.LookAtPoint(Part(actor, part).position);
            Input.Click();
            yield return null;
            yield return null;
        }

        private void Wake(Actor actor)
        {
            EnemyAI ai = actor.GetComponent<EnemyAI>();
            ai.Prepare(Player, Health, null);
            ai.Alert(0.05f);
        }

        private IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < limit)
            {
                Health.ResetHealth();
                yield return null;
            }
        }

        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Moments()
        {
            PlayModeWindow.SetCustomRenderingResolution(1600, 900, "Breach");
            yield return Hold(0.5f);
            yield return Breach(KeyCode.Q);
            yield return Hold(2.5f);
            Vector3 centre = Rooms.CurrentRoom.transform.position;
            Actor gunman = Enemy(EnemyKind.Gunman);
            Actor bruiser = Enemy(EnemyKind.Bruiser);
            Actor runner = Enemy(EnemyKind.Runner);
            Clear();

            // 1 walking and sprinting
            Player.Teleport(centre + new Vector3(0f, 0.05f, -7f));
            Player.LookAtPoint(centre + new Vector3(0f, 1.5f, 6f));
            Input.Hold(KeyCode.W);
            yield return Hold(0.6f);
            yield return Capture("01a-walking");
            Player.Teleport(centre + new Vector3(0f, 0.05f, -7f));
            Input.Hold(KeyCode.LeftShift);
            yield return Hold(0.6f);
            yield return Capture("01b-sprinting");
            Input.ReleaseAll();

            // 4 a gunman taking hits, 2 firing and recoil
            Stage(gunman, 3.2f);
            yield return Hold(0.6f);
            yield return Capture("02a-aiming-at-gunman");
            yield return Shoot(gunman, "chest");
            yield return Capture("02b-firing-hit-one");
            yield return Hold(0.35f);
            yield return Shoot(gunman, "chest");
            yield return Hold(0.05f);
            yield return Capture("04-gunman-hit-two");

            // 3 reloading
            yield return Hold(0.4f);
            Input.Press(KeyCode.T);
            yield return Hold(0.35f);
            yield return Capture("03a-reload-open");
            yield return Hold(0.3f);
            yield return Capture("03b-reload-feed");
            yield return Hold(0.6f);

            // 5 a head shot
            Weapon.ResetWeapon();
            Clear();
            Stage(gunman, 3.2f);
            yield return Hold(0.5f);
            yield return Shoot(gunman, "skull");
            yield return Capture("05-headshot");

            // 8 falling / ragdoll
            yield return Hold(0.18f);
            yield return Capture("08a-falling");
            yield return Hold(1.2f);
            Player.LookAtPoint(gunman.transform.position + Vector3.forward * 0.8f);
            yield return null;
            yield return Capture("08b-down");

            // 7 a runner eliminated, 10 score and combo
            Stage(runner, 3f);
            Weapon.ResetWeapon();
            yield return Hold(0.4f);
            yield return Shoot(runner, "chest");
            yield return Hold(0.3f);
            yield return Shoot(runner, "chest");
            yield return Hold(0.12f);
            yield return Capture("07-10-runner-down-combo");

            // 9 kick
            yield return Hold(0.6f);
            Clear();
            Stage(gunman, 1.5f);
            yield return Hold(0.4f);
            yield return Capture("09a-before-kick");
            Input.Press(KeyCode.F);
            yield return Hold(0.17f);
            yield return Capture("09b-kick-lands");
            yield return Hold(0.3f);
            yield return Capture("09c-knocked-back");

            // gunman aiming line
            Clear();
            Stage(gunman, 7f);
            Wake(gunman);
            Rooms.CombatEnabled = false;
            yield return Until(() => gunman.GetComponent<EnemyAI>().Current == EnemyAI.State.Aiming, 8f);
            yield return Hold(0.55f);
            yield return Capture("11-gunman-telegraph");

            // 6 bruiser charge interrupted
            Clear();
            Stage(bruiser, 6.5f);
            Wake(bruiser);
            yield return Until(() => bruiser.Rig.State == CharacterRig.AnimState.Charge, 6f);
            yield return Hold(0.45f);
            yield return Capture("06a-bruiser-charge-windup");
            Weapon.ResetWeapon();
            yield return Shoot(bruiser, "skull");
            yield return Hold(0.3f);
            yield return Capture("06b-bruiser-interrupted");

            // and the rush itself
            Clear();
            Stage(bruiser, 7.5f);
            Wake(bruiser);
            yield return Until(() => bruiser.Rig.State == CharacterRig.AnimState.Rush, 6f);
            yield return Hold(0.2f);
            yield return Capture("12-bruiser-rush");
        }
    }
}
#endif
