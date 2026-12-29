"""Original, reproducible textures for the Mori Garden (3D).

Run:  python Tools/garden_textures.py
Writes PNGs into Assets/Textures/Garden/. Every texture tiles seamlessly (all noise is periodic and every painted
shape is repeated across the edges), so the game can repeat them at 1:1 in world space.

Art direction: Sonic Adventure 2 Battle's Neutral Tamagochi Garden as a mood reference only (bright saturated grass,
warm light-grey layered stone, packed light-tan paths, clear shallow water). Nothing is traced or copied: all
pictures are built here from noise, cells and painted strokes with fixed seeds.

Normal maps use the OpenGL convention (green = up in the picture). Heights come from the same painted layers.
"""
from __future__ import annotations

import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "Textures", "Garden")


# ---------------------------------------------------------------- periodic building blocks
def spectral(n, beta, seed, fmin=1.0, fmax=None, aniso=(1.0, 1.0)):
    """Periodic 1/f^beta noise in 0..1 (inverse FFT of a random-phase spectrum)."""
    r = np.random.default_rng(seed)
    f = np.fft.fftfreq(n) * n
    fx, fy = np.meshgrid(f * aniso[0], f * aniso[1])
    k = np.sqrt(fx * fx + fy * fy)
    amp = np.zeros_like(k)
    band = k >= fmin
    if fmax is not None:
        band &= k <= fmax
    amp[band] = k[band] ** (-beta)
    spec = amp * np.exp(1j * r.uniform(0, 2 * np.pi, (n, n)))
    img = np.real(np.fft.ifft2(spec))
    img -= img.min()
    return img / max(img.max(), 1e-9)


def voronoi(n, count, seed, aniso=(1.0, 1.0)):
    """Periodic cells: (F1, F2, cell index) in pixels."""
    r = np.random.default_rng(seed)
    pts = r.uniform(0, n, (count, 2))
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    f1 = np.full((n, n), 1e9, np.float32)
    f2 = np.full((n, n), 1e9, np.float32)
    idx = np.zeros((n, n), np.int32)
    for i, (px, py) in enumerate(pts):
        dx = np.abs(x - px)
        dx = np.minimum(dx, n - dx) * aniso[0]
        dy = np.abs(y - py)
        dy = np.minimum(dy, n - dy) * aniso[1]
        d = np.sqrt(dx * dx + dy * dy)
        closer = d < f1
        f2 = np.where(closer, f1, np.minimum(f2, d))
        idx = np.where(closer, i, idx)
        f1 = np.where(closer, d, f1)
    return f1, f2, idx


def warp(img, dx, dy):
    """Periodic domain warp by per-pixel offsets (pixels)."""
    n = img.shape[0]
    y, x = np.mgrid[0:n, 0:n]
    xs = (x + dx).astype(np.int64) % n
    ys = (y + dy).astype(np.int64) % n
    return img[ys, xs]


def blur(img, radius):
    """Periodic box-ish blur (three passes) for float arrays."""
    out = img.astype(np.float32)
    r = max(1, int(radius))
    for _ in range(3):
        acc = np.zeros_like(out)
        for s in range(-r, r + 1):
            acc += np.roll(out, s, axis=0)
        out = acc / (2 * r + 1)
        acc = np.zeros_like(out)
        for s in range(-r, r + 1):
            acc += np.roll(out, s, axis=1)
        out = acc / (2 * r + 1)
    return out


def normal_map(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    # OpenGL convention: +green points to the top of the picture.
    nrm = np.dstack([-dx, dy, np.ones_like(h)])
    nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    return Image.fromarray(((nrm * 0.5 + 0.5) * 255).round().astype(np.uint8), "RGB")


def to_image(rgb, alpha=None):
    rgb = np.clip(rgb, 0, 1)
    if alpha is None:
        return Image.fromarray((rgb * 255).round().astype(np.uint8), "RGB")
    a = np.clip(alpha, 0, 1)[..., None]
    return Image.fromarray((np.concatenate([rgb, a], 2) * 255).round().astype(np.uint8), "RGBA")


def lerp(a, b, t):
    t = np.asarray(t)[..., None] if np.ndim(t) else t
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


def tiled_polygon(draws, n, points, margin):
    """Draw a polygon on every given ImageDraw, repeated across the edges it touches."""
    xs = [p[0] for p in points]
    ys = [p[1] for p in points]
    ox = [0] + ([n] if min(xs) < margin else []) + ([-n] if max(xs) > n - margin else [])
    oy = [0] + ([n] if min(ys) < margin else []) + ([-n] if max(ys) > n - margin else [])
    for a in ox:
        for b in oy:
            shifted = [(x + a, y + b) for x, y in points]
            for draw, fill in draws:
                draw.polygon(shifted, fill=fill)


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    img.save(os.path.join(OUT, name), optimize=True)
    print(f"  {name:28s} {img.size[0]}x{img.size[1]} {img.mode}")


# ---------------------------------------------------------------- grass
def grass(n=256):
    """Refinement 1.1: one saturated green with a fine, low-contrast stroke texture (no clumps, no earth, no
    large patches). Brightness varies only a few percent; the normal map is almost flat."""
    r = np.random.default_rng(11)
    base_col = np.array([0.235, 0.47, 0.10])
    soft = spectral(n, 1.4, 12, fmin=2, fmax=12)
    rgb = np.ones((n, n, 3)) * base_col * (0.975 + 0.05 * soft)[..., None]
    img = to_image(rgb)
    height = Image.new("L", (n, n), 128)
    draw, hdraw = ImageDraw.Draw(img), ImageDraw.Draw(height)
    for _ in range(3400):
        x, y = r.uniform(0, n, 2)
        b = r.uniform(-1, 1)
        col = base_col * (1 + 0.12 * b) + np.array([0.012, 0.006, 0.0]) * max(b, 0)
        angle = -math.pi / 2 + r.normal(0, 0.45)
        length, width = r.uniform(4, 8), r.uniform(1.4, 2.2)
        dx, dy = math.cos(angle), math.sin(angle)
        px, py = -dy * width * 0.5, dx * width * 0.5
        pts = [(x + px, y + py), (x + dx * length, y + dy * length), (x - px, y - py)]
        fill = tuple(int(v) for v in np.clip(col * 255, 0, 255))
        tiled_polygon([(draw, fill), (hdraw, int(128 + 60 * (b + 1) / 2))], n, pts, 12)
    rgb = blur(np.asarray(img).astype(np.float32) / 255, 1) * 0.35 + np.asarray(img).astype(np.float32) / 255 * 0.65
    h = blur(np.asarray(height).astype(np.float32) / 255, 1)
    save(to_image(rgb), "grass_albedo.png")
    save(normal_map(h, 1.2), "grass_normal.png")
    return rgb


# ---------------------------------------------------------------- pebbles shared by path and pond floor
def pebbles(n, count, share, seed, rmin, rmax):
    r = np.random.default_rng(seed)
    f1, _, idx = voronoi(n, count, seed)
    radius = r.uniform(rmin, rmax, count)
    keep = r.random(count) < share
    rad = radius[idx]
    inside = (f1 < rad) & keep[idx]
    dome = np.where(inside, np.sqrt(np.clip(1 - (f1 / rad) ** 2, 0, 1)), 0)
    rim = np.where(~inside & keep[idx], np.clip(1 - (f1 - rad) / 3.0, 0, 1), 0)
    tone = r.uniform(0, 1, count)[idx]
    return dome.astype(np.float32), rim.astype(np.float32), tone, inside


# ---------------------------------------------------------------- path (packed earth)
def path(n=512):
    soft = spectral(n, 1.9, 21, fmin=2)
    mid = spectral(n, 1.3, 22, fmin=10)
    fine = spectral(n, 0.7, 23, fmin=60)
    base = lerp([0.50, 0.37, 0.22], [0.69, 0.55, 0.35], soft * 0.65 + mid * 0.35)
    base *= (0.94 + 0.12 * fine)[..., None]
    f1, f2, _ = voronoi(n, 22, 24)
    wob = (spectral(n, 1.5, 25, fmin=8) - 0.5) * 7
    crack = np.clip(1 - warp(f2 - f1, wob, -wob) / 2.2, 0, 1) * (spectral(n, 1.4, 26, fmin=4) > 0.55)
    base = lerp(base, base * 0.62, crack * 0.7)
    dome, rim, tone, inside = pebbles(n, 520, 0.30, 27, 2.5, 7.5)
    stone = lerp([0.55, 0.49, 0.40], [0.74, 0.69, 0.58], tone)
    shaded = stone * (0.70 + 0.30 * dome)[..., None]
    base = np.where(inside[..., None], shaded, base * (1 - 0.30 * rim)[..., None])
    h = soft * 0.25 + mid * 0.2 + fine * 0.08 - crack * 0.35 + dome * 0.9
    save(to_image(base), "path_albedo.png")
    save(normal_map(h, 5.0), "path_normal.png")


# ---------------------------------------------------------------- sand
def sand(n=256):
    soft = spectral(n, 1.8, 31, fmin=2)
    grain = spectral(n, 0.2, 32, fmin=40)
    y, x = np.mgrid[0:n, 0:n] / n
    ripple = np.sin(2 * np.pi * (y * 7 + x * 2 + (spectral(n, 2.0, 33, fmin=1) - 0.5) * 1.6))
    base = lerp([0.76, 0.67, 0.47], [0.88, 0.80, 0.60], soft)
    base *= (0.93 + 0.10 * grain + 0.035 * ripple)[..., None]
    specks = spectral(n, 0.0, 34, fmin=80) > 0.82
    base = np.where(specks[..., None], base * 0.86, base)
    save(to_image(base), "sand_albedo.png")


# ---------------------------------------------------------------- layered cliff stone (sides)
def cliff(n=512):
    r = np.random.default_rng(41)
    sizes = []
    while sum(sizes) < n - 80:
        sizes.append(int(r.choice([r.uniform(14, 26), r.uniform(30, 82)], p=[0.3, 0.7])))
    sizes.append(n - sum(sizes))
    edges = np.cumsum([0] + sizes)
    base = np.array([0.72, 0.69, 0.62])
    band_tone = r.uniform(0.88, 1.06, len(sizes))
    band_hue = r.uniform(-0.02, 0.02, (len(sizes), 3))
    low = spectral(n, 2.2, 42, fmin=1, fmax=6)
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    yw = (y + (low - 0.5) * 30 + (spectral(n, 1.5, 43, fmin=6) - 0.5) * 5) % n
    band = np.searchsorted(edges, yw, side="right") - 1
    t = (yw - edges[band]) / np.array(sizes)[band]
    rgb = (base[None, None, :] + band_hue[band]) * band_tone[band][..., None]
    # Each layer: a light lip on top and a soft shadow under the overhang of the next one.
    lip = np.clip(1 - t / 0.09, 0, 1)
    under = np.clip((t - 0.84) / 0.16, 0, 1) ** 1.5
    # Vertical joints that run through one layer and stop at its edges, as in bedded stone.
    joint = np.zeros((n, n), np.float32)
    wob = (spectral(n, 1.7, 49, fmin=2, fmax=20) - 0.5) * 7
    for b in range(len(sizes)):
        inside = band == b
        for _ in range(int(r.integers(2, 6))):
            jx = r.uniform(0, n)
            d = np.abs(x + wob - jx)
            d = np.minimum(d, n - d)
            joint = np.where(inside, np.maximum(joint, np.clip(1 - d / 1.6, 0, 1) * r.uniform(0.6, 1.0)), joint)
    mott = spectral(n, 1.4, 44, fmin=5)
    fine = spectral(n, 0.6, 45, fmin=50)
    streak = spectral(n, 1.1, 46, fmin=3, aniso=(1.0, 7.0))
    rgb = rgb * (0.92 + 0.12 * mott + 0.06 * fine - 0.06 * streak)[..., None]
    rgb = rgb * (1 + 0.07 * lip)[..., None] * (1 - 0.22 * under)[..., None] * (1 - 0.30 * joint)[..., None]
    pits = spectral(n, 0.3, 48, fmin=90) > 0.87
    rgb = np.where(pits[..., None], rgb * 0.88, rgb)
    h = (1 - t) * 0.40 - under * 0.35 + mott * 0.30 + fine * 0.08 - joint * 0.45
    save(to_image(rgb), "cliff_albedo.png")
    save(normal_map(h, 6.0), "cliff_normal.png")


# ---------------------------------------------------------------- stone detail (rock tops, slabs, small rocks)
def stone(n=512):
    soft = spectral(n, 1.9, 51, fmin=2)
    mott = spectral(n, 1.3, 52, fmin=8)
    fine = spectral(n, 0.5, 53, fmin=60)
    f1, f2, _ = voronoi(n, 30, 54)
    wob = (spectral(n, 1.6, 55, fmin=6) - 0.5) * 6
    crack = np.clip(1 - warp(f2 - f1, wob, wob * 0.6) / 2.4, 0, 1) * (spectral(n, 1.5, 56, fmin=3) > 0.40)
    facet = np.clip(warp(f1, wob, -wob) / 70, 0, 1)
    rgb = lerp([0.60, 0.58, 0.52], [0.79, 0.76, 0.68], soft * 0.55 + mott * 0.45)
    rgb *= (0.93 + 0.10 * fine - 0.10 * facet)[..., None]
    lichen = np.clip((spectral(n, 1.7, 57, fmin=4) - 0.70) / 0.12, 0, 1)
    rgb = lerp(rgb, [0.58, 0.62, 0.40], lichen * 0.35)
    rgb *= (1 - 0.34 * crack)[..., None]
    h = soft * 0.3 + mott * 0.35 + fine * 0.1 - crack * 0.6 - facet * 0.3
    save(to_image(rgb), "stone_albedo.png")
    save(normal_map(h, 5.0), "stone_normal.png")


# ---------------------------------------------------------------- bark
def bark(n=256):
    """Refinement 1.1: plain medium brown with a faint soft vertical grain; no furrows, knots or strong streaks."""
    soft = spectral(n, 2.0, 61, fmin=1, fmax=6)
    grain = spectral(n, 1.3, 62, fmin=3, fmax=24, aniso=(1.0, 6.0))
    rgb = np.ones((n, n, 3)) * np.array([0.48, 0.34, 0.22])
    rgb *= (0.96 + 0.06 * soft + 0.035 * (grain - 0.5))[..., None]
    h = grain * 0.6 + soft * 0.4
    save(to_image(rgb), "bark_albedo.png")
    save(normal_map(h, 1.5), "bark_normal.png")


# ---------------------------------------------------------------- leaves (RGB = dense crown, A = cut-out leaves)
def leaves(n=512):
    r = np.random.default_rng(71)
    shade = spectral(n, 1.6, 72, fmin=2)
    # Refinement 1.1: a narrower range of greens and softer veins (fewer shades, lower contrast).
    bg = lerp([0.15, 0.32, 0.08], [0.19, 0.38, 0.10], shade)
    img = to_image(bg)
    alpha = Image.new("L", (n, n), 0)
    draw, adraw = ImageDraw.Draw(img), ImageDraw.Draw(alpha)
    dark, mid, light = np.array([0.25, 0.49, 0.12]), np.array([0.32, 0.58, 0.15]), np.array([0.42, 0.68, 0.19])
    items = sorted((r.beta(2.0, 1.8), *r.uniform(0, n, 2), r.uniform(0, 2 * np.pi), r.uniform(24, 44), r.uniform(0.38, 0.52))
                   for _ in range(1550))
    for b, x, y, angle, length, ratio in items:
        col = lerp(dark, mid, b / 0.55) if b < 0.55 else lerp(mid, light, (b - 0.55) / 0.45)
        col = col * r.uniform(0.96, 1.04)
        dx, dy = math.cos(angle), math.sin(angle)
        px, py = -dy, dx
        w = length * ratio * 0.5
        outline = []
        for k in range(9):
            t = k / 8
            s = math.sin(math.pi * t) ** 0.8 * w
            outline.append((x + dx * length * (t - 0.5) + px * s, y + dy * length * (t - 0.5) + py * s))
        for k in range(7, 0, -1):
            t = k / 8
            s = math.sin(math.pi * t) ** 0.8 * w
            outline.append((x + dx * length * (t - 0.5) - px * s, y + dy * length * (t - 0.5) - py * s))
        fill = tuple(int(v) for v in np.clip(col * 255, 0, 255))
        tiled_polygon([(draw, fill), (adraw, 255)], n, outline, 32)
        vein = tuple(int(v) for v in np.clip(col * 0.88 * 255, 0, 255))
        for ox in (0, n, -n):
            for oy in (0, n, -n):
                draw.line([(x - dx * length * 0.42 + ox, y - dy * length * 0.42 + oy),
                           (x + dx * length * 0.42 + ox, y + dy * length * 0.42 + oy)], fill=vein, width=1)
    rgb = np.asarray(img).astype(np.float32) / 255
    a = np.asarray(alpha.filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32) / 255
    depth = blur(a, 5)
    rgb *= (0.86 + 0.18 * depth)[..., None]
    save(to_image(rgb, a), "leaves_albedo.png")


# ---------------------------------------------------------------- pond floor
def pond_floor(n=512):
    soft = spectral(n, 1.8, 81, fmin=2)
    fine = spectral(n, 0.4, 82, fmin=50)
    base = lerp([0.62, 0.58, 0.43], [0.78, 0.73, 0.56], soft)
    base *= (0.94 + 0.09 * fine)[..., None]
    algae = np.clip((spectral(n, 1.9, 83, fmin=2) - 0.62) / 0.14, 0, 1)
    base = lerp(base, [0.40, 0.48, 0.30], algae * 0.55)
    dome, rim, tone, inside = pebbles(n, 300, 0.30, 84, 3.0, 10.0)
    stone = lerp([0.48, 0.47, 0.42], [0.74, 0.71, 0.63], tone)
    stone = np.where((tone > 0.82)[..., None], np.array([0.56, 0.47, 0.37]), stone)
    shaded = stone * (0.68 + 0.32 * dome)[..., None]
    base = np.where(inside[..., None], shaded, base * (1 - 0.28 * rim)[..., None])
    save(to_image(base), "pond_floor_albedo.png")


# ---------------------------------------------------------------- helpers for the shaders
def macro(n=256):
    chans = [spectral(n, 2.4, 91, fmin=1, fmax=10), spectral(n, 1.8, 92, fmin=2, fmax=24),
             spectral(n, 1.4, 93, fmin=3, fmax=48), spectral(n, 2.2, 94, fmin=1, fmax=12)]
    save(Image.fromarray((np.dstack(chans) * 255).round().astype(np.uint8), "RGBA"), "macro_noise.png")


def water_normal(n=256):
    h = spectral(n, 2.3, 101, fmin=2, fmax=40) * 0.7 + spectral(n, 1.6, 102, fmin=8, fmax=64) * 0.3
    save(normal_map(h, 7.0), "water_normal.png")


def waterfall_streaks(w=256, h=512):
    n = 512
    streak = spectral(n, 1.0, 111, fmin=2, aniso=(1.0, 9.0))[:, :w * 2:2]
    clumps = spectral(n, 1.6, 112, fmin=2)[:, :w * 2:2]
    a = np.clip((streak - 0.35) * 1.8, 0, 1) * (0.6 + 0.4 * clumps)
    white = np.clip((streak - 0.62) * 3.0, 0, 1)
    rgb = lerp([0.55, 0.74, 0.80], [0.95, 0.98, 1.0], white)
    save(to_image(rgb, 0.35 + 0.65 * a), "waterfall_streaks.png")


def foam(n=256):
    f1, f2, _ = voronoi(n, 70, 121)
    cells = np.clip((f2 - f1) / 9, 0, 1)
    bubbles = 1 - cells
    soft = spectral(n, 1.5, 122, fmin=3)
    a = np.clip(bubbles * 1.2 * (0.5 + 0.7 * soft) - 0.15, 0, 1)
    save(to_image(np.ones((n, n, 3)) * np.array([0.93, 0.97, 0.98]), a), "foam.png")


def mist_sprite(n=64):
    y, x = (np.mgrid[0:n, 0:n] + 0.5) / n * 2 - 1
    d = np.sqrt(x * x + y * y)
    a = np.clip(1 - d, 0, 1) ** 2
    save(to_image(np.ones((n, n, 3)) * 0.97, a), "mist_sprite.png")


if __name__ == "__main__":
    print("Writing", OUT)
    grass()
    path()
    sand()
    cliff()
    stone()
    bark()
    leaves()
    pond_floor()
    macro()
    water_normal()
    waterfall_streaks()
    foam()
    mist_sprite()
