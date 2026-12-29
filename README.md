# Rivet Rats

[Play in your browser](https://camluck.github.io/pierat-play/rivet-rats/?v=7406b75) · [Start muted](https://camluck.github.io/pierat-play/rivet-rats/?v=7406b75&mute=1)

Pick a mouse, bolt a weapon onto a rolling chassis and win three rounds in the Foundry. This Unity branch is a separate game built around the mouse pilots, painted materials, punch glove, typefaces and soundtrack from Pie-Rat. The arena, machines, controls, combat simulation, effects and series are new.

## Getting started

Open this branch with **Unity 6000.6.7f1**, load `Assets/Harbor.unity` and press Play. The scene boots directly into the garage. Pick Rookie, Scrapper or Ace for a CPU opponent, or Local Duel for two people sharing a keyboard and camera. The first player builds first. Confirm to hand the garage to the second player, then start the fight.

| Action | Orange | Mint |
| --- | --- | --- |
| Drive | WASD | Arrow keys |
| Attack, hold to repeat | Space or left mouse | K |
| Utility | Left Shift or right mouse | L |

Click the garage arrows to cycle parts. Drag the machine to inspect it. Press R to shuffle a build. In Local Duel, Tab switches garages. P or Escape pauses a fight. M toggles sound and T changes tracks.

## Try these builds

| Build | How to play it |
| --- | --- |
| Wedge, Flipper, Turbo | Protect your nose and line up a charge toward a pit. Flip as the other driver tries to break away. |
| Tank, Hammer, Shield | Block the opening rush and wind up the hammer while they recover. |
| Buggy, Buzzsaw, EMP | Interrupt an attack, circle behind and keep the saw in range. |
| Buggy, Punch, Turbo | Stay outside saw range. Send the opponent into the wall and dart in for a ram. |

All 36 combinations are available immediately. The eight pilots are cosmetic. Steering is screen-relative. Your weapon turns toward a nearby rival, so you can strafe and back away. Rear hits gain 32% damage. A wedge takes 30% less damage through its nose.

## The Foundry

Two flashing pressure plates launch machines. Both pit gates drop six seconds into each round. The pistons speed up in the closing seconds. Score by destroying the other machine or sending it out through a gate. At 45 seconds, the higher **percentage** of remaining armor wins. Ties and double knockouts award no point.

After each round, both machines get fresh armor. Keep your build or take one of three offered part swaps. The first driver to three wins takes the series. Rematch keeps the current builds.

## Building and testing

The **Rivet Rats** editor menu builds Mac, Windows and Web players. Install the corresponding Unity platform modules. Web output goes into `Builds/Web`. Serve it over HTTP and append `?mute=1` to start silent.

**Test Mac and capture frames** runs a muted standalone player with the real combat code and writes a report and frames to `Builds/Rivet-Trials`. The suite checks weapon hits, utility behavior, the pit gates, pistons, timed judging, simultaneous knockouts, CPU matches, repairs, refits, a three-win series and rematch.

The scene name and older Pie-Rat scripts and docs are inherited from Broadside. Rivet Rats uses `RivetDirector` for flow and camera, `RivetFight` for the 120 Hz simulation, `RivetHUD` for menus and scoring, and `RivetBotArt`, `RivetRing` and `RivetFX` for presentation. This version supports solo and local play.
