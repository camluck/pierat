# VECTOR Hydro League · Experimental prototype 01

Private **sport/vector** branch. A separate competitive water-sport direction based on the archived playtest 07 handling and audio baseline (8e50538); the original source and public player are not changed. The old docs WebGL files are legacy 07, not this prototype. Working name VECTOR, not a cleared final brand. Native candidate passed 15/15 Metal smoke checks before final preview and contrast refinements; a fresh full build of the final source is pending the local Unity compiler queue.

## Rulesets
- **Cargo League** — carry six energy cells, deliver the entire payload to the moving amber docking ring. Hard physical impacts damage boats and spill cells; rival boats may recover loose cells during the original owner grace. Power modules contest possession. Highest delivery count after two minutes wins.
- **Solo Challenge** — deliver 25 cells in 60 seconds.
- **Orb League** — two balanced teams, physical ball, goals, two minutes, sudden-death overtime. Team hue is clear even with personalized body paint. No cargo, modules or damage in this mode.
- **Training** — free cargo-control practice, unlimited boost and equipped modules; R resets craft.

## Garage
Three cosmetic hulls (Rift, Talon, Kraken), six paints, three livery patterns and race numbers 00–99. All share the same 120 Hz physics, collision dimensions, mass and tuning. Selection persists on device. Home/garage renders the real 3D hull rather than a flat mockup.

## Controls
WASD to drive, Shift boost, E drift, Space jump/dodge, V target camera. Cargo mode F fires current module / Q cycles. Number keys and gamepad equivalent retained. C rear camera, P pause, H hide tutorial, T switch soundtrack. Local split-screen uses arrows, slash, period, comma, M and N; bot fleets fill the remaining seats. No online multiplayer.

## Art and systems
The original procedural stadium/vehicle staging is completed with three hard-surface hydrocraft meshes, shared paint shader, boundary geometry, grandstand ribbons, lamp silhouettes, cargo modules, delivery ring, sport platforms, redesigned title/garage and scoreboard. Original motion, boost currents, grind rails, ramming and spill/recovery tuned physics are retained. The orb ball mode uses the same skiffs, different goal/ball logic, and a separate open playing field.

## Build
Unity 6000.6.7f1, open Assets/Harbor.unity. Vector > Build Mac generates Builds/Vector-01.app, separate app identity games.saltwaterarcade.vector. Build Web creates a private candidate only; do not publish over camluck/pierat-play. Test the native player with -vector-test to run deterministic real-physics regression (pickup, powerup, collision spill/recovery/delivery, ball scoring, hull models).
