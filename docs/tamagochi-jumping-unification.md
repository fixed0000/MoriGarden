# U.2D — Tamagochi jumping and traversal estimates

## Physical model

TamagochiTraversalProfile owns the jump impulse, pace, gravity, stepped apex, descending flight time and pre-contact range. The non-gliding executor uses 18 world units/s², updates vertical speed before applying vertical displacement, resolves vertical collision before moving horizontally, and retains the existing bounce and recovery. For step h the unobstructed vertical position at step time t is v0·t − g·t·(t+h)/2. The range estimate counts horizontal steps completed before first landing contact.

Water-gap launches retain the existing Run-based approach pace clamped to 2–3.2 world units/s and the existing Power-dependent impulse (6.9 or 10.6 with the existing Ability 100 threshold). Bed hops and edge takeoffs keep their authored impulses. A fall retains zero initial upward velocity. The special mountain route rises above the ledge before translating, uses the existing 7.5 upper pace for the authored first-rock leap and 4.6 for later ledge hops, and rejects a ledge above the stepped apex. It no longer derives a higher pace from the target distance. Stone-contact hops retain their existing pace bounds and now cap the top probe by the actual apex. Flight planning, descent and steering and the wall climb executor retain their separate rules.

An expedition jump is offered only if the actual launch profile can cover the height/distance and a body sweep finds a dry support surface near the intended bank. The sweep uses the same vertical-then-horizontal collision order and can conservatively reject ambiguous wall contacts. It neither moves the actor nor adds a new action for prepared Meadow obstacles. Perceived distance still affects the existing option score after eligibility. A jump that enters water uses U.2C recovery. Power and Run have documented roles in the original games, but these are MoriGarden spatial coefficients. No stock PC jump formula or additional stat threshold is asserted. See the [SA2 race reference](https://chao-island.com/info-center/training-sa2/races) and [platform audit](tamagochi-original-stat-reference.md).

## Verification

- C# build passed with two pre-existing nullable warnings.
- 27 profile assertions passed, including exhaustive Run/Power monotonicity from 0 through 3266 for six fixed brackets and three simulation steps. Ground movement, climbing/sports and stat normalization passed.
- Godot measured 27 first contacts on equal, higher and lower platforms, at 30/60/120 simulation steps per second with low, medium and max points. Both the discrete range estimate and swept landing were compared to actual movement. A wall blocked a jump and the body settled without tunneling.
- The real broken bridge in Windfall Meadow supported a measured leap to the far deck. Windfall navigation, stepping-stone and obstacle geometry, weak party travel, stable discoveries, portals and save/load passed. Expedition water tests covered successful swimming, safe refusal, failure retreat and accidental entry without relocation. Garden water regression reported zero failures.
- The graphical mountain regression reported zero failures. Weak and strong Tamagochi completed the rock steps, Mori and the resident reached the balcony, and pillar movement and autonomous return remained functional. An early lower-pace ledge experiment missed the first rock; the final fixed first-rock trajectory restored the authored route.

## Branch audit

After git fetch --prune, ancestry of each local and remote candidate was checked against origin/main. The GitHub search returned no open pull requests for the repository. The fully merged refactor/split-garden-game and stage-3.1-navigation branches had no associated checkout and were removed locally and remotely. Ground movement, stat-normalization, stat-reference, INT.1 and location-music still had named worktrees. Stat-consumers and swimming still had dedicated detached worktrees with generated files or active sessions. Those seven branches were retained to preserve the associated work. All test runs and the final launch use separate test profiles.
