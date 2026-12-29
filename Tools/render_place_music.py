"""Original scores for the places added later, played by small synthesised instruments (no sound font needed).

blender -b --factory-startup -P Tools/render_place_music.py -- Audio/Music [track ...]
"""
import os
import sys

import aud
import numpy as np

RATE = 44100
NOTE = {n: i for i, n in enumerate("C C# D D# E F F# G G# A A# B".split())}
QUALITY = {"": (0, 4, 7, 14), "m": (0, 3, 7, 14), "maj": (0, 4, 7, 11), "m7": (0, 3, 7, 10), "sus": (0, 5, 7, 12), "7": (0, 4, 7, 10)}
# name: beats per minute, beats per bar, chords of the four parts, melody shapes, lead and seed
SCORES = {
    "marble-isle": (84, 3, ["D Bm7 Gmaj Asus D F#m7 Gmaj A7", "Bm7 F#m7 Gmaj D Em7 A7 D D", "Gmaj A7 F#m7 Bm7 Em7 Gmaj Asus A7", "D Gmaj Bm7 A7 Gmaj Em7 Asus D"],
                    [(12, 14, 19), (16, 14, 12), (7, 12, 14), (19, 16, 14)], "glass", 5),
    "whisper-birches": (72, 4, ["Am Fmaj C G Am Em Fmaj Esus", "Dm Am Fmaj C Dm Em Fmaj G", "C G Am Fmaj Dm Am Em Em", "Am Dm Fmaj Em Am Fmaj Esus Am"],
                        [(12, 15, 14, 10), (7, 10, 12), (15, 12, 10, 7), (19, 17, 15)], "flute", 11),
    "first-snow-pass": (66, 4, ["E B C#m Amaj E G#m Amaj Bsus", "C#m G#m Amaj E F#m7 C#m Amaj B", "Amaj E F#m7 C#m Amaj G#m F#m7 Bsus", "E Amaj C#m B Amaj F#m7 Bsus E"],
                        [(12, 19, 16), (14, 12, 7), (16, 19, 24), (12, 14, 16, 11)], "bell", 23),
}


def chord(name):
    root = name[:2] if len(name) > 1 and name[1] == "#" else name[:1]
    return NOTE[root], QUALITY[name[len(root):]]


def tone(freq, seconds, kind, rng):
    t = np.arange(int(seconds * RATE)) / RATE
    if kind == "harp":
        out = sum(np.sin(2 * np.pi * freq * k * (1 + .00012 * k * k) * t) * np.exp(-t * (1.5 + .9 * k)) / k ** 1.45 for k in range(1, 8))
        return out * np.minimum(1, t / .004)
    if kind == "glass":
        out = np.sin(2 * np.pi * freq * t) * np.exp(-t * 1.5) + .32 * np.sin(2 * np.pi * freq * 2.76 * t) * np.exp(-t * 4) + .20 * np.sin(2 * np.pi * freq * 2 * t) * np.exp(-t * 2.4)
        return out * np.minimum(1, t / .003)
    if kind == "bell":
        out = sum(a * np.sin(2 * np.pi * freq * r * t) * np.exp(-t * d) for r, a, d in ((1, 1, 1.0), (2.0, .5, 1.7), (3.01, .22, 3.0), (4.2, .13, 4.5)))
        return out * np.minimum(1, t / .003)
    if kind == "flute":
        shake = 1 + .0045 * np.sin(2 * np.pi * 4.8 * t) * np.minimum(1, t / .5)
        phase = 2 * np.pi * freq * np.cumsum(shake) / RATE
        breath = np.convolve(rng.standard_normal(len(t)), np.ones(12) / 12, "same") * .035
        return (np.sin(phase) + .22 * np.sin(2 * phase) + .08 * np.sin(3 * phase) + breath) * np.minimum(1, t / .07) * np.minimum(1, (seconds - t) / .16) * .62
    detune = sum(np.sin(2 * np.pi * freq * d * t + p) for d, p in ((.997, 0), (1, 1.3), (1.0035, 2.6)))
    return (detune + .25 * np.sin(4 * np.pi * freq * t)) / 3 * np.minimum(1, t / .9) * np.minimum(1, (seconds - t) / .9)


def render(name, folder):
    bpm, beats, parts, shapes, lead, seed = SCORES[name]
    rng = np.random.default_rng(seed)
    beat = 60 / bpm
    order = (0, 1, 0, 2, 3) if beats == 4 else (0, 1, 0, 2, 1, 3)
    bars = sum(len(parts[p].split()) for p in order)
    length = int(bars * beats * beat * RATE)
    mix = np.zeros((length, 2))

    def add(at, pitch, seconds, kind, loud, pan):
        note = tone(440 * 2 ** ((pitch - 69) / 12), seconds, kind, rng) * loud
        where = (int(at * RATE) + np.arange(len(note))) % length  # what rings on is heard at the start again
        mix[where, 0] += note * np.sqrt(.5 - pan / 2)
        mix[where, 1] += note * np.sqrt(.5 + pan / 2)

    bar = 0
    for turn, part in enumerate(order):
        for i, name_ in enumerate(parts[part].split()):
            root, notes = chord(name_)
            low = 38 + (root - 2) % 12
            start = bar * beats * beat
            add(start, low, beats * beat * .98, "harp", .30, -.1)
            for k, n in enumerate(notes[:3]):
                add(start - .25, low + 12 + n, beats * beat + .9, "pad", .070, (-.5, .1, .5)[k])
            run = [0, 2, 1, 3, 2, 1, 3, 2] if beats == 4 else [0, 1, 2, 3, 2, 1]
            for k, step in enumerate(run):
                if turn == 0 and i < 2 and k % 2:
                    continue
                add(start + k * beat * .5 + rng.uniform(0, .012), low + 24 + notes[step], 2.2, "harp", .13 * (1.15 if k == 0 else .85), .35 * np.sin(k + i))
            if turn > 0 or i >= 4:
                shape = shapes[(i + turn + part) % len(shapes)]
                if (i % 4 != 3) or part == 2:
                    slots = np.linspace(0, beats - 1, len(shape)) if i % 2 else np.array([0, 1.5, 2, 3][:len(shape)]) * beats / 4
                    scale = sorted({(root + n) % 12 for n in notes})
                    for k, (slot, n) in enumerate(zip(slots, shape)):
                        want = low + 24 + n
                        pitch = min((abs(p - want), p) for p in range(want - 4, want + 5) if p % 12 in scale)[1]
                        add(start + slot * beat, pitch, beat * (2.4 if k == len(shape) - 1 else 1.25), lead, .20, .15)
            bar += 1
    # A hall: short echoes, darker the later they come.
    wet = np.zeros_like(mix)
    soft = mix.copy()
    for k, (delay, gain) in enumerate(((.031, .30), (.047, .27), (.071, .24), (.103, .20), (.149, .17), (.211, .13), (.307, .10), (.433, .07), (.611, .05))):
        soft = (soft + np.roll(soft, 1, 0) + np.roll(soft, 2, 0)) / 3
        wet += np.roll(soft[:, ::-1] if k % 2 else soft, int(delay * RATE), 0) * gain
    mix = mix + wet
    rms = np.sqrt(np.mean(mix ** 2))
    mix *= min(.115 / rms, .85 / np.abs(mix).max())
    path = os.path.join(folder, name + ".ogg")
    aud.Sound.buffer(mix.astype(np.float32), RATE).write(path, RATE, 2, aud.FORMAT_S16, aud.CONTAINER_OGG, aud.CODEC_VORBIS, 160000)
    print("MUSIC", name, round(length / RATE, 2), "s peak", round(float(np.abs(mix).max()), 3), os.path.getsize(path))


args = sys.argv[sys.argv.index("--") + 1:]
for track in args[1:] or SCORES:
    render(track, args[0])
