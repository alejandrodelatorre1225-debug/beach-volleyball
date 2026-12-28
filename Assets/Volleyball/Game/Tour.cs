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

        Mood tourMood = Mood.Relaxed;   // how the player on show feels
        bool touring;     // the mouse and controllers do nothing during a tour

        IEnumerator Tour(string folder)
        {
            touring = true;
            Directory.CreateDirectory(folder);
            var report = new StringBuilder();
            report.AppendLine($"{SystemInfo.graphicsDeviceName}, {Screen.width} x {Screen.height}");
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSeconds(3);
            yield return Measure("Title, with a match behind it", report);
            yield return Picture(folder, "title");

            // The builder, page by page, with players made up for the pictures. Nothing stays saved after a tour.
            CustomPlayer[] made = TourPlayers();
            BuiltPlayers.Save(made[0]);
            BuiltPlayers.LoadAll();
            bool kept = Roster.Find(made[0].Id)?.Custom.Save() == made[0].Save();
            BuiltPlayers.Delete(made[0]);
            BuiltPlayers.LoadAll();
            report.AppendLine($"Saving a built player works: {kept}. Removing them works: {Roster.Find(made[0].Id) == null}");
            Roster.Custom.Clear();
            Roster.Custom.AddRange(made);
            Roster.Refresh();
            menu.ListPlayers();
            for (int i = 0; i < made.Length; i++)
            {
                menu.Build(made[i]);
                menu.Move(-1);
                for (int tab = 0; tab < 5; tab++)
                {
                    screen.Show(menu);
                    yield return new WaitForSeconds(tab == 2 ? 1.5f : 0.8f);
                    if (i == 0 || tab == 2 || tab == 3) yield return Picture(folder, $"builder-{i}-{tab}");
                    menu.Side(1);
                }
                menu.Move(2);
                made[i].Skin = (made[i].Skin + 1) % Palette.Skin.Length;
                string old = shown;
                float before = Time.realtimeSinceStartup, slowest = 0;
                do
                {
                    yield return null;
                    slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
                } while (shown == old && Time.realtimeSinceStartup - before < 5);
                yield return null;
                slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
                report.AppendLine($"Redrawing a built player: {(Time.realtimeSinceStartup - before) * 1000:0} ms, slowest frame {slowest * 1000:0} ms");
                menu.Back();
            }
            screen.Show(menu);
            yield return new WaitForSeconds(0.5f);
            yield return Picture(folder, "my-players");

            menu.PlaySolo();
            for (int i = 0; i < Roster.Players.Length; i++)
            {
                screen.Show(menu);
                yield return new WaitForSeconds(0.7f);
                yield return Picture(folder, "player-" + menu.Shown.ShortName);
                menu.Move(1);
            }

            // The same player from the back, then every celebration.
            screen.Show(menu);
            yield return new WaitForSeconds(0.3f);
            shownTurn = 150;
            yield return null;
            yield return Picture(folder, "turned");
            shownTurn = 0;
            for (int i = 0; i < Skeleton.Celebrations; i++)
            {
                tourMood = Mood.Happy;
                yield return new WaitForSeconds(1.1f);
                yield return Picture(folder, "celebration-" + i);
                tourMood = Mood.Relaxed;
                yield return new WaitForSeconds(0.3f);
            }

            StartMatch(new MatchSetup { Picks = new[] { 6, 7, 8, 9 }, Points = 21 });
            for (int i = 0; i < 2; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + 40 + i) { Skill = 0.9f });
            yield return new WaitForSeconds(2);
            yield return Measure("Match with four built players", report);
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForSeconds(1.3f);
                yield return Picture(folder, "built-match-" + i);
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
            SwitchCamera();
            screen.Show(pause);
            yield return Picture(folder, "pause-side");
            Resume();
            for (int i = 0; i < 10; i++)
            {
                yield return Picture(folder, "side-" + i);
                yield return new WaitForSeconds(1.3f);
            }
            yield return Measure("Match from the side", report);

            // Two people against each other start with the side view.
            StartMatch(new MatchSetup { Mode = GameMode.Versus, Points = 21 });
            for (int i = 0; i < 4; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + 40 + i) { Skill = 0.9f });
            report.AppendLine("Play against a friend opens with the camera at: " + matchCamera.Angle);
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(1.3f);
                yield return Picture(folder, "versus-" + i);
            }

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
                if (name == "full-screen") yield return Measure("Match in full screen", report);
            }
            File.WriteAllText(Path.Combine(folder, "speed.txt"), report.ToString());
            Application.Quit();
        }

        static CustomPlayer[] TourPlayers()
        {
            CustomPlayer Make(string first, string last, int type, Action<CustomPlayer> look)
            {
                var player = new CustomPlayer { FirstName = first, LastName = last };
                player.Become(type);
                look(player);
                return player;
            }
            return new[]
            {
                Make("Jordan", "Reid", 2, p => { p.Skin = 7; p.Hair = HairStyle.Afro; p.Head = HeadStyle.Headband; p.Beard = BeardStyle.Beard; p.Pattern = ShirtPattern.Sash; p.Number = 23; }),
                Make("Quinn", "Silva", 1, p => { p.Woman = true; p.Skin = 4; p.Hair = HairStyle.Ponytail; p.HairColor = 3; p.Head = HeadStyle.Cap; p.Pattern = ShirtPattern.ChestBand; p.Number = 7; p.Face = 4; }),
                Make("Finn", "Walsh", 0, p => { p.Skin = 1; p.Hair = HairStyle.Mohawk; p.HairColor = 5; p.Shirt = ShirtStyle.LongSleeve; p.Shorts = ShortsStyle.Long; p.Pattern = ShirtPattern.Halves; p.Number = 44; p.Face = 6; }),
                Make("Skylar", "Kim", 3, p => { p.Woman = true; p.Skin = 2; p.Hair = HairStyle.Bun; p.HairColor = 0; p.Shirt = ShirtStyle.TShirt; p.Glasses = true; p.Pattern = ShirtPattern.Stripes; p.Number = 10; p.Face = 2; })
            };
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
