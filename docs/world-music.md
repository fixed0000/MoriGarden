# MoriGarden world music

WorldMusicController owns two non-spatial players on the Music bus. WorldTravel and WorldCatalog supply the location IDs. Race and Karate follow live StadiumSession state. A two-second linear-gain crossfade releases the old stream, and the latest pending context takes precedence after any ongoing fade. Music Volume is stored per profile; M toggles temporary mute. The Music bus starts at -18 dB at 100%.

| Context | Track | Tempo | Loop | Main instruments |
| --- | --- | ---: | ---: | --- |
| Mori Garden | Existing garden-loop.wav | — | Existing | Original project asset, retained |
| Garden Plaza | Market Umbrellas (plaza.ogg) | 112 BPM | 2:17.143 | Electric piano, jazz guitar, acoustic bass, vibraphone, alto sax |
| Coastal Cove | Saltwater Postcard (coastal-cove.ogg) | 96 BPM | 2:40.000 | Marimba, nylon guitar, finger bass, bottle blow, xylophone |
| Windfall Meadow | Trail of Seedlings (windfall-meadow.ogg) | 87 BPM | 2:12.414 | Flute, steel guitar, cello, strings, oboe |
| Forgotten Greenhouse | Rain Under Glass (forgotten-greenhouse.ogg) | 72 BPM | 2:40.000 | Piano, music box, contrabass, warm pad, celesta |
| Star Stadium | Pennants in the Sun (stadium.ogg) | 124 BPM | 2:03.871 | Synth brass, electric piano, bass, muted guitar, trumpet |
| Chao Race | Ribbon Sprint (race.ogg) | 148 BPM | 1:43.784 | Saw lead, square synth, synth bass, bass-and-lead pad, tubular bells |
| Chao Karate | The Quiet Count (karate.ogg) | 132 BPM | 1:56.364 | Synth lead and pad, electric guitar, synth bass, synth brass |

The seven Ogg recordings are original instrumental scores for MoriGarden, authored for this project in Tools/render_location_music.py. The source encodes separate melodic cells, harmonies, arrangements, rhythmic patterns and instrument programs. The GeneralUser GS instrument bank is by S. Christian Collins. Its [license v2.0](https://github.com/mrbumpy409/GeneralUser-GS/blob/main/documentation/LICENSE.txt) permits distributing rendered music. The SoundFont itself is excluded. No Sonic recordings or melodies were used.

## Reproduce

Install Python packages mido, numpy, soundfile, pyloudnorm and imageio-ffmpeg in a virtual environment and use FluidSynth 2.6.3. Obtain GeneralUser-GS.sf2 from the [author repository](https://github.com/mrbumpy409/GeneralUser-GS). The bank SHA-256 used here was 9575028c7a1f589f5770fccc8cff2734566af40cd26ed836944e9a5152688cfe. Run:

    python Tools/render_location_music.py PATH_TO_FLUIDSYNTH PATH_TO_SF2

The renderer sequences two cycles and exports the second with the first cycle's instrument releases and reverb. It matches the sampled endpoint, normalizes to approximately -18 LUFS, encodes 44.1 kHz stereo Vorbis and validates the decoded frame count and peak.

## Verification

Godot 4.5.1 imported all seven loops. The build and headless Tests/MusicControllerCheck.tscn passed. The scene checks that every context starts a loop, two players play through crossfade, the outgoing stream is released, rapid transitions settle on the latest context, missing resources fade to silence, and volume/mute leave the effects bus alone. Godot still emits the AUDIO.1 ObjectDB warning on scene shutdown. Decode, loudness and loop endpoints were measured for every file. Full listening and artistic sign-off remain open.
