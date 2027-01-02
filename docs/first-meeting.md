# First meeting at the Flooded Station

The player leaves the train, explores the station alone and finds a wild Pet in the court with the stone circle. A scene of about 50 seconds follows. Then the Pet flies away and the player runs after it, as far as the arch on the headland.

![The first contact](images/first-meeting/contact.jpg)

## How to try it

Double-click [ArrivalPreview.cmd](../ArrivalPreview.cmd). It uses a separate profile, so the saves of the game are not touched.

| Key | Action |
| --- | --- |
| Esc | Skip the scene. The result is the same as after watching it |
| F7 | Begin the meeting anew, at the train |

## The four states

| State | What happens | What is kept |
| --- | --- | --- |
| Exploring | No scene, no hint. The Pet is busy at the stone circle | Nothing but the state |
| The scene | Starts once, when the hero comes near | Nothing: who leaves during it finds the Pet in the court again |
| Following | The Pet runs and flies ahead, waits, looks back | The last of nine places where it has waited |
| Finished | The Pet sits at the exit. The player walks freely | That it is finished |

- The record is `Expedition.FirstMeeting`. Saves from before have none and load as they were.
- There is always exactly one Pet, with the fixed id `story-first-pet`. It is not given to the player and does not appear in the garden.
- The test mode keeps its state in its own file. The later story route only has to call `BeginFirstMeeting`.

## Following

![Over the pool](images/first-meeting/rotunda.jpg)

- The Pet lands in the passage, circles the great wheel in the round hall, crosses the bridge on foot, takes a short cut over the pool, hops down the steps and crosses the bay.
- It hurries when the hero hurries, and swerves when they meet. If the hero stays behind it waits; if it is out of sight it comes back.
- No timer, no way to lose, no abilities that the hero does not have already.

![On the shore](images/first-meeting/shore.jpg)

## How it is made

| File | Part |
| --- | --- |
| `FirstMeeting.cs` | The states and the one Pet, moved by the shared core of the Pets |
| `FirstMeeting.Scene.cs` | The scene: poses, faces, eighteen takes, four lines |
| `FirstMeeting.Follow.cs` | The way, its flights and the waiting places |
| `FirstMeeting.Sound.cs` | Water, wind, far sea, echoing steps, wings. All computed, no music |
| `AvatarWalk.Acting.cs`, `ImportedTamagochi.Acting.cs` | Acting for hero and Pet; hands, paws and feet reach exact points (IK) |
| `StageTrack.cs` | Written movements without overshoot, and ways measured in metres |

Subtitles are in English and Japanese. There is no voice.

## Checks

`--first-meeting-check` (with `--arrival-preview=station`; `MORI_MEETING_PART` = `way`, `scene`, `skip`, `back` or `follow` for one part) checks among other things:

- room for the whole body of the Pet at about 1600 places of its way, and dry feet;
- nobody jumps, feet do not slide, the paw touches the fingers, the camera is never inside a stone;
- Esc at three different moments gives the same result as the end of the scene;
- every kept place loads with one Pet in sight of the hero;
- the way to the exit, walking, running and with a rest.

`--first-meeting-film` plays the whole episode by itself for a recording (Godot's `--write-movie`); `--first-meeting-views` saves pictures of chosen moments.
