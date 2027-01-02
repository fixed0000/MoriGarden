# Supplies, camps and building in the village

## Supplies

Water, firewood, timber, stone, fruit, berries, seeds, plant fibre and herbs (`ResourceKit`). Firewood feeds the fire, timber builds. There are three heaps and a thing is never in two of them: what is carried along (12 of each), the store of each camp, the store of the village (60 of each). Everything is taken from a source in the world that holds a few pieces and fills up again by the clock of the garden; what is dropped on the way goes back to its source.

Sources: eleven round the stage of every camp (`CampSources`), a few beside every camp of the meadow, the birches, the pass, the cove and the greenhouse (`SupplySpots`), eleven in the village (`VillageProjects.Sources`).

## Who does it

The Pets. The hero asks, each Pet weighs it with the shared decision engine (need, character, bond, practice, whether it was asked) and may refuse, come later or stop. Then it looks, walks, takes, carries and lays down; only the last step counts.

| Ability | What it does |
| --- | --- |
| Power | weight of a load; everybody carries at least one piece |
| Run | pace with and without a load |
| Fly | fruit high in the tree (from 150 points); fallen fruit is for all |
| Swim | reeds in the water (from 120 points); grass on the bank is for all |
| Stamina | number of trips, less tiredness |
| Intelligence | shorter search, better choice of a source |

Experience in gathering and in building grows only by delivered loads and finished strokes (level 0–10, both in the Pet editor under Stats → Work). Two Pets with the mark of a close friendship for each other are quicker together.

On a journey a companion that passes something useful may take it along and bring it to the hero.

## Camp

W firewood and water, O food, M building materials: real work on the stage instead of a result out of nowhere. U opens the plan: Comfort, Cooking and Supplies with three steps each, a pale preview in the camp, cost, effect, progress and everybody's part. A press on a thing in the lowest row asks for just that one. Each step can be paid from the smallest store, so the order is free. Without supplies one can still rest, tell stories, sleep and walk on.

## Village

The building plans hang beside the door of the research centre and lie on the desk of the town office inside. Seven projects: awning, stepping stones, bridge, fountain, flower beds, covered store, new home. Each rises in four visible steps, never further than its material reaches. People do the heavy work (the hero with E, the caretaker beside the site); the Pets of the village help in their free time. The plan shows the part of each helper.

## Saves

`Expedition.Resources` is missing in older saves and appears with the first use; wood and water of an evening saved before are taken over into the store of that camp once.

## Checks

Rules in the unit tests (`ResourceChecks`), `camp-check`, `village-works-check`.
