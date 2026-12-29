# U.3A.1 — Stat normalization and physical predicates

Branch tamagochi-core/stat-normalization, based on published main b6de7b9. Integration with U.1A is pending.

## Canonical scales

TamagochiStatistics.Ability remains the only Points-to-Ability conversion. Ordinary stats use 0–3266 Points, Luck and Intelligence 0–4000 Points, all mapping to 0–990 Ability by the existing rounding rule. No progression, inheritance, schema or migration rules change.

TamagochiWalkingPace.Crawls remains the exact Run < 50 Points developmental rule. TamagochiTraversalProfile.CanSwim now owns Swim >= 100 Points. These predicates describe basic capability. Route geometry, reach, energy, availability, desire and game mode restrictions remain with their existing owners. Ability rounding cannot replace either exact developmental threshold.

Existing TamagochiTraversalProfile.FlightSkill, ClimbSpeed and MountSeconds continue to own traversal scaling. No new speed or reach curves were introduced.

## Migrated consumers

- TamagochiAnimationReview.Gait.GaitSlip, TamagochiBallGame approach timeout, TamagochiInterests approach timeout, TamagochiPillarVisit.Pick/Step and ExpeditionTeam pace selection use Crawls.
- TamagochiInterests, TamagochiPillarVisit, FruitReaction and WateringCan presentation use CanSwim.
- ExpeditionCompanion.Water.ChooseCrossing uses CanSwim in place of SwimAbility >= 40, retaining route.Swimmable, reach, depth, energy and effort calculations. Its pose also uses CanSwim.
- ChooseCrossing normalizes intelligence with IntelligenceAbility / 990f. This corrects the confirmed raw Points / 990 error without changing thought duration or personality coefficients.
- No matching raw Intelligence division remained elsewhere in Scripts after this migration.

## Deferred consumers for U.1A integration

These swimming controllers and race presentation are deliberately left for integration with the concurrent swimming/racing stabilization task, even where the current local diff does not yet include the file.

| File and method | Existing expression | Replacement |
| --- | --- | --- |
| TamagochiMotion.Step | Swim < 100 | !TamagochiTraversalProfile.CanSwim(pet) |
| GardenEgg autonomous update | Swim >= 100 | TamagochiTraversalProfile.CanSwim(state) |
| GardenGame.MoriMovement | Swim < 100 / >= 100 | !CanSwim / CanSwim |
| IslandNap.Step/Walk | Swim < 100 / >= 100 | !CanSwim / CanSwim |
| TamagochiSwimOuting.Chance/TryStart/Advance | Swim < 100 / >= 100 | !CanSwim / CanSwim |
| ImportedTamagochi.Racing | Swim >= 100 | TamagochiTraversalProfile.CanSwim(racer.Pet) |

TamagochiSwimOuting.Skill uses an intentionally calibrated Points curve (Swim-100)/500. Preserve it until its development semantics are reviewed. TamagochiShellPolicy uses Intelligence Points < 30 as an explicit equipment eligibility threshold, and keeps that rule.

## Flight threshold interpretation for U.2

- TamagochiMotion FlyAbility >= 120 gates optional garden takeoffs and drop handling. This is a garden action threshold.
- ExpeditionCompanion.Water FlyAbility >= 100 gates a crossing candidate, with a separate width/reach check.
- RaceCourse, RaceTraversal and StadiumView FlyAbility >= 450 determine sustained flight versus descent and subsequent recovery on a specific race section.
- These are differently calibrated action requirements. Existing code does not establish a single basic flight threshold. Preserve all three for U.2 to decide the intended acquisition rule. Climbing reach and jump mechanics remain unchanged.

## Verification

- Targeted --stat-normalization-check passed 49 checks. Exhaustive Points conversion across all seven stats, endpoint clamping, Run 49/50/51, Swim 99/100/101, rounding collision at 99/100, all 4001 Intelligence values, shared traversal, continuous walking boundary, current JSON round trip, legacy migration and migrated consumer wiring are covered.
- --climbing-check passed 113 checks, including existing sports regressions.
- Godot C# project build succeeded.
- An accidentally invoked general suite reached the existing TinyGardenSimulationChecks sleep assertion at line 109 and failed. Its relationship to this change was not established. Targeted checks passed independently. The TinyGarden test and behavior were left intact.
- Isolated game/editor launch and save integrity are recorded below after verification.

## Isolated session verification

On 2026-12-13, launched Godot 4.5.1 and the actual TamagochiEditor.cmd from this worktree with MORI_SAVE_DIRECTORY pointing to artifacts/u3a1/live. The copied pet.json and pet.json.bak were SHA-256 verified against the original before launch. The original hashes remained identical after launch. The live snapshot contains Mori and four existing residents with their original stable IDs. Editor connection_state returned Connected against the live heartbeat and game PID. Both actual windows remain open (game PID 19984, editor PID 2876). The game log showed engine initialization without errors at verification.

The Godot asset import created untracked .uid/.import and extracted model textures inside this isolated worktree. Those generated files were excluded from commits. Tracked working files were clean after publication. The concurrent primary checkout and its running session were left alone.

Publication used the GitHub connector because local HTTPS Git credentials were unavailable. Remote and local tree hashes were verified identical. No merge into main was performed.
