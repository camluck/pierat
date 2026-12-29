# Pie-Rat · Broadside

**[Play Broadside](https://camluck.github.io/pierat-play/broadside/)** · [Start muted](https://camluck.github.io/pierat-play/broadside/?mute=1) · [All five games](https://github.com/camluck/pierat#variant-gallery) · [Original 07](https://camluck.github.io/pierat-play/?v=07)

A six-boat, 90-second fight. Smack a rival with a spring glove, toss a pie after the airborne boat and ride the blowhole to set up your next shot.

Press **Enter** and hold **W**. Use **F** for the Haymaker, **Q** to swap to the cheese gun, **R** to throw a pie and **V** to follow a rival through a pass.

| Wind up | Follow through | Ride the eruption |
| --- | --- | --- |
| ![The spring glove launches another skiff for 20 points](Gallery/Broadside-Glove.png) | ![A thrown pie connects for a two-hit chain](Gallery/Broadside-Splat.png) | ![Two skiffs rise above the exploding center ring](Gallery/Broadside-Blowhole.png) |
| The Haymaker sends a rival flying and puts 20 on the board. | Lead the fleeing boat with a pie. It can still dodge once the pie leaves your deck. | Let the current drag you in for an aerial attack, or hop over the blast. |

## How the fight works

- Every point of hull you remove scores one. A sink adds **25**. Land a hit from at least 1.5 m up for **10** extra. Projectile height counts at launch. An opponent with four hull left is worth 39 on an aerial knockout.
- Start with two pies and carry three. Throws lead the opponent at release. Dodge after the throw or intercept a shot meant for someone else. Chain hits within 2.25 seconds to keep the counter going.
- The center ring pulls boats inward, then erupts six seconds into the round and every ten seconds after that. Ride it to regain boost and an air dodge. Jump just before the pulse to slip through.
- Hits bend the hull and snap the pilot back. Brief protection after a hit gives the other boat a chance to steer away. The most points at the horn wins.

Match setup also has 07's Bot Brawl, Solo Rush, Circuit and Free Play. In Bot Brawl the fish returns, pies become cargo and only deliveries score.

## Controls

| Action | Pilot one | Pilot two | Common pad layout |
| --- | --- | --- | --- |
| Forward, reverse | W, S or right mouse for forward | Up, Down | Left stick vertical |
| Turn | A, D | Left, Right | Left stick horizontal |
| Boost | Left Shift | Slash | B |
| Slide or roll in air | E | Period | LB |
| Jump and directional dodge | Space twice | Comma twice | Y twice |
| Fire | F or left mouse | M | A |
| Throw a pie in Broadside | R | K | Right stick click |
| Swap | Q, mouse wheel or 1–6 | N | RB |
| Rear view | Hold C | Hold B | X |
| Target camera | V | J | Left stick click |

Arrows or WASD navigate the menus. Enter selects and Esc goes back or pauses. P toggles pause in a match, including in fullscreen. H hides hints. M toggles sound in menus and one-player matches. In split screen one connected gamepad goes to the second pilot, two pads are assigned in device order. Joystick indices depend on the device and OS.

## Unity project

Based on [Playtest 07](https://github.com/camluck/pierat/tree/archive/pie-rat-07). Open `Assets/Harbor.unity` in Unity 6000.6.7f1 with the Built-in Render Pipeline. Keyboard or gamepad required. Multiplayer is local split-screen with bots. **T** changes tracks. The original three-track shuffle and adaptive score are available from Audio mix.

- **Pie Rat → Test Mac and capture frames** builds a native player and stages the encounters. Check `Builds/Broadside-Trials/BroadsideTrial.txt` and the matching PNGs.
- **Pie Rat → Build Web** requires Web Build Support. Serve the checked-in player with `python3 -m http.server 8000 --directory docs` and visit [localhost](http://localhost:8000/).
- To deploy, copy the new `Builds/Web` output into this branch's `docs` and only the [corresponding player directory](https://github.com/camluck/pierat-play/tree/main/broadside). Keep the 07 root build and other game directories intact.
