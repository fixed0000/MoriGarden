# Marble Isle, Whisper Birches, First Snow Pass

## Marble Isle: the second garden

`Scripts/MarbleIsle.cs`, area `marble-isle`, `GardenZone.MarbleIsle`. A round marble island with a three-bowl fountain, four statues,
a ring of columns and a small temple (a dry place in the rain); the sea goes on to the horizon. The gate is in the plaza.

- Only a kind Pet is let in: `MarbleIsle.Welcomes` (Kindness from 12, or from 0 with a bond of 70). Carry it through the gate and set it down: it lives there from then on
  (`GardenEggState.Home`), and moves back when it is carried to Mori Garden and set down.
- Life there is the garden's own: walks, watching (fountain, statues, sea), meeting, weather. Two small fruit trees feed those who live there (E shakes a tree or picks up a fruit). Toys, beds and the shop stay in Mori Garden.
- `IsleWonders.cs`: by day two dolphins pass and leap; by night a small light in the colour of each resident drifts out to sea.
  Whoever stands at the balustrade follows them with the eyes. Colliders marked `see_through` (the balustrade, the floor under the water) do not stop a look.
- `--isle-check`, `--isle-review` (pictures).

## Places behind the forest

`ExpeditionSites.cs` holds what they share: size, ground, gates in the meadow, `PlaceMission`. A new place needs an `ExpeditionSite`, an entry in `ExpeditionSite.All`,
`ExpeditionArt.Builders`, two routes in `WorldCatalog.Default`, a season in `WeatherTaste.SeasonOf` and a track in `Audio/Music`.
`WorldCatalog.Flat` stays at the first seven areas: the small 2D garden has maps for these.

### Whisper Birches: "The quiet guest" (`BirchGrove.cs`, `FawnMission.cs`)

Somebody shy lives there. Three traces tell what it eats (rowan berries, acorns, golden apples), where it feels safe (Fern Hollow, Ring of Stones, Fallen Birch)
and how it wants to be met. The answer is drawn anew in every game. E reads a trace, F asks a Pet to sniff: it looks where the smell leads.
Lay the right food on the flat stone of the right clearing, step back 8 m, stand still. The calmest Pet sits down near the stone; the fawn comes only then.
A wrong place: nothing stirs. A wrong supper: white ears between the trunks, and it goes. Haste, coming too close or a restless Pet that was not told to wait (T) frighten it; it comes again.
Afterwards it lives in the open and greets quiet Pets.

### First Snow Pass: "What the mountain wants to hear" (`SnowPass.cs`)

Three cairns, each with a line about one of the Pets who came along (timid, curious, kind, restless, solitary, hungry, chatty, calm). The lines are chosen for the team of the first visit,
the answer is always whoever has most of that trait among those present, so it can be solved with any team. F asks the nearest Pet to lay a paw on the stone. After a second mistake that Pet looks round at the right one.
With each warm stone the storm gets weaker; after the third the northern lights appear and stay.

- `--sites-check` plays both to the end; `--sites-review` takes pictures.
- Music: `Tools/render_place_music.py`; the fawn: `Tools/birch_fawn.py`.
