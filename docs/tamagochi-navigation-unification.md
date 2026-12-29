# Tamagochi navigation unification (U.2B)

## Before the change

Two route executors grew independently.

| | Garden (`TamagochiWander`) | Expedition (`ExpeditionCompanion`) |
| --- | --- | --- |
| Route source | local: straight leg, or one detour point from `TamagochiGroundNavigation.FindDetour` | `ExpeditionNavigation.Path` on the shared `AStar3D` dry-land graph |
| Reachability | `CheckSegment` from the body to the goal | nearest graph node to the body and to the goal, assumed reachable |
| Progress | `TamagochiNavigationProgress` (fixed 0.10 m / 2.5 s, 0.35 m / 8 s) | own `stuck`/`failures` timers on `GroundSpeed < 0.13` |
| Stuck recovery | two replans, then `ProblemGoalMemory` | after 3 s: `Repair` **disconnected the graph edge for the whole team, permanently**, then the goal was swapped for `nav.Nearest(Goal)` |
| Arrival | `ArrivalRadius` from the goal | reaching the last path point, which could be a different, nearest point |
| Cancellation | `ClearRoute()` without a reason | path arrays reset in several places |

Other movers used a third and fourth variant: Leisure had its own progress, replan counter and detour point; Rest, item interests (`TamagochiInterests`) and the pillar visit walked without checks or shared a `TamagochiWander` passed in by the owner.

Problems this caused: a slow crawler could be counted as stuck by the expedition's speed threshold; a single Tamagochi blocked by a transient obstacle removed a valid edge for every companion until the area was rebuilt; the nearest graph point could replace the requested goal and count as arrival; route state survived pickup, sleep and special traversal in some owners.

## Shared layer

`TamagochiRoute<T>` (`Scripts/TamagochiNavigationRuntime.cs`, Godot-free) is the single runtime state for one movement owner. It does not plan; route providers fill it.

- **Goal and waypoints are separate.** `Goal` is the original request. `SetPath` stores intermediate points; `Aim` advances through them. Only `Complete(position, radius)` against the original goal, with a height check (< 0.6 m), reports arrival. A partial route never completes the goal.
- **Status:** `Idle`, `Planning`, `Moving`, `Arrived`, `Unreachable`, `Cancelled`, plus `ReplanReason`, `CancelReason` and `Failure`.
- **Progress:** `TamagochiNavigationProgress` is used by every owner through `Track(..., pace)`. The movement and improvement thresholds scale with the Tamagochi's measured `TamagochiWalkingPace` (clamped to the previous fixed values), so a slow or crawling Tamagochi that keeps moving is not stuck. Turning in place and waiting with no movement intent are not stalls. `Stalled` (no movement or turn for 2.5 s) and `NoRouteProgress` (no improvement toward the current aim for 8 s) are reported separately.
- **Bounded recovery:** `Retry(reason)` rebuilds the route at most `RetryLimit` (2) times per goal, then `Fail` marks the goal `Unreachable` and records it in the owner's `ProblemGoalMemory` (20 s, 1.2 m). Owners that follow a moving target (call, follow) may reopen it once the memory expires.
- **Detour sides:** each route owns a `DetourSideMemory`; oscillation between sides counts as a failed attempt.
- **Cancellation:** `Cancel(reason)` releases the path, progress and side memory and keeps the reason for diagnostics.

`TamagochiWander` is now the garden route provider on top of `TamagochiRoute<Vector3>`: checked `Pick`, `Next` (plans with `CheckSegment`/`FindDetour`; `authoredLeg` skips the check for authored itineraries), `Track`, `Steer`. `Steer` caches its body sweep for 0.11 s while the body and request stay the same, so the obstacle probe is not repeated every frame.

`ExpeditionCompanion.WalkGround` uses the same `TamagochiRoute<Vector3>`, with `ExpeditionNavigation.Plan` as its provider and the same `TamagochiWander.Steer` for local obstacles.

## Route safety

`ExpeditionNavigation.Plan(actor, goal, blocked, out reason)` checks with the garden's `TamagochiGroundNavigation` and the actual body:

1. The goal itself: `CheckPoint` (support, body clearance, water, bounds) at the requested height. A goal with no support at its elevation is rejected; the provider never substitutes another point.
2. From the Tamagochi's real position to up to three nearby graph connectors (`CheckSegment`: real collisions, slope and step height, water, bounds).
3. From the graph to the goal, the same way.
4. The first and last graph edges again with the real body.

Reasons are distinct: `unsafe goal`, `goal has no support at its requested elevation` (the goal cannot be reached; the owner fails at once), versus `no safe connector from Tamagochi to graph`, `no safe connector from graph to goal`, `no graph path between safe connectors` (no route right now; the owner retries within the limit). `NavigationContext` for an expedition area carries its bounds and its water depth.

## Temporary obstacles

`ExpeditionNavigation.Repair` is removed. When a companion makes no progress on a graph edge, that edge goes into the companion's own `blockedEdges` for 6 s. `Plan` excludes it through `AStar3D._FilterNeighbor` for that query only; the shared graph is never changed. Other companions still use the edge, and the same companion can use it again after the block expires. Only static geometry built into the graph is permanent.

Dynamic obstacles: other Tamagochi through `TamagochiMotion.AvoidNeighbors`; the player in expeditions through the companions' existing sidestep (in the garden the player is on collision layer 2 and does not block Tamagochi); toys, items, trees and stones through real collisions in `CheckSegment` and `Steer`.

## One owner of movement

Garden owners report whether the ordinary ground route drove the body this frame (`usingGroundRoute`). When another action takes over (pickup, sleep, social actions, items, rest hop, pillar route, cliff route, authored platform exit, swimming, flight, climbing), the route is cancelled with a reason. The expedition companion cancels its route when held, on intent change, during water crossings and while airborne or climbing, and on `Reposition`. `SwitchZone` cancels Mori's route and forgets problem goals.

No route recovery teleports. The previous expedition fallback that swapped the goal is gone; `Recoveries` stays 0 in all checks. Explicit placement on load, area transitions and `Reposition` remain as before.

## Consumers

| Consumer | Provider | Shared rules |
| --- | --- | --- |
| Mori, garden residents (Wander, player call) | `TamagochiWander` | `TamagochiRoute`, pace-aware progress, retries, problem goals |
| Leisure itineraries | `TamagochiWander` with `authoredLeg` | same; its own stops and pauses are kept |
| Rest approach, item approach (`TamagochiInterests`) | own `TamagochiWander` | same; cancelled on hop / interaction distance |
| Pillar and mountain visits | own `TamagochiWander` per visit | same; climbing and flight own their legs |
| Shared rest, companion walk, observation | `TamagochiWander` per walker | pace-aware `Track` |
| Expedition companions, discoveries, social pairs | `ExpeditionNavigation.Plan` | `TamagochiRoute`, local edge blocks, retries |

Interaction distances and goals stay with each action. Formation goals in expeditions are cached while the desired point moves less than about 0.35 m, so a walking player does not trigger a new plan every frame.

## Kept differences

- The garden keeps local routes (a direct leg or one detour point); the expedition keeps its `AStar3D` graph. Both are route providers for the same runtime.
- Authored routes keep their own geometry: Leisure itineraries, `RouteOffUpperPlatform` exits, cliff and pillar routes, watering and island routes, expedition water crossings.
- Physical capabilities (`TamagochiWalkingPace`, swimming, jumping, flight, climbing) are unchanged. Navigation only reads the walking pace for progress thresholds and does not choose new actions.

## Diagnostics

The Tamagochi Editor's existing read-only Navigation section now shows route status, last replan reason, last cancellation reason and no-progress time, in addition to target, waypoint, remaining waypoints, detour side, stall time and failures. Expedition companions publish the same fields. No new interface was added.

## Checks

New and extended checks:

- `Tests/TamagochiGroundNavigationChecks.cs` (`--navigation-check`, 31 checks): a partial route neither replaces nor completes the original goal; completion checks height; cancellation releases the path with its reason; repeated blocks end in a bounded `Unreachable`; another Tamagochi's route is not affected by one Tamagochi's problem goal; a measured slow crawl is progress.
- `--windfall-meadow-check --expedition-routes` (`Scripts/GardenGame.ExpeditionRouteChecks.cs`), in the real meadow with three companions: a per-query edge exclusion leaves the team graph unchanged; a companion with Run 35 is blocked by a wall at its goal, keeps the original goal, ends `Unreachable` without a false arrival, while a companion with Run 667 reaches its own goal independently; after the wall is removed the original goal is reached without a jump in position (max step < 0.12 m); with the player standing on the route the companion passes at 0.65 m and arrives; pickup releases the route; 360 s of camp autonomy with three Tamagochi stays on dry land, no relocation, `Recoveries` 0.

Results on this branch (generated saves or copies only; the copied source save hash is unchanged):

| Check | Result |
| --- | --- |
| C# unit tests | 1206 passed |
| `--navigation-check` | NAVIGATION_OK 31 |
| Python Tamagochi Editor tests | 107 passed |
| `--expedition-routes` | EXPEDITION_PLAYER_BLOCK 0.65 m, EXPEDITION_NAVIGATION_OK |
| `--expedition-water` | EXPEDITION_SWIM_BOUNDARIES_OK, EXPEDITION_WATER_OK |
| `--garden-navigation-check` (600 s) | all scripted criteria pass (open ground, tree, feeder, bed, gaps, detours, enclosed goal, head-on, crossing, standing Tamagochi, pond boundary, leisure routes, blocked leisure); see autonomy below |
| `--water-check`, `--mountain-check`, `--pond-check`, `--gardens-check` | OK |
| `--carry-check` | EXPEDITION_TEAM_OK, CARRY_CHECK_OK |
| `--companion-walk-check` | OK, 15 checks |
| `--toy-autonomy-check` (1800 s) | OK, 0 route failures |
| `--activity-check` | OK (300 s stability, urgent route cancellation) |
| `--crawl-held-check`, `--editor-fixes-check` | OK |
| `--stadium-check` | STADIUM_OK (race and karate) |
| Jump, Flight, Climb physics scenes | JUMP_PHYSICS_OK, FLIGHT_PHYSICS_OK, CLIMB_PHYSICS_OK |

Failing on `main` (5301235) in exactly the same way, not caused by this stage:

- `--smoke-test` and `--staircase-check`: the balcony cliff route peaks at 1.27 m and does not reach the rail. The test drives `TamagochiMotion.CliffTarget` directly; it belongs to the climbing work (U.2F).
- `--casual-social-check`: "Normal coordinator did not start CasualGreeting".

Garden autonomy (600 s, four Tamagochi): the criterion "no true stalls" is not met on `main` either. `main`: 1 stall of 2.6 s; this branch: 2 stalls (longest 2.7 s, both in Leisure, both recovered by a replan). No invalid water entries, no unsupported frames, Leisure completed 13 times without a failure. A "true stall" in that observer is 2.5 s without movement, which is also the detection window, so any brief block is counted even when it is recovered.
