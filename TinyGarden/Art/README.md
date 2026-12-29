# Your pictures for MoriGarden 2D

Every picture in the 2D world has a file name. Put a PNG (with transparency) with that name into this folder and
it replaces the built-in picture the next time the game starts; anything you have not drawn yet keeps its
built-in look. `_templates/` holds every built-in picture with its exact name and size: copy one, draw over it,
and save it here under the same name (without `_templates/`). To rewrite the templates after the game changes,
run the 2D scene with `-- --tiny-export-templates`.

Pixel art is not required: painted, smooth or pixel pictures all work.

**Pictures never decide where you can walk.** Water, walls, trunks, rocks and gates are map data in
`TinyGarden/World/TinyAreas.<Area>.cs`. If you move something in a picture, move it in the map data as well.

## Ground tiles — `shared/terrain/`

`grass`, `lawn`, `meadow`, `dirt`, `path`, `sand`, `wetsand`, `stone`, `plaza`, `track`, `floor`, `moss`, `wood`,
`cliff`, `shallow`, `deep` (`.png`).

- **128 × 128, seamless**: the right edge must continue into the left edge and the bottom into the top.
  Every tile is repeated at 1:1 scale (never stretched).
- The game builds each map's ground from these tiles once, when the map is first shown. It paints soft, slightly
  uneven borders between surfaces, a wet rim and foam along water, and deep water inside shallow water.
- `shallow` and `deep` are the water colours; `wetsand` is also used for the wet rim around every water body.

## Objects — `shared/` and `areas/<area id>/`

Everything that stands on the ground: trees, bushes, rocks, arches, lamps, buildings, walls and so on.

- **Anchor: the bottom centre, 6 px above the bottom edge** is the point that touches the ground (the base of a
  trunk, the feet of a post). Depth sorting uses that point. A Tamagochi standing above it (further back) is drawn
  behind the picture, a Tamagochi below it (closer) in front, so a crown can cover a Tamagochi behind a tree.
- Keep the template's canvas size, or keep the same base point if you change the size.
- Flat things that lie on the ground (`stepping_stone`, `lily_pad`, `rest_spot`, `stadium_pad`, `shell`,
  `bridge`) are centred on their point and are always drawn under characters.

| Folder | Pictures |
| --- | --- |
| `shared/plants/` | `tree_round`, `tree_fruit_0`, `tree_fruit_1`, `tree_oak`, `tree_pine`, `bush`, `bush_flower`, `flower_0`…`flower_3`, `grass_tuft`, `reeds`, `lily_pad` |
| `shared/props/` | `arch_stone`, `arch_wood`, `stepping_stone`, `lamp`, `bench`, `planter`, `rock_big`, `rock_small`, `rock_flat`, `stump`, `log` |
| `areas/garden/` | `cliff_face`, `waterfall`, `rest_spot` |
| `areas/plaza/` | `pillar`, `monument`, `shop_stall`, `stadium_pad` |
| `areas/stadium/` | `entrance`, `stands` (drawn for the west side, mirrored for the east), `light_pole`, `flag`, `notice_board` |
| `areas/coastal-cove/` | `palm`, `driftwood`, `reef_rock`, `shell`, `beach_grass` |
| `areas/windfall-meadow/` | `oak_big`, `outcrop` |
| `areas/forgotten-greenhouse/` | `glass_wall`, `glass_side`, `doorway`, `bridge`, `planter_big`, `urn`, `sundial`, `fountain`, `pot_plant`, `vine` |

Glass (`glass_wall`, `glass_side`) should stay partly transparent, so plants and Tamagochi behind it remain visible.

**Old names still work.** Pictures made for the first Tiny Garden keep replacing their successors:
`garden/tree_0.png` → `shared/plants/tree_fruit_0`, `garden/tree_1.png` → `tree_fruit_1`,
`garden/flower_0…3.png` → `shared/plants/flower_0…3`, `garden/rest_spot.png` → `areas/garden/rest_spot`.
`garden/background.png` and `garden/pond.png` are no longer used: each map's ground is built from the tiles
above, and water is map data.

## Tamagochi — `tamagochi/`

`tamagochi/<state>_<direction>_<frame>.png`, frames numbered from 0 with no gaps.

| State | Directions | Built-in frames | Speed |
| --- | --- | --- | --- |
| `idle` | front, back, side | 2 | 2 fps |
| `walk` | front, back, side | 4 | 8 fps |
| `sit` | front | 2 | 1.5 fps |
| `sleep` | front | 2 | 1.5 fps |
| `eat` | front | 2 | 4 fps |
| `happy` | front | 2 | 6 fps |
| `sad` | front | 2 | 2 fps |
| `blink` (optional) | front, side | 1 | shown for a moment while idle |

- `side` faces **right**; the game mirrors it for walking left.
- A missing direction uses `front`; a single picture without numbers (`tamagochi/sit.png`) also works; up to 24
  frames. A missing animation never makes a Tamagochi invisible (the built-in frames are used).
- Recommended canvas **256 × 256** (built-in: 192 × 192). Feet at the **bottom centre** with a small margin
  (4–8 % of the height); the same canvas and foot position in every frame.
- The game colours the built-in Tamagochi from each Tamagochi's saved colour and draws children a little smaller.
  Your PNGs are used for every Tamagochi as drawn (no recolouring). Forms that have no picture of their own yet
  use the basic Tamagochi; the interface names the real form ("swift form (basic picture)").
- `tamagochi/egg.png`, `tamagochi/cocoon.png` (110 × 130, base at the bottom): eggs and cocoons, tinted with the
  Tamagochi's colour. They stand still with their status until their life is moved to 2D.

## The player — `player/`

`player/<state>_<direction>_<frame>.png` with `idle` (2 frames, 2 fps) and `walk` (4 frames, 8 fps), directions
`front`, `back`, `side` (facing right). Built-in canvas 128 × 192, feet at the bottom centre 6 px up. Any size
works: the player is scaled to the same height on screen.

## Animals — `creatures/`

`creatures/<kind>_<frame>.png` for `rabbit`, `songbird`, `parrot`, `bear-cub`, `gorilla`, `penguin`, `fish`,
`dragonfly` (2 built-in frames, 96 × 96, facing right, base at the bottom centre). These are the animals that
exist in the 3D areas (training animals and pond life in the garden, wild animals in the meadow and the
greenhouse); they never get a PetState.

## Items and effects — `items/`, `fx/`

`items/fruit_garden.png`, `fruit_blue_square.png`, `fruit_yellow_triangle.png`, `fruit_red_round.png`,
`fruit_green_diamond.png`, `fruit_moonblossom.png` (56 × 56, fruit centred); `fx/heart.png` (44 × 40).

## Where else pictures are read from

1. A folder named in the environment variable `MORI_TINY_ART` (handy while drawing on a PC).
2. `user://tiny-garden/art/` — the app's data folder (on Windows
   `%APPDATA%\Godot\app_userdata\<game name>\tiny-garden\art`). This also works on phones.
3. This folder (`res://TinyGarden/Art/`), which is shipped with the game. For an exported build, open the
   project in the Godot editor once so the new PNGs are imported.
