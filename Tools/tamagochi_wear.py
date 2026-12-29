# Shoes and hats for the shop: own designs, one mesh each, coloured by vertex colours.
# blender -b --factory-startup -P Tools/tamagochi_wear.py -- Assets/wear.glb
# Shoes are made for the LEFT foot (outside = +X), in the foot's own space: sole at y=-.030, toe at +z. Hats sit in the head's space.
import bpy, bmesh, sys, math
from mathutils import Vector, Matrix, noise
TAU = math.tau
def srgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(((v + .055) / 1.055) ** 2.4 if v > .04045 else v / 12.92 for v in c) + (1,)
class Piece:
    def __init__(s, name):
        s.name = name; s.bm = bmesh.new(); s.col = s.bm.loops.layers.float_color.new("Color")
    # y is up here (as in the game); converted when written.
    def grid(s, rows, colour, closed=True, caps=(True, True), smooth=True):
        bm = s.bm; vs = [[bm.verts.new(p) for p in r] for r in rows]; n = len(rows[0]); faces = []
        for i in range(len(rows) - 1):
            for j in range(n if closed else n - 1):
                k = (j + 1) % n
                try: f = bm.faces.new((vs[i][j], vs[i][k], vs[i + 1][k], vs[i + 1][j]))
                except ValueError: continue
                faces.append((f, i))
        for end, at in ((0, caps[0]), (-1, caps[1])):
            if at:
                f = bm.faces.new(vs[end] if end else vs[end][::-1]); faces.append((f, 0 if end == 0 else len(rows) - 1))
        for f, i in faces:
            f.smooth = smooth
            for l in f.loops:
                l[s.col] = srgb(colour(l.vert.co, i / max(1, len(rows) - 1)) if callable(colour) else colour)
        return vs
    # rings: (y, half width x, half length z, shift z)
    def oval(s, rings, colour, n=28, power=2.0, x=0, caps=(True, True)):
        rows = []
        for y, a, b, z in rings:
            row = []
            for j in range(n):
                t = j / n * TAU; c, d = math.cos(t), math.sin(t)
                row.append(Vector((x + a * math.copysign(abs(c) ** (2 / power), c), y, z + b * math.copysign(abs(d) ** (2 / power), d))))
            rows.append(row)
        return s.grid(rows, colour, caps=caps)
    def tube(s, pts, r, colour, n=10, closed=False):
        pts = [Vector(p) for p in pts]; rows = []; m = len(pts)
        for i, p in enumerate(pts):
            d = (pts[(i + 1) % m] - pts[i - 1]) if closed else pts[min(m - 1, i + 1)] - pts[max(0, i - 1)]
            d.normalize(); u = d.cross(Vector((0, 1, 0)) if abs(d.y) < .9 else Vector((1, 0, 0))).normalized(); v = d.cross(u)
            q = r(i / (m - 1)) if callable(r) else r
            rows.append([p + (u * math.cos(k / n * TAU) + v * math.sin(k / n * TAU)) * q for k in range(n)])
        if closed: rows.append(rows[0])
        return s.grid(rows, colour, caps=(not closed, not closed))
    def ball(s, c, r, colour, n=18, squash=(1, 1, 1), bump=0):
        c = Vector(c); rows = []
        for i in range(1, n // 2):
            a = i / (n // 2) * math.pi
            row = []
            for j in range(n):
                t = j / n * TAU; d = Vector((math.sin(a) * math.cos(t), -math.cos(a), math.sin(a) * math.sin(t)))
                q = r * (1 + bump * noise.noise(d * 6)); row.append(c + Vector((d.x * squash[0], d.y * squash[1], d.z * squash[2])) * q)
            rows.append(row)
        return s.grid(rows, colour)
    def done(s):
        bmesh.ops.remove_doubles(s.bm, verts=s.bm.verts, dist=.00002)
        bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces)
        for v in s.bm.verts: v.co = Vector((v.co.x, -v.co.z, v.co.y))
        me = bpy.data.meshes.new(s.name); s.bm.to_mesh(me); s.bm.free()
        me.color_attributes.active_color_index = 0; me.color_attributes.render_color_index = 0
        m = bpy.data.materials.get("Wear") or bpy.data.materials.new("Wear"); m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = .82
        if not m.node_tree.nodes.get("vc"):
            a = m.node_tree.nodes.new("ShaderNodeVertexColor"); a.name = "vc"; a.layer_name = "Color"; m.node_tree.links.new(a.outputs[0], b.inputs[0])
        me.materials.append(m); o = bpy.data.objects.new(s.name, me); bpy.context.collection.objects.link(o)

# The foot: x -.052..+.043 (mirrored for the other), y -.030..+.014, z -.037..+.094; the shoe closes round it.
def sole(p, a=.058, b=.076, z=.028, y0=-.036, y1=-.018, colour="f4f1ea", power=2.5):
    p.oval([(y0, a * .95, b * .96, z), (y0 + .003, a, b, z), (y1, a, b, z), (y1 + .002, a * .97, b * .975, z)], colour, 32, power)
def upper(p, top, colour, a=.055, b=.073, z=.027, y0=-.018, close=.62, back=-.010, power=2.35, steps=9):
    rings = []
    for i in range(steps + 1):
        t = i / steps; e = math.sin(t * math.pi / 2); k = 1 - (1 - close) * (1 - math.cos(t * math.pi / 2))
        rings.append((y0 + (top - y0) * e, a * k, b * k, z + (back - z) * (1 - math.cos(t * math.pi / 2))))
    p.oval(rings, colour, 32, power); return rings[-1]
def cuff(p, y, a, b, z, r, colour):
    p.tube([(a * math.cos(i / 28 * TAU), y, z + b * math.sin(i / 28 * TAU)) for i in range(28)], r, colour, 10, True)

def sneakers():
    p = Piece("Sneakers"); sole(p)
    t = upper(p, .026, lambda c, k: "f7f5ef" if c.z > .070 else "2f8f8b")
    cuff(p, .026, t[1], t[2], t[3], .0075, "f3c64a")
    for i, z in enumerate((.036, .050, .063)):
        y = .0245 - .010 * i; p.tube([(-.022 + .003 * i, y - .003, z), (0, y + .003, z + .001), (.022 - .003 * i, y - .003, z)], .0028, "fffdf6", 8)
    p.tube([(-.055, -.024, -.035), (-.058, -.024, .02), (-.050, -.024, .075)], .003, "f3c64a", 8); p.done()
def boots():
    p = Piece("RainBoots"); sole(p, colour="7a5a1f")
    upper(p, .022, "f2bd2c", close=.70)
    p.oval([(.004, .041, .046, -.004), (.020, .040, .043, -.008), (.036, .042, .044, -.009), (.050, .044, .046, -.009)], "f2bd2c", 32, caps=(False, False))
    cuff(p, .050, .044, .046, -.009, .0062, "fff3cf"); cuff(p, -.012, .055, .073, .027, .0035, "c98f17")
    p.ball((.0, .000, .098), .008, "fff3cf", 10, (1.6, 1, .4)); p.done()
def sandals():
    p = Piece("Sandals"); sole(p, .056, .074, y0=-.036, y1=-.027, colour="b98552"); sole(p, .054, .072, y0=-.027, y1=-.022, colour="e8c793")
    for z, w in ((.050, .0535), (.012, .0545)):
        p.tube([(w * math.cos(a), -.022 + .043 * math.sin(a), z + .004 * math.sin(a)) for a in [i / 16 * math.pi for i in range(17)]], .0062, "c65a4b", 10)
    p.ball((0, .024, .052), .011, "f6d26b", 14, (1, .6, 1))
    for i in range(6):
        a = i / 6 * TAU; p.ball((.013 * math.cos(a), .022, .052 + .013 * math.sin(a)), .0085, "fdf6ee", 10, (1, .55, 1))
    p.done()
def slippers():
    p = Piece("BunnySlippers"); sole(p, .060, .078, y0=-.036, y1=-.026, colour="d9c9d8")
    t = upper(p, .024, "f6eef2", .058, .076, close=.66); cuff(p, .024, t[1], t[2], t[3], .010, "ffffff")
    for s in (-1, 1):
        p.tube([(s * .016, .010, .062), (s * .021, .030, .055), (s * .025, .046, .044), (s * .026, .055, .034)], lambda k: .0085 * (1 - .55 * abs(k - .4) * 1.4), "f6eef2", 10)
        p.tube([(s * .017, .018, .0665), (s * .0215, .033, .060), (s * .025, .045, .050)], .0042, "f2a9bd", 8)
        p.ball((s * .017, -.002, .097), .0050, "3a2f3a", 10)
    p.ball((0, -.010, .104), .0055, "e88aa4", 10); p.done()
def snow():
    p = Piece("SnowBoots"); sole(p, .061, .079, colour="4b3a31", y0=-.038)
    upper(p, .024, "8a5a3c", .058, .076, close=.72)
    p.oval([(.004, .043, .048, -.004), (.030, .043, .046, -.008), (.046, .045, .047, -.009)], "9c6a48", 32, caps=(False, False))
    for i in range(18):
        a = i / 18 * TAU; p.ball((.045 * math.cos(a), .050, -.009 + .047 * math.sin(a)), .0125, "f7f3ea", 9, bump=.5)
    p.tube([(-.030, .010, .056), (0, .020, .062), (.030, .010, .056)], .0042, "c9503f", 8); p.done()

# The head: x +-.162, y .152..409, z -.14...139, widest at y about .25. Hats rest above y .36.
def head_r(y):
    t = (y - .2805) / .1285; return max(0, 1 - t * t) ** .5
def cap_rings(y0, y1, grow, n=9, lift=0):
    out = []
    for i in range(n + 1):
        t = i / n; y = y0 + (y1 - y0) * math.sin(t * math.pi / 2); k = max(.02, math.cos(t * math.pi / 2)); a0 = .162 * head_r(y0) + grow; b0 = .1395 * head_r(y0) + grow
        out.append((y, a0 * k ** .75, b0 * k ** .75, 0))
    return out
def straw():
    p = Piece("StrawHat"); straw = lambda c, k: "e9c983" if int(c.y * 420 + math.hypot(c.x, c.z) * 260) % 2 else "dcb566"
    p.oval([(.336, .235, .215, 0), (.342, .240, .220, 0), (.352, .200, .180, 0), (.356, .130, .112, 0)], straw, 48)
    p.oval([(.350, .134, .116, 0), (.385, .128, .110, 0), (.420, .118, .100, 0), (.436, .098, .082, 0), (.441, .05, .04, 0)], straw, 48)
    p.oval([(.354, .138, .120, 0), (.358, .1385, .1205, 0), (.376, .1335, .1155, 0), (.379, .131, .113, 0)], "c65a4b", 48)
    p.ball((.100, .372, .078), .020, "f6d26b", 14)
    for i in range(7):
        a = i / 7 * TAU; p.ball((.100 + .026 * math.cos(a) * .62, .372 + .026 * math.sin(a), .083 - .026 * math.cos(a) * .7), .015, "fdf6ee", 10)
    p.done()
def beanie():
    p = Piece("Beanie"); knit = lambda c, k: ("4c79b8" if int(math.atan2(c.z, c.x) / TAU * 40) % 2 else "3f69a5") if c.y < .398 or c.y > .418 else "f4efe2"
    p.oval([(.322, .160, .138, 0)] + [(y, a, b, z) for y, a, b, z in cap_rings(.330, .447, .010, 12)], knit, 80)
    p.oval([(.314, .163, .141, 0), (.317, .170, .148, 0), (.330, .172, .150, 0), (.343, .168, .146, 0), (.346, .160, .138, 0)], lambda c, k: "f4efe2" if int(math.atan2(c.z, c.x) / TAU * 56) % 2 else "ddd5c2", 112)
    p.ball((0, .462, 0), .034, "f4efe2", 22, bump=.55); p.done()
def leaf():
    p = Piece("LeafHat"); rows = []
    for i in range(15):
        r = i / 14; row = []
        for j in range(56):
            a = j / 56 * TAU; notch = 1 - .62 * math.exp(-((math.remainder(a + math.pi / 2, TAU)) / .16) ** 2) * r
            R = .205 * r * notch * (1 + .03 * math.sin(a * 9)); row.append(Vector((R * math.cos(a), .428 - .30 * (R ** 1.45) * 2.2 + .007 * math.cos(a * 9) * r, R * math.sin(a) * .93)))
        rows.append(row)
    green = lambda c, k: "a9cf6d" if abs(math.sin(math.atan2(c.z, c.x) * 4.5)) < .12 else ("6fa24a" if k > .1 else "8dbb5c")
    p.grid(rows, green, caps=(False, False)); p.grid([[v - Vector((0, .006, 0)) for v in r] for r in rows], "557f3a", caps=(False, False))
    p.tube([(0, .424, 0), (.006, .450, -.004), (.020, .474, -.012), (.042, .486, -.018)], lambda k: .0075 - .003 * k, "7fae52", 10)
    p.ball((-.085, .415, .070), .013, "d8eef8", 14, (1, .7, 1)); p.done()
def crown():
    p = Piece("FlowerCrown"); y = .352; a, b = .162 * head_r(y) + .012, .1395 * head_r(y) + .012
    p.tube([(a * math.cos(i / 40 * TAU), y + .004 * math.sin(i * 1.9), b * math.sin(i / 40 * TAU)) for i in range(40)], .008, "6b9a49", 9, True)
    for i in range(13):
        t = i / 13 * TAU + .24; c = Vector((a * 1.03 * math.cos(t), y + .006, b * 1.03 * math.sin(t))); out = Vector((math.cos(t), .35, math.sin(t))).normalized()
        col = ("f4a9bf", "fdf6ee", "b9a0e6")[i % 3]; u = out.cross(Vector((0, 1, 0))).normalized(); v = out.cross(u); r = (.0175, .014, .016)[i % 3]
        for k in range(5): p.ball(c + (u * math.cos(k / 5 * TAU) + v * math.sin(k / 5 * TAU)) * r, r * .72, col, 9)
        p.ball(c + out * r * .45, r * .55, "f6c945", 9)
    for i in range(13):
        t = i / 13 * TAU; p.ball((a * 1.06 * math.cos(t), y - .005, b * 1.06 * math.sin(t)), .011, "7fae52", 8, (1, .45, 1))
    p.done()
def explorer():
    p = Piece("ExplorerHat"); c = "9a7a4f"; rows = []
    for y, a, b, _ in ((.346, .128, .110, 0), (.343, .19, .17, 0), (.346, .218, .200, 0), (.351, .216, .198, 0), (.352, .128, .110, 0)):
        rows.append([Vector((a * math.cos(j / 56 * TAU), y + (.050 * abs(math.cos(j / 56 * TAU)) ** 3 if a > .15 else 0), b * math.sin(j / 56 * TAU))) for j in range(56)])
    p.grid(rows, c, caps=(False, False))
    crown = []
    for y, a, b, d in ((.346, .136, .118, 0), (.375, .131, .113, 0), (.405, .122, .104, 0), (.428, .108, .092, 0), (.436, .090, .076, .006), (.434, .05, .045, .012), (.432, .01, .01, .014)):
        crown.append([Vector((a * math.cos(j / 56 * TAU), y - d * (1 - abs(math.cos(j / 56 * TAU))), b * math.sin(j / 56 * TAU))) for j in range(56)])
    p.grid(crown, "a88758", caps=(False, True))
    p.oval([(.353, .1375, .1195, 0), (.356, .139, .121, 0), (.370, .1355, .1175, 0), (.373, .133, .115, 0)], "3f6b5e", 48)
    p.tube([(.135, .362, .020), (.158, .392, -.004), (.166, .430, -.030), (.156, .462, -.056)], lambda k: .010 * math.sin(math.pi * (.15 + .8 * k)), "e8f1ef", 8); p.done()
def party():
    p = Piece("PartyHat"); rows = []
    for i in range(25):
        t = i / 24; r = .078 * (1 - t) + .003; rows.append([Vector((r * math.cos(j / 36 * TAU), .388 + .150 * t, r * math.sin(j / 36 * TAU))) for j in range(36)])
    p.grid(rows, lambda c, k: ("ef6f6c", "f8d35e", "5ab7c4", "fdf6ee")[int(k * 8 + math.atan2(c.z, c.x) / TAU * 4) % 4])
    for i in range(20):
        a = i / 20 * TAU; p.ball((.079 * math.cos(a), .390, .079 * math.sin(a)), .011, "fdf6ee", 9, bump=.4)
    p.ball((0, .545, 0), .020, "f8d35e", 16, bump=.6); p.done()

bpy.ops.wm.read_factory_settings(use_empty=True)
for f in (sneakers, boots, sandals, slippers, snow, straw, beanie, leaf, crown, explorer, party): f()
for o in bpy.data.objects: print("WEAR", o.name, len(o.data.vertices), len(o.data.polygons))
out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", export_yup=True, export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_animations=False)
