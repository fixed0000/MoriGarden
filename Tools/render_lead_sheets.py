"""Two original scores written out note by note (nothing is chosen by chance) and played by small synthesised instruments:
the Hidden Shrine and the karate match. No sound font and no recording is used.

blender -b --factory-startup -P Tools/render_lead_sheets.py -- Audio/Music [track ...]

A phrase has one chord per bar; a token is a pitch and its length in eighth notes, a dash is a rest.
"""
import os
import sys

import numpy as np

RATE = 44100
STEP = dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)

# Karate: D minor, one motif (D D F G A), a question of four bars and its answer. Every section says the motif or answers it.
KARATE = {
    "A": ("Dm Dm Bb C Dm F C Dm",
          """D5:2 D5:1 F5:1 G5:2 A5:2 | A5:3 G5:1 F5:2 -2 | D5:2 D5:1 F5:1 G5:2 F5:2 | E5:3 D5:1 C5:2 -2 |
             D5:2 D5:1 F5:1 G5:2 A5:2 | C6:3 A5:1 A5:2 -2 | G5:2 F5:1 E5:1 C5:2 E5:2 | D5:5 -3"""),
    "B": ("Bb C Am Dm Bb C Gm A",
          """D5:2 F5:2 Bb5:3 A5:1 | G5:3 E5:1 C5:2 -2 | C5:2 E5:2 A5:3 G5:1 | F5:3 E5:1 D5:2 -2 |
             D5:2 F5:2 Bb5:3 A5:1 | G5:2 E5:2 C6:2 -2 | Bb5:2 A5:1 G5:1 D5:2 G5:2 | A5:3 G5:1 E5:2 -2"""),
    "C": ("Dm Dm Dm F Dm Dm Bb A",
          """D4:2 D4:1 F4:1 G4:2 A4:2 | A4:3 G4:1 F4:2 -2 | D4:2 D4:1 F4:1 G4:2 A4:2 | C5:3 A4:1 A4:2 -2 |
             D5:2 D5:1 C5:1 A4:2 G4:2 | A4:3 G4:1 F4:2 -2 | D4:2 F4:2 Bb4:3 A4:1 | A4:6 -2"""),
}
# The shrine: the "in" scale on D (D Eb G A Bb), a slow flute over a koto; the bamboo answers in the rests.
SHRINE = {
    "I": ("D D", "-8 | -8"),
    "A": ("D G Eb D", "A4:4 Bb4:1 A4:3 | G4:2 A4:5 -1 | G4:3 Eb4:1 D4:3 -1 | D4:6 -2"),
    "A2": ("D G G D", "A4:4 Bb4:1 A4:3 | G4:2 A4:2 D5:3 -1 | Eb5:3 D5:1 Bb4:2 A4:2 | D5:6 -2"),
    "B": ("G Eb G A", "D5:3 Eb5:1 D5:4 | Bb4:2 A4:2 G4:3 -1 | A4:2 Bb4:2 D5:3 -1 | Bb4:2 A4:5 -1"),
}
SCORES = {"karate": (126, KARATE, "AABACBA"), "hidden-shrine": (54, SHRINE, ("I", "A", "A2", "B", "A2", "I"))}


def midi(name):
    return 12 * (int(name[-1]) + 1) + STEP[name[0]] + ("#" in name) - ("b" in name)


def pluck(freq, seconds, bright, rng):
    """A plucked string (Karplus and Strong): koto, shamisen and bass differ in brightness and length."""
    n = max(2, int(RATE / freq))
    burst = rng.uniform(-1, 1, n)
    for _ in range(int(5 * (1 - bright)) + 1):
        burst = (burst + np.roll(burst, 1)) / 2
    burst -= burst.mean()
    burst /= np.abs(burst).max()
    out = np.empty(int(seconds * RATE))
    keep = .5 ** (n / RATE / (.30 + .9 * bright))
    for start in range(0, len(out), n):
        part = out[start:start + n]
        part[:] = burst[:len(part)]
        burst = (burst + np.roll(burst, 1)) / 2 * keep
    t = np.arange(len(out)) / RATE
    exact = RATE / (n + .5)
    if abs(exact - freq) > .01:  # the string is tuned: whole samples alone would be out of tune
        out = np.interp(np.arange(len(out)) * freq / exact, np.arange(len(out)), out, right=0)
    return out * np.minimum(1, t / .0015) * np.minimum(1, (seconds - t) / .05)


def flute(freq, seconds, rng, breath=.05, shake=.006):
    t = np.arange(int(seconds * RATE)) / RATE
    bend = 1 - .035 * np.exp(-t / .045) + shake * np.sin(2 * np.pi * 5.1 * t) * np.clip((t - .25) / .5, 0, 1)
    phase = 2 * np.pi * freq * np.cumsum(bend) / RATE
    air = np.convolve(rng.standard_normal(len(t)), np.ones(9) / 9, "same") * breath * (1 + 2 * np.exp(-t / .06))
    tone = np.sin(phase) + .30 * np.sin(2 * phase + .4) + .12 * np.sin(3 * phase) + .04 * np.sin(4 * phase)
    return (tone * (.92 + .08 * np.sin(2 * np.pi * 5.1 * t)) + air) * np.minimum(1, t / .05) * np.minimum(1, (seconds - t) / .11) * .6


def drum(freq, seconds, rng, skin=.12):
    t = np.arange(int(seconds * RATE)) / RATE
    phase = 2 * np.pi * (freq * t + freq * .055 * (1 - np.exp(-t / .03)))
    hit = np.convolve(rng.standard_normal(len(t)), np.ones(6) / 6, "same") * np.exp(-t / .012)
    return (np.sin(phase) * np.exp(-t / (seconds * .24)) + .35 * np.sin(1.59 * phase) * np.exp(-t / (seconds * .10)) + skin * 4 * hit) * np.minimum(1, (seconds - t) / .03)


def wood(freq, seconds):
    t = np.arange(int(seconds * RATE)) / RATE
    return (np.sin(2 * np.pi * freq * t) + .5 * np.sin(2 * np.pi * freq * 2.71 * t)) * np.exp(-t / .022)


def bell(freq, seconds):
    t = np.arange(int(seconds * RATE)) / RATE
    return sum(a * np.sin(2 * np.pi * freq * r * t) * np.exp(-t * d) for r, a, d in ((.5, .5, .5), (1, 1, .8), (1.19, .4, 1.1), (2.0, .4, 1.6), (2.74, .2, 2.4))) * np.minimum(1, t / .004)


CHORDS = {"": (0, 4, 7), "m": (0, 3, 7)}


def render(name, folder):
    bpm, phrases, form = SCORES[name]
    rng = np.random.default_rng(3)
    eighth = 30 / bpm
    bars = sum(len(phrases[p][0].split()) for p in form)
    length = round(bars * 8 * eighth * RATE)
    mix = np.zeros((length, 2))

    def add(at, sound, loud, pan=0.0):
        where = (round(at * RATE) + np.arange(len(sound))) % length  # what rings on at the end is heard at the start
        mix[where, 0] += sound * loud * np.sqrt(.5 - pan / 2)
        mix[where, 1] += sound * loud * np.sqrt(.5 + pan / 2)

    hz = lambda pitch: 440 * 2 ** ((pitch - 69) / 12)
    bar = 0
    for turn, label in enumerate(form):
        chords, sheet = phrases[label]
        lines = sheet.split("|")
        assert len(lines) == len(chords.split()), label
        for i, (chord, line) in enumerate(zip(chords.split(), lines)):
            start = bar * 8 * eighth
            last = i == len(lines) - 1
            root = midi(chord.rstrip("m") + "2")
            tones = CHORDS["m" if chord.endswith("m") else ""]
            at = 0
            for token in line.split():
                if token.startswith("-"):
                    at += int(token[1:])
                    continue
                pitch, beats = token.split(":")
                pitch, beats = midi(pitch), int(beats)
                if name == "karate":
                    strong = 1 if at in (0, 4) else .86
                    if label != "C":
                        add(start + at * eighth, flute(hz(pitch), beats * eighth * .94, rng, .035, .004), .30 * strong, .08)
                    add(start + at * eighth, pluck(hz(pitch - (12 if label != "C" else 0)), .9, .55, rng), (.17 if label != "C" else .34) * strong, -.22)
                else:
                    add(start + at * eighth, flute(hz(pitch), beats * eighth * .99, rng, .07, .007), .30, .12)
                at += beats
            assert at == 8, (name, label, i, at)
            if name == "karate":
                # Bass, drum and strings stand on the same beats in every bar, so the tune always knows where it is.
                for k, step in ((0, 0), (3, 0), (4, 7), (6, 0)) if not last else ((0, 0), (4, 0)):
                    add(start + k * eighth, pluck(hz(root + step - (12 if root + step > 47 else 0)), .55, .28, rng), .42 if k == 0 else .33)
                for k, loud in ((0, .50), (3, .26), (4, .40)) if not last else ((0, .50), (4, .40), (5, .24), (6, .32), (7, .38)):
                    add(start + k * eighth, drum(74 if k in (0, 4) else 92, .55, rng), loud, -.05)
                for k in (2, 6):
                    add(start + k * eighth, wood(1450, .09), .11, .3)
                if label != "C":
                    for k in (1, 3, 5, 7):
                        for j, step in enumerate(tones):
                            add(start + (k + .02 * j) * eighth, pluck(hz(root + 24 + step), .45, .42, rng), .055, .35)
                    for j, step in enumerate(tones):
                        add(start + .03 * j, pluck(hz(root + 12 + step), 1.6, .6, rng), .10, -.35)
            else:
                add(start, pluck(hz(root), 4.5, .75, rng), .34, -.1)
                scale = [root + 12, root + 19, root + 24] + ([root + 25] if chord in ("D", "A") else [root + 28 - (chord == "G") * 2])
                run = (2, 3, 4, 6) if i % 2 else (1, 2, 3, 5)
                for k, pitch in zip(run, scale):
                    in_scale = min(range(pitch - 2, pitch + 3), key=lambda p: (p % 12 not in (2, 3, 7, 9, 10), abs(p - pitch)))
                    add(start + k * eighth + rng.uniform(0, .015), pluck(hz(in_scale), 3.2, .8, rng), .20, -.3 + .1 * k)
                if last:  # the hand runs over the strings, as a wave runs out
                    for k, pitch in enumerate((86, 82, 81, 79, 75, 74, 70, 69)):
                        add(start + 5.2 * eighth + .085 * k, pluck(hz(pitch), 2.4, .85, rng), .085, .3 - .07 * k)
                if i == 0:
                    add(start, bell(196, 7), .075 if turn else .11, .2)
                if i % 2:
                    for k, pitch in ((6.5, 740), (7.0, 620)):
                        add(start + k * eighth, wood(pitch, .12), .055, .45)
            bar += 1
    # A hall: short echoes, darker the later they come; the shrine stands in the open and rings longer.
    wet, soft = np.zeros_like(mix), mix.copy()
    far = .55 if name == "karate" else 1.15
    for k, (delay, gain) in enumerate(((.029, .26), (.047, .24), (.073, .21), (.107, .18), (.157, .15), (.223, .12), (.317, .09), (.449, .06))):
        soft = (soft + np.roll(soft, 1, 0) + np.roll(soft, 2, 0)) / 3
        wet += np.roll(soft[:, ::-1] if k % 2 else soft, int(delay * RATE), 0) * gain * far
    mix += wet
    mix *= min((.125 if name == "karate" else .085) / np.sqrt(np.mean(mix ** 2)), .85 / np.abs(mix).max())
    mix = np.tanh(mix * 1.1) / 1.1
    import aud
    path = os.path.join(folder, name + ".ogg")
    aud.Sound.buffer(mix.astype(np.float32), RATE).write(path, RATE, 2, aud.FORMAT_S16, aud.CONTAINER_OGG, aud.CODEC_VORBIS, 160000)
    print("MUSIC", name, round(length / RATE, 2), "s peak", round(float(np.abs(mix).max()), 3), os.path.getsize(path))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    for track in args[1:] or SCORES:
        render(track, args[0])
