# Autonomous climbing and shared race traversal

## Scope and references

Garden climbing is a MoriGarden extension, not a claim that vanilla SADX/SA2
autonomously use these garden rocks and pillars. Reviewed on 2026-12-11:

- [Tamagochi Island stats](https://chao-island.com/info-center/basics/stats.html)
  confirms that Power improves race cliff climbing speed.
- [SA2 races](https://chao-island.com/info-center/training-sa2/races)
  identifies cliff climbing as a Power obstacle, including Garnet.
- [Stats wiki](https://chao-island.com/wiki/Stats) was requested but its body
  could not be retrieved reliably. It is not evidence for numerical constants.
- [SA2 Mod Loader](https://github.com/X-Hax/sa2-mod-loader) and
  [SADX Mod Loader](https://github.com/X-Hax/sadx-mod-loader), particularly their
  `include/SA2Structs.h` and `include/SADXStructs.h`, expose Tamagochi data/motion
  structures. Those declarations do not establish the world-unit speed curve below.
- [Tamagochi Modding Docs](https://nostalgianinja.github.io/ChaoModding_Docs/)
  includes CWE-specific APIs. No CWE climbing rules were imported.

No frame-by-frame original PC footage reconstruction was verified. The shared
procedural animation is an approximation; do not label it an exact recovered
SADX/SA2 motion or label MoriGarden coefficients as original game formulas.

## Selection and approach

`TamagochiPerchChoice` considers ability, current Energy/Fullness/Joy, Energetic,
Curious, Carefree, Skillful, Solitude and the existing Leisure habit. Selection
occurs only in an available Leisure/Wander window, not during protected actions.
The old separate Power >= 100 / Energy >= 58 route gate and independent timers
are replaced by one per-Tamagochi visit cooldown and bounded decision intervals.
Untrained climbers can reach low pillars; ability still restricts tall faces.

Nine of the ten southern pillars have an accessible foot; the pillar embedded
in the terrace band is excluded. All three available heights are supported.
Claims prevent competing visits to the same place. Stale owners are released.

Candidate sides use the existing ground navigation's support, body sweep,
water and detour checks. Actual route length changes priority. The existing
terrace-end approach is retained. No safe side means rejection, not a fallback
to a blocked nearest point. Runtime approach failures replan bounded hops,
then cancel with a temporary unreachable-place cooldown. Critical needs can
cancel the approach. Pickup releases both active and pending visits.

## Shared motion

`TamagochiTraversalProfile` centralizes MoriGarden tuning:

- Base climbing speed: `0.19 + PowerAbility * 0.0023` world units/second.
- Pull-up: `clamp(1.05 - 0.45 * clamp(PowerAbility / 600, 0, 1), 0.6, 1.05)` seconds.
- Limb cycle: 14 radians per metre actually climbed/travelled.
- Existing Fly normalization: `clamp(FlyAbility / 450, 0, 1)`.

Races retain their existing stamina, energy and form modifiers. Garden reach
uses its existing grip-duration model; no training or stat changes are awarded.
Race obstacle progression and garden CharacterBody movement remain different
owners, but use the same base profile and `RaceClimb`/`WallClimbPose` animation.
The race mount calls the same pull-up pose as the garden.

Garden ascent, alignment, mount, dismount and rim steps sweep the real collider
in substeps <= 5 cm. The body follows the face and can step outward around a
rounded protrusion; it never disables collision to pass a rock. A blocked climb
times out safely. Existing rounded stone skirts now have matching climbable
collisions: formerly their visible surfaces could overlap the body despite the
main terrace collider being clear. Meshes/materials were not changed.

Hands use existing bounded mesh-based reaching; opposite feet alternate. No
extra limbs, stretching or second climbing animation were introduced. The
procedural rig cannot guarantee perfect fingertip contact on every shape.

## Top, flight and return

Pillar visitors look around, turn and walk to a rim. They may descend using
the reverse mount/ascent executor or crouch and take off. Top dwell and flight
choice depend on personality and current condition. Flight is decided again
at the top, not irrevocably before the approach. Rocks pause at the final edge
and also resolve their flight choice using current needs. Flight is optional;
a non-gliding rock exit uses the existing short jump.

Pillar takeoff headings test open space and predicted landing areas. Existing
rock exits retain their established outward headings. Fly changes launch pace,
sink rate, gravity during descent and glide distance; weak fliers can attempt
short flights. Collision and landing use existing movement. Visits release
ownership/cooldown after landing or descent, restoring normal activity choice.

## Files

Runtime: `TamagochiTraversalProfile.cs`, `TamagochiMotion.cs`, `TamagochiPillarVisit.cs`,
`TamagochiRace.cs`, `RaceTraversal.cs`, `ImportedTamagochi.Racing.cs`, `GardenArt.cs`,
`GardenEgg.cs`, `GardenGame.cs`, `GardenGame.MoriMovement.cs`,
`GardenGame.PlayerActions.cs`.

Checks: `TamagochiArmReview.cs`, `GardenGame.MountainChecks.cs`,
`GardenGame.NavigationChecks.cs`, `GardenGame.SmokeChecks.cs`,
`Tests/ClimbingChecks.cs`, `Tests/Mori.Tests.csproj`, `Tests/Program.cs`.

## Validation

- .NET build succeeds; pre-existing nullable warning in RaceStaminaAudit remains.
- Existing pure regression suite: 1200 checks pass.
- `--climbing-check`: 113 checks pass, including shared profile, physical race
  traversal and Karate regressions.
- Graphical Godot mountain matrix: 125 checks pass; strong/weak Mori and
  residents, rocks, summit, near/far pillars, descent, blocked path and pickup.
- All nine accessible pillars: 81 checks pass across three heights.
- Shared pose/pickup/sweep checks: 9 pass; the same limb transforms at four
  phases, alternating feet, actual Mori/resident pickup, unexpected obstruction.
- Existing staircase test: 76 checks pass, including player and two Tamagochi in
  both directions, neighbor avoidance and full summit route.
- Arm review: five forms, race climb and garden climb/pull-up, no detached
  limbs, changed scales, non-finite transforms or accumulating pose drift.
- Native Block Canyon race audit completes for strong/weak athletes; course
  traversal and result ownership remain intact. Screenshots inspected alongside
  garden ascent/mount views from both sides.

Integration runs use an isolated copied garden under ignored `artifacts/`.
All 120 original save/backup/slot files are backed up and checked with SHA-256.
Save schema, stored IDs, personality and learned data are unchanged by this task.

Two final unforced 600-second garden simulations each used five Tamagochi:

| Profile | Free-time decisions | Visits started | Completed / still active at cutoff | Flights | Maximum climbing share |
| --- | ---: | ---: | --- | ---: | ---: |
| Copied original abilities/personality | 21 | 2 | 2 / 0 | 2 | 20% |
| Isolated varied Power/Fly/personality profiles | 19 | 5 | 3 / 2 | 1 | 26% |

Neither final run reported an obstructed/expired route. Some Tamagochi chose other
activities throughout; climbing is not forced for every individual. A finite
simulation does not prove that every future dynamic arrangement is reachable.
Earlier diagnostic failures are retained in artifacts, including those that
led to the rounded-face correction; they are not presented as final passes.
The prospective publication tree was exported to a fresh temporary directory:
build, 113 pure checks and native rock/pillar/pose/pickup checks passed there too.


## Final launch

The desktop `MoriGarden + Tamagochi Editor.lnk` calls the existing `Play.cmd` and
`TamagochiEditor.cmd` together; no additional launcher script was created. It uses
this task's safe garden copy, not the original user profile. The actual editor
window shows **Connected to Mori**, Mori/White/Black/Yellow Tamagochi and the extra
Black resident. Live snapshot IDs and all 13 personality values match the copied
source. The game window and editor remain open. Original save hashes were checked
again after the launch: all 120 unchanged.
