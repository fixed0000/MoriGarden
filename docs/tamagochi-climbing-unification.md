# Tamagochi climbing unification (U.2F)

## Shared profile

`TamagochiTraversalProfile` uses the existing normalized Power and Stamina
abilities. The base ascent remains `0.19 + PowerAbility * 0.0023` world
units/s. Descent is 1.3 times that pace. A pull-up takes
`clamp(1.05 - 0.45 * clamp(PowerAbility / 600, 0, 1), 0.6, 1.05)` seconds.
The grip budget is `10 + 0.04 * PowerAbility + 0.01 * StaminaAbility`
seconds. Multiplying by the ascent pace gives the height used to screen
potential faces. A Tamagochi with zero Power and Stamina can still attempt a
1.7-unit pillar. The ideal ascent estimate divides the rise to the hanging
position by the shared pace, then adds the pull-up duration. Approach,
obstructions and retries are outside that estimate.

The grip budget is an eligibility check against the difference between
the foot of a face and its top. Supported climbs have no grip countdown
that makes the Tamagochi fall. South pillar cylinders start at the lawn plane.
Their approach also checks actual floor height at the selected side.
The upper landing must accommodate the actual body and have flat support.
The same body sweeps measure real motion along the face, over the top and
back down. A shape probe covers rounded edges where a centre-line ray
misses existing contact. Short gaps have a bounded grace period. A missing
face, unsupported top or stalled climb releases the body to ordinary
gravity. A blocked mount does not advance its pull-up pose timer.

The shared garden and race animation retains the distance-driven limb
cycle. Garden mount and dismount use the existing pull-up pose with progress
from collision-limited movement. Mori and residents use the same executor.
Existing approach routes, perch reservations, weights, flight rolls and
activity cadence remain in place.

## Other contexts and original-game evidence

Race ascent pace and mount duration still come from the shared profile.
The track owns lane position, wall contact, mounting and the fallback
wall on Stump Valley. Garden reach limits do not apply to exhausted
entrants. Windfall Meadow already describes climbable crags, approach
anchors and alternate routes. The adventure executor does not climb them
yet, so U.2F adds no new action there.

The [SA2 race guide](https://chao-island.com/info-center/training-sa2/races.html)
and [Tamagochi Island race reference](https://chao-island.com/wiki/Chao_Races_%28SA2%29)
attribute faster climbing to Power. The
[original stat reference](tamagochi-original-stat-reference.md) records the
unverified Windows thresholds and the lack of a confirmed SADX PC climb
curve. The speeds, grip budget and world-unit geometry here are
MoriGarden coefficients.

## Verification

- The expanded `--climbing-check` samples every Power value at five
  Stamina levels and every Stamina value at five Power levels. It verifies
  monotonicity, relative height and shared race pace.
- `ClimbPhysicsCheck.tscn` exercises low and high faces, box and cylinder
  colliders, mounting, dismounting, wall removal and a blocked landing
  with actual Godot collision bodies at 30, 60 and 120 Hz.
- The real garden checks cover Mori, residents, mountain steps, the
  balcony, nine accessible southern pillars, pickup interruption,
  return to autonomy, and the existing choice to fly or descend.
- Fixed-seed comparisons against pre-change `9e0463e` produced matching
  per-frame position, speed, traversal phase, Stamina and results hashes
  on all four Beginner courses.
- Targeted ground movement, jump, swim, flight, travel, sleep-support and
  Stadium checks passed on isolated profiles.
