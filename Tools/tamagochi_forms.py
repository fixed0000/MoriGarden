# Heads of the grown Pets and the lights over them: own designs grown out of the head of Pelmeshek.
# blender -b --factory-startup -P Tools/tamagochi_forms.py -- Assets/pelmeshek.glb Assets/tamagochi-forms.glb
# Every head is the child's head (the face stays where it is) with a crest melted into it: one smooth closed surface.
# UV.x: the mark on the forehead of the Neutral Chaos form, as a distance (.5 is its edge, so the edge is sharp in the picture
# however coarse the mesh is), UV.y: the way along the crest, 0 on the head, 1 at the tip.
import sys, json, struct, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
source, target = sys.argv[sys.argv.index("--") + 1:][:2]
H = .0100  # size of a cell of the grid

data = open(source, "rb").read(); n = struct.unpack("<I", data[12:16])[0]; doc = json.loads(data[20:20 + n]); blob = data[28 + n:]
def accessor(i):
    a = doc["accessors"][i]; v = doc["bufferViews"][a["bufferView"]]; o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    kind = {5126: "<f4", 5123: "<u2", 5125: "<u4"}[a["componentType"]]; w = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
    return np.frombuffer(blob, kind, a["count"] * w, o).reshape(-1, w)
head = next(x for x in doc["nodes"] if x["name"] == "Head_1"); prim = doc["meshes"][head["mesh"]]["primitives"][0]
P = accessor(prim["attributes"]["POSITION"]).astype(float); N = accessor(prim["attributes"]["NORMAL"]).astype(float); T = accessor(prim["indices"]).reshape(-1, 3).astype(int)
tree = BVHTree.FromPolygons([Vector(p) for p in P], [tuple(t) for t in T])

def skull(points):
    """Signed distance to the child's head and its smooth normal at the nearest place."""
    d = np.empty(len(points)); m = np.empty((len(points), 3))
    for i, p in enumerate(points):
        at, flat, face, dist = tree.find_nearest(Vector(p)); a, b, c = P[T[face]]; q = np.array(at)
        v0, v1, v2 = b - a, c - a, q - a; d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
        den = d00 * d11 - d01 * d01; v = (d11 * d20 - d01 * d21) / den; w = (d00 * d21 - d01 * d20) / den
        normal = N[T[face]].T @ np.array([1 - v - w, v, w]); normal /= np.linalg.norm(normal)
        d[i] = dist if (p - q) @ normal >= 0 else -dist; m[i] = normal
    return d, m

def curve(points, n=44):
    """A smooth line through control points (Bezier of any order)."""
    pts = np.array(points, float); t = np.linspace(0, 1, n)[:, None]; k = len(pts) - 1
    return sum(math.comb(k, i) * t ** i * (1 - t) ** (k - i) * pts[i] for i in range(k + 1))

class Lock:
    """One part of a crest: a line, its thickness along it, how flat it is and which way its flat side looks."""
    def __init__(s, points, radii, flat=1, face=(0, 0, 1), blend=.03, both=True, start=.25):
        s.line = curve(points); u = np.linspace(0, 1, len(s.line)); s.r = np.interp(u, np.linspace(0, 1, len(radii)), radii)
        s.flat = flat; s.face = np.array(face, float) / np.linalg.norm(face); s.blend = blend; s.both = both; s.start = start
    def field(s, q):
        q = q.copy()
        if s.both: q[:, 0] = np.abs(q[:, 0])
        best = np.full(len(q), 9.); along = np.zeros(len(q))
        for i in range(len(s.line) - 1):
            a, b = s.line[i], s.line[i + 1]; ab = b - a; t = np.clip(((q - a) @ ab) / (ab @ ab), 0, 1); off = q - a - t[:, None] * ab
            side = s.face - ab * (s.face @ ab) / (ab @ ab); side /= np.linalg.norm(side)  # flat across the line, never along it
            deep = off @ side; dist = np.sqrt(np.maximum(0, (off ** 2).sum(1) + (s.flat ** 2 - 1) * deep ** 2)) - (s.r[i] * (1 - t) + s.r[i + 1] * t)
            closer = dist < best; best = np.where(closer, dist, best); along = np.where(closer, (i + t) / (len(s.line) - 1), along)
        return best, along

def melt(points, d, locks):
    tip = np.zeros(len(points))
    for lock in locks:
        e, along = lock.field(points); k = lock.blend; h = np.clip(.5 + .5 * (d - e) / k, 0, 1)
        d = d * (1 - h) + e * h - k * h * (1 - h)
        share = np.clip((along - lock.start) / (1 - lock.start), 0, 1); tip = tip * (1 - h) + share * h
    return d, tip

LO = np.array([-.42, .10, -.42]); HI = np.array([.42, .68, .20]); SIZE = np.ceil((HI - LO) / H).astype(int) + 1
grid = np.stack(np.meshgrid(*[LO[i] + H * np.arange(SIZE[i]) for i in range(3)], indexing="ij"), -1).reshape(-1, 3)
# Away from the head only the distance to its box matters.
C = (P.max(0) + P.min(0)) / 2; R = (P.max(0) - P.min(0)) / 2
far = np.linalg.norm(np.maximum(np.abs(grid - C) - R, 0), axis=1); near = far < .035
base = far.copy(); base[near], _ = skull(grid[near])

def surface(values, points_of):
    """Surface nets: one vertex in every cell the surface passes, one quad for every crossed edge."""
    f = values.reshape(SIZE); inside = f < 0; cells = np.array(SIZE) - 1
    total = np.zeros(cells); acc = np.zeros((*cells, 3)); corner = [np.array(c) for c in np.ndindex(2, 2, 2)]
    def part(c): return tuple(slice(c[i], c[i] + cells[i]) for i in range(3))
    for a in corner:
        for axis in range(3):
            if a[axis]: continue
            b = a.copy(); b[axis] = 1; fa, fb = f[part(a)], f[part(b)]; cross = (fa < 0) != (fb < 0)
            t = np.where(cross, fa / np.where(cross, fa - fb, 1), 0); at = np.zeros((*cells, 3)); at += a; at[..., axis] += t
            acc += at * cross[..., None]; total += cross
    used = total > 0; index = -np.ones(cells, int); index[used] = np.arange(used.sum())
    place = acc[used] / total[used][:, None] + np.argwhere(used); verts = LO + place * H; faces = []
    for axis in range(3):
        u, v = (axis + 1) % 3, (axis + 2) % 3; e0 = [slice(1, -1)] * 3; e0[axis] = slice(0, -1); e1 = list(e0); e1[axis] = slice(1, None)
        a, b = inside[tuple(e0)], inside[tuple(e1)]; at = np.argwhere(a != b)
        if not len(at): continue
        flip = a[a != b]; at = at + np.array([0 if i == axis else 1 for i in range(3)]); du = np.eye(3, dtype=int)[u]; dv = np.eye(3, dtype=int)[v]
        g = lambda p: index[p[:, 0], p[:, 1], p[:, 2]]
        q = np.stack([g(at - du - dv), g(at - dv), g(at), g(at - du)], 1); q[~flip] = q[~flip][:, ::-1]; faces.append(q)
    quads = np.concatenate(faces); return verts, np.concatenate([quads[:, [0, 1, 2]], quads[:, [0, 2, 3]]])

def build(locks):
    values, _ = melt(grid, base, locks); verts, tris = surface(values, None)
    for _ in range(2):  # onto the exact surface
        d, m = skull(verts); v, _ = melt(verts, d, locks); e = .0006
        g = np.stack([melt(verts + np.eye(3)[i] * e, d + m[:, i] * e, locks)[0] - melt(verts - np.eye(3)[i] * e, d - m[:, i] * e, locks)[0] for i in range(3)], 1) / (2 * e)
        verts = verts - g * (v / np.maximum(.3, (g ** 2).sum(1)))[:, None].clip(-H, H)
    d, m = skull(verts); g = np.stack([melt(verts + np.eye(3)[i] * e, d + m[:, i] * e, locks)[0] - melt(verts - np.eye(3)[i] * e, d - m[:, i] * e, locks)[0] for i in range(3)], 1)
    _, tip = melt(verts, d, locks); return verts, g / np.linalg.norm(g, axis=1)[:, None], np.stack([np.zeros(len(verts)), tip], 1), tris

# ---- The crests. x is sideways (both sides alike), y up, z forward; the head reaches from .15 to .41 and .14 back. ----
def crest(kind, mood):
    """mood: Light = round tips that rise, Dark = long sharp tips, Neutral = between them."""
    end = {"Light": 2.0, "Neutral": 1.0, "Dark": .6}[mood]; rise = {"Light": .035, "Neutral": 0, "Dark": -.012}[mood]; far = {"Light": .94, "Neutral": 1, "Dark": 1.16}[mood]
    def lock(points, radii, **more):
        p = np.array(points, float); p = p[0] + (p - p[0]) * far
        for i in range(1, len(p)): p[i, 1] += rise * (i / (len(p) - 1)) ** 2
        r = list(radii); r[-1] *= end; return Lock(p, r, **more)
    if kind == "Normal":  # a sprout curling back over the crown
        locks = [lock([(0, .35, -.08), (0, .46, -.09), (0, .475, -.18), (0, .40, -.20)], [.056, .038, .027, .013], both=False, blend=.045)]
        if mood == "Light": locks.append(lock([(.10, .33, -.06), (.17, .37, -.10), (.19, .35, -.14)], [.045, .032, .013]))
        if mood == "Dark": locks.append(lock([(.09, .36, -.03), (.13, .43, -.05), (.17, .44, -.09)], [.042, .026, .012]))
        return locks
    if kind == "Swim":  # a wave running back from the head, a fin at each cheek
        return [lock([(0, .31, -.05), (0, .40, -.20), (0, .24, -.27), (0, .27, -.36)], [.105, .085, .055, .014], both=False, blend=.05, flat=1.15, face=(0, 1, .3)),
                lock([(.12, .27, -.03), (.20, .30, -.07), (.25, .22, -.12)], [.052, .046, .013], flat=1.8, face=(-.45, 0, 1), blend=.035)]
    if kind == "Fly":  # two long feathers spread to the sides
        return [lock([(.08, .34, -.02), (.19, .44, -.05), (.27, .37, -.12), (.37, .43, -.17)], [.062, .056, .040, .012], flat=1.7, face=(.1, .5, 1), blend=.045),
                lock([(.11, .28, -.06), (.20, .30, -.11), (.26, .26, -.17)], [.044, .034, .012], flat=1.7, face=(.1, .5, 1), blend=.035)]
    if kind == "Run":  # blades swept back by the wind
        return [lock([(0, .35, -.03), (0, .45, -.14), (0, .43, -.30)], [.066, .052, .011], both=False, blend=.04),
                lock([(.08, .31, -.05), (.15, .36, -.15), (.18, .34, -.28)], [.064, .046, .011], blend=.035),
                lock([(.08, .23, -.06), (.13, .23, -.14), (.17, .20, -.22)], [.052, .034, .011], blend=.035)]
    if kind == "Power":  # stout horns and a heavy nape
        return [lock([(.09, .34, -.02), (.19, .39, -.03), (.215, .47, -.01)], [.068, .056, .022], blend=.035),
                lock([(0, .30, -.08), (0, .27, -.17), (0, .20, -.20)], [.095, .070, .030], both=False, blend=.05, start=.55)]
def chaos(mood):
    if mood == "Light":  # an opening blossom: two broad petals up, two small ones down, one behind
        return [Lock([(.07, .32, -.04), (.17, .42, -.05), (.27, .46, -.07), (.25, .59, -.09)], [.050, .078, .066, .013], flat=1.8, face=(0, .15, 1), blend=.045),
                Lock([(.12, .25, -.05), (.21, .27, -.09), (.27, .19, -.12), (.25, .13, -.12)], [.045, .046, .038, .015], flat=1.6, face=(-.3, 0, 1), blend=.035),
                Lock([(0, .32, -.09), (0, .47, -.13), (0, .53, -.15), (0, .60, -.17)], [.060, .092, .066, .013], both=False, flat=1.9, face=(0, .1, 1), blend=.05)]
    if mood == "Dark":  # a crescent over the head, thorns behind
        return [Lock([(.09, .33, -.03), (.33, .37, -.05), (.33, .58, -.05), (.12, .62, -.04)], [.056, .048, .034, .010], blend=.035, start=.15),
                Lock([(.09, .28, -.06), (.17, .29, -.15), (.22, .34, -.23)], [.050, .034, .010], blend=.03),
                Lock([(0, .32, -.07), (0, .33, -.18), (0, .41, -.27)], [.062, .044, .010], both=False, blend=.035)]
    # a flame blown back, with two long ribbons
    return [Lock([(0, .33, -.08), (0, .49, -.13), (0, .55, -.24), (0, .45, -.27), (0, .53, -.40)], [.080, .070, .052, .034, .011], both=False, blend=.05),
            Lock([(.11, .29, -.05), (.21, .32, -.11), (.22, .14, -.14), (.31, .13, -.20)], [.048, .042, .032, .012], flat=1.3, face=(-.6, 0, 1), blend=.035)]

# ---- The mark on the forehead of the Neutral Chaos form, a flower seen from the front: distances, less than 0 inside. ----
def mark(p):
    x, y = p[:, 0], p[:, 1] - .356; r = np.hypot(x, y)
    m = r - .025 * (1 + .26 * np.cos(5 * np.arctan2(x, y))); m = np.maximum(m, .0085 - r)  # five petals round an open middle
    return np.where(p[:, 2] > .02, m, .05)

parts = []
MOODS = ("Neutral", "Light", "Dark")
for mood in MOODS:
    for kind in ("Normal", "Swim", "Fly", "Run", "Power", "Chaos"):
        made = build(chaos(mood) if kind == "Chaos" else crest(kind, mood))
        if kind == "Chaos" and mood == "Neutral": made[2][:, 0] = np.clip(.5 - mark(made[0]) / .04, 0, 1)
        parts.append((f"Head{kind}{mood}", made))

# ---- The light over the head: a drop (made by the game), a small star, a crescent. ----
def light(field, name):
    global LO, SIZE, H
    keep = LO, SIZE, H; H = .0032; LO = np.array([-.06, -.06, -.03]); SIZE = np.array([39, 39, 20])
    g = np.stack(np.meshgrid(*[LO[i] + H * np.arange(SIZE[i]) for i in range(3)], indexing="ij"), -1).reshape(-1, 3); verts, tris = surface(field(g), None); LO, SIZE, H = keep
    e = .0004; m = np.stack([field(verts + np.eye(3)[i] * e) - field(verts - np.eye(3)[i] * e) for i in range(3)], 1); parts.append((name, (verts, m / np.linalg.norm(m, axis=1)[:, None], np.zeros((len(verts), 2)), tris)))
def star(p):
    a = np.arctan2(p[:, 0], p[:, 1]); r = np.hypot(p[:, 0], p[:, 1]); return np.sqrt((r / (1 + .30 * np.cos(5 * a))) ** 2 + (1.9 * p[:, 2]) ** 2 + 1e-9) - .034
def moon(p):
    r = np.sqrt(p[:, 0] ** 2 + p[:, 1] ** 2 + (1.7 * p[:, 2]) ** 2) - .041; cut = np.hypot(p[:, 0] - .019, p[:, 1] - .010) - .031; k = .008
    h = np.clip(.5 - .5 * (r + cut) / k, 0, 1); return r * (1 - h) - cut * h + k * h * (1 - h)
light(star, "LightStar"); light(moon, "LightMoon")

out = b""; views = []; accs = []; meshes = []; nodes = []
def put(array, kind, comp, goal):
    global out
    raw = array.tobytes(); views.append({"buffer": 0, "byteOffset": len(out), "byteLength": len(raw), "target": goal}); a = {"bufferView": len(views) - 1, "componentType": comp, "count": len(array.reshape(-1, {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[kind])), "type": kind}
    if kind == "VEC3": a["min"] = [float(x) for x in array.min(0)]; a["max"] = [float(x) for x in array.max(0)]
    accs.append(a); out += raw + b"\0" * (-len(raw) % 4); return len(accs) - 1
for name, (v, m, uv, t) in parts:
    prim = {"attributes": {"POSITION": put(v.astype("<f4"), "VEC3", 5126, 34962), "NORMAL": put(m.astype("<f4"), "VEC3", 5126, 34962), "TEXCOORD_0": put(uv.astype("<f4"), "VEC2", 5126, 34962)}, "indices": put(t.astype("<u2").reshape(-1), "SCALAR", 5123, 34963)}
    meshes.append({"name": name, "primitives": [prim]}); nodes.append({"name": name, "mesh": len(meshes) - 1}); print("FORM", name, len(v), len(t), v.min(0).round(2), v.max(0).round(2))
gltf = json.dumps({"asset": {"version": "2.0", "generator": "MoriGarden tamagochi_forms.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}], "nodes": nodes, "meshes": meshes, "accessors": accs, "bufferViews": views, "buffers": [{"byteLength": len(out)}]}, separators=(",", ":")).encode()
gltf += b" " * (-len(gltf) % 4)
open(target, "wb").write(struct.pack("<4sII", b"glTF", 2, 28 + len(gltf) + len(out)) + struct.pack("<I4s", len(gltf), b"JSON") + gltf + struct.pack("<I4s", len(out), b"BIN\0") + out)
