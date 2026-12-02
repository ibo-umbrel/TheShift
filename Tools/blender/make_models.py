"""
Builds The Shift's creature and prop models in Blender and exports them as FBX for Unity.

Run headless:
    blender -b --factory-startup -P Tools/blender/make_models.py -- <output folder>

Every model is made of voxels so it matches the block world. Colours and soft corner shading are baked into
vertex colours. Each moving part is its own object with its pivot at the joint, so Unity can animate it.
"""

import math
import os
import random
import sys

import bmesh
import bpy

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.getcwd(), "Assets/TheShift/Resources/Models")
os.makedirs(OUT, exist_ok=True)

FACES = [
    ((1, 0, 0), [(1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)]),
    ((-1, 0, 0), [(0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)]),
    ((0, 1, 0), [(0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0)]),
    ((0, -1, 0), [(0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)]),
    ((0, 0, 1), [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)]),
    ((0, 0, -1), [(0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0)]),
]


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def hash01(x, y, z, seed):
    h = (x * 73856093) ^ (y * 19349663) ^ (z * 83492791) ^ (seed * 2654435761)
    h &= 0xFFFFFFFF
    h ^= h >> 13
    h = (h * 0x5BD1E995) & 0xFFFFFFFF
    h ^= h >> 15
    return (h & 0xFFFFFF) / float(0xFFFFFF)


def ao_factor(occupied, cell, normal, corner):
    """Per-vertex ambient occlusion from the three cells around a face corner, like the block world."""
    nx, ny, nz = normal
    fx, fy, fz = cell[0] + nx, cell[1] + ny, cell[2] + nz
    axes = [a for a in range(3) if normal[a] == 0]
    offs = []
    for a in axes:
        d = [0, 0, 0]
        d[a] = 1 if corner[a] == 1 else -1
        offs.append(d)
    s1 = (fx + offs[0][0], fy + offs[0][1], fz + offs[0][2]) in occupied
    s2 = (fx + offs[1][0], fy + offs[1][1], fz + offs[1][2]) in occupied
    c = (fx + offs[0][0] + offs[1][0], fy + offs[0][1] + offs[1][1], fz + offs[0][2] + offs[1][2]) in occupied
    level = 0 if (s1 and s2) else 3 - (int(s1) + int(s2) + int(c))
    return (0.5, 0.68, 0.84, 1.0)[level]


def build_object(name, voxels, all_occupied, origin, scale, parent=None):
    """voxels: dict[(x,y,z)] -> (r,g,b). Creates a mesh object whose origin sits at `origin` (voxel coords)."""
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    color_layer = bm.loops.layers.color.new("Col")
    ox, oy, oz = origin
    vert_cache = {}

    def vert(p):
        if p not in vert_cache:
            vert_cache[p] = bm.verts.new(((p[0] - ox) * scale, (p[1] - oy) * scale, (p[2] - oz) * scale))
        return vert_cache[p]

    for (x, y, z), col in voxels.items():
        for normal, corners in FACES:
            n = (x + normal[0], y + normal[1], z + normal[2])
            if n in all_occupied:
                continue
            verts = [vert((x + c[0], y + c[1], z + c[2])) for c in corners]
            try:
                face = bm.faces.new(verts)
            except ValueError:
                continue
            shade = 1.0
            if normal == (0, 0, -1):
                shade = 0.78
            for loop, c in zip(face.loops, corners):
                a = ao_factor(all_occupied, (x, y, z), normal, c)
                # An optional fourth component is emission strength (the model shader reads it from alpha).
                alpha = col[3] if len(col) > 3 else 1.0
                loop[color_layer] = (col[0] * a * shade, col[1] * a * shade, col[2] * a * shade, alpha)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    # Every part stays a top-level object with its origin at its joint. The FBX exporter's "apply transform"
    # mangles child objects (stray rotations, offsets left in Blender axes), so the joint chain is rebuilt in
    # Unity instead (see ModelRig.cs). `parent` only documents which part a piece hangs from.
    obj.location = (ox * scale, oy * scale, oz * scale)
    obj["voxel_origin"] = list(origin)
    obj["rig_parent"] = parent.name if parent is not None else ""
    return obj


def add_empty(name, location, parent):
    e = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(e)
    e.location = location
    return e


def export(path, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        mesh_smooth_type="OFF",
        colors_type="SRGB",
        add_leaf_bones=False,
        bake_anim=False,
    )
    print("exported", path)


def mix(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t)


# ---------------------------------------------------------------------------------------------- whale

def whale_radius(s):
    keys = [(0, 4.5), (4, 7.5), (10, 9.5), (18, 10.5), (26, 10.2), (34, 8.6), (42, 6.2), (48, 4.4), (54, 3.0), (58, 2.4), (60, 2.2)]
    if s <= keys[0][0]:
        return keys[0][1]
    for (s0, r0), (s1, r1) in zip(keys, keys[1:]):
        if s <= s1:
            t = (s - s0) / (s1 - s0)
            t = t * t * (3 - 2 * t)
            return r0 + (r1 - r0) * t
    return keys[-1][1]


def build_whale():
    clear_scene()
    random.seed(7)
    back = (0.25, 0.32, 0.45)
    back_dark = (0.17, 0.22, 0.32)
    belly = (0.88, 0.83, 0.74)
    groove = (0.62, 0.58, 0.55)
    moss = (0.34, 0.47, 0.24)
    grass = (0.42, 0.58, 0.26)
    barnacle = (0.8, 0.78, 0.72)

    parts = {"Body_Front": {}, "Body_Mid": {}, "Tail_A": {}, "Tail_B": {}, "Flukes": {}, "Fin_L": {}, "Fin_R": {}}
    occupied = set()

    def part_for(s):
        if s < 30:
            return "Body_Front"
        if s < 44:
            return "Body_Mid"
        if s < 52:
            return "Tail_A"
        if s < 58:
            return "Tail_B"
        return "Flukes"

    def body_color(x, y, z, r):
        up = z / max(r, 1.0)
        c = mix(belly, back, max(0.0, min(1.0, (up + 0.25) * 1.6)))
        if up > 0.5 and hash01(x, y, z, 3) > 0.86:
            c = back_dark
        if up > 0.3 and hash01(x, y, z, 4) > 0.965:
            c = barnacle
        # Pleats along the throat.
        if up < -0.45 and 6 <= y <= 30 and x % 2 == 0:
            c = groove
        # Mouth line.
        if 1 <= y <= 15 and abs(up + 0.18) < 0.09 and abs(x) > r * 0.6:
            c = back_dark
        return c

    # Body: elliptical cross sections along y.
    for y in range(0, 60):
        r = whale_radius(y + 0.5)
        for x in range(-12, 13):
            for z in range(-12, 13):
                xx = (x + 0.5) / (r * 1.08)
                zz = (z + 0.5) / (r * (0.95 if z >= 0 else 0.82))
                if xx * xx + zz * zz <= 1.0:
                    parts[part_for(y)][(x, y, z)] = body_color(x, y, z, r)
                    occupied.add((x, y, z))

    # Eyes.
    for sx in (-1, 1):
        r = whale_radius(12)
        ex = int(round(sx * r * 0.98)) - (1 if sx > 0 else 0)
        for (dx, dz, col) in [(0, 0, (0.05, 0.05, 0.07)), (0, 1, (0.08, 0.08, 0.1))]:
            key = (ex, 12, dz)
            parts["Body_Front"][key] = col
            occupied.add(key)

    # Small dorsal hump.
    for y in range(38, 44):
        r = whale_radius(y)
        top = int(r * 0.95)
        h = 3 - abs(y - 41)
        for z in range(top, top + max(0, h)):
            for x in (-1, 0):
                parts["Body_Mid"][(x, y, z)] = back_dark
                occupied.add((x, y, z))

    # Flukes: wide horizontal tail.
    for y in range(58, 67):
        chord_t = (y - 58) / 8.0
        span = 3 + int(13 * math.sin(min(1.0, chord_t * 1.4) * math.pi * 0.5))
        for x in range(-span, span + 1):
            notch = abs(x) < 2 and y > 63
            if notch:
                continue
            sweep = int(abs(x) * 0.25)
            yy = y + sweep
            for z in (-1, 0):
                c = back if z == 0 else mix(belly, back, 0.4)
                if abs(x) > span - 2 and hash01(x, yy, z, 9) > 0.6:
                    c = barnacle
                parts["Flukes"][(x, yy, z)] = c
                occupied.add((x, yy, z))

    # Long pectoral fins sweeping back from the belly.
    for side, name in ((-1, "Fin_L"), (1, "Fin_R")):
        r = whale_radius(18)
        root_x = int(side * r * 0.9)
        for i in range(0, 24):
            width = max(1, int(5 - i * 0.16))
            y0 = 16 + int(i * 0.55)
            x = root_x + side * i
            z = int(-r * 0.45) - int(i * 0.18)
            for w in range(width):
                for t in (0, 1):
                    key = (x, y0 + w, z - t)
                    c = back if t == 0 else belly
                    if (i % 5 == 0 or hash01(x, y0 + w, z, 11) > 0.85) and t == 0:
                        c = barnacle
                    if key not in occupied:
                        parts[name][key] = c
                        occupied.add(key)

    # A small garden on the whale's back: turf, flowers and one wind-bent tree.
    garden = parts["Body_Front"]
    for y in range(12, 30):
        r = whale_radius(y + 0.5)
        top = int(math.floor(r * 0.95 - 0.5))
        for x in range(-6, 7):
            xx = (x + 0.5) / (r * 1.08)
            if xx * xx > 0.55:
                continue
            ztop = None
            for z in range(12, -1, -1):
                if (x, y, z) in occupied:
                    ztop = z
                    break
            if ztop is None:
                continue
            edge = abs(x) > 4 or y < 14 or y > 27
            if edge and hash01(x, y, 0, 21) > 0.5:
                garden[(x, y, ztop)] = moss
                continue
            garden[(x, y, ztop)] = grass if hash01(x, y, ztop, 22) > 0.3 else moss
            roll = hash01(x, y, ztop, 23)
            if roll > 0.9:
                key = (x, y, ztop + 1)
                garden[key] = (0.9, 0.3, 0.22) if roll > 0.95 else (0.96, 0.82, 0.3)
                occupied.add(key)
    trunk_base = None
    for z in range(14, 0, -1):
        if (0, 22, z) in occupied:
            trunk_base = z + 1
            break
    if trunk_base is not None:
        for k in range(5):
            key = (0 if k < 3 else -1, 22, trunk_base + k)
            garden[key] = (0.4, 0.28, 0.18)
            occupied.add(key)
        cz = trunk_base + 6
        for x in range(-4, 3):
            for y in range(19, 26):
                for z in range(cz - 2, cz + 2):
                    d = ((x + 1) / 3.2) ** 2 + ((y - 22) / 3.2) ** 2 + ((z - cz) / 2.0) ** 2
                    if d < 1.0 + (hash01(x, y, z, 31) - 0.5) * 0.5:
                        key = (x, y, z)
                        if key not in occupied:
                            garden[key] = mix((0.24, 0.4, 0.17), (0.4, 0.58, 0.24), hash01(x, y, z, 32))
                            occupied.add(key)

    scale = 1.0
    root = None
    front = build_object("Body_Front", parts["Body_Front"], occupied, (0, 0, 0), scale, root)
    mid = build_object("Body_Mid", parts["Body_Mid"], occupied, (0, 30, 0), scale, front)
    tail_a = build_object("Tail_A", parts["Tail_A"], occupied, (0, 44, 0), scale, mid)
    tail_b = build_object("Tail_B", parts["Tail_B"], occupied, (0, 52, 0), scale, tail_a)
    build_object("Flukes", parts["Flukes"], occupied, (0, 58, 0), scale, tail_b)
    r = whale_radius(18)
    build_object("Fin_L", parts["Fin_L"], occupied, (int(-r * 0.9), 17, int(-r * 0.45)), scale, front)
    build_object("Fin_R", parts["Fin_R"], occupied, (int(r * 0.9), 17, int(-r * 0.45)), scale, front)
    add_empty("Front", (0, -6, 0), root)
    export(os.path.join(OUT, "Whale.fbx"), list(bpy.context.scene.objects))


# ---------------------------------------------------------------------------------------------- tuft

def build_tuft():
    """A round moss creature with a seedling sprouting from its head. Faces -Y in Blender."""
    clear_scene()
    moss = (0.38, 0.55, 0.26)
    moss_dark = (0.27, 0.42, 0.19)
    moss_light = (0.5, 0.66, 0.32)
    cream = (0.95, 0.88, 0.72)
    eye = (0.05, 0.04, 0.05)
    body = {}
    occupied = set()
    cx, cz = -0.5, 4.3
    for x in range(-6, 6):
        for y in range(-6, 6):
            for z in range(0, 10):
                d = ((x + 0.5 - cx - 0.5) / 4.8) ** 2 + ((y + 0.5) / 4.6) ** 2 + ((z + 0.5 - cz) / 4.4) ** 2
                if d <= 1.0:
                    r = hash01(x, y, z, 41)
                    c = moss if r > 0.3 else (moss_dark if r > 0.12 else moss_light)
                    if z >= 7 and r > 0.6:
                        c = moss_light
                    body[(x, y, z)] = c
                    occupied.add((x, y, z))

    def front(x, z):
        ys = [y for (bx, y, bz) in occupied if bx == x and bz == z]
        return min(ys) if ys else None

    # Face: a cream patch, two eyes with a glint, and a small beak, all flush with the round front.
    for x in range(-3, 3):
        for z in range(2, 6):
            if abs(x + 0.5) + abs(z - 3.5) * 0.8 <= 2.6:
                y = front(x, z)
                if y is not None:
                    body[(x, y, z)] = cream
    for ex in (-3, 2):
        for z in (5, 6):
            y = front(ex, z)
            if y is not None:
                body[(ex, y, z)] = eye
        y = front(ex, 6)
        if y is not None:
            gx = ex + (1 if ex < 0 else -1)
            gy = front(gx, 6)
            if gy is not None:
                body[(gx, gy, 6)] = (0.98, 0.97, 0.94)
    for bx in (-1, 0):
        y = front(bx, 4)
        if y is not None:
            body[(bx, y - 1, 4)] = (0.86, 0.56, 0.24)
            occupied.add((bx, y - 1, 4))
    # Little feet.
    for fx in (-3, 2):
        for fy in (-2, -1):
            body[(fx, fy, -1)] = (0.32, 0.23, 0.15)
            occupied.add((fx, fy, -1))

    # A seedling sprout: short stem and two leaves curling outward.
    ears = {}
    stem = (0.36, 0.5, 0.22)
    for z in range(8, 12):
        for x in (-1, 0):
            ears[(x, 0, z)] = stem
            occupied.add((x, 0, z))
    leaf = [(1, 12), (2, 12), (2, 13), (3, 13), (3, 14), (4, 14)]
    for i, (lx, lz) in enumerate(leaf):
        shade = mix((0.42, 0.66, 0.28), (0.62, 0.8, 0.36), i / (len(leaf) - 1))
        for y in (0, -1):
            for side in (-1, 1):
                x = lx - 1 if side > 0 else -lx
                ears[(x, y, lz)] = shade
                occupied.add((x, y, lz))

    scale = 0.075
    b = build_object("Body", body, occupied, (0, 0, 0), scale, None)
    build_object("Ears", ears, occupied, (0, 0, 8), scale, b)
    add_empty("Front", (0, -0.6, 0.3), None)
    export(os.path.join(OUT, "Tuft.fbx"), list(bpy.context.scene.objects))


# ---------------------------------------------------------------------------------------------- pickaxe

def build_pickaxe():
    clear_scene()
    wood = (0.5, 0.34, 0.2)
    wood_dark = (0.36, 0.24, 0.14)
    wrap = (0.6, 0.46, 0.3)
    iron = (0.6, 0.6, 0.62)
    iron_dark = (0.4, 0.4, 0.44)
    brass = (0.85, 0.65, 0.32)
    voxels = {}
    occupied = set()
    for z in range(0, 15):
        c = wood if hash01(0, 0, z, 51) > 0.3 else wood_dark
        if 1 <= z <= 4:
            c = wrap if z % 2 == 0 else wood_dark
        voxels[(0, 0, z)] = c
        occupied.add((0, 0, z))
    for x in range(-6, 7):
        thick = 2 if abs(x) < 4 else 1
        for z in range(14, 14 + thick):
            c = iron if z == 14 else iron_dark
            if abs(x) <= 1:
                c = brass
            if abs(x) == 6:
                c = (0.8, 0.8, 0.82)
            voxels[(x, 0, z)] = c
            occupied.add((x, 0, z))
        if abs(x) >= 4:
            voxels[(x, 0, 13)] = iron_dark
            occupied.add((x, 0, 13))
    scale = 1.0 / 16.0
    root = None
    build_object("Pick_Mesh", voxels, occupied, (0, 0, 2), scale, root)
    export(os.path.join(OUT, "Pickaxe.fbx"), list(bpy.context.scene.objects))


if __name__ == "__main__":
    build_whale()
    build_tuft()
    build_pickaxe()
    print("ALL_MODELS_OK")
