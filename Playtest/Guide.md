# Pie-Rat · Playtest 03

## First run

Press Enter and hold W. The mint whirlpool in the opening lane launches the skiff toward the pastry run. Drive through the gold ring under the fish to score. The six small slots at the top right of the HUD show how much cargo you would deliver now. The white vector on the map is your bow.

## Speed and route choice

- **Water boost** — Cross any of twelve swirls at water level. The first impulse follows your travel direction, even during a slide. Ride the 0.85 second surge without spending fuel. Brake to cancel. A swirl stays live for other boats. Exit and return after its 1.65 second rearm time to fire it again.
- **Manual boost** — Hold Left Shift or the second pilot’s Slash key. Hold B on a gamepad. The segmented gauge at bottom right shows reserve. It recharges when released. Pies, weapon crates and race gates no longer grant fuel.
- **Grind** — Look for the raised mint rails at the sides of the arena. Matching curves on the map show each route. Approach a flared end in either direction above 8 m/s, around 29 km/h. The hull catches the rail automatically and tops up the boost tank. Hold A or D and jump to move off the rail sideways. Tap jump again in flight to dodge. A hard hit knocks a boat off the rail.
- **Water entry** — A brief vertical impulse absorbs the fast part of a deep landing. The suspension and lateral grip then settle the skiff on the surface.

## Out to the edge

Try Free Play, hold boost and leave the middle of the course. Watch for the candy-striped bumper and the inward arrows on the water. The wall warning uses closing speed. A boat running alongside the rim does not constantly set it off. Hit the rim square on and hold the throttle to feel the bow release. Steering overrides the recovery turn.

The two arenas share the same collision line. Sunstroke Cay has a translucent arena with a proximity glow and ripples at hard impacts. Tub Trouble has a high porcelain rim and chrome fittings. The roof is scenery above the playable heights.

## Art and legibility

The pilot and scenery keep the toy scale. The front end uses a drawn racing wordmark, sloped Barlow Condensed type, Inter controls and lime selection indicators. Only the full-screen layout uses a map. Both players get their own indications for the target, rail distance, surge, wall, boost level and cargo.

New boat hardware, lighting, jet nozzles, animated birds, an airship and soap bubbles share the painted world. A separate low-resolution render of the scene in each viewport breaks up into the surface reflections.

## Camera and contact pass

## Match to the reference

The supplied Windows build uses JetSkiCamera in the bathroom scene. Its dynamic lens, height and distance options are disabled. The script has a 65-degree base field, but the serialized lens stays at 60 degrees in this configuration. The visible hulls have different physical sizes. We normalized the original offsets by the ratio of hull collider lengths, 4.15 / (3.66 × 2.80951), then checked the result against the profile of the modeled hull.

| Setting | Reference | This build |
| --- | ---: | ---: |
| Vertical field of view | 60° | 60° |
| Camera distance at rest | 30.4 | 12.27 m |
| Camera height at rest | 14 | 5.65 m |
| Aim point above hull pivot | 1.2 | 0.48 m |
| Position follow coefficient | 7 | 7 |
| Yaw follow coefficient | 2.5 | 2.5 |
| Vertical follow coefficient | 2 | 2 |

The camera follows the boat with a world-space position lag. Acceleration lengthens the view naturally. The lens and orbit settings stay fixed. The look-at point follows vertical motion slowly to reject small chop. The added camera safeguards are lens obstruction checks, a steady horizon through rolls and a small contact cue. C reverses the view. V toggles the objective camera.

## Boat feel

A hard hull contact uses the normal component of relative motion for damage. Unity's solver supplies the physical collision impulse. Ramming a slower boat transfers momentum along the collision normal. In a crossing pass the tangent velocity survives, and the hull's grip returns over time. The pilot keeps steering while off-center hits turn the bow. Weapon attacks still add deliberate knockback. Drops never hit pilots as solid debris.

The boundary uses one welded surface. Islands have narrower collision shapes above the water, the ramp has a solid back and a 1.8 m rise over 7 m of deck, and circuit gates have physical posts and headers. The water marks the perimeter so a player can see the turn coming. The 279.5 m course diameter and 120 Hz physics step are unchanged.

## Reproduce

Run the player on an Apple silicon Mac. From the title, F8 drives the opening turn and tests a split-screen circuit. F9 sets up seven controlled impact scenarios. F6 verifies the opening boost without pressing Shift. F7 drives a rail launch and landing. F10 tests the perimeter of both arenas. Each diagnostic saves only when invoked. The folders in Unity's persistent data directory are Jets, Rails, Trials, Impacts and Boundary respectively for F6 through F10. On a Mac keyboard with media keys, hold Fn while pressing the function key. Esc aborts the active test. The tests use a fixed simulation clock, so the timestamps are game time and do not imply a particular rendering rate.

