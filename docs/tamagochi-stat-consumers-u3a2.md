# U.3A.2 — Shared stat consumers

Published main was fast-forwarded to the verified integration commit 68075ca. The consumer branch starts there. The existing INT.1 audit explains the pre-existing first-save canonicalization and ObjectDB shutdown warning.

## Runtime changes

CanSwim is the only base Swim threshold, at 100 raw Points. This change replaces equivalent conditions in TamagochiMotion (struggle and shore behavior), GardenEgg (resident activity, swim pose and audio), GardenGame.MoriMovement (gait, pose, splashes and audio), IslandNap (return option and water pose), TamagochiSwimOuting (eligibility and training credit) and ImportedTamagochi.Racing (swim pose). ExpeditionCompanion.Water, watering, interests, fruit reaction and pillar visits already use the predicate. Race motion and Stamina retain their own sporting rules. Route width, depth, energy and need gates are independent.

The scan found no additional confirmed raw-Points divided by 990 consumer or Level/Grade capability gate in the 3D gameplay code. Expedition Intelligence already reads IntelligenceAbility. Run acquisition still uses Points. Three FlyAbility thresholds govern separate actions, and are retained according to the [stat research](tamagochi-original-stat-reference.md). Stadium recommendations compare same-scale raw Points; normalizing those values could introduce ties. SwimPace blends over Points by design, TamagochiSwimOuting.Skill keeps its existing curve, and TamagochiShellPolicy still uses its explicit Points threshold. No development, save, audio, map or TinyGarden changes were required.

## Verification

| Check | Result |
| --- | --- |
| C# build | Pass, existing nullable warnings in race audit and travel |
| Stat normalization | 53 checks, including Swim 0/99/100/101/666/667/3266 and legacy/current save round trips |
| In-engine water | Zero failures. Each of the seven values exercised real Mori and resident pond movement/pose, racing pose and outing eligibility. Shore exit, drops, continuity near 100, fatigue, pickup and Coastal Cove passed |
| Expedition water and obstacles | Seven crossing-choice fixtures use the real evaluator. Actual swim, novice refusal, exhausted retreat and obstacle/shore checks passed |
| Other movement and sports | 34 ground movement, 113 climbing/sports, 21 race Stamina assertions; integrated Stadium race/karate, rewards, 20 slots and save/load passed |
| Coastal | Graphical smoke reported COASTAL_WATER_OK and the water scene additionally checked the sea/pond boundary |
| Editor | Nine Python stat editor tests passed. In-game editor save/load, slot operations and original IDs and personalities passed on a copied profile |

At 666 and 667 both current poses correctly remain capable of basic swimming. The tests do not introduce an unverified new stroke mode. Tests used separate profiles and a read-only input copy.
