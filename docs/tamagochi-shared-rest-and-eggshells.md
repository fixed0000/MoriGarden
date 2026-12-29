# Stage 1.8C — shared rest and persistent eggshells

> Historical report for stage 1.8C. Eggshell behavior was subsequently expanded: both halves now use independent rigid-body physics, player carrying and offering, optional head/lower-body equipment and separate removable periods. See the current [controls and eggshell rules](../README.md). The no-collision/decorative-only description and limits below describe the earlier implementation, not current behavior. The hatching hooks remain shared.

## Shared rest

`TamagochiSharedRest` is an executor of the existing Socialize category, not a new AI or sleep controller. The existing social starter, `TamagochiSocialPartnerScorer` (through SocialSelection), coordinator reservations and physical readiness checks select and acquire both participants. Only familiar, mutually non-negative, available Tamagochi agree. Existing companion-walk eligibility/cooldown policy is reused in a separate runtime instance: Energy at least 40, no critical hunger/fatigue, SocialNeed at least 25/15, initial separation 0.8–3.5 metres.

After first introductions and existing music-join handling, eligible rest has a 30% first-choice opportunity, with a fallback after greetings/walking. This changes neither category scores nor sporting/expedition AI. One pair can rest at a time.

Both distinct resting slots and the surrounding lying footprints are checked against navigation 3.1. Each participant uses its actual TamagochiMotion and a private TamagochiWander route. They approach without teleportation, spend 10–25 seconds awake in the existing CloudPose, occasionally glance toward each other, and use one existing voice cue. Existing TamagochiRising returns them to ordinary activity. Approach timeout is 25 seconds. Critical needs, disappearance, unavailable participants, pickup, Call, gifts, model changes and travel cancel the owner and clear both routes/poses. Ordinary editor rebind preserves the owner when the model is unchanged.

Success relieves SocialNeed by 4 for each participant, exactly once. Pair cooldown is 240 seconds and individual cooldown 75 seconds; cancellation uses 20 seconds. These use active garden time. There is no friendship, memory, habit or personality reward. The generic quiet-rest memory recorder explicitly excludes this owner, including the case where an earlier solo rest had already accumulated time. Need rates and sleep rules are unchanged.

## Hatching audit and common shell creation

| Path | Actual transition | Shell hook |
| --- | --- | --- |
| Mori rocked and gently lowered | UpdatePickupPose → HatchMori → PetState.Hatch | LeaveEggShells, once after successful Hatch |
| Mori cracked egg settles | MoveFriend → HatchMori | Same |
| Mori thrown into terrain/tree/stone | ThrowMotion impact → HatchMori | Same; existing emergence impulse retained |
| Resident rocked and released | GardenEgg.Advance → Hatch | Guard Data.Hatched, then LeaveEggShells |
| Resident thrown hard impact | GardenEgg.Advance → Hatch | Same; emergence retained |
| Resident life-timer egg transition | AdvanceGrowth, capturing previous IsEgg | LeaveEggShells only for egg → hatched |
| Primary life-timer transition | AdvanceMoriLife, capturing previous IsEgg | Same common shell hook |
| Load, art refresh, evolution/cocoon | World restoration or model rebuild | Restore existing objects only; never create a new pair |

The normal primary Process retains its previous `!IsEgg` timer gate: this stage does not introduce a new automatic-hatching schedule. The life transition helper is also checked directly with a real egg timer. Existing resident timers retain their previous availability.

`GardenGame.EggShells` creates one independent pair record at a real hatch. `GardenEggShell` renders exactly two thick meshes: outer wall, inner wall and jagged rim. The bottom remains at the hatch location on the supporting ground; the upper piece detaches and falls/tumbles beside it over 0.8 seconds. A checked nearby landing point is preferred. Pieces have no collision shapes or physics bodies and are children of the world, never of a Tamagochi. Shared UV material preserves the intact egg's pigment and procedural spots. Other ShellBurst uses (training, capture and sports effects) are untouched.

## Save compatibility

The canonical root PetState has an optional-by-absence `GardenEggShells` collection, initially empty. Each GardenEggShellState stores a GUID pair ID, area ID, pigment, original size, bottom/top final ground positions and upper yaw. It is independent of pet identity and life stage. Saving mid-fall stores the final safe resting transforms; loading shows the settled pair rather than replaying the fall.

World construction and zone transitions restore only objects for that area. Repeated restore is idempotent by pair ID. Old saves acquire no invented shells for past births. Non-finite transforms, duplicate/invalid IDs and invalid area records fail existing canonical validation, protecting the original save. No separate save file or migration service was introduced. Ordinary Tamagochi Editor edits preserve the collection.

## Verification — 2026-11-29

- `dotnet build Mori.csproj --no-restore -v quiet`: success, zero warnings/errors.
- `dotnet run --project Tests/Mori.Tests.csproj -- --shared-rest-shells-check`: **13 passed**. Covers eligibility, cooldown, cancellation, no persistent social mutations, exact shell save/load, legacy absence, malformed/duplicate rejection and real bridge edit preservation.
- Native graphical Godot `--shared-rest-shells-check`, explicit `MORI_TEST_DIRECTORY` and copied `MORI_REST_INPUT`: **24 passed**, approximately nine seconds wall time. Actual navigation/rest/rising (17.4 seconds simulated rest), existing autonomous Socialize starter, refusal of busy recipient, real player pickup cancellation, rocked Mori/resident hatching, ground and actual tree impacts for both, life-timer transitions, model refresh, two meshes/no colliders, save/load and area return without duplicates. Screenshots inspected for lying poses and white/colored volumetric patterned shells.
- A verified backup captured 327 files before integration checks. All **121 save/slot files** in the backup manifest remained byte-identical, including the personal garden and previous safe preview. Engine logs and the already-running preview's runtime editor snapshot changed normally; they are not saves.
- The copied roster, including Mori, White Tamagochi, Black Tamagochi, Yellow Tamagochi and the additional existing resident, retained all stable IDs. Personal files were never used as test output.
- `git diff --check`: clean. No long regression runs were requested or performed.

## Changed files

New: `Scripts/TamagochiSharedRest.cs`, `Scripts/GardenEggShellState.cs`, `Scripts/GardenEggShell.cs`, `Scripts/GardenGame.EggShells.cs`, `Scripts/GardenGame.SharedRestShellChecks.cs`, `Tests/SharedRestShellChecks.cs`, this document.

Updated: `Scripts/GardenEgg.cs`, `Scripts/PetState.cs`, `Scripts/GardenGame.cs`, `Scripts/GardenGame.Activities.cs`, `Scripts/GardenGame.TamagochiMemory.cs`, `Scripts/GardenGame.EditorSync.cs`, `Scripts/GardenGame.Input.cs`, `Scripts/GardenGame.MoriMovement.cs`, `Scripts/GardenGame.Offering.cs`, `Scripts/GardenGame.Player.cs`, `Scripts/GardenGame.PlayerActions.cs`, `Scripts/GardenGame.Residents.cs`, `Scripts/GardenGame.SmokeChecks.cs`, `Scripts/GardenGame.Travel.cs`, `Scripts/GardenGame.Ui.cs`, `Tests/Mori.Tests.csproj`, `Tests/Program.cs`.

## Limits

Shared rest currently uses the main garden's existing social coordinator availability, with one pair at a time. It is awake rest, not joint sleeping. Shells are permanent decorative objects; no collection/removal feature is added. Their falling motion is visual, not a new rigid-body simulation, and is not replayed after loading. Hatching rules, sky, navigation, jumping, competitions, introductions, ball and instrumental execution are otherwise retained. This focused check does not claim the coverage of a full regression suite.
