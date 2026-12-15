"""
Renders The Shift's level concept images in Blender, offline, from code only (no outside art).

Run headless from the project folder:
    blender -b --factory-startup -P Tools/blender/make_level_concepts.py -- <level> [output root]

<level> is a level number or "all" (every level in PALETTES). Images go to <output root>/<NNN>/ (default reference/concept/levels)
as PNG, named <NNN>-<two-digit index>-<what>.png so they sort in reading order:

    01-overview    the level as a whole, from where the climb is seen best
    02-silhouette  the level's outline against the sky, with every earlier level's outline in grey beside it
    03-palette     the block colours and the sky preset, with their values
    04-maneuvers   a plan of the route from above: each gap, what it asks of the player, and the rises
    05-landmark    the summit, the thing the player climbs towards

Level 1 already had painted concept art (references/concept): its overview and landmark are converted from those
images to PNG, and its silhouette, palette and maneuver plan are drawn here like every later level's.
The level numbers below mirror the level catalog (Assets/TheShift/Resources/Levels/LevelCatalog.json) and the
generators (WorldGenerator.cs and one WorldGenerator.<Name>.cs per later level); see docs/level-playbook.md for the
workflow. Level 2's overview and landmark are rendered from blocky stand-ins built from its generator's numbers.
Each new level adds its PALETTES entry, a draw_lN silhouette, a maneuver plan branch and its overview and
landmark renders here.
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


L2_ORIGIN = (120, 106, 97)


def level2_parts():
    """Level 2, from WorldGenerator.BlossomClockTower.cs, in level 2's own block coordinates (add L2_ORIGIN)."""
    return {
        "bridge": (28, 44, 72, 40),                  # from x, to x, z, floor
        "stones": [(49, 72, 41), (56, 72, 42), (63, 72, 43)],   # x, z, top
        "valley": (128, 104, 64, 46),                # centre x, z, radius, ground
        "village": (104.5, 96.5),
        "tree": (122, 118, 66),                      # x, z, deck
        "tower": (152, 130, 5, 108),                 # x, z, half width, terrace floor
        "ledges": [(146, 132.5, 100), (146, 128.5, 101)],
        "stream_x": 92,
    }


def l2_world(x, z, y):
    ox, oy, oz = L2_ORIGIN
    return x + ox, z + oz, y + oy


PALETTES = {
    1: {
        "title": "Level 1 · Sunset meadows",
        "blocks": [("Grass", (0.36, 0.5, 0.2)), ("Soil", (0.45, 0.3, 0.2)), ("Stone", (0.5, 0.5, 0.52)),
                   ("Ochre rock", (0.78, 0.52, 0.28)), ("Rust rock", (0.6, 0.3, 0.2)), ("Pale rock", (0.85, 0.75, 0.58)),
                   ("Sand", (0.88, 0.78, 0.56)), ("Leaves", (0.3, 0.48, 0.2)), ("Skyglass", (0.45, 0.95, 0.9)),
                   ("Lantern", (1.0, 0.7, 0.35))],
        "preset": "Sunset",
        "sky": [("zenith", "#3E5C9C"), ("horizon", "#FFA463"), ("low", "#F0A68C"), ("sun", "#FFB86E"), ("night", "#0D0F2B")],
    },
    2: {
        "title": "Level 2 · The blossom clock tower",
        "blocks": [("Petal turf", (0.93, 0.66, 0.74)), ("Rosestone", (0.78, 0.55, 0.58)), ("Blossom log", (0.36, 0.22, 0.24)),
                   ("Blossom leaves", (0.98, 0.72, 0.82)), ("Pink plaster", (0.95, 0.68, 0.76)), ("Lilac plaster", (0.76, 0.66, 0.9)),
                   ("White trim", (0.96, 0.94, 0.92)), ("Slate", (0.34, 0.36, 0.46)), ("Rose tile", (0.82, 0.38, 0.46)),
                   ("Window", (1.0, 0.86, 0.6))],
        "preset": "Blossom",
        "sky": [("zenith", "#6E9BD6"), ("horizon", "#FFC9D6"), ("low", "#F7B7C8"), ("sun", "#FFE8D0"), ("night", "#05061A")],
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
    text("Sky preset (DayNightCycle): " + p["preset"], 0, -12, 1, 2.6, cream)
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
        return (y - 132) * scale

    def draw_l1(mat, z):
        for name, x, zz, top, r, depth in level1_islands():
            verts = [(px(x - r), py(top), z), (px(x + r), py(top), z), (px(x + r * 0.45), py(top - depth * 0.6), z), (px(x), py(top - depth), z), (px(x - r * 0.45), py(top - depth * 0.6), z)]
            poly(verts, mat)
        # The crystal spire on the hollow.
        poly([(px(117), py(104), z), (px(125), py(104), z), (px(121), py(118), z)], mat)

    def draw_l2(mat, z):
        parts = level2_parts()
        def w(x, y):
            wx, _, wy = l2_world(x, 0, y)
            return px(wx), py(wy)
        def quad(x0, x1, y0, y1):
            a, b = w(x0, y0), w(x1, y1)
            poly([(a[0], a[1], z), (b[0], a[1], z), (b[0], b[1], z), (a[0], b[1], z)], mat)
        x0, x1, bz, floor = parts["bridge"]
        quad(x0, x1, floor - 1, floor + 1)
        for x, _, top in parts["stones"]:
            poly([(*w(x - 2.3, top), z), (*w(x + 2.3, top), z), (*w(x, top - 8), z)], mat)
        cx, _, r, ground = parts["valley"]
        left, right = 68, cx + r
        poly([(*w(left, ground - 2), z), (*w(right, ground), z), (*w(cx + r * 0.5, ground - 22), z), (*w(cx, ground - 40), z),
              (*w(left + 10, ground - 18), z)], mat)
        tx, _, deck = parts["tree"]
        quad(tx - 2.5, tx + 2.5, ground, deck + 16)
        quad(tx - 7, tx + 7, deck - 1, deck)
        poly([(*w(tx - 18, deck + 9), z), (*w(tx - 8, deck + 21), z), (*w(tx + 8, deck + 22), z), (*w(tx + 18, deck + 10), z),
              (*w(tx, deck + 6), z)], mat)
        wx, _, half, top = parts["tower"]
        quad(wx - half, wx + half + 1, ground, top + 2)
        for sx in (-1, 1):
            t = wx + sx * (half - 1)
            quad(t - 1.5, t + 1.5, top, top + 7)
            poly([(*w(t - 2.5, top + 7), z), (*w(t + 2.5, top + 7), z), (*w(t, top + 14), z)], mat)

    # Add a draw_lN for each new level, drawn from the same numbers as its generator.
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
    elif level == 2:
        parts = level2_parts()
        s, ox, oy = 0.42, -52, -48
        def q(x, z):
            return ox + x * s, oy + z * s
        cx, cz, r, _ = parts["valley"]
        disc(*q(cx, cz), r * s, island)
        text("Blossom valley  ground 46", *q(cx, cz - r + 6), 1, 1.6, cream)
        bx0, bx1, bz, floor = parts["bridge"]
        line(q(bx0, bz), q(bx1, bz), walk, 0.9)
        prev = q(bx1, bz)
        for x, z, top in parts["stones"]:
            disc(*q(x, z), 2.3 * s, island)
            line(prev, q(x, z), jump, 0.7)
            prev = q(x, z)
        rim = q(70.5, 72.5)
        line(prev, rim, jump, 0.7)
        text("Petal stones  +1 each, 2 m gaps", prev[0] - 6, prev[1] + 4, 1, 1.6, cream)
        lane = [rim, q(84.5, 78.5), q(98.5, 86.5), q(108.5, 94.5), q(119, 115)]
        for a, b in zip(lane, lane[1:]):
            line(a, b, walk, 0.7)
        text("Village and stream bridge", *q(100, 84), 1, 1.6, cream)
        tx, tz, deck = parts["tree"]
        disc(*q(tx, tz), 7 * s, build)
        text(f"Great tree  stair 46 to {deck}", *q(tx - 4, tz + 12), 1, 1.6, cream)
        wx, wz, half, top = parts["tower"]
        line(q(tx + 8, 123.5), q(wx - 7, 123.5), walk, 0.7)
        disc(*q(wx, wz), 7.5 * s, build)
        for x, z, y in parts["ledges"]:
            disc(*q(x - 1, z), 1.2 * s, jump)
        text(f"Clock tower  stair {deck} to 99, ledges, terrace {top}", *q(wx + 2, wz + 12), 1, 1.6, cream)
        text("Blue: jumps (2 m gaps, +1 rise).  Grey: walks.  Orange: winding stairs, climbed on foot.", 0, -34, 1, 2.0, cream)
        text("No building needed: the climb is stairs and short hops, 66 blocks up from the bridge.", 0, -38, 1, 2.0, cream)
    render(scene, out)


# ---------------------------------------------------------------- level 2 renders

def build_blossom_clock_tower():
    """Blocky stand-ins for level 2's valley, tree and tower, in level 2's own coordinates."""
    parts = level2_parts()
    turf = material("Petal turf", PALETTES[2]["blocks"][0][1])
    rose = material("Rosestone", PALETTES[2]["blocks"][1][1])
    log = material("Blossom log", PALETTES[2]["blocks"][2][1])
    leaves = material("Blossom leaves", PALETTES[2]["blocks"][3][1])
    plaster = material("Pink plaster", PALETTES[2]["blocks"][4][1])
    lilac = material("Lilac plaster", PALETTES[2]["blocks"][5][1])
    trim = material("White trim", PALETTES[2]["blocks"][6][1])
    slate = material("Slate", PALETTES[2]["blocks"][7][1])
    tile = material("Rose tile", PALETTES[2]["blocks"][8][1])
    water = material("Water", (0.45, 0.7, 0.95), roughness=0.2)
    gold = material("Gilded", (0.95, 0.78, 0.35), emission=0.6)
    cx, cz, r, ground = parts["valley"]
    cylinder(cx, cz, ground, r, 4, turf, verts=48)
    cylinder(cx, cz, ground - 4, r * 0.98, 36, rose, verts=48, taper=0.85)
    box(parts["stream_x"] - 1.5, parts["stream_x"] + 1.5, 40, 140, ground - 0.4, ground + 0.05, water)
    bx0, bx1, bz, floor = parts["bridge"]
    box(bx0, bx1 + 1, bz - 1, bz + 2, floor - 1, floor + 1, trim)
    for x, z, top in parts["stones"]:
        cylinder(x + 0.5, z + 0.5, top + 1, 2.3, 1, turf, verts=12)
        cylinder(x + 0.5, z + 0.5, top, 2.3, 6, rose, verts=12, taper=0.8)
    for i, (x, z) in enumerate([(90, 100), (110, 83), (115, 91), (99, 72), (76, 84), (80, 60), (132, 95)]):
        box(x, x + 7, z, z + 6, ground, ground + 5, lilac if i % 2 else plaster)
        box(x - 1, x + 8, z - 1, z + 7, ground + 5, ground + 7.5, tile if i % 2 == 0 else slate)
    for i in range(24):
        a = i * 2.39996
        d = 18 + (i * 37 % 40)
        x, z = cx + math.cos(a) * d, cz + math.sin(a) * d
        cylinder(x, z, ground + 5, 0.5, 5, log, verts=6)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=3.8, location=to_blender(x, z, ground + 7))
        bpy.context.object.scale = (1, 1, 0.7)
        bpy.context.object.data.materials.append(leaves)
    tx, tz, deck = parts["tree"]
    box(tx - 2, tx + 3, tz - 2, tz + 3, ground, deck + 16, log)
    box(tx - 7, tx + 8, tz - 7, tz + 8, deck - 1, deck, log)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=13, location=to_blender(tx + 0.5, tz + 0.5, deck + 15))
    bpy.context.object.scale = (1, 1, 0.5)
    bpy.context.object.data.materials.append(leaves)
    box(tx + 8, parts["tower"][0] - 7, 123, 125, deck - 0.5, deck, log)
    wx, wz, half, top = parts["tower"]
    box(wx - 7, wx + 8, wz - 7, wz + 8, ground - 4, ground + 2, rose)
    box(wx - half, wx + half + 1, wz - half, wz + half + 1, ground + 2, top, plaster)
    for y in range(ground + 11, top, 11):
        box(wx - half - 0.1, wx + half + 1.1, wz - half - 0.1, wz + half + 1.1, y, y + 1, trim)
    box(wx - half - 0.1, wx + half + 1.1, wz - half - 0.1, wz + half + 1.1, top, top + 2, trim)
    for face in range(4):
        ang = face * math.pi / 2
        fx = wx + 0.5 + math.sin(ang) * (half + 0.6)
        fz = wz + 0.5 - math.cos(ang) * (half + 0.6)
        bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=4.3, depth=0.3, location=to_blender(fx, fz, top - 9))
        o = bpy.context.object
        o.rotation_euler = (math.pi / 2, 0, ang)
        o.data.materials.append(trim)
    for sx in (-1, 1):
        for sz in (-1, 1):
            t = (wx + sx * (half - 1) + 0.5, wz + sz * (half - 1) + 0.5)
            box(t[0] - 1.5, t[0] + 1.5, t[1] - 1.5, t[1] + 1.5, top, top + 7, plaster)
            bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=3.4, radius2=0, depth=7, location=to_blender(t[0], t[1], top + 10.5))
            bpy.context.object.rotation_euler = (0, 0, math.pi / 4)
            bpy.context.object.data.materials.append(slate)
    # The stair wound round the outside, as a band of white steps.
    h = deck
    for side in range(3):
        for i in range(11):
            h += 1
            u = -half + i
            if side == 0:
                box(wx + u, wx + u + 1, wz - 7, wz - 5, h - 0.5, h + 1, trim)
            elif side == 1:
                box(wx + 6, wx + 8, wz + u, wz + u + 1, h - 0.5, h + 1, trim)
            else:
                box(wx - u, wx - u + 1, wz + 6, wz + 8, h - 0.5, h + 1, trim)
    for x, z, y in parts["ledges"]:
        box(x - 1, x + 1, z - 1, z + 1, y - 0.5, y + 1, gold)
    cylinder(wx + 0.5, wz + 0.5, top + 3, 0.7, 2, gold, verts=8)


def blossom_scene():
    scene = reset()
    sky_gradient(scene, [hex_rgb(h) for h in ("#F7B7C8", "#FFC9D6", "#B8C8F0", "#6E9BD6")])
    sun(scene, (math.radians(55), 0, math.radians(-35)), energy=3.2, colour=(1.0, 0.92, 0.88))
    build_blossom_clock_tower()
    return scene


def l2_overview(out):
    scene = blossom_scene()
    camera(scene, to_blender(30, -40, 130), to_blender(128, 112, 62), lens=28)
    render(scene, out)


def l2_landmark(out):
    scene = blossom_scene()
    camera(scene, to_blender(88, 70, 104), to_blender(152, 130, 92), lens=30)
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
    if level == 2:
        l2_overview(name(1, "overview"))
        l2_landmark(name(5, "landmark"))
    silhouette_board(level, name(2, "silhouette"))
    palette_board(level, name(3, "palette"))
    maneuver_board(level, name(4, "maneuvers"))


levels = sorted(PALETTES) if WHICH == "all" else [int(WHICH)]
for lv in levels:
    make(lv)
