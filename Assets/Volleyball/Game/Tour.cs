using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using Volleyball.Core;
using Volleyball.Screens;

namespace Volleyball.Game
{
    /// <summary>
    /// Run the finished game with "-tour folder" and it plays itself, measures its speed,
    /// saves pictures and video frames for the project page, then closes. Add "-places" to look at the courts only, or "-career" for the menu and the career.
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
        bool closing;     // the window was closed with a player not saved yet
        bool touring;     // the mouse and controllers do nothing during a tour

        IEnumerator Tour(string folder)
        {
            touring = true;
            foreach (SoundKind kind in Enum.GetValues(typeof(SoundKind))) menu.Sound[kind] = SoundLevels.Usual;
            FindAnyObjectByType<AudioListener>().gameObject.AddComponent<SoundRecorder>();
            Directory.CreateDirectory(folder);
            var report = new StringBuilder();
            report.AppendLine($"{SystemInfo.graphicsDeviceName}, {Screen.width} x {Screen.height}");
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSeconds(3);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-places") >= 0)
            {
                yield return Places(folder, report);
                Application.Quit();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-moves") >= 0)
            {
                yield return Moves(folder, report);
                Application.Quit();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-close") >= 0)
            {
                yield return Close(folder, report);
                Application.Quit();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-career") >= 0)
            {
                yield return CareerTour(folder, report);
                Application.Quit();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-sound") >= 0)
            {
                yield return Listen(folder);
                Application.Quit();
                yield break;
            }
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
                screen.Show(menu);
                yield return null;
                if (i == 0) yield return Picture(folder, "builder-question");
                menu.Confirm(-1, "Tour");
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

        /// <summary>Every build and head shape in the builder, the question it asks, each serve from both views, and blockers waiting at the net.</summary>
        IEnumerator Moves(string folder, StringBuilder report)
        {
            CustomPlayer star = TourPlayers()[1];
            (star.Head, star.HeightCm) = (HeadStyle.PartyHat, 200);
            menu.Build(star, true);
            menu.Move(-1);
            menu.Side(1);
            foreach (bool woman in new[] { false, true })
                foreach (int build in new[] { -5, 0, 3, 5 })
                {
                    (star.Woman, star.Build) = (woman, build);
                    screen.Show(menu);
                    yield return new WaitForSeconds(1.2f);
                    yield return Picture(folder, $"build-{(woman ? "woman" : "man")}-{build + 5}");
                }
            menu.Side(1);
            (star.Woman, star.Build, star.Head, star.Hair) = (false, 0, HeadStyle.Nothing, HairStyle.Buzz);
            foreach (HeadShape shape in Enum.GetValues(typeof(HeadShape)))
            {
                star.HeadShape = shape;
                screen.Show(menu);
                yield return new WaitForSeconds(1.2f);
                yield return Picture(folder, "head-" + shape);
            }
            menu.Back();
            screen.Show(menu);
            yield return Picture(folder, "question");
            menu.Move(1);
            menu.Confirm(-1, "Tour");
            report.AppendLine($"Not saving forgets the player: {!Roster.Custom.Contains(star)}, back at {menu.Page}");

            foreach (CameraAngle angle in new[] { CameraAngle.Behind, CameraAngle.Side })
                foreach (ServeKind serve in Enum.GetValues(typeof(ServeKind)))
                {
                    StartMatch(new MatchSetup { Picks = new[] { 3, 1, 5, 4 }, Points = 21 });
                    matchCamera.Angle = angle;
                    for (int i = 0; i < 2; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + 40 + i) { Skill = 1, OnlyServe = serve });
                    string name = $"serve-{angle}-{serve}-";
                    yield return new WaitForSeconds(0.9f);
                    yield return Picture(folder, name + "00");
                    while (match.Server.Pose != Core.Pose.ServeLoad && match.Phase == Phase.Serving) yield return null;
                    for (int i = 1; i < (serve == ServeKind.Sky ? 16 : 11); i++)
                    {
                        yield return new WaitForSeconds(i > 8 ? 0.4f : 0.12f);
                        yield return Picture(folder, name + i.ToString("00"));
                    }
                }

            var second = new GameObject("Close camera").AddComponent<Camera>();
            second.CopyFrom(view);
            second.depth = view.depth + 1;
            for (int shot = 0; shot < 6; shot++)
            {
                second.enabled = false;
                Player who = null;
                float until = Time.time + 40;
                while (who == null && Time.time < until)
                {
                    foreach (Player p in match.Players) if (p.Guarding && match.Phase == Phase.Rally && p.GuardLoad > 0.2f) who = p;
                    yield return null;
                }
                if (who == null) break;
                second.enabled = true;
                for (int k = 0; k < 5; k++)
                {
                    float end = Time.time + 0.12f;
                    do
                    {
                        float net = -Court.Side(who.Team);
                        Vector3 at = views[who.Id].Hips + Vector3.up * 0.5f;
                        second.fieldOfView = 34;
                        second.transform.position = at + new Vector3(shot % 2 == 0 ? 3.6f : -3.6f, 0.4f, net * 2.2f);
                        second.transform.LookAt(at);
                        yield return null;
                    } while (Time.time < end);
                    yield return Picture(folder, $"blocker-{shot}-{k}");
                }
                yield return new WaitForSeconds(1);
            }
            File.WriteAllText(Path.Combine(folder, "speed.txt"), report.ToString());
        }

        /// <summary>Films faces from close by and running players from beside them, with the original players and then built ones.</summary>
        IEnumerator Close(string folder, StringBuilder report)
        {
            CustomPlayer[] made = TourPlayers();
            Roster.Custom.Clear();
            Roster.Custom.AddRange(made);
            Roster.Refresh();
            menu.ListPlayers();
            var second = new GameObject("Close camera").AddComponent<Camera>();
            second.enabled = false;
            int[][] teams = { new[] { 1, 0, 2, 4 }, new[] { 3, 5, 0, 1 }, new[] { 6, 7, 8, 9 } };
            for (int t = 0; t < teams.Length; t++)
            {
                StartMatch(new MatchSetup { Picks = teams[t], Points = 21 });
                for (int i = 0; i < 2; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + 40 + i) { Skill = 0.9f });
                yield return new WaitForSeconds(2);
                yield return Measure("Match " + t, report);
                second.CopyFrom(view);
                second.depth = view.depth + 1;
                second.enabled = true;
                for (int shot = 0; shot < 20; shot++)
                {
                    // Faces first, then the whole body from the side, twice each with a short time between.
                    int who = shot % 4;
                    bool face = shot < 12;
                    if (shot >= 8 && shot < 12)
                    {
                        float until = Time.time + 25;
                        while (Time.time < until && match.Phase != Phase.PointOver) yield return null;
                        yield return new WaitForSeconds(0.6f);
                    }
                    else if (!face)
                    {
                        float until = Time.time + 12;
                        while (Time.time < until && (match.Players[who].Velocity.Length() < 2.5f || match.Players[who].Airborne)) yield return null;
                    }
                    for (int k = 0; k < (face ? 1 : 5); k++)
                    {
                        PlayerView one = views[who];
                        float end = Time.time + (face ? 0.5f : 0.06f);
                        do
                        {
                            Vector3 ahead = one.HeadFaces;
                            ahead.y = 0;
                            ahead = ahead.normalized;
                            Vector3 side = Vector3.Cross(Vector3.up, ahead), at = face ? one.Head + Vector3.up * 0.08f : one.Hips;
                            second.fieldOfView = face ? 17 : 34;
                            second.transform.position = face ? at + ahead * 1.5f + side * (shot % 2 == 0 ? 0.5f : -0.4f) : at + side * 4 + ahead * 0.8f;
                            second.transform.LookAt(at);
                            yield return null;
                        } while (Time.time < end);
                        yield return Picture(folder, face ? $"close-{t}-{shot:00}" : $"body-{t}-{shot:00}-{k}");
                    }
                }
                second.enabled = false;
            }
            File.WriteAllText(Path.Combine(folder, "speed.txt"), report.ToString());
        }

        /// <summary>Every page made of tiles, a career from start to end, and every hat and jersey it unlocks.</summary>
        IEnumerator CareerTour(string folder, StringBuilder report)
        {
            IEnumerator Page(string name, float wait = 0.6f)
            {
                screen.Show(menu);
                yield return new WaitForSeconds(wait);
                yield return Picture(folder, name);
            }
            foreach (MenuPage page in new[] { MenuPage.Title, MenuPage.Play, MenuPage.Controllers, MenuPage.Options })
            {
                menu.Open(page);
                yield return Page("menu-" + page);
            }
            string before = BuiltPlayers.LoadCareer();
            menu.LoadCareer("");
            menu.Open(MenuPage.Career);
            yield return Page("career-start");
            CustomPlayer star = TourPlayers()[0];
            menu.Career.Begin(star);
            star = menu.Career.Player;
            star.SpendRest();
            string text = menu.Career.Save();
            menu.LoadCareer(text);
            report.AppendLine("A saved career reads back the same: " + (menu.Career.Save() == text));
            menu.Open(MenuPage.Career);
            yield return Page("career-0", 3);

            // Play the first level nearly to its end, with the computer helping.
            menu.Confirm(-1, "Tour");
            for (int i = 0; i < 2; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + 40 + i) { Skill = 1 });
            match.Score[0] = setup.Points - 1;
            yield return new WaitForSeconds(4);
            yield return Picture(folder, "career-match");
            float until = Time.time + 180;
            while (Time.time < until && state != State.Menu) yield return null;
            yield return Page("career-result", 1);
            report.AppendLine($"First level: {match.Score[0]} to {match.Score[1]}, levels beaten {menu.Career.Beaten}");

            foreach (CareerLevel level in Career.Levels) menu.Career.Win(level);
            menu.Career.Player.SpendRest();
            Roster.Refresh();
            menu.Open(MenuPage.Career);
            yield return Page("career-end", 4);
            report.AppendLine($"After every level: {menu.Career.Player.Overall} overall");

            // One player for every hat, with a jersey each, from the front and the back.
            menu.Build(menu.Career.Player);
            menu.Move(-1);
            for (int i = 0; i < 3; i++) menu.Side(1);
            HeadStyle[] hats = { HeadStyle.PartyHat, HeadStyle.Propeller, HeadStyle.ChefHat, HeadStyle.Shark, HeadStyle.Viking, HeadStyle.Crown };
            ShirtPattern[] patterns = { ShirtPattern.Tiger, ShirtPattern.Checks, ShirtPattern.Leopard, ShirtPattern.Lightning, ShirtPattern.Lava, ShirtPattern.Tiger };
            for (int i = 0; i < hats.Length; i++)
            {
                (menu.Career.Player.Head, menu.Career.Player.Pattern) = (hats[i], patterns[i]);
                shownTurn = 0;
                yield return Page("hat-" + hats[i], 1.5f);
                shownTurn = 150;
                yield return Page("hat-" + hats[i] + "-back", 0.3f);
            }
            shownTurn = 0;
            menu.Back();
            menu.Confirm(-1, "Tour");
            File.WriteAllText(Path.Combine(folder, "speed.txt"), report.ToString());

            // The last level, and clean pictures of two courts for the menu's own tiles.
            CustomPlayer[] made = TourPlayers();
            for (int i = 0; i < made.Length; i++) (made[i].Head, made[i].Pattern) = (hats[i + 2], patterns[i + 1]);
            Roster.Custom.Clear();
            Roster.Custom.AddRange(made);
            Roster.Refresh();
            foreach (Place kind in new[] { Place.Volcano, Place.Beach })
            {
                StartMatch(new MatchSetup { Picks = kind == Place.Volcano ? new[] { 6, 7, 8, 9 } : new[] { 1, 0, 2, 4 }, Points = 21, Place = kind });
                for (int i = 0; i < 2; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + 40 + i) { Skill = 0.9f });
                yield return new WaitForSeconds(2);
                yield return Measure("Match on " + kind, report);
                for (int i = 0; i < 3; i++)
                {
                    yield return new WaitForSeconds(1.7f);
                    yield return Picture(folder, $"{kind}-{i}");
                }
                hud = null;
                for (int i = 0; i < 12; i++)
                {
                    if (i == 6) SwitchCamera();
                    yield return new WaitForSeconds(1.1f);
                    yield return Picture(folder, $"{kind}-clean-{i:00}");
                }
            }
            menu.LoadCareer(before);
            report.AppendLine("The saved career on this computer is unchanged: " + (BuiltPlayers.LoadCareer() == before));
            File.WriteAllText(Path.Combine(folder, "speed.txt"), report.ToString());
        }

        /// <summary>Records the menu, a match on every court and the pause menu, and notes when each part starts.</summary>
        IEnumerator Listen(string folder)
        {
            var recorder = FindAnyObjectByType<SoundRecorder>();
            var notes = new StringBuilder();
            void Note(string what) => notes.AppendLine($"{recorder.Length:0.00} {what}");
            Note("title");
            yield return new WaitForSeconds(12);
            menu.Open(MenuPage.Sound);
            screen.Show(menu);
            yield return Picture(folder, "sound");
            menu.OpenTitle();
            foreach (Place kind in Enum.GetValues(typeof(Place)))
            {
                StartMatch(new MatchSetup { Picks = new[] { 1, 0, 2, 4 }, Points = 21, Place = kind });
                for (int i = 0; i < 2; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + 40 + i) { Skill = 0.9f });
                Note("match " + kind);
                Phase before = match.Phase;
                float until = Time.time + 40;
                while (Time.time < until)
                {
                    if (match.Phase != before) Note((before = match.Phase).ToString());
                    yield return null;
                }
            }
            Pause();
            Note("paused");
            yield return Picture(folder, "pause");
            pause.OpenSound();
            screen.Show(pause);
            yield return new WaitForSeconds(5);
            yield return Picture(folder, "pause-sound");
            pause.Side(-7);
            Note("music off");
            yield return new WaitForSeconds(4);
            Note("end");
            recorder.Save(Path.Combine(folder, "sound.wav"));
            File.WriteAllText(Path.Combine(folder, "sound.txt"), notes.ToString());
        }

        /// <summary>A player the tour is telling to dive, or -1.</summary>
        int tourDive = -1;

        /// <summary>Every court from both cameras, in the menu, and from a few spots nobody sees in a match.</summary>
        IEnumerator Places(string folder, StringBuilder report)
        {
            var clock = new System.Diagnostics.Stopwatch();
            for (int kind = 0; kind < MatchSetup.PlaceNames.Length; kind++)
            {
                string name = ((Place)kind).ToString();
                menu.PlaySolo();
                for (int i = 0; i < 4; i++) menu.Confirm(-1, "Tour");
                menu.Setup.Place = (Place)kind;
                screen.Show(menu);
                clock.Restart();
                float slowest = 0;
                do
                {
                    yield return null;
                    slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
                } while (place.Kind != (Place)kind && clock.Elapsed.TotalSeconds < 20);
                long ready = clock.ElapsedMilliseconds;
                float after = 0;
                for (int i = 0; i < 45; i++)
                {
                    after = Mathf.Max(after, Time.unscaledDeltaTime);
                    yield return null;
                }
                report.AppendLine($"{name}: ready after {ready} ms, slowest frame {slowest * 1000:0} ms before and {after * 1000:0} ms after it appeared");
                yield return Picture(folder, name + "-menu");

                StartMatch(new MatchSetup { Picks = new[] { 1, 0, 2, 4 }, Points = 21, Place = (Place)kind });
                for (int i = 0; i < 2; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + 40 + i) { Skill = 0.9f });
                yield return new WaitForSeconds(2);
                foreach (string angle in new[] { "behind", "side" })
                {
                    if (matchCamera.Angle.ToString().ToLowerInvariant() != angle) SwitchCamera();
                    yield return new WaitForSeconds(1);
                    yield return Measure($"{name} from {(angle == "side" ? "the side" : "behind")}", report);
                    for (int i = 0; i < 3; i++)
                    {
                        yield return new WaitForSeconds(1.7f);
                        yield return Picture(folder, $"{name}-{angle}-{i}");
                    }
                }
                // Catch the sand in the air during a dive.
                float until = Time.time + 25;
                while (Time.time < until && match.Phase != Phase.Rally) yield return null;
                yield return new WaitForSeconds(1);
                until = Time.time + 5;
                tourDive = 1;
                while (Time.time < until && !match.Players[1].IsDiving) yield return null;
                tourDive = -1;
                for (int i = 0; i < 4; i++)
                {
                    yield return new WaitForSeconds(0.12f);
                    yield return Picture(folder, $"{name}-dive-{i}");
                }
                Vector3[] spots = { new Vector3(4, 1.7f, -6), new Vector3(-6, 2, 4), new Vector3(9, 1.6f, -9), new Vector3(0, 1.7f, -7) };
                Vector3[] looks = { new Vector3(-12, 2.2f, 10), new Vector3(4, 2.5f, 30), new Vector3(20, 3, -20), new Vector3(0, 1.8f, 10) };
                for (int i = 0; i < spots.Length; i++)
                {
                    lookFrom = spots[i];
                    lookTo = looks[i];
                    yield return null;
                    yield return Picture(folder, $"{name}-look-{i}");
                }
                lookFrom = null;
                // The side view at full size is the most the graphics card has to do.
                int width = Screen.width, height = Screen.height;
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                yield return new WaitForSeconds(1.5f);
                yield return Measure($"{name} from the side in full screen, {Screen.width} x {Screen.height}", report);
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
                yield return new WaitForSeconds(1);
                File.WriteAllText(Path.Combine(folder, "speed.txt"), report.ToString());
                OpenTitle();
            }
        }

        Vector3? lookFrom;      // where the camera stands for a picture, instead of its usual spot
        Vector3 lookTo;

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
