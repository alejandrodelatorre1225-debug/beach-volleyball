using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Volleyball.Core;
using Volleyball.Screens;
using Touch = Volleyball.Core.Touch;

namespace Volleyball.Game
{
    /// <summary>Starts by itself when you press Play in any scene. Runs the menus, the match and the pause screen.</summary>
    public partial class VolleyballGame : MonoBehaviour
    {
        enum State { Menu, Playing, Paused }

        const int MaxTicksPerFrame = 12;
        const float DemoSkill = 0.7f;
        static readonly System.Numerics.Vector3 ShowSpot = new System.Numerics.Vector3(0, 0, -4.6f);

        /// <summary>One person in the match: the controller they hold, and the players they look after.</summary>
        class Person
        {
            public HumanTeam Team;
            public int Controller;      // -1 means any controller
            public Color Color;
        }

        readonly Controllers controllers = new Controllers();
        readonly PlayerInput[] inputs = new PlayerInput[4];
        readonly List<Person> people = new List<Person>();
        readonly List<ComputerPlayer> computers = new List<ComputerPlayer>();
        readonly GameMenu menu = new GameMenu();
        PauseScreen pause;
        readonly PadState[] pads = new PadState[2];
        State state = State.Menu;
        MatchSetup setup;
        Match match;
        MatchStats stats;
        PlayerView[] views;
        PlayerView shownView;
        Player shownPlayer;
        string shown;           // which player stands on the court in the menus, and in which colours
        float shownTurn;        // how far someone has turned them, in degrees
        string turned;          // whose turn that is
        Task<List<BuiltPlayers.Part>> preparing;
        string preparingKey;
        Vector3 showFrom, showAt;
        Hud hud;
        ScreenView screen;
        Sounds sounds;
        PlaceView place;
        CourtView court;
        SandKicks sand;
        ColorAdjustments colors;
        Camera view;
        Transform ball, ballShadow, landing;
        readonly Transform[] aims = new Transform[2];
        readonly Material[] aimMaterials = new Material[2];
        float owedTime;
        MatchCamera matchCamera = new MatchCamera();
        bool demo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch() => new GameObject("Volleyball Game").AddComponent<VolleyballGame>();

        void Awake()
        {
            // The game brings its own camera and sun, so turn off the ones in the starter scene.
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root != gameObject && (root.GetComponent<Camera>() != null || root.GetComponent<Light>() != null))
                    root.SetActive(false);

            // One picture for each time the screen refreshes. Anything else makes movement stutter.
            QualitySettings.vSyncCount = 1;
            BuildCamera();
            pause = new PauseScreen(menu.Sound);
            foreach (SoundKind kind in Enum.GetValues(typeof(SoundKind)))
                menu.Sound[kind] = PlayerPrefs.GetInt("Sound." + kind, SoundLevels.Usual);
            menu.Sound.Changed += kind => { if (!touring) PlayerPrefs.SetInt("Sound." + kind, menu.Sound[kind]); };
            sounds = new Sounds(gameObject, menu.Sound);
            court = new CourtView(transform);
            sand = new SandKicks(transform);
            place = new PlaceView(transform);
            place.Changed += UsePlace;
            menu.Setup.Place = (Place)Mathf.Clamp(PlayerPrefs.GetInt(PlaceKey, 0), 0, MatchSetup.PlaceNames.Length - 1);
            place.Show(menu.Setup.Place);
            place.Finish();
            BuildBall();
            screen = new ScreenView(transform);
            BuiltPlayers.LoadAll();
            menu.LoadCareer(BuiltPlayers.LoadCareer());
            menu.CareerChanged += () => { if (!touring) BuiltPlayers.SaveCareer(menu.Career.Save()); };
            menu.Saved += player => { if (!touring) BuiltPlayers.Save(player); };
            menu.Removed += player => { if (!touring) BuiltPlayers.Delete(player); };
            menu.Started += StartMatch;
            menu.PhoneOpened += OpenPhones;
            menu.Quit += Quit;
            menu.WindowChanged += ChangeWindow;
            controllers.Left += LoseController;
            OpenTitle();
            Application.wantsToQuit += MayQuit;
            StartTourIfAsked();
        }

        void OnDestroy()
        {
            Application.wantsToQuit -= MayQuit;
            controllers.Dispose();
        }

        /// <summary>Closing the window in the middle of building asks whether to save. Closing it again means no.</summary>
        bool MayQuit()
        {
            if (touring || state != State.Menu || menu.Page != MenuPage.Builder || menu.Builder.Asking || !menu.Builder.Unsaved) return true;
            menu.Builder.Ask();
            closing = true;
            screen.Show(menu);
            return false;
        }

        // ---------------------------------------------------------------- starting matches

        /// <summary>The title has the computer playing itself behind it.</summary>
        void OpenTitle()
        {
            if (!demo) StartDemo();
            menu.OpenTitle();
            OpenMenu();
        }

        void OpenMenu()
        {
            state = State.Menu;
            menu.Device = controllers.Device;
            screen.Show(menu);
        }

        void StartDemo()
        {
            demo = true;
            setup = new MatchSetup { Place = menu.Setup.Place };
            matchCamera.Angle = CameraAngle.Behind;
            Build(0);
            for (int i = 0; i < 4; i++) computers.Add(new ComputerPlayer(match, match.Players[i], Seed + i) { Skill = DemoSkill });
        }

        void StartMatch(MatchSetup chosen)
        {
            demo = false;
            setup = chosen;
            if (!touring && chosen.Level == null) PlayerPrefs.SetInt(PlaceKey, (int)chosen.Place);
            place.Show(chosen.Place);
            place.Finish();
            matchCamera.Angle = touring ? MatchCamera.UsualFor(chosen.Mode) : (CameraAngle)PlayerPrefs.GetInt(AngleKey, (int)MatchCamera.UsualFor(chosen.Mode));
            Build(chosen.Points);
            int First(int person) => person < menu.People.Count ? menu.People[person].id : -1;
            switch (chosen.Mode)
            {
                case GameMode.Solo:
                    onePlayer = !touring && PlayerPrefs.GetInt(OnePlayerKey, 0) == 1;
                    AddPerson(new HumanTeam(match, 0, Seed) { OnePlayer = onePlayer, Own = chosen.Level != null ? match.Players[0] : null }, -1);
                    break;
                case GameMode.Together:
                    AddPerson(new HumanTeam(match, 0, Seed, match.Players[0]), First(0));
                    AddPerson(new HumanTeam(match, 0, Seed + 9, match.Players[1]), First(1));
                    break;
                default:
                    AddPerson(new HumanTeam(match, 0, Seed), First(0));
                    AddPerson(new HumanTeam(match, 1, Seed + 9), First(1));
                    break;
            }
            if (chosen.Mode != GameMode.Versus)
                for (int i = 0; i < 2; i++)
                    computers.Add(new ComputerPlayer(match, match.TeamPlayer(1, i), Seed + 20 + i) { Skill = chosen.ComputerSkill });

            var teams = new HumanTeam[people.Count];
            for (int i = 0; i < teams.Length; i++) teams[i] = people[i].Team;
            hud = new Hud(match, setup, teams, view);
            match.Touched += e =>
                sounds.Hit(e.Touch == Touch.Spike ? 1f : e.Touch == Touch.Serve || e.Touch == Touch.Block ? 0.75f : 0.2f);
            match.PointEnded += () => sounds.Whistle();
            match.MatchEnded += () =>
            {
                menu.OpenResult(match, stats);
                OpenMenu();
            };
            controllers.ClearPresses();
            screen.Hide();
            state = State.Playing;
        }

        /// <summary>Each kind of match remembers the view that was last picked for it.</summary>
        string AngleKey => "Camera." + setup.Mode;

        void SwitchCamera()
        {
            matchCamera.Angle = matchCamera.Angle == CameraAngle.Side ? CameraAngle.Behind : CameraAngle.Side;
            pause.SideCamera = matchCamera.Angle == CameraAngle.Side;
            if (!touring) PlayerPrefs.SetInt(AngleKey, (int)matchCamera.Angle);
        }

        const string PlaceKey = "Court", OnePlayerKey = "OnePlayer";
        bool onePlayer;

        /// <summary>The next match starts with the same choice between one player and both.</summary>
        void RememberMode()
        {
            if (demo || touring || setup.Mode != GameMode.Solo || people.Count == 0 || people[0].Team.OnePlayer == onePlayer) return;
            onePlayer = !onePlayer;
            PlayerPrefs.SetInt(OnePlayerKey, onePlayer ? 1 : 0);
        }

        /// <summary>Every place has its own light, so the colors of the picture and the court change with it.</summary>
        void UsePlace()
        {
            court.Paint(place.Scenery);
            sand.Color = PlaceView.Of(place.Scenery.Dust);
            sounds.Surround(place.Kind);
            colors.postExposure.Override(place.Scenery.Exposure);
            colors.contrast.Override(place.Scenery.Contrast);
            colors.saturation.Override(place.Scenery.Saturation);
        }

        static int Seed => Environment.TickCount;

        void Build(int points)
        {
            match = new Match(setup.Stats(), Seed, points);
            stats = new MatchStats(match);
            people.Clear();
            computers.Clear();
            owedTime = 0;
            if (views != null) foreach (PlayerView old in views) old.Remove();
            views = new PlayerView[4];
            // All four are worked out at the same time.
            var built = new Task<List<BuiltPlayers.Part>>[4];
            for (int i = 0; i < 4; i++)
                if (setup.Card(i).Custom != null) built[i] = BuiltPlayers.Prepare(setup.Card(i).Custom, TeamColor(i / 2));
            // Every match starts at another place in the list of celebrations.
            int celebration = UnityEngine.Random.Range(0, Skeleton.Celebrations);
            for (int i = 0; i < 4; i++)
                views[i] = new PlayerView(match.Players[i], transform, TeamColor(i / 2), built[i]?.Result) { FirstCelebration = celebration };
        }

        static Color TeamColor(int team) => team == 0 ? GameColors.Home : GameColors.Away;

        void AddPerson(HumanTeam team, int controller)
        {
            Color color = people.Count == 0 ? GameColors.FirstPerson : GameColors.SecondPerson;
            people.Add(new Person { Team = team, Controller = controller, Color = color });
            controllers.Tell(controller, "Player " + people.Count, color);
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            MenuInput press = controllers.Read();
            if (touring) press = default;
            if (press.Window) ChangeWindow();
            ShowWindowMode();
            switch (state)
            {
                case State.Menu:
                    UpdateMenu(press);
                    if (demo) Simulate();
                    controllers.ClearPresses();
                    break;
                case State.Paused:
                    UpdatePause(press);
                    break;
                default:
                    if (press.Pause) Pause();
                    else Simulate();
                    break;
            }
        }

        void Simulate()
        {
            for (int i = 0; i < people.Count; i++)
            {
                pads[i] = people[i].Controller < 0 ? controllers.Everyone() : controllers.Get(people[i].Controller);
                pads[i].Stick = matchCamera.ToCourt(pads[i].Stick);
            }

            owedTime = Mathf.Min(owedTime + Time.deltaTime, MaxTicksPerFrame * Match.TickSeconds);
            while (owedTime >= Match.TickSeconds && match.Phase != Phase.MatchOver)
            {
                owedTime -= Match.TickSeconds;
                for (int i = 0; i < people.Count; i++) people[i].Team.Apply(pads[i], inputs);
                foreach (ComputerPlayer computer in computers) inputs[computer.Player.Id] = computer.Think();
                if (tourDive >= 0) inputs[tourDive].DivePressed = true;
                match.Step(inputs);
                controllers.ClearPresses();
                for (int i = 0; i < people.Count; i++)
                    pads[i].PassPressed = pads[i].SwitchPressed = pads[i].ModePressed = pads[i].DivePressed = false;
                for (int i = 0; i < people.Count; i++) pads[i].NextServe = 0;
            }
        }

        void UpdateMenu(MenuInput press)
        {
            MenuPage page = menu.Page;
            bool typing = page == MenuPage.Builder && menu.Builder.Typing;
            string typed = controllers.TakeTyped();
            if (typing)
            {
                foreach (char letter in typed)
                    if (letter == '\b') menu.Builder.Erase();
                    else menu.Builder.Type(letter);
                // Letters are also menu keys, so only Enter, Escape, a click and another controller's buttons do anything.
                bool letters = typed.Length > 0 && typed != "\r" && typed != "\n" && typed != "\u001b";
                bool finished = press.Click || !letters && (press.Confirm || press.Back);
                if (finished) menu.Builder.StopTyping();
                if (finished || letters) screen.Show(menu);
                return;
            }
            place.Show(menu.ShownPlace);
            // The near side of the player goes the way the stick goes.
            shownTurn = Mathf.Repeat(shownTurn - press.Turn * 170 * Time.deltaTime, 360);
            controllers.Repeats = page == MenuPage.Builder;
            Device device = menu.Device;
            int phones = menu.PhonesConnected;
            bool changed = press.Vertical != 0 || press.Horizontal != 0 || press.Confirm || press.Back;
            // On the controls page, the tabs decide which controller is shown.
            if (page != MenuPage.Controls) menu.Device = controllers.Device;
            menu.PhonesConnected = controllers.PhoneCount;

            if (press.Vertical != 0) menu.Move(press.Vertical);
            if (press.Horizontal != 0) menu.Side(press.Horizontal);
            if (press.MouseMoved || press.Click)
            {
                Vector2 mouse = screen.ToPage(press.Mouse);
                bool onItem = menu.Point(mouse.x, mouse.y);
                changed |= onItem || press.Click;
                if (press.Click && onItem)
                {
                    menu.Confirm(-1, "Mouse", true);
                    if (state != State.Menu) return;
                }
            }
            if (press.Confirm) menu.Confirm(press.Person, press.PersonName);
            else if (press.Back) menu.Back();
            if (state != State.Menu) return;

            // The window was being closed when the builder asked whether to save.
            if (closing && !(page == MenuPage.Builder && menu.Builder.Asking))
            {
                closing = false;
                if (menu.Page != MenuPage.Builder) Quit();
            }

            // Leaving a finished match starts the background match again.
            if (menu.Page != MenuPage.Result && menu.Page != MenuPage.Pick && menu.Page != MenuPage.Settings && !demo) StartDemo();
            if (changed || device != menu.Device || phones != menu.PhonesConnected) screen.Show(menu);
        }

        void OpenPhones()
        {
            menu.PhoneProblem = null;
            try
            {
                menu.PhoneAddress = controllers.OpenToPhones();
            }
            catch (Exception e) when (e is InvalidOperationException || e is System.Net.Sockets.SocketException)
            {
                menu.PhoneAddress = null;
                menu.PhoneProblem = "Phones can't connect right now. " + e.Message;
            }
        }

        void LoseController(int id)
        {
            menu.Drop(id);
            if (state == State.Menu) screen.Show(menu);
            // Don't let the rally go on without someone.
            else if (state == State.Playing && people.Exists(p => p.Controller == id || p.Controller < 0 && controllers.LastUsed == id)) Pause();
        }

        /// <summary>Goes between full screen and a window that can be moved and resized. Unity remembers it for next time.</summary>
        static void ChangeWindow()
        {
            int width = Display.main.systemWidth, height = Display.main.systemHeight;
            if (Screen.fullScreen) Screen.SetResolution(width * 3 / 4, height * 3 / 4, FullScreenMode.Windowed);
            else Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
        }

        /// <summary>Keeps the full screen buttons right, however it was changed.</summary>
        void ShowWindowMode()
        {
            if (menu.FullScreen == Screen.fullScreen && pause.FullScreen == Screen.fullScreen) return;
            menu.FullScreen = pause.FullScreen = Screen.fullScreen;
            if (state == State.Menu) screen.Show(menu);
            else if (state == State.Paused) screen.Show(pause);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------------------------------------------------------- pausing

        void Pause()
        {
            state = State.Paused;
            pause.OnePlayer = people[0].Team.OnePlayer;
            pause.OwnName = setup.Level != null ? setup.Card(0).ShortName : null;
            pause.SideCamera = matchCamera.Angle == CameraAngle.Side;
            pause.Score = $"{Tidy(setup.HomeName)} {match.Score[0]}, {Tidy(setup.AwayName)} {match.Score[1]}";
            pause.Open(controllers.Device, setup.Mode == GameMode.Solo);
            screen.Show(pause);
        }

        static string Tidy(string name) => name == "CPU" ? name : name.Substring(0, 1) + name.Substring(1).ToLowerInvariant();

        void Resume()
        {
            owedTime = 0;
            ReconnectPeople();
            controllers.ClearPresses();     // the button that closed the menu shouldn't also play the ball
            screen.Hide();
            state = State.Playing;
        }

        /// <summary>A phone or controller that dropped out and came back has a new number, so give it to whoever lost theirs.</summary>
        void ReconnectPeople()
        {
            for (int i = 0; i < people.Count; i++)
            {
                Person person = people[i];
                if (person.Controller < 0 || controllers.Has(person.Controller)) continue;
                int free = controllers.FindFree(id => people.Exists(p => p.Controller == id));
                if (free < 0) continue;
                person.Controller = free;
                if (i < menu.People.Count) menu.People[i] = (free, menu.People[i].name);     // for a rematch
                controllers.Tell(free, "Player " + (i + 1), person.Color);
            }
        }

        void UpdatePause(MenuInput press)
        {
            if ((press.Back || press.Pause) && pause.SoundOpen)
            {
                pause.CloseSound();
                screen.Show(pause);
                return;
            }
            if (press.Pause || press.Back)
            {
                Resume();
                return;
            }
            bool changed = press.Vertical != 0 || press.Horizontal != 0;
            if (press.Vertical != 0) pause.Move(press.Vertical);
            if (press.Horizontal != 0) pause.Side(press.Horizontal);

            bool confirm = press.Confirm;
            if (press.MouseMoved || press.Click)
            {
                Vector2 mouse = screen.ToPage(press.Mouse);
                int before = pause.Selected;
                bool onItem = pause.Point(mouse.x, mouse.y);
                changed |= before != pause.Selected;
                if (press.Click)
                {
                    confirm |= onItem;
                    Device? tab = pause.TabAt(mouse.x, mouse.y);
                    if (tab.HasValue)
                    {
                        pause.Show(tab.Value);
                        changed = true;
                    }
                }
            }

            if (confirm && pause.SoundOpen)
            {
                pause.ConfirmSound(press.Click);
                changed = true;
            }
            else if (confirm)
            {
                switch (pause.Choose())
                {
                    case PauseChoice.Resume:
                        Resume();
                        return;
                    case PauseChoice.Restart:
                        StartMatch(setup);
                        return;
                    case PauseChoice.Leave:
                        OpenTitle();
                        controllers.ClearPresses();
                        return;
                    case PauseChoice.Camera:
                        SwitchCamera();
                        changed = true;
                        break;
                    case PauseChoice.Sound:
                        pause.OpenSound();
                        changed = true;
                        break;
                    case PauseChoice.Window:
                        ChangeWindow();
                        break;
                    case PauseChoice.SwitchMode:
                        people[0].Team.OnePlayer = pause.OnePlayer = !pause.OnePlayer;
                        changed = true;
                        break;
                }
            }
            if (changed) screen.Show(pause);
        }

        // ---------------------------------------------------------------- drawing

        void LateUpdate()
        {
            float step = state == State.Paused ? 0 : Time.deltaTime;
            RememberMode();
            place.Update();
            sounds.SetTime(state == State.Menu ? MusicTime.Menu : state == State.Paused ? MusicTime.Paused
                : match.Phase == Phase.Rally ? MusicTime.Rally : MusicTime.BetweenPoints);
            sounds.Update();
            UpdateShownPlayer();
            bool showing = shownView != null;
            // The match moves in steps, and pictures come at other times. Drawing the moment in between keeps movement even.
            float behind = Mathf.Max(0, Match.TickSeconds - owedTime);
            System.Numerics.Vector3 ballNow = match.BallAt(behind);
            foreach (Player p in match.Players)
            {
                views[p.Id].Visible = !showing;
                if (!showing) views[p.Id].Update(ballNow, MarkOf(p), step, MoodOf(p), behind);
            }

            if (!showing && step > 0) sand.Update(match);

            Vector3 at = ballNow.ToUnity();
            Vector3 speed = match.Ball.Velocity.ToUnity();
            ball.gameObject.SetActive(!showing);
            ballShadow.gameObject.SetActive(!showing);
            ball.position = at;
            if (step > 0) ball.Rotate(new Vector3(speed.z, 0, -speed.x) * (40 * step), Space.World);
            ballShadow.position = new Vector3(at.x, 0.014f, at.z);

            float t = match.Ball.TimeToFallTo(Ball.Radius);
            bool showLanding = !demo && !showing && match.Phase == Phase.Rally && !float.IsNaN(t) && t > 0;
            landing.gameObject.SetActive(showLanding);
            if (showLanding)
            {
                Vector3 spot = match.Ball.At(t).ToUnity();
                landing.position = new Vector3(spot.x, 0.02f, spot.z);
                landing.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.3f, Mathf.Clamp01(t / 1.5f));
            }

            for (int i = 0; i < aims.Length; i++)
            {
                bool aiming = !showing && i < people.Count && people[i].Team.Aiming;
                aims[i].gameObject.SetActive(aiming);
                if (!aiming) continue;
                Vector3 spot = people[i].Team.AimSpot.ToUnity();
                aims[i].position = new Vector3(spot.x, 0.03f, spot.z);
                aimMaterials[i].color = people[i].Team.Shot != HitKind.Hard ? new Color(0.2f, 0.75f, 1f) : new Color(1f, 0.25f, 0.15f);
            }
            if (showing) return;

            matchCamera.Update(match, step);
            view.transform.position = matchCamera.Position.ToUnity();
            view.transform.LookAt(matchCamera.LookAt.ToUnity());
            if (lookFrom == null) return;
            view.transform.position = lookFrom.Value;
            view.transform.LookAt(lookTo);
        }

        Mood MoodOf(Player p)
        {
            if (match.Phase != Phase.PointOver && match.Phase != Phase.MatchOver) return Mood.Playing;
            return match.PointWinner == p.Team ? Mood.Happy : Mood.Sad;
        }

        Color? MarkOf(Player p)
        {
            foreach (Person person in people)
                if (person.Team.Active == p) return person.Color;
            return null;
        }

        /// <summary>While someone is choosing a player, that player stands on the court and looks at the camera.</summary>
        void UpdateShownPlayer()
        {
            PlayerCard want = state == State.Menu ? menu.Shown : null;
            bool building = want != null && menu.Page == MenuPage.Builder;
            string key = want == null ? null : want.Id + menu.ShownTeam + (want.Custom == null ? "" : want.Custom.Looks);
            bool arriving = shown == null;
            if (key != shown)
            {
                // While a built player is worked out, the one before stays, so holding a button down stays smooth.
                if (want?.Custom != null && preparing == null)
                {
                    preparing = BuiltPlayers.Prepare(want.Custom, TeamColor(menu.ShownTeam));
                    preparingKey = key;
                }
                bool finished = preparing != null && preparing.IsCompleted;
                if (want?.Custom == null || finished && (preparingKey == key || building))
                {
                    shownView?.Remove();
                    shownView = null;
                    shown = want?.Custom == null ? key : preparingKey;
                    if (want != null)
                    {
                        shownPlayer = new Player(0, 1, want.Stats) { Position = ShowSpot };
                        shownView = new PlayerView(shownPlayer, transform, TeamColor(menu.ShownTeam), want.Custom == null ? null : preparing.Result);
                    }
                }
                if (want?.Custom == null || finished) preparing = null;
            }
            else preparing = null;
            if (want == null) turned = null;
            if (shownView == null) return;

            // The builder moves in for the face. The player only turns when someone turns them.
            bool close = building && menu.Builder.CloseUp;
            if (turned != want.Id)
            {
                turned = want.Id;
                shownTurn = 0;
            }
            shownView.Turn = shownTurn;
            shownView.Still = close;
            // Off to the left of centre, to stand between the list and the ratings.
            float across = close ? -0.03f : 0.12f, eyes = want.Stats.HeightMeters * 0.925f;
            var from = close ? new Vector3(across, eyes, ShowSpot.Z - 1.25f) : new Vector3(across, 1.45f, ShowSpot.Z - 4.3f);
            var at = new Vector3(across, close ? eyes : 1.02f, ShowSpot.Z);
            float ease = building && !arriving ? 1 - Mathf.Exp(-9 * Time.deltaTime) : 1;
            showFrom = Vector3.Lerp(showFrom, from, ease);
            showAt = Vector3.Lerp(showAt, at, ease);
            view.transform.position = showFrom;
            view.transform.LookAt(showAt);
            var toCamera = new System.Numerics.Vector3(0.5f, 1.7f, ShowSpot.Z - 4);
            shownView.Update(toCamera, null, Time.deltaTime, tourMood);
        }

        void OnGUI()
        {
            if (state == State.Playing && Event.current.type == EventType.Repaint) hud?.Draw(controllers.Device);
        }

        void BuildCamera()
        {
            var cameraObject = new GameObject("Match Camera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(transform, false);
            view = cameraObject.AddComponent<Camera>();
            view.fieldOfView = MatchCamera.FieldOfView;
            view.farClipPlane = 1800;
            view.clearFlags = CameraClearFlags.Skybox;
            // Film-like highlights and a soft glow, set in Assets/Settings/SampleSceneProfile. Each place adds its own colors.
            view.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var grade = new GameObject("Colours").AddComponent<Volume>();
            grade.transform.SetParent(transform, false);
            grade.priority = 1;
            colors = grade.profile.Add<ColorAdjustments>();
            cameraObject.AddComponent<AudioListener>();
        }

        void BuildBall()
        {
            ball = Materials.Shape(PrimitiveType.Sphere, transform, Materials.Lit(new Color(1f, 0.86f, 0.2f), 0.35f), "Ball").transform;
            ball.localScale = Vector3.one * (Ball.Radius * 2);
            Transform stripe = Materials.Shape(PrimitiveType.Sphere, ball, Materials.Lit(new Color(0.1f, 0.25f, 0.7f), 0.35f), "Stripe").transform;
            stripe.localScale = new Vector3(1.02f, 0.35f, 1.02f);

            GameObject shadow = Materials.Shape(PrimitiveType.Cylinder, transform, Materials.Unlit(new Color(0.35f, 0.28f, 0.2f)), "Ball shadow");
            shadow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            ballShadow = shadow.transform;
            ballShadow.localScale = new Vector3(0.26f, 0.003f, 0.26f);

            landing = Ring("Landing ring", Materials.Unlit(Color.white));
            for (int i = 0; i < aims.Length; i++)
            {
                aimMaterials[i] = Materials.Unlit(Color.red);
                aims[i] = Ring("Aim marker", aimMaterials[i]);
            }
        }

        Transform Ring(string name, Material material)
        {
            var ring = new GameObject(name).AddComponent<LineRenderer>();
            ring.transform.SetParent(transform, false);
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.widthMultiplier = 0.06f;
            ring.sharedMaterial = material;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            const int points = 40;
            ring.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float angle = i * 2 * Mathf.PI / points;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 0.6f);
            }
            return ring.transform;
        }
    }
}
