using System;
using System.IO;
using System.Threading;
using UnityEngine;

namespace Breach.Core
{
    // Windows loads a program's files piece by piece, when each piece is first needed. From a mechanical
    // disk that has gone to sleep, one such piece in the middle of a fight stops the game while the disk
    // wakes up. Reading everything once at launch leaves it all in memory.
    public static class DiskWarmup
    {
#if !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            string folder = Path.GetDirectoryName(Application.dataPath);
            new Thread(() => ReadAll(folder)) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }
#endif

        // Returns the number of bytes read. A file that cannot be read is skipped: this only saves time.
        public static long ReadAll(string folder)
        {
            long total = 0L;
            byte[] buffer = new byte[1 << 16];
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                try
                {
                    using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            total += read;
                        }
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            return total;
        }
    }
}
