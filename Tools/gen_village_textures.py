"""
Generates a unique, tileable albedo + normal map for every Startervillage material.

The village meshes have no UVs, so the textures are sampled triplanar (world space) by the
FracturedFrequencies/StylizedSurface shader. Each material gets its own procedural surface
(planks, bark, rock, cliff strata, thatch, leaves, canvas, soil, ...), coloured from the
material's original base colour so the palette of the scene is kept.

Usage: python gen_village_textures.py <project root> [Material_Name ...]
"""
import math
import os
import re
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

S = 512  # texture size (tileable)
ROOT = sys.argv[1]
MAT_DIR = os.path.join(ROOT, "Assets", "Scenes", "Startervillage", "Materials")
OUT_DIR = os.path.join(ROOT, "Assets", "Art", "Textures", "Village")

Y, X = np.mgrid[0:S, 0:S].astype(np.float32)
U = X / S          # 0..1 across
V = 1.0 - Y / S    # 0..1 upwards (Unity v)


# ------------------------------------------------------------------ tileable noise helpers

class Gen:
    def __init__(self, seed):
        self.rng = np.random.default_rng(seed)

    def value(self, fx, fy=None):
        """Tileable value noise with integer frequencies fx (across) and fy (up)."""
        fy = fx if fy is None else fy
        lat = self.rng.random((fy, fx)).astype(np.float32)
        x = U * fx
        y = V * fy
        xi = np.floor(x).astype(np.int32)
        yi = np.floor(y).astype(np.int32)
        xf = x - xi
        yf = y - yi
        ux = xf * xf * (3 - 2 * xf)
        uy = yf * yf * (3 - 2 * yf)
        x0, x1 = xi % fx, (xi + 1) % fx
        y0, y1 = yi % fy, (yi + 1) % fy
        a = lat[y0, x0]; b = lat[y0, x1]; c = lat[y1, x0]; d = lat[y1, x1]
        return (a + (b - a) * ux) * (1 - uy) + (c + (d - c) * ux) * uy

    def fbm(self, fx, fy=None, octaves=4, gain=0.5):
        fy = fx if fy is None else fy
        total = np.zeros((S, S), np.float32)
        amp, norm = 1.0, 0.0
        for o in range(octaves):
            total += self.value(fx * 2 ** o, fy * 2 ** o) * amp
            norm += amp
            amp *= gain
        return total / norm

    def voronoi(self, count):
        """Tileable Voronoi: returns F1, F2, cell id (random 0..1) per pixel."""
        # Points kept apart a little (no near-duplicates, which would give smeared cracks)
        min_d = 0.55 / math.sqrt(count)
        pts = []
        tries = 0
        while len(pts) < count and tries < count * 60:
            tries += 1
            c = self.rng.random(2)
            ok = True
            for q in pts:
                dx = abs(c[0] - q[0]); dx = min(dx, 1 - dx)
                dy = abs(c[1] - q[1]); dy = min(dy, 1 - dy)
                if dx * dx + dy * dy < min_d * min_d:
                    ok = False
                    break
            if ok:
                pts.append(c)
        pts = np.array(pts, np.float32)
        ids = self.rng.random(len(pts)).astype(np.float32)
        f1 = np.full((S, S), 9.0, np.float32)
        f2 = np.full((S, S), 9.0, np.float32)
        cid = np.zeros((S, S), np.float32)
        for (px, py), pid in zip(pts, ids):
            dx = np.abs(U - px); dx = np.minimum(dx, 1 - dx)
            dy = np.abs(V - py); dy = np.minimum(dy, 1 - dy)
            d = np.sqrt(dx * dx + dy * dy)
            closer = d < f1
            f2 = np.where(closer, f1, np.minimum(f2, d))
            cid = np.where(closer, pid, cid)
            f1 = np.where(closer, d, f1)
        return f1, f2, cid


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def wrap_blur(arr, radius):
    """Separable Gaussian blur with wrap-around, so the texture stays tileable."""
    if radius <= 0:
        return arr
    r = int(math.ceil(radius * 3))
    k = np.exp(-(np.arange(-r, r + 1) ** 2) / (2 * radius * radius)).astype(np.float32)
    k /= k.sum()
    out = np.zeros_like(arr)
    for i, w in enumerate(k):
        out += np.roll(arr, i - r, axis=1) * w
    arr2 = np.zeros_like(arr)
    for i, w in enumerate(k):
        arr2 += np.roll(out, i - r, axis=0) * w
    return arr2


def normal_map(height, strength):
    gx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5
    gy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5  # rows go down = -v
    n = np.stack([-gx * strength * S / 64, gy * strength * S / 64, np.ones_like(height)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


# ------------------------------------------------------------------ surface types
# Each returns (height 0..1, shade (S,S) or (S,S,3) around 1)

def planks(g, boards, contrast):
    b = U * boards
    idx = np.floor(b).astype(np.int32) % boards
    local = b - np.floor(b)
    seam = 1 - smoothstep(0.0, 0.06, np.minimum(local, 1 - local))
    tone = g.rng.random(boards).astype(np.float32)[idx] - 0.5
    offset = g.rng.random(boards).astype(np.float32)[idx]
    jv = (V * 2 + offset) % 1.0
    joint = 1 - smoothstep(0.0, 0.02, np.minimum(jv, 1 - jv))
    grain = g.value(boards * 12, 3) - 0.5
    fine = g.value(boards * 40, 8) - 0.5
    rings = np.sin((U * boards * 8 + g.fbm(4, 2) * 3) * math.pi * 2) * 0.5
    knots = smoothstep(0.86, 0.97, g.value(boards * 2, 4))
    height = 0.6 + grain * 0.2 + fine * 0.1 - seam * 0.55 - joint * 0.4 - knots * 0.2
    shade = 1 + tone * 0.22 + (grain * 0.35 + fine * 0.2 + rings * 0.08) * contrast - seam * 0.5 - joint * 0.35 - knots * 0.35
    return height, shade


def bark(g):
    n = g.fbm(20, 3, octaves=3)
    ridge = 1 - np.abs(n * 2 - 1)
    fine = g.value(80, 10) - 0.5
    height = ridge ** 1.5 + fine * 0.1
    shade = 0.65 + 0.55 * ridge ** 2 + fine * 0.2
    return height, shade


def rock(g, cells, lichen):
    # Weathered stone: soft facets and mottling, no drawn crack lines
    f1, f2, cid = g.voronoi(cells)
    facet = smoothstep(0.0, 0.08, f2 - f1)          # very soft transition between facets
    blotch = g.fbm(10, octaves=4) - 0.5
    grit = g.value(80) - 0.5
    pits = smoothstep(0.78, 0.9, g.value(60))
    height = 0.5 + facet * 0.15 + (cid - 0.5) * 0.2 + blotch * 0.35
    height = wrap_blur(height, 4.0) + grit * 0.06 - pits * 0.12  # soft facets, no hard edges in the normal map
    shade = 1 + (cid - 0.5) * 0.12 + blotch * 0.35 + grit * 0.1 - pits * 0.15 + (facet - 0.5) * 0.05
    shade = np.repeat(shade[..., None], 3, axis=-1)
    if lichen > 0:
        spots = smoothstep(0.62, 0.75, g.fbm(24, octaves=2)) * lichen
        shade = shade * (1 - spots[..., None]) + spots[..., None] * np.array([1.12, 1.15, 0.8], np.float32)
    return height, shade


def cliff(g):
    warp = g.fbm(3, 2) * 2.5
    strata = np.sin((V * 9 + warp) * math.pi * 2) * 0.5 + 0.5
    layer = smoothstep(0.3, 0.7, strata)
    f1, f2, cid = g.voronoi(14)
    crack = 1 - smoothstep(0.0, 0.01, f2 - f1)
    grit = g.value(64) - 0.5
    height = layer * 0.5 + g.fbm(8) * 0.3 + grit * 0.08 - crack * 0.4
    shade = 0.8 + layer * 0.3 + (cid - 0.5) * 0.15 + grit * 0.15 - crack * 0.5
    return height, shade


def thatch(g, rows, moss):
    # Calm, broad thatch: a few soft overlapping layers with gentle strands
    strands = g.value(64, 4) - 0.5
    strands2 = g.value(24, 2) - 0.5
    r = (V * rows + g.value(6, 2) * 0.25) % 1.0
    row_light = 0.85 + 0.15 * smoothstep(0.0, 1.0, r)  # top of each layer only slightly lighter
    height = smoothstep(0.0, 1.0, r) * 0.5 + strands * 0.12 + strands2 * 0.1
    shade = row_light + strands * 0.14 + strands2 * 0.12
    shade = np.repeat(shade[..., None], 3, axis=-1)
    if moss > 0:
        m = smoothstep(0.6, 0.75, g.fbm(14, octaves=2)) * moss
        shade = shade * (1 - m[..., None] * 0.6) + m[..., None] * 0.6 * np.array([0.88, 1.06, 0.78], np.float32)
        height = height * (1 - m * 0.4) + g.fbm(24) * m * 0.15
    return height, shade


def leaves(g, count, size):
    height_img = Image.new("L", (S, S), 0)
    shade_img = Image.new("RGB", (S, S), (110, 110, 110))  # gaps between leaves are dark
    hd = ImageDraw.Draw(height_img)
    sd = ImageDraw.Draw(shade_img)
    for _ in range(count):
        cx, cy = g.rng.random() * S, g.rng.random() * S
        ang = g.rng.random() * math.pi * 2
        length = size * S * (0.7 + 0.6 * g.rng.random())
        width = length * (0.35 + 0.15 * g.rng.random())
        bright = 0.78 + 0.45 * g.rng.random()
        hue = (g.rng.random() - 0.5) * 0.16  # towards yellow (+) or deeper green (-)
        col = tuple(int(np.clip(v, 0, 1.27) * 200) for v in (bright * (1 + hue), bright * (1 + abs(hue) * 0.2), bright * (1 - hue - 0.05)))
        h = int(120 + 135 * g.rng.random())
        pts = []
        for k in range(14):
            t = k / 14 * math.pi * 2
            lx = math.cos(t) * length * 0.5
            ly = math.sin(t) * width * 0.5 * (1 - 0.35 * math.cos(t))  # pointed tip
            pts.append((lx * math.cos(ang) - ly * math.sin(ang), lx * math.sin(ang) + ly * math.cos(ang)))
        for ox in (-S, 0, S):
            for oy in (-S, 0, S):
                poly = [(cx + px + ox, cy + py + oy) for px, py in pts]
                hd.polygon(poly, fill=h)
                sd.polygon(poly, fill=col)
                # central vein, slightly darker and raised
                vx, vy = math.cos(ang) * length * 0.45, math.sin(ang) * length * 0.45
                sd.line([(cx - vx + ox, cy - vy + oy), (cx + vx + ox, cy + vy + oy)],
                        fill=tuple(int(c * 0.85) for c in col), width=1)
    height = np.asarray(height_img, np.float32) / 255
    height = wrap_blur(height, 1.2)
    shade = np.asarray(shade_img, np.float32) / 200
    return height, shade


def canvas(g, stripes):
    weave = np.sin(U * 180 * math.pi) * np.sin(V * 180 * math.pi)
    folds = g.fbm(3, 6) - 0.5
    height = 0.5 + weave * 0.08 + folds * 0.5
    shade = 1 + weave * 0.06 + folds * 0.35
    if stripes:
        band = (np.sin(U * 4 * math.pi * 2) > 0.75).astype(np.float32)
        band = wrap_blur(band, 1.0)
        shade = shade * (1 - band * 0.25)
    return height, shade


def meadow(g):
    patches = g.fbm(12, octaves=3) - 0.5
    specks = smoothstep(0.75, 0.9, g.value(160))
    grassy = smoothstep(0.45, 0.7, g.fbm(28, octaves=2))
    height = 0.5 + patches * 0.4 + g.value(96) * 0.1 - specks * 0.1
    shade = 1 + patches * 0.35 - specks * 0.2
    shade = np.repeat(shade[..., None], 3, axis=-1)
    shade = shade * (1 - grassy[..., None] * 0.35) + grassy[..., None] * 0.35 * np.array([0.92, 1.12, 0.85], np.float32)
    return height, shade


def earth(g, pebbles):
    base = g.fbm(8) - 0.5
    f1, _, cid = g.voronoi(pebbles)
    peb = smoothstep(0.05, 0.03, f1)
    height = 0.4 + base * 0.3 + peb * 0.35 * (0.5 + cid * 0.5)
    shade = 1 + base * 0.3 + peb * (cid - 0.3) * 0.4 + (g.value(128) - 0.5) * 0.15
    return height, shade


def dry_earth(g):
    f1, f2, cid = g.voronoi(14)
    crack = 1 - smoothstep(0.0, 0.01, f2 - f1)
    plate = smoothstep(0.0, 0.15, f2 - f1)
    height = 0.3 + plate * 0.5 - crack * 0.5 + (g.fbm(16) - 0.5) * 0.15
    shade = 1.05 + (cid - 0.5) * 0.15 - crack * 0.55 + (g.fbm(16) - 0.5) * 0.2
    return height, shade


def soil(g):
    warp = g.fbm(4) * 0.08
    furrow = np.sin((V + warp) * 4 * math.pi * 2) * 0.5 + 0.5
    clods = g.fbm(40, octaves=3) - 0.5
    height = furrow * 0.55 + clods * 0.35
    shade = 0.8 + furrow * 0.3 + clods * 0.35
    return height, shade


def river_pebbles(g):
    f1, f2, cid = g.voronoi(40)
    stone = smoothstep(0.06, 0.0, f1) ** 0.5
    gap = 1 - smoothstep(0.0, 0.015, f2 - f1)
    height = stone * 0.7 - gap * 0.3 + (g.value(64) - 0.5) * 0.08
    shade = 0.85 + (cid - 0.5) * 0.4 + stone * 0.2 - gap * 0.35
    return height, shade


# Material name -> (generator, normal strength)
TYPES = {
    # Large, bold structures: the painterly post-process smooths away anything small
    "Timber":              (lambda g: planks(g, 3, 1.2), 1.6),
    "Timber 1":            (lambda g: planks(g, 4, 1.1), 1.6),
    "Dark Timber":         (lambda g: planks(g, 2, 1.3), 1.8),
    "Branch Wood":         (bark, 2.2),
    "Stone":               (lambda g: rock(g, 7, 0.0), 1.3),
    "Stone 1":             (lambda g: rock(g, 9, 0.35), 1.2),
    "Cliff":               (cliff, 2.4),
    "Roof":                (lambda g: thatch(g, 2, 0.0), 1.2),
    "Reed Roof":           (lambda g: thatch(g, 3, 0.0), 1.3),
    "Moss Roof":           (lambda g: thatch(g, 2, 0.6), 1.1),
    "Foliage":             (lambda g: leaves(g, 260, 0.15), 2.4),
    "Foliage 1":           (lambda g: leaves(g, 320, 0.13), 2.4),
    "Light Foliage":       (lambda g: leaves(g, 230, 0.16), 2.2),
    "Woodland Canopy":     (lambda g: leaves(g, 200, 0.19), 2.6),
    "Woodland Leaves":     (lambda g: leaves(g, 260, 0.16), 2.5),
    "Woodland Understory": (lambda g: leaves(g, 340, 0.12), 2.4),
    "Canvas Amber":        (lambda g: canvas(g, True), 1.0),
    "Canvas Plum":         (lambda g: canvas(g, False), 1.0),
    "Meadow":              (meadow, 1.0),
    "Packed Earth":        (lambda g: earth(g, 40), 1.6),
    "Dry Earth":           (dry_earth, 1.8),
    "Garden Soil":         (soil, 1.8),
    "River Edge":          (river_pebbles, 2.0),
}


def base_color(name):
    text = open(os.path.join(MAT_DIR, name + ".mat"), encoding="utf-8").read()
    # Prefer the colour saved before the stylized shader was applied
    for prop in ("_SourceColor", "_BaseColor"):
        m = re.search(r"- %s: \{r: ([\d.e-]+), g: ([\d.e-]+), b: ([\d.e-]+)" % prop, text)
        if m and not (prop == "_SourceColor" and all(abs(float(v) - 1) < 1e-4 for v in m.groups())):
            return np.array([float(v) for v in m.groups()], np.float32)
    return np.array([0.7, 0.7, 0.7], np.float32)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    only = set(a.replace("_", " ") for a in sys.argv[2:])  # optional: regenerate only these
    for i, (name, (fn, strength)) in enumerate(TYPES.items()):
        if only and name not in only:
            continue
        if not os.path.exists(os.path.join(MAT_DIR, name + ".mat")):
            print("skip (no material):", name)
            continue
        g = Gen(1000 + i * 37)
        height, shade = fn(g)
        if shade.ndim == 2:
            shade = np.repeat(shade[..., None], 3, axis=-1)
        shade = shade / shade.reshape(-1, 3).mean(axis=0).mean()  # keep the average = original colour
        # gentle warm/cool variation so the texture is not a single hue
        hue = (g.fbm(10, octaves=2) - 0.5)[..., None] * np.array([0.08, 0.0, -0.08], np.float32)
        albedo = base_color(name)[None, None, :] * shade * (1 + hue)
        albedo = np.clip(albedo, 0, 1)

        h = height - height.min()
        h /= max(h.max(), 1e-6)
        normal = normal_map(h, strength)

        safe = name.replace(" ", "_")
        Image.fromarray((albedo * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT_DIR, safe + "_Albedo.png"))
        Image.fromarray((normal * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT_DIR, safe + "_Normal.png"))
        print("wrote", safe)


if __name__ == "__main__":
    main()
