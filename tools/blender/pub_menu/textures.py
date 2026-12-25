# The flat art of the pub menu: chalk, slate, paper, ink. Python 3 with numpy, Pillow and opencv-python-headless.
#   python tools/blender/pub_menu/textures.py <work dir> <Resources/Ui>
# Writes papers and slates for sprites.py into <work dir>, and the finished flat sprites into <Resources/Ui>.
# One unit is 100 pixels of a 1920 x 1080 screen; U is the pixels a unit gets here.
import json, math, os, random, sys
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = os.path.join(HERE, "..", "..", "..", "game", "Assets", "Shipfaced", "Resources", "Fonts", "ShantellSans-ExtraBold.ttf")
WORK, UI = sys.argv[1], sys.argv[2]
os.makedirs(WORK, exist_ok=True)
U = 200
INK, RED, AMBER = (58, 27, 12), (150, 28, 16), (238, 150, 30)


def noise(w, h, cell, seed, octaves=4):
    r = np.random.default_rng(seed)
    out, a, total = np.zeros((h, w), np.float32), 1.0, 0.0
    for i in range(octaves):
        c = max(1, cell / 2 ** i)
        g = r.random((int(h / c) + 3, int(w / c) + 3)).astype(np.float32)
        out += a * cv2.resize(g, (w, h), interpolation=cv2.INTER_CUBIC)
        total += a
        a *= 0.55
    return out / total


def wobble(pts, rng, j=0.02, n=14):
    """A hand-drawn line through the points (units), in pixels."""
    out = []
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        for i in range(n):
            u = i / n
            out.append(((x0 + (x1 - x0) * u + rng.uniform(-j, j)) * U, (y0 + (y1 - y0) * u + rng.uniform(-j, j)) * U))
    out.append((pts[-1][0] * U, pts[-1][1] * U))
    return out


def stroke(d, pts, w):
    q = np.array(pts, np.float32)
    for _ in range(2):
        q[1:-1] = q[:-2] * 0.25 + q[1:-1] * 0.5 + q[2:] * 0.25
    d.line([tuple(a) for a in q], fill=255, width=int(w * U), joint="curve")
    r = w * U / 2
    for a in (q[0], q[-1]):
        d.ellipse([a[0] - r, a[1] - r, a[0] + r, a[1] + r], fill=255)


def mask(w, h):
    m = Image.new("L", (int(w * U), int(h * U)), 0)
    return m, ImageDraw.Draw(m)


def slate(w, h, seed, clear):
    """Dark slate with old chalk wiped about, kept faint where words go (clear: boxes, units)."""
    W, H = int(w * U), int(h * U)
    n = noise(W, H, 500, seed, 5)
    streaks = cv2.resize(noise(W // 6, H, 40, seed + 1, 3), (W, H))
    smears = np.clip((noise(W, H, 260, seed + 2, 3) - 0.5) * 3.0, 0, 1) * np.clip((streaks - 0.38) * 2, 0, 1)
    keep = np.ones((H, W), np.float32)
    for x0, y0, x1, y1 in clear:
        keep[int(max(0, y0) * U):int(y1 * U), int(max(0, x0) * U):int(x1 * U)] = 0.12
    keep = cv2.GaussianBlur(keep, (0, 0), 60)
    base = np.array([33, 43, 40], np.float32)[None, None] * (0.86 + 0.3 * n[..., None])
    base += smears[..., None] * keep[..., None] * np.array([40, 44, 40])
    return np.clip(base + np.random.default_rng(seed).normal(0, 2.0, (H, W, 1)), 0, 255)


def chalk_alpha(m, seed, strong=0.95):
    """How much chalk is on the board where the mask is drawn: broken at the grain, dusty round the edge."""
    a = np.asarray(m.filter(ImageFilter.GaussianBlur(1.6)), np.float32) / 255
    H, W = a.shape
    grain = np.clip((noise(W, H, 7, seed, 3) - 0.22) * 6, 0, 1) * 0.26 + 0.74
    grain *= 0.92 + 0.16 * noise(W, H, 60, seed + 9, 2)
    solid = np.clip(a * 1.15, 0, 1) * grain * strong
    return np.clip(solid + cv2.GaussianBlur(a, (0, 0), 16) * 0.10 * (1 - a), 0, 1)


def chalked(base, m, col, seed):
    a = chalk_alpha(m, seed)[..., None]
    return base * (1 - a) + np.array(col, np.float32) * a


def paper(w, h, seed):
    W, H = int(w * U), int(h * U)
    n, f = noise(W, H, 700, seed, 5), noise(W, H, 10, seed + 3, 3)
    base = np.array([236, 205, 150], np.float32) * (0.90 + 0.16 * n[..., None]) * (0.975 + 0.05 * f[..., None])
    yy, xx = np.mgrid[0:H, 0:W]
    e = np.minimum(np.minimum(xx, W - xx), np.minimum(yy, H - yy)) / U + (noise(W, H, 160, seed + 5, 4) - 0.5) * 0.5
    k = np.clip(1 - e / 0.55, 0, 1) ** 1.6
    return base * (1 - k[..., None] * 0.55) + np.array([120, 70, 28]) * k[..., None] * 0.55


def ring_stain(b, x, y, r, s, seed):
    H, W = b.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W]
    d, a = np.hypot(xx / U - x, yy / U - y), np.arctan2(yy / U - y, xx / U - x)
    n = 0.55 + 0.45 * np.sin(a + seed) + 0.25 * np.sin(a * 3 + seed * 2)
    m = np.exp(-((d - r) / 0.055) ** 2) * np.clip(n, 0.1, 1.2) + 0.5 * np.exp(-((d - r + 0.12) / 0.03) ** 2) * np.clip(n - 0.4, 0, 1)
    return b * (1 - (m * s)[..., None]) + np.array([112, 58, 18]) * (m * s)[..., None]


def work(a, name):
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(os.path.join(WORK, name))


def sprite(rgb, alpha, name, size):
    """A finished sprite: straight alpha, sides a multiple of four so it can be compressed."""
    W, H = (int(math.ceil(v / 4.0)) * 4 for v in size)
    a = np.clip(np.asarray(alpha, np.float32), 0, 1)
    c = np.asarray(rgb, np.float32)
    if c.ndim == 1:
        c = np.broadcast_to(c, a.shape + (3,))
    a2 = cv2.resize(a, (W, H), interpolation=cv2.INTER_AREA)
    c2 = cv2.resize(np.array(c * a[..., None]), (W, H), interpolation=cv2.INTER_AREA) / np.maximum(a2, 1e-4)[..., None]
    c2 = np.where(a2[..., None] > 0.002, c2, c.reshape(-1, 3).mean(0) if c.ndim == 3 else c)
    Image.fromarray(np.dstack([np.clip(c2, 0, 255), a2 * 255]).round().astype(np.uint8), "RGBA").save(os.path.join(UI, name + ".png"), optimize=True)


# ---- into the 3D boards ------------------------------------------------------------------------------------------------

def boards():
    work(slate(12.0, 6.5, 11, [(1, .35, 11, 1.6), (1.2, 1.9, 10.8, 4.5), (1.5, 4.8, 10.5, 6)]), "join.png")
    work(slate(4.9, 2.6, 21, [(0, 0, 4.9, 2.6)]), "slate.png")
    b = ring_stain(ring_stain(paper(16.6, 8.0, 41), 14.9, 6.95, .62, .30, 2), 15.75, .85, .62, .26, 4)
    x = np.abs(np.arange(b.shape[1]) / U - 8.3)              # the fold down the middle
    work(b * (1 - (np.exp(-(x / .16) ** 2) * .30 + np.exp(-(x / .6) ** 2) * .12)[None, :, None]), "card.png")
    work(paper(5.2, 3.0, 51), "docket.png")
    work(paper(1.75, 1.1, 71), "note.png")


# ---- finished flat sprites ---------------------------------------------------------------------------------------------

def chalk_letters():
    """Capitals, digits and ? in chalk, white so the game tints them. Eight across, each in a 256 pixel cell."""
    letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789?"
    cell, cols, em = 256, 8, 224
    font = ImageFont.truetype(FONT, em * 2)
    rows = -(-len(letters) // cols)
    out = np.zeros((rows * cell, cols * cell), np.float32)
    table = []
    for i, ch in enumerate(letters):
        m = Image.new("L", (cell * 2, cell * 2), 0)
        ImageDraw.Draw(m).text((cell, cell), ch, font=font, fill=255, anchor="mm")
        a = cv2.resize(chalk_alpha(m, 100 + i, 0.99), (cell, cell), interpolation=cv2.INTER_AREA)
        x, y = (i % cols) * cell, (i // cols) * cell
        out[y:y + cell, x:x + cell] = a
        table.append(round(font.getlength(ch) / (em * 2), 4))
    img = np.dstack([np.full(out.shape + (3,), 255.0), out * 255]).round().astype(np.uint8)
    Image.fromarray(img, "RGBA").save(os.path.join(UI, "pub_chalk.png"), optimize=True)
    print("PubUi.Chalk: letters %r, cell %d, em %d, advances %s" % (letters, cell, em, table))


def chalk_shapes():
    rng = random.Random(4)
    for name, w in (("pub_box", .05), ("pub_box_on", .075)):        # one square of the code, 1.86 x 2.4, 0.12 of room round it
        m, d = mask(2.1, 2.64)
        x0, y0, x1, y1 = .12, .12, 1.98, 2.52
        stroke(d, wobble([(x0 - .04, y0), (x1, y0 + .01), (x1 - .01, y1), (x0, y1), (x0, y0 - .04)], rng, .008), w)
        sprite((255, 255, 255), chalk_alpha(m, 2), name, (2.1 * 150, 2.64 * 150))
    # what is written on the floor board, its code left for the game to write
    w, h = 4.4, 4.4 * 0.96 / 0.74
    rng = random.Random(8)
    b = slate(w, h, 31, [(0, .2, w, 1.6), (0, 2.2, w, 4.4)])
    font = lambda s: ImageFont.truetype(FONT, int(s * U))
    m, d = mask(w, h)
    d.text((w / 2 * U, .80 * U), "Crew wanted", font=font(.56), fill=255, anchor="mm")
    stroke(d, wobble([(.55, 1.28), (3.85, 1.24)], rng, .02), .05)
    d.text((w / 2 * U, 1.88 * U), "Boat code", font=font(.48), fill=255, anchor="mm")
    b = chalked(b, m, (247, 240, 218), 1)
    m, d = mask(w, h)
    at = lambda x, y: (2.2 + x * 1.25, 4.85 - y * 1.0)
    for pts in ([(-.62, .02), (.7, .02), (.46, -.3), (-.48, -.3), (-.62, .02)], [(0, .02), (0, .95)],
                [(.08, .12), (.08, .86), (.6, .14), (.08, .12)], [(-.08, .14), (-.08, .7), (-.46, .14), (-.08, .14)]):
        stroke(d, wobble([at(*p) for p in pts], rng, .008), .05)
    stroke(d, [((.5 + i * .1) * U, (5.30 + .07 * math.sin(i * 1.05)) * U) for i in range(35)], .05)
    b = chalked(b, m, (200, 206, 192), 3)
    img = Image.fromarray(np.clip(b, 0, 255).astype(np.uint8)).resize((788, 1024), Image.LANCZOS)
    img.save(os.path.join(UI, "pub_floorboard.png"), optimize=True)


def inks():
    rng = random.Random(6)
    for name, rx, ry in (("pub_ring_s", .52, .32), ("pub_ring_m", .95, .32), ("pub_ring_l", 1.52, .32)):   # a word circled in red
        m, d = mask(2 * rx + .3, 2 * ry + .3)
        pts = []
        for i in range(48):
            a, k = -2.4 + i / 47 * 2 * math.pi * 1.07, 1 + .05 * i / 47
            pts.append(((rx + .15 + rx * k * math.cos(a)) * U, (ry + .15 + ry * k * math.sin(a)) * U))
        stroke(d, pts, .055)
        sprite(RED, np.asarray(m, np.float32) / 255 * .96, name, ((2 * rx + .3) * 150, (2 * ry + .3) * 150))
    # the picked row: a swash of spilled drink with an inked edge
    w, h = 7.2, 1.2
    m, d = mask(w, h)
    d.polygon(wobble([(.1, .1), (w - .12, .07), (w - .05, h - .12), (.18, h - .07), (.1, .1)], rng, .03), fill=255)
    swash = np.asarray(m.filter(ImageFilter.GaussianBlur(5)), np.float32) / 255 * .92
    m, d = mask(w, h)
    stroke(d, wobble([(.1, .1), (w - .12, .07), (w - .05, h - .10), (.18, h - .06), (.1, .1)], rng, .02), .05)
    line = np.asarray(m, np.float32) / 255 * .85
    a = line + swash * (1 - line)
    rgb = (np.array(INK) * line[..., None] + np.array((255, 208, 96)) * (swash * (1 - line))[..., None]) / np.maximum(a, 1e-4)[..., None]
    sprite(rgb, a, "pub_row", (w * 110, h * 110))
    # a slider's groove and what fills it, drawn in three pieces by the game
    m, d = mask(1.0, .22)
    d.rounded_rectangle([0, 0, U - 1, .22 * U - 1], radius=22, fill=255)
    i, d = mask(1.0, .22)
    d.rounded_rectangle([.045 * U, .045 * U, .955 * U, .175 * U], radius=13, fill=255)
    m, i = np.asarray(m, np.float32) / 255, np.asarray(i, np.float32) / 255
    sprite(np.array(INK) * (1 - i[..., None]) + np.array((205, 170, 115)) * i[..., None], m, "pub_groove", (200, 44))
    sprite(AMBER, i, "pub_drink", (200, 44))
    for name, r in (("pub_block", 8), ("pub_dot", 40)):                       # a step of the microphone's bar, and a dot
        m, d = mask(.4, .4)
        d.rounded_rectangle([.05 * U, .05 * U, .35 * U, .35 * U], radius=r, fill=255)
        sprite((255, 255, 255), np.asarray(m, np.float32) / 255, name, (48, 48))
    m, d = mask(.6, .6)                                                       # a key's outline, white
    d.rounded_rectangle([.06 * U, .06 * U, .54 * U, .54 * U], radius=16, outline=255, width=9)
    sprite((255, 255, 255), np.asarray(m, np.float32) / 255, "pub_key", (90, 90))


def tankard():
    """A slider's knob: a full tankard, flat colours and a dark outline."""
    k = 400
    im = Image.new("RGBA", (int(1.3 * k),) * 2, (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    px = lambda p: [((x + .60) * k, (.68 - y) * k) for x, y in p]
    handle = [(.3, .15), (.64, .15), (.64, -.3), (.3, -.3), (.3, -.17), (.5, -.17), (.5, .02), (.3, .02)]
    body = [(-.36, -.46), (.31, -.46), (.35, .3), (-.4, .3)]
    drink = [(-.27, -.33), (.22, -.33), (.25, .22), (-.3, .22)]
    foam = [(-.46, .24), (-.42, .5), (-.2, .6), (0, .52), (.2, .62), (.39, .5), (.42, .24)]
    for p in (handle, body, foam):
        d.line(px(p) + px(p)[:2], fill=(40, 16, 6, 255), width=int(.17 * k), joint="curve")
        d.polygon(px(p), fill=(40, 16, 6, 255))
    for p, c in ((handle, (150, 82, 32)), (body, (168, 92, 36)), (drink, (255, 172, 32)), (foam, (255, 240, 200))):
        d.polygon(px(p), fill=c + (255,))
    a = np.asarray(im, np.float32)
    sprite(a[..., :3], a[..., 3] / 255, "pub_knob", (160, 160))


# ---- the lettering, lit up -------------------------------------------------------------------------------------------

def lit(a, grow):
    """The game's foam lettering (menu_font.py) made to stand out on honey wood: every colour brighter and fuller, and
    its dark outline grown by so many pixels. a: RGBA, 0 to 255, with that much clear room round it."""
    c, alpha = a[..., :3] / 255, a[..., 3] / 255
    light = c.max(2)
    inside = np.clip((light - 0.42) / 0.16, 0, 1)[..., None]                 # not the outline, which stays dark
    up = 1 - (1 - c) ** np.array([2.3, 1.75, 1.15])                          # more red and gold than blue
    grey = up.mean(2, keepdims=True)
    up = np.clip(grey + (up - grey) * 1.06, 0, 1)
    dark = np.array([62, 27, 12]) / 255
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * grow + 1,) * 2)
    under = cv2.GaussianBlur(cv2.dilate(alpha.astype(np.float32), k), (0, 0), 0.8)
    face = (c * 0.5 + dark * 0.5) * (1 - inside) + up * inside
    out = np.maximum(alpha, under)
    rgb = (face * alpha[..., None] + dark * (1 - alpha[..., None]))
    return np.dstack([rgb, out])


def lit_letters():
    """The letters of a picked sign: pub_letters.png and its table, which MenuFont reads like menu_font's. pad: the room
    round each letter that the wider outline takes."""
    pad, wide = 14, 2048
    a = np.asarray(Image.open(os.path.join(UI, "menu_font.png")).convert("RGBA"), np.float32)
    t = json.load(open(os.path.join(UI, "menu_font.json")))
    tile, x, y, rows = t["tile"], 0, 0, []
    for g in t["glyphs"]:
        w = g["w"] + 2 * pad
        if x + w > wide:
            x, y = 0, y + tile + 2 * pad
        top = t["atlasH"] - g["y"] - g["h"]
        cut = a[top:top + g["h"], g["x"]:g["x"] + g["w"]]
        rows.append((dict(g, x=x, w=w, h=g["h"] + 2 * pad), y, lit(np.pad(cut, ((pad, pad), (pad, pad), (0, 0))), 8)))
        x += w + 2
    tall = int(math.ceil((y + tile + 2 * pad) / 4) * 4)
    out = np.zeros((tall, wide, 4), np.float32)
    for g, top, picture in rows:
        out[top:top + g["h"], g["x"]:g["x"] + g["w"]] = picture
        g["y"] = tall - top - g["h"]
    Image.fromarray((np.clip(out, 0, 1) * 255).round().astype(np.uint8), "RGBA").save(os.path.join(UI, "pub_letters.png"), optimize=True)
    t.update(atlasW=wide, atlasH=tall, pad=pad, glyphs=[g for g, _, _ in rows])
    json.dump(t, open(os.path.join(UI, "pub_letters.json"), "w", newline="\n"), indent=1)

    logo = np.asarray(Image.open(os.path.join(UI, "menu_logo.png")).convert("RGBA"), np.float32)
    logo = np.pad(logo, ((1, 1), (0, 0), (0, 0)))              # 512 tall: sides of four can be compressed
    Image.fromarray((np.clip(lit(logo, 6), 0, 1) * 255).round().astype(np.uint8), "RGBA").save(os.path.join(UI, "pub_logo.png"), optimize=True)


for make in (boards, chalk_letters, chalk_shapes, inks, tankard, lit_letters):
    make()
