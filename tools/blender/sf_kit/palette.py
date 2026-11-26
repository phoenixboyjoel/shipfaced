"""The one palette. An 8 x 8 grid of flat swatches, written as a 64 x 64 PNG (8 px a swatch). A face is coloured by
putting all its UVs on the centre of a swatch. Order is append-only: a swatch never moves, because exported models
hold its UV. Colours are sRGB hex. The first block matches the grey-box colours players have already learned
(Editor/BuildTools.cs CreateMaterials)."""

import struct
import zlib

GRID = 8
CELL_PX = 8

SWATCHES = [
    # wood and hull
    ("deck", "9e7345"), ("hull", "543621"), ("rail", "734d2e"), ("crate", "d9b366"),
    ("crate_dark", "b08a45"), ("plank", "f5e6b8"), ("rope", "c9a66b"), ("wood_dark", "3d2816"),
    # metal and tools
    ("iron", "6b727a"), ("iron_dark", "3a3f45"), ("tape", "c7ccd9"), ("paste", "f5f2e0"),
    ("bung", "8c1a1a"), ("bucket", "2e8047"), ("bucket_dark", "1f5c33"), ("marker", "f2d91a"),
    # the Scuttler
    ("scuttler", "9940b3"), ("scuttler_dark", "6e2a85"), ("scuttler_belly", "c58ad6"), ("eye_white", "f7f4ea"),
    ("black", "17161a"), ("mouth", "b23a48"), ("tooth", "fff6dc"), ("alarm", "ff1a14"),
    # sea, sky, land
    ("water", "1a59ff"), ("foam", "f2fbff"), ("cloud", "ffffff"), ("cloud_shade", "d5e4f2"),
    ("sand", "ead9a0"), ("leaf", "5fae4b"), ("rock", "8a8f8c"), ("stripe", "d91a1a"),
    ("cloud_mid", "e6eff8"), ("crate_light", "e8c97f"),
    # crew colours, one per player (Sim/Looks.cs colour 0 to 7). Models paint the player's parts crew_0 and the game
    # swaps that UV for crew_<colour>; nothing else may use a crew_* swatch. Picked to differ in lightness as well
    # as hue, so they stay apart for red-green colour-blind players as far as eight colours can.
    ("crew_0", "d7261e"), ("crew_1", "2463eb"), ("crew_2", "ffe033"), ("crew_3", "6ad14a"),
    ("crew_4", "ff8c1a"), ("crew_5", "ff4f9e"), ("crew_6", "7fe8f5"), ("crew_7", "1c2c78"),
    # the sailor and the hats
    ("skin", "f0c49a"), ("skin_dark", "c98f62"), ("canvas", "f1ead6"), ("felt", "2f2a35"),
    ("tin", "b8c2cc"),
]
if len(SWATCHES) > GRID * GRID:
    raise RuntimeError("palette is full")
INDEX = {name: i for i, (name, _) in enumerate(SWATCHES)}
if len(INDEX) != len(SWATCHES):
    raise RuntimeError("duplicate swatch name")


def rgb8(name):
    h = SWATCHES[INDEX[name]][1]
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def linear(name):
    """Scene-linear RGB for a Blender material."""
    def lin(c):
        c = c / 255.0
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return tuple(lin(c) for c in rgb8(name))


def uv(name):
    """Centre of the swatch, in UV space (v up, row 0 at the top of the image)."""
    i = INDEX[name]
    col, row = i % GRID, i // GRID
    return ((col + 0.5) / GRID, 1.0 - (row + 0.5) / GRID)


def swatch_at(u, v):
    """Name of the swatch a UV lands on, or None if it is outside the used cells."""
    if not (0.0 <= u <= 1.0 and 0.0 <= v <= 1.0):
        return None
    col = min(GRID - 1, int(u * GRID))
    row = min(GRID - 1, int((1.0 - v) * GRID))
    i = row * GRID + col
    return SWATCHES[i][0] if i < len(SWATCHES) else None


def write_png(path):
    """64 x 64 RGBA, unused cells magenta so a stray UV shows."""
    size = GRID * CELL_PX
    rows = []
    for y in range(size):
        row = bytearray([0])
        for x in range(size):
            i = (y // CELL_PX) * GRID + (x // CELL_PX)
            r, g, b = rgb8(SWATCHES[i][0]) if i < len(SWATCHES) else (255, 0, 255)
            row += bytes((r, g, b, 255))
        rows.append(bytes(row))
    raw = b"".join(rows)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)
    return path
