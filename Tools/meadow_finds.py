"""Models of the things Pets find in Windfall Meadow.

blender -b --factory-startup -P Tools/meadow_finds.py -- Assets/meadow-finds.glb [preview folder]

Every find is one or two meshes: "<id>" stands still, "<id>_sway" bends under a paw and in the wind.
Colours are per vertex; alpha 1 is matte, 0 glows. UV.x is how much the vertex moves in the wind.
"""
import math, os, random, sys
import bpy, bmesh
from mathutils import Matrix, Vector, noise

ARGS = [os.path.abspath(a) for a in sys.argv[sys.argv.index("--") + 1:]]
TAU = math.tau
bpy.ops.wm.read_factory_settings(use_empty=True)


def linear(hex_, glow=0.0):
    c = [int(hex_[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4) for v in c] + [1 - glow]


def mix(a, b, t):
    t = max(0, min(1, t))
    return [x + (y - x) * t for x, y in zip(a, b)]


class Part:
    """A mesh under construction; colour is a function of (position, u along, v around)."""

    def __init__(self, name):
        self.name, self.bm = name, bmesh.new()
        self.col = self.bm.loops.layers.float_color.new("Color")
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def grid(self, rows, colour, closed=True, caps=(False, False), smooth=True, matrix=None, sway=None):
        m = matrix or Matrix()
        rings = [[self.bm.verts.new(m @ Vector(p)) for p in row] for row in rows]
        n, faces = len(rings[0]), []
        for i in range(len(rings) - 1):
            for j in range(n if closed else n - 1):
                k = (j + 1) % n
                faces.append((self.bm.faces.new((rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j])),
                              ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))))
        for end, ring in ((0, rings[0]), (1, rings[-1])):
            if caps[end]:
                f = self.bm.faces.new(ring if end else ring[::-1])
                faces.append((f, [((len(rings) - 1) * end, 0)] * n))
        for f, idx in faces:
            f.smooth = smooth
            for loop, (i, j) in zip(f.loops, idx):
                p = loop.vert.co
                loop[self.col] = colour(p, i / max(1, len(rings) - 1), j / n)
                loop[self.uv].uv = ((sway(p) if sway else 0), 0)
        return rings

    def lathe(self, profile, colour, seg=18, wobble=0, matrix=None, sway=None, caps=(False, False), scallop=(0, 0), smooth=True):
        rows = []
        for i, (r, z) in enumerate(profile):
            t = i / (len(profile) - 1)
            row = []
            for j in range(seg):
                a = j * TAU / seg
                k = 1 + wobble * noise.noise(Vector((math.cos(a) * 1.7, math.sin(a) * 1.7, z * 2.3 + 5))) + scallop[1] * math.cos(a * scallop[0]) * t ** 3
                row.append((math.cos(a) * r * k, math.sin(a) * r * k, z))
            rows.append(row)
        return self.grid(rows, colour, matrix=matrix, sway=sway, caps=caps, smooth=smooth)

    def tube(self, points, radii, colour, seg=8, sway=None, caps=(True, True), rough=0, smooth=True):
        pts = [Vector(p) for p in points]
        rows, side = [], None
        for i, p in enumerate(pts):
            axis = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            if side is None:
                side = axis.cross(Vector((0, 0, 1)) if abs(axis.z) < .9 else Vector((0, 1, 0))).normalized()
            side = (side - axis * side.dot(axis)).normalized()
            up = axis.cross(side)
            r = radii(i / (len(pts) - 1)) if callable(radii) else radii
            rows.append([p + (side * math.cos(j * TAU / seg) + up * math.sin(j * TAU / seg)) * r *
                         (1 + rough * noise.noise(Vector((p.x * 5 + j * 3.1, p.y * 5, p.z * 5)))) for j in range(seg)])
        return self.grid(rows, colour, caps=caps, sway=sway, smooth=smooth)

    def leaf(self, foot, tip, width, bend, colour, sway=None, across=5, along=9, cup=.25, notch=0, normal=Vector((0, 0, 1)), shape=None):
        foot, tip = Vector(foot), Vector(tip)
        way = tip - foot
        side = way.cross(normal)
        side = side.normalized() if side.length > 1e-4 else Vector((1, 0, 0))
        up = side.cross(way).normalized()
        shape = shape or (lambda t: math.sin(math.pi * t ** .8) ** .8)
        rows = []
        for i in range(along):
            t = i / (along - 1)
            c = foot + way * t + up * bend * math.sin(math.pi * t) * way.length
            w = width * max(.02, shape(t))
            rows.append([c + side * w * s + up * abs(s) * w * cup - way * notch * abs(s) * t for s in [2 * k / (across - 1) - 1 for k in range(across)]])
        return self.grid(rows, colour, closed=False, sway=sway)

    def blob(self, centre, size, colour, rough=.12, seg=16, freq=1.6, seed=0, flat=None, sway=None, smooth=True, turn=0):
        rows = []
        for i in range(seg // 2 + 1):
            b = -math.pi / 2 + math.pi * i / (seg // 2)
            row = []
            for j in range(seg):
                a = j * TAU / seg
                d = Vector((math.cos(a) * math.cos(b), math.sin(a) * math.cos(b), math.sin(b)))
                k = 1 + rough * noise.noise(d * freq + Vector((seed * 7.3, seed * 3.1, seed)))
                p = Vector((d.x * size[0], d.y * size[1], d.z * size[2])) * k
                p.rotate(Matrix.Rotation(turn, 3, "Z"))
                p += Vector(centre)
                if flat is not None:
                    p.z = max(flat, p.z)
                row.append(p)
            rows.append(row)
        return self.grid(rows, colour, sway=sway, smooth=smooth)

    def done(self):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        bmesh.ops.dissolve_degenerate(self.bm, dist=1e-6, edges=self.bm.edges)
        mesh = bpy.data.meshes.new(self.name)
        self.bm.normal_update()
        self.bm.to_mesh(mesh)
        mesh.color_attributes.active_color_index = 0
        mesh.color_attributes.render_color_index = 0
        mesh.materials.append(MATTE)
        ob = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(ob)
        return ob


MATTE = bpy.data.materials.new("find")
MATTE.use_nodes = True
_n = MATTE.node_tree
_attr = _n.nodes.new("ShaderNodeVertexColor")
_attr.layer_name = "Color"
_n.links.new(_attr.outputs[0], _n.nodes["Principled BSDF"].inputs["Base Color"])
_n.nodes["Principled BSDF"].inputs["Roughness"].default_value = .85


def flat(hex_, glow=0.0, shade=.12, scale=9):
    base = linear(hex_, glow)
    def f(p, u, v):
        k = 1 + shade * noise.noise(Vector(p) * scale)
        return [c * k for c in base[:3]] + [base[3]]
    return f


def ramp(a, b, by="u", low=0.0, high=1.0, glow_a=0.0, glow_b=0.0, shade=.08):
    ca, cb = linear(a, glow_a), linear(b, glow_b)
    def f(p, u, v):
        t = u if by == "u" else (p.z - low) / (high - low)
        k = 1 + shade * noise.noise(Vector(p) * 11)
        c = mix(ca, cb, t)
        return [x * k for x in c[:3]] + [c[3]]
    return f


def mossy(stone, moss="6f8f45", start=.35, amount=1.0, scale=4):
    s, g = flat(stone, shade=.22, scale=scale * 1.7), flat(moss, shade=.2, scale=12)
    def f(p, u, v):
        n = noise.noise(Vector(p) * scale)
        return mix(s(p, u, v), g(p, u, v), max(0, min(1, (n - start + .45) * 2.4)) * amount)
    return f


def arc(a, b, lift, n=8):
    a, b = Vector(a), Vector(b)
    return [a.lerp(b, i / (n - 1)) + Vector((0, 0, lift * math.sin(math.pi * i / (n - 1)))) for i in range(n)]


def bezier(p0, p1, p2, n=9):
    p0, p1, p2 = Vector(p0), Vector(p1), Vector(p2)
    return [(p0 * (1 - t) ** 2 + p1 * 2 * t * (1 - t) + p2 * t * t) for t in [i / (n - 1) for i in range(n)]]


def around(axis_from, axis_to, at):
    q = Vector(axis_from).rotation_difference(Vector(axis_to))
    return Matrix.Translation(at) @ q.to_matrix().to_4x4()


def weight(h):
    return lambda p: max(0, min(1, p.z / h)) ** 1.5


FINDS = {}


def find(f):
    FINDS[f.__name__.replace("_", "-")] = f
    return f


@find
def bellflowers(still, sway):
    R = random.Random(4)
    w = weight(.45)
    green, light = "4f7a3a", "86ab55"
    for i in range(7):
        a = i * 2.4 + .3
        r = .05 + .025 * i
        foot = Vector((math.cos(a) * r, math.sin(a) * r, 0))
        out = Vector((math.cos(a), math.sin(a), 0))
        h = R.uniform(.30, .45)
        top = foot + out * R.uniform(.10, .17) + Vector((0, 0, h))
        line = bezier(foot, foot + Vector((0, 0, h * 1.05)), top, 10)
        sway.tube(line, lambda t: .0095 - .005 * t, ramp(green, light), 7, sway=w)
        for k, at in enumerate((9, 7, 5)[:R.choice((2, 3, 3))]):
            p = line[at]
            turn = out if k == 0 else out.cross(Vector((0, 0, 1))) * (1 if k == 1 else -1)
            hang = (turn * .55 + Vector((0, 0, -1))).normalized()
            q = p + turn * (.030 if k else .015) + Vector((0, 0, -.012))
            sway.tube(bezier(p, p + turn * .02 + Vector((0, 0, .015)), q, 5), .0035, flat(light), 5, sway=w)
            s = R.uniform(.9, 1.15) * (1 - .16 * k)
            m = around((0, 0, 1), hang, q) @ Matrix.Scale(s, 4)
            lilac = R.choice(("9a74cf", "8c7fd8", "a97fd0"))
            sway.lathe([(.004, 0), (.018, .006), (.027, .022), (.030, .042), (.035, .058), (.050, .074)], ramp(lilac, "d9c4f2"), 20, matrix=m, sway=w, scallop=(5, .16))
            sway.lathe([(.046, .073), (.031, .056), (.026, .040), (.022, .022), (.004, .008)], ramp("cbb2ea", "7a58ac"), 20, matrix=m, sway=w, scallop=(5, 0))
            sway.lathe([(.013, -.004), (.020, .004), (.017, .012), (.012, .010)], flat(green), 10, matrix=m, sway=w)
            sway.tube([m @ Vector((0, 0, .01)), m @ Vector((0, 0, .066))], lambda t: .003 + .004 * t, ramp("e9dfa0", "f3c64a"), 6, sway=w)
    for i in range(11):
        a = i * 2.4
        L = R.uniform(.12, .21)
        d = Vector((math.cos(a), math.sin(a), 0))
        sway.leaf(d * .03, d * L + Vector((0, 0, R.uniform(.03, .11))), .026, .22, ramp("3f6a33", "7ba34e"), sway=w)


@find
def veined_stone(still, sway):
    still.blob((0, 0, .20), (.60, .50, .36), mossy("7d8288", start=.62, scale=3), .28, 40, 1.5, 3, flat=-.02)
    still.blob((.44, -.30, .05), (.17, .14, .12), mossy("868b8f", start=.5), .3, 16, 1.6, 9, flat=-.02)
    still.blob((-.50, .27, .04), (.13, .15, .10), mossy("757b82", start=.5), .3, 16, 1.6, 5, flat=-.02)
    bm = still.bm
    bm.verts.ensure_lookup_table()
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromBMesh(bm)
    R = random.Random(8)
    for s in range(6):
        a = s * TAU / 6 + .4
        d, pts = Vector((math.cos(a), math.sin(a), R.uniform(-.1, .1))), []
        for i in range(16):
            t = i / 15
            v = Vector((math.cos(a + .55 * t + .22 * math.sin(t * 9 + s)), math.sin(a + .55 * t + .22 * math.sin(t * 9 + s)), .05 + t * 1.5)).normalized()
            hit = tree.ray_cast(Vector((0, 0, .2)) + v * 3, -v)
            if hit[0] is not None:
                pts.append(hit[0] - v * .004)
        if len(pts) > 5:
            still.tube(pts, lambda t: .013 * math.sin(math.pi * min(1, t * .9 + .08)) + .002, flat("4fd6c8", .55, .05), 6)


@find
def hollow_timber(still, sway):
    n, L = 30, .64
    def ring(x, r, bark=0.0):
        row = []
        for j in range(n):
            a = j * TAU / n
            k = 1 + bark * (.055 * math.sin(a * 11 + 1.5 * noise.noise(Vector((x * 2, a, 1)))) + .10 * noise.noise(Vector((x * 3, math.cos(a) * 2, math.sin(a) * 2))))
            row.append((x, math.cos(a) * r * k, .32 + math.sin(a) * r * k))
        return row
    top = flat("7a9a4b", shade=.2)
    wood = flat("6d523a", shade=.35, scale=12)
    def bark(p, u, v):
        m = (p.z - .50) * 6 + 1.3 * noise.noise(Vector(p) * 5)
        return mix(wood(p, u, v), top(p, u, v), m)
    xs = [-L + 2 * L * i / 15 for i in range(16)]
    still.grid([ring(x, .315 + .02 * abs(x), 1) for x in xs], bark)
    for s in (-1, 1):
        still.grid([ring(s * L, .315 + .02 * L, 1), ring(s * (L + .012), .30, .4), ring(s * (L + .004), .235, .3)], ramp("b8935e", "d8b880"))
    still.grid([ring(L + .004, .235, .3), ring(.3, .21, .3), ring(-.3, .21, .3), ring(-L - .004, .235, .3)], ramp("4a3524", "4a3524"))
    # a broken branch and small shelf fungi
    still.tube([(.18, .2, .48), (.23, .30, .60), (.24, .34, .66)], lambda t: .055 - .02 * t, flat("6d523a", shade=.3), 10, rough=.25)
    still.blob((.241, .343, .662), (.036, .036, .012), flat("d8b880"), 0, 12)
    for i, (x, a, s) in enumerate(((-.34, .5, 1), (-.25, .62, .75), (-.38, .8, .7), (.42, 2.7, .9), (.36, 2.55, .6))):
        c = Vector((x, math.cos(a) * .32, .32 + math.sin(a) * .32))
        still.blob(c, (.075 * s, .075 * s, .022 * s), ramp("d98f4d", "f2c98a", "z", c.z - .02, c.z + .03), .12, 14, seed=i)
    for i, (x, y) in enumerate(((-.05, .05), (.05, -.02), (.0, -.10))):
        z = .32 + math.sqrt(max(0, .32 ** 2 - y * y))
        h = (.09, .07, .055)[i]
        still.tube([(x, y, z - .02), (x + .008, y, z + h)], .012, flat("efe3c8"), 8)
        still.lathe([(.001, .030), (.018, .026), (.034, .010), (.038, -.004), (.012, .002)], ramp("b9583f", "e9a37f"), 14, matrix=Matrix.Translation((x + .008, y, z + h)))


def lily_pad(part, at, r, turn, hue="5e9150", sway=None):
    seg, rows = 28, []
    for i, k in enumerate((.0001, .35, .75, 1, 1.03)):
        row = []
        for j in range(seg + 1):
            a = turn + .22 + (TAU - .44) * j / seg
            row.append((at[0] + math.cos(a) * r * k, at[1] + math.sin(a) * r * k, at[2] + (.016 if i == 4 else .004 * i) + .004 * math.sin(a * 9) * k))
        rows.append(row)
    base, vein = linear(hue), linear("9cc26d")
    def colour(p, u, v):
        return mix(base, vein, .75 if abs(((v * 9) % 1) - .5) < .06 else .25 * u)
    part.grid(rows, colour, closed=False)


def lotus(part, at, r, outer="f1a9c4", inner="fff0f4"):
    at = Vector(at)
    for ring, (count, lean, size) in enumerate(((9, .35, 1), (8, .85, .86), (6, 1.4, .66))):
        for i in range(count):
            a = i * TAU / count + ring * .35
            d = Vector((math.cos(a), math.sin(a), lean)).normalized()
            part.leaf(at + Vector((math.cos(a), math.sin(a), 0)) * r * .08, at + d * r * size, r * .24, -.18, ramp(inner, outer), cup=.5, normal=Vector((-math.cos(a) * lean, -math.sin(a) * lean, 1)))
    part.blob(at + Vector((0, 0, r * .18)), (r * .16, r * .16, r * .12), flat("f6cf4c", .1), .1, 10)


@find
def pond_ripples(still, sway):
    lily_pad(still, (0, 0, 0), .27, .4)
    lily_pad(still, (.46, .20, 0), .20, 2.6, "6a9a55")
    lily_pad(still, (.20, -.42, 0), .23, 4.4, "568a4c")
    lotus(still, (-.02, .0, .015), .17)
    lotus(still, (.49, .22, .015), .09, "f4d5e2")


@find
def woodland_overlook(still, sway):
    still.blob((0, 0, .02), (.62, .50, .12), mossy("8b8d86", start=.45), .22, 30, 1.6, 2, flat=-.03)
    z = .11
    for i, (r, h) in enumerate(((.24, .13), (.20, .12), (.16, .10), (.12, .09), (.085, .08), (.05, .06))):
        still.blob((.27 + .015 * math.sin(i * 2), .14 + .012 * math.cos(i * 3), z + h * .5), (r, r * .86, h * .62), mossy(("8d8f8a", "a19a8c", "7f8487", "a8a296", "8a8d88", "b3ad9f")[i], start=.95), .16, 18, 1.8, 20 + i, turn=i * 1.3)
        z += h * .92


@find
def rustling_grass(still, sway):
    R = random.Random(21)
    w = weight(1.0)
    for i in range(54):
        a, r = R.uniform(0, TAU), .17 * math.sqrt(R.random())
        foot = Vector((math.cos(a) * r, math.sin(a) * r, 0))
        d = Vector((math.cos(a), math.sin(a), 0))
        h = R.uniform(.45, .82)
        line = bezier(foot, foot + d * .06 + Vector((0, 0, h)), foot + d * R.uniform(.18, .42) + Vector((0, 0, h * R.uniform(.72, .95))), 8)
        side = d.cross(Vector((0, 0, 1)))
        rows = [[p + side * s * .011 * (1 - (k / 7) ** 2 * .95) for s in (-1, 0, 1)] for k, p in enumerate(line)]
        sway.grid(rows, ramp(R.choice(("5b7d3d", "68893f", "547a45")), R.choice(("b5c270", "a9bd68", "c9c77a"))), closed=False, sway=w)
    for i in range(8):
        a = i * 2.4
        d = Vector((math.cos(a), math.sin(a), 0))
        h = R.uniform(.78, 1.02)
        line = bezier(d * .05, d * .08 + Vector((0, 0, h * .7)), d * .2 + Vector((0, 0, h)), 12)
        sway.tube(line, lambda t: .006 - .003 * t, flat("a7a866"), 5, sway=w)
        sway.tube(line[7:], lambda t: .034 * math.sin(math.pi * (.12 + .88 * t)) + .002, ramp("d9c08a", "f4e8c8"), 9, sway=w, rough=.5)


@find
def fern_nest(still, sway):
    R = random.Random(13)
    w = weight(.5)
    for i in range(11):
        a = i * TAU / 11 + R.uniform(-.1, .1)
        d = Vector((math.cos(a), math.sin(a), 0))
        L = R.uniform(.42, .56)
        line = bezier(d * .15, d * .24 + Vector((0, 0, .36)), d * L + Vector((0, 0, R.uniform(.16, .30))), 13)
        sway.tube(line, lambda t: .007 - .005 * t, flat("6f8f4a"), 5, sway=w)
        side = d.cross(Vector((0, 0, 1)))
        for k in range(1, 13):
            t = k / 12
            size = .115 * math.sin(math.pi * (.14 + .82 * t)) ** .8
            for s in (-1, 1):
                sway.leaf(line[k], line[k] + (side * s + d * .35).normalized() * size + Vector((0, 0, -.18 * size)), size * .17, .12, ramp("47793b", "8bb457"), sway=w, across=3, along=5)
    for i in range(46):
        a = i * 2.4
        r = .135 + .025 * math.sin(i * 1.9)
        z = .03 + .055 * (i / 46)
        pts = [(math.cos(a + k * .28) * r, math.sin(a + k * .28) * r, z + .014 * math.sin(k * 1.7 + i)) for k in range(6)]
        still.tube(pts, .0065, flat(R.choice(("a98a5a", "8d6f45", "c4a670")), shade=.2), 5)
    still.blob((0, 0, .025), (.13, .13, .025), flat("9a7c4e", shade=.3), .1, 16)
    for i in range(3):
        a = i * TAU / 3 + .3
        c = Vector((math.cos(a) * .052, math.sin(a) * .052, .075))
        def egg(p, u, v, c=c):
            q = noise.noise(Vector(p) * 95)
            return mix(linear("bfe3e0"), linear("7f9b93"), 1 if q > .36 else 0)
        still.blob(c, (.040, .040, .053), egg, 0, 20)


@find
def mushroom_ring(still, sway):
    R = random.Random(3)
    w = weight(.3)
    for i in range(9):
        a = i * TAU / 9 + R.uniform(-.09, .09)
        r = .40 + R.uniform(-.03, .03)
        x, y, s = math.cos(a) * r, math.sin(a) * r, R.uniform(.75, 1.25)
        h = .15 * s
        lean = Vector((R.uniform(-.02, .02), R.uniform(-.02, .02), h))
        sway.tube([(x, y, -.01), Vector((x, y, h * .4)) + lean * .1, Vector((x, y, 0)) + lean], lambda t: s * (.032 - .012 * t), ramp("e5d8bd", "fbf4e4"), 12, sway=w)
        m = Matrix.Translation(Vector((x, y, 0)) + lean) @ Matrix.Scale(s, 4)
        cap = [(.001, .062), (.030, .057), (.058, .040), (.076, .013), (.078, -.004)]
        sway.lathe(cap, ramp("e2483b", "b82f30"), 22, matrix=m, sway=w)
        sway.lathe([(.078, -.004), (.070, -.012), (.045, -.004), (.018, .004)], ramp("f3e6cf", "d9c4a5"), 22, matrix=m, sway=w)
        sway.lathe([(.021, -.030), (.040, -.045), (.036, -.036), (.021, -.020)], flat("fbf4e4"), 14, matrix=m, sway=w)
        for k in range(9):
            b, q = k * 2.4 + i, (k + .3) / 9
            rr, zz = .066 * q ** .6, .062 - .044 * q ** 1.4
            sway.blob(m @ Vector((math.cos(b) * rr, math.sin(b) * rr, zz)), (.0085 * s, .0085 * s, .005 * s), flat("fff8ea", .45), 0, 8, sway=w)
    for i in range(30):
        a, r = i * 2.4, .33 * math.sqrt((i + .5) / 30)
        p = Vector((math.cos(a) * r, math.sin(a) * r, 0))
        for k in range(3):
            d = Vector((math.cos(a + k * 2.1), math.sin(a + k * 2.1), 1.1)).normalized()
            sway.leaf(p, p + d * .055, .009, .15, ramp("5f8a3c", "a6c865"), across=3, along=4)


def crystal(part, foot, tip, r, dark, light, glow=.6):
    foot, tip = Vector(foot), Vector(tip)
    m = around((0, 0, 1), tip - foot, foot)
    L = (tip - foot).length
    rows = [[(math.cos(j * TAU / 6) * r * k, math.sin(j * TAU / 6) * r * k, z) for j in range(6)] for k, z in ((.75, 0), (1, L * .72), (.02, L))]
    part.grid(rows, ramp(dark, light, glow_a=glow * .35, glow_b=glow, shade=.02), matrix=m, smooth=False)


@find
def crystal_cluster(still, sway):
    R = random.Random(6)
    still.blob((0, 0, .03), (.42, .36, .15), mossy("6f7480", start=.7), .3, 26, 1.7, 4, flat=-.03)
    for i in range(13):
        a = i * 2.4
        k = i / 13
        d = Vector((math.cos(a), math.sin(a), 0))
        foot = d * (.04 + .24 * k) + Vector((0, 0, .06))
        L = .62 * (1 - .66 * k) * R.uniform(.85, 1.1)
        crystal(still, foot, foot + d * L * (.12 + .55 * k) + Vector((0, 0, L)), .062 * (1 - .5 * k), *R.choice((("2f8fb5", "a9f3ff"), ("3f79c9", "bfe0ff"), ("2ba39a", "b6ffe9"))))


@find
def giant_snail_shell(still, sway):
    turns, n, seg, rows = 2.6, 78, 20, []
    for i in range(n):
        t = i / (n - 1)
        a = t * turns * TAU
        R_ = .30 * math.exp(-1.02 * (1 - t) * 2.3) * 1.12
        tube = R_ * .66
        c = Vector((math.cos(a) * R_, .16 * (1 - t) - .02, math.sin(a) * R_))
        out = Vector((math.cos(a), 0, math.sin(a)))
        rows.append([c + (out * math.cos(j * TAU / seg) + Vector((0, 1, 0)) * math.sin(j * TAU / seg)) * tube * (1 + .025 * math.sin(i * 1.9)) for j in range(seg)])
    low = min(p.z for r in rows for p in r)
    rows = [[p - Vector((0, 0, low + .03)) for p in r] for r in rows]
    cream, brown, rose = linear("f0dcbb"), linear("a8683f"), linear("e8b19a")
    def shell(p, u, v):
        band = .5 + .5 * math.sin(v * TAU * 3 + 1)
        c = mix(cream, brown, max(0, band - .45) * 1.5 * (.6 + .4 * math.sin(u * 160)))
        return mix(c, rose, max(0, u - .9) * 6)
    still.grid(rows, shell)
    lip = rows[-1]
    c = sum(lip, Vector()) / len(lip)
    way = (Vector(sum(rows[-1], Vector())) / seg - Vector(sum(rows[-4], Vector())) / seg).normalized()
    still.grid([lip, [c + (p - c) * 1.10 + way * .025 for p in lip], [c + (p - c) * .93 + way * .03 for p in lip], [c + (p - c) * .72 - way * .10 for p in lip], [c + (p - c) * .25 - way * .20 for p in lip]], ramp("f7dccb", "8b4d44"))
    for i in range(7):
        a = i * 2.4
        still.blob((math.cos(a) * .42, math.sin(a) * .30, .01), (.05, .04, .028), flat("b7ad98"), .3, 10, seed=i, flat=-.01)


@find
def sunflowers(still, sway):
    w = weight(1.1)
    for i, (x, y, h, s, face) in enumerate(((0, .10, 1.12, 1, .2), (-.24, -.04, .84, .82, -.45), (.23, -.10, .56, .74, .7))):
        head = Vector((x + math.sin(face) * .06, y - math.cos(face) * .06, h))
        line = bezier((x, y, 0), (x, y + .04, h * .75), head, 12)
        sway.tube(line, lambda t: .019 - .006 * t, ramp("4d7a35", "7da24c"), 9, sway=w)
        for k, at in enumerate((3, 5, 7)):
            a = face + 1.2 + k * 2.2
            d = Vector((math.cos(a), math.sin(a), 0))
            sway.leaf(line[at], line[at] + d * .23 * s + Vector((0, 0, .02)), .075 * s, .22, ramp("3f7033", "79a648"), sway=w, across=7)
        look = Vector((math.sin(face), -math.cos(face), .22)).normalized()
        m = around((0, 0, 1), look, head) @ Matrix.Scale(s, 4)
        for ring, (count, L, up) in enumerate(((19, .165, .10), (17, .145, .22))):
            for j in range(count):
                a = j * TAU / count + ring * .17
                d = Vector((math.cos(a), math.sin(a), up))
                sway.leaf(m @ (d * .07), m @ (d.normalized() * (.07 + L * .75)), .022 * s, .10, ramp("f0a326", "ffd84e"), sway=w, across=3, along=6, normal=look)
        sway.lathe([(.001, .030), (.035, .032), (.060, .026), (.082, .012), (.088, -.004)], ramp("5b3a22", "8a5a2b"), 22, matrix=m, sway=w)
        for j in range(60):
            a, r = j * 2.39996, .074 * math.sqrt(j / 60)
            sway.blob(m @ Vector((math.cos(a) * r, math.sin(a) * r, .033 - 1.6 * r * r)), (.0052 * s,) * 3, flat("3d2617" if j % 3 else "a8742f"), 0, 6, sway=w)
        sway.lathe([(.088, -.004), (.070, -.022), (.018, -.045)], flat("5a8a3e"), 16, matrix=m, sway=w)


@find
def dandelion_clocks(still, sway):
    R = random.Random(17)
    w = weight(.42)
    for i in range(6):
        a = i * 2.4
        r = .05 + .035 * i
        foot = Vector((math.cos(a) * r, math.sin(a) * r, 0))
        h = (.40, .33, .27, .36, .22, .30)[i]
        top = foot + Vector((math.cos(a) * .05, math.sin(a) * .05, h))
        sway.tube(bezier(foot, foot + Vector((0, 0, h * .7)), top, 8), .006, ramp("8d6f55", "a9c06d"), 7, sway=w)
        if i == 4:
            for ring in range(3):
                for j in range(14):
                    b = j * TAU / 14 + ring * .2
                    d = Vector((math.cos(b), math.sin(b), .25 + ring * .55)).normalized()
                    sway.leaf(top, top + d * .055 * (1 - .15 * ring), .008, .1, ramp("f2a91f", "ffdf4a"), sway=w, across=3, along=4)
            continue
        sway.blob(top, (.013, .013, .013), flat("b79a6b"), .1, 10, sway=w)
        for j in range(70):
            z = 1 - 2 * (j + .5) / 70
            b = j * 2.39996
            d = Vector((math.cos(b) * math.sqrt(1 - z * z), math.sin(b) * math.sqrt(1 - z * z), z))
            end = top + d * .062
            side = d.cross(Vector((.3, .7, .2))).normalized()
            up = d.cross(side)
            sway.grid([[top + d * .012 + side * .0009, top + d * .012 - side * .0009], [end + side * .0009, end - side * .0009]], flat("e9e4d6", .1), closed=False, sway=w)
            for k in range(3):
                c = side * math.cos(k * math.pi / 3) + up * math.sin(k * math.pi / 3)
                sway.grid([[end - c * .017 + d * .006, end - c * .017 + d * .0085], [end, end + d * .0022], [end + c * .017 + d * .006, end + c * .017 + d * .0085]], flat("fffdf4", .22), closed=False, sway=w)
    for i in range(12):
        a = i * 2.4
        d = Vector((math.cos(a), math.sin(a), 0))
        L = R.uniform(.15, .25)
        sway.leaf(d * .02, d * L + Vector((0, 0, .035)), .030, .16, ramp("3f7134", "7fae4c"), sway=w, shape=lambda t: (.35 + .65 * t) * (1 - t ** 6) * (.72 + .28 * math.cos(t * 26)))


@find
def old_statue(still, sway):
    stone = mossy("a5a69b", start=.62, scale=5)
    still.grid([[(x * k, y * k, z) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for k, z in ((.31, -.03), (.31, .10), (.27, .13), (.25, .13), (.25, .22), (.27, .24), (.27, .27))], stone, caps=(False, True), smooth=False)
    still.lathe([(.001, .27), (.10, .27), (.135, .33), (.13, .41), (.095, .49), (.06, .52)], stone, 24, wobble=.05)
    still.blob((0, 0, .66), (.205, .185, .165), stone, .05, 28)
    for s in (-1, 1):
        still.blob((.085 * s, -.05, .285), (.062, .092, .045), stone, .05, 14)
        still.tube([(.105 * s, -.01, .45), (.155 * s, -.05, .41), (.125 * s, -.12, .40)], lambda t: .038 - .004 * t, stone, 10)
        still.blob((.074 * s, -.172, .665), (.026, .014, .038), flat("6b6e68"), 0, 12)
    still.tube([(-.030, -.186, .600), (0, -.190, .612), (.030, -.186, .600)], .005, flat("5d605a"), 6)
    still.lathe([(.001, .98), (.012, .955), (.030, .915), (.030, .885), (.001, .865)], flat("d9c26a", .25), 14)
    R = random.Random(2)
    for i in range(16):
        a = i * 2.4
        still.leaf((math.cos(a) * .27, math.sin(a) * .27, .02), (math.cos(a) * .36, math.sin(a) * .36, R.uniform(.05, .16)), .018, .2, ramp("47743a", "8db356"), across=3, along=5)


@find
def wind_chimes(still, sway):
    bark = flat("6f563f", shade=.35, scale=14)
    still.tube(bezier((-.42, 0, -.03), (-.50, 0, .95), (.12, 0, 1.16), 14), lambda t: .055 - .035 * t, bark, 12, rough=.22)
    still.tube(bezier((-.40, 0, .60), (-.52, .02, .78), (-.62, .04, .84), 6), lambda t: .025 - .014 * t, bark, 8, rough=.2)
    for k in range(5):
        a = k * 1.3
        c = Vector((-.62 + .02 * k, .04, .84))
        still.leaf(c, c + Vector((math.cos(a) * .10, math.sin(a) * .10, .03)), .030, .2, ramp("5b8c40", "9cc060"))
    still.blob((-.42, 0, .0), (.16, .15, .07), mossy("85887f", start=.5), .3, 14, flat=-.02)
    hang = Vector((.06, 0, 1.13))
    w = lambda p: max(0, min(1, (1.13 - p.z) / .6))
    sway.tube([hang, hang + Vector((0, 0, -.22))], .003, flat("d8c79c"), 5, sway=w)
    sway.lathe([(.001, .018), (.10, .014), (.108, 0), (.10, -.010), (.001, -.010)], flat("a57b4c", shade=.3), 20, matrix=Matrix.Translation(hang + Vector((0, 0, -.23))), sway=w)
    for i in range(6):
        a = i * TAU / 6
        p = hang + Vector((math.cos(a) * .082, math.sin(a) * .082, -.24))
        L = .20 + .035 * i
        sway.tube([p, p + Vector((0, 0, -.05))], .002, flat("d8c79c"), 4, sway=w)
        sway.lathe([(.0125, 0), (.0135, -.01), (.0135, -L), (.0095, -L), (.0095, -L + .03)], ramp(("e4c06a", "9fd0c8", "e6a48e", "b7cf86", "cdb3e0", "e9d79a")[i], "fff4d8"), 12, matrix=Matrix.Translation(p + Vector((0, 0, -.05))), sway=w)
    sway.tube([hang + Vector((0, 0, -.24)), hang + Vector((0, 0, -.60))], .002, flat("d8c79c"), 4, sway=w)
    p = hang + Vector((0, 0, -.60))
    sway.leaf(p, p + Vector((0, 0, -.16)), .05, .1, ramp("e26d5a", "f6b26b"), sway=w, normal=Vector((0, 1, 0)))


@find
def acorn_hoard(still, sway):
    n = 26
    def ring(r, z, rough=0.0):
        return [(math.cos(j * TAU / n) * r * (1 + rough * (.10 * math.sin(j * TAU / n * 5) + .05 * math.sin(j * TAU / n * 13))), math.sin(j * TAU / n) * r * (1 + rough * (.10 * math.sin(j * TAU / n * 5) + .05 * math.sin(j * TAU / n * 13))), z + (.035 * math.sin(j * 1.7) if z > .28 else 0)) for j in range(n)]
    bark, moss = flat("6a5038", shade=.4, scale=13), flat("7f9f4c", shade=.2)
    still.grid([ring(.42, -.03, 2), ring(.33, .06, 1.4), ring(.29, .18, 1), ring(.285, .33, 1), ring(.25, .345, .6), ring(.215, .33, .4)],
               lambda p, u, v: mix(bark(p, u, v), moss(p, u, v), 1.6 * noise.noise(Vector(p) * 4.5) + (.4 if p.z < .1 else 0)) if u < .7 else linear("cda672"))
    still.grid([ring(.215, .33, .4), ring(.20, .20, .3), ring(.001, .19)], ramp("8b6743", "4b3625"))
    R = random.Random(5)
    for i in range(24):
        a, r = i * 2.39996, .165 * math.sqrt(i / 24)
        if i >= 20:
            r = .42 + .05 * (i - 20)
        p = Vector((math.cos(a) * r, math.sin(a) * r, .035 if i >= 20 else .33 - 2.6 * r * r + .02 * (i % 2)))
        d = Vector((R.uniform(-1, 1), R.uniform(-1, 1), R.uniform(-.2, .8))).normalized()
        m = around((0, 0, 1), d, p) @ Matrix.Scale(1.15, 4)
        still.lathe([(.001, .050), (.006, .044), (.022, .030), (.029, .008), (.027, -.006)], ramp("d79a4a", "a8682f"), 12, matrix=m)
        still.lathe([(.033, .004), (.034, -.012), (.022, -.028), (.005, -.034), (.004, -.048), (.001, -.049)], flat("765033", shade=.4, scale=70), 12, matrix=m)


@find
def old_well(still, sway):
    R = random.Random(12)
    for row in range(4):
        for j in range(11):
            a = (j + .5 * (row % 2)) * TAU / 11
            c = Vector((math.cos(a) * .40, math.sin(a) * .40, .055 + row * .105))
            still.blob(c, (.075, .125, .060), mossy(R.choice(("9a9c95", "8b8f8c", "a9a59a")), start=.75 - .08 * (3 - row)), .16, 12, 1.4, row * 11 + j, turn=a)
    still.lathe([(.335, .455), (.312, .43), (.305, .20), (.305, -.02), (.001, -.02)], ramp("6d7069", "1f2a2c"), 28)
    still.lathe([(.001, .13), (.31, .13)], flat("2b5f6d", .12), 28)
    wood = flat("7d5f42", shade=.35, scale=13)
    for s in (-1, 1):
        still.tube([(.44 * s, 0, .05), (.44 * s, 0, 1.02)], .034, wood, 8, rough=.12)
    still.tube([(-.49, 0, .80), (.49, 0, .80)], .026, wood, 10, rough=.1)
    still.tube([(.49, 0, .80), (.56, 0, .80), (.56, 0, .70), (.62, 0, .70)], .012, flat("5a5148"), 6)
    for s in (-1, 1):
        for k in range(4):
            y0, y1 = .10 * k, .10 * (k + 1) + .035
            for i in range(6):
                x = -.56 + i * .19
                z = lambda y: 1.20 - y * .74
                c = flat(R.choice(("a4553f", "b5644a", "95493a", "bf7455")), shade=.25)
                lift = .012 * (3 - k) + .008 * (i % 2)
                still.grid([[(x, s * y0, z(y0) + .02 + lift), (x + .18, s * y0, z(y0) + .02 + lift)], [(x, s * y1, z(y1) + .02 + lift), (x + .18, s * y1, z(y1) + .02 + lift)], [(x, s * y1, z(y1) - .004 + lift), (x + .18, s * y1, z(y1) - .004 + lift)]], c, closed=False, smooth=False)
    still.tube([(.02, 0, .78), (.02, 0, .60)], .008, flat("cdb98a"), 6)
    still.lathe([(.001, .44), (.062, .44), (.080, .575), (.072, .575), (.056, .46), (.001, .46)], flat("8a6a48", shade=.35), 14, matrix=Matrix.Translation((.02, 0, 0)))
    still.tube([Vector((.02, math.cos(t * math.pi / 8) * .078, .575 + math.sin(t * math.pi / 8) * .05)) for t in range(9)], .004, flat("5a5148"), 5)


def bush(part, centre, size, leaves, R, w=None, dark="41703a", light="86b052"):
    part.blob(centre, [s * .8 for s in size], flat("35602f", shade=.3), .2, 16, sway=w)
    for i in range(leaves):
        z = 1 - 1.75 * (i + .5) / leaves
        a = i * 2.39996
        k = math.sqrt(max(0, 1 - z * z))
        d = Vector((math.cos(a) * k, math.sin(a) * k, z))
        p = Vector(centre) + Vector((d.x * size[0], d.y * size[1], d.z * size[2])) * R.uniform(.72, .95)
        out = (d + Vector((R.uniform(-.7, .7), R.uniform(-.7, .7), R.uniform(-.1, .7)))).normalized()
        t = (z + 1) / 2
        part.leaf(p, p + out * R.uniform(.075, .12), .032, .15, ramp(dark, light) if t > .4 else ramp("35602f", "5f9145"), sway=w, across=3, along=5)


@find
def berry_bush(still, sway):
    R = random.Random(23)
    w = weight(.55)
    for k in range(9):
        a = k * 2.4
        still.tube([Vector((.05 * math.cos(a), .05 * math.sin(a), -.02)), Vector((.14 * math.cos(a), .14 * math.sin(a), .13)), Vector((.25 * math.cos(a), .25 * math.sin(a), .27))], lambda t: .017 - .009 * t, flat("7a5a3c", shade=.3), 6)
    bush(sway, (0, 0, .29), (.42, .42, .27), 300, R, w, dark="4a7d3c", light="9cc463")


@find
def campfire(still, sway):
    R = random.Random(31)
    for i in range(11):
        a = i * TAU / 11
        s = R.uniform(.085, .12)
        still.blob((math.cos(a) * .40, math.sin(a) * .40, s * .45), (s * 1.15, s, s * .8), flat(("8d8a82", "9d978b", "7d7b77")[i % 3], shade=.35), .22, 10)
    still.lathe([(.001, .030), (.20, .028), (.33, .012), (.36, -.01)], flat("3b332e", shade=.4, scale=14), 20)
    for i in range(6):
        a = i * TAU / 6 + .3
        c, s = math.cos(a), math.sin(a)
        still.tube([Vector((c * .30, s * .30, .03)), Vector((c * .15, s * .15, .19)), Vector((-c * .02, -s * .02, .35 + .02 * (i % 2)))], .034, ramp("6d4a30", "2f2723", by="u", low=.25, high=.8), 8)
    # Two logs to sit on. Blender y is minus z of the game.
    for (x, y, yaw) in ((0, 1.85, 0), (1.85 * .94, -1.85 * .34, 1.92)):
        d, n = Vector((math.cos(yaw), math.sin(yaw), 0)), Vector((-math.sin(yaw), math.cos(yaw), 0))
        m = Vector((x, y, .165))
        still.tube([m + d * (-.72 + 1.44 * k / 8) + Vector((0, 0, .008 * math.sin(k * 2.1))) for k in range(9)], .165, mossy("7b5a3e", start=.55, amount=.8), 14)
        for e in (-1, 1):
            rot = d.to_track_quat("Z", "Y").to_matrix().to_4x4() if e > 0 else (-d).to_track_quat("Z", "Y").to_matrix().to_4x4()
            still.lathe([(.001, 0), (.05, .001), (.052, .002), (.10, .001), (.102, .002), (.150, -.002), (.166, -.02)], lambda p, u, v: flat("d9b888" if int(u * 6) % 2 == 0 else "b98f5f")(p, u, v), 16, matrix=Matrix.Translation(m + d * e * .722) @ rot)
        for e in (-.42, .42):
            still.blob(m + d * e + Vector((0, 0, -.13)), (.10, .15, .06), flat("8d8a82", shade=.35), .2, 9)


@find
def lost_kite(still, sway):
    R = random.Random(9)
    w = weight(.9)
    bush(sway, (0, .06, .24), (.38, .33, .27), 210, R, w)
    top, low, left, right, mid = Vector((-.16, -.12, 1.02)), Vector((.12, -.32, .24)), Vector((-.32, -.24, .66)), Vector((.26, -.10, .80)), Vector((-.03, -.20, .74))
    for (a, b, c), colour in zip(((top, left, mid), (right, top, mid), (left, low, mid), (low, right, mid)), ("e2584a", "f3c044", "3f9bb8", "f0803f")):
        n = 5
        rows = [[a.lerp(b, j / n).lerp(c, i / n) + Vector((.02, .05, 0)) * math.sin(math.pi * i / n) for j in range(n + 1)] for i in range(n + 1)]
        sway.grid(rows, flat(colour, shade=.06), closed=False, sway=w)
    sway.tube([top, mid, low], .007, flat("b89562"), 6, sway=w)
    sway.tube([left, mid, right], .007, flat("b89562"), 6, sway=w)
    tail = [low + Vector((.04 * k + .03 * math.sin(k * 1.4), -.045 * k, -.20 * (1 - math.exp(-k * .55)))) for k in range(11)]
    sway.tube(tail, .004, flat("e9e2cf"), 5, sway=w)
    for k in (2, 4, 6, 8):
        for s in (-1, 1):
            sway.leaf(tail[k], tail[k] + Vector((.05, .055 * s, .012)), .020, .1, flat(("e2584a", "f3c044", "3f9bb8", "f0803f")[k // 2 - 1]), sway=w, across=3, along=4, shape=lambda t: .25 + t)


@find
def buzzing_hive(still, sway):
    still.lathe([(.34, -.03), (.27, .05), (.245, .16), (.25, .27), (.235, .285)], mossy("6f553b", start=.55, scale=6), 24, wobble=.18)
    still.lathe([(.235, .285), (.16, .29), (.001, .29)], ramp("b08a59", "dcbd87"), 24, wobble=.1)
    prof = []
    for i in range(41):
        t = i / 40
        r = .205 * math.sin(math.acos(max(-1, min(1, t * 1.02 - .02)))) ** .72 if t < 1 else .001
        prof.append((max(.001, r + .010 * abs(math.sin(t * math.pi * 9))), .29 + t * .37))
    straw, dark = linear("e6b75c"), linear("a8752e")
    still.lathe(prof, lambda p, u, v: mix(dark, straw, .25 + .75 * abs(math.sin(u * math.pi * 9)) + .2 * noise.noise(Vector((v * 90, u * 20, 0)))), 30)
    still.blob((0, -.196, .385), (.036, .018, .042), flat("3a2716"), 0, 14)
    for i, (x, z, s) in enumerate(((.09, .34, 1), (.11, .31, .7))):
        still.blob((x, -.205, z), (.013 * s, .008, .034 * s), flat("f5b52e", .25), 0, 10)
    R = random.Random(1)
    for i in range(9):
        a = i * 2.4
        d = Vector((math.cos(a), math.sin(a), 0))
        p = d * R.uniform(.36, .44)
        h = R.uniform(.10, .17)
        still.tube([p, p + Vector((0, 0, h))], .004, flat("5f8a3f"), 5)
        for j in range(8):
            b = j * TAU / 8
            e = Vector((math.cos(b), math.sin(b), .3)).normalized()
            still.leaf(p + Vector((0, 0, h)), p + Vector((0, 0, h)) + e * .034, .008, .1, flat("fbf6ea"), across=3, along=4)
        still.blob(p + Vector((0, 0, h + .004)), (.010, .010, .007), flat("f3c33c"), 0, 8)


@find
def highland_view(still, sway):
    wood = flat("8a6a49", shade=.32, scale=12)
    for s in (-1, 1):
        still.tube([(.36 * s, .02, -.04), (.35 * s, .02, .20)], .045, wood, 10, rough=.16)
    still.grid([[(-.50, y, z), (.50, y + .01, z)] for y, z in ((-.10, .20), (-.10, .245), (.14, .25), (.14, .205))], flat("a5815a", shade=.35, scale=9), closed=False, smooth=False)
    still.tube([(.72, .10, -.04), (.70, .10, 1.10)], .030, wood, 10, rough=.14)
    for z, a, c in ((.98, .35, "c79a63"), (.80, 2.5, "b98a55")):
        m = Matrix.Translation((.70, .10, z)) @ Matrix.Rotation(a, 4, "Z")
        outline = ((-.06, -.055), (.26, -.055), (.34, 0), (.26, .055), (-.06, .055))
        still.grid([[(x, y, h) for x, h in outline] for y in (-.036, -.060)], flat(c, shade=.25), caps=(True, True), matrix=m, smooth=False)
    flag = [[Vector((.70 - .26 * i / 8, .10 + .025 * math.sin(i * .9), 1.09 - .15 * j * (1 - .45 * i / 8) - .03 * i / 8)) for j in (0, 1)] for i in range(9)]
    sway.grid(flag, flat("e4694f", shade=.05), closed=False, sway=lambda p: max(0, (.70 - p.x) * 3))
    for i in range(6):
        a = i * 2.4
        still.blob((math.cos(a) * .55, math.sin(a) * .35 + .05, .01), (.075, .06, .045), mossy("8f918b", start=.6), .3, 10, seed=i, flat=-.02)


@find
def lake_lilies(still, sway):
    for i, (x, y, r) in enumerate(((0, 0, .36), (.62, .18, .28), (.24, -.60, .31), (-.55, -.34, .24), (-.42, .48, .27), (.34, .66, .20))):
        lily_pad(still, (x, y, 0), r, i * 1.7, ("5e9150", "6a9a55", "4f8748")[i % 3])
    lotus(still, (0, .02, .02), .22, "ef8fb3")
    lotus(still, (-.42, .48, .02), .15, "f3b9cf")
    lotus(still, (.24, -.60, .02), .12, "fbe3ea")


@find
def big_footprints(still, sway):
    dark, rim = linear("4b3c2c"), linear("8b7350")
    for i in range(4):
        m = Matrix.Translation((.17 * (1 if i % 2 else -1), -.66 + .44 * i, 0)) @ Matrix.Rotation(.12 * (1 if i % 2 else -1), 4, "Z")
        for (x, y, rx, ry) in ((0, 0, .125, .155), (-.095, .185, .036, .050), (0, .215, .040, .054), (.095, .185, .036, .050)):
            rows = [[(x + math.cos(j * TAU / 18) * rx * k, y + math.sin(j * TAU / 18) * ry * k, z) for j in range(18)] for k, z in ((1.28, -.004), (1.10, .018), (.94, .010), (.60, .007), (.001, .006))]
            still.grid(rows, lambda p, u, v: mix(rim, dark, u * 3 - .4), matrix=m)


@find
def lantern_plant(still, sway):
    R = random.Random(31)
    w = weight(.6)
    for i in range(5):
        a = i * TAU / 5 + .4
        d = Vector((math.cos(a), math.sin(a), 0))
        h = R.uniform(.46, .64)
        line = bezier(d * .04, d * .06 + Vector((0, 0, h * 1.1)), d * .28 + Vector((0, 0, h)), 12)
        sway.tube(line, lambda t: .010 - .005 * t, ramp("4c7437", "93ad58"), 7, sway=w)
        for k in range(3):
            at = line[11 - k * 3]
            p = at + Vector((0, 0, -.045))
            sway.tube([at, p], .003, flat("93ad58"), 5, sway=w)
            s = R.uniform(.85, 1.1) * (1 - .12 * k)
            m = Matrix.Translation(p) @ Matrix.Rotation(R.uniform(0, 6), 4, "Z") @ Matrix.Scale(-s, 4)
            sway.lathe([(.003, 0), (.026, .008), (.043, .030), (.045, .050), (.034, .074), (.014, .096), (.001, .108)], ramp("ffb03a", "e8542a", glow_a=.75, glow_b=.35), 20, matrix=m, sway=w, scallop=(5, 0), wobble=.04)
        for k in (4, 6, 8):
            for s in (-1, 1):
                side = d.cross(Vector((0, 0, 1))) * s
                sway.leaf(line[k], line[k] + (side + d * .3).normalized() * .13 + Vector((0, 0, .02)), .042, .2, ramp("3c6b34", "7ba64b"), sway=w)


@find
def bottle_message(still, sway):
    still.blob((0, .02, .0), (.46, .34, .05), flat("d9c79a", shade=.15), .2, 24, 1.6, 2, flat=-.02)
    m = Matrix.Translation((-.16, 0, .095)) @ Matrix.Rotation(1.36, 4, "Y") @ Matrix.Rotation(.3, 4, "X")
    glass = ramp("4f9f8a", "a5e0cc", glow_a=.10, glow_b=.18, shade=.02)
    still.lathe([(.001, 0), (.075, .002), (.084, .02), (.084, .055)], glass, 24, matrix=m)
    still.lathe([(.084, .19), (.080, .215), (.045, .265), (.030, .290), (.030, .345), (.038, .350), (.038, .365), (.028, .366)], glass, 24, matrix=m)
    for j in range(6):
        a = j * TAU / 6
        still.grid([[(math.cos(a + k * .07) * .084, math.sin(a + k * .07) * .084, z) for k in (-1, 0, 1)] for z in (.055, .19)], glass, closed=False, matrix=m)
    still.lathe([(.001, .40), (.026, .398), (.024, .335), (.001, .335)], flat("b98d5c", shade=.3), 14, matrix=m)
    still.lathe([(.001, .03), (.040, .03), (.040, .21), (.001, .21)], ramp("f7ecd0", "e8d7ae"), 16, matrix=m)
    still.lathe([(.0415, .11), (.0425, .112), (.0425, .128), (.0415, .13)], flat("d2473f"), 16, matrix=m)
    for i in range(5):
        a = i * TAU / 5
        c = Vector((.27, -.13, .055))
        d = Vector((math.cos(a), math.sin(a), 0))
        still.leaf(c - d * .01, c + d * .105, .036, .12, ramp("f08a5d", "f7b27a"), cup=-.4, shape=lambda t: 1 - .88 * t)
    for i, (x, y, s) in enumerate(((-.05, -.24, .05), (.30, .16, .045), (.05, .24, .035))):
        rows = [[(x + math.cos(-.2 + 3.5 * j / 14) * s * k * (1 + .05 * math.cos(j * 3.1)), y + math.sin(-.2 + 3.5 * j / 14) * s * k * (1 + .05 * math.cos(j * 3.1)), .05 + .022 * (1 - k * k)) for j in range(15)] for k in (.02, .5, 1)]
        still.grid(rows, ramp("f5d9cf", ("e6a493", "c9b2d8", "f0c48b")[i]), closed=False)


def build():
    made = {}
    for name, f in FINDS.items():
        still, sway = Part(name), Part(name + "_sway")
        f(still, sway)
        made[name] = [p.done() for p in (still, sway) if len(p.bm.faces)]
    return made


made = build()
print("FACES", {k: sum(len(o.data.polygons) for o in v) for k, v in made.items()})
bpy.ops.export_scene.gltf(filepath=ARGS[0], export_format="GLB", export_apply=True, export_yup=True, export_animations=False, export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_tangents=False)

if len(ARGS) > 1:
    os.makedirs(ARGS[1], exist_ok=True)
    s = bpy.context.scene
    s.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in s.render.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
    s.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("w"); s.world = world; world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.62, .76, .92, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = .75
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3; sun.rotation_euler = (.7, .25, .6); s.collection.objects.link(sun)
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -.002)); g = bpy.data.materials.new("g"); g.use_nodes = True
    g.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.13, .24, .07, 1); bpy.context.object.data.materials.append(g)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); s.collection.objects.link(cam); s.camera = cam; cam.data.lens = 50
    names = list(made)
    for i, name in enumerate(names):
        for ob in made[name]:
            ob.location = (i % 6 * 2.4, -(i // 6) * 2.6, 0)
    s.render.resolution_x, s.render.resolution_y = 460, 400
    for i, name in enumerate(names):
        top = max((ob.matrix_world @ Vector(c)).z for ob in made[name] for c in ob.bound_box)
        size = max(max(ob.dimensions) for ob in made[name])
        at = Vector((i % 6 * 2.4, -(i // 6) * 2.6, top * .45))
        cam.location = at + Vector((.35, -1, .55)).normalized() * (size * 1.75 + .25)
        cam.rotation_euler = (at - cam.location).to_track_quat("-Z", "Y").to_euler()
        s.render.filepath = os.path.join(ARGS[1], name + ".png")
        bpy.ops.render.render(write_still=True)
