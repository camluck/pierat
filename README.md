# Pie-Rat · Hot Pie

**[Play Hot Pie](https://camluck.github.io/pierat-play/hot-pie/)** · [Start muted](https://camluck.github.io/pierat-play/hot-pie/?mute=1) · [All five games](https://github.com/camluck/pierat#variant-gallery) · [Original 07](https://camluck.github.io/pierat-play/?v=07)

Four boats. Two minutes. The fish is moving, your pies are on fire and the other guy wants them back.

Press **Enter**, hold **W** through the first swirl and grab a pie. Look for a loaded boat near the fish. Fire the cheese gun with **F** or swap to the Haymaker with **Q** and punch at close range. When the flames appear, hit **V** to track the fish and **Shift** to get there fast.

| Pick a fight | Take the shortcut | Cash out |
| --- | --- | --- |
| ![A Haymaker connects and four pies catch fire](Gallery/HotPie-Clash.png) | ![The pilot clears a swirl with five pies burning](Gallery/HotPie-Air.png) | ![The crowned fish dives and the score rises to ten](Gallery/HotPie-Served.png) |
| Four pies light up for eight seconds. That load is now worth eight. | Grab one more on the way. The clock keeps ticking. | Five pies earn ten points. A second later, a counter-hit could have cost half the haul. |

## The eight-second rule

- Both boats must have pies. Deal at least 10 damage in one hit to light your cargo. A hit that takes the rival's last pie still counts.
- A hot delivery pays twice the number aboard. Collect more on the way for up to **12 points** in a single trip. Hits alone score nothing.
- Each hit worth 10 or more knocks heat off the victim. Another loaded pilot can steal the bonus. A heavy head-on hit that hurts both boats cools both.
- More hits cannot extend the timer. When it runs out, the pies stay aboard at their regular value. Delivery, sinking and a new round clear heat.
- Follow the flames to spot a valuable target. Watch the timer pulse in the final two seconds. The hull animation leaves the collision body and aiming direction unchanged.

Match setup also has Solo Rush, Circuit and Free Play. Try both Sunstroke Cay and Tub Trouble with one or two local players. Bots fill the remaining seats in competitive rounds.

## Controls

| Action | Pilot one | Pilot two | Common pad layout |
| --- | --- | --- | --- |
| Forward, reverse | W, S or right mouse for forward | Up, Down | Left stick vertical |
| Turn | A, D | Left, Right | Left stick horizontal |
| Boost | Left Shift | Slash | B |
| Slide or roll in air | E | Period | LB |
| Jump and directional dodge | Space twice | Comma twice | Y twice |
| Fire | F or left mouse | M | A |
| Swap | Q, mouse wheel or 1–6 | N | RB |
| Rear view | Hold C | Hold B | X |
| Target camera | V | J | Left stick click |

Arrows or WASD navigate the menus. Enter selects and Esc goes back or pauses. P toggles pause in a match, including in fullscreen. H hides hints. M toggles sound in menus and one-player matches. In split screen one connected gamepad goes to the second pilot, two pads are assigned in device order. Joystick indices depend on the device and OS.

## Unity project

Based on [Playtest 07](https://github.com/camluck/pierat/tree/archive/pie-rat-07). Open `Assets/Harbor.unity` in Unity 6000.6.7f1 with the Built-in Render Pipeline. Keyboard or gamepad required. Multiplayer is local split-screen with bots. **T** changes tracks. The original three-track shuffle and adaptive score are available from Audio mix.

- **Pie Rat → Test Mac and capture frames** builds a native player and stages the encounters. Check `Builds/HotPie-Trials/HotPieTrial.txt` and the matching PNGs.
- **Pie Rat → Build Web** requires Web Build Support. Serve the checked-in player with `python3 -m http.server 8000 --directory docs` and visit [localhost](http://localhost:8000/).
- To deploy, copy the new `Builds/Web` output into this branch's `docs` and only the [corresponding player directory](https://github.com/camluck/pierat-play/tree/main/hot-pie). Keep the 07 root build and other game directories intact.
