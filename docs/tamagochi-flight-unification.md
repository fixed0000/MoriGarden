# Tamagochi flight unification (U.2E)

## Shared free-flight profile

Garden and expedition flight use the same launch and glide parameters in
`TamagochiTraversalProfile`. The existing perch takeoff scales from 2.1 to 3.0
world units/s vertically and from 1.75 to 3.6 horizontally. Glide pace scales
from 1.9 to 4.6, horizontal acceleration or deceleration is limited to 3.3,
and descent is capped between 2.7 and 1.1. Gravity is 18 during ascent and
scales from 8 to 4 during descent. The gravity step is split at the apex
to prevent a stronger flier from descending earlier due to frame rounding.

The step updates velocity, sweeps vertically, then sweeps horizontally when
still airborne. Landing time and range depend on the starting and landing
heights and the simulation step. The collision sweep uses the Tamagochi's actual
body shape. An obstruction can end a glide and leave the Tamagochi falling.
A successful ground landing clears both airborne states without the
rebound reserved for ordinary jumps.

A suitable perch can launch a Tamagochi even at zero Fly. The existing garden
edge and bed eligibility checks remain at **120 Ability** (395 Points).
Beds and ordinary edges retain their authored impulses and approach
conditions. An expedition can consider flight at **100 Ability**
(329 Points). It can select the option only if the sweep reaches a safe
landing near the opposing bank. Personality and judgment still affect
the decision score. They do not enter the motion step. A crossing keeps
its launch heading and ends in existing water recovery if it fails.

`FlightSkill = clamp(FlyAbility / 450, 0, 1)` reaches its cap at **1,483
Points**. Further Fly training leaves free-flight acceleration, speed,
descent, duration and range at their caps for a fixed launch. Race pace
continues to rise through the full Ability scale. The separate race gate
at 450 Ability retains the existing full-course trajectory. Weak entrants
leave the edge of the Stump Valley platform before their flight falls away.
The lane, rim clearance, course timing, fallback, Stamina and rewards
still belong to the race system.

## Original-game references

The [Tamagochi Island Info Center](https://chao-island.com/info-center/basics/stats.html)
lists 100 Fly Points for garden flight. The [Stats wiki](https://chao-island.com/wiki/Stats)
lists a threshold past 134 Points for ledge flight in GC and HD releases.
The [SA2 race guide](https://chao-island.com/info-center/training-sa2/races.html)
confirms the role of Fly on airborne descents. These sources do not settle
the exact stock Steam garden threshold or a SADX PC equivalent. The
MoriGarden cutoffs and motion coefficients remain project-specific.
See also [the original-stat reference](tamagochi-original-stat-reference.md).

## Verification

- `FlightPhysicsCheck.tscn` checked all Fly Points from 0 through 3266,
  the three Ability boundaries, the plateau, and 84 clear landings at
  three step sizes. The measured landings matched the body sweeps.
  Wall contact, water recovery, and return to regular movement passed.
- Windfall Meadow checked a real companion's 12.89-unit crossing from
  a test ledge, rejection of a farther target, exact dry landing and
  completion. Its existing jumping, swimming and retreat checks passed.
- Mountain and pond scene checks passed on an isolated copy. Mori and
  the residents took off from rocks, the balcony and pillars and
  returned to normal activities. The FIX.3 sleep-support check passed.
- Both entrant profiles finished the real Stump Valley audit. An
  independent fixed-seed comparison against pre-change main found
  identical per-frame positions, pace, traversal phases, Stamina and
  race results on all four Beginner courses. Stadium and the legacy-save
  results and rewards audit passed.

The broad console suite reached TinyGarden on both builds and failed in
`TinyGardenSimulationChecks` on different assertions. The candidate failed
the independent-movement check, and the pre-change build failed the sleep
check. This stage leaves the TinyGarden code and tests untouched.
