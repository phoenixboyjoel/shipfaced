"""Puts the harbor town together from the KayKit Medieval Hexagon Pack 1.0 (CC0, Kay Lousberg, www.kaylousberg.com).

    python3 tools/harbor_town.py <pack>/addons/kaykit_medieval_hexagon_pack/Assets/gltf game/Assets/Shipfaced/Resources/Models

Writes harbor_town.glb (the houses on their quay, one shared picture) and sea_rock.glb. Metres; the town's water line is
y = 0, its quay's edge z = 0, its fronts toward -z in the game. Only the standard library; the same bytes every run.
"""
import glob
import json
import math
import os
import struct
import sys

FLOAT, USHORT, UINT = 5126, 5123, 5125
SIZE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}

# name, x, height above the water, z, turn in degrees, scale. The quay's top is QUAY m up; the second row stands higher.
QUAY, UP = 1.5, 4.0
TOWN = [
    ("building_home_B_green", -40, QUAY, 7, 8, 7), ("building_home_A_red", -31, QUAY, 7, 0, 7.5), ("building_market_yellow", -20.5, QUAY, 8, 0, 6.5),
    ("building_tavern_yellow", -10.5, QUAY, 8, 4, 7.5), ("building_blacksmith_blue", 11, QUAY, 8, -4, 7), ("building_home_B_red", 20, QUAY, 7.5, 0, 7.5),
    ("building_home_A_yellow", 28, QUAY, 7, -6, 7), ("building_market_green", 37.5, QUAY, 8, -3, 6),
    ("building_home_A_blue", -45, UP, 20, 10, 8), ("building_windmill_red", -35, UP, 21, 12, 9), ("building_home_B_yellow", -24, UP, 19, 0, 8),
    ("building_home_A_green", -14.5, UP, 19, 6, 8), ("building_church_blue", -2.5, UP, 21, 0, 10), ("building_home_B_blue", 9, UP, 19, 0, 8),
    ("building_home_A_red", 18.5, UP, 19, -5, 8), ("building_tower_A_yellow", 29, UP, 21, 0, 8), ("building_home_B_green", 40, UP, 19, -8, 8),
    ("hills_A_trees", -52, 0, 40, 20, 24), ("hills_B_trees", -20, 0, 44, 0, 22), ("hills_C_trees", 14, 0, 45, 90, 24), ("hills_A_trees", 48, 0, 41, 200, 25),
    ("mountain_A_grass_trees", -4, 0, 64, 0, 21), ("mountain_B_grass_trees", 38, 0, 66, 40, 20), ("mountain_C_grass_trees", -44, 0, 66, 70, 20),
    ("tree_single_A", -26, QUAY, 5, 0, 4), ("tree_single_B", 5.6, QUAY, 6.5, 0, 4.5), ("tree_single_A", 33, QUAY, 5, 50, 4),
    ("barrel", -6, QUAY, 2, 0, 5), ("barrel", -5, QUAY, 2.6, 40, 5), ("crate_A_big", 4.6, QUAY, 2.1, 12, 5), ("crate_long_A", 6.4, QUAY, 2.4, 70, 5),
    ("sack", -7.2, QUAY, 1.8, 30, 6), ("crate_B_big", -15, QUAY, 2.2, 25, 5), ("barrel", 15.4, QUAY, 2, 0, 5), ("crate_A_big", 25, QUAY, 2.4, 50, 5),
    ("flag_red", -2.6, QUAY, 0.8, 0, 8), ("flag_blue", 2.6, QUAY, 0.8, 0, 8), ("flag_yellow", -25, QUAY, 1, 0, 8), ("flag_green", 23, QUAY, 1, 0, 8),
    ("rock_single_E", -28, -0.4, -4, 0, 12), ("rock_single_C", -34, -0.3, -9, 60, 11), ("rock_single_D", 27, -0.4, -5, 20, 13), ("rock_single_E", 35, -0.4, -10, 110, 12),
]
ROCK = [("rock_single_C", 0, -1.6, 0, 0, 17), ("rock_single_D", 1.3, -1.2, -1.9, 50, 13), ("rock_single_E", -0.6, -1.0, 2.2, 110, 11)]


class Glb:
    def __init__(self, source):
        self.source, self.bin, self.views, self.accessors = source, bytearray(), [], []
        self.meshes, self.nodes, self.known, self.picture = [], [], {}, None

    def put(self, data, target=None):
        while len(self.bin) % 4:
            self.bin.append(0)
        view = {"buffer": 0, "byteOffset": len(self.bin), "byteLength": len(data)}
        if target:
            view["target"] = target
        self.bin += data
        self.views.append(view)
        return len(self.views) - 1

    def mesh(self, name):
        """Every mesh node of one pack file as (mesh index, its own translation)."""
        if name in self.known:
            return self.known[name]
        path = sorted(glob.glob(os.path.join(self.source, "**", name + ".gltf"), recursive=True))[0]
        with open(path, encoding="utf-8") as f:
            g = json.load(f)
        folder = os.path.dirname(path)
        with open(os.path.join(folder, g["buffers"][0]["uri"]), "rb") as f:
            raw = f.read()
        if self.picture is None:
            with open(os.path.join(folder, g["images"][0]["uri"]), "rb") as f:
                self.picture = f.read()

        def copy(i, target):
            a, view = g["accessors"][i], g["bufferViews"][g["accessors"][i]["bufferView"]]
            width = SIZE[a["type"]] * {FLOAT: 4, UINT: 4, USHORT: 2}[a["componentType"]]
            assert view.get("byteStride", width) == width, name
            start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
            out = {k: a[k] for k in ("componentType", "count", "type", "min", "max") if k in a}
            out["bufferView"] = self.put(raw[start:start + width * a["count"]], target)
            self.accessors.append(out)
            return len(self.accessors) - 1

        found = []
        for node in g["nodes"]:
            if "mesh" not in node:
                continue
            assert not node.get("rotation") and not node.get("scale"), name
            parts = []
            for p in g["meshes"][node["mesh"]]["primitives"]:
                parts.append({"attributes": {k: copy(v, 34962) for k, v in p["attributes"].items()}, "indices": copy(p["indices"], 34963), "material": 0})
            self.meshes.append({"name": node["name"], "primitives": parts})
            found.append((len(self.meshes) - 1, node.get("translation") or [0, 0, 0]))
        self.known[name] = found
        return found

    def place(self, name, x, y, z, turn, scale):
        a = math.radians(turn) + math.pi   # the pack's fronts look along +z; the town's look at the sea
        c, s = math.cos(a), math.sin(a)
        for mesh, t in self.mesh(name):
            # glTF's x is the game's -x
            at = [-x + scale * (c * t[0] + s * t[2]), y + scale * t[1], z + scale * (-s * t[0] + c * t[2])]
            self.nodes.append({"name": name, "mesh": mesh, "translation": [round(v, 5) for v in at],
                               "rotation": [0, round(math.sin(a / 2), 6), 0, round(math.cos(a / 2), 6)], "scale": [scale] * 3})

    def write(self, path, root):
        image = self.put(self.picture)
        self.nodes.append({"name": root, "children": list(range(len(self.nodes)))})
        doc = {
            "asset": {"version": "2.0", "generator": "tools/harbor_town.py", "copyright": "KayKit Medieval Hexagon Pack 1.0, Kay Lousberg, CC0"},
            "scene": 0, "scenes": [{"nodes": [len(self.nodes) - 1]}], "nodes": self.nodes, "meshes": self.meshes,
            "materials": [{"name": "kaykit", "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicFactor": 0, "roughnessFactor": 0.9}}],
            "textures": [{"source": 0, "sampler": 0}], "samplers": [{"magFilter": 9729, "minFilter": 9987}],
            "images": [{"name": "hexagons_medieval", "mimeType": "image/png", "bufferView": image}],
            "accessors": self.accessors, "bufferViews": self.views, "buffers": [{"byteLength": len(self.bin)}],
        }
        text = json.dumps(doc, separators=(",", ":")).encode()
        text += b" " * (-len(text) % 4)
        data = bytes(self.bin) + b"\0" * (-len(self.bin) % 4)
        with open(path, "wb") as f:
            f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(text) + len(data)))
            f.write(struct.pack("<II", len(text), 0x4E4F534A) + text)
            f.write(struct.pack("<II", len(data), 0x004E4942) + data)
        faces = sum(self.accessors[p["indices"]]["count"] // 3 for n in self.nodes if "mesh" in n for p in self.meshes[n["mesh"]]["primitives"])
        print(f"{path}: {faces} triangles, {os.path.getsize(path) // 1024} KB")


if __name__ == "__main__":
    pack, out = sys.argv[1], sys.argv[2]
    for file, things in (("harbor_town", TOWN), ("sea_rock", ROCK)):
        g = Glb(pack)
        for thing in things:
            g.place(*thing)
        g.write(os.path.join(out, file + ".glb"), file)
