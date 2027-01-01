# Flooded Station

Flooded Station is a 3D story area registered as `flooded-station` in `WorldCatalog.Default`. The opening film still runs behind the title screen. The station is available through an isolated preview. A future story transition can use `HeroArrival`. The coastal trail ends in the current scene.

## Play the preview

Run from the project directory with Godot Mono 4.5.1, or use the project's bundled executable.

```powershell
$godot = (Get-ChildItem .tools -Recurse -Filter '*console.exe' | Select-Object -First 1).FullName
& $godot --path . -- --station-preview
```

Use the usual movement and camera controls. The preview creates a separate process-scoped smoke profile. Pass `--station-check` to run the route test. With a graphical renderer, it also writes the uncompressed captures to `artifacts/station/views`. Set `MORI_LANGUAGE=ja` to display **水没駅**.

## Layout and integration

- **Arrival platform.** Three stationary commuter cars sit next to a broad stone platform. The interior palette, doors, seats and white hand straps follow the existing film. The film primarily shows the interior. The station-facing exterior, overall dimensions and final orientation are authored for this location.
- **Two levels to explore.** The platform opens onto an east gallery and a partly sheltered court with a low stone at the future meeting mark. The tidal bridge reaches the northern arcade. A separate ramp leads into the flooded undercroft and back onto the platform.
- **Coastal route.** Stairs and a parallel ramp descend to the shore. Beyond the outer arch, a low terrace rises to an exposed coastal view. The trail bends inland and terminates here, with open ocean and ruined islands visible across the water.
- **Story handoff.** `Markers` contains the hero's arrival, the meeting mark, two opposing meeting camera angles, the ground route and a separate five-point flight route. The ground route also supplies the existing `GroundMap` and uses the shared body clearance and support queries. No character is spawned for the future meeting.
- **Physics and rendering.** Steps, decks, ramps and piers use fitted box collision, curved arch rings use triangle collision and nearby rocks have fitted convex collision. The player uses the normal movement and camera controllers. Entering deep water after a fall returns the player to the last supported dry position. Water depth and wet-state queries use `NaturalWaterBody`. The station adds a shallow-water optical variant to the shared material and uses the existing wind loop. Stone and rock use the shared textured materials. Repeated boxes are instanced by material in 14-metre cells so the renderer can cull groups independently. Distant rocks have a low-poly mesh and cast no shadows.
- **Compatibility.** The new zone enum value is appended. The 2D catalog and the current story and travel graph keep their existing entries. The station uses the existing English and Japanese word book.

## Review frames

Captured from the running 3D scene. Frames with a `route-` prefix use the player camera.

![Station overview](images/flooded-station/StationOverview.jpg)

| Area | Captures |
| --- | --- |
| Arrival | [Platform](images/flooded-station/TrainArrival.jpg), [inside the carriage](images/flooded-station/InsideTheCarriage.jpg), [player view](images/flooded-station/route-ArrivalPlatform.jpg) |
| Lower station and ocean | [Flooded gallery](images/flooded-station/FloodedUndercroft.jpg), [ocean terrace](images/flooded-station/OceanTerrace.jpg) |
| Future encounter | [Approach](images/flooded-station/EncounterOverShoulder.jpg), [reverse angle](images/flooded-station/EncounterReverse.jpg), [player view](images/flooded-station/route-EncounterCourt.jpg) |
| Coastal route | [Tidal bridge](images/flooded-station/Bridge.jpg), [player on the bridge](images/flooded-station/route-TidalBridge.jpg), [coastal exit](images/flooded-station/CoastExit.jpg), [player at the exit](images/flooded-station/route-CoastExit.jpg) |

## Acceptance

- Build succeeded with zero errors. The C# suite passed 3,398 checks. The Python editor suite passed 188 tests.
- `--station-check` reached all 11 ground marks using the real player controller and camera. It also checked the walk into the lower gallery and back up the ramp, land recovery after a deep fall and Japanese localization. All 10 links passed the shared collision and support queries for both the young and adult profiles.
- The graphical scene used Godot 4.5.1 Compatibility with an RTX 2060 SUPER. The stationary overview averaged 120.7 FPS across 48 frames at 2333 × 1458, measured before image writes. This is a spot measurement for one view and one machine. The report contains 13 captures at that resolution.
- The isolated preview also remained active for 385-frame headless and graphical launches with no scripted garden smoke transitions.
- `opening-check` passed 27 checks. `gardens-check`, `water-check` and `water-jump-check` passed. The full scene smoke test reached `SMOKE_OK`.
- The user profile's `pet.json` and `pet.json.bak` both retained SHA-256 `BA64ABA91296B723DAF8423D6CC57625AABE0D20E9C0538BEEE07A3C12B6795A`. The copied regression fixture retained `0B64BFBBC378557856D2A4BFB7FAC5CB2FA7645A56A9987BCFB429EDE8A91373`.

The scene is a playable environment built with MoriGarden's stylized rendering. The captures document what is implemented, including the procedural architecture and material detail. Production art quality remains a visual review criterion.
