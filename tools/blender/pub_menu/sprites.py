# The wooden and iron parts of the pub menu, rendered on a clear ground with a soft shadow, one PNG each.
#   blender -b --factory-startup -P tools/blender/pub_menu/sprites.py -- <work dir> <out dir> [samples] [name,name]
# Run textures.py first: it makes the slates and papers these boards wear. A sprite's size on screen is its FRAMES entry
# in units (100 pixels of a 1920 x 1080 screen), which Game/PubUi.cs repeats.
import bpy, math, os, random, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from timber_kit import *

args = sys.argv[sys.argv.index("--") + 1:]
WORK, OUT = args[0], args[1]
SAMPLES = int(args[2]) if len(args) > 2 else 48
ONLY = args[3].split(",") if len(args) > 3 else None

# name: (width, height, pixels a unit, shadow)
FRAMES = {
    "pub_sign": (6.0, 2.4, 150, True), "pub_sign_hot": (6.4, 2.4, 150, True), "pub_sign_off": (6.0, 2.4, 150, True),
    "pub_plank": (8.8, 1.8, 150, True), "pub_rope": (0.4, 4.0, 150, False), "pub_hoop": (0.48, 0.48, 200, False),
    "pub_knife": (2.4, 2.4, 150, True), "pub_knife_row": (2.4, 2.4, 150, True),
    "pub_join": (14.2, 8.4, 144, True), "pub_slate": (6.4, 4.2, 150, True),
    "pub_docket": (6.0, 3.8, 150, True), "pub_note": (2.45, 1.8, 150, True),
    "pub_settings": (25.6, 10.8, 100, False),
}


def lights(key):
    world((1, .72, .48), .42 * key)
    light("AREA", (-6, 9, 14), 1900 * key, (1, .78, .55), 7, (0, 0, 0))
    light("AREA", (9, 3, 10), 500 * key, (1, .62, .34), 5, (0, 0, 0))
    light("AREA", (0, -10, 6), 160 * key, (.7, .6, 1), 6, (0, 0, 0))


def sign(M, R, w, h, wood):
    plank(w, h * .50, .22, wood, (0, h * .253, 0), R)
    plank(w * .985, h * .50, .22, wood, (.02, -h * .253, .02), R)
    straps(M, w, h)


def straps(M, w, h):
    for s in (-1, 1):
        x = s * (w / 2 - .42)
        poly([(-.085, -h * .44), (.085, -h * .44), (.085, h * .44), (-.085, h * .44)], .05, M["iron"], (x, 0, .225), bevel=.02)
        for y in (-h * .33, h * .33):
            nail(x, y, .27, M, None, .055)


def frame(M, R, w, h, t, d):
    """A honey-wood frame round a board w x h, timbers t wide, a nail at each corner."""
    for s in (-1, 1):
        plank(w + 2 * t, t, d, M["honey"], (0, s * (h / 2 + t * .3), 0), R)
        plank(h + t * .4, t, d + .02, M["honey"], (s * (w / 2 + t * .3), 0, .02), R, rot=90)
        for k in (-1, 1):
            nail(s * (w / 2 + t * .3), k * (h / 2 + t * .3), d + .04, M, None, .055 if t < .4 else .10)


def draw(name, M, R):
    if name == "pub_sign":
        lights(.95); sign(M, R, 5.0, 1.32, M["sign"])
    elif name == "pub_sign_hot":
        lights(.95); sign(M, R, 5.3, 1.40, M["signhot"]); light("POINT", (-1, 1.2, 3), 260, (1, .72, .36), .8)
    elif name == "pub_sign_off":
        lights(.95); sign(M, R, 5.0, 1.32, M["dark"])
    elif name == "pub_plank":
        lights(1.0); plank(7.9, .92, .22, M["sign"], (0, 0, 0), R)
    elif name == "pub_rope":
        lights(1.0); curve([(0, -2.4, 0), (0, -.8, 0), (0, .8, 0), (0, 2.4, 0)], .068, M["rope"])
    elif name == "pub_hoop":
        lights(1.0); curve([(.13 * math.cos(a * math.pi / 12), .13 * math.sin(a * math.pi / 12), 0) for a in range(25)], .035, M["iron"])
    elif name == "pub_knife":
        lights(1.0); knife(M, (0, 0, 0), (-38, 34, 0), 1.0, "sailor")
    elif name == "pub_knife_row":
        lights(1.0); knife(M, (0, 0, 0), (-40, -36, 0), 1.0, "sailor")
    elif name == "pub_join":
        lights(1.0); w, h = 12.0, 6.5
        quad(w, h, image_mat("b", os.path.join(WORK, "join.png"), .95, emit=.42), (0, 0, .05))
        poly([(-w/2-.1, -h/2-.1), (w/2+.1, -h/2-.1), (w/2+.1, h/2+.1), (-w/2-.1, h/2+.1)], .12, M["dark"], (0, 0, -.15))
        frame(M, R, w, h, .58, .34)
        plank(w + .4, .30, .75, M["dark"], (0, -h/2 - .42, .1), R)                    # the ledge, with chalk on it
        for x, c in ((-4.6, "foam"), (-4.1, "foam"), (4.9, "drink")):
            lathe([(.075, 0), (.085, .02), (.085, .55), (.07, .58)], M[c], (x, -h/2 - .17, .6), (0, 90, R.uniform(-12, 12)), sides=12)
        light("POINT", (0, 2.9, 4), 180, (1, .72, .36), .8)
    elif name == "pub_slate":
        lights(1.0); w, h = 4.9, 2.6
        quad(w, h, image_mat("b", os.path.join(WORK, "slate.png"), .95, emit=.45), (0, 0, .05))
        poly([(-w/2, -h/2), (w/2, -h/2), (w/2, h/2), (-w/2, h/2)], .1, M["dark"], (0, 0, -.1))
        frame(M, R, w, h, .25, .26)
    elif name == "pub_docket":
        lights(1.0)
        quad(5.2, 3.0, image_mat("dk", os.path.join(WORK, "docket.png"), .95, emit=.30), (0, 0, .04))
        nail(0, 1.38, .05, M, None, .09)
    elif name == "pub_note":
        lights(1.0)
        quad(1.75, 1.1, image_mat("n", os.path.join(WORK, "note.png"), .95, emit=.30), (0, 0, .04)); nail(0, .42, .05, M, None, .06)
    elif name == "pub_settings":
        lights(.85)
        bar = wood("bar", (.045, .016, .008), (.085, .031, .014), (.135, .052, .022))
        quad(60, 30, M["line"], (0, 0, -1.2))
        for i in range(6):                                                               # the bar's top, dark planks
            plank(28, 2.28, .3, bar, (R.uniform(-1, 1), -5.6 + i * 2.3, -.62), R, bevel=.05)
        poly([(-8.42, -4.12), (8.42, -4.12), (8.42, 4.12), (-8.42, 4.12)], .10, M["dark"], (0, .75, -.18), bevel=.05)
        quad(16.6, 8.0, image_mat("p", os.path.join(WORK, "card.png"), .95, emit=.30), (0, .75, .02))
        for x, y in ((-8.15, 4.5), (8.15, 4.5), (-8.15, -3.0), (8.15, -3.0)):
            nail(x, y, .03, M, None, .13)
        for x, y in ((-6.2, -4.55), (-5.62, -4.28), (-5.45, -4.86)):                       # a few coins
            lathe([(.34, 0), (.34, .07), (.28, .08), (.27, .06), (.001, .06)], flat("cn", (.95, .50, .07), .4), (x, y, -.30), sides=26, smooth=False)
        e = empty((7.75, -4.62, .35), (0, 0, 14)); t = empty((0, 0, 0), (0, -90, 0), e, .92)      # a tankard, tipped over
        lathe([(.52, 0), (.56, .04), (.50, .7), (.47, 1.36), (.47, 1.40), (.40, 1.40), (.40, 1.0)], M["honey"], sides=12, parent=t, smooth=False)
        for h in (.2, 1.05):
            lathe([(.575 - .05 * h, h), (.575 - .05 * h, h + .16)], M["iron"], sides=26, parent=t)
        curve([(0, .48, 1.12), (0, .98, 1.16), (0, 1.02, .7), (0, .96, .30), (0, .50, .26)], .09, M["honey"], t)
        turn = [i * 2 * math.pi / 72 for i in range(72)]
        pool = [(5.98 + 1.05 * (1 + .14 * math.sin(3 * a + .6) + .06 * math.sin(5 * a)) * math.cos(a),
                 -4.72 + .46 * (1 + .16 * math.cos(2 * a + 1) + .07 * math.sin(4 * a)) * math.sin(a)) for a in turn]
        poly(pool, .05, flat("spill", (.80, .33, .02), .08), (0, 0, -.30), bevel=.03)
        froth = flat("fm", (1, .90, .70), .5)
        for i in range(9):
            a, rr = i * .7, .02 * i + .06
            lathe([(.001, -.05), (.09, -.02), (.11, .02), (.07, .07), (.001, .09)], froth, (6.5 + rr * 2.2 * math.cos(a), -4.72 + rr * math.sin(a), -.22), sides=12, scale=R.uniform(.8, 1.5))
        light("POINT", (8.5, 6, 5), 420, (1, .6, .25), .6); light("POINT", (-9, -5, 5), 300, (1, .6, .25), .6)


def blur(a, s):
    k = np.exp(-0.5 * (np.arange(-int(3 * s), int(3 * s) + 1) / s) ** 2); k /= k.sum()
    a = np.apply_along_axis(lambda r: np.convolve(r, k, "same"), 0, a)
    return np.apply_along_axis(lambda r: np.convolve(r, k, "same"), 1, a)


def drop_shadow(path, px):
    """The board's soft shadow under it: down by 0.16 of a unit, as wide as 0.2, half dark."""
    img = bpy.data.images.load(path); w, h = img.size
    p = np.array(img.pixels[:], np.float32).reshape(h, w, 4)            # rows from the bottom up
    a = p[..., 3]; down = int(.16 * px); s = np.zeros_like(a); s[:h - down] = a[down:]; s = blur(s, .15 * px) * .5
    edge = int(.12 * px)                                                 # nothing left hanging at the frame's edge
    ramp = np.minimum(np.minimum(np.arange(w), np.arange(w)[::-1])[None, :], np.minimum(np.arange(h), np.arange(h)[::-1])[:, None]) / edge
    s *= np.clip(ramp, 0, 1)
    out = a + s * (1 - a)
    p[..., :3] = p[..., :3] * (a / np.maximum(out, 1e-4))[..., None]; p[..., 3] = out
    img.pixels = p.ravel().tolist(); img.filepath_raw = path; img.file_format = "PNG"; img.save()


for name, (w, h, px, shadow) in FRAMES.items():
    if ONLY and name not in ONLY:
        continue
    scene = reset(4 * round(w * px / 4), 4 * round(h * px / 4), SAMPLES, 100, name != "pub_settings")
    M = std(); M["sailor"] = flat("sailor", (.60, .035, .02), .4)
    panel_cam(h)
    draw(name, M, random.Random(12))
    out = os.path.join(OUT, name + ".png")
    if name == "pub_settings":
        scene.render.image_settings.color_mode = "RGB"
    render(out)
    if shadow:
        drop_shadow(out, px)
    print("SPRITE", name, flush=True)
