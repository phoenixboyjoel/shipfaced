"""Tone down two shared textures without regenerating them. No spend.

usage: python -I tone_textures.py <dir holding the ORIGINAL two files> <out_dir>

The originals are the two files as committed in 49c6b2d (Git LFS: check them out, `git show` gives a pointer).
Never run this on the toned files:
it would tone them twice.

plaster:      less yellow, a little darker, large stains flattened (they repeat visibly on 2 m panels)
timber_light: orange pulled to honey brown, darker
Blurs wrap around, so the results still tile.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

src, out = Path(sys.argv[1]), Path(sys.argv[2])
out.mkdir(parents=True, exist_ok=True)


def load(name):
    return np.asarray(Image.open(src / name).convert("RGB"), dtype=np.float64) / 255.0


def wrap_blur(a, sigma):
    """Gaussian blur with wrap-around, per channel, by FFT."""
    h, w = a.shape[:2]
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    g = np.exp(-2.0 * (np.pi ** 2) * (sigma ** 2) * (fx ** 2 + fy ** 2))
    res = np.empty_like(a)
    for c in range(a.shape[2]):
        res[..., c] = np.real(np.fft.ifft2(np.fft.fft2(a[..., c]) * g))
    return res


def to_hsv(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx, mn = a.max(-1), a.min(-1)
    v = mx
    d = mx - mn
    s = np.where(mx > 0, d / np.maximum(mx, 1e-9), 0)
    h = np.zeros_like(mx)
    m = d > 1e-9
    rc = np.where(m, (mx - r) / np.maximum(d, 1e-9), 0)
    gc = np.where(m, (mx - g) / np.maximum(d, 1e-9), 0)
    bc = np.where(m, (mx - b) / np.maximum(d, 1e-9), 0)
    h = np.where(mx == r, bc - gc, np.where(mx == g, 2.0 + rc - bc, 4.0 + gc - rc))
    h = (h / 6.0) % 1.0
    return h, s, v


def from_hsv(h, s, v):
    i = np.floor(h * 6.0).astype(int) % 6
    f = h * 6.0 - np.floor(h * 6.0)
    p, q, t = v * (1 - s), v * (1 - s * f), v * (1 - s * (1 - f))
    r = np.choose(i, [v, q, p, p, t, v])
    g = np.choose(i, [t, v, v, q, p, p])
    b = np.choose(i, [p, p, t, v, v, q])
    return np.stack([r, g, b], -1)


def save(a, name):
    im = Image.fromarray(np.clip(a * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGB")
    im.save(out / name, quality=90)
    return im


def mean(a):
    return tuple(int(round(x * 255)) for x in a.reshape(-1, 3).mean(0))


def seam(a):
    return (float(np.abs(a[:, 0] - a[:, -1]).mean() * 255), float(np.abs(a[0] - a[-1]).mean() * 255))


# plaster ---------------------------------------------------------------------------------------
p = load("plaster.jpg")
low = wrap_blur(p, 60.0)
flat = p - (low - low.reshape(-1, 3).mean(0)) * 0.6        # keep 40% of the big stains
h, s, v = to_hsv(np.clip(flat, 0, 1))
p2 = from_hsv((h - 0.008) % 1.0, s * 0.58, v * 0.84)
im_p = save(p2, "plaster.jpg")

# timber_light ----------------------------------------------------------------------------------
t = load("timber_light.jpg")
h, s, v = to_hsv(t)
t2 = from_hsv((h + 0.006) % 1.0, s * 0.70, v * 0.66)
im_t = save(t2, "timber_light.jpg")

for label, a, b in (("plaster", p, p2), ("timber_light", t, t2)):
    print(label, "mean", mean(a), "->", mean(b), "seam(lr,tb)", [round(x, 2) for x in seam(a)], "->",
          [round(x, 2) for x in seam(b)])

# preview: old | new for each, 2x2 tiled, shrunk
def tile(im):
    w, h = im.size
    big = Image.new("RGB", (w * 2, h * 2))
    for x in (0, w):
        for y in (0, h):
            big.paste(im, (x, y))
    return big.resize((512, 512), Image.Resampling.LANCZOS)

sheet = Image.new("RGB", (512 * 4 + 30, 512), (20, 20, 20))
olds = [Image.open(src / n).convert("RGB") for n in ("plaster.jpg", "timber_light.jpg")]
for i, im in enumerate((olds[0], im_p, olds[1], im_t)):
    sheet.paste(tile(im), (i * 522, 0))
sheet.save(out / "preview.jpg", quality=88)
