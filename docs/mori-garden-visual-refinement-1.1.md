# Mori Garden — Visual Refinement 1.1 (simpler lawn, ferns, plain bark)

Refinement 1.1 moves the main 3D Mori Garden closer to the Neutral Tamagochi Garden of Sonic Adventure 2 Battle.
It follows [Visual Overhaul 1.0](mori-garden-visual-overhaul.md) and fixes three problems:

1. **The grass was too busy.** It had painted blades, dark clumps, earth spots and coloured patches. It is now one
   saturated green with a fine, low-contrast texture.
2. **There were no tropical plants.** The garden now has 39 low-poly ferns and broad-leaved plants in 17 small
   groups. They sit by the waterfall, at the foot of the mountain, on the pond shore and around trees and rocks.
3. **The bark was too detailed.** Trunks, limbs and roots now share one plain, matte, medium-brown bark. The leaf
   crowns have fewer shades and lower contrast.

Nothing from Sega is copied. The new textures come from our own generator, and the plant meshes are built in code.

The garden's layout and gameplay are unchanged. Colliders, paths, the pond, the mountain room carving and the
ledges are all as before. Other zones, `PetState`, genetics, Tamagochi AI, Race and Karate are not touched.

![Overview, before and after](images/mori-garden-visual-1.1/01-overview.jpg)

## Changed files

| File | Change |
| --- | --- |
| `Tools/garden_textures.py` | `grass()` rewritten: one saturated green with short, low-contrast strokes at 256 px; the clumps, earth spots and dark blades are gone, and the normal map is nearly flat. `bark()` rewritten: plain medium brown with a faint soft grain; the ridges, furrows and knots are gone. `leaves()`: a narrower range of greens and softer veins. The 1.0 grass and bark functions are removed. |
| `Assets/Textures/Garden/` | Regenerated: `grass_albedo.png` and `grass_normal.png` (now 256 px), `bark_albedo.png`, `bark_normal.png` and `leaves_albedo.png`. The other 13 textures are byte-for-byte unchanged. |
| `Scripts/GardenSurfaceMaterials.cs` | Ground shader: the colour patches and the desaturation are gone, and the grass normal is weaker. Bark shader: much weaker normal map, fully matte. Crown shader: softer light-to-shade range. New shared `Fern` material. |
| `Scripts/GardenFern.cs` | **New.** Fern and broad-leaf meshes, the group layout, the placement checks and the MultiMesh build. |
| `Scripts/GardenArt.cs` | `BuildGarden` calls `GardenFern.Build(...)` with the positions of the actual trees. That is the only change. |
| `Scripts/GardenGame.GardenVisualReview.cs` | The review has eight new shots (11–18). The output folder can be set with `MORI_REVIEW_TAG`. The report lists the fern count and positions. |
| `docs/images/mori-garden-visual-1.1/` | 10 before/after pairs. |

## 1. Grass

**Texture.** The 1.0 lawn was a 512 px picture of about 10,500 painted blades: 420 darker or lighter clumps,
earth spots, deep cavity shading and a strong normal map.

The 1.1 lawn is a 256 px picture that tiles seamlessly:

- **Base colour.** One saturated green (sRGB albedo about `#3C7819`).
- **Drift.** A very soft brightness drift of ±2.5%.
- **Strokes.** 3,400 short strokes, 4–8 px long. Their brightness varies by up to ±12%, plus a touch of yellow on
  the lighter ones.
- **Smoothing.** A light blur takes off the hard edges.
- **Normal map.** Generated at strength 1.2 instead of 3.2.

**Shader** (`GroundCode`):

- **Removed.** The desaturation step and the warm/cool macro fields that caused the large colour patches.
- **Brightness.** The only variation left is a ±2.5% drift at a scale of about 50 m.
- **Tiling.** The two grass scales stay: 2.3 m, plus 3.2 m turned by 37°, blended by a soft mask. That keeps the
  repeat from forming a grid.
- **Relief.** The grass normal is scaled to 0.6 and fades with distance, as before.
- **Surface.** Roughness 0.96, metallic 0, specular 0.20; the trail keeps its own values.
- **Edges.** Trail and shore edges now take their ragged outline from the shared noise texture, not from grass
  brightness, so the soft edges stay.

**What did not change:**

- The trail formulas and widths.
- The sand ring and the wet edge around the pond.
- The `MountainInterior` discard.
- The lawn mesh and the floor colliders.

Moss on rock tops uses the same grass texture, so it became simpler too.

The result is still a texture, not a flat fill: up close the fine strokes are visible, and from the play camera
the lawn reads as one even, saturated green.

![Grass up close](images/mori-garden-visual-1.1/11-grass-closeup.jpg)
![Grass from the play camera](images/mori-garden-visual-1.1/12-grass-game-camera.jpg)

## 2. Ferns and broad tropical plants

### Variants

| Variant | Mesh | Look |
| --- | --- | --- |
| **FernSmall** | 9 fronds: 6 outer, 1.0–1.2 m long, and 3 inner, 0.78 m and more upright. Each frond has 20 rows with notched edges (alternate rows at 55% width), so the edge reads as leaflets. 720 triangles. | A compact fern that arches out and down. It suits path edges, rock feet and the ground around trees. |
| **FernBroad** | 8 leaves: 6 outer, 1.55–1.8 m long and up to 0.9–1.0 m wide, and 2 inner, more upright. Each leaf is a soft folded blade on a short stalk with a lighter midrib. 368 triangles. | A larger tropical plant with a clear silhouette, used by the waterfall, the pond shore and the mountain foot. |
| **FernCluster** | A group style, not a mesh: both kinds at different sizes (smaller members at 0.6–0.95 scale) and random turns. | A natural clump with open space around it. |

**Geometry.** Each frond is a centreline that starts upright and bends outward and down. Each row has three
vertices: the left edge, the midrib and the right edge. The edges drop a little, so the leaf looks softly folded.
Normals are set by hand and tilt outward on each half, which gives a light top and a shaded fold.

**Ground contact.** The base of every plant is its origin, at ground height. The leaf centreline is clamped to
at least 5 cm above the base, so drooping tips rest on the lawn instead of sinking into it.

**Colours** are baked as vertex colours from a small green palette:

- A darker stalk and base.
- A medium saturated green blade that gets lighter toward the tip.
- A slightly lighter midrib and slightly darker edges.
- Darker inner parts near the base.

There are no yellow or acid tones. Each plant gets a ±5% brightness tint, so neighbours are not identical.

### Material and wind

There is one `ShaderMaterial` (`GardenSurfaceMaterials.Fern`) for every plant:

- **Two-sided, opaque.** It uses `cull_disabled` and no alpha blending or alpha test. The back faces are drawn
  16% darker, so the two sides match.
- **Surface.** Roughness 0.82, metallic 0.
- **Wind.** A tiny sway in the vertex shader: at most 2.8 cm at the tip, growing with the square of the distance
  along the leaf, with the phase taken from each plant's position. It is horizontal only, so tips never dip into
  the ground. There is no per-frame script and no physics.

### Drawing

Each kind is one `MultiMeshInstance3D`: `FernSmall` has 27 plants and `FernBroad` has 12. In total that is 2 new
meshes, 1 new material, 2 extra draw calls (plus their shadow passes) and no collider of any kind. Tamagochi, the
player and fruit pass through the plants exactly as through open grass.

### Placement (39 plants, 17 groups)

**Layout.** The groups are laid out by hand. The first plant stands exactly at its group's anchor; the others are
scattered around it with a fixed seed per group (`4271 + 97·group`).

**Checks.** Every spot has to pass `GardenFern.Blocked`, which uses the garden's own definitions:

| Check | Source |
| --- | --- |
| On the open lawn, or on the top of the pond island (radius 0.55–0.85 m around the palm, clear of the island landing) | lawn bounds; island geometry from `GardenLandscape` |
| Not in the pond and not on the wet shore: at least 12.7 m from the pond centre, which is the water radius plus 1.3 m | `GardenArt.PondRadius`, `GardenArt.IsPondWater` |
| Not in the mountain room or its passage | `MountainInterior.Contains` |
| Not on a trail: the ground shader's own trail formulas are checked at the spot and 1.1–1.6 m around it, so leaves don't hang over a path | `GardenFern.Trail` (a C# copy of the shader formulas) |
| At least 2 m from each actual tree trunk, so trunks, roots and the shake approach stay clear | the tree positions passed to `BuildGarden` |
| Kept free: the swim exit shore, the Plaza gate and its steps, the Tamagochi Machine and its step, the island bank and landing, the feeder, the bed, signs and the training animals' homes | positions from `GardenArt`, `ZoneArt` and `GardenLandscape` |
| Not on the south pillars or the terrace slabs; not inside the mountain rock or on the courtyard paving | `GardenLandscape.SouthPillars`, slab and courtyard positions |
| At least 1.0 m between small plants and 1.5 m around broad ones | — |

The ledges, the balcony, the ramp, the waterfall exit and the Plaza gate all lie inside the pond circle or the
mountain, so the checks above already keep every climbing and jumping route clear.

**Rejected spots.** Four planned group members found no free spot after 10 tries each and were skipped:

- one at the waterfall foot (on the ledge trail);
- one by the orchard tree (on the bed's clearance);
- one on the pond island (the top is too small for two);
- one on the south-west shore.

| Group | Style | Plants |
| --- | --- | --- |
| waterfall-east, waterfall-east-wall | FernCluster / FernBroad | 5, at the foot of the mountain east of the fall |
| pond-island | FernSmall | 1, a small one beside the palm |
| pond-east-shore | FernBroad | 3, at the sand edge east of the pond (not in water, away from the swim exit) |
| mountain-foot, mountain-foot-east, mountain-foot-west | FernCluster / FernBroad / FernSmall | 10, along the northern rock wall and west of the Tamagochi Machine |
| tree-north, tree-east, tree-west, tree-south-west, tree-orchard | FernSmall / FernCluster / FernBroad | 10, at 2–3 m from five trees |
| pond-south-west | FernSmall | 1 |
| path-edge-south, path-edge-terrace | FernSmall / FernBroad | 4, at trail edges |
| south-pillars, south-pillars-east | FernCluster / FernSmall | 5, at the feet of the stone pillars |

The review report (`artifacts/garden-visual-1.1/after-metrics.txt`) lists every plant with its kind, position
and scale.

![Ferns by the waterfall](images/mori-garden-visual-1.1/13-ferns-waterfall.jpg)
![Ferns at the rock wall](images/mori-garden-visual-1.1/14-ferns-rocks.jpg)
![Ferns by a tree](images/mori-garden-visual-1.1/15-ferns-tree.jpg)

## 3. Trees

**Bark texture.** The 1.0 bark had nine sinuous ridges, dark furrows (−55%), knots and a strong normal map. The
1.1 bark is one medium brown, sRGB albedo about `#7A5738`. It has a ±3% soft variation and a faint vertical grain
of ±2%, with no cracks, furrows or knots.

**Bark shader.** The normal map is generated at strength 1.5 instead of 4.0, and its depth is 0.5 instead of 1.3.
Roughness is 0.95, metallic 0 and specular 0.15, so the bark is matte. The side away from the sun darkens softly
through normal lighting.

**One material.** Trunk, limbs, roots and the fruit stems use the same `Bark` material, so there is no colour
difference between trunk and branches. The trail-sign post uses it too. The palm keeps its own tint and scale on
the same simplified texture.

**Crowns.** The leaf texture uses a narrower range of greens:

- darkest leaf `#407D1F` instead of `#336E1A`;
- lightest leaf `#6BAD30` instead of `#87C43D`.

The vein darkening is 12% instead of 28%, and the inner shading is softer (0.86–1.04 instead of 0.78–1.08). The
crown shader's light-to-shade range is 0.70–1.06 instead of 0.62–1.10. The crown shape, the cut-out shell, the
fruit colours and the tree hierarchy are unchanged, and so are growth, ripening, falling and shaking.

![Trunk up close](images/mori-garden-visual-1.1/16-trunk-closeup.jpg)
![Whole tree](images/mori-garden-visual-1.1/17-tree-whole.jpg)

## 4. Lighting check

Day (garden clock 60 s), dusk (250 s) and night (355 s) were rendered from the same camera positions with the
same window and settings. At dusk the ferns and the lawn take the warm low light with no pure-black faces, and the
back faces of the leaves stay readable.

![Overview at dusk](images/mori-garden-visual-1.1/07-overview-dusk.jpg)
![Ferns by the waterfall at dusk](images/mori-garden-visual-1.1/18-ferns-waterfall-dusk.jpg)

## 5. Performance

**Setup.** `--garden-visual-review` on a copied save, 1280×800, GL Compatibility, MSAA 2×, vsync off. There are 18
fixed shots, each averaged over 119 frames.

**Load.** The machine was also running the regular game window and the Tamagochi Editor during all measurements. FPS
between runs made at different moments varied a lot: whole runs ranged from a mean of 83 to 271 FPS. The plants
were therefore priced by **alternating runs of the same build, with and without the ferns**. In the review mode
only, `MORI_REVIEW_NO_FERNS=1` leaves them out; normal play cannot.

| Run (same build) | Mean shot FPS | Mean frame | Mean CPU render | Mean GPU render | Mean draw calls | Mean primitives |
| --- | --- | --- | --- | --- | --- | --- |
| ferns on, run 1 | 83.4 | 12.81 ms | 2.91 ms | 2.73 ms | 1431 | 687,312 |
| ferns off, run 1 | 90.5 | 11.87 ms | 3.06 ms | 2.64 ms | 1425 | 592,233 |
| ferns on, run 2 | 87.5 | 12.23 ms | 3.01 ms | 3.01 ms | 1430 | 687,440 |
| ferns off, run 2 | 93.2 | 11.40 ms | 2.88 ms | 2.49 ms | 1423 | 592,141 |

**Cost of the plants.**

- **Frame time.** About +0.8 to +0.9 ms per frame, or 6–8% of mean FPS in this scenario.
- **Draw calls.** +5 to +7, which is two MultiMeshes plus their shadow passes.
- **Primitives.** About +95,000 per frame on average, including the directional shadow cascades. On the overview
  frame that is 866,426 instead of 769,226.

In the four measuring runs, every shot stayed above 50 FPS with vsync off; the slowest was the overview at
50.8 FPS with ferns, against 58.8 FPS without them in the next run.

**Grass, bark and leaves.**

- **Texture memory.** 101.6 MB instead of 103.1 MB, because the grass maps are now 256 px.
- **Shader cost.** The same number of texture reads as before. Separately from the run-to-run noise, no FPS change
  from these edits is measurable, so none is claimed.

**The "before" run** of the 1.0 garden was made at the start of the stage under different background load:
mean 100.2 FPS, mean frame 10.58 ms, mean GPU 2.22 ms, 1,425 mean draw calls. It is not compared directly with the
later runs.

**Scene counts.** There are still 1,068 MeshInstance3D nodes. MultiMeshInstance3D nodes go from 4 to 6, and there
is one new shared material. The two new meshes have 1,088 triangles in total, and no static bodies were added
(234 before and after).

## 6. Regression checks

Every check ran on copies of `artifacts/tiny-input-main/pet.json`; the source copy's hash is unchanged. Logs are
in `artifacts/garden-refine-checks/`.

| Check | Result |
| --- | --- |
| `--smoke-test` | `SMOKE_OK`, plus the `STADIUM_OK`, `INTERACTION_OK`, `LANDSCAPE_OK`, `COASTAL_WATER_OK`, `EXPEDITION_TEAM_OK` and `DISCOVERY_OK` lines |
| `--mountain-check` (ledges, balcony, jumps) | `MOUNTAIN_SCENE_OK`, 0 failures |
| `--pond-check` | `POND_OK` |
| `--water-check` (swimming, exit) | `WATER_SCENE_OK`, 0 failures |
| `--garden-navigation-check` | `NAV_SCENE_OK`, 0 failures. All 17 scenario outcomes are identical to the 1.0 run (same Reached, Replanned and Timed-out set). |
| `--gardens-check` (Garden ↔ Plaza and other zones) | `GARDENS_OK` |
| `--activity-check` (food, play, sleep, trees) | `ACTIVITY_SCENE_OK` |
| `--recovery-check` (loading a copied save) | `RECOVERY_SCENE_OK` |
| Unit tests (`Tests/Mori.Tests.csproj`) | 1174 / 1174 passed |

## 7. Screenshots

**Full-size frames.** These are in `artifacts/garden-visual-1.1/`: `before-*.png` and `after-*.png` for 18 shots,
plus 8 orbit frames, and the metrics files. The `artifacts/` folder is not tracked by git.

**Comparison pairs.** These are in `docs/images/mori-garden-visual-1.1/`:

| # | Frame | Pair |
| --- | --- | --- |
| 1 | Overview of the lawn | `01-overview.jpg` |
| 2 | Grass up close | `11-grass-closeup.jpg` |
| 3 | Grass from the play camera | `12-grass-game-camera.jpg` |
| 4 | Ferns by the waterfall | `13-ferns-waterfall.jpg` |
| 5 | Ferns by the rocks | `14-ferns-rocks.jpg` |
| 6 | A small fern group by a tree | `15-ferns-tree.jpg` |
| 7 | Trunk up close | `16-trunk-closeup.jpg` |
| 8 | Whole tree | `17-tree-whole.jpg` |
| 9 | Garden overview with the new look | `01-overview.jpg` |
| — | Dusk overview and dusk ferns | `07-overview-dusk.jpg`, `18-ferns-waterfall-dusk.jpg` |

**Re-running.** To repeat the review, set `MORI_SAVE_DIRECTORY` to a copied save inside `artifacts` and
`MORI_REVIEW_TAG=garden-visual-1.1`, then run `--garden-visual-review`, adding `--review-before` for the "before"
name.

## Known limitations

- **Reference.** The look was matched to the SA2B traits listed in the task: saturated lawn, fine simple grass,
  compact tropical plants, plain brown trunks and soft stylisation. The reference page's images were not loaded
  during this stage.
- **Plant cost.** The plants cost about 0.8–0.9 ms per frame, mostly triangles in the shadow cascades. If that
  matters on a weaker machine, the cheapest next step is to stop the small ferns casting shadows, or to use 14 rows
  instead of 20 per frond.
- **Plant detail.** The notched fern edge is geometric, so it looks slightly saw-toothed at very close range. There
  is no level of detail; far plants simply get small.
- **Re-laying.** Plants are laid out when the garden is built. If the tree list changes, they are re-checked
  against it the next time the garden is built.
- **Distant lawn.** Far from the camera, mipmapping turns the lawn into a nearly even colour. That is intended for
  the SA2B look.
