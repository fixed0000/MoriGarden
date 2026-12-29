"""The little birds of Windfall Meadow and the gull of Coastal Cove (the game shows it larger): four kinds, each a body ("robin") and two open wings ("robin-wing-l", "robin-wing-r").

blender -b --factory-startup -P Tools/meadow_birds.py -- Assets/meadow-birds.glb [preview folder]

Made of the same clay as Tools/meadow_finds.py, whose helpers and export are used as they are. The feet stand at the origin,
the beak points along -Y; a wing turns around its own origin at the shoulder.
"""
import os

_source = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "meadow_finds.py"), encoding="utf-8").read()
exec(_source[:_source.index("@find\n")])

KINDS = {  # back, breast, belly, cheek, cap, wing tip
    "robin": ("8a6a4c", "ee7a3c", "f2e8d6", "ee7a3c", "8a6a4c", "5f4a37"),
    "bluetit": ("7fa35a", "f6d553", "f8e88f", "f7f5ea", "4f8fd0", "3a69a8"),
    "sparrow": ("b98656", "d9c5a4", "efe4cf", "f1e7d3", "8c5a3a", "6b4a33"),
    "gull": ("a9b6c2", "fbfaf5", "ffffff", "ffffff", "fdfcf8", "33383f"),
}


def body(kind):
    back, breast, belly, cheek, cap, tip = [linear(c) for c in KINDS[kind]]

    def trunk(p, u, v):
        k = noise.noise(Vector(p) * 60) * .006
        c = mix(belly, breast, (p.z - .046 + k - p.y * .35) / .014)
        c = mix(c, back, (p.z + p.y * .75 - .068 + k) / .010 + .5)
        return [x * (1 + .10 * noise.noise(Vector(p) * 90)) for x in c[:3]] + [1]

    def head(p, u, v):
        k = noise.noise(Vector(p) * 70) * .003
        c = mix(breast, cheek, (abs(p.x) - .013 + k) / .006)
        c = mix(c, cap, (p.z + p.y * .30 - .104 + k) / .005 + .5)
        return [x * (1 + .06 * noise.noise(Vector(p) * 90)) for x in c[:3]] + [1]

    def make(still, sway):
        still.blob((0, .004, .062), (.039, .052, .037), trunk, .04, 28)
        still.blob((0, -.034, .100), (.031, .031, .029), head, .02, 28)
        m = around((0, 0, 1), (0, -1, -.12), (0, -.062, .097))
        if kind == "gull":
            still.lathe([(.0085, -.002), (.0070, .010), (.0062, .020), (.0052, .027), (.0008, .032)], flat("f2b63a"), 12, matrix=m)
            still.blob((0, -.0845, .0905), (.0032, .0036, .0030), flat("d8443a"), 0, 8)
        else:
            still.lathe([(.0075, 0), (.0055, .006), (.0008, .017)], flat("e2a03c" if kind != "sparrow" else "6b5a4a"), 10, matrix=m)
        for s in (-1, 1):
            still.blob((s * .0195, -.0535, .105), (.0050, .0040, .0056), flat("16130f", 0, 0), 0, 12)
            still.blob((s * .0205, -.0572, .1075), (.0015, .0012, .0015), flat("ffffff", .3, 0), 0, 8)
            still.tube([(s * .013, .004, .030), (s * .014, .006, .014), (s * .014, -.002, .002)], .0022, flat("b06a3c"), 6)
            for a in (-.5, 0, .5):
                still.tube([(s * .014, -.002, .002), (s * .014 + math.sin(a) * .013, -.002 - math.cos(a) * .013, .0015)], .0018, flat("b06a3c"), 5)
            # the folded wing on its side
            still.leaf((s * .033, -.024, .072), (s * .021, .062, .058), .021, .05, lambda p, u, v: mix(back, tip, (p.y - .020) / .035)[:3] + [1], across=7, along=11, cup=-.18, normal=Vector((s, .15, .25)), shape=lambda t: math.sin(math.pi * min(1, .16 + t * .84)) ** .7)
        for s in (-.6, 0, .6):
            still.leaf((0, .044, .062), (s * .020, .104, .070 + .003 * (1 - abs(s))), .010, .04, lambda p, u, v: mix(back, tip, u * 1.3)[:3] + [1], across=5, along=7, cup=.1, shape=lambda t: .55 + .45 * t if t < .93 else .55)
    return make


def wing(kind, s):
    back, tip = linear(KINDS[kind][0]), linear(KINDS[kind][5])
    pale = linear(KINDS[kind][2])

    def make(still, sway):
        rows, n = [], 15
        for i in range(n):
            t = i / (n - 1)
            lead = -.020 - .014 * math.sin(math.pi * t * .8) + .030 * t ** 3
            feather = .5 + .5 * math.cos(t * 26)
            trail = .034 - .010 * t + .006 * feather * min(1, t * 3) - .020 * t ** 5
            rows.append([(s * (.150 if kind == "gull" else .108) * t, lead + (trail - lead) * k, .010 * math.sin(math.pi * k) + .012 * math.sin(math.pi * t)) for k in [j / 6 for j in range(7)]])

        def colour(p, u, v):
            c = mix(back, tip, (p.y - .004) / .02 + .4 * u)
            return mix(c, pale, .7 * (abs(p.y - .006 - .010 * u) < .0032))[:3] + [1]
        still.grid(rows, colour, closed=False)
    return make


for _kind in KINDS:
    FINDS[_kind] = body(_kind)
    FINDS[_kind + "-wing-l"] = wing(_kind, 1)
    FINDS[_kind + "-wing-r"] = wing(_kind, -1)

exec(_source[_source.index("def build():"):])
