using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using Volleyball.Core;
using Volleyball.Phone;
using Volleyball.Screens;

// Walks through the menus the way people would, and plays whole matches to a winning score.
static class MenuTests
{
    public static void Run(Action<bool, string> check)
    {
        // Solo: title, choose four players, start.
        var menu = new GameMenu();
        MatchSetup started = null;
        menu.Started += s => started = s;
        menu.Confirm(0, "Keyboard");
        for (int i = 0; i < 4; i++) { menu.Move(1); menu.Confirm(0, "Keyboard"); }
        check(menu.Page == MenuPage.Settings && menu.Setup.Picks.Distinct().Count() == 4, "choosing players never picks the same one twice");
        menu.Move(1); menu.Side(1);     // the court
        menu.Move(1); menu.Side(1);     // points
        menu.Move(1); menu.Side(1);     // the computer
        menu.Move(1); menu.Confirm(0, "Keyboard");
        check(started != null && started.Place == Place.Campus && started.Points == 15 && started.Difficulty == Difficulty.Medium && started.Mode == GameMode.Solo, "match settings can be changed before starting");

        // With a friend: both have to join with different controllers.
        menu.OpenTitle(); menu.Move(1); menu.Confirm(0, "A");
        menu.Confirm(5, "PS5 controller"); menu.Confirm(5, "PS5 controller");
        bool waits = menu.Page == MenuPage.Join && menu.People.Count == 1;
        menu.Confirm(9, "iPhone"); menu.Confirm(5, "PS5 controller");
        check(waits && menu.Page == MenuPage.Pick && menu.People.Select(p => p.id).SequenceEqual(new[] { 5, 9 }), "two people join with their own controllers");
        for (int i = 0; i < 8; i++) menu.Back();
        check(menu.Page == MenuPage.Title, "back always leads to the title");
        int windows = 0, quits = 0;
        menu.WindowChanged += () => windows++; menu.Quit += () => quits++;
        menu.OpenTitle();
        var title = new Recorder(); menu.Draw(title);
        int spot = title.Texts.FindIndex(t => t.text.StartsWith("Full screen"));
        menu.Point(title.Texts[spot].x + 5, title.Texts[spot].y + 5); menu.Confirm(0, "A");
        check(windows == 1 && quits == 0, "the title can change between full screen and a window");

        bool overlap = false, outside = false;
        foreach ((string name, GameMenu page) in Pages())
        {
            var recorder = new Recorder();
            page.Draw(recorder);
            foreach (var a in recorder.Texts)
            {
                if (a.x < 0 || a.right > 1900 || a.bottom > 1075) { outside = true; Console.WriteLine($"   outside on {name}: {a.text}"); }
                foreach (var b in recorder.Texts)
                    if (!a.Equals(b) && Math.Abs(a.y - b.y) < 8 && a.x < b.x && a.right > b.x - 4) { overlap = true; Console.WriteLine($"   overlap on {name}: {a.text} / {b.text}"); }
            }
        }
        check(!overlap && !outside, "every menu's text fits");

        // Whole matches
        int[] wins = new int[2];
        bool fair = true;
        for (int seed = 0; seed < 20; seed++)
        {
            var match = new Match(new MatchSetup().Stats(), seed, 7);
            var stats = new MatchStats(match);
            var ai = match.Players.Select(p => new ComputerPlayer(match, p, seed * 9 + p.Id)).ToArray();
            var inputs = new PlayerInput[4];
            int ended = 0;
            match.MatchEnded += () => ended++;
            for (int tick = 0; tick < 120 * 60 * 30 && match.Phase != Phase.MatchOver; tick++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think();
                match.Step(inputs);
            }
            int w = match.Winner;
            fair &= ended == 1 && w >= 0 && match.Score[w] >= 7 && match.Score[w] - match.Score[1 - w] >= 2 && (match.Score[w] == 7 || match.Score[w] - match.Score[1 - w] == 2);
            fair &= stats.Players.Sum(p => p.Points) <= match.Score.Sum() && stats.Players.Sum(p => p.Points) > 0;
            if (w >= 0) wins[w]++;
        }
        check(fair, $"matches end at the winning score with a two point lead ({wins[0]}-{wins[1]} over 20)");
        Building(check);
        Friends(check);
        Phones(check);
    }

    // Points, limits, saving, and the builder used the way a person would.
    static void Building(Action<bool, string> check)
    {
        var ratings = (Rating[])Enum.GetValues(typeof(Rating));
        int cheapest = int.MaxValue, weakest = 0, fewest = 8;
        for (int cm = CustomPlayer.ShortestCm; cm <= CustomPlayer.TallestCm; cm++)
            for (int build = -5; build <= 5; build++)
            {
                var body = new CustomPlayer { HeightCm = cm, Build = build };
                cheapest = Math.Min(cheapest, ratings.Sum(r => CustomPlayer.Cost(body.Cap(r))));
                body.SpendRest();
                weakest = Math.Max(weakest, body.PointsLeft);
            }
        check(cheapest > CustomPlayer.Pool + 50, $"no height and build can max every rating (the cheapest needs {cheapest} of {CustomPlayer.Pool} points)");
        check(weakest < 4, "every height and build has room for the whole pool");
        var best = new CustomPlayer();
        foreach (Rating r in ratings) best.Change(r, 99);
        for (int t = 0; t < CustomPlayer.Types.Length; t++)
        {
            var typed = new CustomPlayer();
            typed.Become(t);
            fewest = Math.Min(fewest, ratings.Count(r => typed[r] < 90));
            if (typed.Overall != 99) fewest = 0;
        }
        check(best.Overall == 99 && fewest >= 3 && new CustomPlayer().Overall == 60, $"a 99 overall still has at least {fewest} ratings under 90");

        var tall = new CustomPlayer { HeightCm = 211, Build = 5 };
        var small = new CustomPlayer { HeightCm = 170, Build = -5 };
        small.Change(Rating.Speed, 99);
        int left = small.PointsLeft;
        small.HeightCm = 211;
        small.FitBody();
        check(tall.Cap(Rating.Blocking) > small.Cap(Rating.Blocking) && small[Rating.Speed] == small.Cap(Rating.Speed) && small.PointsLeft > left, "growing lowers the limits and gives the points back");

        var saved = BuilderScreen.Fresh(new Random(3));
        saved.FirstName = "A=b\nc";
        var loaded = CustomPlayer.Load(saved.Save());
        saved.FirstName = loaded.FirstName;
        check(loaded.Save() == saved.Save() && CustomPlayer.Load("junk") == null && CustomPlayer.Load("Id=x\nHair=99\nRatings=99,99,99,99,99,99,99,99").PointsLeft >= 0,
            "a built player saves and loads the same, and a broken save is made safe");

        // Build one, use them in a match, and delete them again.
        int saves = 0, removes = 0;
        var menu = new GameMenu();
        menu.Saved += _ => saves++;
        menu.Removed += _ => removes++;
        menu.Move(3); menu.Confirm(0, ""); menu.Confirm(0, "");
        BuilderScreen builder = menu.Builder;
        menu.Move(1);
        int speed = builder.Player[Rating.Speed];
        menu.Side(-1);
        bool lowered = builder.Player[Rating.Speed] == speed - 1 && builder.Player.PointsLeft > 0;
        menu.Move(-2);          // up to the tabs
        menu.Side(-1);          // round to the name page
        menu.Move(1); menu.Confirm(0, "");
        while (builder.Player.FirstName.Length > 0) builder.Erase();
        foreach (char c in "Pat the greatest") builder.Type(c);
        builder.StopTyping();
        menu.Back();
        bool listed = menu.Page == MenuPage.MyPlayers && menu.Shown.ShortName == "Pat the gre" && Roster.Players.Length == 7;
        menu.OpenTitle(); menu.PlaySolo();
        MatchSetup used = null;
        menu.Started += s => used = s;
        while (menu.Shown.Custom == null) menu.Move(1);
        for (int i = 0; i < 5; i++) menu.Confirm(0, "");
        bool plays = used != null && used.Card(0).Custom == builder.Player && used.Stats()[0].HeightMeters == builder.Player.HeightCm / 100f;
        menu.OpenTitle(); menu.Confirm(0, ""); menu.Confirm(0, "");
        menu.Move(-1); menu.Side(-1); menu.Move(-1); menu.Confirm(0, "");
        bool asks = Roster.Custom.Count == 1;
        menu.Confirm(0, "");
        check(lowered && listed && plays && saves == 1, "a player can be built, named and used in a match");
        check(asks && removes == 1 && Roster.Players.Length == 6 && menu.Setup.Picks.Distinct().Count() == 4 && menu.Setup.Picks.All(p => p >= 0 && p < 6),
            "deleting asks twice, and matches pick somebody else");
    }

    // Two people on one team each drive only their own player, and two people can face each other.
    static void Friends(Action<bool, string> check)
    {
        var match = new Match(new MatchSetup().Stats(), 4, 0);
        var first = new HumanTeam(match, 0, 1, match.Players[0]);
        var second = new HumanTeam(match, 0, 2, match.Players[1]);
        var inputs = new PlayerInput[4];
        first.Apply(new PadState { Stick = new System.Numerics.Vector2(1, 0), SwitchPressed = true, ModePressed = true }, inputs);
        second.Apply(new PadState { Stick = new System.Numerics.Vector2(-1, 0) }, inputs);
        bool own = first.Active == match.Players[0] && second.Active == match.Players[1] && inputs[0].Move.X > .5f && inputs[1].Move.X < -.5f;
        var far = new HumanTeam(match, 1, 3);
        far.Apply(new PadState { Stick = new System.Numerics.Vector2(0, -1) }, inputs);
        check(own && inputs[far.Active.Id].Aim.Y > .5f && inputs[far.Active.Id].Move.Y < -.5f, "friends control the right players, on one team or against each other");
    }

    // A real connection through the network, with the same messages the phone page sends.
    static void Phones(Action<bool, string> check)
    {
        using var server = new PhoneServer();
        server.Start("127.0.0.1");
        var uri = new Uri(server.Address);
        using var http = new System.Net.Http.HttpClient();
        string page = http.GetStringAsync(uri).Result;
        bool locked = http.GetAsync($"http://127.0.0.1:{uri.Port}/?k=wrong").Result.StatusCode == System.Net.HttpStatusCode.Forbidden;
        var states = new System.Collections.Generic.List<PhoneState>();
        using (var socket = new System.Net.WebSockets.ClientWebSocket())
        {
            socket.ConnectAsync(new Uri($"ws://127.0.0.1:{uri.Port}/play{uri.Query}"), default).Wait();
            void Send(string text) => socket.SendAsync(System.Text.Encoding.UTF8.GetBytes(text), System.Net.WebSockets.WebSocketMessageType.Text, true, default).Wait();
            Send("50 -100 1"); Send("50 -100 0"); Send("nonsense"); Send("50 -100 2");
            System.Threading.Thread.Sleep(200);
            server.Read(states);
            var s = states.Count == 1 ? states[0] : default;
            check(page.Contains("Volleyball controller") && locked && s.X == .5f && s.Y == -1 && s.Pressed == (PhoneButtons.Pass | PhoneButtons.Hit) && s.Held == PhoneButtons.Hit,
                "a phone connects with the code, and quick taps aren't lost");
        }
        System.Threading.Thread.Sleep(200);
        server.Read(states);
        check(states.Count == 0, "a phone that leaves lets go of its player");
    }

    public static System.Collections.Generic.IEnumerable<(string, GameMenu)> Pages()
    {
        yield return ("title", new GameMenu());
        var join = new GameMenu(); join.Move(2); join.Confirm(0, ""); join.Confirm(1, "PS5 controller"); yield return ("join", join);
        for (int mode = 0; mode < 3; mode++)
        {
            var pick = new GameMenu(); pick.Move(mode); pick.Confirm(0, "");
            if (mode > 0) { pick.Confirm(1, "a"); pick.Confirm(2, "b"); pick.Confirm(1, "a"); }
            for (int i = 0; i < mode + 1; i++) pick.Confirm(1, "a");
            yield return ("pick" + mode, pick);
        }
        var settings = new GameMenu(); settings.Confirm(0, ""); for (int i = 0; i < 4; i++) settings.Confirm(0, ""); yield return ("settings", settings);
        // The longest names that can be typed, and a full list.
        var made = new[] { ("Maximillian", "Montgomery"), ("Riley", "Okafor"), ("Jo", "Li"), ("Wolfgang", "Wimmerman"), ("Sage", "Moss"), ("Quinn", "Diaz") }
            .Select((n, i) => new CustomPlayer { FirstName = n.Item1, LastName = n.Item2, Woman = i % 2 == 0, Hair = (HairStyle)(i + 2) }.Tap(p => p.Become(i % 5))).ToArray();
        for (int t = 0; t < 5; t++)
            yield return ("builder" + t, new GameMenu().Tap(m => { m.Build(made[t % 2]); m.Move(-1); for (int i = 0; i < t; i++) m.Side(1); m.Move(t == 0 ? 7 : 1); }));
        yield return ("mine-empty", new GameMenu().Tap(m => { m.Move(3); m.Confirm(0, ""); }));
        Roster.Custom.AddRange(made);
        Roster.Refresh();
        yield return ("mine", new GameMenu().Tap(m => { m.Move(3); m.Confirm(0, ""); }));
        yield return ("pick-many", new GameMenu().Tap(m => { m.Confirm(0, ""); for (int i = 0; i < 3; i++) { m.Move(5 + i); m.Confirm(0, ""); } }));
        Roster.Custom.Clear();
        Roster.Refresh();
        yield return ("phone", new GameMenu().Tap(m => { m.Move(4); m.Confirm(0, ""); m.PhoneAddress = "http://192.168.1.23:8080/?k=ab3de5gh"; m.PhonesConnected = 1; }));
        yield return ("sound", new GameMenu().Tap(m => { m.Move(6); m.Confirm(0, ""); m.Side(3); }));
        yield return ("controls", new GameMenu().Tap(m => { m.Move(5); m.Confirm(0, ""); m.Side(-1); }));
        var match = new Match(new MatchSetup().Stats(), 5, 11);
        var stats = new MatchStats(match);
        var ai = match.Players.Select(p => new ComputerPlayer(match, p, p.Id)).ToArray();
        var inputs = new PlayerInput[4];
        while (match.Phase != Phase.MatchOver) { for (int i = 0; i < 4; i++) inputs[i] = ai[i].Think(); match.Step(inputs); }
        yield return ("result", new GameMenu().Tap(m => m.OpenResult(match, stats)));
    }

    static T Tap<T>(this T item, Action<T> action) { action(item); return item; }

    public static void Save(string folder)
    {
        foreach ((string name, GameMenu menu) in Pages())
        {
            var recorder = new Recorder();
            menu.Draw(recorder);
            File.WriteAllText($"{folder}/menu-{name}.html", ScreenTests.Page(recorder));
        }
    }
}
