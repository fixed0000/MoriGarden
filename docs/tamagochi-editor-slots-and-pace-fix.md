# Walking pace, editor slots and thrown eggs

## Changes

- `TamagochiWalkingPace.cs`, `TamagochiMotion.cs`: retain the existing crawl pace below 50 Run points; blend smoothly from that pace to the previous mature walking formula over points 50–400 using SmoothStep. At 50 points the target is about 0.425 units/s rather than 1.013. Running, swimming, jump calculations and sports code are unchanged. Existing 5.3B distance-driven steps automatically slow with actual travel; no new animations.
- `GardenTamagochiSlots.cs`, `PetState.cs`: display Mori separately plus the existing **12 resident slots**, including occupied eggs. Legacy entries obtain display positions without mutation. Only a new entry receives an optional nullable `GardenEggState.Slot`; null is omitted from JSON. This preserves an arbitrary chosen free position without placeholder pets, changing existing IDs or migrating old saves. Duplicate/out-of-range stored slots are rejected by existing save validation.
- `TamagochiEditorBridge.cs`, `GardenGame.EditorSync.cs`, `Tools/tamagochi_editor.py`: empty-slot **Create Tamagochi** and right-click **New Tamagochi / New Egg**. Server rechecks the exact slot, garden availability and capacity, generates a unique ID, rejects occupied/stale/mixed requests and deduplicates request IDs. It spawns one real actor and uses existing saves. Acknowledgement selects the new editable Tamagochi. New eggs have canonical editable state and become normal Tamagochi when hatched. Other Fusion editor features are not added.
- `GardenEgg.cs`, `GardenGame.MoriMovement.cs`, `ThrowMotion.cs`: thrown eggs crack immediately on a solid impact with incoming normal speed ≥1.5, including ground/tree colliders without `stone` metadata. Existing shell particles and a small emergence impulse reveal the same Tamagochi, not a duplicate. Both primary and resident eggs are handled. Ordinary hatched-Tamagochi throws retain their existing distress path; gentle egg placement and shaking keep their rules.
- `GardenGame.PlayerActions.cs`, `GardenGame.Residents.cs`: an unhatched editable egg remains an egg for carry/machine checks despite having a PetState.
- `GardenGame.cs`, `GardenGame.SmokeChecks.cs`, `GardenGame.EditorFixChecks.cs`: isolated short `--editor-fixes-check` mode, with optional live frontend handshake.
- `Tests/EditorFixChecks.cs`, `Tests/test_tamagochi_editor_slots.py`, `Tests/Mori.Tests.csproj`, `Tests/Program.cs`: targeted checks and test wiring.

## Checks

Build: **0 warnings/errors**. Plain C# suite: **921 passed**, including 13 new checks for pace continuity/monotonicity, slot creation, capacity, read-only legacy mapping, occupied-slot protection, duplicate requests and save/load. Python: **53 passed** across slots, existing personality and learned editors; the 3 slot checks also passed after the final client changes.

Short real Godot check passed: actual editor request → one actor in the selected slot → edit Fullness → save/load with the same ID/slot. Actual movement over one second (including acceleration): Run 49/50/51 **0.395** units, Run 100 **0.461**, Run 200 **0.706**, Run 400 **1.126**. Real stride phase per unit travelled agrees across walking speeds. Primary/resident eggs both crack on the actual ground and a real FruitTree trunk, then rise out of the shell. Original IDs and innate traits survive.

A real Tk client connected to the isolated Godot process invoked **Create Tamagochi**, edited the created pet and verified Fullness=77 in the game's save. Existing IDs remained present and count increased by exactly one. Generated tests finish automatically; no long autonomy/stadium/expedition campaign was run.

## Data safety and limits

Before integration, 327 files were backed up and verified; the copied garden passed the four-Tamagochi recovery/round-trip audit. Tests write only inside the new ignored `artifacts/editor-fixes-*` folder. Personal AppData save/slot files remain unchanged. The previously open **walk-1.8B-preview** demonstration updated its own pet.json/.bak during ordinary play; tests never used that directory as their output, and its pre-test files remain archived. Current data was not rolled back.

Slots use the current garden capacity, not another game's slot count. Creation requires the running game in Mori Garden and a free selected slot. Old eggs without a Tamagochi record remain occupied and cannot be overwritten; they become editable after hatching. There is no slot deletion/reordering, genetics editor or extra Fusion functionality.
