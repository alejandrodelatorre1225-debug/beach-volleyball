# Volleyball Game

## Run it
1. In Unity Hub, create a project from the **Universal 3D** template (made for Unity 6.7 LTS).
2. Drag the `Assets/Volleyball` folder into the project's **Assets** panel.
3. Press **Play**. The game builds the court itself, in any scene.

## Controls
| Action | Keyboard | Xbox | PS5 |
|---|---|---|---|
| Move and aim | WASD | Left stick | Left stick |
| Pass or set (press when the bar is in the green) | J | A | Cross |
| Serve or hard hit (hold, release in the green) | K | X | Square |
| Roll shot (hold, release in the green) | L | B | Circle |
| Cut shot (same, with the stick sideways) | L + A/D | B + stick | Circle + stick |
| Poke (tap, no timing needed) | L | B | Circle |
| Quick set (add a sideways stick for a shoot set) | Shift + J | RB + A | R1 + Cross |
| Dive (stick picks the direction) | Space | Y | Triangle |
| Block (near the net) | K | X | Square |
| Switch player | Q | LB | L1 |
| Play one or both teammates | T | D-pad up | D-pad up |
| Pause, controls and restart | Esc | Menu | Options |

While you hold a hit, a marker shows where it will land: red for hard, blue for a roll shot.

You control both players, and control jumps to whoever should play the ball. Let go of the stick and your player runs to the ball. Switching by hand keeps you on that player for the rally, and the computer plays your teammate.

## Layout
- `Assets/Volleyball/Core`: rules, ball physics, timing, ratings and computer players. No Unity code.
- `Assets/Volleyball/Game`: court, players, camera, controllers, sound and on-screen display.
- `Tests`: plays thousands of points without Unity. Run `dotnet run -c Release` in that folder.

Set and hit types are cards in `Assets/Volleyball/Core/Moves.cs`. Player ratings are in `StarterPlayers` in `Assets/Volleyball/Game/VolleyballGame.cs`.
