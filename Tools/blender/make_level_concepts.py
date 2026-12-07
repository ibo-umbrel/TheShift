"""
Renders The Shift's level concept images in Blender, offline, from code only (no outside art).

Run headless from the project folder:
    blender -b --factory-startup -P Tools/blender/make_level_concepts.py -- <level> [output root]

<level> is a level number (1, 2) or "all". Images go to <output root>/<NNN>/ (default reference/concept/levels)
as PNG, named <NNN>-<two-digit index>-<what>.png so they sort in reading order:

    01-overview    the level as a whole, from where the climb is seen best
    02-silhouette  the level's outline against the sky, with every earlier level's outline in grey beside it
    03-palette     the block colours and the sky preset, with their values
    04-maneuvers   a plan of the route from above: each gap, what it asks of the player, and the rises
    05-landmark    the summit, the thing the player climbs towards

Level 1 already had painted concept art (references/concept): its overview and landmark are converted from those
images to PNG, and its silhouette, palette and maneuver plan are drawn here like every later level's.
The level numbers below mirror the level catalog (Assets/TheShift/Resources/Levels/LevelCatalog.json) and the
generators (WorldGenerator.cs, WorldGenerator.RimeSpindle.cs); see docs/level-playbook.md for the workflow.
"""

import math
import os
import sys

import bpy

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
WHICH = ARGS[0] if ARGS else "all"
ROOT = ARGS[1] if len(ARGS) > 1 else os.path.join(os.getcwd(), "reference", "concept", "levels")
OLD_CONCEPTS = os.path.join(os.getcwd(), "references", "concept")
WIDTH, HEIGHT = 1600, 900


# ---------------------------------------------------------------- level data (mirrors the catalog and generators)

def level1_islands():
    """Level 1, from WorldGenerator.DefineIslands: (name, x, z, top, radius, depth). Region origin (0, 0, 0)."""
    return [
        ("Meadow", 52, 46, 52, 12, 26),
        ("Steps", 73, 59, 58, 8.5, 24),
        ("Falls", 96, 87, 66, 15, 36),
        ("Hollow", 121, 113, 104, 12, 46),
        ("Garden", 100, 143, 121, 10, 26),
        ("Summit", 140, 168, 146, 14, 42),
    ]


L2_ORIGIN = (124, 127, 142)
PIPE_R = 2.3
TOOTH_R = 1.5


def snap(p):
    return (math.floor(p[0]) + 0.5, math.floor(p[1]) + 0.5)


def heading(deg):
    a = math.radians(deg)
    return (math.cos(a), math.sin(a))


def level2_layout():
    """The rime spindle's route, worked out the same way WorldGenerator.GenerateRimeSpindle does, in world units."""
    ox, oy, oz = L2_ORIGIN
    start = (20.5, 27.5)
    top = 19
    spindle = (103.5, 120.5)
    crown = 73
    stops = []  # (kind, x, z, top, radius)
    gate_dir = heading(22)
    gate_end = (start[0] + gate_dir[0] * 9.5, start[1] + gate_dir[1] * 9.5)
    stops.append(("gate", gate_end[0], gate_end[1], top, 1.5))
    at, boundary = gate_end, 0.0
    for h in (22, 18, 26, 20, 28, 22, 24):
        d = heading(h)
        at = snap((at[0] + d[0] * (boundary + 1.9 + PIPE_R + 0.35), at[1] + d[1] * (boundary + 1.9 + PIPE_R + 0.35)))
        boundary = PIPE_R + 0.35
        top += 1
        stops.append(("pipe", at[0], at[1], top, PIPE_R))
    d = heading(24)
    shelf = snap((at[0] + d[0] * (boundary + 2.2 + 8.5), at[1] + d[1] * (boundary + 2.2 + 8.5)))
    stops.append(("shelf", shelf[0], shelf[1], top, 8.5))
    beam_x = math.floor(shelf[0])
    beam_z0 = math.floor(shelf[1] + 8.5)
    beam_z1 = beam_z0 + 22
    tooth, boundary = (shelf[0], beam_z1), 0.0
    for rise, gap in zip((-2, -2, 1, 1, 1, 1), (2.4, 2.4, 1.8, 1.8, 1.8, 1.8)):
        tooth = snap((tooth[0], tooth[1] + boundary + gap + TOOTH_R))
        boundary = TOOTH_R
        top += rise
        stops.append(("tooth", tooth[0], tooth[1], top, TOOTH_R))
    first = snap((tooth[0], tooth[1] + boundary + 1.7 + PIPE_R + 0.35))
    ring_r = math.hypot(first[0] - spindle[0], first[1] - spindle[1])
    ang = math.atan2(first[1] - spindle[1], first[0] - spindle[0])
    step = 2 * math.asin((1.4 + 2 * (PIPE_R + 0.35)) * 0.5 / ring_r)
    for i in range(9):
        p = first if i == 0 else snap((spindle[0] + math.cos(ang) * ring_r, spindle[1] + math.sin(ang) * ring_r))
        top += 1
        stops.append(("ring", p[0], p[1], top, PIPE_R))
        ang -= step
    ang += step
    world = lambda x, z, y: (x + ox, z + oz, y + oy)
    return {
        "start": world(start[0], start[1], 19),
        "stops": [(k, x + ox, z + oz, t + oy, r) for (k, x, z, t, r) in stops],
        "beam": (beam_x + ox, beam_z0 + oz, beam_z1 + oz, 19 + 8 + oy - 1),
        "spindle": world(spindle[0], spindle[1], crown),
        "ledge_start": (ang, top + 1 + oy),
        "ring_r": ring_r,
    }


PALETTES = {
    1: {
        "title": "Level 1 · Sunset meadows",
        "blocks": [("Grass", (0.36, 0.5, 0.2)), ("Soil", (0.45, 0.3, 0.2)), ("Stone", (0.5, 0.5, 0.52)),
                   ("Ochre rock", (0.78, 0.52, 0.28)), ("Rust rock", (0.6, 0.3, 0.2)), ("Pale rock", (0.85, 0.75, 0.58)),
                   ("Sand", (0.88, 0.78, 0.56)), ("Leaves", (0.3, 0.48, 0.2)), ("Skyglass", (0.45, 0.95, 0.9)),
                   ("Lantern", (1.0, 0.7, 0.35))],
        "sky": [("zenith", "#3E5C9C"), ("horizon", "#FFA463"), ("low", "#F0A68C"), ("sun", "#FFB86E"), ("night", "#0D0F2B")],
    },
    2: {
        "title": "Level 2 · The rime spindle",
        "blocks": [("Basalt", (0.2, 0.22, 0.27)), ("Snow", (0.92, 0.95, 1.0)), ("Packed ice", (0.7, 0.86, 0.96)),
                   ("Old copper", (0.35, 0.66, 0.58)), ("Frost lantern", (0.38, 0.72, 1.0)), ("Icicle", (0.82, 0.92, 1.0))],
        "sky": [("zenith", "#4F7FBF"), ("horizon", "#D8E9F2"), ("low", "#A9C6DA"), ("sun", "#F4F1E6"), ("night", "#0B1830")],
    },
}


# ---------------------------------------------------------------- scene helpers

def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def srgb_to_linear(c):
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)


def reset(background=(0.05, 0.06, 0.09)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    engines = bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items.keys()
    scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else ("BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "CYCLES")
    scene.render.resolution_x = WIDTH
    scene.render.resolution_y = HEIGHT
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (*srgb_to_linear(background), 1.0)
    return scene


def sky_gradient(scene, colours):
    """A vertical sky gradient (bottom to top) for the world background."""
    nt = scene.world.node_tree
    nodes, links = nt.nodes, nt.links
    coord = nodes.new("ShaderNodeTexCoord")
    sep = nodes.new("ShaderNodeSeparateXYZ")
    ramp = nodes.new("ShaderNodeValToRGB")
    links.new(coord.outputs["Generated"], sep.inputs[0])
    links.new(sep.outputs[2], ramp.inputs[0])
    els = ramp.color_ramp.elements
    els[0].position, els[0].color = 0.0, (*srgb_to_linear(colours[0]), 1)
    els[1].position, els[1].color = 1.0, (*srgb_to_linear(colours[-1]), 1)
    for i, c in enumerate(colours[1:-1], 1):
        e = els.new(i / (len(colours) - 1) * 0.6 + 0.4 * (i > 1))
        e.color = (*srgb_to_linear(c), 1)
    links.new(ramp.outputs[0], nodes["Background"].inputs[0])


def material(name, rgb, emission=0.0, roughness=0.8, flat=False):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nodes = m.node_tree.nodes
    lin = srgb_to_linear(rgb)
    if flat:
        for n in list(nodes):
            nodes.remove(n)
        out = nodes.new("ShaderNodeOutputMaterial")
        em = nodes.new("ShaderNodeEmission")
        em.inputs[0].default_value = (*lin, 1)
        em.inputs[1].default_value = 1.0
        m.node_tree.links.new(em.outputs[0], out.inputs[0])
        return m
    p = nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*lin, 1)
    p.inputs["Roughness"].default_value = roughness
    if emission > 0:
        p.inputs["Emission Color"].default_value = (*lin, 1)
        p.inputs["Emission Strength"].default_value = emission
    return m


def to_blender(x, z, y):
    """Game (x, y up, z) to Blender (x, y, z up)."""
    return (x, z, y)


def cylinder(x, z, y_top, radius, depth, mat, verts=10, cap=None, taper=0.0):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=radius * (1 - taper), radius2=radius, depth=depth,
                                    location=to_blender(x, z, y_top - depth / 2))
    o = bpy.context.object
    o.data.materials.append(mat)
    if cap is not None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius * 1.02, depth=0.6, location=to_blender(x, z, y_top + 0.3))
        bpy.context.object.data.materials.append(cap)
    return o


def box(x0, x1, z0, z1, y0, y1, mat):
    bpy.ops.mesh.primitive_cube_add(size=1, location=to_blender((x0 + x1) / 2, (z0 + z1) / 2, (y0 + y1) / 2))
    o = bpy.context.object
    o.scale = (x1 - x0, z1 - z0, y1 - y0)
    o.data.materials.append(mat)
    return o


def text(body, x, y, z, size, mat, align="CENTER", rot=(0, 0, 0)):
    curve = bpy.data.curves.new("Text", type="FONT")
    curve.body = body
    curve.size = size
    curve.align_x = align
    o = bpy.data.objects.new("Text", curve)
    bpy.context.collection.objects.link(o)
    o.location = (x, y, z)
    o.rotation_euler = rot
    o.data.materials.append(mat)
    return o


def sun(scene, rot, energy=3.0, colour=(1, 1, 1)):
    light = bpy.data.lights.new("Sun", type="SUN")
    light.energy = energy
    light.color = srgb_to_linear(colour)
    o = bpy.data.objects.new("Sun", light)
    scene.collection.objects.link(o)
    o.rotation_euler = rot


def camera(scene, location, target, lens=35, ortho=None):
    cam = bpy.data.cameras.new("Camera")
    cam.lens = lens
    cam.clip_end = 5000
    if ortho:
        cam.type = "ORTHO"
        cam.ortho_scale = ortho
    o = bpy.data.objects.new("Camera", cam)
    scene.collection.objects.link(o)
    o.location = location
    direction = [target[i] - location[i] for i in range(3)]
    import mathutils
    o.rotation_euler = mathutils.Vector(direction).to_track_quat("-Z", "Y").to_euler()
    scene.camera = o


def render(scene, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("wrote", path)


# ---------------------------------------------------------------- level 2 geometry

def build_rime_spindle(detail=True):
    L = level2_layout()
    basalt = material("Basalt", (0.2, 0.22, 0.27), roughness=0.9)
    snow = material("Snow", (0.92, 0.95, 1.0), roughness=0.6)
    ice = material("Ice", (0.7, 0.86, 0.96), roughness=0.15)
    copper = material("Copper", (0.35, 0.66, 0.58), roughness=0.5)
    lantern = material("Frost lantern", (0.38, 0.72, 1.0), emission=6.0)
    gold = material("Level 1 summit", (0.86, 0.72, 0.45))
    # Level 1's summit plaza, where the climb starts, as a warm rounded island.
    sx, sz, sy = L["start"]
    cylinder(sx - 4, sz - 1.5, sy - 1, 14, 30, gold, verts=24, taper=0.9)
    for kind, x, z, t, r in L["stops"]:
        if kind == "shelf":
            cylinder(x, z, t, r, 1.5, ice, verts=28)
            if detail:
                for i in range(18):
                    a = i / 18 * math.tau
                    bpy.ops.mesh.primitive_cone_add(vertices=5, radius1=0.25, radius2=0.0, depth=2.5,
                                                    location=to_blender(x + math.cos(a) * r * 0.8, z + math.sin(a) * r * 0.8, t - 2.6))
                    o = bpy.context.object
                    o.rotation_euler = (math.pi, 0, 0)
                    o.data.materials.append(ice)
        else:
            depth = 12 + (hash(kind + str(int(x))) % 10)
            cylinder(x, z, t, r, depth, basalt, verts=10, cap=snow, taper=0.35)
    bx, bz0, bz1, by = L["beam"]
    shelf_top = [s for s in L["stops"] if s[0] == "shelf"][0][3]
    for a, b in ((0, 5), (7, 11), (13, 17), (19, 22)):
        box(bx, bx + 2, bz0 + a, bz0 + b, shelf_top - 0.8, shelf_top + 0.2, copper)
    for k in range(0, 23, 6):
        box(bx - 1, bx - 0.5, bz0 + k, bz0 + k + 0.5, shelf_top, shelf_top + 7, copper)
        box(bx + 2.5, bx + 3, bz0 + k, bz0 + k + 0.5, shelf_top, shelf_top + 7, copper)
        box(bx - 1, bx + 3, bz0 + k, bz0 + k + 0.5, shelf_top + 6.5, shelf_top + 7, copper)
    cx, cz, crown = L["spindle"]
    # The spindle: a fluted column, tapering to a point below.
    import bmesh
    mesh = bpy.data.meshes.new("Spindle")
    bm = bmesh.new()
    rings = []
    n = 96
    for level, (y, scale) in enumerate([(crown, 1.0), (crown - 45, 1.0), (crown - 60, 0.75), (crown - 72, 0.3), (crown - 80, 0.05)]):
        ring = []
        for i in range(n):
            a = i / n * math.tau
            r = (7.6 + 0.55 * (0.5 + 0.5 * math.cos(a * 12))) * scale
            ring.append(bm.verts.new(to_blender(cx + math.cos(a) * r, cz + math.sin(a) * r, y)))
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new((r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]))
    bm.faces.new(rings[0])
    bm.to_mesh(mesh)
    bm.free()
    o = bpy.data.objects.new("Spindle", mesh)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(basalt)
    # The ledge spiralling clockwise up to the crown, with gaps.
    ang, y = L["ledge_start"]
    step_a = 2 / 9.7
    i = 0
    while y < crown:
        if i in (7, 15, 23, 30):
            ang -= step_a
            i += 0.5
        y += 1
        a0, a1 = ang - step_a, ang
        mid = (a0 + a1) / 2
        px, pz = cx + math.cos(mid) * 9.7, cz + math.sin(mid) * 9.7
        bpy.ops.mesh.primitive_cube_add(size=1, location=to_blender(px, pz, y - 0.5))
        b = bpy.context.object
        b.scale = (3.0, 2.1, 1.6)
        b.rotation_euler = (0, 0, mid + math.pi / 2)
        b.data.materials.append(snow)
        if int(i) % 9 == 4 and detail:
            bpy.ops.mesh.primitive_cube_add(size=0.6, location=to_blender(cx + math.cos(mid) * 10.8, cz + math.sin(mid) * 10.8, y + 0.5))
            bpy.context.object.data.materials.append(lantern)
        ang = a0
        i = int(i) + 1
    # The crown: dais, frost posts, tall rim pipes and the beacon column.
    cylinder(cx, cz, crown + 1, 3, 1, ice, verts=4)
    for k in range(6):
        a = (k + 0.5) / 6 * math.tau
        px, pz = cx + math.cos(a) * 5, cz + math.sin(a) * 5
        box(px - 0.3, px + 0.3, pz - 0.3, pz + 0.3, crown + 1, crown + 3, copper)
        bpy.ops.mesh.primitive_cube_add(size=0.7, location=to_blender(px, pz, crown + 3.4))
        bpy.context.object.data.materials.append(lantern)
    for k, h in enumerate((18, 9, 24, 13, 7)):
        a = ang + 0.9 + k
        if abs(((math.degrees(a) + 180) % 360) - 180) < 30:
            continue
        cylinder(cx + math.cos(a) * 6.4, cz + math.sin(a) * 6.4, crown + h, 1.1, h, basalt, verts=8, cap=snow)
    beam = material("Beacon", (1.0, 0.85, 0.55), emission=8.0)
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.8, depth=260, location=to_blender(cx, cz, crown + 3 + 130))
    bpy.context.object.data.materials.append(beam)
    if detail:
        # Lone pipes around the spindle, and the tall bourdon pipe.
        for k in range(16):
            a = k / 16 * math.tau + 0.3
            dist = 30 + (k * 37 % 30)
            px, pz = cx + math.cos(a) * dist, cz + math.sin(a) * dist
            if math.hypot(px - L["start"][0], pz - L["start"][1]) < 20:
                continue
            h = 20 + (k * 53 % 50)
            cylinder(px, pz, L2_ORIGIN[1] + h, 1.2 + (k % 3) * 0.7, 18 + (k % 4) * 6, basalt, verts=9, cap=snow, taper=0.4)
        cylinder(cx - 21, cz + 14, L2_ORIGIN[1] + 62, 2.6, 40, basalt, verts=12, cap=snow, taper=0.3)
    return L


def l2_overview(out):
    scene = reset()
    sky_gradient(scene, [(0.66, 0.78, 0.86), (0.85, 0.91, 0.95), (0.31, 0.5, 0.75)])
    L = build_rime_spindle()
    cloud = material("Cloud sea", (0.9, 0.93, 0.97), roughness=1)
    bpy.ops.mesh.primitive_plane_add(size=4000, location=to_blender(200, 200, 20))
    bpy.context.object.data.materials.append(cloud)
    sun(scene, (math.radians(70), 0, math.radians(200)), 3.5, (0.96, 0.95, 0.9))
    cx, cz, crown = L["spindle"]
    camera(scene, to_blender(cx - 130, cz - 140, crown - 10), to_blender(cx - 35, cz - 45, crown - 22), lens=30)
    render(scene, out)


def l2_landmark(out):
    scene = reset()
    sky_gradient(scene, [(0.18, 0.33, 0.38), (0.55, 0.7, 0.82), (0.05, 0.1, 0.2)])
    L = build_rime_spindle(detail=True)
    sun(scene, (math.radians(80), 0, math.radians(160)), 1.2, (0.8, 0.86, 1.0))
    cx, cz, crown = L["spindle"]
    camera(scene, to_blender(cx + 14, cz - 16, crown + 6), to_blender(cx, cz, crown + 4), lens=24)
    render(scene, out)


# ---------------------------------------------------------------- boards shared by every level

def board_scene(title, background=(0.06, 0.07, 0.1)):
    scene = reset(background)
    camera(scene, (0, 0, 100), (0, 0, 0), ortho=160)
    scene.render.resolution_x = WIDTH
    scene.render.resolution_y = HEIGHT
    cream = material("Cream", (0.96, 0.92, 0.84), flat=True)
    text(title, 0, 38, 1, 5.5, cream)
    return scene, cream


def palette_board(level, out):
    p = PALETTES[level]
    scene, cream = board_scene(p["title"] + " — palette")
    blocks = p["blocks"]
    n = len(blocks)
    width = min(14, 140 / n)
    for i, (name, rgb) in enumerate(blocks):
        x = -((n - 1) * width) / 2 + i * width
        m = material(name, rgb, flat=True)
        bpy.ops.mesh.primitive_plane_add(size=width * 0.86, location=(x, 14, 0))
        bpy.context.object.data.materials.append(m)
        text(name, x, 3, 1, 2.0, cream)
        text("#%02X%02X%02X" % tuple(int(v * 255) for v in rgb), x, -0.5, 1, 1.7, cream)
    text("Sky preset (DayNightCycle): " + ("Sunset" if level == 1 else "Frost"), 0, -12, 1, 2.6, cream)
    for i, (name, hx) in enumerate(p["sky"]):
        x = -40 + i * 20
        m = material("sky " + name, hex_rgb(hx), flat=True)
        bpy.ops.mesh.primitive_plane_add(size=1, location=(x, -22, 0))
        o = bpy.context.object
        o.scale = (17, 8, 1)
        o.data.materials.append(m)
        text(f"{name} {hx}", x, -29.5, 1, 1.7, cream)
    render(scene, out)


def silhouette_board(level, out):
    """Side elevations (looking north) of this level in black and every earlier level in grey, on one height scale."""
    p = PALETTES[level]
    scene, cream = board_scene(p["title"] + " — silhouette against the earlier levels")
    black = material("Silhouette", (0.02, 0.02, 0.03), flat=True)
    grey = material("Earlier level", (0.42, 0.44, 0.5), flat=True)
    sky = material("Sky", hex_rgb(p["sky"][1][1]), flat=True)
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, -6, -1))
    o = bpy.context.object
    o.scale = (156, 76, 1)
    o.data.materials.append(sky)
    scale = 0.36
    # Shift so the drawing fits: x from about 20 to 380 world units maps across the board.
    def px(x):
        return (x - 200) * scale
    def py(y):
        return (y - 125) * scale

    def draw_l1(mat, z):
        for name, x, zz, top, r, depth in level1_islands():
            verts = [(px(x - r), py(top), z), (px(x + r), py(top), z), (px(x + r * 0.45), py(top - depth * 0.6), z), (px(x), py(top - depth), z), (px(x - r * 0.45), py(top - depth * 0.6), z)]
            poly(verts, mat)
        # The crystal spire on the hollow.
        poly([(px(117), py(104), z), (px(125), py(104), z), (px(121), py(118), z)], mat)

    def draw_l2(mat, z):
        L = level2_layout()
        for kind, x, zz, t, r in L["stops"]:
            depth = 2 if kind == "shelf" else 16
            poly([(px(x - r), py(t + 1), z), (px(x + r), py(t + 1), z), (px(x + r * 0.6), py(t - depth), z), (px(x - r * 0.6), py(t - depth), z)], mat)
        bx, bz0, bz1, by = L["beam"]
        cx, cz, crown = L["spindle"]
        poly([(px(cx - 8), py(crown), z), (px(cx + 8), py(crown), z), (px(cx + 8), py(crown - 45), z), (px(cx + 2), py(crown - 78), z), (px(cx - 2), py(crown - 78), z), (px(cx - 8), py(crown - 45), z)], mat)
        for k, h in enumerate((18, 9, 24, 13, 7)):
            off = (-6, -3, 2, 5, 7)[k]
            poly([(px(cx + off - 1), py(crown + h), z), (px(cx + off + 1), py(crown + h), z), (px(cx + off + 1), py(crown), z), (px(cx + off - 1), py(crown), z)], mat)
        poly([(px(cx - 23), py(L2_ORIGIN[1] + 62), z), (px(cx - 19), py(L2_ORIGIN[1] + 62), z), (px(cx - 20), py(L2_ORIGIN[1] + 22), z), (px(cx - 22), py(L2_ORIGIN[1] + 22), z)], mat)

    drawers = {1: draw_l1, 2: draw_l2}
    for earlier in range(1, level):
        drawers[earlier](grey, 0.0)
    drawers[level](black, 0.1)
    text("black: this level   grey: earlier levels   (same scale, seen from the south)", 0, -38, 1, 2.0, cream)
    render(scene, out)


def poly(verts, mat):
    mesh = bpy.data.meshes.new("Poly")
    mesh.from_pydata(verts, [], [list(range(len(verts)))])
    o = bpy.data.objects.new("Poly", mesh)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat)


def maneuver_board(level, out):
    p = PALETTES[level]
    scene, cream = board_scene(p["title"] + " — maneuver plan (from above)")
    jump = material("Jump", (0.45, 0.78, 1.0), flat=True)
    build = material("Build", (1.0, 0.62, 0.3), flat=True)
    island = material("Island", (0.3, 0.33, 0.4), flat=True)
    walk = material("Walk", (0.75, 0.75, 0.78), flat=True)

    def disc(x, y, r, mat):
        bpy.ops.mesh.primitive_circle_add(vertices=24, radius=r, fill_type="NGON", location=(x, y, 0))
        bpy.context.object.data.materials.append(mat)

    def line(a, b, mat, w=0.5):
        dx, dy = b[0] - a[0], b[1] - a[1]
        length = math.hypot(dx, dy)
        bpy.ops.mesh.primitive_plane_add(size=1, location=((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 0.05))
        o = bpy.context.object
        o.scale = (length, w, 1)
        o.rotation_euler = (0, 0, math.atan2(dy, dx))
        o.data.materials.append(mat)

    if level == 1:
        s, ox, oy = 0.42, -40, -48
        pts = []
        for name, x, z, top, r, depth in level1_islands():
            q = (ox + x * s * 0.55, oy + z * s * 0.55)
            disc(q[0], q[1], r * s * 0.55, island)
            text(f"{name}  top {top}", q[0], q[1] - r * s * 0.55 - 2.5, 1, 1.6, cream)
            pts.append(q)
        for a, b in zip(pts, pts[1:]):
            line(a, b, build, 0.7)
        text("Orange: gaps and walls crossed by building (mine blocks, bridge, stair, pillar).", 0, -34, 1, 2.0, cream)
        text("Rises of 6 to 38 blocks between islands; one long cave stair inside the spire.", 0, -38, 1, 2.0, cream)
    else:
        L = level2_layout()
        cx, cz, crown = L["spindle"]
        # Fit the route between the title and the notes.
        xs = [L["start"][0], cx - 12, cx + 12] + [st[1] for st in L["stops"]]
        zs = [L["start"][1], cz - 12, cz + 12] + [st[2] for st in L["stops"]]
        s = min(120 / (max(xs) - min(xs)), 58 / (max(zs) - min(zs)))
        ox = -(max(xs) + min(xs)) / 2 * s
        oy = -(max(zs) + min(zs)) / 2 * s + 2
        q = lambda x, z: (ox + x * s, oy + z * s)
        start = q(L["start"][0], L["start"][1])
        disc(start[0], start[1], 14 * s, island)
        text("start: level 1's summit", start[0] + 7, start[1] - 1, 1, 1.6, cream, align="LEFT")
        prev = start
        for i, (kind, x, z, t, r) in enumerate(L["stops"]):
            c = q(x, z)
            disc(c[0], c[1], max(0.8, r * s), island)
            line(prev, c, walk if kind == "gate" else jump, 0.45)
            if kind != "gate":
                rise = t - (L["stops"][i - 1][3] if i > 0 else t)
                if rise:
                    text(f"{rise:+d}", c[0] + 1.6, c[1] + 0.6, 1, 1.3, cream)
            prev = c
        bx, bz0, bz1, by = L["beam"]
        for a, b in ((0, 5), (7, 11), (13, 17), (19, 22)):
            line(q(bx + 1, bz0 + a), q(bx + 1, bz0 + b), walk, 1.0)
        sp = q(cx, cz)
        disc(sp[0], sp[1], 8.2 * s, island)
        # The ledge, round the spindle clockwise, broken where its four gaps are.
        ang, _ = L["ledge_start"]
        for k in range(36):
            a0 = ang - k * 0.21
            if k in (7, 15, 23, 30):
                continue
            p0 = (sp[0] + math.cos(a0) * 9.7 * s, sp[1] + math.sin(a0) * 9.7 * s)
            p1 = (sp[0] + math.cos(a0 - 0.18) * 9.7 * s, sp[1] + math.sin(a0 - 0.18) * 9.7 * s)
            line(p0, p1, jump, 0.45)
        text("spindle ledge: +1 every 2 blocks, 4 gaps", sp[0] + 9.7 * s + 2, sp[1] - 9.7 * s - 2, 1, 1.5, cream, align="LEFT")
        text("crown", sp[0], sp[1] - 1, 1, 1.5, cream)
        text("Blue: jumps (7 rising pipes, shelf, 3 beam gaps, 2 drops and 4 climbs on the comb, 9 ring pipes, 4 ledge gaps).", 0, -34, 1, 1.9, cream)
        text("Basalt is slow to mine and the route gives no blocks: no building, only jumping. Gaps 1 to 2.8 m, rises +1, drops -2.", 0, -38, 1, 1.9, cream)
    render(scene, out)


def convert(source_name, out):
    src = os.path.join(OLD_CONCEPTS, source_name)
    if not os.path.exists(src):
        print("missing", src)
        return
    img = bpy.data.images.load(src)
    width, height = img.size  # reading the size loads the pixels
    if width == 0:
        print("could not read", src)
        return
    os.makedirs(os.path.dirname(out), exist_ok=True)
    img.save_render(out, scene=bpy.context.scene)
    print("wrote", out)


def make(level):
    folder = os.path.join(ROOT, f"{level:03d}")
    name = lambda i, what: os.path.join(folder, f"{level:03d}-{i:02d}-{what}.png")
    if level == 1:
        convert("001_01-hero-islands.jpg.webp", name(1, "overview"))
        convert("006_06-the-summit.jpg.webp", name(5, "landmark"))
        convert("004_04-waterfall-island.jpg.webp", name(6, "waterfall-island"))
        convert("003_03-crystal-cave.jpg.webp", name(7, "crystal-cave"))
    else:
        l2_overview(name(1, "overview"))
        l2_landmark(name(5, "landmark"))
    silhouette_board(level, name(2, "silhouette"))
    palette_board(level, name(3, "palette"))
    maneuver_board(level, name(4, "maneuvers"))


levels = [1, 2] if WHICH == "all" else [int(WHICH)]
for lv in levels:
    make(lv)
