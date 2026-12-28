"""Models of the little things Pets bring to the player from Windfall Meadow.

blender -b --factory-startup -P Tools/keepsakes.py -- Assets/keepsakes.glb [preview folder]

The same clay as Tools/meadow_finds.py: its helpers and its export are used as they are, only the list of things is another.
Everything is about 10 cm large, small enough for two paws; the centre of the thing lies at the origin.
"""
import os

_source = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "meadow_finds.py"), encoding="utf-8").read()
exec(_source[:_source.index("@find\n")])


@find
def gift_feather(still, sway):
    quill = bezier((-.075, 0, .004), (.0, .0, .030), (.075, 0, .012), 12)
    still.tube(quill, lambda t: .0026 - .0018 * t, flat("f3ead2"), 6)
    for side in (-1, 1):
        rows = []
        for i in range(15):
            t = .22 + .78 * i / 14
            c = Vector(quill[0]).lerp(Vector(quill[-1]), t) + Vector((0, 0, .017 * math.sin(math.pi * t)))
            w = .025 * math.sin(math.pi * ((t - .2) / .82) ** .8) ** .7 if i < 14 else .002
            notch = .72 if i in (6, 10) and side > 0 else 1
            rows.append([c + Vector((-.016 * k * k * notch + .012 * k, side * w * k * notch, .010 * k * k)) for k in (0, .33, .66, 1)])
        def colour(p, u, v):
            band = .5 + .5 * math.sin(p.x * 190 + abs(p.y) * 130)
            c = mix(linear("4f8fd6"), linear("a9d8f2"), min(1, abs(p.y) * 38))
            return (mix(c, linear("2f4f92"), .55 * (band > .8)))[:3] + [1]
        still.grid(rows, colour, closed=False)


@find
def gift_acorn(still, sway):
    m = Matrix.Rotation(1.15, 4, "Y") @ Matrix.Translation((0, 0, -.045))
    still.lathe([(.001, 0), (.004, .003), (.012, .010), (.024, .024), (.030, .042), (.030, .058)], ramp("8a5524", "c98a3e"), 20, matrix=m)
    still.lathe([(.034, .050), (.037, .058), (.034, .070), (.022, .080), (.006, .085), (.001, .085)], flat("6d5136", shade=.55, scale=70), 22, wobble=.05, matrix=m)
    still.lathe([(.034, .050), (.028, .056)], flat("4c3826"), 22, matrix=m)
    still.tube([m @ Vector(p) for p in ((0, 0, .083), (.003, 0, .095), (.010, 0, .106))], .0042, flat("5a4029"), 7)
    still.leaf(m @ Vector((.004, 0, .096)), m @ Vector((.030, .055, .088)), .017, .1, ramp("7f9a4a", "b9b45a"), cup=.3)


@find
def gift_pebble(still, sway):
    def stripes(p, u, v):
        d = p.x * .55 + p.z * .9 + .006 * noise.noise(Vector(p) * 28)
        c = linear("6f8aa0")
        for at, w in ((-.012, .0045), (.004, .0025), (.019, .006)):
            c = mix(c, linear("f2efe4"), (w - abs(d - at)) / .0012 + .5)
        return [x * (1 + .10 * noise.noise(Vector(p) * 60)) for x in c[:3]] + [1]
    still.blob((0, 0, 0), (.052, .039, .025), stripes, .10, 96, 1.4, 3)


@find
def gift_clover(still, sway):
    still.tube(bezier((.050, -.030, -.030), (.020, -.004, -.030), (0, 0, .006), 9), .0028, ramp("8fb35a", "4f8a3a"), 7)
    for i in range(4):
        a = i * TAU / 4 + .3
        d, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        rows = []
        for r in range(9):
            t = r / 8
            row = []
            for k in range(9):
                q = k / 4 - 1
                w = .024 * math.sin(math.pi * min(1, t * .66 + .01)) ** .9
                dip = .013 * max(0, 1 - abs(q) * 1.6) * t ** 3 + .013 * t ** 4 * abs(q) ** 3
                row.append(d * (.003 + .050 * t - dip) + s * w * q + Vector((0, 0, .006 + .012 * t + .010 * abs(q) * t)))
            rows.append(row)
        def colour(p, u, v, d=d, s=s):
            r = Vector((p.x, p.y, 0))
            ring = abs(r.dot(d) - .030 + .5 * abs(r.dot(s))) < .0042
            return mix(mix(linear("3f8a3c"), linear("76b552"), u), linear("c9e6a4"), .55 * ring)[:3] + [1]
        still.grid(rows, colour, closed=False)


@find
def gift_shell(still, sway):
    # An empty snail house: a tube that winds up and grows.
    pts, radii, n = [], [], 58
    for i in range(n):
        t = i / (n - 1)
        a, r = t * TAU * 2.6, .004 + .030 * t ** 1.35
        pts.append(Vector((math.cos(a) * r, math.sin(a) * r, .034 * (1 - t) ** 1.1)))
        radii.append(.0035 + .0205 * t ** 1.25)
    def colour(p, u, v):
        c = mix(linear("e9b98a"), linear("f8ead0"), .5 + .5 * math.sin(u * 95))
        return mix(c, linear("a8603f"), .75 * (abs(v - .30) < .055))[:3] + [1]
    still.tube(pts, lambda t: radii[min(n - 1, round(t * (n - 1)))], colour, 14, caps=(True, False))
    a = TAU * 2.6
    way = Vector((-math.sin(a), math.cos(a), 0))
    m = around((0, 0, 1), way, pts[-1])
    still.lathe([(.0205, -.002), (.0235, .002), (.0215, .005), (.016, .001), (.006, -.010), (.001, -.012)], ramp("fbeedb", "7a4634"), 18, matrix=m)


@find
def gift_cone(still, sway):
    m = Matrix.Rotation(1.2, 4, "Y")
    still.lathe([(.001, -.050), (.014, -.046), (.024, -.020), (.022, .010), (.010, .040), (.001, .050)], flat("5a3f28"), 14, matrix=m)
    for row in range(9):
        t = row / 8
        z, r, count = -.044 + .092 * t, .006 + .024 * math.sin(math.pi * (.16 + .74 * (1 - t))), 9 if row < 7 else 5
        for j in range(count):
            a = (j + .5 * (row % 2)) * TAU / count
            d = Vector((math.cos(a), math.sin(a), 0))
            foot = m @ (d * r * .55 + Vector((0, 0, z - .004)))
            tip = m @ (d * (r + .012 * (1 - .6 * t)) + Vector((0, 0, z + .010)))
            still.leaf(foot, tip, .0098 * (1 - .45 * t), .12, ramp("6b4a2e", "c39a66"), across=5, along=6, cup=-.35, normal=m @ d, shape=lambda k: .55 + .45 * math.sin(math.pi * min(1, k * .8)))


@find
def gift_leaf(still, sway):
    outline = [(0, .10), (.17, .16), (.40, .02), (.30, .22), (.62, .20), (.52, .38), (.98, .50), (.66, .60), (.74, .86), (.40, .72), (.30, .98), (.16, .92), (0, 1.36)]
    pts = outline + [(-x, y) for x, y in outline[-2:0:-1]]
    def place(x, y):
        return Vector((x * .052, (y - .60) * .068, .010 * abs(x) ** 1.5 + .012 * (y - .6) ** 2))
    hub, rim, rows = (0, .42), pts, []
    for t in (0.001, .25, .5, .75, 1):
        rows.append([place(hub[0] + (x - hub[0]) * t, hub[1] + (y - hub[1]) * t) for x, y in rim])
    def colour(p, u, v):
        c = mix(linear("f0a03a"), linear("c9402e"), min(1, u * 1.15 + .25 * noise.noise(Vector(p) * 60)))
        return c[:3] + [1]
    still.grid(rows, colour, smooth=False)
    for x, y in ((0, 1.30), (.90, .50), (-.90, .50), (.64, .82), (-.64, .82), (.36, .10), (-.36, .10)):
        a, b = place(0, .16) + Vector((0, 0, .0012)), place(x, y) + Vector((0, 0, .0012))
        still.tube([a, a.lerp(b, .5) + Vector((0, 0, -.001)), b], lambda t: .0015 - .001 * t, flat("ffd98a"), 5)
    still.tube(bezier(place(0, .16), place(.02, -.15), place(.12, -.42), 6), .0018, flat("a8382c"), 6)


@find
def gift_marble(still, sway):
    def swirl(p, u, v):
        a = math.atan2(p.y, p.x) + p.z * 48
        k = .5 + .5 * math.sin(a * 2)
        c = mix(linear("2f9fb0"), linear("8fe0dc"), .5 + p.z * 11)
        c = mix(c, linear("fff3c4"), (k - .86) * 9 + .5)
        c = mix(c, linear("f08a4a"), (.10 - k) * 9 + .5)
        return c[:3] + [.90]
    still.blob((0, 0, 0), (.036, .036, .036), swirl, 0, 96)
    still.blob((-.012, -.024, .023), (.006, .006, .004), flat("ffffff", .5, 0), 0, 10)


@find
def gift_button(still, sway):
    m = Matrix.Rotation(.35, 4, "X")
    red = ramp("d5534a", "e98a72")
    still.lathe([(.001, .006), (.026, .006), (.030, .010), (.038, .012), (.043, .008), (.043, -.002), (.038, -.007), (.001, -.007)], red, 32, matrix=m)
    for x, y in ((-.009, -.009), (.009, -.009), (-.009, .009), (.009, .009)):
        still.lathe([(.0048, .0066), (.0040, .0072), (.001, .0068)], flat("6e211f", 0, 0), 12, matrix=m @ Matrix.Translation((x, y, 0)))
    for y in (-.009, .009):
        still.tube([m @ Vector(p) for p in ((-.009, y, .004), (-.005, y, .0095), (.005, y, .0095), (.009, y, .004))], .0021, flat("f7ecd0"), 6)
    still.tube([m @ Vector(p) for p in ((.009, .009, .007), (.024, .020, .014), (.040, .026, .006), (.056, .040, .010))], .0016, flat("f7ecd0"), 6)


@find
def gift_glass(still, sway):
    # River glass: a splinter the water has made round.
    corners = [(.046, .004), (.018, .033), (-.030, .028), (-.046, -.008), (-.012, -.032), (.028, -.024)]
    rows = []
    for t, z in ((.02, .0125), (.55, .0125), (.88, .010), (1, .003), (1, -.003), (.88, -.010), (.55, -.0125), (.02, -.0125)):
        row = []
        for j in range(36):
            a = j * TAU / 36
            r = max(.026, .94 * max(x * math.cos(a) + y * math.sin(a) for x, y in corners))
            row.append((math.cos(a) * r * t, math.sin(a) * r * t, z + .004 * math.sin(a * 2) * t))
        rows.append(row)
    still.grid(rows, ramp("8fe3c0", "3fae8c", "z", -.014, .016, .16, .26, .10))


@find
def gift_heart(still, sway):
    rows = []
    for i in range(13):
        b = -math.pi / 2 + math.pi * i / 12
        row = []
        for j in range(44):
            a = j * TAU / 44
            x, y = 16 * math.sin(a) ** 3, 13 * math.cos(a) - 5 * math.cos(2 * a) - 2 * math.cos(3 * a) - math.cos(4 * a)
            k = math.cos(b) ** .62 * .0029
            row.append((x * k, (y + 2) * k, math.sin(b) * .019 + .0015 * noise.noise(Vector((x * .2, y * .2, i * .3)))))
        rows.append(row)
    def colour(p, u, v):
        vein = abs(p.y + .5 * p.x + .004 * noise.noise(Vector(p) * 40) - .006) < .0022
        c = mix(linear("c98a8c"), linear("e3b3ac"), .5 + .5 * noise.noise(Vector(p) * 30))
        return mix(c, linear("f8ebe2"), .85 * vein)[:3] + [1]
    still.grid(rows, colour, matrix=Matrix.Rotation(.45, 4, "X"))


@find
def gift_bell(still, sway):
    gold = ramp("b9822e", "f2cf6a", shade=.05)
    still.lathe([(.040, -.036), (.041, -.030), (.034, -.016), (.030, .004), (.025, .020), (.013, .031), (.001, .034)], gold, 28)
    still.lathe([(.040, -.036), (.036, -.034), (.028, -.010), (.001, .020)], flat("6a481a"), 28)
    still.tube([(math.cos(a) * .0325, math.sin(a) * .0325, -.008) for a in [i * TAU / 28 for i in range(29)]], .0018, flat("8f5f20"), 6)
    still.blob((0, 0, -.036), (.009, .009, .009), flat("8a5a22"), 0, 12)
    still.tube([(math.cos(a) * .010, 0, .040 + math.sin(a) * .010) for a in [-.9 + i * (TAU - 1.2) / 14 for i in range(15)]], .0028, flat("d9a94a"), 7)
    for side in (-1, 1):
        still.leaf((0, 0, .036), (side * .046, -.012, .046), .014, .16, ramp("c8453f", "f0816a"), cup=.35)
        still.leaf((0, 0, .036), (side * .024, -.022, .006), .007, .05, ramp("c8453f", "e2685a"), cup=.2, shape=lambda t: .5 + .5 * t)


exec(_source[_source.index("def build():"):])
