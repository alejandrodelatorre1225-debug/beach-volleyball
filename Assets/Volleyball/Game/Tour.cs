using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using Volleyball.Core;

namespace Volleyball.Game
{
    /// <summary>
    /// Run the finished game with "-tour folder" and it plays itself, measures its speed,
    /// saves pictures and video frames for the project page, then closes.
    /// </summary>
    public partial class VolleyballGame
    {
        const int VideoRate = 30, VideoSeconds = 26;

        void StartTourIfAsked()
        {
            string[] words = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(words, "-tour");
            if (at >= 0 && at + 1 < words.Length) StartCoroutine(Tour(words[at + 1]));
        }

        bool touring;     // the mouse and controllers do nothing during a tour

        IEnumerator Tour(string folder)
        {
            touring = true;
            Directory.CreateDirectory(folder);
            var report = new StringBuilder();
            report.AppendLine($"{SystemInfo.graphicsDeviceName}, {Screen.width} x {Screen.height}");
            Application.targetFrameRate = -1;
            yield return new WaitForSeconds(3);
            yield return Measure("Title, with a match behind it", report);
            yield return Picture(folder, "title");

            menu.PlaySolo();
            for (int i = 0; i < Roster.Players.Length; i++)
            {
                screen.Show(menu);
                yield return new WaitForSeconds(0.7f);
                yield return Picture(folder, "player-" + Roster.Players[menu.Shown].Id);
                menu.Move(1);
            }

            StartMatch(new MatchSetup { Picks = new[] { 1, 0, 2, 4 }, Points = 21 });
            // The computer plays for the person too.
            for (int i = 0; i < 2; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + 40 + i) { Skill = 0.9f });
            foreach (ComputerPlayer computer in computers) computer.Skill = 0.9f;
            yield return new WaitForSeconds(2);
            yield return Measure("Match", report);
            File.WriteAllText(Path.Combine(folder, "speed.txt"), report.ToString());
            for (int i = 0; i < 14; i++)
            {
                yield return new WaitForSeconds(1.3f);
                yield return Picture(folder, "match-" + i.ToString("00"));
            }

            // The longest team name, a two-digit score and a window, to check that the scoreboard fits.
            GameMode mode = setup.Mode;
            var (home, away) = (match.Score[0], match.Score[1]);
            setup.Mode = GameMode.Together;
            (match.Score[0], match.Score[1]) = (10, 12);
            yield return Picture(folder, "score-together");
            int width = Screen.width, height = Screen.height;
            Screen.SetResolution(900, 720, FullScreenMode.Windowed);
            yield return new WaitForSeconds(1);
            yield return Picture(folder, "score-narrow");
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
            yield return new WaitForSeconds(1);
            setup.Mode = mode;
            (match.Score[0], match.Score[1]) = (home, away);

            Pause();
            yield return Picture(folder, "pause");
            Resume();

            Time.captureFramerate = VideoRate;
            for (int i = 0; i < VideoRate * VideoSeconds; i++)
            {
                yield return new WaitForEndOfFrame();
                Texture2D frame = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, "frame-" + i.ToString("0000") + ".jpg"), frame.EncodeToJPG(82));
                Destroy(frame);
            }
            Time.captureFramerate = 0;

            // Try the full screen button both ways, and leave the game in full screen for next time.
            foreach (string name in new[] { "full-screen", "window", "full-screen-again" })
            {
                ChangeWindow();
                yield return new WaitForSeconds(1.5f);
                report.AppendLine($"{name}: {Screen.width} x {Screen.height}, {Screen.fullScreenMode}");
                yield return Picture(folder, name);
            }
            File.WriteAllText(Path.Combine(folder, "speed.txt"), report.ToString());
            Application.Quit();
        }

        static IEnumerator Measure(string what, StringBuilder report)
        {
            const float seconds = 8;
            int frames = 0;
            float start = Time.realtimeSinceStartup, slowest = 0;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
                frames++;
                slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
            }
            report.AppendLine($"{what}: {frames / seconds:0} frames per second, slowest frame {slowest * 1000:0} ms");
        }

        static IEnumerator Picture(string folder, string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), picture.EncodeToJPG(92));
            Destroy(picture);
        }
    }
}
