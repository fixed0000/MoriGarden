"""The white fawn of Whisper Birches: "fawn" (body), "fawn-head" (turns at the foot of the neck), "fawn-fore" and "fawn-hind" (legs, turn at the top).

blender -b --factory-startup -P Tools/birch_fawn.py -- Assets/birch-fawn.glb [preview folder]

Made of the same clay as Tools/meadow_finds.py, whose helpers and export are used as they are. It stands on z = 0 and looks along -Y.
"""
import os

_source = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "meadow_finds.py"), encoding="utf-8").read()
exec(_source[:_source.index("@find\n")])

COAT, CREAM, SPOT, PINK, NOSE, HOOF = [linear(c) for c in ("f4efe6", "fffdf6", "e6cfa4", "eeb9ad", "5a4448", "8a7768")]
SPOTS = [Vector((s * (.075 + .02 * (i % 2)), -.14 + .075 * i, .60 + .035 * ((i * 2) % 3))) for s in (-1, 1) for i in range(5)]


def along(*widths):
    """A width that changes evenly between the given ones."""
    def f(t):
        x = t * (len(widths) - 1); i = min(int(x), len(widths) - 2)
        return widths[i] + (widths[i + 1] - widths[i]) * (x - i)
    return f


def coat(p, u, v):
    p = Vector(p)
    c = mix(CREAM, COAT, (p.z - .42) / .08)
    near = min((p - q).length for q in SPOTS)
    c = mix(SPOT, c, (near - .015) / .008)
    return [x * (1 + .05 * noise.noise(p * 40)) for x in c[:3]] + [1]


def smooth(*widths):
    even = along(*widths)
    return lambda t: sum(even(max(0, min(1, t + d))) for d in (-.06, -.03, 0, .03, .06)) / 5


def body(still, sway):
    # One round body from the breast to the tail, a little deeper than wide.
    n, spine = 25, [(-.265, .560), (-.20, .556), (-.10, .548), (0, .540), (.10, .546), (.20, .562), (.285, .572)]
    wide = smooth(.010, .084, .118, .126, .116, .122, .120, .078, .010)
    rows = []
    for i in range(n):
        t = i / (n - 1); x = t * (len(spine) - 1); k = min(int(x), len(spine) - 2); f = x - k
        y, z = (spine[k][m] + (spine[k + 1][m] - spine[k][m]) * f for m in (0, 1)); r = wide(t)
        rows.append([(r * .94 * math.cos(a), y, z + r * 1.10 * math.sin(a)) for a in [-TAU * q / 28 for q in range(28)]])
    still.grid(rows, coat, caps=(True, True))
    still.tube([(0, -.110, .560), (0, -.165, .590), (0, -.215, .650), (0, -.243, .700), (0, -.252, .735)], along(.070, .100, .078, .060, .030), coat, 20)
    still.blob((0, .305, .615), (.032, .034, .056), flat("fffdf6"), .08, 14)


def head(still, sway):
    # The origin is the foot of the neck, .70 above the ground.
    still.tube([(0, .012, -.085), (0, .004, -.03), (0, -.006, .05), (0, -.022, .10)], along(.030, .058, .055, .058), flat("f4efe6"), 18)
    still.blob((0, -.050, .165), (.096, .106, .092), flat("f4efe6", shade=.05), .02, 32)
    still.blob((0, -.142, .134), (.050, .064, .042), flat("fffdf6", shade=.04), .02, 24)
    still.blob((0, -.204, .146), (.019, .013, .014), flat("5a4448"), 0, 14)
    for s in (-1, 1):
        still.blob((s * .078, -.104, .176), (.0185, .0215, .0285), flat("2a1b1c", 0, 0), 0, 20)
        still.blob((s * .0915, -.120, .188), (.0056, .0066, .0082), flat("ffffff", .3, 0), 0, 10)
        still.blob((s * .0885, -.112, .163), (.0032, .0038, .0044), flat("ffffff", .2, 0), 0, 8)
        still.blob((s * .072, -.143, .136), (.015, .016, .010), flat("f7cfc2", shade=0), 0, 12)
        for size, colour, lift in ((1, "f4efe6", 0), (.70, "eeb9ad", -.007)):
            still.leaf((s * .062, -.026 + lift, .222), (s * .212, .004 + lift, .292), .052 * size, .12, flat(colour, shade=.05), across=7, along=11, cup=.35, normal=Vector((0, -1, .35)), shape=lambda t: math.sin(math.pi * min(1, .12 + t * .88)) ** .7)
        still.blob((s * .028, -.028, .256), (.012, .012, .018), flat("d9c3a0"), .1, 10)
    still.blob((0, -.048, .252), (.032, .032, .018), flat("fffdf6"), .2, 12)


def leg(hind):
    def make(still, sway):
        def colour(p, u, v):
            c = mix(HOOF, COAT, (p[2] + .430) / .012)
            return [x * (1 + .05 * noise.noise(Vector(p) * 40)) for x in c[:3]] + [1]
        if hind:
            still.blob((0, .0, -.01), (.052, .078, .095), colour, .03, 20)
            still.tube([(0, .012, -.06), (0, .040, -.18), (0, .058, -.235), (0, .030, -.33), (0, .020, -.445), (0, .018, -.470)], along(.048, .029, .023, .019, .019, .025), colour, 12)
        else:
            still.blob((0, .0, .0), (.046, .058, .085), colour, .03, 20)
            still.tube([(0, 0, -.05), (0, -.004, -.17), (0, -.006, -.235), (0, 0, -.33), (0, 0, -.445), (0, -.003, -.470)], along(.041, .027, .024, .018, .019, .025), colour, 12)
    return make


FINDS["fawn"] = body
FINDS["fawn-head"] = head
FINDS["fawn-fore"] = leg(False)
FINDS["fawn-hind"] = leg(True)

exec(_source[_source.index("def build():"):])
