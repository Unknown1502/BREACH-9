using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Breach.EditorTools
{
    // The game as it goes to the booth: one folder that runs on a PC with nothing else installed.
    public static class BreachBuild
    {
        private const string Folder = "Builds/BREACH-9";

        // Licence texts that have to travel with the game, and the names they get beside it.
        private static readonly string[,] Licences =
        {
            { "LICENSE", "BREACH-9.txt" },
            { "Assets/ThirdParty/Quaternius/UniversalBaseCharacters/License_Standard.txt", "Quaternius Universal Base Characters.txt" },
            { "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/License.txt", "Quaternius Universal Animation Library.txt" },
            { "Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt", "Liberation Sans font.txt" }
        };

        [MenuItem("Breach/Build Windows Game")]
        public static void Windows()
        {
            for (int i = 0; i < Licences.GetLength(0); i++)
            {
                if (!File.Exists(Licences[i, 0]))
                {
                    throw new FileNotFoundException("The game cannot be handed out without this licence text", Licences[i, 0]);
                }
            }

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            BuildReport report = BuildPipeline.BuildPlayer(scenes, Folder + "/Breach9.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception("The Windows build failed: " + report.summary.result);
            }

            Directory.CreateDirectory(Folder + "/Licences");
            for (int i = 0; i < Licences.GetLength(0); i++)
            {
                File.Copy(Licences[i, 0], Folder + "/Licences/" + Licences[i, 1], true);
            }

            // Named sizes, because the game otherwise reopens at whatever size it last used on that PC.
            WriteLauncher("Play BREACH-9 (720p).bat", 1280, 720);
            WriteLauncher("Play BREACH-9 (1080p, faster PCs).bat", 1920, 1080);
            Debug.Log("BREACH game built: " + Folder);
        }

        // Says what is wrong instead of failing silently, and never stands in the way of starting.
        private static void WriteLauncher(string name, int width, int height)
        {
            string[] lines =
            {
                "@echo off",
                "setlocal",
                "title BREACH-9",
                "set \"GAME=%~dp0Breach9.exe\"",
                "if not exist \"%GAME%\" goto missing",
                "",
                "rem An open browser takes enough of the graphics chip to make the game stutter.",
                "set \"BROWSER=\"",
                "for %%B in (chrome msedge firefox opera brave) do (",
                "  \"%SystemRoot%\\System32\\tasklist.exe\" /fi \"imagename eq %%B.exe\" /nh 2>nul | \"%SystemRoot%\\System32\\find.exe\" /i \"%%B.exe\" >nul && set \"BROWSER=%%B\"",
                ")",
                "if not defined BROWSER goto play",
                "echo WARNING: a web browser is running: %BROWSER%",
                "echo Close it for a smooth game. Starting anyway in 5 seconds...",
                "\"%SystemRoot%\\System32\\ping.exe\" -n 6 127.0.0.1 >nul",
                "",
                ":play",
                "rem Above normal keeps background programs out of the way. High could hold up sound and graphics drivers.",
                "start \"\" /abovenormal \"%GAME%\" -single-instance -monitor 1 -window-mode borderless -screen-fullscreen 1 -screen-width " +
                    width + " -screen-height " + height,
                "if errorlevel 1 goto failed",
                "exit /b 0",
                "",
                ":missing",
                "echo Breach9.exe is not next to this file. Keep the whole BREACH-9 folder together.",
                "pause",
                "exit /b 1",
                "",
                ":failed",
                "echo Windows could not start the game. Start Breach9.exe by hand and tell the operator.",
                "pause",
                "exit /b 1"
            };
            File.WriteAllText(Folder + "/" + name, string.Join("\r\n", lines) + "\r\n");
        }
    }
}
