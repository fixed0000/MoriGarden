"""Models of the things Pets find on the beach of Coastal Cove.

blender -b --factory-startup -P Tools/beach_finds.py -- Assets/beach-finds.glb [preview folder]

The same clay as Tools/meadow_finds.py: its helpers and its export are used as they are, only the list of things is another.
"""
import os

_source = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "meadow_finds.py"), encoding="utf-8").read()
exec(_source[:_source.index("@find\n")])


def sand(at=(0, 0), size=(.4, .3, .045), seed=1):
    return dict(centre=(at[0], at[1], 0), size=size, colour=flat("d9c79a", shade=.14), rough=.2, seg=24, freq=1.6, seed=seed, flat=-.02)


def star(part, at, arm, colour, turn=0.0, tilt=None):
    """A plump starfish lying on its back side."""
    rows, n, seg = [], 7, 40
    for i in range(n):
        t = i / (n - 1)
        row = []
        for j in range(seg):
            a = j * TAU / seg + turn
            reach = arm * (.40 + .60 * (.5 + .5 * math.cos(5 * (j * TAU / seg))) ** 1.5)
            r = reach * (1 - t) ** .75
            row.append((math.cos(a) * r, math.sin(a) * r, arm * .24 * t ** .6))
        rows.append(row)
    m = Matrix.Translation(at) @ (tilt or Matrix())
    part.grid(rows, colour, matrix=m, caps=(False, True))
    for k in range(5):
        a = k * TAU / 5 + turn
        for d in (.25, .45, .65):
            part.blob(m @ Vector((math.cos(a) * arm * d, math.sin(a) * arm * d, arm * (.215 - .16 * d))), (arm * .045,) * 3, flat("fff1d8"), 0, 8)


@find
def tide_pool(still, sway):
    R = random.Random(5)
    for i in range(13):
        a = i * TAU / 13 + R.uniform(-.1, .1)
        r = R.uniform(.44, .50)
        s = R.uniform(.09, .135)
        still.blob((math.cos(a) * r * 1.12, math.sin(a) * r * .88, .03), (s * 1.15, s, s * R.uniform(.75, 1.1)), mossy("77797a", "5d7f58", .55, .9, 6), .3, 14, 1.7, i, flat=-.03, turn=a)
    # The bottom and the water over it.
    still.lathe([(.47, .030), (.30, .012), (.001, .006)], ramp("9d8d68", "c9b88a", shade=.2), 36)
    still.lathe([(.46, .052), (.30, .054), (.001, .054)], lambda p, u, v: mix(linear("3f97a6", .12), linear("a6e4e0", .22), .5 + .5 * noise.noise(Vector(p) * 9 + Vector((3, 1, 0)))), 36)
    star(still, (.17, -.10, .056), .115, ramp("e8703f", "f7a765"), .3)
    # Anemones wave in the water.
    for x, y, c, top, s in ((-.17, .08, "b5487d", "f3b3cf", 1), (-.03, .21, "7d57b2", "d2bdf3", .8)):
        still.lathe([(.045 * s, .05), (.040 * s, .075), (.034 * s, .085), (.002, .083)], flat(c), 14, matrix=Matrix.Translation((x, y, 0)))
        for k in range(16):
            a, r = k * 2.4, (.010 + .0018 * k) * s
            foot = Vector((x + math.cos(a) * r, y + math.sin(a) * r, .082))
            tip = foot + Vector((math.cos(a) * (.018 + .0035 * k) * s, math.sin(a) * (.018 + .0035 * k) * s, .055 * s))
            sway.tube(bezier(foot, foot + Vector((0, 0, .04 * s)), tip, 5), lambda t: (.0055 - .002 * t) * s, ramp(c, top, glow_b=.15), 6, sway=lambda p: max(0, (p.z - .08) * 9))
    for x, y, s in ((-.24, -.14, .030), (.05, -.27, .024), (.30, .12, .026)):
        still.lathe([(s, .052), (s * .85, .052 + s * .5), (s * .3, .052 + s * .95), (.001, .052 + s)], lambda p, u, v: mix(linear("e9dcc3"), linear("8a7566"), .5 + .5 * math.cos(v * TAU * 7)), 21, matrix=Matrix.Translation((x, y, 0)))


@find
def sand_castle(still, sway):
    grain = flat("dcc490", shade=.13, scale=26)
    wet = flat("b99f6d", shade=.15, scale=20)
    still.blob((0, 0, 0), (.50, .44, .07), grain, .16, 28, 1.6, 4, flat=-.02)
    # Walls between four towers.
    towers = ((-.24, -.19, .20, .085), (.24, -.19, .19, .085), (.24, .19, .21, .085), (-.24, .19, .16, .085))
    for i in range(4):
        (x0, y0, *_), (x1, y1, *_) = towers[i], towers[(i + 1) % 4]
        a, b = Vector((x0, y0, 0)), Vector((x1, y1, 0))
        side = (b - a).normalized().cross(Vector((0, 0, 1))) * .034
        n = 9
        rows = [[a.lerp(b, k / (n - 1)) + s * side * w + Vector((0, 0, z)) for s, w, z in ((-1, 1.35, .03), (-1, 1, .15 + (.022 if k % 2 else 0)), (1, 1, .15 + (.022 if k % 2 else 0)), (1, 1.35, .03))] for k in range(n)]
        still.grid(rows, grain, closed=False, smooth=False)
    def tower(x, y, h, r):
        m = Matrix.Translation((x, y, .03))
        still.lathe([(r * 1.15, 0), (r * 1.03, h * .5), (r * .95, h), (r * 1.16, h + .008), (r * 1.14, h + .040), (r * .86, h + .042), (r * .84, h + .015), (.001, h + .014)], grain, 24, matrix=m)
        for k in range(7):
            a = k * TAU / 7
            still.blob((x + math.cos(a) * r * 1.0, y + math.sin(a) * r * 1.0, .03 + h + .050), (.019, .019, .019), grain, .15, 8, seed=k)
    for t in towers:
        tower(*t)
    tower(0, .02, .33, .115)
    # A pointed roof of dripped sand, half slipped away, a gate, shells, a feather for a flag.
    for k in range(6):
        still.blob((.012 * math.sin(k * 2), .02 + .012 * math.cos(k * 2), .39 + k * .026), (.080 - k * .012, .078 - k * .012, .026), wet, .22, 14, seed=k + 3)
    still.leaf((0, -.236, .02), (0, -.232, .135), .046, 0, flat("6b5636"), normal=Vector((0, 1, 0)), shape=lambda t: 1 if t < .55 else math.sqrt(max(0, 1 - ((t - .55) / .45) ** 2)))
    for i, (x, y, z, c) in enumerate(((-.12, -.235, .10, "f3c8bd"), (.12, -.235, .10, "f3c8bd"), (.02, -.10, .24, "fff0d9"), (-.24, -.285, .13, "c9b2d8"), (.24, -.285, .13, "f0c48b"))):
        still.blob((x, y, z), (.021, .010, .019), ramp(c, "fffaf0"), .05, 12, seed=i)
    sway.tube([(0, .02, .52), (.004, .02, .68)], .0042, flat("8b6b45"), 6, sway=weight(.7))
    rows = [[(.004 + .125 * i / 8, .02 + .010 * math.sin(i * .9), .665 - k * .062 * (1 - .75 * i / 8) - .012 * i / 8) for k in (0, .5, 1)] for i in range(9)]
    sway.grid(rows, ramp("d94f43", "f58a5b"), closed=False, sway=lambda p: p.x * 6)
    # A spade somebody forgot.
    still.tube([(.40, -.30, .02), (.46, -.33, .27)], .011, flat("4a9ec9"), 8)
    still.tube([(.425, -.355, .275), (.497, -.300, .275)], .012, flat("4a9ec9"), 8)


@find
def singing_shell(still, sway):
    still.blob(**sand((0, 0), (.42, .32, .05), 2))
    # A long spiral shell lying on its side, its wide mouth to the front.
    turns, n, seg, rows = 5.2, 150, 18, []
    for i in range(n):
        t = i / (n - 1)
        a = t * turns * TAU
        R_ = .008 + .150 * t ** 1.55
        c = Vector((-.40 + .60 * t ** .82, math.cos(a) * R_ * .72, math.sin(a) * R_ * .72))
        out = Vector((0, math.cos(a), math.sin(a)))
        tube = R_ * .74 + .003
        knob = 1 + .16 * max(0, math.cos(t * turns * 9 * TAU)) * t
        rows.append([c + (out * math.cos(j * TAU / seg) * (knob if abs(j - 0) < 3 or j > seg - 3 else 1) + Vector((1, 0, 0)) * math.sin(j * TAU / seg) * .92) * tube for j in range(seg)])
    low = min(p.z for r in rows for p in r)
    rows = [[p - Vector((0, 0, low + .012)) for p in r] for r in rows]
    cream, peach, brown = linear("f8e8cd"), linear("eda777"), linear("a4603f")
    def shell(p, u, v):
        c = mix(cream, peach, .5 + .5 * math.sin(v * TAU * 2 + u * 9))
        return mix(c, brown, .75 * (math.sin(u * 90 + math.sin(v * TAU) * 2) > .72))[:3] + [1]
    still.grid(rows, shell, caps=(True, False))
    lip = rows[-1]
    c = sum(lip, Vector()) / len(lip)
    pink = ramp("f6b7ac", "a24a55", glow_a=.06)
    way = Vector((.55, -.8, .15)).normalized()
    still.grid([lip, [c + (p - c) * 1.22 + way * .035 for p in lip], [c + (p - c) * 1.12 + way * .050 for p in lip], [c + (p - c) * .80 + way * .012 for p in lip], [c + (p - c) * .20 - way * .07 for p in lip]], pink, caps=(False, True))
    star(still, (-.18, -.22, .035), .070, ramp("d9566a", "f39aa0"), .9)
    for i, (x, y) in enumerate(((.30, .16), (-.33, .14), (.12, -.25))):
        still.blob((x, y, .035), (.036, .028, .018), flat(("cdd6d2", "e7d3bd", "b8c4c0")[i]), .15, 12, seed=i)


@find
def crab_house(still, sway):
    still.blob((0, .06, 0), (.40, .36, .15), flat("dac593", shade=.16, scale=16), .22, 26, 1.7, 7, flat=-.02)
    # The hole in the side of the heap and the little balls of sand that were carried out of it.
    m = around((0, 0, 1), Vector((0, -1, .55)).normalized(), (0, -.19, .070))
    still.lathe([(.088, -.012), (.094, .010), (.078, .018), (.066, .004), (.052, -.045), (.001, -.07)], ramp("e4d2a4", "3f3020"), 22, matrix=m)
    R = random.Random(3)
    for i in range(26):
        a = -math.pi / 2 + R.uniform(-1.15, 1.15)
        r = R.uniform(.29, .50)
        s = R.uniform(.010, .021)
        still.blob((math.cos(a) * r, .06 + math.sin(a) * r, .008 + s * .5), (s, s, s * .9), flat("cdb682"), .15, 8, seed=i)
    # The one who lives here, looking out.
    red, belly = ramp("d8503c", "f08a5e", by="z", low=.09, high=.19), flat("f6cfa6")
    sway.blob((0, -.275, .108), (.074, .052, .044), red, .05, 20, seed=2)
    sway.blob((0, -.305, .094), (.052, .030, .024), belly, .04, 14)
    for s in (-1, 1):
        sway.tube([(s * .024, -.290, .140), (s * .031, -.300, .180)], .0055, flat("d8503c"), 7)
        sway.blob((s * .031, -.303, .190), (.0155, .0155, .0165), flat("fffaf2", shade=0), 0, 12)
        sway.blob((s * .030, -.3165, .190), (.0075, .0050, .0090), flat("20201f", shade=0), 0, 10)
        sway.tube(bezier((s * .062, -.290, .100), (s * .125, -.315, .095), (s * .112, -.352, .118), 7), lambda t: .012 - .002 * t, red, 8)
        for k, bend in ((-1, .030), (1, -.004)):
            sway.blob((s * (.110 + bend * .4), -.374, .124 + k * .013), (.017, .032, .012), red, .04, 12, seed=k + 4, turn=s * k * .3)
        for k in range(3):
            y = -.262 + k * .022
            sway.tube(bezier((s * .060, y, .096), (s * .112, y + .004, .122), (s * .128, y + .010, .058), 6), lambda t: .0075 - .0035 * t, red, 6)


@find
def old_anchor(still, sway):
    still.blob(**sand((0, 0), (.52, .40, .085), 6))
    rust = lambda p, u, v: mix(linear("5d5a57"), linear("a9592f"), max(0, min(1, .5 + 1.1 * noise.noise(Vector(p) * 9))))[:3] + [1]
    lean = Matrix.Translation((-.03, 0, .02)) @ Matrix.Rotation(.34, 4, "Y") @ Matrix.Rotation(-.14, 4, "X")
    at = lambda *p: lean @ Vector(p)
    still.tube([at(0, 0, z) for z in (.0, .2, .4, .60, .70)], lambda t: .034 - .008 * t, rust, 12, rough=.10)
    still.tube([at(0, math.cos(a) * .060, .755 + math.sin(a) * .060) for a in [i * TAU / 22 for i in range(23)]], .0135, rust, 8)
    still.tube([at(0, y, .585) for y in (-.21, -.1, 0, .1, .21)], .020, flat("7a5c3c", shade=.3, scale=16), 10)
    for s in (-1, 1):
        still.blob(at(0, s * .215, .585), (.028,) * 3, rust, .08, 10)
        still.tube([at(0, s * math.sin(b) * .30, .245 - math.cos(b) * .235) for b in [i * 1.32 / 9 for i in range(10)]], lambda t: .034 - .014 * t, rust, 10, rough=.10)
        b = 1.34
        tip = at(0, s * math.sin(b) * .31, .262 - math.cos(b) * .235)
        still.leaf(at(0, s * .235, .125), tip + Vector((0, s * .015, .075)), .062, .10, rust, cup=.15, normal=Vector((0, -s, .4)), shape=lambda t: (1 - t) ** .7 + .02)
    # An old rope, a few mussels and weed.
    pts = [at(.0, .055 * math.cos(i * .9), .70 - i * .012) + Vector((.045 * math.sin(i * .9), 0, 0)) for i in range(16)]
    pts += bezier(pts[-1], (.26, -.10, .30), (.30, -.20, .055), 8)[1:] + bezier((.30, -.20, .055), (.36, -.36, .05), (.12, -.38, .035), 8)[1:]
    still.tube(pts, .0125, lambda p, u, v: mix(linear("c9ab74"), linear("7f6236"), .5 + .5 * math.sin(u * 420 + v * TAU))[:3] + [1], 7)
    for i, (y, z) in enumerate(((.10, .055), (.145, .075), (.075, .085), (-.12, .07))):
        still.blob(at(.034, y, z + .02), (.014, .020, .030), ramp("2f3a58", "6f7fa5"), .05, 12, seed=i, turn=i)
    for i in range(7):
        a, L = i * 1.1 - .4, .13 + .02 * (i % 3)
        foot = Vector((-.26 + .02 * i, .10 - .03 * i, .055))
        sway.leaf(foot, foot + Vector((math.cos(a) * L * .4, math.sin(a) * L * .4, L)), .017, .25, ramp("3f6d45", "86b45d"), sway=lambda p: max(0, p.z - .05) * 6)


@find
def coconut_sprout(still, sway):
    still.blob(**sand((0, 0), (.38, .32, .05), 9))
    husk = lambda p, u, v: mix(linear("6e4b2c"), linear("a87a48"), .5 + .5 * math.sin(v * TAU * 17 + 3 * noise.noise(Vector(p) * 14)))[:3] + [1]
    still.blob((0, 0, .100), (.135, .112, .108), husk, .07, 26, 1.4, 3)
    # One is open: white inside, milk still in it.
    m = Matrix.Translation((.235, -.12, .070)) @ Matrix.Rotation(.38, 4, "Y") @ Matrix.Rotation(.30, 4, "X")
    still.lathe([(.002, -.070), (.055, -.056), (.088, -.012), (.092, .024)], husk, 26, matrix=m)
    still.lathe([(.092, .024), (.082, .028), (.079, .020), (.072, -.004)], ramp("a87a48", "fffdf5"), 26, matrix=m)
    still.lathe([(.074, -.002), (.040, .001), (.001, .001)], ramp("fdf9ec", "e9f1ea", glow_b=.05), 26, matrix=m)
    still.blob((-.24, -.13, .052), (.085, .072, .062), husk, .07, 20, 1.4, 8)
    # And one has made up its mind to become a palm.
    w = weight(.62)
    sway.tube(bezier((.01, 0, .19), (.02, 0, .30), (.0, .01, .40), 8), lambda t: .020 - .008 * t, ramp("b9a55c", "7fa348"), 9, sway=w)
    for i in range(6):
        a = i * TAU / 6 + .35
        d = Vector((math.cos(a), math.sin(a), 0))
        foot = Vector((.006, .004, .30 + .018 * i))
        out = foot + d * (.20 + .012 * i) + Vector((0, 0, .16 + .028 * i))
        sway.leaf(foot, out, .038, .22, ramp("4f8a3a", "a5cc5c"), sway=w, cup=.5, along=11, shape=lambda t: (math.sin(math.pi * min(1, .12 + t * .88)) ** .7) * (1 - .35 * t))


@find
def sea_glass(still, sway):
    still.blob(**sand((0, 0), (.40, .34, .05), 12))
    R = random.Random(12)
    tints = ("58c7b4", "7fd6ef", "f2b84c", "9adf8a", "e88fa6", "b9a3ec", "eaf4f0")
    for i in range(21):
        a, r = i * 2.4, .052 * math.sqrt(i)
        s = R.uniform(.024, .048)
        c = tints[i % len(tints)]
        still.blob((math.cos(a) * r * 1.15, math.sin(a) * r, .040 + s * .30 + .018 * max(0, 1 - r * 5)), (s * 1.25, s, s * .55), ramp(c, "ffffff", by="z", low=.02, high=.16, glow_a=.34, glow_b=.22, shade=.02), .28, 14, 1.5, i, turn=a)
    # Placed by somebody: a ring of white pebbles around them.
    for i in range(17):
        a = i * TAU / 17
        still.blob((math.cos(a) * .315, math.sin(a) * .275, .032), (.030, .024, .021), flat("e9e4d8" if i % 3 else "bfc3c0"), .16, 10, seed=i, turn=a)


# ---- What the Pets build themselves (Scripts/SandBuilding.cs): small, of wet sand, a hand's breadth high. ----
@find
def pet_castle(still, sway):
    grain = flat("a98752", shade=.13, scale=30)
    still.blob((0, 0, 0), (.17, .15, .035), grain, .16, 22, 2.2, 6, flat=-.01)
    for i, (x, y, h, r) in enumerate(((0, .015, .150, .050), (-.092, -.030, .085, .036), (.090, -.022, .095, .036))):
        m = Matrix.Translation((x, y, .015))
        still.lathe([(r * 1.12, 0), (r, h * .5), (r * .92, h), (r * .80, h + .006), (.001, h + .008)], grain, 18, matrix=m)
        for k in range(3):
            still.blob((x + .003 * math.sin(k * 2 + i), y, .018 + h + k * .013), (r * (.72 - .20 * k), r * (.70 - .20 * k), .013), grain, .2, 10, seed=i * 3 + k)
    still.blob((0, -.047, .085), (.017, .008, .016), flat("f3c8bd"), .05, 12, seed=1)
    still.blob((-.092, -.064, .055), (.012, .006, .011), flat("c9b2d8"), .05, 10, seed=2)
    still.blob((.090, -.056, .060), (.012, .006, .011), flat("f0c48b"), .05, 10, seed=3)


@find
def pet_turtle(still, sway):
    grain = flat("a98752", shade=.13, scale=30)
    still.blob((0, 0, 0), (.18, .17, .022), grain, .16, 22, 2.2, 8, flat=-.01)
    still.blob((0, .010, .020), (.115, .120, .082), grain, .05, 24, 2.0, 9, flat=-.01)
    still.blob((0, -.142, .040), (.040, .046, .036), grain, .04, 16)
    for s in (-1, 1):
        still.blob((s * .112, -.072, .018), (.050, .030, .017), grain, .06, 14, turn=s * -.6)
        still.blob((s * .098, .092, .018), (.040, .028, .016), grain, .06, 14, turn=s * .6)
        still.blob((s * .021, -.176, .054), (.0075, .006, .0075), flat("3b3a3a", 0, 0), 0, 10)
    # Its shell is laid out with pebbles and shells.
    for i, (x, y, c) in enumerate(((0, .010, "f3c8bd"), (.052, -.018, "e9e4d8"), (-.052, -.018, "e9e4d8"), (.034, .062, "c9b2d8"), (-.034, .062, "c9b2d8"), (0, -.062, "bfe0dc"))):
        z = .020 + .082 * math.sqrt(max(0, 1 - (x / .115) ** 2 - ((y - .010) / .120) ** 2))
        still.blob((x, y, z), (.017, .016, .009), flat(c), .08, 12, seed=i)


exec(_source[_source.index("def build():"):])
