#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Breach.Analytics;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    // Plays through the loop and saves what the Game view shows. Run by name in a windowed editor.
    public sealed class ScreenshotTour : BreachTestBase
    {
        private static string Folder { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../Screenshots")); } }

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

        private void Vantage(Vector3 doorPosition, Vector3 doorForward, float depth, float side)
        {
            Vector3 right = Vector3.Cross(Vector3.up, doorForward);
            Vector3 stand = doorPosition + doorForward * depth + right * side;
            stand.y = 0.08f;
            Player.Teleport(stand);
            Vector3 centre = Rooms.CurrentRoom.transform.position;
            Player.LookAtPoint(centre + doorForward * 2f + Vector3.up * 1.1f);
        }

        private EnemyAI Nearest()
        {
            EnemyAI best = null;
            float distance = float.MaxValue;
            RoomTemplate room = Rooms.CurrentRoom;
            for (int i = 0; i < room.ActiveCount; i++)
            {
                EnemyAI enemy = room.Active(i);
                RaycastHit hit;
                Vector3 eye = Player.ViewCamera.transform.position;
                Vector3 chest = enemy.transform.position + Vector3.up * 1.2f;
                float range = Vector3.Distance(eye, chest);
                if (enemy.Actor.IsAlive && range < distance &&
                    !Physics.Linecast(eye, chest, out hit, GameLayers.SightMask, QueryTriggerInteraction.Ignore))
                {
                    best = enemy;
                    distance = range;
                }
            }

            return best;
        }

        private IEnumerator Room(string prefix, Vector3 doorPosition, Vector3 doorForward)
        {
            yield return Hold(2.6f);
            Vantage(doorPosition, doorForward, 1.6f, 0f);
            yield return Hold(0.5f);
            yield return Capture(prefix + "-overview");
            Vantage(doorPosition, doorForward, 2.5f, 5f);
            yield return Hold(0.3f);
            yield return Capture(prefix + "-side");
        }

        // Stands the room's own hostiles down and springs three ambushes, shooting back at each.
        private IEnumerator Ambushes()
        {
            AmbushDirector director = Object.FindObjectOfType<AmbushDirector>();
            director.Settings.CooldownSeconds = 0f;
            director.Reseed(1234);
            RoomTemplate room = Rooms.CurrentRoom;
            for (int i = 0; i < room.ActiveCount; i++)
            {
                room.Active(i).StandDown();
            }

            Rooms.CombatEnabled = true;
            AmbushPattern[] patterns = { AmbushPattern.Doorway, AmbushPattern.Flank, AmbushPattern.Crossfire };
            foreach (AmbushPattern pattern in patterns)
            {
                Player.Teleport(new Vector3(0f, 0.05f, -4f));
                Player.LookAtPoint(new Vector3(0f, 1.6f, 9f));
                yield return Hold(0.3f);
                int before = room.ActiveCount;
                if (!director.Trigger(pattern))
                {
                    Debug.Log("SHOT no spawn for " + pattern);
                    continue;
                }

                yield return Hold(0.25f);
                yield return Capture("ambush-" + pattern + "-alert");
                EnemyAI ambusher = room.Active(before);
                float end = Time.realtimeSinceStartup + 3f;
                int answered = Answered();
                while (Answered() == answered && ambusher.Actor.IsAlive && Time.realtimeSinceStartup < end)
                {
                    Player.LookAtPoint(ambusher.transform.position + Vector3.up * 1.15f);
                    Input.Click();
                    yield return Hold(0.3f);
                }

                yield return Capture("ambush-" + pattern + "-response");
                for (int i = before; i < room.ActiveCount; i++)
                {
                    Slay(room.Active(i).Actor);
                    // Back to the pool, or the next pattern has nobody left to send.
                    room.Active(i).Actor.Despawn();
                }

                yield return Hold(1.6f);
            }
        }

        private int Answered()
        {
            return Game.Analytics.Summarize().Answered;
        }

        // From the middle of the room, out towards each side.
        private IEnumerator Sides(string prefix)
        {
            Vector3 centre = Rooms.CurrentRoom.transform.position;
            Vector3[] directions = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            string[] names = { "north", "east", "south", "west" };
            for (int i = 0; i < directions.Length; i++)
            {
                Player.Teleport(centre - directions[i] * 3f + Vector3.up * 0.08f);
                Player.LookAtPoint(centre + directions[i] * 6f + Vector3.up * 1.2f);
                yield return Hold(0.25f);
                yield return Capture(prefix + "-" + names[i]);
            }
        }

        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Tour()
        {
            PlayModeWindow.SetCustomRenderingResolution(1600, 900, "Breach");
            yield return Hold(1f);
            yield return Capture("00-title");

            Doorway lobby = Rooms.ArmedDoor;
            Vector3 lobbyAt = lobby.transform.position;
            Vector3 lobbyForward = lobby.transform.forward;
            yield return Breach(KeyCode.Q);
            yield return Room("01-casino", lobbyAt, lobbyForward);
            yield return Ambushes();

            Vantage(lobbyAt, lobbyForward, 2f, 0f);
            Rooms.CombatEnabled = true;
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                Rooms.CurrentRoom.Active(i).Alert(0.1f);
            }

            yield return Hold(2.2f);
            EnemyAI target = Nearest();
            if (target != null)
            {
                Player.LookAtPoint(target.transform.position + Vector3.up * 1.2f);
            }

            yield return Capture("02-combat");
            yield return null;
            Input.Click();
            yield return null;
            yield return Capture("03-firing");

            for (int kills = 0; kills < 3; kills++)
            {
                target = Nearest();
                if (target == null)
                {
                    break;
                }

                for (int shot = 0; shot < 6 && target.Actor.IsAlive; shot++)
                {
                    Player.LookAtPoint(target.transform.position + Vector3.up * 1.15f);
                    Input.Click();
                    yield return Hold(0.3f);
                }
            }

            yield return Hold(0.1f);
            yield return Capture("04-kill-hud");
            Input.Press(KeyCode.F);
            yield return Hold(0.14f);
            yield return Capture("05-kick");
            yield return ClearRoom();
            yield return Hold(0.6f);
            yield return Capture("06-room-clear");

            string[] names = { "07-vip", "08-hotel", "09-den", "10-office", "11-loading", "12-vault" };
            for (int i = 0; i < names.Length; i++)
            {
                Doorway door = Rooms.ArmedDoor;
                Vector3 at = door.transform.position;
                Vector3 forward = door.transform.forward;
                yield return BreachArmedDoor(KeyCode.E);
                yield return Room(names[i], at, forward);
                yield return Sides(names[i]);
                yield return ClearRoom();
                yield return null;
            }

            Run.Tick(200f, false);
            yield return Hold(0.8f);
            yield return Capture("13-end-screen");
        }
    }
}
#endif
