# U.2C — Tamagochi swimming and water traversal

## Shared profile and mode differences

- TamagochiTraversalProfile.CanSwim uses the exact acquisition threshold of 100 raw Swim Points. FreeSwimPace uses the existing paddling branch (0.30 + 0.001 × SwimAbility), swimming branch (0.65 + 0.0019 × SwimAbility) and smooth blend over 50–250 Points. TamagochiMotion and expedition planning both use this same pace. It does not jump at 100.
- RaceSwimPace preserves the existing track pace (0.36 + 0.0042 × SwimAbility). TamagochiRace applies the existing race modifiers for Stamina and state, and RaceTraversal still owns course entry/exit gates. Weak racers can progress through water and use the existing struggling pose. Cheer, exhaustion, rewards and course geometry retain their previous behavior.
- Garden swims and island returns use the shared physical executor and existing shore collision recovery. TamagochiSwimOuting keeps the existing eligibility, need checks and route skill curve. Coastal Cove retains its separate safe shore and wading limits. No garden pond route or autonomous ocean swim is added there.
- The expedition model distinguishes shallow movement, physical flotation and the deep-water gait. It uses the same free-swim pace for crossing duration and execution. A proposed swim needs the ability, a clear water corridor, a safe opposite bank and enough time in the existing energy-dependent crossing window. Cognition and history may change expected success and preference only after this gate. The existing wade, jump, fly, detour and decision scores remain separate.
- An immersed expedition companion outside a planned crossing paddles toward a nearby dry bank. An interrupted crossing retreats through the same movement and collision executor. A blocked retreat can try one distinct alternate bank. If both exits are blocked, the companion remains under water physics and stops reissuing the same attempt until displaced. An accidental entry does not fabricate a successful crossing memory.

## Original-game context

The [Tamagochi Island SA2 race reference](https://chao-island.com/wiki/Chao_Races_%28SA2%29) reports a different stroke at 667 Points in GC and HD releases. This review found no independently verified Steam-build threshold observation or equivalent SADX Windows result. The current animation is retained at 666, 667 and 668; the project's world-unit and race coefficients are adaptations. See [the platform evidence review](tamagochi-original-stat-reference.md).

## Verification

- Godot C# build passed with the existing two nullable warnings in the race audit and travel.
- 102 normalization/profile assertions passed. They cover Swim 0, 50, 99, 100, 101, 200, 250, 400, 600, 666, 667, 668 and 3266, both calibrated paces, exhausting race modifiers and short/wide/blocked crossing limits.
- Garden water scene passed with zero failures. All 13 values exercised actual Mori and resident water poses, race poses and voluntary pond eligibility. Pond edges, shore collisions, fatigue, interruptions and Coastal Cove's water boundary also passed.
- Windfall Meadow obstacle and water scenes passed. The actual crossing evaluator was tested at all 13 values, with narrow, medium, overly wide and blocked route fixtures. An existing in-world pond crossing, exhausted retreat, novice refusal and accidental deep-water recovery passed with physical movement.
- Ground movement (34), climbing/sports (113), race Stamina (21), Stadium race/karate and editor/save-load scene passed. Existing scene shutdown warnings from Godot can still appear. Tests ran in isolated profiles.
