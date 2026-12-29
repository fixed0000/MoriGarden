"""Four original scores around one little tune (D G A B, "the garden gate"): the title screen, the garden at night,
the awards; and the race on the Jewel courses, which has a tune of its own. Written out note by note, no recording is used.

blender -b --factory-startup -P Tools/render_scene_music.py -- Audio/Music [track ...]
python Tools/render_scene_music.py --check        the notes against their chords, without sound

A phrase has one chord per bar; a token is a pitch and its length in eighth notes, a dash is a rest.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from render_lead_sheets import CHORDS, RATE, bell, drum, flute, midi, pluck, wood

TITLE = {
    "I": ("G C", "-8 | -8"),
    "A": ("G Em C D G Bm D G",
          """D5:2 G5:3 A5:1 B5:2 | B5:3 A5:1 G5:2 -2 | E5:2 G5:3 A5:1 C6:2 | A5:3 F#5:1 D5:2 -2 |
             D5:2 G5:3 A5:1 B5:2 | D6:3 B5:1 F#5:2 -2 | F#5:2 A5:2 C6:2 A5:2 | G5:6 -2"""),
    "B": ("Em C G D Em C Am D",
          """G5:3 F#5:1 E5:2 B4:2 | C5:2 E5:2 G5:3 -1 | B5:3 A5:1 G5:2 D5:2 | F#5:2 A5:4 -2 |
             G5:3 F#5:1 E5:2 B4:2 | C5:2 E5:2 C6:3 -1 | C6:2 B5:1 A5:1 E5:2 A5:2 | A5:3 G5:1 F#5:2 -2"""),
}
NIGHT = {
    "I": ("G C", "-6 | -6"),
    "A": ("G Em C D G Bm D G",
          """D5:2 G5:2 A5:2 | B5:4 G5:2 | E5:2 G5:2 C6:2 | A5:5 -1 | D5:2 G5:2 A5:2 | B5:3 A5:1 F#5:2 | F#5:2 A5:2 C6:2 | G5:5 -1"""),
    "B": ("Em C G D Am Em D G",
          """B5:3 A5:1 G5:2 | E5:4 G5:2 | D5:3 E5:1 G5:2 | A5:5 -1 | C6:3 B5:1 A5:2 | G5:4 E5:2 | F#5:2 E5:2 D5:2 | G5:5 -1"""),
}
JEWEL = {
    "A": ("Am F C G Am F G Am",
          """A4:1 C5:1 E5:2 D5:1 C5:1 E5:2 | F5:3 E5:1 C5:2 -2 | G5:2 E5:1 G5:1 C6:2 G5:2 | D5:3 E5:1 D5:2 -2 |
             A4:1 C5:1 E5:2 D5:1 C5:1 E5:2 | A5:3 G5:1 F5:2 -2 | G5:2 F5:1 D5:1 B4:2 D5:2 | A4:2 C5:1 B4:1 A4:2 -2"""),
    "B": ("F G C Am F G E E",
          """A5:3 G5:1 F5:2 C5:2 | B5:3 A5:1 G5:2 D5:2 | C6:2 G5:2 E5:2 G5:2 | A5:4 E5:2 -2 |
             A5:3 G5:1 F5:2 C5:2 | B5:2 D6:2 B5:2 G5:2 | G#5:3 B5:1 E5:2 -2 | B4:2 E5:2 G#5:2 -2"""),
    "C": ("Am Am F F G G E E",
          """A4:2 A4:1 C5:1 D5:2 E5:2 | E5:3 D5:1 C5:2 -2 | F4:2 F4:1 A4:1 C5:2 A4:2 | A4:3 G4:1 F4:2 -2 |
             G4:2 G4:1 B4:1 D5:2 G5:2 | G5:3 D5:1 B4:2 -2 | E5:2 G#5:2 B5:2 G#5:2 | E5:4 -4"""),
}
PODIUM = {
    "A": ("G C G D G Em D G",
          """D5:1 D5:1 G5:2 B5:2 D6:2 | E6:3 D6:1 C6:2 -2 | B5:2 D6:2 B5:1 A5:1 G5:2 | A5:5 -3 |
             D5:1 D5:1 G5:2 B5:2 D6:2 | E6:3 D6:1 B5:2 -2 | A5:2 B5:1 C6:1 A5:2 F#5:2 | G5:5 -3"""),
    "B": ("C D Bm Em C D G G",
          """E5:2 G5:2 C6:3 B5:1 | A5:2 F#5:1 A5:1 D6:3 -1 | D6:3 B5:1 F#5:2 B5:2 | G5:4 B5:2 -2 |
             C6:2 B5:1 A5:1 G5:2 E5:2 | F#5:2 A5:2 C6:2 A5:2 | B5:3 A5:1 G5:2 D5:2 | G5:5 -3"""),
}
# The two tunes of the games in a circle; each lasts exactly as long as its game.
RING = {
    "A": ("G C D G Em Am D G",
          """D5:1 G5:1 A5:1 B5:1 A5:2 G5:2 | E5:1 G5:1 C6:1 B5:1 G5:2 E5:2 | F#5:1 A5:1 D6:1 C6:1 A5:2 F#5:2 | B5:2 G5:2 D5:3 -1 |
             E5:1 G5:1 B5:1 A5:1 G5:2 E5:2 | C6:2 A5:1 B5:1 C6:2 A5:2 | D6:2 A5:2 F#5:2 A5:2 | G5:2 B5:2 G5:3 -1"""),
}
TRAIN = {
    "A": ("G G C G D D C G",
          """G4:1 G4:1 B4:1 G4:1 D5:2 B4:2 | G4:1 G4:1 B4:1 D5:1 G5:3 -1 | E5:1 E5:1 G5:1 E5:1 C5:2 E5:2 | D5:2 B4:2 G4:3 -1 |
             A4:1 A4:1 D5:1 A4:1 F#5:2 D5:2 | A4:1 A4:1 D5:1 F#5:1 A5:3 -1 | G5:2 E5:1 G5:1 E5:2 C5:2 | D5:2 B4:1 A4:1 G4:3 -1"""),
}
# beats a minute, eighths in a bar, phrases, order, loudness, how far the room rings
SCORES = {"title": (92, 8, TITLE, "IABAABA", .095, 1.0), "garden-night": (66, 6, NIGHT, "IABAABA", .070, 1.25),
          "jewel-race": (144, 8, JEWEL, "AABACBA", .125, .45), "podium": (116, 8, PODIUM, "ABABAB", .115, .7),
          "ring-dance": (120, 8, RING, "A", .10, .4), "train": (16 * 60 / 17 * 2, 8, TRAIN, "A", .10, .35)}


def celesta(freq, seconds):
    t = np.arange(int(seconds * RATE)) / RATE
    return sum(a * np.sin(2 * np.pi * freq * r * t) * np.exp(-t * d) for r, a, d in ((1, 1, 2.1), (2, .22, 3.2), (4.01, .16, 6), (6.3, .05, 11))) * np.minimum(1, t / .003) * np.minimum(1, (seconds - t) / .05)


def strings(freq, seconds, rise=.5):
    t = np.arange(int(seconds * RATE)) / RATE
    out = np.zeros(len(t))
    for spread, start in ((.9962, .3), (1, 1.7), (1.0041, 4.1)):
        shake = np.cumsum(1 + .0018 * np.sin(2 * np.pi * 4.7 * t + start)) / RATE
        out += sum(np.sin(2 * np.pi * freq * spread * k * shake + start * k) / k ** 1.75 for k in range(1, 7))
    return out / 4.2 * np.minimum(1, t / rise) ** 1.3 * np.minimum(1, (seconds - t) / min(.7, seconds / 3))


def horn(freq, seconds):
    t = np.arange(int(seconds * RATE)) / RATE
    open_ = np.minimum(1, t / .055) * (.72 + .28 * np.exp(-t / .22))
    phase = 2 * np.pi * freq * np.cumsum(1 + .0035 * np.sin(2 * np.pi * 5.2 * t) * np.clip((t - .22) / .3, 0, 1)) / RATE
    return sum(np.sin(k * phase) / k ** (1.1 + .9 * (1 - open_)) for k in range(1, 9)) * open_ * np.minimum(1, (seconds - t) / .06) * .42


def brush(seconds, rng, dark=5):
    t = np.arange(int(seconds * RATE)) / RATE
    noise = rng.standard_normal(len(t))
    return (noise - np.convolve(noise, np.ones(dark) / dark, "same")) * np.exp(-t / (seconds * .22)) * .5


def bars_of(name):
    _, width, phrases, form, _, _ = SCORES[name]
    for turn, label in enumerate(form):
        chords, sheet = phrases[label]
        lines = sheet.split("|")
        assert len(lines) == len(chords.split()), (name, label)
        for i, (chord, line) in enumerate(zip(chords.split(), lines)):
            notes, at = [], 0
            for token in line.split():
                if token.startswith("-"):
                    at += int(token[1:])
                    continue
                pitch, length = token.split(":")
                notes.append((at, midi(pitch), int(length)))
                at += int(length)
            assert at == width, (name, label, i, at)
            yield turn, label, i, len(lines), chord, midi(chord.rstrip("m") + "2"), CHORDS["m" if chord.endswith("m") else ""], notes


def check(name):
    """A note on a strong beat, or a long one, belongs to its chord; the tune never leaps more than an octave."""
    width, before, tones_in, all_ = SCORES[name][1], None, 0, 0
    for turn, label, i, _, chord, root, tones, notes in bars_of(name):
        for at, pitch, length in notes:
            fits = (pitch - root) % 12 in tones
            all_ += length
            tones_in += length * fits
            if (at == 0 or length >= 4) and not fits and (pitch - root) % 12 not in (10,):
                raise AssertionError(f"{name} {label} bar {i + 1}: {pitch} does not belong to {chord}")
            if before is not None and abs(pitch - before) > 12:
                raise AssertionError(f"{name} {label} bar {i + 1}: a leap of {pitch - before}")
            before = pitch
    print("NOTES_OK", name, f"{100 * tones_in / all_:.0f}% of the tune are notes of the chord")


def render(name, folder):
    bpm, width, _, _, loudness, far = SCORES[name]
    rng = np.random.default_rng(7)
    eighth = 30 / bpm
    bars = list(bars_of(name))
    length = round(len(bars) * width * eighth * RATE)
    mix = np.zeros((length, 2))

    def add(at, sound, loud, pan=0.0):
        where = (round(at * RATE) + np.arange(len(sound))) % length  # what rings on at the end is heard at the start
        np.add.at(mix[:, 0], where, sound * loud * np.sqrt(.5 - pan / 2))
        np.add.at(mix[:, 1], where, sound * loud * np.sqrt(.5 + pan / 2))

    hz = lambda pitch: 440 * 2 ** ((pitch - 69) / 12)
    for bar, (turn, label, i, count, chord, root, tones, notes) in enumerate(bars):
        start, last, whole = bar * width * eighth, i == count - 1, width * eighth
        low = root - 12 if root > 45 else root
        voices = [root + 12 + s for s in tones]
        voices = [v - 12 if v > 62 else v for v in voices]  # close to each other, so the chords do not jump
        for at, pitch, beats in notes:
            here, held = start + at * eighth, beats * eighth
            if name == "title":
                add(here, celesta(hz(pitch), held + 1.1), .25, .12)
                if turn > 1:
                    add(here, flute(hz(pitch - (12 if label == "B" else 0)), held * .97, rng, .03, .004), .15, -.15)
            elif name == "garden-night":
                add(here, celesta(hz(pitch), held + 1.8), .24, .1)
                if label == "B":
                    add(here, flute(hz(pitch - 12), held * .98, rng, .04, .004), .13, -.2)
            elif name == "ring-dance":
                add(here, flute(hz(pitch), held * .92, rng, .03, .004), .24, .1)
                add(here, pluck(hz(pitch), .7, .7, rng), .15, -.2)
            elif name == "train":
                add(here, pluck(hz(pitch), .5, .45, rng), .24, -.1)
                add(here, flute(hz(pitch + 12), held * .7, rng, .03, .004), .11, .2)
            elif name == "jewel-race":
                add(here, pluck(hz(pitch), .8, .6, rng), .22, -.25)
                if label != "C":
                    add(here, horn(hz(pitch), held * .90), .19, .1)
                    if label == "B":
                        add(here, flute(hz(pitch), held * .9, rng, .03, .004), .12, .3)
            else:
                add(here, horn(hz(pitch - 12), held * .92), .17, -.2)
                add(here, horn(hz(pitch), held * .92), .22, .12)
                if label == "B":
                    add(here, celesta(hz(pitch), held + .6), .09, .35)
        if name in ("title", "garden-night"):
            night = name == "garden-night"
            add(start, pluck(hz(low), 3.4, .55, rng), .28, -.05)
            ladder = [root + 12, root + 12 + tones[2], root + 24, root + 24 + tones[1], root + 24 + tones[2]]
            steps = (0, 1, 2, 3, 4, 3) if width == 6 else (0, 1, 2, 3, 4, 3, 2, 1)
            for k, step in enumerate(steps):
                if night and k % 2 and label == "I":
                    continue
                add(start + k * eighth + rng.uniform(0, .010), pluck(hz(ladder[step]), 2.6, .7, rng), .105 * (1.15 if k == 0 else .85 if k % 2 else 1), -.45 + .16 * step)
            for j, voice in enumerate(voices):
                add(start - .12, strings(hz(voice), whole + .75, .55), .050 if night else .062, (-.5, .05, .5)[j])
            if not night and label != "I" and not last:
                add(start + 4 * eighth, pluck(hz(low + 7), 1.6, .5, rng), .15, -.05)
            if i == 0 and label != "B":
                add(start, bell(hz(79), 5), .030, .3)
        elif name in ("ring-dance", "train"):
            chug = name == "train"
            for k in (0, 4):
                add(start + k * eighth, pluck(hz(low + (7 if k else 0)), .7, .4, rng), .30)
                add(start + k * eighth, drum(74, .3, rng), .26)
            for k in range(8):
                # The train puffs on every eighth; in the ring there is a clap on the second and the fourth beat.
                if chug or k in (2, 6):
                    add(start + k * eighth, brush(.09 if chug else .13, rng, 4), (.17 if k % 2 == 0 else .09) if chug else .20, -.15)
                if not chug and k % 2:
                    for voice in voices:
                        add(start + k * eighth, pluck(hz(voice + 12), .25, .5, rng), .060, .3)
            if chug and i in (3, 7):
                for pitch in (74, 79):
                    add(start + 6 * eighth, horn(hz(pitch), 1.5 * eighth), .10, .1)
        elif name == "jewel-race":
            for k, step in ((0, 0), (1, 0), (3, 12), (4, 7), (6, 0), (7, 12)) if not last else ((0, 0), (4, 0), (6, 7)):
                add(start + k * eighth, pluck(hz(low + step), .40, .32, rng), .38 if k == 0 else .27)
            for k in (0, 4) if not last else (0, 4, 6, 7):
                add(start + k * eighth, drum(62, .40, rng), .46, 0)
            for k in (2, 6) if label != "C" else (6,):
                add(start + k * eighth, brush(.22, rng), .17, .08)
                add(start + k * eighth, drum(168, .20, rng, .25), .16, .08)
            for k in range(8):
                add(start + k * eighth, brush(.05, rng, 3), .060 if k % 2 else .035, -.35)
            if label != "C":
                for k in (1.5, 3, 5.5, 7) if not last else (1.5, 3):
                    for j, voice in enumerate(voices):
                        add(start + k * eighth, pluck(hz(voice + 12), .30, .5, rng), .060, .4)
                for j, voice in enumerate(voices):
                    add(start - .05, strings(hz(voice), whole + .2, .15), .050, (-.5, .0, .5)[j])
        else:
            for k in (0, 4):
                add(start + k * eighth, pluck(hz(low + (7 if k else 0)), 1.2, .35, rng), .34)
                add(start + k * eighth, drum(70, .5, rng), .36)
            for k in (2, 3, 6) if not last else (2, 4, 5, 6, 7):
                add(start + k * eighth, brush(.16, rng), .115, .15)
            for j, voice in enumerate(voices):
                add(start - .05, strings(hz(voice), whole + .3, .2), .080, (-.5, 0, .5)[j])
                for k in (2, 6):
                    add(start + k * eighth, horn(hz(voice), .8 * eighth), .055, (-.4, 0, .4)[j])
            if i in (0, 4):
                add(start, brush(1.8, rng, 3), .10, -.2)
                add(start, bell(hz(91), 2.5), .035, .4)
    # A hall: short echoes, darker the later they come.
    wet, soft = np.zeros_like(mix), mix.copy()
    for k, (delay, gain) in enumerate(((.029, .26), (.047, .24), (.073, .21), (.107, .18), (.157, .15), (.223, .12), (.317, .09), (.449, .06))):
        soft = (soft + np.roll(soft, 1, 0) + np.roll(soft, 2, 0)) / 3
        wet += np.roll(soft[:, ::-1] if k % 2 else soft, int(delay * RATE), 0) * gain * far
    mix += wet
    mix *= min(loudness / np.sqrt(np.mean(mix ** 2)), .85 / np.abs(mix).max())
    mix = np.tanh(mix * 1.1) / 1.1
    import aud
    path = os.path.join(folder, name + ".ogg")
    aud.Sound.buffer(mix.astype(np.float32), RATE).write(path, RATE, 2, aud.FORMAT_S16, aud.CONTAINER_OGG, aud.CODEC_VORBIS, 160000)
    seam = float(np.abs(mix[0] - mix[-1]).max())
    print("MUSIC", name, round(length / RATE, 2), "s peak", round(float(np.abs(mix).max()), 3), "seam", round(seam, 4), os.path.getsize(path))


if __name__ == "__main__":
    if "--check" in sys.argv:
        for track in SCORES:
            check(track)
    else:
        args = sys.argv[sys.argv.index("--") + 1:]
        for track in args[1:] or SCORES:
            check(track)
            render(track, args[0])
