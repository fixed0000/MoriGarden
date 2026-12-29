# Companion walks — stage 1.8B

## Integration and changed files

Audit: garden Socialize is selected by TamagochiActivityCoordinator; `pending start` belongs to its initiator already. `PauseForSocial`/`ReserveSocial` lease both adapters, `GardenSocialUses` prevents solo movement/ambient voices, and ordinary adapter continuation releases the finished shared action. This mechanism is reused, including protected participants and editor state rebind. Navigation 3.1 and animation 5.3B remain unchanged.

| Files | Changes |
| --- | --- |
| `Scripts/TamagochiCompanionWalk.cs` (new) | Temporary pair, checked goals, formation, pause/wait, existing movement, finish/cancel and rebind |
| `Scripts/TamagochiCompanionWalkPolicy.cs` (new) | Pure consent/cooldowns, contact-only completion, read-only DTO |
| `Scripts/GardenGame.Activities.cs` | Availability, existing partner scorer, greeting/walk distribution, two leases, rebind and diagnostics |
| `Scripts/GardenGame.Residents.cs` | Exclude owned walkers from other social starters; allow the pair's own continuation check |
| `Scripts/GardenGame.cs`, `Scripts/GardenGame.SmokeChecks.cs` | Existing physics update and isolated test dispatch |
| `Scripts/GardenGame.Input.cs`, `Scripts/GardenGame.PlayerActions.cs`, `Scripts/GardenGame.Offering.cs`, `Scripts/GardenGame.Travel.cs`, `Scripts/GardenGame.Ui.cs`, `Scripts/GardenGame.EditorSync.cs` | Release walks at existing pickup/call/gift/zone/model-replacement hooks |
| `Scripts/TamagochiEditorBridge.cs`, `Tools/tamagochi_editor.py` | Optional runtime snapshot; Experience → Companion walk, read-only |
| `Scripts/GardenGame.CompanionWalkChecks.cs` (new) | Targeted actual-model/physics, editor, social and autonomy scenarios |
| `Tests/TamagochiCompanionWalkChecks.cs`, `Tests/test_tamagochi_editor_companion_walk.py` (new) | Pure policy/invariance and actual Tk checks |
| `Tests/Mori.Tests.csproj`, `Tests/Program.cs` | Wire pure tests |
| `Scripts/GardenGame.CasualSocialChecks.cs` | Isolate its existing greeting-only fixture at Energy 39 (greeting requires 35, longer walk 40); it no longer assumes the new walk is impossible at Energy 80 |
| `docs/tamagochi-companion-walk-1.8b.md` (new) | This report |

## Consent and choice

Only Mori Garden offers the walk. Both existing Tamagochi must be physically/coordinator-available, previously Met **and** Introduced, with nonnegative relationships in both directions. Initiator SocialNeed ≥25, recipient ≥15; both Energy ≥40; no Critical hunger or fatigue. Initial horizontal distance is 0.8–3.5, height difference <0.2, with supported dry ground. Sleep, meals, actual toy play/instruments, first introductions, gifts, calls, swimming, life transitions and other protected actions cannot be stolen.

First introductions and music joining keep their existing priority. When a greeting and a walk are both eligible, the existing per-Tamagochi social RNG chooses walk first with probability 0.40, greeting first with 0.60; a failed eligible starter can fall back to the other. If no greeting is eligible, a walk can be tried directly. Existing shared-ball fallback remains in the adapter. This changes neither the Socialize category score nor the global planner.

Partner selection uses `SocialPartnerSelection.Select(..., "CompanionWalk")` and the existing `TamagochiSocialPartnerScorer`: directional relationship, personal PartnerBias, distance and recent-partner multiplier. Eligibility includes the recipient's own state. A preferred friend is weighted, not forced. Selection and both leases occur synchronously; a failed reservation cancels and releases both. One companion-walk pair may exist at a time; another disjoint pair may do an existing social action.

## Movement

The leader picks a checked nearby goal through **TamagochiWander.Pick**, radius 4.8, and holds its 3.1 route/detour. Up to two more nearby legs (radius 3.4) are allowed before 12 seconds; failed picks retry no faster than 1.5 seconds. There is no global graph, new waypoint network or teleport.

Both walkers use their actor's existing **TamagochiMotion** and a local **TamagochiWander.Next/Steer/Track** route. Existing normal-Wander routes are released on acquisition so stale routing cannot resume after the shared action. Physics, speed, turning, swimming, jumping and stage-5.3B pose code are unchanged. `MovePose` receives actual movement from `TamagochiMotion.Step`; standing uses zero movement and Idle, with existing distance-driven gait presentation.

The companion follows a separate supported slot about 1.25 units to the side and 0.30 behind the leader. The slot is held for at least one second, rather than replanning a moving target every frame. If that side is blocked, the other side or a checked trailing slot is tried. Existing 3.1 body sweeps, floor/water checks and bounded detours apply to each route. No unchecked formation point is used.

The leader waits above about 1.6 units separation instead of speeding up or pulling a slower Tamagochi. Either walker yields rather than stepping into a nearby partner. At about eight seconds there is one 1.4-second pause, with existing attention toward each other. A separate 0.20 slot-arrival tolerance is necessary: using generic Wander's 0.50 arrival radius left the follower just outside the leader's wait threshold after a detour. This was reproduced and corrected without changing movement speed or physics.

## Finish, cancellation and state

Success requires a real reached goal, at least 15 seconds elapsed and a nearby companion. Total duration is bounded to 35 seconds. It gives **PositiveContact(4) once per participant**, plus the existing LastCompletedPartner runtime marker. No friendship/relationship increase, Joy write, new memory, learned preference or activity-habit credit is added. Cancellation gives no contact reward.

Cancel on player pickup/call/gift, zone/model change, missing participant, unavailable/protected state, Critical food/rest need, Energy below 30, failed route/formation, separation >6, more than seven seconds beyond 2.3 separation, or maximum duration. Both references/routes/pose ownership are released; ordinary adapters resume autonomy. Existing physical nodes are never recreated to recover a walk.

Cooldowns use root GardenSeconds: unordered pair 240s and each actor 75s after success; pair/actors 20s after cancellation. Expired entries are pruned; maps are bounded to 128 pairs/64 actors. They are runtime-only and reset on restart/clock restore. There are no saved walk fields or migration. Editor replacement of PetState rebinds by actor/stable ID without resetting stage or routes; incompatible art replacement cancels safely.

The editor exposes actual Active, LeaderId, CompanionId, Target, Distance, Phase, Elapsed and LastCancellationReason. It has no force/start/edit control and no request whitelist additions. The existing Navigation panel identifies CompanionWalk as the current owner. Missing executor data displays Unavailable.

## Checks performed

- Build: `dotnet build Mori.csproj --no-restore -v quiet`: **0 warnings, 0 errors**.
- Plain C# suite: **908 checks passed**, including 14 new focused walk-policy tests. It checks acquaintance/directional consent, fatigue/hunger, distance, success/cancel effects, cooldowns, no persisted data, preserved memory/personality/learning and 40/60 variety.
- Targeted actual Tk tests: **10 passed** (2 walk, 4 existing greeting diagnostics, 4 navigation diagnostics). Data isolation, missing snapshot and absence from edit requests are covered.
- `--companion-walk-check`: **15 scene assertions passed**. It loads a verified copied roster and uses actual Mori/resident bodies, existing motion, actual colliders/contact resolver and normal adapters. Explicit checked destinations are an internal scene-test hook, never used by ordinary AI or exposed to the editor.
- Real player pickup is exercised through **Interact()**, not just a direct cancel call. Both leases release without contact reward. A real editor IPC Fun update during a walk preserves pair/stage and applies completion to the rebound state exactly once. Zone transition cancels safely. An impossible goal inside the test wall is refused.
- Existing greeting starts and completes in the new scene test. One focused `--partner-preferences-check` regression passed original first introductions, actual shared music, actual ten-pass ball games, directional scoring and reservation safety: **PARTNER_SCENE_OK**. No long multi-system regression campaign was run for this small stage.

| Actual pair scenario | Duration | Separation range | Leader / companion travel | Detours | Ground-navigation queries |
| --- | ---: | ---: | ---: | ---: | ---: |
| Open ground | 15.00s | 1.18–1.61 | 5.83 / 3.90 units | 0 | 205 |
| Around a real wall collider | 15.00s | 1.09–1.63 | 4.31 / 3.57 units | 1 | 114 |

No pond entry, teleport or forced companion displacement was observed. The wall test uses a physical collider without a decorative mesh; the detour is verified from the real collision geometry and navigation counter. Models and existing crawl/upright movement were inspected in a paced native review, and rendered frames were captured. The real launched TamagochiEditor.cmd showed an active pair, stable IDs, goal (24,0,14), Phase=Pause and current separation while that walk ran.

**Four-Tamagochi normal autonomy:** 90 simulated seconds, full `_PhysicsProcess` and normal coordinator selection, no direct starter during this segment: **1 spontaneous start, 1 completed walk, 0 cancellations, 324/1800 frames walking together** (16.2s). The remaining time belongs to ordinary activities. This is evidence for one controlled scenario, not a promised universal walk frequency.

## Save safety and limitations

Before integration: **330 files backed up and verified**; copied roster passed recovery/canonical-roundtrip audit for Mori, White Tamagochi, Black Tamagochi and Yellow Tamagochi. All tests used private artifacts directories. Initially all 122 source save/slot hashes matched. A later check, after the previously open personal game exited, found **one personal pet.json.bak rotated to the exact content of its unchanged main pet.json**. The other 121 source files, including the main garden, remain byte-identical. All 330 archived hashes still match, preserving the earlier .bak too; nothing was restored over current data. This matches the existing backup-rotation behavior, not a test migration. No integration test was directed at that profile. Test-fixture needs/courtship values belong only to the copied scenario; sports stats and innate traits are not changed to make walkers keep up.

Known limits: Mori Garden only; one simultaneous walk pair; existing single-detour local navigation may refuse complex concave or narrow routes. In tight areas the follower may briefly trail rather than remain side-by-side. Formation target is approximately 1.28 units; turns/wait thresholds can briefly extend measured separation to about 1.63. A very slow or persistently blocked companion can cause a safe cancellation. Runtime cooldowns do not survive restarting, which gives no permanent reward to exploit. No new animation, genetic/evolution/sports system, social relationship, habit, memory mechanic or navigation rewrite was introduced.

Logs, canonical input audit and screenshots are in ignored `artifacts/companion-walk-1.8B-80889cb0`; private saves are not committed. For user inspection an ordinary game and the real TamagochiEditor.cmd are open on `walk-1.8B-preview`, copied from the audited input (not from the controlled test fixture). Four original IDs and all innate traits were checked. Stage 1.8B stops here.
