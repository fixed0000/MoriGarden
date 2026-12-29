# MoriGarden world music

WorldMusicController owns one non-spatial player on the Music bus. WorldTravel and WorldCatalog supply the location IDs. Race and Karate follow live StadiumSession state. A 1.2-second fade-out stops and releases the old stream before a 1.25-second fade-in of the latest requested context, without an added pause. Both directions use the same smoothstep gain curve. Returning before stop reverses the fade at the current gain and keeps the playback position. Music Volume is stored per profile; M toggles temporary mute. The Music bus starts at -18 dB at 100%.

| Context | Track | Tempo | Loop | Main instruments |
| --- | --- | ---: | ---: | --- |
| Mori Garden | Existing garden-loop.wav | — | Existing | Original project asset, retained |
| Garden Plaza | Market Umbrellas (plaza.ogg) | 112 BPM | 2:17.143 | Electric piano, jazz guitar, acoustic bass, vibraphone, alto sax |
| Coastal Cove | Saltwater Postcard (coastal-cove.ogg) | 96 BPM | 2:40.000 | Marimba, nylon guitar, finger bass, bottle blow, xylophone |
| Windfall Meadow | Trail of Seedlings (windfall-meadow.ogg) | 87 BPM | 2:12.414 | Flute, steel guitar, cello, strings, oboe |
| Forgotten Greenhouse | Rain Under Glass (forgotten-greenhouse.ogg) | 72 BPM | 2:40.000 | Piano, music box, contrabass, warm pad, celesta |
| Star Stadium | Pennants in the Sun (stadium.ogg) | 124 BPM | 2:03.871 | Synth brass, electric piano, bass, muted guitar, trumpet |
| Tamagochi Race | Ribbon Sprint (race.ogg) | 148 BPM | 1:43.784 | Saw lead, square synth, synth bass, bass-and-lead pad, tubular bells |
| Tamagochi Karate | Bow and Begin (karate.ogg) | 126 BPM | 1:46.667 | Flute, shamisen, koto, skin drums, wood block (synthesised, Tools/render_lead_sheets.py) |
| Tamagochi Academy | First Lesson (tamagochi-academy.ogg) | 100 BPM | 2:33.600 | Flute, celesta, acoustic bass, choir pad, clarinet |
| Hidden Shrine | Two Bows, Two Claps (hidden-shrine.ogg) | 54 BPM | 1:28.889 | Bamboo flute, koto, temple bell (synthesised, Tools/render_lead_sheets.py) |

The recordings are original instrumental scores for MoriGarden, authored for this project in Tools/render_location_music.py, render_lead_sheets.py and render_place_music.py. The source encodes separate melodic cells, harmonies, arrangements, rhythmic patterns and instrument programs. The GeneralUser GS instrument bank is by S. Christian Collins. Its [license v2.0](https://github.com/mrbumpy409/GeneralUser-GS/blob/main/documentation/LICENSE.txt) permits distributing rendered music. The SoundFont itself is excluded. No Sonic recordings or melodies were used.

The former karate track took its notes from short cells set on eight unrelated chords in turn, with the seventh and the flat second among them, so no phrase was ever answered. The new one is written out note by note in D minor: one motif, a question of four bars and its answer (A), a second theme that ends on the dominant (B) and a quiet turn of the motif an octave lower (C), in the form AABACBA. Bass and drums stand on the same beats in every bar.

## Reproduce

Install Python packages mido, numpy, soundfile, pyloudnorm and imageio-ffmpeg in a virtual environment and use FluidSynth 2.6.3. Obtain GeneralUser-GS.sf2 from the [author repository](https://github.com/mrbumpy409/GeneralUser-GS). The bank SHA-256 used here was 9575028c7a1f589f5770fccc8cff2734566af40cd26ed836944e9a5152688cfe. Run:

    python Tools/render_location_music.py PATH_TO_FLUIDSYNTH PATH_TO_SF2

The renderer sequences two cycles and exports the second with the first cycle's instrument releases and reverb. It matches the sampled endpoint, normalizes to approximately -18 LUFS, encodes 44.1 kHz stereo Vorbis and validates the decoded frame count and peak.

## Verification

Godot 4.5.1 imported all seven loops. The build and headless Tests/MusicControllerCheck.tscn passed. The scene checks that every context starts a loop, only one player can run, the outgoing stream releases before the next starts, interrupted fades retain gain, rapid transitions settle on the latest context, and volume/mute leave the effects bus alone. The separate --music-pause-check opens the actual pause menu and checks that the fade completes and mute preserves playback. Godot still emits the AUDIO.1 ObjectDB warning on scene shutdown. Decode, loudness and loop endpoints were measured for every file. Full listening and artistic sign-off remain open.

## AUDIO.3 score revisions

Market Umbrellas and Pennants in the Sun retain their original tempo, harmony,
instrument programs, bass, accompaniment and percussion. The two leading
parts use revised melodic cells and alternate answers on selected reprises.
An event comparison against 3fbdf37 confirmed identical accompaniment
events in both scores and identical whole arrangements for the other five.

Render just these two scores by adding --track plaza --track stadium to the
command above. Godot imported both revisions and the playback checks passed.
The decoded stereo 44.1 kHz files measure -18.00 LUFS each. Plaza peaks at
0.673 and Stadium at 0.645 on a full-scale normalized axis. The respective
decoded endpoint differences are 0.00021 and 0.00218. SHA-256 comparisons
against 3fbdf37 matched for every other WAV and Ogg under Audio.

## AUDIO.4 handwritten scores

Plaza now uses a C-major eight-bar swing theme with a pickup, descending
answers, a quieter contrasting phrase and a dominant turnaround. Stadium
uses a D-major eight-bar fanfare with a repeated-note call, a quieter bridge
and a closing dominant. The full lead sheets in
Tools/location_music_lead_sheets.py specify absolute notes, rests, durations
and bar-by-bar chords. Both tracks retain their tempo, duration and instrument
programs. Bass and kick share downbeats, while short accompaniment stabs
answer on the backbeat. Alternate leads take turns in the bridge.

The same two-track render command applies. Decoded Plaza measures -17.98 LUFS
with peak 0.751 and seam delta 0.00015. Stadium measures -17.99 LUFS with peak
0.712 and seam delta 0.00009. Both are stereo 44.1 kHz Vorbis. The other
arrangements match AUDIO.3 note for note, and the other tracked WAV and Ogg
files have identical SHA-256 hashes. Godot import and controller checks passed.
Full listening remains pending.

## FIX.3 race theme

Race uses a handwritten eight-bar D-major lead. Two short rising calls and
descending answers recur with a varied ending and a lower contrasting phrase.
Kick and bass share their accents, with light chord stabs and snare on the
backbeat. The last bar resolves to D and leaves room before the loop restarts.

Render with `--track race`. The stereo 44.1 kHz Vorbis is 103.784 seconds
at 148 BPM. Decoded measurements are -17.99 LUFS, peak 0.691, and endpoint
difference 0.00002. Run the live Stadium playback check with
`--music-pause-check --race-theme` on an isolated test profile.

## G.3A academy theme

Tamagochi Academy ("First Lesson") is a calm classroom stroll in C major at 100 BPM:
a flute lead (the first lesson taught there), celesta arpeggios, a walking
upright bass, a choir pad in the middle sections and a clarinet answer, in the
renderer's eight-section form. It is a new "lesson" style in
Tools/render_location_music.py; no other score changed.

Render with `--track tamagochi-academy`. The decoded stereo 44.1 kHz Vorbis is
153.600 seconds, peaks at 0.464, measures -17.97 LUFS and has a seam delta of
0.00217. The bank matched the SHA-256 above; FluidSynth 2.6.3. Godot imported
the loop (the headless import needs Blender import disabled because of
Assets/player-rig.blend; it was run on a temporary copy of the project) and
the --music-pause-check travel and pause checks passed with the new area.
Full listening remains pending.

## Title, night, podium and Jewel race

Four original scores from `Tools/render_scene_music.py`. Title, night garden and podium
grow from one motif (D G A B), so they sound like one place at different hours; the
Jewel race has a tune of its own.

| Track | File | Length | Where |
| --- | --- | --- | --- |
| Title | `title.ogg` | 130 s | title screen |
| Night garden | `garden-night.ogg` | 136 s | gardens after dark |
| Jewel race | `jewel-race.ogg` | 93 s | the six Jewel courses |
| Podium | `podium.ogg` | 99 s | results and award ceremony |

`python Tools/render_scene_music.py --check` compares every note with its chord. The
night garden begins when daylight falls below .20 and ends above .34, so the track does
not flicker at dusk. `--music-pause-check` covers the switches. Full listening by a
person remains pending.
