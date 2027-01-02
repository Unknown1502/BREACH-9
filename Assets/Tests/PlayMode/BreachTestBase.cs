using System.Collections;
using System.IO;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using Breach.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    public abstract class BreachTestBase
    {
        protected ScriptedInput Input;
        protected GameManager Game;
        protected RoomManager Rooms;
        protected PlayerController Player;
        protected PlayerWeapon Weapon;
        protected PlayerMelee Melee;
        protected PlayerHealth Health;
        protected string DataDirectory;

        protected RunState Run { get { return Game.CurrentRun; } }

        [UnitySetUp]
        public IEnumerator LoadGame()
        {
            DataDirectory = Path.Combine(Application.temporaryCachePath, "breach-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(DataDirectory);
            GameManager.DataDirectoryOverride = DataDirectory;
            Input = new ScriptedInput();
            BreachInput.Current = Input;
            Random.InitState(9);
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            Game = Object.FindObjectOfType<GameManager>();
            Rooms = Object.FindObjectOfType<RoomManager>();
            Player = Object.FindObjectOfType<PlayerController>();
            Weapon = Player.GetComponent<PlayerWeapon>();
            Melee = Player.GetComponent<PlayerMelee>();
            Health = Player.GetComponent<PlayerHealth>();
            // Scoring and room tests need exact counts; the ambush tests switch this back on.
            Object.FindObjectOfType<AmbushDirector>().Automatic = false;
            // A crowd contract would add bonuses and hostiles to tests that count both.
            Object.FindObjectOfType<Breach.Booth.CrowdContractManager>().Enabled = false;
            yield return null;
        }

        [TearDown]
        public void Restore()
        {
            BreachInput.Current = null;
            GameManager.DataDirectoryOverride = null;
            Time.timeScale = 1f;
            // A test that fails part-way must not leave the clock fixed for the next one.
            Time.captureFramerate = 0;
            if (Directory.Exists(DataDirectory))
            {
                Directory.Delete(DataDirectory, true);
            }
        }

        protected static IEnumerator Seconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        // Press Q or E and wait for the door to finish opening.
        protected IEnumerator Breach(KeyCode key, bool freezeEnemies = true)
        {
            int entered = Rooms.RoomsEntered;
            Input.Press(key);
            float limit = Time.realtimeSinceStartup + 4f;
            while (Rooms.RoomsEntered == entered && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.AreEqual(entered + 1, Rooms.RoomsEntered, "the breach did not complete");
            if (freezeEnemies)
            {
                Rooms.CombatEnabled = false;
            }

            yield return null;
        }

        // The first kicked room sends its people in one at a time. For tests about all of them at once.
        protected void WakeEveryone()
        {
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                Rooms.CurrentRoom.Active(i).Alert(0.35f + i * 0.12f);
            }
        }

        protected IEnumerator BreachArmedDoor(KeyCode key)
        {
            Doorway door = Rooms.ArmedDoor;
            Assert.IsNotNull(door, "no door is armed");
            Vector3 stand = door.transform.position - door.transform.forward * 3f;
            Player.Teleport(stand + Vector3.up * 0.05f);
            Player.LookAtPoint(door.transform.position + Vector3.up * 1.5f);
            yield return Seconds(0.1f);
            yield return Breach(key);
        }

        // Stand in open floor and put an actor straight ahead.
        protected Vector3 Stage(Actor actor, float distance)
        {
            Vector3 centre = Rooms.CurrentRoom.transform.position;
            Vector3 stand = centre + new Vector3(0f, 0.05f, -5.5f);
            Player.Teleport(stand);
            Vector3 at = stand + Vector3.forward * distance;
            at.y = 0.02f;
            actor.Spawn(at, Quaternion.LookRotation(Vector3.back));
            Physics.SyncTransforms();
            Player.LookAtPoint(at + Vector3.up * 1.1f);
            return at;
        }

        protected IEnumerator ShootUntilDead(Actor actor)
        {
            for (int i = 0; i < 12 && actor.IsAlive; i++)
            {
                Player.LookAtPoint(actor.transform.position + Vector3.up * 1.1f);
                Input.Click();
                yield return Seconds(0.3f);
            }

            Assert.IsFalse(actor.IsAlive, actor.name + " survived 12 shots");
        }

        protected void Slay(Actor actor)
        {
            actor.ApplyDamage(new DamageInfo(1000f, actor.transform.position + Vector3.up, Vector3.forward, DamageSource.Bullet, false));
        }

        protected IEnumerator ClearRoom()
        {
            RoomTemplate room = Rooms.CurrentRoom;
            for (int i = 0; i < room.ActiveCount; i++)
            {
                Slay(room.Active(i).Actor);
            }

            yield return null;
        }

        // R reloads during a run, so the key only restarts it when held for a second.
        protected IEnumerator HoldToRestart()
        {
            float limit = Time.realtimeSinceStartup + 5f;
            while (Game.Breach.IsTransitioning && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Input.Press(KeyCode.R);
            Input.Hold(KeyCode.R);
            yield return Seconds(1.3f);
            Input.Release(KeyCode.R);
            yield return null;
            Assert.AreEqual(GameState.Idle, Run.State, "holding R did not restart the run");
        }

        // Straight back to the title, for tests that are about something other than the key.
        protected IEnumerator BackToTitle()
        {
            Game.Breach.ResetBreach();
            yield return Seconds(0.3f);
            Assert.AreEqual(GameState.Idle, Run.State);
        }

        // What the camera sees right now, small, before the next frame moves anything.
        protected static Color[] Photograph(Camera camera)
        {
            RenderTexture target = RenderTexture.GetTemporary(480, 270, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            RenderTexture.active = target;
            var copy = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
            copy.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            Color[] pixels = copy.GetPixels();
            Object.Destroy(copy);
            return pixels;
        }
    }
}
