"""Render the seven original location scores. See docs/world-music.md."""
import argparse
from pathlib import Path
import random
import subprocess
import tempfile

import imageio_ffmpeg
import mido
import numpy as np
import pyloudnorm
import soundfile as sf

RATE = 44100
# Each section has its own eight-bar progression. Chords give bass pitch
# followed by intervals; melody cells give scale offsets from the chord root.
PLAZA = ("plaza", 112, 4, (4, 26, 32, 11, 66), "swing",
    ["Cj Af Dm Gs Em Am Dm Gd", "Fj Fm Em Ad Dm Bf Em Gd",
     "Cj Ed Am Dd Dm Gd Em Ad", "Fj Fs Em Am Dm Gs Fj Gd"],
    [[9,12,16,14,11], [14,11,7,9], [4,9,12,14,16], [16,14,11,7,9]])
COAST = ("coastal-cove", 96, 4, (12, 24, 33, 77, 13), "bossa",
    ["Aj Bm Cs Es Aj Fs Dj Es", "Dj Cs Bm Aj Gs Fs Bm Es",
     "Aj Ej Fs Cs Dj Bm Fs Es", "Bm Cs Dj Gj Fs Bm Es Es"],
    [[12,16,19,16,14], [7,12,14,12], [19,16,14,12,7], [12,9,7,4]])
MEADOW = ("windfall-meadow", 87, 6, (73, 25, 42, 48, 68), "pastoral",
    ["Gj Dj Em Cj Gj Bm Am Ds", "Em Cj Am Bm Cj Gj Am Ds",
     "Gj Em Cj Am Dj Bm Cj Ds", "Cj Gj Em Bm Am Cj Ds Dj"],
    [[7,12,14,16,14], [12,16,19,21], [19,14,12,9,7], [7,9,12,16,14]])
GREENHOUSE = ("forgotten-greenhouse", 72, 3, (0, 10, 43, 89, 8), "waltz",
    ["Em Cj Am Bs Em Gj Fs Bd", "Cj Bm Am Em Fj Cj Fs Bd",
     "Em Fs Gj Cj Am Em Fs Bs", "Am Fj Cj Em Gj Am Bs Bd"],
    [[7,14,10,7], [14,17,15,10], [7,10,14,17], [19,14,10,6,7]])
STADIUM = ("stadium", 124, 4, (62, 5, 33, 28, 56), "funk",
    ["Bj Gj Em Fs Bj Dj Gj Fd", "Ej Fd Dm Gd Cj Am Gj Fd",
     "Bj Fj Gj Em Bj Cs Em Fd", "Gj Es Em Bj Ds Gd Cs Fd"],
    [[12,12,19,16,21], [16,14,12,19], [19,16,21,24,23], [21,19,16,14]])
RACE = ("race", 148, 4, (81, 80, 38, 87, 14), "race",
    ["Dj Aj Bm Gj Dj Em Gj Ad", "Bm Fs Gj Dj Em Bm Cs Ad",
     "Dj Gj Bm Fs Em Gj Bs Ad", "Ej Bm Gj Aj Bm Gj Es Ad"],
    [[12,14,19,16,14,21], [19,23,21,16,14], [12,16,24,23,19], [16,14,12,9,7]])
KARATE = ("karate", 132, 4, (86, 27, 39, 90, 62), "half",
    ["Cm Af Fm Gd Cm Bd Df Gd", "Fm Df Cm Gd Bf Fm Af Gd",
     "Cm Bf Af Fm Cm Fs Df Gd", "Af Gd Cm Bd Df Fm Fs Gd"],
    [[12,15,13,10,7], [10,12,17,15], [15,22,18,15,12], [18,15,13,7,6]])
SCORES = (PLAZA, COAST, MEADOW, GREENHOUSE, STADIUM, RACE, KARATE)
ROOTS = dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)
VOICES = dict(j=(4,7,11,14), m=(3,7,10,14), s=(5,7,10,14), d=(4,7,10,13), f=(3,6,10,13))
RHYTHMS = {
    "swing": ((0,.67,1.5,2.67,3.5), (.67,2,3.67), (0,1,2,3)),
    "bossa": ((0,.75,1.5,2.25,3), (.5,1.5,2.5,3.25), (0,1.5,2,3.5)),
    "pastoral": ((0,1,2.5,3,4.5), (0,1,2,3,4,5), (0,3,4.5)),
    "waltz": ((0,.75,1.5,2.25,2.65), (0,1,2), (0,2)),
    "funk": ((0,.75,1.25,2.5,3.25), (.5,1.75,2.5,3.5), (0,.75,1.5,2,3.25)),
    "race": ((0,.5,1.25,2,2.75,3.5), (0,.75,1.5,2.25,3), (0,.5,1,1.5,2,2.5,3,3.5)),
    "half": ((0,.5,1.5,2.75,3.5), (0,1.5,2.75), (0,.75,1.5,2,3)),
}
FORM = (0, 1, 0, 2, 1, 2, 0, 3)
TICKS = 480


def arrange(score):
    slug, bpm, beats, programs, style, progressions, cells = score
    rng = random.Random(slug)
    events = []
    lead, backing, bass = RHYTHMS[style]

    def note(channel, pitch, beat, length, strength):
        start = max(0, round(beat * TICKS))
        end = start + max(1, round(length * TICKS))
        velocity = max(1, min(127, strength + rng.randrange(-4, 5)))
        events.extend(((start, 1, channel, pitch, velocity), (end, 0, channel, pitch, 0)))

    form = (0, 1, 2, 3) if style == "pastoral" else FORM
    for section_index, section in enumerate(form):
        chords = progressions[section].split()
        assert len(chords) == 8
        for bar, chord in enumerate(chords):
            origin = (section_index * 8 + bar) * beats
            root = ROOTS[chord[0]]
            voicing = VOICES[chord[1]]
            minor = voicing[0] == 3
            phrase = cells[(section + bar // 2) % len(cells)]
            # Retain phrase identity while varying the answer, register and articulation.
            answer = (bar % 4 == 3)
            for index, offset in enumerate(lead):
                if (bar + section_index) % 5 == 2 and index == len(lead)-1:
                    continue
                nxt = lead[index+1] if index+1 < len(lead) else beats
                pitch = phrase[(index + (1 if answer else 0)) % len(phrase)]
                if minor and pitch % 12 == 4:
                    pitch -= 1
                if answer and index == len(lead)-1:
                    pitch = 12 if section == 3 else voicing[0] + 12
                if slug == "plaza" and section_index in (2, 6) and index == 1:
                    pitch += 2
                if slug == "stadium" and section_index in (2, 6) and index == 2:
                    pitch -= 3
                melodic_root = 60 + root - (12 if root >= 7 else 0)
                note(4 if section == 1 and bar < 4 else 0, melodic_root+pitch, origin+offset,
                     (nxt-offset)*(.97 if style in ("pastoral","waltz") else .76), 69 + index%3*5)
            for index, offset in enumerate(backing):
                nxt = backing[index+1] if index+1 < len(backing) else beats
                chord_root = 48 + root
                selected = (voicing[index % 4],) if style in ("pastoral","waltz") else voicing[:3]
                for interval in selected:
                    note(1, chord_root+interval, origin+offset, (nxt-offset)*.8, 47 if len(selected)>1 else 59)
            if style in ("pastoral","waltz","race","half") or section in (1,3):
                for interval in voicing[:3]:
                    note(3, 48+root+interval, origin, beats*.96, 37)
            for index, offset in enumerate(bass):
                nxt = bass[index+1] if index+1 < len(bass) else beats
                interval = (0,7,12,7)[index%4]
                if style=="swing":
                    interval = (0,voicing[0],7,10)[index%4]
                note(2, 36+root+interval, origin+offset, (nxt-offset)*.85, 69 if index==0 else 58)
            if style in ("swing","bossa","funk","race","half"):
                for index in range(beats*2):
                    offset = index/2
                    if style=="swing" and index%2:
                        offset += .16
                    note(9, 42 if style!="bossa" else 70, origin+offset, .09, 37+index%2*10)
                for offset in ((0,2,2.75) if style=="half" else (0,2)):
                    note(9, 36, origin+offset, .12, 75 if style in ("race","half","funk") else 51)
                for offset in ((2,) if style=="half" else (1,3)):
                    note(9, 37 if style in ("swing","bossa") else 38, origin+offset, .13, 55)
            elif bar%2==0:
                note(9, 69, origin+beats-1, .2, 32)
    return events, len(form)*8*beats


def render(score, synth, bank, output):
    slug, bpm, _, programs, *_ = score
    events, beats = arrange(score)
    midi = mido.MidiFile(ticks_per_beat=TICKS)
    track = midi.add_track()
    tempo = mido.bpm2tempo(bpm)
    track.append(mido.MetaMessage("set_tempo", tempo=tempo))
    for channel, program in enumerate(programs):
        track.append(mido.Message("program_change", channel=channel, program=program))
        track.append(mido.Message("control_change", channel=channel, control=10,
                                  value=(64,45,64,79,84)[channel]))
    cursor = 0
    for cycle in range(2):
        for position, on, channel, pitch, velocity in sorted(events):
            tick = cycle*beats*TICKS+position
            track.append(mido.Message("note_on" if on else "note_off", channel=channel,
                                      note=pitch, velocity=velocity, time=tick-cursor))
            cursor = tick
    track.append(mido.MetaMessage("end_of_track", time=2*beats*TICKS-cursor))
    with tempfile.TemporaryDirectory() as directory:
        midi_path = Path(directory)/"score.mid"
        wav_path = Path(directory)/"mix.wav"
        midi.save(midi_path)
        subprocess.run([str(synth), "-ni", "-r", str(RATE), "-g", "0.6", "-F", str(wav_path),
                        str(bank), str(midi_path)], check=True)
        mix, rate = sf.read(wav_path, dtype="float32", always_2d=True)
    length = round(beats*tempo*RATE/1_000_000)
    assert rate==RATE and len(mix)>=2*length
    mix = mix[length:2*length].copy()  # retain the preceding cycle's release and reverb
    # Remove the residual endpoint mismatch without adding a silent gap.
    blend = 128
    mix[-blend:] += (mix[0]-mix[-1])*np.linspace(0,1,blend,dtype=np.float32)[:,None]
    loudness = pyloudnorm.Meter(RATE).integrated_loudness(mix)
    mix *= min(10**((-18-loudness)/20), .87/np.max(np.abs(mix)))
    target = output/f"{slug}.ogg"
    with tempfile.TemporaryDirectory() as directory:
        mastered = Path(directory)/"master.wav"
        sf.write(mastered, mix, RATE, subtype="PCM_24")
        subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(), "-v", "error", "-y", "-i", str(mastered),
                        "-c:a", "libvorbis", "-q:a", "4", str(target)], check=True)
    decoded, rate = sf.read(target, dtype="float32", always_2d=True)
    peak = np.max(np.abs(decoded))
    assert decoded.shape==(length,2) and rate==RATE and peak<1
    print(f"{slug}: {length/RATE:.3f}s {bpm} BPM, peak {peak:.3f}, "
          f"{pyloudnorm.Meter(RATE).integrated_loudness(decoded):.2f} LUFS, "
          f"seam {np.max(np.abs(decoded[0]-decoded[-1])):.5f}", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fluidsynth", type=Path)
    parser.add_argument("soundfont", type=Path)
    parser.add_argument("--output", type=Path, default=Path("Audio/Music"))
    parser.add_argument("--track", action="append", choices=[score[0] for score in SCORES],
                        help="Render only this track; repeat to select multiple tracks.")
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    for score in SCORES:
        if not args.track or score[0] in args.track:
            render(score, args.fluidsynth.resolve(), args.soundfont.resolve(), args.output)
