# Rivet Rats

[Play in your browser](https://camluck.github.io/pierat-play/rivet-rats/?v=garage2) · [Start muted](https://camluck.github.io/pierat-play/rivet-rats/?v=garage2&mute=1)

Pick a mouse, bolt a weapon onto a rolling chassis and win three rounds in the Foundry. This Unity branch is a separate game built around the mouse pilots, painted materials, punch glove, typefaces and soundtrack from Pie-Rat. The arena, machines, controls, combat simulation, effects and series are new.

## Getting started

Open this branch with **Unity 6000.6.7f1**, load `Assets/Harbor.unity` and press Play. The scene boots directly into the garage. Pick Rookie, Scrapper or Ace for a CPU opponent, or Local Duel for two people sharing a keyboard and camera. The first player builds first. Confirm to hand the garage to the second player, then start the fight.

| Action | Orange | Mint |
| --- | --- | --- |
| Drive | WASD | Arrow keys |
| Attack, hold to repeat | Space or left mouse | K |
| Utility | Left Shift or right mouse | L |

Click the center of a garage row to browse the full shelf. Hover to see a part on the machine, including locked parts. Arrows and Shuffle only use parts you own. Drag the machine to inspect it. Press R to shuffle a build. In Local Duel, Tab switches garages. P or Escape pauses a fight. M toggles sound and T changes tracks.

## Try these builds

| Build | How to play it |
| --- | --- |
| Wedge, Flipper, Turbo | Protect your nose and line up a charge toward a pit. Flip as the other driver tries to break away. |
| Tank, Hammer, Shield | Block the opening rush and wind up the hammer while they recover. |
| Buggy, Buzzsaw, EMP | Interrupt an attack, circle behind and keep the saw in range. |
| Buggy, Punch, Turbo | Stay outside saw range. Send the opponent into the wall and dart in for a ram. |
| Sprint, Rotor, Repulsor, Flywheel | Slip past a rival, hit them with the back of the rotor and push them through a gate. Watch your armor. |
| Tank, Drill, Shield, Plating | Take a hit on the shield and bore through the front of a Wedge. |
| Dozer, Magnet, Overdrive, Bearings | Pull a runner back in, then send them flying with the Dozer blade. |

The eight pilots are cosmetic. Steering is screen-relative. Your weapon turns toward a nearby rival, so you can strafe and back away. Rear hits gain 32% damage. A wedge takes 30% less damage through its nose.

## Build and earn

Start with **288 builds**. Unlock seven more parts to reach **1,200** combinations across five chassis, eight weapons, six utilities and five cores. Choose Stock to keep the base stats. Flywheel trades armor for damage, Plating trades speed for armor, Bearings trades armor for speed and Anchor trades speed for knockback resistance.

Open **Unlocks** to check progress. Every completed round counts, including a loss. Both humans in Local Duel contribute to the same collection. CPU actions do not count. Progress is saved on this browser or device using Unity PlayerPrefs. Clearing site data clears the web collection.

| Earn | Goal | What it does |
| --- | --- | --- |
| Repair | Finish a round | Restore up to 36 armor when damaged. |
| Bearings | Land 12 weapon hits | Gain 13% speed and give up 24 armor. |
| Overdrive | Use a utility five times | Move and reload faster for two seconds. |
| Dozer | Land three rams | Deal seven extra damage on a ram. |
| Magnet | Launch a rival twice with Flipper | Pull a rival toward you. |
| Anchor | Block three hits with Shield | Reduce horizontal knockback by 30% at an 8% speed cost. |
| Breaker | Win a series | Bite through armor with a heavy, slow strike. |

## The Foundry

Two flashing pressure plates launch machines. Both pit gates drop six seconds into each round. The pistons speed up in the closing seconds. Score by destroying the other machine or sending it out through a gate. At 45 seconds, the higher **percentage** of remaining armor wins. Ties and double knockouts award no point.

After each round, both machines get fresh armor. Keep your build or swap one part for any owned alternative, including one just earned. The first driver to three wins takes the series. Rematch keeps the current builds.

## Building and testing

The **Rivet Rats** editor menu builds Mac, Windows and Web players. Install the corresponding Unity platform modules. Web output goes into `Builds/Web`. Serve it over HTTP and append `?mute=1` to start silent.

**Test Mac and capture frames** runs a muted standalone player with the real combat code and writes a report and frames to `Builds/Rivet-Trials`. The suite checks all 1,200 build configurations, locked-part previews, shared progress, mouse input buffering, weapon hits, utility behavior, the pit gates, pistons, timed judging, simultaneous knockouts, CPU matches, repairs, refits, a three-win series and rematch.

The scene name and older Pie-Rat scripts and docs are inherited from Broadside. Rivet Rats uses `RivetDirector` for flow and camera, `RivetCollection` for challenges and unlocks, `RivetFight` for the 120 Hz simulation, `RivetHUD` for menus and scoring, and `RivetBotArt`, `RivetRing` and `RivetFX` for presentation. This version supports solo and local play.
