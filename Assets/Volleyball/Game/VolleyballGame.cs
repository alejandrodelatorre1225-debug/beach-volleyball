using UnityEngine;
using UnityEngine.SceneManagement;
using Volleyball.Core;
using Volleyball.Screens;
using Touch = Volleyball.Core.Touch;

namespace Volleyball.Game
{
    /// <summary>Starts by itself when you press Play in any scene, and runs the match.</summary>
    public class VolleyballGame : MonoBehaviour
    {
        const int MaxTicksPerFrame = 12;

        [Range(0, 1)] public float computerSkill = ComputerPlayer.StarterSkill;

        readonly PadReader pad = new PadReader();
        readonly PlayerInput[] inputs = new PlayerInput[4];
        readonly ComputerPlayer[] opponents = new ComputerPlayer[2];
        Match match;
        HumanTeam human;
        PlayerView[] views;
        Transform ball, ballShadow, landing, aim;
        Material aimMaterial;
        Camera view;
        BeachView beach;
        Hud hud;
        readonly PauseScreen pause = new PauseScreen();
        PauseView pauseView;
        bool paused;
        Sounds sounds;
        float owedTime, cameraX;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch() => new GameObject("Volleyball Game").AddComponent<VolleyballGame>();

        void Awake()
        {
            // The game brings its own camera and sun, so turn off the ones in the starter scene.
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root != gameObject && (root.GetComponent<Camera>() != null || root.GetComponent<Light>() != null))
                    root.SetActive(false);

            Application.targetFrameRate = 60;
            beach = new BeachView(transform);
            CourtView.Build(transform);
            BuildCamera();
            BuildBall();
            sounds = new Sounds(gameObject);
            pauseView = new PauseView(transform);
            NewMatch();
        }

        void NewMatch()
        {
            int seed = System.Environment.TickCount;
            match = new Match(StarterPlayers(), seed);
            human = new HumanTeam(match, 0, seed + 1);
            for (int i = 0; i < 2; i++)
                opponents[i] = new ComputerPlayer(match, match.TeamPlayer(1, i), seed + 10 + i) { Skill = computerSkill };

            if (views != null) foreach (PlayerView old in views) old.Remove();
            views = new PlayerView[4];
            Color[] skin = { new Color(0.80f, 0.58f, 0.42f), new Color(0.50f, 0.33f, 0.22f), new Color(0.88f, 0.68f, 0.52f), new Color(0.62f, 0.42f, 0.29f) };
            for (int i = 0; i < 4; i++)
                views[i] = new PlayerView(match.Players[i], transform, i < 2 ? GameColors.Home : GameColors.Away, skin[i]);

            hud = new Hud(match, human, view);
            match.Touched += e =>
                sounds.Hit(e.Touch == Touch.Spike ? 1f : e.Touch == Touch.Serve || e.Touch == Touch.Block ? 0.75f : 0.2f);
            match.PointEnded += () => sounds.Whistle();
        }

        /// <summary>Change these ratings to feel the difference. Picking players comes in step 2.</summary>
        static PlayerStats[] StarterPlayers() => new[]
        {
            new PlayerStats { Name = "Home defender", HeightMeters = 1.86f, Speed = 90, Jump = 74, Power = 70, Accuracy = 86, Passing = 90, Setting = 86, Defense = 90, Blocking = 50 },
            new PlayerStats { Name = "Home blocker", HeightMeters = 2.02f, Speed = 68, Jump = 86, Power = 92, Accuracy = 70, Passing = 72, Setting = 76, Defense = 64, Blocking = 90 },
            new PlayerStats { Name = "Away blocker", HeightMeters = 2.0f, Speed = 72, Jump = 84, Power = 86, Accuracy = 74, Passing = 74, Setting = 78, Defense = 66, Blocking = 84 },
            new PlayerStats { Name = "Away defender", HeightMeters = 1.88f, Speed = 86, Jump = 78, Power = 74, Accuracy = 82, Passing = 86, Setting = 82, Defense = 86, Blocking = 54 },
        };

        void Update()
        {
            PadState state = pad.Read();
            MenuInput menu = pad.ReadMenu();
            if (paused)
            {
                UpdatePause(menu);
                return;
            }
            if (menu.Pause)
            {
                Pause();
                return;
            }

            owedTime = Mathf.Min(owedTime + Time.deltaTime, MaxTicksPerFrame * Match.TickSeconds);
            while (owedTime >= Match.TickSeconds)
            {
                owedTime -= Match.TickSeconds;
                human.Apply(state, inputs);
                foreach (ComputerPlayer opponent in opponents) inputs[opponent.Player.Id] = opponent.Think();
                match.Step(inputs);
                pad.ClearPresses();
                state.PassPressed = state.SwitchPressed = state.ModePressed = state.DivePressed = false;
            }
        }

        void Pause()
        {
            paused = true;
            pause.OnePlayer = human.OnePlayer;
            pause.Score = $"You {match.Score[0]}, CPU {match.Score[1]}";
            pause.Open(pad.Device);
            pauseView.Show(pause);
        }

        void Resume()
        {
            paused = false;
            owedTime = 0;
            pad.ClearPresses();     // the button that closed the menu shouldn't also play the ball
            pauseView.Hide();
        }

        void UpdatePause(MenuInput menu)
        {
            if (menu.Pause || menu.Back)
            {
                Resume();
                return;
            }
            bool changed = menu.Vertical != 0 || menu.Horizontal != 0;
            if (menu.Vertical != 0) pause.MoveSelection(menu.Vertical);
            if (menu.Horizontal != 0) pause.ChangeDevice(menu.Horizontal);

            bool confirm = menu.Confirm;
            if (menu.MouseMoved || menu.Click)
            {
                Vector2 mouse = pauseView.ToPage(menu.Mouse);
                int before = pause.Selected;
                bool onItem = pause.Point(mouse.x, mouse.y);
                changed |= before != pause.Selected;
                if (menu.Click)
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

            if (confirm)
            {
                switch (pause.Choose())
                {
                    case PauseChoice.Resume:
                        Resume();
                        return;
                    case PauseChoice.Restart:
                        NewMatch();
                        Resume();
                        return;
                    case PauseChoice.SwitchMode:
                        human.OnePlayer = pause.OnePlayer = !pause.OnePlayer;
                        changed = true;
                        break;
                }
            }
            if (changed) pauseView.Show(pause);
        }

        void LateUpdate()
        {
            beach.Update(Time.time);
            foreach (Player p in match.Players)
                views[p.Id].Update(match.Ball, p == human.Active, paused ? 0 : Time.deltaTime);

            Vector3 at = match.Ball.Position.ToUnity();
            Vector3 speed = match.Ball.Velocity.ToUnity();
            ball.position = at;
            if (!paused) ball.Rotate(new Vector3(speed.z, 0, -speed.x) * (40 * Time.deltaTime), Space.World);
            ballShadow.position = new Vector3(at.x, 0.014f, at.z);

            float t = match.Ball.TimeToFallTo(Ball.Radius);
            bool showLanding = match.Phase == Phase.Rally && !float.IsNaN(t) && t > 0;
            landing.gameObject.SetActive(showLanding);
            if (showLanding)
            {
                Vector3 spot = match.Ball.At(t).ToUnity();
                landing.position = new Vector3(spot.x, 0.02f, spot.z);
                landing.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.3f, Mathf.Clamp01(t / 1.5f));
            }

            aim.gameObject.SetActive(human.Aiming);
            if (human.Aiming)
            {
                Vector3 spot = human.AimSpot.ToUnity();
                aim.position = new Vector3(spot.x, 0.03f, spot.z);
                aimMaterial.color = human.Shot != HitKind.Hard ? new Color(0.2f, 0.75f, 1f) : new Color(1f, 0.25f, 0.15f);
            }

            float target = Mathf.Clamp(at.x, -5, 5) * 0.35f;
            cameraX = Mathf.Lerp(cameraX, target, 1 - Mathf.Exp(-3 * Time.deltaTime));
            view.transform.position = new Vector3(cameraX, 6.2f, -16.5f);
            view.transform.LookAt(new Vector3(cameraX * 0.7f, 1.3f, -0.5f));
        }

        void OnGUI()
        {
            if (!paused) hud.Draw(pad.Device);
        }

        void BuildCamera()
        {
            var cameraObject = new GameObject("Match Camera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(transform, false);
            view = cameraObject.AddComponent<Camera>();
            view.fieldOfView = 42;
            view.farClipPlane = 700;
            view.clearFlags = CameraClearFlags.Skybox;
            cameraObject.AddComponent<AudioListener>();
        }

        void BuildBall()
        {
            ball = Materials.Shape(PrimitiveType.Sphere, transform, Materials.Lit(new Color(1f, 0.86f, 0.2f), 0.35f), "Ball").transform;
            ball.localScale = Vector3.one * (Ball.Radius * 2);
            Transform stripe = Materials.Shape(PrimitiveType.Sphere, ball, Materials.Lit(new Color(0.1f, 0.25f, 0.7f), 0.35f), "Stripe").transform;
            stripe.localScale = new Vector3(1.02f, 0.35f, 1.02f);

            GameObject shadow = Materials.Shape(PrimitiveType.Cylinder, transform, Materials.Unlit(new Color(0.35f, 0.28f, 0.2f)), "Ball shadow");
            shadow.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ballShadow = shadow.transform;
            ballShadow.localScale = new Vector3(0.26f, 0.003f, 0.26f);

            landing = Ring("Landing ring", Materials.Unlit(Color.white));
            aimMaterial = Materials.Unlit(Color.red);
            aim = Ring("Aim marker", aimMaterial);
        }

        Transform Ring(string name, Material material)
        {
            var ring = new GameObject(name).AddComponent<LineRenderer>();
            ring.transform.SetParent(transform, false);
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.widthMultiplier = 0.06f;
            ring.sharedMaterial = material;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
