"""The fish that leap out of the lake and the river of Windfall Meadow.

blender -b --factory-startup -P Tools/meadow_fish.py -- Assets/meadow-fish.glb [preview folder]

Made of the same clay as Tools/meadow_finds.py, whose helpers and export are used as they are. The middle of the body is the
origin and the nose points along -Y.
"""
import os

_source = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "meadow_finds.py"), encoding="utf-8").read()
exec(_source[:_source.index("@find\n")])

KINDS = {  # back, side, belly, fins, spots
    "fish-silver": ("4a7f9c", "a9cdd6", "f4f2e6", "e58a5a", "38647e"),
    "fish-gold": ("ee7f35", "f7a94e", "fff0d2", "fbd9a0", "fff4e2"),
}


def fish(kind):
    back, side, belly, fin, spot = [linear(c) for c in KINDS[kind]]

    def skin(p, u, v):
        k = noise.noise(Vector(p) * 40)
        c = mix(belly, side, (p.z + .022 + k * .006) / .016)
        c = mix(c, back, (p.z - .012 + k * .010) / .014)
        c = mix(c, spot, .85 * (noise.noise(Vector(p) * 26 + Vector((3, 1, 7))) > .34 and p.z > -.004))
        return c[:3] + [1]

    def fins(p, u, v):
        return [x * (.86 + .14 * math.cos(v * 24)) for x in fin[:3]] + [1]

    def make(still, sway):
        rows, n = [], 22
        for i in range(n):
            t = (i / (n - 1)) ** 1.5
            y = -.150 + .270 * t
            tall = .058 * math.sin(math.pi * min(1, .06 + t * .90)) ** .62 * (1 - .52 * t) * math.sqrt(1 - (1 - min(1, t / .20)) ** 2) + .003
            wide = tall * (.62 - .22 * t)
            rows.append([(wide * math.cos(a), y, tall * math.sin(a) * (1.06 if math.sin(a) > 0 else .94)) for a in [math.tau * j / 18 for j in range(18)]])
        still.grid(rows, skin, caps=(True, True))
        for s in (-1, 1):
            still.blob((s * .0215, -.112, .010), (.0060, .0110, .0110), flat("fbfaf2", 0, 0), 0, 14)
            still.blob((s * .0262, -.1135, .010), (.0034, .0066, .0070), flat("16130f", 0, 0), 0, 12)
            still.blob((s * .0290, -.1165, .0130), (.0014, .0021, .0021), flat("ffffff", .3, 0), 0, 8)
            still.leaf((s * .024, -.060, -.012), (s * .070, -.004, -.034), .020, .02, fins, across=5, along=7, cup=.1, shape=lambda t: .35 + .75 * math.sin(math.pi * min(1, .2 + t * .72)))
            # the tail is a fork
            still.leaf((0, .108, 0), (0, .190, s * .062), .021, .01, fins, across=5, along=8, cup=.06, normal=Vector((1, 0, 0)), shape=lambda t: .45 + .75 * math.sin(math.pi * min(1, .15 + t * .80)))
        still.leaf((0, -.030, .046), (0, .052, .084), .026, .02, fins, across=5, along=8, cup=.05, normal=Vector((1, 0, 0)), shape=lambda t: .5 + .6 * math.sin(math.pi * min(1, .2 + t * .74)))
        still.leaf((0, .030, -.026), (0, .078, -.056), .014, .02, fins, across=5, along=6, cup=.05, normal=Vector((1, 0, 0)))
    return make


for _kind in KINDS:
    FINDS[_kind] = fish(_kind)

exec(_source[_source.index("def build():"):])
