# Tamagochi Core stabilization (U.2G)

Stage U.2G stabilizes the mountain passage to the balcony, the rock route that runs through it,
the CasualGreeting regression, and short navigation stops during Leisure. It builds on the
unified navigation from U.2B (`docs/tamagochi-navigation-unification.md`) and keeps that
architecture. Stats, physical profiles, development, inheritance, music, the save format
and race Stamina rules are unchanged.

## 1. Mountain passage: geometry

### Problem

The way from the upper rock terraces to the balcony incline was a narrow slot between the
waterfall shelf and the mountain:

- A single 1.46 m step led from the fifth terrace (top 4.00 m) to the upper terrace (top 5.46 m).
- Three decorative prism "corbels" under the balcony hung over the incline. They had no
  collision, so the visible rock did not match what the body touched. This is the skewed rock in
  the reported screenshot.
- Each lower terrace had a third skirt boulder in the middle of its climbing face, so Tamagochi
  climbing the face could lose contact on a rounded, rotated rock.
- The east shoulder rock bulged into the passage. The incline (1.93 m wide) was a slab with no
  visible support.

### Changes (all in `Scripts/GardenArt.cs` unless noted)

| Area | Before | After |
|---|---|---|
| Terraces 1–5 | unchanged | unchanged (positions, sizes, 0.8 m rises) |
| Middle shelf | — | new shelf (-6.95, top 4.73, -20.375), 2.1 × 2.55 m |
| Upper terrace | (-8.55, top 5.46, -20.0), 3.1 m wide | (-9.05, top 5.46, -20.0), 2.1 m wide, beside the middle shelf |
| Largest rise on the route | 1.46 m | 0.80 m (lower terraces); 0.73 m on each side of the middle shelf |
| Incline | 1.93 m wide | 2.53 m wide, widened 0.30 m toward the mountain; endpoints and slope unchanged |
| Under the incline | open | rock wedge under the whole tread plus a footing block (stone collision, not climbable) |
| Balcony landing | 3.30 m deep, centre z -19.0 | 3.88 m deep, centre z -19.29 (full-width return from the wider incline) |
| Landing clearance (`MountainInterior.LandingClearance`) | z -20.65, depth 3.30 | z -21.23, depth 3.88, matching the landing |
| Corbels under the balcony | 3 prisms without collision | removed |
| Skirt boulders per terrace | 3, one in the climbing lane | 2, at the corners; the middle of each face is a clean lane |
| Rear walls | built from the last three terraces | explicit walls behind the whole upper passage, so the way up stays open |
| East shoulder rock | y 3.4, height scale 8.2 | y 2.6, height scale 7.0, kept below the foot of the incline |
| Balcony exit zone (`TamagochiMotion.RouteOffUpperPlatform`) | z > -20.65 | z > -21.25, covering the deeper landing |

The style is unchanged: the same strata material, rock masses and boulder meshes. The waterfall,
the balcony slab and the surroundings were not moved. Every visible rock that was kept still has
collision. The only rocks removed were the three decorative corbels, which had none.

### Before / after

Passage from the east side of the terraces:

| Before | After |
|---|---|
| ![](images/u2g-stabilization/before-pass.jpg) | ![](images/u2g-stabilization/after-pass.jpg) |

Balcony and landing from above:

| Before | After |
|---|---|
| ![](images/u2g-stabilization/before-balcony.jpg) | ![](images/u2g-stabilization/after-balcony.jpg) |

East view and overview:

| Before | After |
|---|---|
| ![](images/u2g-stabilization/before-east.jpg) | ![](images/u2g-stabilization/after-east.jpg) |
| ![](images/u2g-stabilization/before-above.jpg) | ![](images/u2g-stabilization/after-above.jpg) |
| ![](images/u2g-stabilization/before-player.jpg) | ![](images/u2g-stabilization/after-player.jpg) |

New views of the route itself: Tamagochi eye level from the fifth terrace, the incline from the side,
and the landing looking back down:

![](images/u2g-stabilization/after-tamagochi-l5.jpg)
![](images/u2g-stabilization/after-ramp-side.jpg)
![](images/u2g-stabilization/after-landing.jpg)

## 2. Physical route

### Smoke/staircase failure (peak 1.27 m)

**Root cause.** A Tamagochi with Run 120 / Fly 20 / Power 130 reached the first terrace at
x ≈ -1.91 and started a wall climb onto the second terrace against the middle skirt boulder.
That boulder was rounded and rotated 41°. The U.2F rule "lost contact with climbing surface" then
released the climb, and the route ended. Tamagochi with 40/0/40 and 300/20/300 approached at a slightly
different x and passed.

**Fix.** Geometry only: the skirt boulders were moved to the corners. No climb, jump or flight
values were changed. The same route debug run now reaches the balcony rail with a peak of
8.29–8.30 m for every stat set. Weaker Tamagochi still take longer:

| Run / Fly / Power | Frames to the rail |
|---|---|
| 300 / 20 / 300 | 1436 |
| 120 / 20 / 130 | 1890 |
| 40 / 0 / 40 | 3291 |
| 0 / 0 / 0 | 4643 |

### Approach across the lawn

**Root cause.** Leg 0 of a rock route walked in a straight line to the foot of the rocks
(1.6, -9.4). The "MORI GARDEN" trail-marker post at (2, -5.15) stands on that line. A Tamagochi
that hit the 0.15 m post head-on had no slide, stood for 5.3 s, and dropped the trip
(seed 7, below).

**Fix.** While `TamagochiMotion.CliffApproach` is true (leg 0, on the ground, not climbing),
`GardenEgg` and Mori's movement apply the shared `TamagochiWander.Steer` and `AvoidNeighbors` that
ordinary walking already uses. The rock legs themselves are unchanged.

### Player

**Root cause.** The new 0.73 m rises sit exactly at 0.43 m (`TryStepUp` rise) plus 0.30 m
(capsule radius), so the rim falls on the capsule's equator. The forward sweep after the rise
does not report a hit. The downward probe then starts inside the shelf, reports its top, and
the player was lifted 0.73 m in one frame without a jump.

**Fix.** `TryStepUp` now refuses any support higher than its own rise. Ordinary 0.43 m steps
still work, and smoke-test still passes the island steps and the feeder. The rock steps need the
ordinary Space jump: jump speed 7 against gravity 18 gives a 1.36 m peak.

`staircase-check` now also drives the player from the lawn at the foot of the rocks over all
seven terraces to the incline and up to the balcony. It uses only walking and the ordinary jump
(7 jumps), and allows no frame-to-frame jump larger than the step-up envelope.

### Results

- `staircase-check`: STAIRCASE_OK. This includes the new player route and the existing
  incline, landing and Tamagochi lanes.
- `mountain-check`: 0 failures. Strong and weak Mori reach the rocks. Glider and weak flier Mori
  and a resident reach the balcony (about 65–67 s). There are no teleports and no frames inside
  stone, and the pillar and autonomy scenarios still pass.
- `smoke-test`: passes. On this checkout the music check had failed because the audio was never
  imported (no `.import` files); importing the audio fixed it, with no code change.

## 3. CasualGreeting

**Failure.** `casual-social-check` reported "Normal coordinator did not start CasualGreeting".
The game logic is correct; the test setup was outdated. There were two causes:

1. **Energy below the consent floor.** The check set every Tamagochi to Energy 39, to keep greetings
   apart from companion walks (Energy ≥ 40). Stage 1.8D (`5f5ea43`, `docs/tamagochi-social-reactions-1.8d.md`)
   added invitation consent, which refuses below Energy 50 ("Needs food or rest"). Since then the
   initiator refused before any social executor started. The coordinator logged "Target became
   unavailable before start" and fell back to Sleep. The check was not updated in 1.8D.
2. **Consent clock.** In the game, `socialReactions.Advance` moves the consent clock forward every
   physics frame. The check skips time (+181 s between repeated greetings, +400 s per fixture)
   without frames, so a 12 s recipient hold from the previous greeting stayed active and the
   partner looked unavailable.

**Fix (test only).**

- Fixtures use Energy 55.
- Greeting and walk are both eligible, so the existing personality-weighted subtype order and the
  consent roll use a fixed draw (`ReactionDraw(0)`, already used by `social-reactions-check`).
  The first option offered is Greeting. The introduction fixture and the 300 s autonomy part keep
  normal randomness.
- After each time skip the check calls `socialReactions.Advance(0, …)`, as one game frame would.

Probabilities, thresholds and social logic are unchanged, and no greeting is forced.

Result: 20/20 checks. The 300 s four-Tamagochi autonomy produces real greetings while ordinary
activity stays dominant.

## 4. Navigation: short stops during Leisure

### Measurements

The garden navigation observer (`GardenGame.NavigationChecks.cs`) keeps its true-stall rule:
2.5 s of walking intent with less than 0.10 m of movement and no turn. Each stall is now
classified when it ends:

- **resumed:** the block cleared with no replan, e.g. another Tamagochi moved away.
- **replanned:** the walker made a side step or detour (its `ReplanTotal` rose), or the owner
  chose a new goal.
- **executor stopped:** walking intent ended during the stall.

For wander goals the observer also counts goals reached or abandoned after a stall, and goals
that stalled more than once. The stall log now records the executor and, during Leisure, the
destination, waypoint, detour and replans. No criterion was weakened.

### Root causes found

1. **Trail-marker post on the rock approach** (seed 7). A 5.3 s stall and an abandoned trip.
   Fixed by the approach steering in section 2.
2. **First Leisure leg was treated as authored geometry.** All Leisure legs passed
   `authoredLeg:true`, so the walk from wherever the Tamagochi stood to the first waypoint skipped the
   path check and the detour that `Reachability` had used to accept the destination. Now only
   legs between authored waypoints are authored; the approach is planned. This is a one-line
   change in `TamagochiLeisure.Step`.
3. **Neighbour block near the bed** (seed 31, still present). A resident walking to route-2's
   first waypoint (36, 5) meets another Tamagochi within 0.6 m in front, and `AvoidNeighbors`
   deflects it about 42°. The block clears without a replan after about 2.7 s. The walker's own
   stall window is 2.5 s, the same as the observer's, so this shows as a stall by definition. It
   is a temporary block between two Tamagochi, not a geometry or route failure. Changing neighbour
   avoidance would change the U.2B architecture, so it is left as is and reported.

### Results (600 s, four Tamagochi, `tiny-input-main` copy)

| Seed | True stalls | Longest | Outcome | Leisure ok / failed |
|---|---|---|---|---|
| 31 | 2 (same spot, 0.3 s apart) | 2.7 s | resumed, neighbour block cleared | 14 / 0 |
| 7 | 0 (before the fixes: 1, 5.3 s, trip abandoned) | — | — | 13 / 0 |
| 1234 | 0 | — | — | 11 / 0 |
| 99 | 0 | — | — | 12 / 1 |

There were no invalid water entries and no unsupported frames in any run. The strict autonomy
criterion "no true stalls" still fails for seed 31. It is reported, not relaxed.

## 5. Regression results

All runs used copies of `artifacts/tiny-input-main/pet.json` or synthetic profiles. The source
hash stayed `0B64BF…`.

| Check | Result |
|---|---|
| smoke-test | OK |
| staircase-check | OK, including the new player route |
| casual-social-check | OK, 20 checks |
| social-reactions-check | OK |
| mountain-check | OK, 0 failures |
| garden-navigation-check, 600 s, 4 seeds | scenarios OK; autonomy as in section 4 |
| expedition routes / expedition water | OK |
| companion-walk-check | OK |
| activity-check | OK |
| carry-check (+ expedition team) | OK |
| stadium-check (races, Karate) | OK |
| editor-fixes-check, player-stars-check | OK |
| Jump / Flight / Climb physics scenes | OK (27 landings; 84 trajectories; box, cylinder, contact loss) |
| C# tests | 1206 passed; navigation 31 passed |
| Python Tamagochi Editor tests | 107 OK |
