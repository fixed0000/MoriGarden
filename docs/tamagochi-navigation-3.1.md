# Garden navigation — stage 3.1

Goal: reliable, natural ordinary walking for Mori and the garden residents (needed before 1.8B shared walks), without a new global AI, without new geometry, and without touching jumps, swimming, flight, expedition graphs or saved place IDs.

## 1. Navigation architecture before the change

| Subsystem | Goal source | Movement | Path check | Stuck handling |
| --- | --- | --- | --- | --- |
| Wander (Mori) | `TamagochiWander.PickGoal` → `KeepInGarden` | `TamagochiWander.Steer` → `AvoidNeighbors` → `TamagochiMotion.Step` | 12 random candidates; zero-width ray at 0.2 m; 1.15 m body test; **farthest passing point wins** | `BlockedTime>0.7` → new goal |
| Wander (residents) | `TamagochiWander.PickGoal` (no `KeepInGarden`) | same | same | `BlockedTime>0.75` → new goal |
| Leisure | `LeisureDestinationCatalog` routes / sky spots | `Steer` → `AvoidNeighbors` → `Step` | `ReachableRoutes`: floor under each waypoint only | distance to waypoint not shrinking for 2.5 s → cancel |
| Watering | `WateringCan.MakeTreeRoute`, `DryRoute`, `Around` | `WalkTo` / `CarryTo` with `Steer` | authored dry waypoints | own stage timers |
| IslandNap | `IslandBank`/`IslandSteps`/`IslandLanding` | `Steer` on land, special stone hops | none on approach | approach timer, `BlockedTime>2.7` |
| Player call | `GardenGame.callTime` / `GardenEgg.Call` | `Step` (no steering) | none | call timer |
| CasualSocial | `TamagochiCasualSocial` | `MoveAndCollide` | own short direct-surface check | cancels on obstacle |
| Expedition | `ExpeditionNavigation` (`AStar3D`) | `ExpeditionCompanion` with `Steer` | graph | own replanning |

`TamagochiWander.Steer` is shared by eight executors (Mori, residents, Leisure, Rest, WateringCan, IslandNap, music group, expedition companions), so it was changed conservatively.

## 2. Reproduced causes (measured before any change)

All measurements come from the new `--garden-navigation-check` scene run on the **old** navigation code with a passive observer (`TamagochiMotion.LastRequest/StepCount`, leisure counters), the same seed and the same copied save.

1. **Dry Wander walked into the pond.** A Wander goal on the far side of the pond was followed in a straight line: `Steer` only reacts to walls, and water is not a wall. `pond-boundary`: 1 invalid water entry, goal never reached in 40 s.
2. **Unreachable goals were pushed against for the whole timeout.** Behind a long wall or inside an enclosure the body slides along the collider, so `TamagochiMotion.BlockedTime` (low speed) never fires and no new goal is chosen. `narrow-gap`/`enclosed-goal`: 25 s timeout, up to 6.1 s of pressing with < 0.4 m progress.
3. **Leisure cancelled correct detours.** The stuck rule was "distance to the waypoint did not shrink for 2.5 s". Turning in place (`TamagochiMotion.Step` zeroes motion while the heading error > 1.05 rad, turning at 1.65 rad/s) and any detour that briefly increases the distance both count as "stuck". `leisure-detour` (a 6 m wall across route-0): cancelled after 30.5 s.
4. **Leisure offered routes it could not walk.** `ReachableRoutes` only checked floor under the four points. The last anchor of `garden/leisure/route-2` (36, 0, 41) lies **inside the convex collider of the scenery prism at (34, 2.1, 42.5)** (16 × 12.4 × 8). The floor ray starts inside that convex shape, so it "found floor"; every route-2 walk ended in "Leisure route blocked" 4.5 m short of the anchor.
5. **Head-on crawlers deadlocked.** Two crawling Tamagochi use a 0.28 m contact capsule offset 0.17 m forward, so they touch at 0.9 m centre distance, while `AvoidNeighbors` only looks 0.60 m ahead. Previously hidden by Leisure's instant cancel; it became visible once Leisure stopped giving up on the first stall.
6. PickGoal's "prefer the farthest" rule plus a zero-width ray made it likely to pick a goal right behind the obstacle that had just blocked the walker.

Not reproduced: problems around the feeder, the bed or ordinary trees (all reached in both versions), unsupported positions, invalid deep water in Coastal Cove.

## 3. Changed files

| File | Change |
| --- | --- |
| `Scripts/TamagochiGroundNavigation.cs` (new) | Bounded ground checks on real colliders: `CheckPoint`, `CheckSegment`, `FindDetour`, `SideStep` |
| `Scripts/TamagochiNavigationRuntime.cs` (new, Godot-free) | `TamagochiNavigationProgress`, `TamagochiWanderChoice`, `DetourSideMemory`, `ProblemGoalMemory` |
| `Scripts/TamagochiWander.cs` | New checked `Pick`, `Next`/`Track` route following, side memory in `Steer`, safe-footing filter for detours, diagnostics. Legacy `PickGoal` kept as last-resort fallback |
| `Scripts/TamagochiLeisure.cs` | Path-checked, cached route availability; progress measured toward the current aim; bounded replans; diagnostics |
| `Scripts/GardenGame.MoriMovement.cs` | Mori uses `Pick`/`Next`/`Track`; plans toward the `KeepInGarden` point |
| `Scripts/GardenEgg.cs` | Residents use the same `Pick`/`Next`/`Track`; read-only accessors and a test hook |
| `Scripts/GardenGame.Travel.cs` | Zone change clears runtime routes, problem goals and the reachability cache |
| `Scripts/TamagochiMotion.cs` | Read-only telemetry (`LastRequest`, `StepCount`) |
| `Scripts/GardenGame.Activities.cs`, `TamagochiEditorBridge.cs`, `GardenGame.EditorSync.cs` | Read-only `navigation` snapshot per Tamagochi |
| `Tools/tamagochi_editor.py` | Experience → **Navigation** tab (read-only) |
| `Scripts/GardenGame.NavigationChecks.cs` (new) | `--garden-navigation-check` scene: probes, scenarios, integration, autonomy, criteria |
| `Tests/TamagochiGroundNavigationChecks.cs`, `Tests/test_tamagochi_editor_navigation.py` (new) | Pure and editor tests |

## 4. Goal selection (ordinary Wander)

`TamagochiWander.Pick(actor, center, radius, adjust, random)`:

1. 12 random candidates in the existing ring (0.38–1.0 × radius; Mori 5.4, residents 4.7).
2. Mori's candidates go through `KeepInGarden` **before** they are checked, so the checked point is the walked point.
3. Rejected: bed area, pond (unless already swimming), closer than 0.6 m, recent problem goals.
4. `CheckPoint`: inside the area bounds, real floor, `normal.Y ≥ 0.7`, rise ≤ 0.6 m / drop ≤ 1.1 m, not pond water, the actor's own `CollisionShape3D` fits (shape query, floor collider excluded).
5. `CheckSegment` from the actor, or one `FindDetour` point when the straight walk fails.
6. Choice: `TamagochiWanderChoice` picks a random distance band (near/middle/far) and then a random point in it — no automatic farthest or nearest. A test RNG can be injected; the game keeps `GD.Randf`.
7. No safe candidate: stand for 1.5–2.5 s and look again (no fake movement). After three empty picks in a row the legacy picker is used once, so a Tamagochi can never be trapped on a raised surface.

## 5. Surface and segment checks

`CheckSegment` samples every ≤ 1.25 m (max 12 samples), checks footing, slope, height change (0.28 m + 0.62 m per metre) and water at each sample, and sweeps the real body between samples with `TestMove` (faces with `normal.Y < 0.58` block). The final point also checks body overlap. A 0.2 m gap is rejected for Mori's 0.28 m body; 1.2 m passes. Water is rejected only for dry walking: swimming, island crossings and cliff routes keep their own executors.

## 6. Detours and oscillation

* `Steer` (shared): unchanged straight-line and bed logic. When blocked, `DetourSideMemory` keeps the last side first for 1.4 s and tries all of that side's angles before the other side; a detour angle must have floor below it and must not lead into the pond when the goal is dry. Three side flips within 4 s → `Steer` returns zero, which every owner already handles (Wander picks a new goal).
* Wander/Leisure local routes hold at most one runtime detour point (`FindDetour`: offsets 1.3/2.4/3.6 m on both sides, both legs path-checked). Nothing is stored in `PetState` or JSON.
* Replanning after a lack of progress: around static geometry when the straight path is blocked, otherwise a 0.85 m side step to the walker's own right (another Tamagochi is in the way; two walkers meeting head-on pass on opposite sides).

## 7. Progress monitoring and cancellation

`TamagochiNavigationProgress` (per walker): **Stalled** when the walker asks to move but neither moves 0.10 m nor turns 0.35 rad for 2.5 s; **NoRouteProgress** when the distance to the *current aim* (detour point or waypoint) does not improve by 0.35 m for 8 s. Standing intentionally is Idle; turning in place is progress; a detour that moves away from the final goal is progress because it is measured toward the detour point.

Per goal: at most 2 replans, then the goal is remembered as a problem for 20 s (6 entries max), the route is released and control returns to the normal AI. `TamagochiMotion.BlockedTime` stays as before for every physical executor; for Wander it now also marks the goal as a problem. No Personality, memory, Joy, habit or experience change for a navigation failure.

## 8. Leisure

* IDs, order and coordinates of the eight destinations are unchanged (pure test `Nav Route G`).
* A route is offered only if every anchor has footing **and** actor → first anchor and anchor → anchor are passable directly or with one detour (cached per walker for 8 s / 2.5 m). Before the anchor fix this excluded `route-2` (anchor inside the prism) instead of starting and failing it.
* Arrival is still judged only at the real anchor (0.24 m) and the existing pause/finish sequence is unchanged; completion, place memory and habit credit happen only on real arrival. A cancelled route records no success, no habit credit and no preference change (checked: `learned=false`).
* The 300 s timeout is kept.

## 9. WateringCan, IslandNap, Coastal Cove, social

* WateringCan keeps `MakeTreeRoute`/`DryRoute`/`Around`; only the shared `Steer` changes apply. No navigation bug was reproduced there; its regression is covered by the smoke test.
* IslandNap keeps its approach timer, stone hops and landing; only `Steer`'s detour filter applies on land.
* Coastal Cove: 120 s of Mori autonomy, 0 frames in water deeper than `MaxWadingDepth`, 0 unsupported frames, before and after.
* Casual social, introductions, ball and music: Wander code is not reached while `GardenSocialUses` owns the actor (unchanged early return). The full `--casual-social-check` regression is in §11.

## 10. Diagnostics

Tamagochi Editor → Experience → **Navigation** (read-only, per selected Tamagochi): current activity, navigation owner, target, waypoint, remaining waypoints, detour, detour side, BlockedTime, stall time, replans, last failure, last goal choice, reached destinations, safe cancellations, total replans; plus the Leisure route block. Never written to saves or edit requests (`test_tamagochi_editor_navigation.py`).

## 11. Results

### Physical probes (real colliders, Mori's real capsule)

A safe point · B missing support · C obstacle · D 0.2 m gap rejected · E 1.2 m gap accepted · F pond rejected for dry land · G 20° slope accepted · H 55° slope rejected · I 1 m step rejected · M detour points path-checked — **all pass, 80 physics queries in total**.

### Scenarios, before → after (same seed, same copied save)

| Scenario | Before | After |
| --- | --- | --- |
| open ground | Reached 12.6 s | Reached 12.6 s |
| tree (next to the feeder) | Reached 12.8 s | Reached 12.7 s |
| feeding area | Reached 16.9 s | Reached 16.6 s |
| bed | Reached 19.0 s | Reached 17.2 s |
| pond boundary (goal across the pond) | **1 invalid water entry**, timed out 40 s | 0 water entries, impassable goal replaced at once |
| narrow gap (0.2 m) | pressing 3× up to 6.1 s, timed out | replaced at 0.1 s, then ordinary wandering |
| wide gap (1.2 m) | Reached 18.3 s | Reached 18.1 s |
| short wall | Reached 22.0 s | Reached 21.1 s |
| enclosed goal | pressing, timed out | replaced at 0.1 s |
| two Tamagochi head-on | timed out 25 s | both reached 19.4 s (one 3 s wait, then side step) |
| three Tamagochi crossing | Mori reached; residents still walking at 25 s | same; no stall ≥ 4 s |
| standing Tamagochi ahead | Reached 19.7 s | Reached 20 s |
| Leisure route-0 (4 anchors) | Reached 140 s, experience recorded | Reached 140 s, experience recorded |
| Leisure with a 6 m wall | **cancelled 30.5 s** | **Reached 149 s**, experience recorded |
| Leisure fully blocked | cancelled 30.5 s, no experience | cancelled 58 s (2 replans), no experience |
| Leisure route-2 forced | cancelled (anchor inside scenery) | cancelled safely; no longer offered |
| Coastal Cove 120 s | 0 deep water | 0 deep water |

### Integration (Godot)

Route C: first anchor unreachable → 0 destinations offered although every anchor has floor · Route F: obstruction removed → destinations return · player pickup releases the walk, no stale route after set-down · garden transition drops the runtime route · editor rebind keeps walking with the new PetState — **all pass**.

### Four-Tamagochi autonomy, 600 simulated seconds, normal `_PhysicsProcess`

| Metric | Before | After |
| --- | --- | --- |
| Leisure routes completed | 10 | 14 |
| Leisure routes failed | 3 | 0 |
| True stalls (2.5 s, no move/turn) | 0 | 0 |
| Longest low-progress pressing | 5.5 s | 5.9 s |
| Invalid water entries | 0 | 0 |
| Unsupported frames | 0 | 0 |
| Distance walked | 733 m | 741 m |
| Wall-clock time for the run | 144 s | 149 s |

The final verification run (`MORI_NAV_ASSERT=1`) passed all 11 probes, 5 integration checks and 17 acceptance criteria with 0 failures.

## 12. Performance

Expensive checks run only when a goal or route is chosen or replanned. A Wander pick is ≤ 12 candidates × (2 queries + ≤ 10 for its segment); the per-frame cost while walking is unchanged except one floor ray per tried detour angle when `Steer` is already blocked. Leisure availability is cached per walker. The 600 s four-Tamagochi run took 149 s wall-clock vs 144 s before (+3.5 %), with another Godot instance sharing the CPU in both runs.

## 13. Save protection

Real saves were checksummed and backed up before testing; all scene tests ran on a copied save in an isolated `artifacts/` profile. No navigation data is serialized (pure test `Nav V`); the save format is unchanged.

## 14. Known limitations

* `garden/leisure/route-2`'s last anchor was (36, 0, 41), inside the scenery prism at (34, 2.1, 42.5). Decision: the anchor moved to (36, 0, 36), 2.4 m in front of the prism; the ID and the other anchors are unchanged, so saved place memories stay valid.
* Two crawlers meeting exactly head-on wait ~2.5 s before stepping aside; `AvoidNeighbors`' 0.6 m look-ahead is shorter than the crawl contact reach (0.9 m). It was left unchanged because music, ball and social approaches rely on it.
* `FindDetour` is one point; long concave obstacles (the pond) are handled by not choosing goals behind them, not by routing around them.
* One fixture was adjusted: `--place-preferences-check` froze a walker for 3.5 s and expected the old 2.5 s cancel; it now allows 12 s for the two bounded replans. Its assertions (safe cancel, "Leisure route blocked", no experience) are unchanged and pass.
* `--needs-check` and `--personality-check` fail on the original code as well (see §15); they are unrelated to navigation.

## 15. Separate tasks for stage 3.2

* Cliff/balcony route and summit detection (`TamagochiMotion.CliffTarget`/`BalconyTarget`) were not touched.
* Jump launch from the mountain and the upper platform exit (`RouteOffUpperPlatform`) were not touched; navigation only plans on ordinary ground.
* IslandNap stone hops were not touched.
