# INT.1 — Tamagochi Core and audio integration

The integration branch starts at published main 4f206ea, which includes ef81d90. Ordinary Git merges, in order, incorporated b8df94d (ground movement), 9af43e3 (original stat reference) and 3268e33 (music through AUDIO.4). All were the published tips when fetched. Shared stat-normalization history through 53dfabb is present once. The reference merge added only the research document. Git combined GardenGame.cs and GardenGame.SmokeChecks.cs automatically, preserving the Stars and music modes, editor initialization and save handling. There were no unresolved conflicts.

Compared with the source branches, expedition movement, traversal predicates, the stat reference, the soundtrack binaries and the controller agree with their published versions. SaveStore, TamagochiEditorBridge and the editor application agree with main, as do swimming motion, Karate poses and sports Stamina. GreenhouseChecks.cs and TinyGarden have no integration diff. The only post-merge code changes are test coverage for actual Plaza travel and Music Volume restart, and a Python test fixture repair.

| Check | Result |
| --- | --- |
| Build after each merge and final test changes | All passed, with the existing nullable warnings in RaceStaminaAudit and Travel |
| Ground movement, stat normalization, climbing/sports | 34, 49 and 113 assertions passed; normalization rerun after reference merge |
| Godot smoke, graphical | SMOKE_OK, including coastal water and shore exit, expedition round trips, Greenhouse, training, visible interactions and save/load |
| Wildlife | WILDLIFE_OK, including training, save/load and travel ownership |
| Karate audit, graphical | 48/48, tournament result reload included |
| Full race audit, graphical | Four Beginner courses with strong and weak athletes, eight runs; RESULTS_OK and RACE_AUDIT_DONE. Resident ownership, repeat awards, receipt deduplication, best time, first-level-3 cup/toy and reload passed |
| Player Stars | 21/21 on the canonicalized copy; rejects stale Tamagochi payloads and earlier sessions, validates purchases, awards and saved balance |
| Carry | Zero failures, including Garden and Greenhouse transfer and set-down |
| Editor scene | EDITOR_FIXES_SCENE_OK, including original IDs and personalities |
| Companion walk, graphical | 15 checks, obstacle detour, live editor rebind, pickup/cancel, transition cleanup and one completed autonomous walk in a 90-second simulated period |
| Music | WORLD_MUSIC_CHECK_OK and MUSIC_PAUSE_MENU_OK; actual completed Plaza scene transition selected its track; Music Volume 37% restored by a new process |
| Python editor | 107 passed after fixture repair, including 9 in test_tamagochi_editor_stats.py |

## Existing issues and test setup

The original copy failed the Stars test's whole-state comparison both on main 4f206ea and the integrated build. A diagnostic run on the baseline showed that first save captures existing garden state: one fruit bite count normalized and a legacy shell pair acquired its explicit Upper and Lower records. The current canonical copy was produced via an ordinary isolated save and loaded for the second run. Exact Stars assertions and the full-state assertion remained intact. Production code and the original private files were not edited to work around it.

The older test_tamagochi_editor_stats.py constructed TamagochiEditor without its selected Tamagochi, roster or connection. Current apply() requires all three before building an edit. The fixture now supplies the missing selection/roster and stubs the live connection boundary, keeping every request and preservation assertion. Live connection and stale-session behavior are covered separately.

Rendering-dependent smoke, race, karate and walk checks were run with graphical rendering because they await rendered frames for screenshots. Godot may report the existing ObjectDB warning on shutdown. No new gameplay regression was observed in the listed checks. Profiles for each run were isolated. The race legacy fixture is a copy with sports records removed, so the audit can test its intended old-save path.
