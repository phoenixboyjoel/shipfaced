# Makes the menu's lettering: puffy, hammered, rum-gold letters with a dark outline, rendered in headless Blender.
#   blender -b --factory-startup -P tools/blender/menu_font.py -- <out dir>
# Writes menu_font.png (an atlas of A-Z, 0-9 and a few marks, every tile the same height so the baseline is shared),
# menu_font.json (where each glyph sits in the atlas and how far to step after it) and menu_logo.png (the title, each
# letter knocked a little off true). The letter shapes start from a base font and are fattened, rounded
# and lit here. The base font is Trade Winds, kept beside this script with its licence.
import bpy, sys, os, json, math, random
import numpy as np

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
GLYPHS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,'!?:->&%/+()=\""
TILE = 256            # pixels, tile height and width before trimming
SPAN = 1.6            # metres a tile covers
CENTRE_Y = 0.35       # the camera's height above the baseline
TITLE = "SHIPFACED"


def scene_setup():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            s.render.engine = engine
            break
        except TypeError:
            continue
    s.render.film_transparent = True
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = "RGBA"
    s.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (1.0, 0.92, 0.8, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.32
    s.world = world
    cam = bpy.data.cameras.new("Cam")
    cam.type = "ORTHO"
    cam_obj = bpy.data.objects.new("Cam", cam)
    s.collection.objects.link(cam_obj)
    cam_obj.location = (0.0, CENTRE_Y, 5.0)
    s.camera = cam_obj
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 2.1
    sun_obj = bpy.data.objects.new("Sun", sun)
    sun_obj.rotation_euler = (math.radians(-38), math.radians(-28), 0.0)   # from above and the left
    s.collection.objects.link(sun_obj)
    rim = bpy.data.lights.new("Rim", "SUN")
    rim.energy = 1.0
    rim.color = (1.0, 0.7, 0.45)
    rim_obj = bpy.data.objects.new("Rim", rim)
    rim_obj.rotation_euler = (math.radians(50), math.radians(30), 0.0)
    s.collection.objects.link(rim_obj)
    return s, cam, cam_obj


def gold_material():
    m = bpy.data.materials.new("RumGold")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    coord = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    # A pint: dark rum at the foot, amber up the glass, and a cream head of foam with a wavering edge.
    e = ramp.color_ramp.elements
    e[0].position, e[0].color = 0.05, (0.36, 0.07, 0.015, 1.0)
    e[1].position, e[1].color = 0.82, (1.0, 0.93, 0.74, 1.0)
    for pos, col in ((0.42, (0.85, 0.33, 0.03, 1.0)), (0.76, (1.0, 0.62, 0.08, 1.0)), (0.78, (1.0, 0.93, 0.74, 1.0))):
        e.new(pos).color = col
    wave = nt.nodes.new("ShaderNodeTexNoise")
    wave.inputs["Scale"].default_value = 5.0
    add = nt.nodes.new("ShaderNodeMath")
    add.operation = "MULTIPLY_ADD"
    add.inputs[1].default_value = 0.16
    nt.links.new(coord.outputs["Object"], wave.inputs["Vector"])
    nt.links.new(coord.outputs["Generated"], sep.inputs[0])
    nt.links.new(wave.outputs[0], add.inputs[0])
    nt.links.new(sep.outputs["Y"], add.inputs[2])
    sub = nt.nodes.new("ShaderNodeMath")
    sub.operation = "SUBTRACT"
    sub.inputs[1].default_value = 0.08
    nt.links.new(add.outputs[0], sub.inputs[0])
    nt.links.new(sub.outputs[0], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.22
    # Hammered, like beaten metal: a coarse noise as a bump.
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 6.0
    noise.inputs["Detail"].default_value = 1.0
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.9
    nt.links.new(coord.outputs["Object"], noise.inputs["Vector"])
    nt.links.new(noise.outputs[0], bump.inputs["Height"])
    nt.links.new(bump.outputs[0], bsdf.inputs["Normal"])
    return m


def flat_material(name, colour):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs[0].default_value = (*colour, 1.0)
    nt.links.new(em.outputs[0], nt.nodes["Material Output"].inputs[0])
    return m


def plain_material():
    return flat_material("Plain", (1.0, 0.86, 0.5))   # foam cream, a touch of rum


def shape(points, material, collection, z, grow, depth=0.05):
    """A flat puffy shape from 2D points, as the letters are made."""
    cu = bpy.data.curves.new("S", "CURVE")
    cu.dimensions = "2D"
    cu.fill_mode = "BOTH"
    sp = cu.splines.new("POLY")
    sp.points.add(len(points) - 1)
    for p, (x, y) in zip(sp.points, points):
        p.co = (x, y, 0.0, 1.0)
    sp.use_cyclic_u = True
    cu.extrude = depth
    cu.bevel_depth = 0.03
    cu.bevel_resolution = 4
    cu.offset = grow
    ob = bpy.data.objects.new("S", cu)
    collection.objects.link(ob)
    ob.location = (0.0, 0.0, z)
    ob.data.materials.append(material)
    return ob


def ship(s, cam, collection, dark):
    """The HUD's pictures: a small sailing boat, a tankard and a coin."""
    hull = flat_material("Hull", (0.55, 0.27, 0.1))
    sail = flat_material("Sail", (1.0, 0.93, 0.74))
    flag = flat_material("Flag", (0.85, 0.18, 0.1))
    parts = [
        ([(-0.62, 0.02), (0.7, 0.02), (0.46, -0.3), (-0.48, -0.3)], hull),            # the hull
        ([(-0.03, 0.02), (0.03, 0.02), (0.03, 0.98), (-0.03, 0.98)], hull),            # the mast
        ([(0.06, 0.1), (0.06, 0.86), (0.6, 0.14)], sail),                              # the mainsail
        ([(-0.06, 0.14), (-0.06, 0.7), (-0.46, 0.14)], sail),                          # the jib
        ([(0.03, 0.98), (0.03, 0.84), (-0.24, 0.91)], flag),                           # the flag
    ]
    picture("hud_ship", parts, s, cam, collection, dark, 1.9, (0.04, 0.34))

    # A tankard with a head of foam, for a point of health.
    wood = flat_material("Tankard", (0.62, 0.33, 0.12))
    ale = flat_material("Ale", (1.0, 0.66, 0.12))
    parts = [
        ([(0.3, 0.15), (0.64, 0.15), (0.64, -0.3), (0.3, -0.3), (0.3, -0.17), (0.5, -0.17), (0.5, 0.02), (0.3, 0.02)], wood),   # the handle
        ([(-0.36, -0.46), (0.31, -0.46), (0.35, 0.3), (-0.4, 0.3)], wood),                                                    # the body
        ([(-0.27, -0.33), (0.22, -0.33), (0.25, 0.22), (-0.3, 0.22)], ale),                                                   # what is in it
        ([(-0.46, 0.24), (-0.42, 0.5), (-0.2, 0.6), (0.0, 0.52), (0.2, 0.62), (0.39, 0.5), (0.42, 0.24)], sail),              # the foam
    ]
    picture("hud_tankard", parts, s, cam, collection, dark, 1.5, (0.08, 0.07))

    # A coin, for the purse.
    gold = flat_material("Coin", (1.0, 0.74, 0.16))
    pale = flat_material("CoinFace", (1.0, 0.9, 0.5))
    ring = lambda r: [(r * math.cos(2 * math.pi * i / 28), r * math.sin(2 * math.pi * i / 28)) for i in range(28)]
    parts = [(ring(0.5), gold), (ring(0.33), pale)]
    picture("hud_coin", parts, s, cam, collection, dark, 1.4, (0.0, 0.0))
    s.camera.location = (0.0, CENTRE_Y, 5.0)


def picture(name, parts, s, cam, collection, dark, span, centre):
    """Renders flat puffy shapes, each over its dark outline, later ones in front: <name>.png, 256 pixels square."""
    for i, (pts, mat) in enumerate(parts):
        shape(pts, mat, collection, 0.04 * i, 0.0)
        shape(pts, dark, collection, -0.3, 0.06, depth=0.02)
    cam.ortho_scale = span
    s.camera.location = (centre[0], centre[1], 5.0)
    s.render.resolution_x = s.render.resolution_y = 256
    s.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    for ob in list(collection.objects):
        data = ob.data
        bpy.data.objects.remove(ob, do_unlink=True)
        if isinstance(data, bpy.types.Curve) and data.users == 0:
            bpy.data.curves.remove(data)


def wipe(collection):
    for ob in list(collection.objects):
        data = ob.data
        bpy.data.objects.remove(ob, do_unlink=True)
        if isinstance(data, bpy.types.Curve) and data.users == 0:
            bpy.data.curves.remove(data)


def ragged(w, h, rng, per_side=9, jitter=0.07):
    """The outline of a sheet w by h with a hand-torn edge, counter-clockwise from the bottom left."""
    hw, hh = w * 0.5, h * 0.5
    corners = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]
    pts = []
    for i in range(4):
        (x0, y0), (x1, y1) = corners[i], corners[(i + 1) % 4]
        for k in range(per_side):
            u = k / per_side
            pts.append((x0 + (x1 - x0) * u + rng.uniform(-jitter, jitter), y0 + (y1 - y0) * u + rng.uniform(-jitter, jitter)))
    return pts


def words(text, size, y, material, collection, x=0.0):
    """One centred line of flat lettering in the base font."""
    cu = bpy.data.curves.new("W", "FONT")
    cu.body = text
    if BASE_FONT is not None:
        cu.font = BASE_FONT
    cu.align_x = "CENTER"
    cu.size = size
    ob = bpy.data.objects.new("W", cu)
    collection.objects.link(ob)
    ob.location = (x, y, 0.1)
    ob.data.materials.append(material)
    return ob


def moved(points, scale, dx, dy):
    return [(x * scale + dx, y * scale + dy) for x, y in points]


def sheet_render(name, w, h, s, cam, collection):
    cam.ortho_scale = max(w, h) + 0.3
    s.camera.location = (0.0, 0.0, 5.0)
    px = 160
    s.render.resolution_x = int((w + 0.3) * px)
    s.render.resolution_y = int((h + 0.3) * px)
    cam.sensor_fit = "AUTO"
    s.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    wipe(collection)


def board_papers(s, cam, collection):
    """What is pinned to the tavern's notice board: the crew-wanted poster and the two notes beside it."""
    rng = random.Random(11)
    paper = flat_material("Paper", (0.9, 0.78, 0.55))
    edge = flat_material("PaperEdge", (0.45, 0.3, 0.15))
    ink = flat_material("Ink", (0.2, 0.09, 0.04))
    red = flat_material("RedInk", (0.62, 0.1, 0.06))
    hull = flat_material("PHull", (0.5, 0.25, 0.1))
    sail = flat_material("PSail", (0.98, 0.93, 0.8))
    sea = flat_material("PSea", (0.2, 0.42, 0.6))

    def sheet(w, h):
        pts = ragged(w, h, rng)
        shape(pts, edge, collection, -0.05, 0.05, depth=0.0)
        shape(pts, paper, collection, 0.0, 0.0, depth=0.0)

    # The poster, 4.6 by 6.4: the title, a band left clear for the knives with a mark at each knife's place, the boat.
    sheet(4.6, 6.4)
    words("CREW", 1.25, 2.05, red, collection)
    words("WANTED", 0.92, 1.2, red, collection)
    for sx in (-1.35, -0.45, 0.45, 1.35):
        for sy in (0.7, -0.4):
            words("X", 0.26, sy - 0.1, ink, collection, x=sx)
    words("SIGN WITH YOUR KNIFE", 0.24, -0.88, ink, collection)
    wave = [(-2.0, -2.95), (2.0, -2.95), (2.0, -2.45), (1.5, -2.32), (1.0, -2.45), (0.5, -2.32), (0.0, -2.45), (-0.5, -2.32), (-1.0, -2.45), (-1.5, -2.32), (-2.0, -2.45)]
    boat = [
        ([(-0.62, 0.02), (0.7, 0.02), (0.46, -0.3), (-0.48, -0.3)], hull),
        ([(-0.03, 0.02), (0.03, 0.02), (0.03, 0.98), (-0.03, 0.98)], hull),
        ([(0.06, 0.1), (0.06, 0.86), (0.6, 0.14)], sail),
        ([(-0.06, 0.14), (-0.06, 0.7), (-0.46, 0.14)], sail),
        ([(0.03, 0.98), (0.03, 0.84), (-0.24, 0.91)], red),
    ]
    for i, (pts, mat) in enumerate(boat):
        place = moved(pts, 1.0, 0.0, -2.2)
        shape(place, ink, collection, 0.1, 0.035, depth=0.0)
        shape(place, mat, collection, 0.14 + 0.01 * i, 0.0, depth=0.0)
    shape(wave, sea, collection, 0.2, 0.0, depth=0.0)
    sheet_render("board_poster", 4.6, 6.4, s, cam, collection)

    # The clock's note, 3.8 by 5.6: a heading, and room under it for the time.
    sheet(3.8, 5.6)
    words("SAILING", 0.72, 1.7, ink, collection)
    words("IN", 0.72, 0.9, ink, collection)
    sheet_render("board_clock", 3.8, 5.6, s, cam, collection)

    # The bar's note, 3.8 by 5.6.
    sheet(3.8, 5.6)
    words("THE BAR", 0.62, 1.75, red, collection)
    words("SELLS", 0.62, 1.0, red, collection)
    words("TAPE  PASTE", 0.3, 0.2, ink, collection)
    words("BUNGS  BUCKETS", 0.3, -0.25, ink, collection)
    words("HARPOONS", 0.3, -0.7, ink, collection)
    words("HOT MEALS", 0.3, -1.15, ink, collection)
    sheet_render("board_bar", 3.8, 5.6, s, cam, collection)
    s.camera.location = (0.0, CENTRE_Y, 5.0)


def outline_material():
    m = bpy.data.materials.new("Outline")
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.09, 0.035, 0.015, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0
    return m


wobble_x = wobble_y = None
BASE_FONT = None   # a bpy font; None is Blender's own
PLAIN = False      # the small-text letters: no wandering edge, a heavier outline


def letter(char, gold, dark, collection):
    """A puffy letter with its outline behind it, both under one empty. Returns (empty, width)."""
    root = bpy.data.objects.new("L_" + char, None)
    collection.objects.link(root)
    width = 0.0
    for outline in (False, True):
        cu = bpy.data.curves.new("T", "FONT")
        cu.body = char
        if BASE_FONT is not None:
            cu.font = BASE_FONT
        cu.align_x = "CENTER"
        cu.size = 1.0
        cu.extrude = 0.03 if outline else 0.07
        cu.bevel_depth = (0.02 if PLAIN else 0.03) if outline else (0.015 if PLAIN else 0.04)
        cu.bevel_resolution = 6
        cu.offset = (0.085 if PLAIN else 0.06) if outline else (0.012 if PLAIN else 0.0)
        cu.resolution_u = 24
        curve_ob = bpy.data.objects.new("C", cu)
        collection.objects.link(curve_ob)
        bpy.context.view_layer.update()
        # A displacement needs a mesh, so the text is turned into one.
        mesh = bpy.data.meshes.new_from_object(curve_ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(curve_ob, do_unlink=True)
        bpy.data.curves.remove(cu)
        ob = bpy.data.objects.new("T", mesh)
        collection.objects.link(ob)
        ob.parent = root
        for poly in mesh.polygons:
            poly.use_smooth = True
        # Hand-cut: the edge wanders a little, the same way for the letter and its outline.
        for axis, tex in (("X", wobble_x), ("Y", wobble_y)):
            mod = ob.modifiers.new("Wobble" + axis, "DISPLACE")
            mod.texture = tex
            mod.direction = axis
            mod.texture_coords = "GLOBAL"
            mod.strength = 0.0 if PLAIN else 0.05
            mod.mid_level = 0.5
        ob.location = (0.0, 0.0, -0.2 if outline else 0.0)
        ob.data.materials.append(dark if outline else gold)
        if outline:
            bpy.context.view_layer.update()
            width = ob.dimensions.x
    return root, width


def clear_letters(collection):
    for ob in list(collection.objects):
        data = ob.data
        bpy.data.objects.remove(ob, do_unlink=True)
        if data is not None and data.users == 0 and isinstance(data, bpy.types.Mesh):
            bpy.data.meshes.remove(data)


def pixels_of(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    return px


def shave(px, radius):
    """Takes hairline spikes off a rendered letter: anything thinner than about twice the radius loses its alpha."""
    a = px[:, :, 3]
    pad = np.pad(a, radius, mode="constant")
    h, w = a.shape
    offsets = [(dy, dx) for dy in range(-radius, radius + 1) for dx in range(-radius, radius + 1) if dy * dy + dx * dx <= radius * radius]
    eroded = np.ones_like(a)
    for dy, dx in offsets:
        eroded = np.minimum(eroded, pad[radius + dy:radius + dy + h, radius + dx:radius + dx + w])
    pad = np.pad(eroded, radius, mode="constant")
    opened = np.zeros_like(a)
    for dy, dx in offsets:
        opened = np.maximum(opened, pad[radius + dy:radius + dy + h, radius + dx:radius + dx + w])
    px[:, :, 3] = np.minimum(a, opened)
    return px


def save_pixels(px, path):
    h, w, _ = px.shape
    img = bpy.data.images.new("out", w, h, alpha=True)
    img.pixels = px.ravel().tolist()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def strip(text, s, cam, gold, dark, letters, path, rng):
    """One line of text, each letter a little off true, rendered to path. Returns its pixels."""
    cursor, made = 0.0, []
    for ch in text:
        if ch == " ":
            cursor += 0.45
            continue
        root, width = letter(ch, gold, dark, letters)
        scale = rng.uniform(0.96, 1.1)
        root.scale = (scale, scale, scale)
        root.location = (cursor + width * scale * 0.5, rng.uniform(-0.05, 0.05), 0.0)
        root.rotation_euler = (0.0, 0.0, math.radians(rng.uniform(-6.0, 6.0)))
        cursor += width * scale * 0.93
        made.append(root)
    for root in made:
        root.location.x -= cursor * 0.5
    cam.ortho_scale = 22.0
    s.render.resolution_x = 2600
    s.render.resolution_y = int(2600 * 1.7 / 22.0)
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    px = pixels_of(path)
    clear_letters(letters)
    return px


def sheet(fonts):
    """A comparison sheet: one strip per font file, top to bottom in the order given."""
    global wobble_x, wobble_y, BASE_FONT
    os.makedirs(OUT, exist_ok=True)
    s, cam, _ = scene_setup()
    gold, dark = gold_material(), outline_material()
    wobble_x = bpy.data.textures.new("WobbleX", "CLOUDS")
    wobble_x.noise_scale = 0.45
    wobble_y = bpy.data.textures.new("WobbleY", "CLOUDS")
    wobble_y.noise_scale = 0.38
    letters = bpy.data.collections.new("Letters")
    s.collection.children.link(letters)
    tmp = os.path.join(OUT, "_strip_tmp.png")
    rows = []
    for i, path in enumerate(fonts):
        BASE_FONT = bpy.data.fonts.load(path)
        rows.append(strip("%d  SHIPFACED  HOST JOIN SETTINGS" % (i + 1), s, cam, gold, dark, letters, tmp, random.Random(5)))
    rows.reverse()   # pixel rows run bottom-up
    out = np.concatenate(rows, axis=0)
    back = np.zeros_like(out)
    back[:, :, :3] = (0.16, 0.09, 0.05)
    back[:, :, 3] = 1.0
    a = out[:, :, 3:4]
    back[:, :, :3] = out[:, :, :3] * a + back[:, :, :3] * (1.0 - a)
    save_pixels(back, os.path.join(OUT, "font_sheet.png"))
    os.remove(tmp)
    print("FONT_SHEET_DONE %d" % len(fonts))


def atlas(name, s, cam, gold, dark, letters, tmp):
    """Renders every glyph to a tile and packs them: <name>.png and <name>.json in OUT."""
    s.render.resolution_x = s.render.resolution_y = TILE
    cam.ortho_scale = SPAN
    tiles = []
    for ch in GLYPHS:
        letter(ch, gold, dark, letters)
        s.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        px = shave(pixels_of(tmp), 6 if PLAIN else 3)
        cols = np.where(px[:, :, 3].max(axis=0) > 0.02)[0]
        x0, x1 = (int(cols[0]), int(cols[-1]) + 1) if len(cols) else (TILE // 2 - 8, TILE // 2 + 8)
        x0, x1 = max(0, x0 - 2), min(TILE, x1 + 2)
        tiles.append((ch, px[:, x0:x1, :]))
        clear_letters(letters)
    atlas_w = 2048
    x = y = 0
    places = []
    for ch, t in tiles:
        w = t.shape[1]
        if x + w > atlas_w:
            x, y = 0, y + TILE
        places.append((ch, x, y, w))
        x += w + 2
    atlas_h = 1
    while atlas_h < y + TILE:
        atlas_h *= 2
    sheet_px = np.zeros((atlas_h, atlas_w, 4), dtype=np.float32)
    glyphs = []
    for (ch, t), (_, gx, gy, w) in zip(tiles, places):
        sheet_px[gy:gy + TILE, gx:gx + w, :] = t
        glyphs.append({"c": ch, "x": gx, "y": gy, "w": w, "h": TILE, "adv": round(w * 0.88, 1)})
    save_pixels(sheet_px, os.path.join(OUT, name + ".png"))
    # The baseline's height in a tile, from the tile's bottom edge.
    baseline = (SPAN * 0.5 - CENTRE_Y) / SPAN * TILE
    with open(os.path.join(OUT, name + ".json"), "w", encoding="utf-8") as f:
        json.dump({"tile": TILE, "baseline": round(baseline, 1), "space": round(TILE * 0.3, 1),
                   "atlasW": atlas_w, "atlasH": atlas_h, "glyphs": glyphs}, f, indent=1)

    return len(glyphs), atlas_w, atlas_h


def main():
    global BASE_FONT
    if "--sheet" in sys.argv:
        sheet(sys.argv[sys.argv.index("--sheet") + 1:])
        return
    # The base letter shapes: Trade Winds (SIL Open Font License 1.1, tools/blender/fonts/tradewinds/OFL.txt) unless
    # another font file is named with --font.
    here = os.path.dirname(os.path.abspath(__file__))
    font_path = sys.argv[sys.argv.index("--font") + 1] if "--font" in sys.argv else os.path.join(here, "fonts", "tradewinds", "TradeWinds-Regular.ttf")
    os.makedirs(OUT, exist_ok=True)
    tmp = os.path.join(OUT, "_glyph_tmp.png")
    s, cam, _ = scene_setup()
    BASE_FONT = bpy.data.fonts.load(font_path)   # after the reset, which clears loaded fonts
    gold, dark = gold_material(), outline_material()
    global wobble_x, wobble_y
    wobble_x = bpy.data.textures.new("WobbleX", "CLOUDS")
    wobble_x.noise_scale = 0.45
    wobble_y = bpy.data.textures.new("WobbleY", "CLOUDS")
    wobble_y.noise_scale = 0.38
    letters = bpy.data.collections.new("Letters")
    s.collection.children.link(letters)

    count, atlas_w, atlas_h = atlas("menu_font", s, cam, gold, dark, letters, tmp)

    # ---- the same letters plain, for small text: flat cream with a heavy outline, no foam, dents or wandering edge ----
    global PLAIN
    PLAIN = True
    atlas("menu_font_small", s, cam, plain_material(), dark, letters, tmp)
    PLAIN = False

    # ---- the ship for the voyage's track ----
    ship(s, cam, letters, dark)
    board_papers(s, cam, letters)
    s.render.resolution_x = s.render.resolution_y = TILE
    cam.ortho_scale = SPAN

    # ---- the title, each letter a little off true ----
    rng = random.Random(5)
    cursor, made = 0.0, []
    for ch in TITLE:
        root, width = letter(ch, gold, dark, letters)
        scale = rng.uniform(0.94, 1.14)
        root.scale = (scale, scale, scale)
        root.location = (cursor + width * scale * 0.5, rng.uniform(-0.07, 0.07), 0.0)
        root.rotation_euler = (0.0, 0.0, math.radians(rng.uniform(-8.0, 8.0)))
        cursor += width * scale * 0.93
        made.append(root)
    total = cursor + 0.2
    for root in made:
        root.location.x -= total * 0.5 - 0.1
    cam.ortho_scale = total + 0.3
    s.render.resolution_x = 2048
    s.render.resolution_y = int(2048 * 1.75 / (total + 0.3))
    s.render.filepath = os.path.join(OUT, "menu_logo.png")
    bpy.ops.render.render(write_still=True)
    logo_path = os.path.join(OUT, "menu_logo.png")
    save_pixels(shave(pixels_of(logo_path), 6), logo_path)
    if os.path.exists(tmp):
        os.remove(tmp)
    print("MENU_FONT_DONE glyphs=%d atlas=%dx%d logo=%dx%d" % (count, atlas_w, atlas_h, s.render.resolution_x, s.render.resolution_y))


main()
