# Game menu

`GardenGame.Menu.cs` (behaviour) and `GameMenu.cs` (look). Checks: `--menu-check`; pictures: `--menu-review`.

![Title, settings, pause and a new garden](images/menu/sheet.jpg)

- **Opening film.** Every normal start first shows the night train film, `OpeningFilm.cs` with `Assets/Cutscene/night-train.ogv`; Esc skips it. The garden waits while it runs. The words under the picture are text in the code, not part of the video. This is not the final version. Check: `--opening-check`.
- **Title screen.** A normal start opens it over the living garden: the camera circles slowly, the Pets go on with their day. The logo is drawn by hand, letter by letter. Choices: Continue, New Garden, Load Game, Settings, Controls, Exit Game. Command line modes and tests start without it.
- **Pause (Esc).** Resume, Save Game, Load Game, Settings, Controls, Title Screen, Exit Game. Beside them stands an overview of the garden: place, garden time, stars, and every Pet and egg.
- **Settings.** Overall and music volume, Gardener, render distance, exploration indicators, fullscreen.
- **New Garden** never costs anything: the present garden is written into a free slot first and read back. If no slot is free or the copy cannot be read, nothing begins anew.
- Mouse, and arrow keys with Enter; Esc goes one step back.
