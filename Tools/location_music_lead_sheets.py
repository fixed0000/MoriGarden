"""Handwritten lead sheets for the two public spaces.

Each phrase contains eight bars. Tokens give an absolute pitch and duration
in eighth notes; a dash is a rest. Chords are written separately per bar.
"""
PLAZA_PHRASES = {
    "A": (
        "Cmaj7 Am7 Dm7 G7 Em7 Am7 Dm7 G7",
        """
        -1 E5:1 G5:2 A5:1 G5:1 E5:2 | C5:2 E5:1 G5:1 A5:2 -2 |
        -1 F5:1 A5:2 G5:1 F5:1 E5:2 | D5:2 F5:1 E5:1 D5:2 -2 |
        -1 E5:1 G5:2 B5:1 A5:1 G5:2 | E5:2 C5:1 E5:1 A5:2 -2 |
        A5:2 G5:1 F5:1 E5:2 D5:2 | B4:2 D5:2 G5:2 -2
        """),
    "B": (
        "Fmaj7 Fmaj7 Em7 Am7 Dm7 Dm7 G7 G7",
        """
        A4:2 C5:2 E5:3 -1 | F5:2 E5:1 C5:1 A4:2 -2 |
        B4:2 E5:2 G5:3 -1 | A5:2 G5:1 E5:1 C5:2 -2 |
        D5:3 F5:1 A5:2 F5:2 | E5:2 F5:2 D5:2 -2 |
        D5:2 F5:2 A5:1 G5:1 F5:2 | D5:2 B4:2 D5:2 -2
        """),
    "A2": (
        "Cmaj7 Am7 Dm7 G7 Em7 Am7 Dm7 G7",
        """
        -1 E5:1 G5:2 A5:1 C6:1 B5:2 | A5:2 G5:1 E5:1 C5:2 -2 |
        -1 F5:1 A5:2 G5:1 A5:1 C6:2 | B5:2 A5:1 G5:1 D5:2 -2 |
        -1 E5:1 G5:2 B5:1 A5:1 G5:2 | E5:2 C5:1 E5:1 A5:2 -2 |
        F5:2 A5:2 C6:1 A5:1 F5:2 | G5:2 F5:1 D5:1 B4:2 -2
        """),
    "C": (
        "Am7 Em7 Fmaj7 Cmaj7 Dm7 Em7 Fmaj7 G7",
        """
        E5:4 -1 C5:1 E5:2 | G5:3 B5:1 G5:2 -2 |
        A5:2 G5:1 F5:1 E5:4 | G5:2 E5:2 D5:1 C5:1 -2 |
        F5:2 E5:1 D5:1 A4:2 -2 | B4:2 D5:1 E5:1 G5:2 -2 |
        A5:2 G5:1 F5:1 E5:2 C5:2 | D5:3 F5:1 B4:2 -2
        """),
    "D": (
        "Fmaj7 Em7 Dm7 G7 Cmaj7 Am7 Dm7 G7",
        """
        A4:2 C5:2 F5:2 -2 | G5:2 E5:2 D5:2 -2 |
        F5:2 A5:2 G5:1 F5:1 E5:2 | D5:2 F5:2 B4:2 -2 |
        -1 E5:1 G5:2 A5:1 G5:1 E5:2 | C5:4 -4 |
        F5:2 E5:2 D5:2 -2 | B4:2 D5:2 -4
        """),
}
STADIUM_PHRASES = {
    "A": (
        "Dmaj7 Bm7 Gmaj7 A7 Dmaj7 Bm7 Em7 A7",
        """
        D5:2 -1 D5:1 F#5:2 A5:2 | B5:2 A5:1 F#5:1 D5:2 -2 |
        G5:2 -1 G5:1 F#5:2 E5:2 | E5:2 C#5:2 A4:2 -2 |
        D5:2 -1 D5:1 F#5:2 A5:2 | B5:2 D6:2 C#6:1 B5:1 A5:2 |
        G5:2 F#5:1 E5:1 B4:2 E5:2 | C#5:2 E5:2 A5:2 -2
        """),
    "B": (
        "Gmaj7 Dmaj7 Em7 Bm7 Gmaj7 Dmaj7 Em7 A7",
        """
        -1 B4:1 D5:2 G5:3 -1 | F#5:2 E5:1 D5:1 A4:2 -2 |
        -1 B4:1 E5:2 G5:3 -1 | F#5:2 D5:1 C#5:1 B4:2 -2 |
        D5:2 E5:1 F#5:1 G5:2 B5:2 | A5:3 F#5:1 E5:2 -2 |
        G5:2 F#5:1 E5:1 D5:2 B4:2 | C#5:2 E5:2 A4:2 -2
        """),
    "A2": (
        "Dmaj7 Bm7 Gmaj7 A7 Dmaj7 Bm7 Em7 A7",
        """
        D5:2 -1 D5:1 F#5:2 A5:2 | B5:2 A5:1 F#5:1 D5:2 -2 |
        G5:2 -1 G5:1 B5:2 A5:2 | E5:2 F#5:1 E5:1 C#5:2 -2 |
        D5:2 -1 D5:1 F#5:2 A5:2 | D6:2 C#6:1 B5:1 F#5:2 -2 |
        G5:2 B5:2 A5:1 G5:1 E5:2 | E5:2 C#5:2 A4:2 -2
        """),
    "C": (
        "Bm7 Gmaj7 Dmaj7 A7 Bm7 Gmaj7 Em7 A7",
        """
        F#5:3 D5:1 B4:2 -2 | B4:2 D5:2 G5:2 -2 |
        F#5:3 E5:1 D5:2 -2 | E5:2 C#5:2 A4:2 -2 |
        B4:2 D5:1 E5:1 F#5:2 B5:2 | A5:2 G5:2 F#5:2 D5:2 |
        E5:2 G5:1 A5:1 B5:2 G5:2 | A5:2 G5:1 E5:1 C#5:2 -2
        """),
    "D": (
        "Gmaj7 Dmaj7 Em7 A7 Dmaj7 Bm7 Em7 A7",
        """
        B4:2 D5:2 G5:2 -2 | A5:2 F#5:2 D5:2 -2 |
        G5:2 F#5:1 E5:1 B4:2 -2 | C#5:2 E5:2 -4 |
        D5:2 -1 D5:1 F#5:2 A5:2 | B5:2 F#5:2 D5:2 -2 |
        E5:2 G5:2 E5:2 -2 | C#5:2 A4:2 -4
        """),
}


def midi_pitch(name):
    chromatic = dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)
    return 12*(int(name[-1])+1)+chromatic[name[0]]+int("#" in name)


def write_public_square(slug, note):
    """Place the lead and rhythm section on the same swing or straight grid."""
    plaza = slug == "plaza"
    phrases = PLAZA_PHRASES if plaza else STADIUM_PHRASES
    form = ("A", "B", "A2", "C", "B", "C", "A2", "D")
    interval_sets = {"maj7": (4,7,11), "m7": (3,7,10), "7": (4,7,10)}

    def grid(eighth):
        return eighth/2 + (1/6 if plaza and eighth % 2 else 0)

    for section, label in enumerate(form):
        chords, sheet = phrases[label]
        bars = sheet.split("|")
        assert len(bars)==len(chords.split())==8
        for bar, (chord, melody) in enumerate(zip(chords.split(),bars)):
            start=(section*8+bar)*4
            root=midi_pitch(chord[0]+"2")
            intervals=interval_sets[chord[1:]]
            beat=0
            for token in melody.split():
                if token.startswith("-"):
                    beat+=int(token[1:])
                    continue
                pitch,duration=token.split(":")
                end=beat+int(duration)
                melody_channel=4 if label in ("B","C") and bar<4 else 0
                note(melody_channel,midi_pitch(pitch),start+grid(beat),
                     (grid(end)-grid(beat))*(.92 if plaza else .86),
                     72 if beat in (0,4) else 65)
                beat=end
            assert beat==8, (slug,label,bar,beat)

            # Bass and kick share the half-bar anchors. Chord stabs answer
            # on the backbeat; bridges leave more space for the alternate lead.
            sparse=label in ("B","C") and bar<4
            bass_line=((0,0),(4,7)) if plaza or sparse else ((0,0),(3,12),(4,7))
            for offset, interval in bass_line:
                note(2,root+interval,start+grid(offset),1.35 if plaza else .55,
                     67 if offset==0 else 59)
            for offset in ((6,) if sparse else (2,6)):
                for interval in intervals:
                    note(1,root+12+interval,start+grid(offset),.36 if plaza else .28,
                         47 if plaza else 51)
            for offset in (0,4):
                note(9,36,start+grid(offset),.12,45 if plaza else 67)
            for offset in (2,6):
                note(9,37 if plaza else 38,start+grid(offset),.10,50 if plaza else 63)
            if not sparse and bar!=7:
                for offset in ((1,3,5,7) if plaza else (1,5)):
                    note(9,42,start+grid(offset),.08,35 if plaza else 44)
    return len(form)*32
