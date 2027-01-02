# Plant cultivation

Seed purchases, the bag and planting share the original `SeedBag`. The inventory separates flower seeds from fruit-tree seeds. The shop has a separate **Flower Seeds** shelf and the catalog supplies its prices.

## In the garden

1. Open the bag with **B**, pick a seed and choose **Choose Planting Spot**.
2. Point at the soil. Green shows a valid spot and red shows what blocks it. The silhouette and circle show the plant's adult clearance. Confirm with **Enter** or **Plant here**. A rejected placement leaves the bag unchanged.
3. Press **Z** near a plant for its card. **Water plant** raises soil moisture. **Inspect Plant** moves the camera closer. **Close** or **Esc** returns to the hero. To remove a plant, select **Remove plant** and then **Confirm removal**.

Cultivation is available in Mori Garden and on the lawns of Marble Isle. Each allows seven fruit trees and 36 flowers. The original orchard trees can be removed through the same confirmation, which frees a tree slot. The island's built-in scenery trees remain part of the location. Planting checks water, support, slope, nearby plants and objects, authored walks and travel entrances. A tree's trunk collider expands when its new volume is clear. Flowers leave the ground traversable.

## Implementation

- `GardenPlants` defines species, adult clearance, stage thresholds, drying, rain absorption, moisture targets and ripening times. Tide Bell, Amber Pinwheel and Blush Star develop in 65, 88 and 113 ideal-moisture game seconds respectively. At zero moisture growth continues at 42% of the ideal rate. Rain and watering saturate the same soil record.
- `GardenTreeState` retains the original save collection and species key. Plant records add an ID, garden, height and soil moisture. Stage is derived from saved growth. Fruit slots and fruit on the ground keep their existing representation. Old orchard entries without an ID get a stable identity from their coordinates when loaded. A new planting gets its own ID.
- Structural growth uses the physical step and accounts for moisture over the whole interval. Each area's plants tick while that garden is simulated. Leaving preserves their exact state for return.
- `FruitTree` still owns its fruit. Seed and shoot, wood, phased branch growth, crown, blossom and ripening visuals use the plant record. Rain and watering influence growth and new fruit on cultivated trees. Legacy adult orchard trees retain their original ripening cadence. Shake, drop, pickup and eating keep their shared fruit handling.
- Open flowers enter the existing garden observation action. The pet uses the normal approach, attention and navigation code with a close sniffing phase.
- The editor's **Garden plants** card uses the existing session-scoped local request protocol. It displays the plant, area, stage, growth and soil moisture. The game validates a bounded percentage edit against the plant ID and saves the live state.

## Verification

The final graphical `--plant-growth-check` passed on a separate project copy. It exercised purchase, preview, rejected placement, successful placement, growing in rain, the watering and inspection controls, blossom visuals, fruit ripening and drop, the Pet observation route, navigation beside the adult trunk, save/reload, separate island planting, return, confirmation and an editor request. The game also resolved Japanese species and inspection text.

The full C# suite passed 3,447 checks before the final duplicate-entry case. The final focused suite passed all 40 cultivation checks, including the added duplicate-entry case. The scene smoke test passed. The graphical garden observation regression passed, Marble Isle passed 22 scene checks, and the editor passed all 190 Python tests. Godot reported cleanup warnings after the successful observation and Marble Isle runs. All tests used isolated profiles. The original `pet.json` and `pet.json.bak` kept SHA-256 `BA64ABA91296B723DAF8423D6CC57625AABE0D20E9C0538BEEE07A3C12B6795A`.

## In-game captures

![Placement preview](images/garden-plants/plant-preview.jpg)

- Tree growth through [seed](images/garden-plants/seed-and-soil.jpg), [shoot](images/garden-plants/sprout.jpg), [sapling](images/garden-plants/sapling-and-bud.jpg), [young tree](images/garden-plants/young-tree.jpg) and [adult tree](images/garden-plants/adult-and-bloom.jpg).
- [An open Tide Bell](images/garden-plants/open-flower.jpg).
- [Close inspection and soil moisture](images/garden-plants/inspect-plant.jpg) and [fruit maturity and harvest count](images/garden-plants/ripe-fruit.jpg).
