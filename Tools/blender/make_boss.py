"""
Builds the boss encounter's models: the great sky whale, the blight that crusts it, the Tenant (the parasite), its
tentacle, the lodgers it hatches, a brood sac and the rider who flies the freed whale.

Run headless:
    blender -b --factory-startup -P Tools/blender/make_boss.py -- <fbx folder> <blend folder> <preview folder>

Like make_models.py, every model is voxels with colours and corner shading baked into vertex colours. The fourth
colour component is emission strength, which the game's creature shader reads from vertex alpha. Every moving part
is a top-level object with its origin at its joint; the game rebuilds the joint chains (ModelRig.cs).

Besides the FBX files this writes WhaleDeck.txt: the solid voxel columns of the whale's back, the blight and the
parasite's stump, which the game uses as ground the player can walk on while the whale flies.
"""

import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.path.dirname(sys.argv[sys.argv.index("-P") + 1])
sys.path.insert(0, SCRIPT_DIR)
import make_models as mm  # noqa: E402  (shared voxel mesher and exporter)

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
# Absolute paths: once the .blend is saved, Blender would read relative render paths against its folder.
FBX_OUT = os.path.abspath(ARGS[0] if len(ARGS) > 0 else "Assets/TheShift/Resources/Models")
BLEND_OUT = os.path.abspath(ARGS[1] if len(ARGS) > 1 else "Tools/blender/boss")
PREVIEW_OUT = os.path.abspath(ARGS[2] if len(ARGS) > 2 else "docs/boss/previews")
for folder in (FBX_OUT, BLEND_OUT, PREVIEW_OUT):
    os.makedirs(folder, exist_ok=True)

H = mm.hash01


def C(r, g, b, e=0.0):
    """A voxel colour; e is emission strength (0 = none)."""
    return (r, g, b, e)


def mixc(a, b, t):
    t = max(0.0, min(1.0, t))
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


def shade(c, k):
    return (c[0] * k, c[1] * k, c[2] * k, c[3])


def smooth(t):
    return t * t * (3.0 - 2.0 * t)


def vnoise(x, y, z, seed, scale):
    """Smooth 3D value noise in 0..1, for mottling and crack patterns."""
    x /= scale
    y /= scale
    z /= scale
    xi, yi, zi = math.floor(x), math.floor(y), math.floor(z)
    u, v, w = smooth(x - xi), smooth(y - yi), smooth(z - zi)

    def h(a, b, c):
        return H(a, b, c, seed)

    x00 = h(xi, yi, zi) + (h(xi + 1, yi, zi) - h(xi, yi, zi)) * u
    x10 = h(xi, yi + 1, zi) + (h(xi + 1, yi + 1, zi) - h(xi, yi + 1, zi)) * u
    x01 = h(xi, yi, zi + 1) + (h(xi + 1, yi, zi + 1) - h(xi, yi, zi + 1)) * u
    x11 = h(xi, yi + 1, zi + 1) + (h(xi + 1, yi + 1, zi + 1) - h(xi, yi + 1, zi + 1)) * u
    y0 = x00 + (x10 - x00) * v
    y1 = x01 + (x11 - x01) * v
    return y0 + (y1 - y0) * w


def crack(x, y, z, seed, scale, width):
    """True along thin, branching lines: where smooth noise crosses its middle value."""
    return abs(vnoise(x, y, z, seed, scale) - 0.5) < width


def collection(name):
    coll = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(coll)
    return coll


def into(coll, objects):
    for o in objects:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        coll.objects.link(o)


def empty(name, location):
    e = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(e)
    e.location = location
    e.empty_display_size = 0.5
    return e


def export_collection(coll, filename):
    objects = [o for o in coll.all_objects]
    mm.export(os.path.join(FBX_OUT, filename), objects)


# ---------------------------------------------------------------------------------------------- palette

# The whale: the same animal as in the climb (slate back, cream belly, barnacles, moss) with cyan lights.
BACK = C(0.22, 0.29, 0.42)
BACK_DARK = C(0.15, 0.2, 0.3)
BACK_LIGHT = C(0.31, 0.39, 0.52)
BELLY = C(0.86, 0.82, 0.74)
GROOVE = C(0.6, 0.57, 0.55)
BARNACLE = C(0.78, 0.76, 0.7)
BARNACLE_DARK = C(0.55, 0.53, 0.5)
MOSS = C(0.33, 0.46, 0.24)
GRASS = C(0.43, 0.59, 0.27)
CYAN = C(0.42, 0.95, 1.0, 1.0)
CYAN_SOFT = C(0.34, 0.82, 0.92, 0.6)
EYE_DARK = C(0.04, 0.05, 0.07)

# The parasite: near-black plum chitin, ivory bone, rose light, amber pupils. Rose always means "the Tenant".
CHITIN = C(0.17, 0.09, 0.15)
CHITIN_DARK = C(0.1, 0.055, 0.09)
CHITIN_LIGHT = C(0.27, 0.15, 0.22)
FLESH = C(0.36, 0.15, 0.22)
ROSE = C(1.0, 0.27, 0.55, 1.0)
ROSE_DIM = C(0.85, 0.22, 0.45, 0.55)
BONE = C(0.86, 0.8, 0.67)
BONE_DARK = C(0.5, 0.43, 0.38)
AMBER = C(1.0, 0.66, 0.22, 0.9)
PUPIL = C(0.03, 0.01, 0.02)
MOUTH = C(0.07, 0.02, 0.04)

# ---------------------------------------------------------------------------------------------- whale

WHALE_LENGTH = 104
DECK_MAX_Y = 84  # columns behind this (the tail) are not walkable
WHALE_KEYS = [(0, 7.4), (7, 12.4), (17, 15.7), (31, 17.3), (45, 16.9), (59, 15.4), (73, 12.2), (83, 9.0), (93, 6.4), (100, 5.0), (104, 4.4)]
MOUNT = (0, 38)  # where the Tenant is rooted, in whale voxels (x, y)


def whale_radius(s):
    if s <= WHALE_KEYS[0][0]:
        return WHALE_KEYS[0][1]
    for (s0, r0), (s1, r1) in zip(WHALE_KEYS, WHALE_KEYS[1:]):
        if s <= s1:
            return r0 + (r1 - r0) * smooth((s - s0) / (s1 - s0))
    return WHALE_KEYS[-1][1]


def whale_part(y):
    if y < 52:
        return "Body_Front"
    if y < 76:
        return "Body_Mid"
    if y < 90:
        return "Tail_A"
    if y < 100:
        return "Tail_B"
    return "Flukes"


WHALE_ORIGINS = {"Body_Front": (0, 0, 0), "Body_Mid": (0, 52, 0), "Tail_A": (0, 76, 0), "Tail_B": (0, 90, 0), "Flukes": (0, 100, 0)}


def inside_whale(x, y, z):
    r = whale_radius(y + 0.5)
    # The head's top is flatter, like a humpback's rostrum.
    top_scale = 0.86 if y > 20 else 0.7 + 0.16 * (y / 20.0)
    xx = abs(x + 0.5) / (r * 1.08)
    if z >= 0:
        zz = (z + 0.5) / (r * top_scale)
        # A broad, flattened back: a superellipse instead of a circle, so a fight fits on it.
        return xx ** 2.5 + zz ** 2.5 <= 1.0
    zz = (z + 0.5) / (r * 0.84)
    return xx * xx + zz * zz <= 1.0


def whale_color(x, y, z):
    r = whale_radius(y + 0.5)
    up = z / max(r, 1.0)
    c = mixc(BELLY, BACK, (up + 0.3) * 1.7)
    if up > 0.1:
        n = vnoise(x, y, z, 5, 6.0)
        if n > 0.62:
            c = mixc(c, BACK_DARK, 0.8)
        elif n < 0.3:
            c = mixc(c, BACK_LIGHT, 0.6)
        c = shade(c, 0.93 + H(x, y, z, 6) * 0.12)
    # Barnacle crusts, thickest on the head and the leading edges.
    barn = vnoise(x, y, z, 7, 3.5)
    if up > -0.2 and barn > (0.7 if y < 28 else 0.8) and H(x, y, z, 8) > 0.35:
        c = BARNACLE if H(x, y, z, 9) > 0.4 else BARNACLE_DARK
    # The garden: moss and grass across the broad back.
    if up > 0.62 and 8 <= y <= 78:
        m = vnoise(x, y, 0, 10, 7.0)
        if m > 0.5:
            c = GRASS if H(x, y, z, 11) > 0.45 else MOSS
            if H(x, y, z, 12) > 0.97:
                c = C(0.95, 0.82, 0.32) if H(x, y, z, 13) > 0.5 else C(0.9, 0.36, 0.26)
    # Throat pleats.
    if up < -0.45 and 8 <= y <= 56 and x % 2 == 0:
        c = GROOVE
    # Mouth line.
    if 2 <= y <= 26 and abs(up + 0.12) < 0.06 and abs(x) > r * 0.5:
        c = BACK_DARK
    # Rows of cyan light along the lower flanks, as in the concept art.
    if 12 <= y <= 82 and -0.44 <= up <= -0.3 and (y % 5) < 3:
        c = CYAN
    elif 20 <= y <= 70 and -0.14 <= up <= -0.06 and (y % 7) < 2:
        c = CYAN_SOFT
    return c


def build_whale_and_blight():
    random.seed(11)
    parts = {name: {} for name in list(WHALE_ORIGINS) + ["Fin_L", "Fin_R"]}
    occupied = set()
    top = {}
    bottom = {}

    for y in range(0, WHALE_LENGTH):
        for x in range(-21, 21):
            for z in range(-17, 17):
                if inside_whale(x, y, z):
                    parts[whale_part(y)][(x, y, z)] = whale_color(x, y, z)
                    occupied.add((x, y, z))
                    top[(x, y)] = max(top.get((x, y), -99), z)
                    bottom[(x, y)] = min(bottom.get((x, y), 99), z)

    def put(part, key, col):
        parts[part][key] = col
        occupied.add(key)
        top[(key[0], key[1])] = max(top.get((key[0], key[1]), -99), key[2])

    # Knobbly tubercles on the head, as humpbacks have.
    for y in range(1, 18):
        for x in range(-9, 9):
            if (x, y) in top and H(x, y, 0, 14) > 0.9:
                put("Body_Front", (x, y, top[(x, y)] + 1), BACK_DARK if H(x, y, 1, 15) > 0.5 else BARNACLE_DARK)

    # Eyes: dark with a cyan glint.
    for sx in (-1, 1):
        ey, ez = 23, -2
        xs = [x for x in range(-21, 21) if (x, ey, ez) in occupied]
        ex = max(xs) if sx > 0 else min(xs)
        for dy in (0, 1):
            for dz in (0, 1):
                parts["Body_Front"][(ex, ey + dy, ez + dz)] = EYE_DARK
        parts["Body_Front"][(ex, ey, ez + 1)] = C(0.7, 1.0, 1.0, 1.0)
        for dy in (-1, 0, 1, 2):
            parts["Body_Front"][(ex, ey + dy, ez + 2)] = BACK_DARK

    # Small dorsal hump.
    for y in range(70, 79):
        h = 3 - abs(y - 74) // 2
        for x in (-1, 0):
            t = top[(x, y)]
            for z in range(t + 1, t + 1 + max(0, h)):
                put("Body_Mid", (x, y, z), BACK_DARK)

    # Flukes: a wide horizontal tail with a notch.
    for y in range(100, 117):
        chord = (y - 100) / 15.0
        span = 4 + int(24 * math.sin(min(1.0, chord * 1.3) * math.pi * 0.5))
        for x in range(-span, span + 1):
            if abs(x) < 3 and y > 110:
                continue
            yy = y + int(abs(x) * 0.3)
            for z in (-1, 0):
                c = BACK if z == 0 else mixc(BELLY, BACK, 0.4)
                if abs(x) > span - 2 and H(x, yy, z, 16) > 0.55:
                    c = BARNACLE
                parts["Flukes"][(x, yy, z)] = c
                occupied.add((x, yy, z))

    # Long pectoral fins sweeping back and down from the belly, with a knobbly leading edge.
    fin_root_y = 30
    r30 = whale_radius(fin_root_y)
    for side, name in ((-1, "Fin_L"), (1, "Fin_R")):
        root_x = int(side * r30 * 0.86)
        root_z = int(-r30 * 0.45)
        for i in range(0, 42):
            width = max(3, int(11 - i * 0.2))
            x = root_x + side * int(i * 0.92)
            y0 = fin_root_y + int(i * 0.5)
            z = root_z - int(i * 0.32)
            for w in range(width):
                for t in (0, 1):
                    key = (x, y0 + w, z - t)
                    if key in occupied:
                        continue
                    c = BACK if t == 0 else BELLY
                    if w == 0 and (i % 4 == 0 or H(x, y0, z, 17) > 0.7):
                        c = BARNACLE
                    if t == 0 and w > 1 and 6 < i < 34 and (i % 6) < 2 and w == width // 2:
                        c = CYAN_SOFT
                    parts[name][key] = c
                    occupied.add(key)
    fin_origins = {"Fin_L": (int(-r30 * 0.86), fin_root_y, int(-r30 * 0.45)), "Fin_R": (int(r30 * 0.86), fin_root_y, int(-r30 * 0.45))}

    # ------------------------------------------------------------------ blight (the corrupted layer)
    blight = {}
    body_cells = set(occupied)

    def surface_out(y, theta):
        """The empty cell just outside the body at angle theta around its axis (0 = top, pi/2 = right side)."""
        dx, dz = math.sin(theta), math.cos(theta)
        last = None
        for step in range(0, 60):
            d = step * 0.5
            cell = (int(math.floor(dx * d + 0.5)), y, int(math.floor(dz * d)))
            if cell not in body_cells:
                if last is not None:
                    return cell
            else:
                last = cell
        return None

    def put_blight(key, col):
        if key in body_cells:
            return
        blight[key] = col

    mx, my = MOUNT
    crust_a = C(0.14, 0.08, 0.13)
    crust_b = C(0.21, 0.11, 0.17)

    def crust(x, y, z):
        c = crust_a if vnoise(x, y, z, 30, 2.5) > 0.5 else crust_b
        if crack(x, y, z, 31, 3.5, 0.014):
            c = ROSE
        return c

    # A mantle of crust spreading from the Tenant's roots.
    for y in range(my - 16, my + 17):
        for x in range(-15, 16):
            if (x, y) not in top:
                continue
            d = math.hypot(x - mx, (y - my) * 0.8)
            edge = 10.5 + (vnoise(x, y, 0, 32, 4.0) - 0.5) * 7.0
            if d > edge:
                continue
            t = top[(x, y)]
            layers = 2 if d < edge * 0.45 else 1
            for k in range(1, layers + 1):
                put_blight((x, y, t + k), crust(x, y, t + k))

    # Ridges of crust across the deck: cover from the Glare and from the wind of a dive.
    ridges = [((-9, 17), (-4, 23), 3), ((5, 15), (10, 21), 3), ((-3, 55), (4, 58), 2), ((-11, 46), (-7, 52), 3),
              ((7, 49), (11, 54), 2)]
    for (x0, y0), (x1, y1), height in ridges:
        steps = int(max(abs(x1 - x0), abs(y1 - y0)) * 2) + 1
        for s in range(steps):
            f = s / max(1, steps - 1)
            cx = x0 + (x1 - x0) * f
            cy = y0 + (y1 - y0) * f
            for ox in (0, 1):
                x = int(math.floor(cx)) + ox
                y = int(math.floor(cy))
                if (x, y) not in top:
                    continue
                base = top[(x, y)]
                while (x, y, base + 1) in blight:
                    base += 1
                h = height + (1 if H(x, y, 0, 33) > 0.6 else 0) - (1 if f < 0.08 or f > 0.92 else 0)
                for z in range(base + 1, base + 1 + h):
                    c = crust(x, y, z)
                    if z == base + h and H(x, y, z, 34) > 0.85:
                        c = ROSE_DIM
                    put_blight((x, y, z), c)
                if (f < 0.05 or f > 0.95) and ox == 0:
                    for z in range(base + 1 + h, base + 3 + h):
                        put_blight((x, y, z), BONE if z < base + 2 + h else BONE_DARK)

    # Raised veins crawling from the roots over the whole animal.
    rng = random.Random(35)
    walkers = []
    for k in range(11):
        walkers.append([float(my + rng.uniform(-3, 3)), rng.uniform(-0.5, 0.5) + (k % 2) * 0.0, rng.choice((-1, 1)) * rng.uniform(0.5, 1.0),
                        rng.uniform(0.02, 0.06) * rng.choice((-1, 1)), rng.randint(50, 110)])
    vein_steps = 0
    while walkers and vein_steps < 4000:
        vein_steps += 1
        nxt = []
        for wk in walkers:
            y, theta, dy, dtheta, life = wk
            y += dy * rng.uniform(0.4, 0.9)
            theta += dtheta + rng.uniform(-0.05, 0.05)
            theta = max(-2.5, min(2.5, theta))
            life -= 1
            iy = int(round(y))
            if iy < 1 or iy > 98 or life <= 0:
                continue
            cell = surface_out(iy, theta)
            if cell is not None:
                put_blight(cell, ROSE if H(*cell, 36) > 0.55 else (crust_b if H(*cell, 38) > 0.5 else crust_a))
                if H(*cell, 37) > 0.7:
                    side = (cell[0], cell[1] + 1, cell[2])
                    put_blight(side, crust_a)
            wk[:] = [y, theta, dy, dtheta, life]
            nxt.append(wk)
            if rng.random() < 0.015 and len(walkers) + len(nxt) < 60:
                nxt.append([y, theta, dy * rng.uniform(0.6, 1.2), -dtheta * 1.5, int(life * 0.6)])
        walkers = nxt

    # Pustules: knots of crust with glowing hearts along the flanks.
    for k in range(14):
        y = rng.randint(6, 92)
        theta = rng.uniform(0.6, 2.2) * rng.choice((-1, 1))
        cell = surface_out(y, theta)
        if cell is None:
            continue
        rad = rng.uniform(1.2, 2.4)
        cx, cy, cz = cell
        R = int(math.ceil(rad))
        for dx in range(-R, R + 1):
            for dy in range(-R, R + 1):
                for dz in range(-R, R + 1):
                    if dx * dx + dy * dy + dz * dz <= rad * rad:
                        key = (cx + dx, cy + dy, cz + dz)
                        inner = dx * dx + dy * dy + dz * dz <= (rad * 0.32) ** 2
                        put_blight(key, ROSE if inner else crust(cx + dx, cy + dy, cz + dz))

    blight_parts = {"Blight_" + name: {} for name in WHALE_ORIGINS if name != "Flukes"}
    for key, col in blight.items():
        part = whale_part(key[1])
        if part == "Flukes":
            continue
        blight_parts["Blight_" + part][key] = col

    # ------------------------------------------------------------------ objects
    whale_coll = collection("Whale")
    blight_coll = collection("Blight")
    all_with_blight = body_cells | set(blight.keys())
    objects = []
    for name, origin in WHALE_ORIGINS.items():
        objects.append(mm.build_object(name, parts[name], occupied, origin, 1.0))
    for name, origin in fin_origins.items():
        objects.append(mm.build_object(name, parts[name], occupied, origin, 1.0))
    objects.append(empty("Front", (0, -6, 0)))
    # Markers that let the game map voxel coordinates onto the imported model exactly.
    objects.append(empty("Mark_O", (0, 0, 0)))
    objects.append(empty("Mark_X", (10, 0, 0)))
    objects.append(empty("Mark_Y", (0, 10, 0)))
    objects.append(empty("Mark_Z", (0, 0, 10)))
    mount_z = top[MOUNT]
    while (MOUNT[0], MOUNT[1], mount_z + 1) in blight:
        mount_z += 1
    objects.append(empty("Parasite_Mount", (MOUNT[0] + 0.5, MOUNT[1] + 0.5, mount_z + 1)))
    objects.append(empty("Rider_Seat", (0.5, 12.5, top[(0, 12)] + 1)))
    into(whale_coll, objects)

    blight_objects = []
    for name, cells in blight_parts.items():
        origin = WHALE_ORIGINS[name[len("Blight_"):]]
        blight_objects.append(mm.build_object(name, cells, all_with_blight, origin, 1.0))
    into(blight_coll, blight_objects)
    print("whale voxels", len(body_cells), "blight voxels", len(blight))
    return {
        "whale": whale_coll,
        "blight": blight_coll,
        "body_cells": body_cells,
        "blight_cells": set(blight.keys()),
        "mount": (MOUNT[0] + 0.5, MOUNT[1] + 0.5, mount_z + 1),
        "seat": (0.5, 12.5, top[(0, 12)] + 1),
    }


# ---------------------------------------------------------------------------------------------- the Tenant

P_SCALE = 0.35  # metres per voxel for the parasite and its tentacles


def ellipsoid(cells, center, radii, color_fn, carve=None):
    cx, cy, cz = center
    rx, ry, rz = radii
    for x in range(int(cx - rx) - 1, int(cx + rx) + 2):
        for y in range(int(cy - ry) - 1, int(cy + ry) + 2):
            for z in range(int(cz - rz) - 1, int(cz + rz) + 2):
                d = ((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 + ((z + 0.5 - cz) / rz) ** 2
                if d <= 1.0 and (carve is None or not carve(x, y, z)):
                    cells[(x, y, z)] = color_fn(x, y, z)


def chitin(x, y, z, seed=40):
    n = vnoise(x, y, z, seed, 3.0)
    c = CHITIN if n > 0.42 else CHITIN_DARK
    if n > 0.72:
        c = CHITIN_LIGHT
    if crack(x, y, z, seed + 1, 5.0, 0.012):
        c = ROSE
    return shade(c, 0.94 + H(x, y, z, seed + 2) * 0.1)


def eye_ball(center, radius, iris_r, slit):
    """An eye looking along -Y: rose-lit sclera, amber iris, black pupil (a vertical slit or a dot)."""
    cells = {}
    cx, cy, cz = center
    R = int(math.ceil(radius)) + 1
    for x in range(int(cx) - R, int(cx) + R + 1):
        for y in range(int(cy) - R, int(cy) + R + 1):
            for z in range(int(cz) - R, int(cz) + R + 1):
                px, py, pz = x + 0.5 - cx, y + 0.5 - cy, z + 0.5 - cz
                if px * px + py * py + pz * pz > radius * radius:
                    continue
                c = C(0.9, 0.32, 0.5, 0.75)
                if py < 0:
                    rr = math.hypot(px, pz)
                    if rr < iris_r:
                        c = AMBER
                        pupil = (abs(px) < max(0.6, iris_r * 0.22) and abs(pz) < iris_r * 0.85) if slit else rr < iris_r * 0.45
                        if pupil:
                            c = PUPIL
                    elif rr > radius * 0.9:
                        c = C(0.55, 0.16, 0.3, 0.3)
                cells[(x, y, z)] = c
    return cells


def build_parasite():
    coll = collection("Parasite")
    root, trunk, head, jaw = {}, {}, {}, {}
    rng = random.Random(41)

    # Root: a flared stump with roots spreading over the deck and diving into the crust.
    for z in range(0, 8):
        r = 9.5 - z * 0.6
        for x in range(-11, 12):
            for y in range(-11, 12):
                wob = (vnoise(x, y, z, 42, 3.0) - 0.5) * 2.4
                if math.hypot(x + 0.5, y + 0.5) <= r + wob:
                    root[(x, y, z)] = chitin(x, y, z, 43)
    for k in range(7):
        a = k * math.tau / 7 + rng.uniform(-0.3, 0.3)
        length = rng.randint(12, 19)
        for t in range(length):
            px = math.cos(a) * (7 + t) + math.sin(t * 0.4 + k) * 1.2
            py = math.sin(a) * (7 + t) + math.cos(t * 0.3 + k) * 1.2
            pz = max(-1.0, 2.2 - t * 0.22)
            thick = 2 if t < length * 0.6 else 1
            for ox in range(thick):
                for oy in range(thick):
                    for oz in range(thick):
                        key = (int(math.floor(px)) + ox, int(math.floor(py)) + oy, int(math.floor(pz)) + oz)
                        root[key] = ROSE if (t % 5 == 2 and oz == thick - 1) else chitin(*key, seed=44)

    # Trunk: hunched, leaning toward its prey, ribbed like a beetle's belly.
    lean = 0.3
    for z in range(8, 22):
        cy = -(z - 8) * lean
        rx = 7.6 - (z - 8) * 0.13
        ry = 6.6 - (z - 8) * 0.1
        rib = (z % 3 == 0)
        if rib:
            rx += 0.6
            ry += 0.6
        for x in range(-9, 10):
            for y in range(-15, 9):
                d = ((x + 0.5) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2
                if d <= 1.0:
                    c = chitin(x, y, z, 45)
                    if rib:
                        c = shade(c, 0.7)
                    if y + 0.5 - cy < -ry * 0.55 and abs(x) < rx * 0.5 and not rib:
                        c = FLESH if not crack(x, y, z, 46, 3.0, 0.02) else ROSE
                    trunk[(x, y, z)] = c
    socket_z = 18
    top_cy = -(socket_z - 8) * lean
    sockets = [(-5.5, top_cy - 3.0), (5.5, top_cy - 3.0), (-5.0, top_cy + 3.5), (5.0, top_cy + 3.5)]
    for sx, sy in sockets:
        ellipsoid(trunk, (sx, sy, socket_z), (2.8, 2.8, 2.6), lambda x, y, z: chitin(x, y, z, 47))

    # Head: wide and heavy, with the face on its front (-Y).
    neck_z = 22
    neck_y = -(neck_z - 8) * lean
    hc = (0.0, neck_y - 2.5, neck_z + 8.5)
    face_y = hc[1] - 7.2
    eye_c = (0.0, face_y + 1.2, hc[2] + 1.0)
    small = []
    for i in range(8):
        ang = math.radians(22.5 + i * 45)
        ex = math.cos(ang) * 8.0
        ez = math.sin(ang) * 6.6 + 1.0
        small.append((ex, face_y + 2.4 + abs(ex) * 0.18, hc[2] + ez))

    def in_socket(x, y, z):
        p = (x + 0.5, y + 0.5, z + 0.5)
        if (p[0] - eye_c[0]) ** 2 + (p[1] - eye_c[1]) ** 2 + (p[2] - eye_c[2]) ** 2 < 4.4 ** 2:
            return True
        for s in small:
            if (p[0] - s[0]) ** 2 + (p[1] - s[1]) ** 2 + (p[2] - s[2]) ** 2 < 2.15 ** 2:
                return True
        # The mouth cavity.
        if abs(p[0]) < 7.0 and hc[2] - 8.5 < p[2] < hc[2] - 4.5 and p[1] < face_y + 4.0:
            return True
        return False

    def head_color(x, y, z):
        c = chitin(x, y, z, 48)
        # Darker around the eyes, so they read from far away.
        p = (x + 0.5, y + 0.5, z + 0.5)
        if (p[0] - eye_c[0]) ** 2 + (p[2] - eye_c[2]) ** 2 < 5.6 ** 2 and p[1] < face_y + 2:
            c = CHITIN_DARK
        return c

    ellipsoid(head, hc, (11.8, 8.8, 10.2), head_color, in_socket)
    # Cut the front flatter so the face reads as a face.
    for key in [k for k in head if k[1] + 0.5 < face_y - 0.6]:
        del head[key]
    # The brow: heavy, and raised on one side. It is pleased with itself.
    for x in range(-7, 8):
        lift = 1 if x < 0 else 0
        for z in (int(eye_c[2] + 4.2) + lift, int(eye_c[2] + 5.2) + lift):
            head[(x, int(face_y) - 1, z)] = CHITIN_DARK if abs(x) < 6 else CHITIN
    # Upper teeth hanging into the mouth.
    for x in range(-6, 7):
        if H(x, 0, 0, 49) > 0.35:
            length = 1 + int(H(x, 1, 0, 50) * 2.5)
            for k in range(length):
                head[(x, int(face_y) + 1, int(hc[2] - 4.5) - k)] = BONE if k < length - 1 else BONE_DARK
    for x in range(-7, 8):
        for y in range(int(face_y), int(face_y) + 5):
            head[(x, y, int(hc[2] - 4.5))] = head.get((x, y, int(hc[2] - 4.5)), MOUTH)
    # Inside of the mouth: dark, with a rose glow at the back of the throat.
    for x in range(-6, 7):
        for z in range(int(hc[2] - 8.5), int(hc[2] - 4.5)):
            head[(x, int(face_y) + 5, z)] = ROSE_DIM if abs(x) < 2 and z > hc[2] - 7.5 else MOUTH
    # A crown of bone spines, swept back. Grown, not crystal.
    for k in range(9):
        a = math.radians(-70 + k * 17.5)
        bx = math.sin(a) * 8.0
        by = hc[1] + 1.0 + math.cos(a) * 2.5 + abs(bx) * 0.25
        bz = hc[2] + 6.5 - abs(bx) * 0.35
        height = 5 + int(H(k, 0, 0, 51) * 6) + (3 if k == 4 else 0)
        for s in range(height):
            t = s / height
            rad = 1.6 * (1 - t) + 0.3
            sx = bx + bx * 0.05 * s
            sy = by + s * 0.45
            sz = bz + s
            for x in range(int(sx - rad) - 1, int(sx + rad) + 2):
                for y in range(int(sy - rad) - 1, int(sy + rad) + 2):
                    if math.hypot(x + 0.5 - sx, y + 0.5 - sy) <= rad:
                        col = mixc(BONE, BONE_DARK, t * 1.2)
                        if s == 0:
                            col = ROSE_DIM
                        head[(x, y, int(sz))] = col
    # Hair-thin tendrils hanging from the sides of the head.
    for k in range(10):
        side = -1 if k % 2 == 0 else 1
        x = side * 10.0
        y = hc[1] + rng.uniform(-4, 4)
        z = hc[2] + rng.uniform(-4, 3)
        for s in range(rng.randint(8, 14)):
            x += side * rng.uniform(0.1, 0.5)
            y += rng.uniform(-0.4, 0.4)
            z -= rng.uniform(0.7, 1.0)
            head[(int(math.floor(x)), int(math.floor(y)), int(math.floor(z)))] = CHITIN_DARK if s % 4 else ROSE_DIM

    # Jaw: a slack lower jaw with upturned teeth, hinged at the back.
    hinge = (0.0, hc[1] + 1.5, hc[2] - 5.0)
    for x in range(-8, 9):
        for y in range(int(face_y) - 1, int(hc[1] + 3)):
            for z in range(int(hc[2] - 11.5), int(hc[2] - 8.0)):
                d = ((x + 0.5) / 8.4) ** 2 + ((y + 0.5 - (face_y + 4)) / 6.0) ** 2 + ((z + 0.5 - (hc[2] - 8.5)) / 3.4) ** 2
                if d <= 1.0:
                    jaw[(x, y, z)] = chitin(x, y, z, 52)
    for x in range(-6, 7):
        if H(x, 2, 0, 53) > 0.4:
            for k in range(1 + int(H(x, 3, 0, 54) * 2)):
                jaw[(x, int(face_y) + 1, int(hc[2] - 8.5) + k)] = BONE
    for x in range(-6, 7):
        jaw[(x, int(face_y) + 3, int(hc[2] - 9.0))] = MOUTH

    occupied = set(root) | set(trunk) | set(head) | set(jaw)
    objects = [
        mm.build_object("Root", root, occupied, (0, 0, 0), P_SCALE),
        mm.build_object("Trunk", trunk, occupied, (0, 0, 8), P_SCALE),
        mm.build_object("Head", head, occupied, (0, int(round(neck_y)), neck_z), P_SCALE),
        mm.build_object("Jaw", jaw, occupied, (0, int(round(hinge[1])), int(round(hinge[2]))), P_SCALE),
    ]
    # Eyes are their own parts so each can blink, follow the player and burst.
    eye_cells = eye_ball(eye_c, 4.2, 3.0, True)
    objects.append(mm.build_object("Eye_C", eye_cells, set(eye_cells), tuple(int(round(v)) for v in eye_c), P_SCALE))
    for i, s in enumerate(small):
        cells = eye_ball(s, 2.0, 1.3, False)
        objects.append(mm.build_object(f"Eye_{i}", cells, set(cells), tuple(int(round(v)) for v in s), P_SCALE))
    for i, (sx, sy) in enumerate(sockets):
        outward = Vector((sx, sy - top_cy, 0)).normalized()
        e = empty(f"Socket_{i}", ((sx + outward.x * 2.0) * P_SCALE, (sy + outward.y * 2.0) * P_SCALE, socket_z * P_SCALE))
        objects.append(e)
    into(coll, objects)
    root_trunk_cells = set(root) | set(trunk)
    return coll, root_trunk_cells, sockets, socket_z, top_cy


def build_tentacle():
    coll = collection("Tentacle")
    seg_len = 7
    segments = [dict() for _ in range(6)]
    eye_center = (4 * seg_len + 3.5, 0.0, 2.6)

    def radius(x):
        return 3.0 - x * 0.046

    for x in range(0, seg_len * 6):
        r = radius(x + 0.5)
        seg = x // seg_len
        for y in range(-4, 5):
            for z in range(-4, 5):
                if (y + 0.5) ** 2 + (z + 0.5) ** 2 > r * r:
                    continue
                p = (x + 0.5 - eye_center[0], y + 0.5 - eye_center[1], z + 0.5 - eye_center[2])
                if p[0] ** 2 + p[1] ** 2 + p[2] ** 2 < 2.3 ** 2:
                    continue
                c = chitin(x, y, z, 60)
                if x % seg_len == 0:
                    c = shade(c, 0.6)
                if z + 0.5 < -r * 0.55:
                    c = FLESH
                    if x % 3 == 1 and abs(y + 0.5) < 1.2:
                        c = ROSE
                segments[seg][(x, y, z)] = c
    # A ball at each joint, so the segments stay closed when the tentacle bends.
    for seg in range(1, 6):
        x0 = seg * seg_len
        r = radius(x0)
        for x in range(x0 - 3, x0 + 1):
            for y in range(-4, 5):
                for z in range(-4, 5):
                    if (x + 0.5 - x0) ** 2 + (y + 0.5) ** 2 + (z + 0.5) ** 2 <= r * r and (x, y, z) not in segments[seg - 1]:
                        segments[seg][(x, y, z)] = shade(chitin(x, y, z, 61), 0.7)
            for y in range(-4, 5):
                for z in range(-4, 5):
                    if (y + 0.5) ** 2 + (z + 0.5) ** 2 <= (r * 0.95) ** 2 and (x0 - 1, y, z) in segments[seg - 1]:
                        segments[seg][(x0 - 1, y, z)] = segments[seg - 1].pop((x0 - 1, y, z))
    # An eyelid of chitin around the wrist eye.
    for x in range(int(eye_center[0]) - 3, int(eye_center[0]) + 4):
        for y in range(-3, 4):
            z = 2
            p = (x + 0.5 - eye_center[0], y + 0.5)
            if 2.0 < math.hypot(*p) < 3.1:
                segments[4][(x, y, z)] = CHITIN_DARK
    # Hooked claws at the tip.
    claws = {}
    for k, ang in enumerate((-0.6, 0.0, 0.6)):
        for t in range(9):
            x = seg_len * 6 + t * 0.9
            y = math.sin(ang) * t * 0.55
            z = -0.05 * t * t + (0.6 if k == 1 else 0.0)
            key = (int(math.floor(x)), int(math.floor(y)), int(math.floor(z)))
            claws[key] = BONE if t < 6 else BONE_DARK
    segments[5].update(claws)
    eye_cells = eye_ball(eye_center, 2.1, 1.4, True)
    occupied = set(eye_cells)
    for s in segments:
        occupied |= set(s)
    objects = []
    for i, s in enumerate(segments):
        objects.append(mm.build_object(f"Seg_{i}", s, occupied, (i * seg_len, 0, 0), P_SCALE))
    # The wrist eye looks up (+Z) in the tentacle's rest pose; rotate its cells so the iris faces +Z.
    up_eye = {}
    for (x, y, z), c in eye_cells.items():
        dx, dy, dz = x - int(eye_center[0]), y - int(eye_center[1]), z - int(eye_center[2])
        up_eye[(int(eye_center[0]) + dx, int(eye_center[1]) + dz, int(eye_center[2]) - dy)] = c
    objects.append(mm.build_object("Eye", up_eye, set(up_eye), tuple(int(round(v)) for v in eye_center), P_SCALE))
    into(coll, objects)
    return coll


def build_lodger():
    """A dog-sized tick: ridged back, one rose eye, six legs. Faces -Y."""
    coll = collection("Lodger")
    scale = 0.12
    body = {}

    def body_color(x, y, z):
        c = chitin(x, y, z, 70)
        if z > 6 and y % 3 == 0:
            c = BONE_DARK
        if z < 3:
            c = FLESH
        return c

    ellipsoid(body, (0.0, 0.0, 5.0), (6.2, 8.2, 4.6), body_color)
    ellipsoid(body, (0.0, -7.5, 4.6), (3.8, 3.0, 3.2), lambda x, y, z: chitin(x, y, z, 71))
    eye = eye_ball((0.0, -10.0, 5.5), 1.9, 1.3, True)
    for k in eye:
        body.pop(k, None)
    body.update(eye)
    for side in (-1, 1):
        for t in range(5):
            key = (side * (1 + t // 2), -11 - t // 2, 3 - (t // 3))
            body[key] = BONE if t < 4 else BONE_DARK
    legs = {}
    leg_origins = {}
    for side, label in ((-1, "L"), (1, "R")):
        for i in range(3):
            hip = (side * 5, -4 + i * 4, 4)
            cells = {}
            pts = [(0, 0, 0), (side * 4, (i - 1) * 1.5, 3), (side * 7, (i - 1) * 2.5, -4)]
            for a, b in zip(pts, pts[1:]):
                n = 10
                for s in range(n + 1):
                    f = s / n
                    p = tuple(a[j] + (b[j] - a[j]) * f for j in range(3))
                    key = (hip[0] + int(math.floor(p[0])), hip[1] + int(math.floor(p[1])), hip[2] + int(math.floor(p[2])))
                    cells[key] = CHITIN_DARK if p[2] > -3 else BONE_DARK
            name = f"Leg_{label}{i}"
            legs[name] = cells
            leg_origins[name] = hip
    occupied = set(body)
    for cells in legs.values():
        occupied |= set(cells)
    objects = [mm.build_object("Body", body, occupied, (0, 0, 0), scale)]
    for name, cells in legs.items():
        objects.append(mm.build_object(name, cells, occupied, leg_origins[name], scale))
    objects.append(empty("Front", (0, -1.0, 0.5)))
    into(coll, objects)
    return coll


def build_brood_sac():
    coll = collection("BroodSac")
    scale = 0.22
    cells = {}
    for z in range(0, 4):
        for x in range(-2, 2):
            for y in range(-2, 2):
                cells[(x, y, z)] = CHITIN_DARK

    def membrane(x, y, z):
        c = CHITIN if vnoise(x, y, z, 80, 2.5) > 0.45 else FLESH
        if crack(x, y, z, 81, 3.0, 0.03):
            c = ROSE
        if H(x, y, z, 82) > 0.97:
            c = AMBER
        return c

    ellipsoid(cells, (0.0, 0.0, 9.5), (5.4, 5.4, 6.6), membrane)
    for x in range(-1, 1):
        for y in range(-1, 1):
            cells[(x, y, 16)] = MOUTH
    into(coll, [mm.build_object("Sac", cells, set(cells), (0, 0, 0), scale)])
    return coll


def build_rider():
    """The player as a small blocky figure, seated, for the flight on the freed whale. Faces -Y."""
    coll = collection("Rider")
    scale = 1.8 / 32.0
    jacket = C(0.55, 0.18, 0.14)
    jacket_dark = C(0.42, 0.13, 0.1)
    trousers = C(0.25, 0.22, 0.27)
    boots = C(0.2, 0.14, 0.1)
    skin = C(0.86, 0.66, 0.52)
    hair = C(0.3, 0.19, 0.12)
    pack = C(0.44, 0.31, 0.18)
    brass = C(0.85, 0.65, 0.32)

    def box(cells, x0, x1, y0, y1, z0, z1, color_fn):
        for x in range(x0, x1):
            for y in range(y0, y1):
                for z in range(z0, z1):
                    cells[(x, y, z)] = color_fn(x, y, z)

    body = {}
    box(body, -4, 4, -2, 2, 0, 12, lambda x, y, z: jacket if (z > 1 and abs(x) < 3) or H(x, y, z, 90) > 0.2 else jacket_dark)
    box(body, -4, 4, -2, 2, 0, 1, lambda x, y, z: C(0.32, 0.22, 0.14))  # belt
    box(body, -3, 3, 2, 5, 3, 11, lambda x, y, z: pack if z != 7 else shade(pack, 0.7))
    # Legs, seated: thighs forward, shins hanging down.
    box(body, -4, 0, -12, -2, -4, 0, lambda x, y, z: trousers)
    box(body, 0, 4, -12, -2, -4, 0, lambda x, y, z: trousers)
    box(body, -4, 0, -12, -8, -14, -4, lambda x, y, z: boots if z < -10 else trousers)
    box(body, 0, 4, -12, -8, -14, -4, lambda x, y, z: boots if z < -10 else trousers)
    head = {}
    box(head, -4, 4, -4, 4, 12, 20, lambda x, y, z: hair if z >= 18 or y >= 2 or (z >= 16 and abs(x) == 4) else skin)
    head[(-2, -5, 15)] = C(0.1, 0.07, 0.06)
    head[(1, -5, 15)] = C(0.1, 0.07, 0.06)
    for x in range(-4, 4):
        head[(x, -5, 18)] = hair
    arms = {}
    for side, name in ((-1, "Arm_L"), (1, "Arm_R")):
        cells = {}
        x0 = 4 if side > 0 else -8
        box(cells, x0, x0 + 4, -2, 2, 0, 12, lambda x, y, z: skin if z < 2 else jacket)
        arms[name] = cells
    lantern = {}
    box(lantern, -1, 2, -1, 2, -6, -1, lambda x, y, z: C(1.0, 0.76, 0.36, 1.0) if -5 < z < -2 and abs(x) < 1 else brass)
    lantern[(0, 0, 0)] = brass
    occupied = set(body) | set(head) | set(lantern)
    for cells in arms.values():
        occupied |= set(cells)
    objects = [
        mm.build_object("Body", body, occupied, (0, 0, 0), scale),
        mm.build_object("Head", head, occupied, (0, 0, 12), scale),
        mm.build_object("Arm_L", arms["Arm_L"], occupied, (-6, 0, 11), scale),
        mm.build_object("Arm_R", arms["Arm_R"], occupied, (6, 0, 11), scale),
        mm.build_object("Lantern", lantern, occupied, (0, 0, 0), scale),
    ]
    objects[-1].location = (6 * scale, -10 * scale, 2 * scale)
    into(coll, objects)
    return coll


# ---------------------------------------------------------------------------------------------- deck data

def write_deck(whale, parasite_cells):
    """Solid voxel runs per column of the whale's back: 0 = body, 1 = blight, 2 = the Tenant's stump."""
    mount = whale["mount"]
    para = set()
    for (x, y, z) in parasite_cells:
        wx = mount[0] + (x + 0.5) * P_SCALE
        wy = mount[1] + (y + 0.5) * P_SCALE
        wz = mount[2] + (z + 0.5) * P_SCALE
        para.add((int(math.floor(wx)), int(math.floor(wy)), int(math.floor(wz))))
    layers = [(0, whale["body_cells"]), (1, whale["blight_cells"] - whale["body_cells"]), (2, para - whale["body_cells"] - whale["blight_cells"])]
    lines = ["# The Shift whale deck: x y zMin zMax kind (whale voxels; kind 0 body, 1 blight, 2 parasite)"]
    runs = 0
    for kind, cells in layers:
        columns = {}
        for (x, y, z) in cells:
            if y > DECK_MAX_Y or y < 0:
                continue
            columns.setdefault((x, y), []).append(z)
        for (x, y), zs in sorted(columns.items()):
            zs.sort()
            start = prev = zs[0]
            for z in zs[1:] + [None]:
                if z is not None and z == prev + 1:
                    prev = z
                    continue
                lines.append(f"{x} {y} {start} {prev} {kind}")
                runs += 1
                if z is not None:
                    start = prev = z
    path = os.path.join(FBX_OUT, "WhaleDeck.txt")
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    print("deck runs", runs, "->", path)


# ---------------------------------------------------------------------------------------------- previews

def vertex_color_material():
    mat = bpy.data.materials.new("Voxel")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    attr = nodes.new("ShaderNodeVertexColor")
    attr.layer_name = "Col"
    bsdf = nodes.new("ShaderNodeBsdfDiffuse")
    emit = nodes.new("ShaderNodeEmission")
    add = nodes.new("ShaderNodeAddShader")
    sep = nodes.new("ShaderNodeMath")
    sep.operation = "MULTIPLY"
    sep.inputs[1].default_value = 2.5
    links.new(attr.outputs["Color"], bsdf.inputs["Color"])
    links.new(attr.outputs["Color"], emit.inputs["Color"])
    links.new(attr.outputs["Alpha"], sep.inputs[0])
    links.new(sep.outputs[0], emit.inputs["Strength"])
    links.new(bsdf.outputs[0], add.inputs[0])
    links.new(emit.outputs[0], add.inputs[1])
    links.new(add.outputs[0], out.inputs["Surface"])
    return mat


def setup_render(world_top, world_horizon):
    scene = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    for candidate in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "BLENDER_WORKBENCH"):
        if candidate in engines:
            scene.render.engine = candidate
            break
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = False
    try:
        scene.view_settings.view_transform = "AgX"
    except TypeError:
        pass
    if scene.render.engine == "BLENDER_WORKBENCH":
        scene.display.shading.color_type = "VERTEX"
        scene.display.shading.light = "STUDIO"
    else:
        try:
            scene.eevee.taa_render_samples = 24
        except AttributeError:
            pass
    world = bpy.data.worlds.new("Sky")
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    coord = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(coord.outputs["Generated"], sep.inputs["Vector"])
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (*world_horizon, 1)
    ramp.color_ramp.elements[1].position = 0.6
    ramp.color_ramp.elements[1].color = (*world_top, 1)
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 0.9
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    scene.world = world
    sun_data = bpy.data.lights.new("Sun", "SUN")
    sun_data.energy = 3.2
    sun_data.color = (1.0, 0.82, 0.62)
    sun = bpy.data.objects.new("Sun", sun_data)
    scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(55), 0, math.radians(-40))
    cam_data = bpy.data.cameras.new("Camera")
    cam_data.lens = 35
    cam_data.clip_end = 2000
    cam = bpy.data.objects.new("Camera", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


def show_only(collections):
    keep = set()
    for coll in collections:
        for o in coll.all_objects:
            keep.add(o.name)
    for o in bpy.data.objects:
        if o.type in ("MESH", "EMPTY"):
            o.hide_render = o.name not in keep


def frame(cam, target, direction, distance, lens=35):
    cam.data.lens = lens
    d = Vector(direction).normalized()
    cam.location = Vector(target) + d * distance
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()


def bounds(collections):
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for coll in collections:
        for o in coll.all_objects:
            if o.type != "MESH" or o.hide_render:
                continue
            for corner in o.bound_box:
                w = o.matrix_world @ Vector(corner)
                lo = Vector((min(lo.x, w.x), min(lo.y, w.y), min(lo.z, w.z)))
                hi = Vector((max(hi.x, w.x), max(hi.y, w.y), max(hi.z, w.z)))
    return (lo + hi) * 0.5, (hi - lo).length * 0.5


def render(name):
    path = os.path.join(PREVIEW_OUT, name + ".png")
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("rendered", path)


def pose_tentacle(tentacle_coll, base_matrix, bends, target_coll):
    """Builds a bent tentacle from linked copies of its segments: each bend is (yaw, pitch) in degrees."""
    seg_len = 7 * P_SCALE
    m = base_matrix.copy()
    for i in range(6):
        yaw, pitch = bends[i]
        m = m @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(pitch), 4, "Y")
        src = next(o for o in tentacle_coll.all_objects if o.name == f"Seg_{i}")
        dup = src.copy()
        dup.matrix_world = m.copy()
        target_coll.objects.link(dup)
        if i == 4:
            eye = next(o for o in tentacle_coll.all_objects if o.name == "Eye")
            e = eye.copy()
            local = Vector(eye.location) - Vector(src.location)
            e.matrix_world = m @ Matrix.Translation(local)
            target_coll.objects.link(e)
        m = m @ Matrix.Translation((seg_len, 0, 0))


def make_previews(colls, whale, sockets, socket_z, top_cy):
    mat = vertex_color_material()
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.data.materials.clear()
            o.data.materials.append(mat)
    cam = setup_render((0.34, 0.42, 0.62), (1.0, 0.7, 0.45))

    # Mount the Tenant on the whale and pose its tentacles, in a separate collection, for the composite shots.
    pose = collection("PreviewPose")
    mount = Vector(whale["mount"])
    for o in colls["parasite"].all_objects:
        dup = o.copy()
        dup.matrix_world = Matrix.Translation(mount) @ o.matrix_world
        pose.objects.link(dup)
    bends = [
        [(0, -35), (0, -15), (10, 10), (10, 25), (15, 30), (10, 20)],
        [(0, -40), (0, -20), (-10, 5), (-15, 20), (-15, 35), (-10, 25)],
        [(0, -50), (0, 15), (0, 30), (5, 30), (10, 20), (0, 10)],
        [(0, -45), (0, 10), (0, 25), (-5, 30), (-10, 25), (0, 10)],
    ]
    for i, (sx, sy) in enumerate(sockets):
        yaw = math.degrees(math.atan2(sy - top_cy, sx))
        base = Matrix.Translation(mount + Vector((sx * P_SCALE, sy * P_SCALE, socket_z * P_SCALE))) @ Matrix.Rotation(math.radians(yaw), 4, "Z")
        pose_tentacle(colls["tentacle"], base, bends[i], pose)

    whale_c, blight_c = colls["whale"], colls["blight"]

    # The corrupted whale from afar, like the reference: low three-quarter view against the sunset.
    show_only([whale_c, blight_c, pose])
    center, radius = bounds([whale_c])
    frame(cam, center + Vector((0, 0, -4)), (-1.0, -0.55, -0.12), radius * 2.1, 35)
    render("boss-01-corrupted-whale")

    # The Tenant on the whale's back, from the deck in front of it.
    frame(cam, mount + Vector((0, -2, 7)), (0.35, -1.0, 0.18), 26, 30)
    render("boss-02-tenant-on-the-whale")

    # Its face up close.
    head = next(o for o in pose.all_objects if o.name.startswith("Eye_C"))
    frame(cam, head.matrix_world.translation, (0.12, -1.0, 0.05), 9.5, 50)
    render("boss-03-tenant-face")

    # The freed whale with its rider.
    show_only([whale_c])
    rider = collection("PreviewRider")
    seat = Vector(whale["seat"])
    for o in colls["rider"].all_objects:
        dup = o.copy()
        dup.matrix_world = Matrix.Translation(seat + Vector((0, 0, 0.8))) @ o.matrix_world
        rider.objects.link(dup)
    show_only([whale_c, rider])
    frame(cam, center + Vector((0, 0, -2)), (1.0, -0.65, 0.25), radius * 2.0, 35)
    render("boss-04-freed-whale")

    # Small models, each on its own.
    for key, label, direction, scale_k in (("lodger", "boss-05-lodger", (0.8, -1.0, 0.5), 3.2), ("sac", "boss-06-brood-sac", (0.7, -1.0, 0.3), 3.0),
                                           ("tentacle", "boss-07-tentacle", (0.2, -1.0, 0.6), 2.0), ("rider", "boss-08-rider", (0.8, -1.0, 0.3), 3.0)):
        show_only([colls[key]])
        c, r = bounds([colls[key]])
        frame(cam, c, direction, r * scale_k, 40)
        render(label)


# ---------------------------------------------------------------------------------------------- main

def main():
    mm.clear_scene()
    whale = build_whale_and_blight()
    parasite, parasite_cells, sockets, socket_z, top_cy = build_parasite()
    tentacle = build_tentacle()
    lodger = build_lodger()
    sac = build_brood_sac()
    rider = build_rider()

    export_collection(whale["whale"], "WhaleGreat.fbx")
    export_collection(whale["blight"], "WhaleBlight.fbx")
    export_collection(parasite, "Parasite.fbx")
    export_collection(tentacle, "Tentacle.fbx")
    export_collection(lodger, "Lodger.fbx")
    export_collection(sac, "BroodSac.fbx")
    export_collection(rider, "Rider.fbx")
    write_deck(whale, parasite_cells)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND_OUT, "boss.blend"))
    colls = {"whale": whale["whale"], "blight": whale["blight"], "parasite": parasite, "tentacle": tentacle, "lodger": lodger, "sac": sac, "rider": rider}
    if "--no-previews" not in sys.argv:
        make_previews(colls, whale, sockets, socket_z, top_cy)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND_OUT, "boss-previews.blend"))
    print("ALL_BOSS_MODELS_OK")


main()
