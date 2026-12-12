# AUDIO.1 — World music

WorldMusicController owns two non-spatial players on the Music bus. Location keys come from WorldTravel/WorldCatalog. Race and karate contexts follow the live StadiumSession, including returning to Stadium on final results and preserving Karate during intermissions. After an in-progress two-second linear-gain fade, the controller services the latest queued context. It releases the outgoing stream and only loads the requested track. Missing tracks fade to silence. Repeat requests preserve playback. Music Volume is stored per profile in display-settings.cfg; M toggles temporary bus mute without changing the saved percentage. The Music bus starts at -18 dB at 100%.

| Context | Resource |
| --- | --- |
| Mori Garden | Existing repository Audio/garden-loop.wav, retained and used as a looping imported stream |
| Garden Plaza | Audio/Music/plaza.ogg, pending |
| Coastal Cove | Audio/Music/coastal-cove.ogg, pending |
| Windfall Meadow | Audio/Music/windfall-meadow.ogg, pending |
| Forgotten Greenhouse | Audio/Music/forgotten-greenhouse.ogg, pending |
| Star Stadium | Audio/Music/stadium.ogg, pending |
| Chao Race | Audio/Music/race.ogg, pending |
| Chao Karate | Audio/Music/karate.ogg, pending |

No new assets were added. The existing WAV is taken from the published base; its original author and license were not independently established here. No third-party recordings were imported. The pending contexts need original or explicitly licensed full compositions. Add an imported Ogg with the listed name to enable a context.

Build and targeted scene: run Godot .NET with --headless --path . res://Tests/MusicControllerCheck.tscn. The scene tests context selection, volume, mute, repeated requests and missing tracks. Artistic quality and transitions between two different audible compositions require listening after the remaining assets are available.
