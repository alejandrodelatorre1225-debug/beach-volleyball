# Beach Volleyball

A 2v2 beach volleyball game with timing-based controls, in the style of NBA 2K. Made with Unity 6.7 (URP) and C#.

Play the computer, team up with a friend, or play against them. Use a PS5 controller, an Xbox controller, the keyboard or an iPhone.

![A rally](docs/rally.webp)

**Worth a look in the code**
- **Balance by simulation.** The rules run without Unity, so the [tests](Tests) play thousands of points to check that good timing and better ratings win, and that a harder serve is worth the risk.
- **It hunts its own bugs.** The [bug hunter](Tests/HuntTests.cs) plays whole matches with good, sloppy and random button presses, and presses random menu buttons.
- **A phone as a controller, with no app.** A small [web server](Assets/Volleyball/Phone/PhoneServer.cs) written on plain sockets sends the page to the phone and reads its presses over a WebSocket.

| | |
|---|---|
| ![The Fiji beach](docs/beach.jpg) | ![The college campus](docs/campus.jpg) |
| ![The jungle](docs/jungle.jpg) | ![Inside the volcano](docs/volcano.jpg) |
| ![The main menu](docs/title.jpg) | ![Building a player](docs/builder.jpg) |
| ![Picking a serve](docs/serve.jpg) | ![The career levels](docs/career.jpg) |

![The pause screen shows the controls](docs/controls.jpg)

These come from the finished Windows game playing itself. On a laptop with Intel Iris Xe graphics, matches run at 111 to 199 frames per second at 1280 x 720 and 73 to 124 in full screen at 1920 x 1080, depending on the court and the camera.

## What's in it
- **Timing decides everything.** Press or release in the green for a perfect pass, set, hit or serve. A bad one goes wide, short or into the net.
- **Six players with their own bodies and ratings.** Speed, jump, power, accuracy, passing, setting, defense and blocking each change what happens on the sand.
- **Players who move like people.** Walking and running come from recordings of real people, a little different for every build. Faces react to the point, and there are nine celebrations.
- **Build your own player.** Pick a body from slim to bulky, a height, a head shape, a face, hair and an outfit, then spend 520 skill points to get an overall rating. Height and build limit each skill, so even a 99 has weak spots. Up to six are saved on the computer and can play in any match.
- **Three serves.** A safe standing serve, a harder jump serve (needs 75 jump) and a skyball (needs 82 accuracy). The skyball is the hardest to pass and has the smallest green zone, so it only pays off for people who time it well. Strong hitters put more topspin on the other two, which makes them faster.
- **Real beach volleyball moves.** Dives, quick and shoot sets, hard hits, roll shots, cut shots, pokes and blocks.
- **Career.** Ten levels, each with its own rivals. Beating them raises your player's limit from 75 to 85, 95 and 99, and unlocks six silly hats and five jersey patterns. The last level is inside a volcano, on Impossible.
- **Four courts.** A Fiji beach with a turquoise lagoon, a college campus in early autumn, a jungle clearing between a waterfall and an old temple, and the inside of a volcano with a lake of lava. Each has its own light, wind and sound.
- **Original music.** Three songs for the menus and between points. Rallies have only the game, the waves and the birds. Music, background and game sounds each have a volume slider.
- **One or two people.** Play both teammates yourself, or each control one.
- **A phone is a controller.** Scan the code on the screen. There is no app to install.

## Run it
Open this folder as a project in Unity 6.7 LTS and press **Play** in any scene.

To make the Windows game, choose **Volleyball > Build the Windows game**. It goes in the `Build` folder.

## Controls
The pause screen shows these for whichever controller you're using.

| Action | Keyboard | Xbox | PS5 | iPhone |
|---|---|---|---|---|
| Move and aim | WASD | Left stick | Left stick | Left thumb |
| Pass or set (press in the green) | J | A | Cross | Pass |
| Pick a serve: standing, jump or skyball (before serving) | Q or E | LB or RB | L1 or R1 | Switch |
| Serve or hard hit (hold, release in the green) | K | X | Square | Hit |
| Roll shot (hold, release in the green) | L | B | Circle | Soft |
| Cut shot (same, aiming left or right) | L + A/D | B + stick | Circle + stick | Soft + thumb |
| Poke (tap, no timing needed) | L | B | Circle | Soft |
| Quick set (aim left or right for a shoot set) | Shift + J | RB + A | R1 + Cross | Quick set |
| Dive (goes the way you steer) | Space | Y | Triangle | Dive |
| Block (near the net) | K | X | Square | Hit |
| Switch player | Q | LB | L1 | Switch |
| Play one or both teammates | T | D-pad up | D-pad up | On the pause screen |
| Pause | Esc | Menu | Options | Pause |
| Camera from behind or from the side | On the pause screen | On the pause screen | On the pause screen | On the pause screen |
| Full screen or a window | F11 | On the pause screen | On the pause screen | On the pause screen |

## How it's built
| Folder | What it does |
|---|---|
| `Assets/Volleyball/Core` | Rules, ball flight, timing, ratings, computer players and body animation |
| `Assets/Volleyball/Places` | The four courts: land, trees, buildings, water and sound, all made in code |
| `Assets/Volleyball/Screens` | Menus, the pause screen and the QR code |
| `Assets/Volleyball/Phone` | The small web server and page that turn a phone into a controller |
| `Assets/Volleyball/Game` | The Unity side: drawing, sound, controllers and the match loop |
| `Tools/Players` | Python that builds the player models |
| `Tools/Motion` | Python that turns recordings of real people into walking and running |
| `Tools/Places` | Python that paints the pictures for the courts: sand, bark, leaves, bricks and skies |
| `Tools/Music` | Python that writes and plays the songs |
| `Tools/Menu` | Python that draws the menu's icons |
| `Tests` | Checks that run without Unity |

- **The rules don't depend on Unity.** The first four folders are plain C#, so the tests can play thousands of points in seconds. They check that better ratings win more, that good timing wins more, and that nobody touches the ball twice.
- **Ball flight is solved, not guessed.** Each touch works out the exact launch speed that clears the net and lands on the target. Timing and ratings then add the error.
- **The animation is code.** Each move says where the hips, chest, hands and feet should go. The body moves toward that, and the arms and legs bend to reach, using each player's own bone lengths.
- **A fair view for two.** Playing against a friend uses a side camera, with one team on the left and one on the right. The stick always goes the way it's pushed on the screen.
- **Movement that flows.** Swings run on one smooth curve that is timed backwards from the moment the hand meets the ball, and every other move is pulled along like a spring.
- **It hunts its own bugs.** `Tests` can play thousands of whole matches in every mode, with good, sloppy and random button presses, and press hundreds of thousands of random menu buttons. `dotnet run -c Release -- hunt 120` and `-- press 300` start the long versions.
- **It films itself.** Run the finished game with `-tour <folder>` and it plays a match, measures its speed and saves pictures. Add `-places` to see only the courts, `-career` for the menu and the career, `-moves` for builds, serves and blockers, or `-sound` to record what the game sounds like. Tests are silent.
- **Everything around the court is grown, not downloaded.** Palms, oaks and jungle trees come from a few rules, and a custom shader adds wind, sunlight through the leaves, footprints and waves.
- **The computer plays by the same rules.** It presses the same buttons a person does, and its difficulty is how well it times them.

Run the tests with `dotnet run -c Release` in `Tests` (needs .NET 8).

### Change things
- Courts: `Assets/Volleyball/Places/Fiji.cs`, `Campus.cs`, `Jungle.cs` and `Volcano.cs`. Their pictures: `Tools/Places/paint.py`
- Player ratings: `Assets/Volleyball/Core/Roster.cs`
- Set and hit types: `Assets/Volleyball/Core/Moves.cs`
- Career levels, rivals and rewards: `Assets/Volleyball/Core/Career.cs`. The menu's icons: `Tools/Menu/icons.py`. The hats: `Tools/Players/hats.py`
- Skill point costs, limits and starting builds: `Assets/Volleyball/Core/CustomPlayer.cs`. Colors: `Palette.cs`. The hair, hats and clothes come from `Tools/Players/build_parts.py`
- How players look: `Tools/Players/players.py`, then follow the note at the top of `build_players.py`

## Credits
Player bodies start from the [MakeHuman](https://github.com/makehumancommunity/makehuman) base mesh, which is public domain (CC0). Outfits, hair, textures and everything else were made for this game.

How the players walk and run comes from recordings of real people. The data used in this project was obtained from [mocap.cs.cmu.edu](https://mocap.cs.cmu.edu/). The database was created with funding from NSF EIA-0196217. `Tools/Motion/steps.py` turns it into `Core/Strides.cs`.

Designed, directed and play-tested by Alejandro. I set the gameplay, controls and serve balance, and used AI coding tools for the implementation.

## License
There is no open source license. You're welcome to read the code, but please ask before reusing it. The MakeHuman base mesh and the motion recordings keep their own terms.
