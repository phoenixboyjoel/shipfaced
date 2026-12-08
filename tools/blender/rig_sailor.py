"""The rigged sailor: the Tripo sailor (intake/sailor_b.json, whole, in its T-pose) skinned to a skeleton that carries the
bone names of the Quaternius Universal Animation Library (CC0, in the media library), with a chosen set of that library's
clips baked onto it. Run by `pwsh tools/art.ps1 rig`; headless, fresh Blender.

  skeleton   the library's bones without fingers. Each rests where the sailor's joint is (JOINTS, metres, in the intake's
             frame: x across, -y front, z up, feet at 0) and turned as the library's bone rests, so a clip's world
             rotations mean the same on both.
  weights    by rule from a vertex's place (weights()), not by Blender's automatic weights: the head is a rigid ball on
             the Head bone, the torso blends up the spine, an arm is whatever lies outside the shoulder plane at arm
             height, a leg whatever lies under the belly.
  clips      the library's skeleton, shrunk so its hips stand at the sailor's, plays each clip; the sailor's bones copy
             its world rotations and its hips' place, and that is baked to keys (CLIPS). Nothing is retargeted in Unity.
  sockets    HatSocket (on Head, where sf_kit.parts puts it), HandR and HandL (in the mitts, on the hand bones).

Writes <glb>/sailor_b_rig.glb and <review>/sailor_b_rig.png (a pose from each of SHEET). The .blend is not kept: this
script and the two sources make it again.
"""
import json
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from sf_kit import intake, parts, render  # noqa: E402

NAME = "sailor_b_rig"
ARGS = sys.argv[sys.argv.index("--") + 1:]


def arg(key):
    return ARGS[ARGS.index("--" + key) + 1]


GLB_DIR, REVIEW_DIR, MEDIA = arg("glb"), arg("review"), arg("library")
UAL = os.path.join(MEDIA, "source", "_intake", "quaternius")
UAL1 = os.path.join(UAL, "universal_animation_library", "Universal Animation Library[Standard]", "Unreal-Godot", "UAL1_Standard.glb")
UAL2 = os.path.join(UAL, "universal_animation_library_2", "Universal Animation Library 2[Standard]", "Unreal-Godot", "UAL2_Standard.glb")

# The clips the game may play, by the library's names.
CLIPS = ["Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Walk_Carry_Loop", "Swim_Idle_Loop", "Swim_Fwd_Loop",
         "Fixing_Kneeling", "Consume", "Punch_Jab", "Hit_Chest", "Hit_Knockback", "ClimbUp_1m", "Farm_Watering",
         "PickUp_Table", "Interact", "Jump_Start", "Jump_Loop", "Jump_Land", "Death01", "OverhandThrow", "Dance_Loop",
         "Push_Loop", "LayToIdle"]
# The review sheet: (clip, how far through it).
SHEET = [("Idle_Loop", 0.3), ("Walk_Loop", 0.2), ("Walk_Loop", 0.7), ("Jog_Fwd_Loop", 0.3), ("Walk_Carry_Loop", 0.3),
         ("Swim_Fwd_Loop", 0.4), ("Fixing_Kneeling", 0.5), ("Consume", 0.5), ("Punch_Jab", 0.4), ("Hit_Chest", 0.4),
         ("ClimbUp_1m", 0.4), ("Farm_Watering", 0.5), ("PickUp_Table", 0.5), ("OverhandThrow", 0.5), ("Dance_Loop", 0.4),
         ("Death01", 1.0)]

PELVIS_Z = 0.30
SPINE = [("root", None, (0, 0, 0)), ("pelvis", "root", (0, 0.04, PELVIS_Z)), ("spine_01", "pelvis", (0, 0.04, 0.42)),
         ("spine_02", "spine_01", (0, 0.04, 0.56)), ("spine_03", "spine_02", (0, 0.04, 0.70)),
         ("neck_01", "spine_03", (0, 0.04, 0.90)), ("Head", "neck_01", (0, 0.04, 0.96))]
# One side's limbs (x is out from the middle); the first of each chain hangs from the bone named, the rest from the one above.
LIMBS = [("clavicle", "spine_03", (0.12, 0.04, 0.835)), ("upperarm", "clavicle", (0.32, 0.04, 0.835)),
         ("lowerarm", "upperarm", (0.48, 0.04, 0.835)), ("hand", "lowerarm", (0.66, 0.04, 0.835)),
         ("thigh", "pelvis", (0.2, 0.04, 0.26)), ("calf", "thigh", (0.2, 0.04, 0.16)), ("foot", "calf", (0.2, 0.04, 0.07)),
         ("ball", "foot", (0.2, -0.08, 0.02))]
CAP_ABOVE_NECK = 0.05               # the first-person body keeps this much above the neck, then a flat cap
MITT = (0.775, 0.04, 0.83)          # the middle of a mitt (intake/sailor_b.json, marker HandR)


def sm(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def neck_height(me):
    """Where the head meets the body: the height between 0.84 and 1.06 m at which the model, arms aside, is narrowest."""
    best, at = None, 0.93
    for i in range(23):
        z = 0.84 + 0.01 * i
        r = max((((v.co.x ** 2 + v.co.y ** 2) ** 0.5) for v in me.vertices if abs(v.co.z - z) < 0.012 and abs(v.co.x) < 0.27),
                default=None)
        if r is not None and (best is None or r < best):
            best, at = r, z
    print("SF_ART rig neck at z=%.2f (radius %.3f)" % (at, best if best is not None else -1))
    return at


def weights(co, left, neck):
    """bone -> weight for a vertex at co. left: +1 if the library's _l side is +x. neck: neck_height()."""
    x, z = co.x, co.z
    ax = abs(x)
    side = "l" if x * left > 0 else "r"
    w = {}

    def add(name, v):
        if v > 1e-4:
            w[name] = w.get(name, 0.0) + v

    a = sm(0.27, 0.37, ax) if 0.69 < z < 0.99 else 0.0      # arm: outside the shoulder plane, at arm height
    leg = 1.0 - sm(0.20, 0.27, z)                            # leg: under the belly
    torso = (1 - a) * (1 - leg)
    t1, t2, t3, t4 = sm(0.34, 0.46, z), sm(0.48, 0.60, z), sm(0.62, 0.74, z), sm(neck - 0.03, neck + 0.03, z)
    add("pelvis", torso * (1 - t1))
    add("spine_01", torso * t1 * (1 - t2))
    add("spine_02", torso * t2 * (1 - t3))
    add("spine_03", torso * t3 * (1 - t4))
    add("Head", torso * t4)
    k1, k2 = sm(0.13, 0.19, z), sm(0.06, 0.10, z)
    lw = (1 - a) * leg
    add("foot_" + side, lw * (1 - k2))
    add("calf_" + side, lw * k2 * (1 - k1))
    add("thigh_" + side, lw * k1)
    e, h = sm(0.44, 0.52, ax), sm(0.63, 0.69, ax)
    add("upperarm_" + side, a * (1 - e))
    add("lowerarm_" + side, a * e * (1 - h))
    add("hand_" + side, a * h)
    return w


def headless(body, rig, left, neck):
    """BodyFP: the body as its own player sees it in first person: the head's faces gone, the neck closed with a flat cap
    in the colour of the top of the head, and nothing left weighted to the Head bone."""
    fp = body.copy()
    fp.data = body.data.copy()
    fp.name = "BodyFP"
    bpy.context.scene.collection.objects.link(fp)
    fp.parent = body.parent
    for m in fp.modifiers:
        if m.type == "ARMATURE":
            m.object = rig
    bm = bmesh.new()
    bm.from_mesh(fp.data)
    uv = bm.loops.layers.uv.active
    crown = max(bm.verts, key=lambda v: v.co.z)
    skin = crown.link_loops[0][uv].uv.copy()          # the texel on top of the head: the crew's own colour
    gone = [v for v in bm.verts if v.co.z > neck + CAP_ABOVE_NECK and (abs(v.co.x) < 0.27 or v.co.z > 0.99)]
    bmesh.ops.delete(bm, geom=gone, context="VERTS")
    rim = [e for e in bm.edges if e.is_boundary]
    before = set(bm.faces)
    bmesh.ops.holes_fill(bm, edges=rim, sides=0)
    caps = [f for f in bm.faces if f not in before]
    bmesh.ops.triangulate(bm, faces=caps)
    for f in bm.faces:
        if f not in before:
            for l in f.loops:
                l[uv].uv = skin
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(fp.data)
    bm.free()
    head, chest = fp.vertex_groups["Head"], fp.vertex_groups["spine_03"]
    for v in fp.data.vertices:
        for g in v.groups:
            if g.group == head.index and g.weight > 0:
                chest.add([v.index], g.weight, "ADD")
                head.remove([v.index])
                break
    print("SF_ART rig BodyFP: %d head vertices removed, %d cap faces" % (len(gone), len(caps)))
    return fp


def bring(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def play(src, act):
    src.animation_data.action = act
    if hasattr(src.animation_data, "action_slot") and getattr(act, "slots", None):
        src.animation_data.action_slot = act.slots[0]
    return [int(round(f)) for f in act.frame_range]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scn = bpy.context.scene

    spec = json.load(open(os.path.join(HERE, "intake", "sailor_b.json")))
    spec["name"] = NAME
    spec["budget"] = spec["parts"]["body_budget"]
    spec["source"] = spec["source"].replace("Q:/PFS-Media", MEDIA.replace("\\", "/"))
    root = intake.take_in(spec)
    body = root.children[0]
    body.name = "Body"
    hat_at = parts._hat_socket(body.data, spec["parts"]["hat_room"])

    new = bring(UAL1)
    src = next(o for o in new if o.type == "ARMATURE")
    for o in new:
        if o is not src:
            bpy.data.objects.remove(o, do_unlink=True)
    for o in bring(UAL2):
        bpy.data.objects.remove(o, do_unlink=True)
    src.animation_data_clear()
    library = {a.name: a for a in bpy.data.actions}
    missing = [c for c in CLIPS if c not in library]
    if missing:
        raise SystemExit("SF_ART_PROBLEM %s: the animation library has no clip named %s" % (NAME, ", ".join(missing)))
    bpy.context.view_layer.update()

    def at_rest(name):
        return src.matrix_world @ src.data.bones[name].matrix_local

    left = 1.0 if at_rest("upperarm_l").translation.x > 0 else -1.0
    bones = list(SPINE)
    arm_turn = {}
    for side, sx in (("l", left), ("r", -left)):
        # The library rests with its arms out as the sailor's are; if it ever did not, this turn makes up the difference.
        d = (at_rest("lowerarm_" + side).translation - at_rest("upperarm_" + side).translation).normalized()
        arm_turn[side] = d.rotation_difference(Vector((sx, 0, 0))).to_matrix()
        for name, parent, at in LIMBS:
            up = parent if parent in ("spine_03", "pelvis") else "%s_%s" % (parent, side)
            bones.append(("%s_%s" % (name, side), up, (at[0] * sx, at[1], at[2])))

    arm = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", arm)
    scn.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, at in bones:
        rot = at_rest(name).to_3x3().normalized()
        if name[:-2] in ("upperarm", "lowerarm", "hand"):
            rot = arm_turn[name[-1]] @ rot
        eb = arm.edit_bones.new(name)
        eb.head, eb.tail = (0, 0, 0), (0, 0.06, 0)
        eb.matrix = Matrix.Translation(Vector(at)) @ rot.to_4x4()
        if parent:
            eb.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    rig.parent = root

    neck = neck_height(body.data)
    groups = {b[0]: body.vertex_groups.new(name=b[0]) for b in bones}
    for v in body.data.vertices:
        for name, val in weights(v.co, left, neck).items():
            groups[name].add([v.index], val, "REPLACE")
    body.modifiers.new("Armature", "ARMATURE").object = rig
    headless(body, rig, left, neck)

    def socket(name, bone, at):
        e = bpy.data.objects.new(name, None)
        e.empty_display_size = 0.05
        scn.collection.objects.link(e)
        e.parent, e.parent_type, e.parent_bone = rig, "BONE", bone
        bpy.context.view_layer.update()
        e.matrix_world = Matrix.Translation(Vector(at))
        return e

    socket("HatSocket", "Head", hat_at)
    socket("HandL", "hand_l", (MITT[0] * left, MITT[1], MITT[2]))
    socket("HandR", "hand_r", (-MITT[0] * left, MITT[1], MITT[2]))

    k = PELVIS_Z / at_rest("pelvis").translation.z
    src.scale = (k, k, k)
    for pb in rig.pose.bones:
        if pb.name == "root":
            continue
        c = pb.constraints.new("COPY_ROTATION")
        c.target, c.subtarget = src, pb.name
        c.target_space = c.owner_space = "WORLD"
    c = rig.pose.bones["pelvis"].constraints.new("COPY_LOCATION")
    c.target, c.subtarget = src, "pelvis"
    c.target_space = c.owner_space = "WORLD"
    src.animation_data_create()

    # The sheet, while the source still drives the sailor.
    tiles = []
    for i, (clip, frac) in enumerate(SHEET):
        f0, f1 = play(src, library[clip])
        scn.frame_set(int(round(f0 + frac * (f1 - f0))))
        tiles += render.stills(root, REVIEW_DIR, "%s_%02d" % (NAME, i), size=384, views=(("tq", 35.0, 15.0),),
                               frame=((0, 0, 0.8), 1.15))
    render.sheet(tiles, os.path.join(REVIEW_DIR, NAME + ".png"), 4)

    # Bake each clip to keys on the sailor's own bones.
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    baked = []
    for clip in CLIPS:
        f0, f1 = play(src, library[clip])
        rig.animation_data_clear()
        bpy.ops.object.mode_set(mode="POSE")
        bpy.ops.pose.select_all(action="SELECT")
        bpy.ops.nla.bake(frame_start=f0, frame_end=f1, step=1, only_selected=True, visual_keying=True,
                         clear_constraints=False, use_current_action=False, bake_types={"POSE"})
        bpy.ops.object.mode_set(mode="OBJECT")
        act = rig.animation_data.action
        act.name = "sf_" + clip
        baked.append((clip, act, f0))
        print("SF_ART rig baked %s frames %d-%d" % (clip, f0, f1))
    for pb in rig.pose.bones:
        for con in list(pb.constraints):
            pb.constraints.remove(con)
    bpy.data.objects.remove(src, do_unlink=True)
    rig.animation_data_clear()
    rig.animation_data_create()
    for clip, act, f0 in baked:
        track = rig.animation_data.nla_tracks.new()
        track.name = clip
        track.strips.new(clip, f0, act)
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.pose.transforms_clear()
    bpy.ops.object.mode_set(mode="OBJECT")

    os.makedirs(GLB_DIR, exist_ok=True)
    path = os.path.join(GLB_DIR, NAME + ".glb")
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = root
    result = bpy.ops.export_scene.gltf(
        filepath=path, export_format="GLB", use_selection=True, export_extras=True, export_cameras=False,
        export_lights=False, export_yup=True, export_apply=False, export_texcoords=True, export_normals=True,
        export_tangents=False, export_materials="EXPORT", export_image_format="AUTO", export_morph=False,
        export_skins=True, export_def_bones=False, export_animations=True, export_animation_mode="NLA_TRACKS",
        export_force_sampling=True, export_draco_mesh_compression_enable=False)
    if "FINISHED" not in result or not os.path.isfile(path):
        raise SystemExit("SF_ART_PROBLEM %s: export failed (%s)" % (NAME, result))
    tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
    print("SF_ART rig %s: %d triangles, %d bones, %d clips, %d bytes" % (NAME, tris, len(bones), len(baked), os.path.getsize(path)))
    print("SF_ART_RESULT blender=%s rig ok=1 failed=0" % bpy.app.version_string)


main()
