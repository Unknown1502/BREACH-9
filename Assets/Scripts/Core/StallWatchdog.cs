using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Breach.Enemies;
using Breach.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Breach.Core
{
    // Writes down every freeze and what was going on, so that one seen at the booth can be looked into
    // afterwards. The file is written by a thread of its own: a sleeping disk must not cause the next
    // freeze. That thread also notices a game that never comes back, which no frame could report.
    [DefaultExecutionOrder(-500)]
    [DisallowMultipleComponent]
    public sealed class StallWatchdog : MonoBehaviour
    {
        public const float LimitSeconds = 0.25f;
        public const float FrozenSeconds = 2f;
        public const string Folder = "Logs/release-evidence";
        // The first frames belong to loading.
        private const int StartFrames = 3;

        private struct Note
        {
            public long At;
            public string What;
            public long Value;
        }

        private readonly Note[] _notes = new Note[12];
        private readonly ConcurrentQueue<string> _lines = new ConcurrentQueue<string>();
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private Thread _writer;
        private string _folder;
        private string _fallback;
        private GameManager _game;
        private int _noted;
        private string _scene;
        private string _room = "LOBBY";
        private GameState _state;
        private long _beat;
        private int _frames;
        private int _collections;
        private int _stalls;
        private float _longest;
        private volatile bool _paused;
        private volatile bool _closing;

#if !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            // Beside the game. A folder that cannot be written to sends the log to where the scores are kept.
            Begin(Path.Combine(Path.GetDirectoryName(Application.dataPath), Folder),
                Path.Combine(Application.persistentDataPath, Folder));
        }
#endif

        public static StallWatchdog Begin(string folder, string fallback)
        {
            var dog = new GameObject("Stall Watchdog").AddComponent<StallWatchdog>();
            dog._folder = folder;
            dog._fallback = fallback;
            dog._game = FindObjectOfType<GameManager>();
            dog._scene = SceneManager.GetActiveScene().name;
            dog._collections = GC.CollectionCount(0);
            dog._beat = Stopwatch.GetTimestamp();
            dog.Listen(dog._game);
            dog._lines.Enqueue("session started, " + Application.productName + " " + Application.version + ", " +
                               Screen.width + "x" + Screen.height + ", " + SystemInfo.graphicsDeviceName +
                               ", freezes over " + (LimitSeconds * 1000f).ToString("F0", CultureInfo.InvariantCulture) + " ms are listed");
            dog._writer = new Thread(dog.Write) { IsBackground = true, Name = "Stall log" };
            dog._writer.Start();
            return dog;
        }

        private void Listen(GameManager game)
        {
            if (game == null)
            {
                return;
            }

            game.Breach.OnBreachStarted += HandleBreachStarted;
            game.Breach.OnBreachComplete += HandleBreachComplete;
            game.Breach.OnBreachReset += HandleReset;
            game.OnKillReport += HandleKill;
            game.OnRunEnded += HandleRunEnded;
            game.OnLeaderboardChanged += HandleLeaderboardChanged;
            game.Ambushes.OnAmbush += HandleAmbush;
        }

        private void OnDestroy()
        {
            if (_game != null)
            {
                _game.Breach.OnBreachStarted -= HandleBreachStarted;
                _game.Breach.OnBreachComplete -= HandleBreachComplete;
                _game.Breach.OnBreachReset -= HandleReset;
                _game.OnKillReport -= HandleKill;
                _game.OnRunEnded -= HandleRunEnded;
                _game.OnLeaderboardChanged -= HandleLeaderboardChanged;
                _game.Ambushes.OnAmbush -= HandleAmbush;
            }

            Close();
        }

        private void OnApplicationQuit()
        {
            Close();
        }

        private void Close()
        {
            if (_writer == null)
            {
                return;
            }

            _lines.Enqueue("session ended, " + _frames.ToString(CultureInfo.InvariantCulture) + " frames, " +
                           _stalls.ToString(CultureInfo.InvariantCulture) + " freezes" +
                           (_stalls > 0 ? ", longest " + Milliseconds(_longest) : string.Empty));
            _closing = true;
            _wake.Set();
            // A disk that does not answer must not keep the game from closing.
            _writer.Join(2000);
            _writer = null;
        }

        private void Update()
        {
            Observe(Time.unscaledDeltaTime);
        }

        // Every frame. Allocates nothing unless there is something to report.
        public void Observe(float delta)
        {
            Interlocked.Exchange(ref _beat, Stopwatch.GetTimestamp());
            _frames++;
            int collections = GC.CollectionCount(0);
            if (delta > LimitSeconds)
            {
                Report(delta, collections - _collections);
            }

            _collections = collections;
            if (_game != null && _game.CurrentRun != null)
            {
                _state = _game.CurrentRun.State;
                RoomTemplate room = _game.Rooms.CurrentRoom;
                _room = room != null ? room.ScreenName : "LOBBY";
            }
        }

        private void Report(float delta, int collections)
        {
            bool starting = _frames <= StartFrames;
            if (!starting)
            {
                _stalls++;
                _longest = Mathf.Max(_longest, delta);
            }

            _lines.Enqueue((starting ? "STARTING UP " : "STALL ") + Milliseconds(delta) + Describe() +
                           ", garbage collections meanwhile " + collections.ToString(CultureInfo.InvariantCulture) + Recent());
            _wake.Set();
        }

        private static string Milliseconds(float seconds)
        {
            return (seconds * 1000f).ToString("F0", CultureInfo.InvariantCulture) + " ms";
        }

        // As it was in the last frame before the freeze.
        private string Describe()
        {
            return ", scene " + _scene + ", state " + _state + ", room " + _room +
                   ", frame " + _frames.ToString(CultureInfo.InvariantCulture) +
                   ", GC heap " + (GC.GetTotalMemory(false) / 1048576f).ToString("F1", CultureInfo.InvariantCulture) + " MB";
        }

        private string Recent()
        {
            var text = new StringBuilder(512);
            long now = Stopwatch.GetTimestamp();
            for (int i = Math.Max(0, _noted - _notes.Length); i < _noted; i++)
            {
                Note note = _notes[i % _notes.Length];
                text.Append("\r\n        ").Append(Since(note.At, now).ToString("F2", CultureInfo.InvariantCulture))
                    .Append(" s earlier: ").Append(note.What);
                if (note.Value != 0L)
                {
                    text.Append(' ').Append(note.Value.ToString(CultureInfo.InvariantCulture));
                }
            }

            return text.ToString();
        }

        private static double Since(long start, long now)
        {
            return (now - start) / (double)Stopwatch.Frequency;
        }

        private void Remember(string what, long value = 0L)
        {
            _notes[_noted % _notes.Length] = new Note { At = Stopwatch.GetTimestamp(), What = what, Value = value };
            _noted++;
        }

        private void HandleBreachStarted(EntryType entry)
        {
            Remember(entry == EntryType.FastEntry ? "door kicked, fast" : "door kicked, safe");
        }

        private void HandleBreachComplete(EntryType entry)
        {
            Remember("door open");
        }

        private void HandleReset()
        {
            Remember("reset to the title");
        }

        private void HandleKill(KillReport kill)
        {
            Remember("kill, points", kill.Points);
        }

        private void HandleRunEnded()
        {
            Remember("run ended, score", _game.CurrentRun.TotalScore);
        }

        private void HandleLeaderboardChanged()
        {
            Remember("score saved");
        }

        private void HandleAmbush(AmbushPattern pattern)
        {
            Remember("ambush");
        }

        private void OnApplicationFocus(bool focused)
        {
            Remember(focused ? "game in front" : "another window in front");
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            Remember(paused ? "paused by Windows" : "resumed");
        }

        private void Write()
        {
            bool told = false;
            while (true)
            {
                _wake.WaitOne(250);
                bool closing = _closing;
                string line;
                while (_lines.TryDequeue(out line))
                {
                    Append(line);
                }

                if (closing)
                {
                    return;
                }

                double silent = Since(Interlocked.Read(ref _beat), Stopwatch.GetTimestamp());
                if (_paused || silent < FrozenSeconds)
                {
                    told = false;
                }
                else if (!told)
                {
                    told = true;
                    Append("NOT RESPONDING for " + Milliseconds((float)silent) + " so far" + Describe() + Recent());
                }
            }
        }

        private void Append(string line)
        {
            DateTime now = DateTime.Now;
            string name = "stalls-" + now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".log";
            string text = now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + line + "\r\n";
            if (!TryAppend(_folder, name, text) && _fallback != null)
            {
                _folder = _fallback;
                _fallback = null;
                TryAppend(_folder, name, text);
            }
        }

        private static bool TryAppend(string folder, string name, string text)
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, name), text);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
