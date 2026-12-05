# Your pictures for the Tiny Garden

Put PNG files (with transparency) into this folder using the names below. A picture you provide replaces
the built-in placeholder the next time the Tiny Garden starts; anything you have not drawn yet keeps its
placeholder. `_templates/` holds every placeholder with its exact name and size: copy one, draw over it,
and save it here under the same name (without `_templates/`).

Pixel art is not required: painted, smooth or pixel pictures all work, at any resolution.

## Chao — `chao/`

`chao/<state>_<direction>_<frame>.png`, frames numbered from 0 with no gaps.

| State | Directions | Placeholder frames | Speed |
| --- | --- | --- | --- |
| `idle` | front, back, side | 2 | 2 fps |
| `walk` | front, back, side | 4 | 8 fps |
| `sit` | front | 2 | 1.5 fps |
| `sleep` | front | 2 | 1.5 fps |
| `eat` | front | 2 | 4 fps |
| `happy` | front | 2 | 6 fps |
| `sad` | front | 2 | 2 fps |
| `blink` (optional) | front, side | 1 | shown for a moment while idle |

- `side` is drawn facing **right**; the game mirrors it for walking left.
- A missing direction uses `front`. One picture without numbers (`chao/sit.png`) also works.
- You may use any number of frames (up to 24).
- Recommended canvas: **256 × 256** (the placeholders are 192 × 192). Any square-ish size works:
  the Chao is scaled to the same height on screen.
- Put the **feet at the bottom centre** of the canvas, with a small margin (about 4–8% of the height).
  Keep the same canvas size and foot position in every frame so the Chao does not jump.

## Garden — `garden/`

| File | Recommended size | Anchor |
| --- | --- | --- |
| `background.png` | 1280 × 800 | top-left corner of the garden |
| `pond.png` | 340 × 190 | centre of the pond |
| `tree_0.png`, `tree_1.png` | 240 × 280 | bottom centre = base of the trunk |
| `flower_0.png` … `flower_3.png` | 56 × 56 | bottom centre = stem |
| `rest_spot.png` | 150 × 90 | centre of the cushion |

The walkable shape of the garden (lawn, pond, tree trunks) is fixed in `TinyGardenLayout.cs`, so keep the
pond and the trees where the placeholders are.

## Items and effects — `items/`, `fx/`

`items/fruit_garden.png`, `fruit_blue_square.png`, `fruit_yellow_triangle.png`, `fruit_red_round.png`,
`fruit_green_diamond.png`, `fruit_moonblossom.png` (56 × 56, fruit centred); `fx/heart.png` (44 × 40).

## Where else pictures are read from

1. A folder named in the environment variable `MORI_TINY_ART` (handy while drawing on a PC).
2. `user://tiny-garden/art/` — the app's data folder (on Windows
   `%APPDATA%\Godot\app_userdata\<game name>\tiny-garden\art`). This also works on phones, where the
   project folder cannot be edited.
3. This folder (`res://TinyGarden/Art/`), which is shipped with the game. For an exported build, open the
   project in the Godot editor once so the new PNGs are imported.
