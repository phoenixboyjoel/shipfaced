"""Files Shipfaced's models in the studio media library: one *.asset.json sidecar beside each .blend under
Q:\\PFS-Media\\source, written from tools/blender/models.json and the built files, and checked against the library's
schema (Q:\\PFS-Media\\index\\schemas\\asset.schema.json). Plain Python, run by `pwsh tools/art.ps1 register` after a
build. It does not touch the library's index: run `pfs asset index` for that.

Re-running keeps each sidecar's uuid, created date and version; the version's patch number goes up when the .glb
changed. The licence facts are the owner's (see LICENSE below); do not change them here without asking him.

A model taken in from elsewhere (models.json "origin": "external", tools/blender/intake/README.md) is filed from its
spec's made_with and from licence facts Joel has given, kept per service in tools/blender/intake_licences.json. This
script never writes, guesses or defaults those facts: until they are all there (and the model's records are complete)
it refuses to file the model and prints exactly what is missing.

The owner's review is the human pass. The library holds an AI-generated asset at status "review" until a human pass
is recorded, and Joel decided on 2026-11-24 that he reviews each model himself. `--approve <name>` records that he
approved the model as it is now (the .glb's hash, the date, his note) in tools/blender/reviews.json; a model whose
recorded hash matches its current .glb is filed as "released", and any later change to the .glb puts it back to
"review" until he approves it again. A crew-coloured model (its intake spec has a "crew" section, like sailor_b) is
drawn in the game from its eight crew textures (<name>_crew_0.jpg to _7.jpg beside the .glb), not the .glb's own
image, so its record also carries each texture's hash ("crew"), and a change to any of them puts it back to "review"
the same way. A record without a "crew" field still holds for a model without crew. An approval is a statement by Joel: an agent runs --approve only for a model
Joel has named as approved, in his own words, and never on its own judgment.

A scripted model with "look": "textured" (its .glb embeds images) wears the shared painted textures, which were
generated with Higgsfield (tools/blender/textures/README.md). The in-house licence facts below do not cover them, and
the library's licence block has no honest way to say "not known" (origin "unknown" still needs a source URL and an
evidence file, and the yes/no facts have no third value). So until intake_licences.json has a "higgsfield" entry that
passes the same gate as a taken-in model's service, such a model is held at status review: no sidecar is written for
it, --approve for it is refused, and the run prints what is missing.

The run carries on past a model it cannot file (a missing .glb or .blend, a refused model) and fails at the end. It
refuses to file a model whose library id already has a sidecar in another folder of the media library's source tree:
the owner retires the old one first.
"""

import argparse
import datetime
import json
import os
import struct
import sys
import uuid

try:
    import blake3
    import jsonschema
except ImportError as missing:
    raise SystemExit("register_art.py needs the blake3 and jsonschema modules in this Python (%s): "
                     "python -m pip install blake3 jsonschema" % missing)

# Joel chose the licence id on 2026-11-24 ("PFS proprietary"). The models are made by generator scripts an AI agent
# wrote, with no human modelling pass, so they are filed as AI-generated and held at status "review": the library's
# rule is that such an asset is not "released" until a human-authorship pass is recorded (LICENSING.md section 6).
LICENSE = {
    "spdx": "LicenseRef-PFS-Proprietary",
    "origin": "self",
    "source_url": None,
    "acquired": "2026-11-24",
    "order_ref": None,
    "seat_bound": False,
    "commercial_use": True,
    "modification_allowed": True,
    "redistributable": False,
    "attribution_required": False,
    "attribution_text": None,
    "engine_restrictions": [],
    "nft_or_ai_training_restricted": True,
    "ai_involvement": "generated",
    "evidence": [],
    "reviewed_by": "pfs",
    "reviewed_on": "2026-11-24",
}

# What a person searching the library should read about each model.
ABOUT = {
    "crate": dict(name="Shipfaced Cargo Crate", subkind="prop", pivot="center", script="props.py",
                  summary="Chunky 0.6 m cargo crate for Shipfaced: slatted two-tone sides, darker frame, diagonal braces with iron nails.",
                  tags=["model", "prop", "stylized-low-poly", "lowpoly", "crate", "wood", "container", "shipfaced"]),
    "bucket": dict(name="Shipfaced Bailing Bucket", subkind="prop", pivot="center", script="props.py",
                   summary="Open green pail for Shipfaced, 0.30 m across and 0.25 m tall: tapered, dark inside, iron band, two rope lugs.",
                   tags=["model", "prop", "stylized-low-poly", "lowpoly", "bucket", "tool", "shipfaced"]),
    "scuttler": dict(name="Shipfaced Scuttler", subkind="creature", pivot="center", script="scuttler.py",
                     summary="Shipfaced's mascot saboteur (variant a, the bean): purple pear body, googly eyes, underbite, rigid parts moved by code.",
                     tags=["model", "creature", "stylized-low-poly", "lowpoly", "mascot", "rigid-parts", "shipfaced"]),
    "cloud_1": dict(name="Shipfaced Cloud 1", subkind="prop", pivot="base-center", script="sky.py",
                    summary="Faceted low-poly cloud for Shipfaced's sky, flat underneath, shading painted on by face direction; drawn unlit.",
                    tags=["model", "prop", "stylized-low-poly", "lowpoly", "cloud", "sky", "shipfaced"]),
    "sailor": dict(name="Shipfaced Sailor", subkind="character", pivot="center", script="sailor.py",
                   summary="Shipfaced's player sailor: a smooth bean in the crew colour with googly eyes, a drop jaw, floppy two-part arms, rigid parts moved by code.",
                   tags=["model", "character", "stylized-low-poly", "lowpoly", "player", "rigid-parts", "shipfaced"]),
    "sailor_b": dict(name="Shipfaced Sailor B", subkind="character", pivot="center", script="intake",
                     summary="Shipfaced's player sailor, 1.7 m tall, in eight crew colours: ball head with big eyes, striped jersey, belt, mitts and boots; made with Tripo, cut into rigid parts moved by code.",
                     tags=["model", "character", "stylized-hand-painted", "player", "rigid-parts", "sailor", "shipfaced"]),
    "nibbler": dict(name="Shipfaced Nibbler", subkind="creature", pivot="center", script="intake",
                    summary="Shipfaced's purple deck creature, 0.5 m tall: scowling eyes, buck teeth, spiky crest, barnacles, flat tail; made with Tripo, cut into rigid parts moved by code.",
                    tags=["model", "creature", "stylized-hand-painted", "rigid-parts", "nibbler", "shipfaced"]),
    "hat_bandana": dict(name="Shipfaced Hat: Bandana", subkind="prop", pivot="base-center", script="hats.py",
                        summary="Starter hat for Shipfaced's sailor: a spotted pirate bandana in the crew colour, knotted at the back.",
                        tags=["model", "prop", "stylized-low-poly", "lowpoly", "hat", "cosmetic", "shipfaced"]),
    "hat_tricorn": dict(name="Shipfaced Hat: Tricorn", subkind="prop", pivot="base-center", script="hats.py",
                        summary="Starter hat for Shipfaced's sailor: a dark felt three-cornered hat with a crew-colour band and cockade.",
                        tags=["model", "prop", "stylized-low-poly", "lowpoly", "hat", "cosmetic", "shipfaced"]),
    "hat_cap": dict(name="Shipfaced Hat: Knitted Cap", subkind="prop", pivot="base-center", script="hats.py",
                    summary="Starter hat for Shipfaced's sailor: a knitted watch cap in the crew colour with a pale cuff, stripe and bobble.",
                    tags=["model", "prop", "stylized-low-poly", "lowpoly", "hat", "cosmetic", "shipfaced"]),
    "hat_pot": dict(name="Shipfaced Hat: Cook's Pot", subkind="prop", pivot="base-center", script="hats.py",
                    summary="Starter hat for Shipfaced's sailor: an iron cooking pot worn upside down, with a crew-colour enamel band and ear handles.",
                    tags=["model", "prop", "stylized-low-poly", "lowpoly", "hat", "cosmetic", "shipfaced"]),
    "hat_bucket": dict(name="Shipfaced Hat: Bucket", subkind="prop", pivot="base-center", script="hats.py",
                       summary="Starter hat for Shipfaced's sailor: a tin bucket worn upside down, with a crew-colour band and its wire handle up.",
                       tags=["model", "prop", "stylized-low-poly", "lowpoly", "hat", "cosmetic", "shipfaced"]),
    "tavern_shell": dict(name="Shipfaced Tavern: Room Shell", subkind="architecture", pivot="base-center", script="tavern.py",
                         summary="Shipfaced's tavern room, 14 x 10 x 3.6 m inside: dark plank floor, timber-framed plaster walls over a boarded dado, a door and two windows on one long wall, four beams on knee braces.",
                         tags=["model", "architecture", "stylized-low-poly", "lowpoly", "tavern", "interior", "room", "shipfaced"]),
    "tavern_counter": dict(name="Shipfaced Tavern: Bar Counter", subkind="prop", pivot="base-center", script="tavern.py",
                           summary="Shipfaced's tavern bar: a 4.6 m counter of upright planks between dark posts under a thick dark top, with iron bands, and behind it against the wall a boarded shelf unit of three empty shelves.",
                           tags=["model", "prop", "stylized-low-poly", "lowpoly", "tavern", "furniture", "bar", "shipfaced"]),
    "tavern_lantern": dict(name="Shipfaced Tavern: Hanging Lantern", subkind="prop", pivot="center", script="tavern.py",
                           summary="Hanging lantern for Shipfaced's tavern: yellow glowing glass in a dark iron frame and peaked cap, on a rod from a beam.",
                           tags=["model", "prop", "stylized-low-poly", "lowpoly", "tavern", "lantern", "light", "shipfaced"]),
    "tavern_board": dict(name="Shipfaced Tavern: Notice Board", subkind="prop", pivot="center", script="tavern.py",
                         summary="Shipfaced's tavern notice board, 1.6 x 1.1 m: dark frame, one cream contract poster with a little boat, and two pinned empty spaces.",
                         tags=["model", "prop", "stylized-low-poly", "lowpoly", "tavern", "notice-board", "poster", "shipfaced"]),
    "tavern_codeboard": dict(name="Shipfaced Tavern: Floor Board", subkind="prop", pivot="base-center", script="tavern.py",
                             summary="A pub's folding chalkboard for Shipfaced's tavern floor, 1.13 x 1.5 m: a dark frame round a slate the game chalks the boat's code on, and a back leaf of legs and rails.",
                             tags=["model", "prop", "stylized-low-poly", "lowpoly", "tavern", "chalkboard", "sign", "shipfaced"]),
    "tavern_knife": dict(name="Shipfaced Tavern: Sign-on Knife", subkind="prop", pivot="custom", script="tavern.py",
                         summary="Small knife players stick into Shipfaced's contract poster: tin blade, dark guard, a crew-colour handle; origin at the tip.",
                         tags=["model", "prop", "stylized-low-poly", "lowpoly", "tavern", "knife", "cosmetic", "shipfaced"]),
    "tavern_chest": dict(name="Shipfaced Tavern: Looks Chest", subkind="prop", pivot="base-center", script="intake",
                         summary="Shipfaced's looks chest, 0.9 x 0.65 x 0.7 m: a worn green plank chest with a rounded lid, dark riveted iron straps, brass corners and lock, made with Tripo from a concept picture.",
                         tags=["model", "prop", "stylized-hand-painted", "tavern", "chest", "container", "shipfaced"]),
    "tavern_barrel_a": dict(name="Shipfaced Tavern: Barrel A", subkind="prop", pivot="base-center", script="intake",
                            summary="Bellied 0.9 m tavern barrel for Shipfaced: light orange staves, four riveted dark iron hoops, a planked lid; made with Tripo from a concept picture.",
                            tags=["model", "prop", "stylized-hand-painted", "tavern", "barrel", "container", "shipfaced"]),
    "tavern_barrel_b": dict(name="Shipfaced Tavern: Barrel B", subkind="prop", pivot="base-center", script="intake",
                            summary="Dark weathered 0.9 m tavern barrel for Shipfaced with riveted iron hoops, a cracked stave, a bung and brass taps; made with Tripo from a concept picture.",
                            tags=["model", "prop", "stylized-hand-painted", "tavern", "barrel", "container", "shipfaced"]),
    "tavern_crate": dict(name="Shipfaced Tavern: Crate", subkind="prop", pivot="base-center", script="intake",
                         summary="0.6 m wooden crate for Shipfaced's tavern: orange planks in a dark frame with diagonal braces, iron corner studs and rope handles; made with Tripo from a concept picture.",
                         tags=["model", "prop", "stylized-hand-painted", "tavern", "crate", "wood", "container", "shipfaced"]),
    "tavern_stool_a": dict(name="Shipfaced Tavern: Stool A", subkind="prop", pivot="base-center", script="intake",
                           summary="Three-legged round tavern stool for Shipfaced, 0.38 m across and 0.48 m tall, iron-banded seat and ring; made with Tripo from a concept picture.",
                           tags=["model", "prop", "stylized-hand-painted", "tavern", "furniture", "stool", "shipfaced"]),
    "tavern_stool_b": dict(name="Shipfaced Tavern: Stool B", subkind="prop", pivot="base-center", script="intake",
                           summary="Four-legged square tavern stool for Shipfaced, 0.38 m across and 0.48 m tall: two-plank seat, stretchers, one iron bracket; made with Tripo from a concept picture.",
                           tags=["model", "prop", "stylized-hand-painted", "tavern", "furniture", "stool", "shipfaced"]),
    "tavern_tankard_a": dict(name="Shipfaced Tavern: Tankard A", subkind="prop", pivot="base-center", script="intake",
                             summary="Wooden stave tankard for Shipfaced's tavern, 0.16 m tall, two riveted iron bands and a wooden handle; made with Tripo from a concept picture.",
                             tags=["model", "prop", "stylized-hand-painted", "tavern", "tankard", "drink", "shipfaced"]),
    "tavern_bottle_a": dict(name="Shipfaced Tavern: Bottle A", subkind="prop", pivot="base-center", script="intake",
                            summary="Green glass tavern bottle for Shipfaced, 0.30 m tall, with a cork and a torn parchment label; made with Tripo from a concept picture.",
                            tags=["model", "prop", "stylized-hand-painted", "tavern", "bottle", "drink", "shipfaced"]),
    "tavern_bottle_c": dict(name="Shipfaced Tavern: Bottle C", subkind="prop", pivot="base-center", script="intake",
                            summary="Faceted blue tavern bottle for Shipfaced, 0.30 m tall, cork, twine at the neck and a diamond label front and back; made with Tripo from a concept picture.",
                            tags=["model", "prop", "stylized-hand-painted", "tavern", "bottle", "drink", "shipfaced"]),
    "tavern_rope": dict(name="Shipfaced Tavern: Rope Coil", subkind="prop", pivot="base-center", script="intake",
                        summary="Coil of thick twisted rope for Shipfaced's tavern, 0.5 m across and 0.18 m tall, with a frayed loose end; made with Tripo from a concept picture.",
                        tags=["model", "prop", "stylized-hand-painted", "tavern", "rope", "nautical", "shipfaced"]),
    "tavern_table_round": dict(name="Shipfaced Tavern: Round Table", subkind="prop", pivot="base-center", script="intake",
                               summary="Round plank tavern table for Shipfaced, 1.3 m across and 0.75 m tall: riveted iron rim, banded pedestal on four feet; made with Tripo from a concept picture.",
                               tags=["model", "prop", "stylized-hand-painted", "tavern", "furniture", "table", "shipfaced"]),
    "tavern_tankard_b": dict(name="Shipfaced Tavern: Tankard B", subkind="prop", pivot="base-center", script="intake",
                             summary="Dented grey iron tankard for Shipfaced's tavern, 0.16 m tall, tapered with two riveted bands and a faceted handle; made with Tripo from a concept picture.",
                             tags=["model", "prop", "stylized-hand-painted", "tavern", "tankard", "drink", "shipfaced"]),
    "tavern_bottle_b": dict(name="Shipfaced Tavern: Bottle B", subkind="prop", pivot="base-center", script="intake",
                            summary="Squat faceted brown flask for Shipfaced's tavern, 0.24 m tall, its cork sealed under dripping red wax; made with Tripo from a concept picture.",
                            tags=["model", "prop", "stylized-hand-painted", "tavern", "bottle", "drink", "shipfaced"]),
}
for n in (2, 3):
    ABOUT["cloud_%d" % n] = dict(ABOUT["cloud_1"], name="Shipfaced Cloud %d" % n)


def b3(path):
    h = blake3.blake3()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return "blake3:" + h.hexdigest()


def unity_guid(meta_path):
    if not os.path.isfile(meta_path):
        return None
    for line in open(meta_path, encoding="utf-8"):
        if line.startswith("guid:"):
            return line.split(":", 1)[1].strip()
    return None


REVIEWS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "reviews.json")
LICENCES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "intake_licences.json")

# A taken-in model's licence block: these come from what Joel has given, per service, in intake_licences.json ...
GIVEN = ("spdx", "source_url", "order_ref", "seat_bound", "commercial_use", "modification_allowed", "redistributable",
         "attribution_required", "attribution_text", "engine_restrictions", "nft_or_ai_training_restricted", "evidence",
         "reviewed_by", "reviewed_on")
# ... with a record of who gave them, when, and his words ...
GIVEN_RECORD = ("given_by", "given_on", "words")
# ... and these come from the model's spec (made_with), copied into models.json by `art.ps1 intake`.
MADE_WITH = ("service", "account", "model", "job", "picture", "prompt", "date")
# The shared painted textures every textured scripted model wears (tools/blender/textures/README.md): the service
# whose licence facts (in intake_licences.json, from Joel) cover them, and when they were made.
TEXTURES_SERVICE = "higgsfield"
TEXTURES_DATE = "2026-11-26"
TEXTURES_MADE = ("its painted textures (tools/blender/textures/*.jpg) were generated with Higgsfield's image model "
                 "gpt_image_2_6 on %s from Joel's Higgsfield account (prompts and job ids in "
                 "tools/blender/textures/README.md)" % TEXTURES_DATE)
# For a textured model, the yes/no facts are the stricter of the in-house block and the textures' service.
ALL_MUST_ALLOW = ("commercial_use", "modification_allowed", "redistributable")
ANY_RESTRICTS = ("seat_bound", "attribution_required", "nft_or_ai_training_restricted")


def load_reviews(path):
    return json.load(open(path, encoding="utf-8")) if os.path.isfile(path) else {}


def glb_path(repo, name):
    return os.path.join(repo, "game", "Assets", "Shipfaced", "Resources", "Models", name + ".glb")


CREW_COLOURS = 8   # Sim/Looks.cs colours 0 to 7; the intake's crew step writes one texture each


def crew_paths(repo, name):
    """The crew textures a crew-coloured model wears beside its .glb (<name>_crew_0.jpg to _7.jpg), in order, when its
    intake spec (tools/blender/intake/<name>.json) has a "crew" section; [] for any other model. The game draws these,
    not the .glb's own image, so they are part of what a review approves."""
    spec = os.path.join(repo, "tools", "blender", "intake", name + ".json")
    if not os.path.isfile(spec) or "crew" not in json.load(open(spec, encoding="utf-8")):
        return []
    models = os.path.dirname(glb_path(repo, name))
    return [os.path.join(models, "%s_crew_%d.jpg" % (name, n)) for n in range(CREW_COLOURS)]


def reviewed_now(repo, name, built=None):
    """What a review of `name` covers, as its files are now: {"glb": hash}, plus for a crew-coloured model
    {"crew": {file name: hash}} for each of its crew textures. A missing file stops the run, naming it."""
    glb = glb_path(repo, name)
    crew = crew_paths(repo, name)
    for needed in [glb] + crew:
        if not os.path.isfile(needed):
            raise SystemExit("missing %s: run `%s` first" % (needed, remedy(built)))
    now = {"glb": b3(glb)}
    if crew:
        now["crew"] = {os.path.basename(p): b3(p) for p in crew}
    return now


def review_state(review, now):
    """"none" (no review recorded), "approved" (the recorded hashes are the files' hashes now) or "changed" (the .glb or
    any crew texture differs from what was reviewed, or a crew-coloured model's record has no crew hashes). A record
    of a model without crew needs no crew field, so every record written before crew textures were covered stays as
    it was."""
    if review is None:
        return "none"
    if review.get("glb") != now["glb"] or review.get("crew") != now.get("crew"):
        return "changed"
    return "approved"


def remedy(built):
    """The command that makes a model's files: the intake for a taken-in model, the build for a scripted one."""
    return "pwsh tools/art.ps1 intake" if (built or {}).get("origin") == "external" else "pwsh tools/art.ps1 build"


def textured_scripted(built, glb):
    """A scripted model ("look": "textured" in its spec) that wears the shared generated textures: its .glb embeds
    images and it was not taken in."""
    return built.get("origin") != "external" and os.path.isfile(glb) and glb_has_images(glb)


def textures_problems(licences, media, licences_path=LICENCES):
    """What a textured scripted model still lacks before it can be filed or approved: Joel's licence facts for the
    service that made the shared textures, passing the same gate as a taken-in model's. Empty when they pass."""
    facts = licences.get(TEXTURES_SERVICE)
    if facts is None:
        return ["no licence facts for service %r in %s; its painted textures (tools/blender/textures/) were generated "
                "there and their licence is not confirmed. Joel gives them: %s, and who gave them (%s)"
                % (TEXTURES_SERVICE, licences_path.replace("\\", "/"), ", ".join(GIVEN), ", ".join(GIVEN_RECORD))]
    return ["licence facts for service %r: %s" % (TEXTURES_SERVICE, p) for p in licence_fact_problems(facts, media)]


def approve(names, repo, by, note, reviews_path, today, manifest=None, licences=None, media=None,
            licences_path=LICENCES):
    """Records the owner's approval of each named model as its .glb is right now, and for a crew-coloured model as each
    of its crew textures is right now (reviewed_now). Refuses (recording nothing) a missing file, and a textured
    scripted model while its textures' licence facts are missing or fail the gate."""
    reviews = load_reviews(reviews_path)
    manifest, licences = manifest or {}, licences or {}
    for name in names:
        if name not in ABOUT:
            raise SystemExit("no model named %r (have: %s)" % (name, ", ".join(sorted(ABOUT))))
        glb = glb_path(repo, name)
        now = reviewed_now(repo, name, manifest.get(name))
        if textured_scripted(manifest.get(name, {}), glb):
            missing = textures_problems(licences, media or "", licences_path)
            if missing:
                raise SystemExit("SF_APPROVE %s REFUSED, nothing recorded: it wears the shared generated textures, and "
                                 "a textured model is approved only once their licence is given; missing:\n  - %s"
                                 % (name, "\n  - ".join(missing)))
        reviews[name] = dict({"by": by, "on": today}, **now)
        reviews[name]["note"] = note
        print("SF_APPROVE %s by %s on %s%s" % (name, by, today,
                                              " (with its %d crew textures)" % len(now["crew"]) if "crew" in now else ""))
    with open(reviews_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(dict(sorted(reviews.items())), f, indent=2)
        f.write("\n")


def sidecar_for(name, built, repo, media, today, reviews, licences=None):
    about = ABOUT[name]
    folder = built["folder"]
    blend_rel = "source/%s/%s" % (folder, built["blend"])
    blend = os.path.join(media, *blend_rel.split("/"))
    glb = glb_path(repo, name)
    for needed in (blend, glb):
        if not os.path.isfile(needed):
            raise SystemExit("missing %s: run `%s` first" % (needed, remedy(built)))
    path =os.path.join(media, "source", *folder.split("/"), "shipfaced_%s.asset.json" % name)
    old = json.load(open(path, encoding="utf-8")) if os.path.isfile(path) else None

    source_hash, glb_hash = b3(blend), b3(glb)
    version, created, updated = "0.1.0", today, today
    ident = str(uuid.uuid4())
    if old is not None:
        ident, created, version, updated = old["uuid"], old["created"], old["version"], old["updated"]
        if old["hashes"]["glb_blake3"] != glb_hash:   # the .glb is what the game gets; a .blend is not byte-stable
            major, minor, patch = (int(x) for x in version.split("."))
            version, updated = "%d.%d.%d" % (major, minor, patch + 1), today

    exported_at = datetime.datetime.fromtimestamp(os.path.getmtime(glb), datetime.timezone.utc).replace(microsecond=0).isoformat()
    guid = unity_guid(glb + ".meta")
    external = built.get("origin") == "external"
    textured = external or glb_has_images(glb)
    if external:
        license_block = external_licence(name, built, licences)
    elif textured:
        license_block = textured_licence(about, built, licences)
    else:
        script = "tools/blender/assets/" + about["script"]
        license_block = dict(LICENSE)
        license_block["origin_detail"] = (
            "Generated in-house for Shipfaced by a deterministic Blender Python script (%s in the shipfaced repo, on the "
            "shared kit tools/blender/sf_kit); no external asset, reference image or generative mesh model was used. "
            "Licence id chosen by the owner, Joel Z, on 2026-11-24." % script)
        license_block["ai_detail"] = (
            "The generator script was written by Claude Code (model claude-fable-5-2) on 2026-11-24 from the owner's brief "
            "(bright chunky low-poly in the family of How to Fish and R.E.P.O.; docs/art/style-sheet.md) and run in "
            "%s. The build is seeded and repeatable; the script is the prompt." % built["blender"])
    review = reviews.get(name)
    now = reviewed_now(repo, name, built)
    state = review_state(review, now)
    passed = state == "approved"
    crew = " and its %d crew textures" % len(now["crew"]) if "crew" in now else ""
    if passed:
        license_block["ai_detail"] += (
            " Human pass: reviewed and approved as built by %s on %s (this .glb, %s%s)%s. The owner's review is the "
            "studio's human pass for this project; nobody modelled it by hand."
            % (review["by"], review["on"], glb_hash, crew, (": " + review["note"]) if review.get("note") else ""))
    elif state == "changed":
        license_block["ai_detail"] += (
            " A review by %s on %s approved an earlier build; the .glb%s has changed since, so it is back at status "
            "review until it is approved again."
            % (review["by"], review["on"], " or one of its %d crew textures" % len(now["crew"]) if "crew" in now else ""))
    else:
        license_block["ai_detail"] += " No human pass has been recorded, so this asset stays at status review."
    return path, {
        "$schema": "https://pfs.local/schemas/asset.v1.json",
        "schema_version": "1.0.0",
        "id": built["library_id"],
        "uuid": ident,
        "slug": "sm_shipfaced_" + name,
        "name": about["name"],
        "summary": about["summary"],
        "kind": "model",
        "subkind": about["subkind"],
        "status": "released" if passed else "review",
        "version": version,
        "pack": None,
        "created": created,
        "updated": updated,
        "author": "pfs",
        "tags": about["tags"],
        "reuse": ["none"],
        "style": {"family": "stylized-hand-painted" if external else "stylized-low-poly",
                  "palette": None if textured else "sf_palette", "target_texel_density_px_per_m": 256},
        "source": {
            "dcc": "blender",
            "dcc_version": built["blender"],
            "path": blend_rel,
            "collection": name,
            "content_hash": source_hash,
        },
        "geometry": {
            "tris": built["tris"],
            "verts": built["verts"],
            "uv_sets": 1,
            "lightmap_uv": False,
            "bounds_m": built["bounds_m"],
            "pivot": about["pivot"],
            "up_axis": "Y",
            "front_axis": "+Z",
            "units": "meters",
            "triangulated": True,
            "lod_strategy": "none",
            "collision": {"type": "none", "objects": []},
            "rig": None,
        },
        "textures": None,
        "exports": {
            "gltf": {
                "path": glb.replace("\\", "/"),
                "hash": glb_hash,
                "exported_with": "Blender %s / io_scene_gltf2" % built["blender"],
                "exported_at": exported_at,
            },
            "unity": None,
            "godot": None,
            "roblox": None,
        },
        "license": license_block,
        "thumbnails": {"hero": None, "wire": None, "turntable": None},
        "hashes": {"source_blake3": source_hash, "glb_blake3": glb_hash, "phash_hero": None, "geom_fingerprint": None},
        "relations": {"depends_on": [], "variant_of": None, "deprecated_by": None, "replaces": []},
        "last_verified": today,
        "verify_every": "180d",
        "vault_note": "50-Registry/assets/%s.md" % built["library_id"],
        "notes": notes(name, built, guid, external, textured),
    }


def notes(name, built, guid, external, textured):
    head = ("Project asset for Shipfaced, not in a pack: the .glb lives in the game repo and is imported there by "
            "glTFast%s. " % ((" (Unity guid %s)" % guid) if guid else ""))
    tail = ("The game draws it under a code-built collider. Parts: %s. Review sheet: docs/art/review/%s.png in the repo. "
            "No thumbnail in the library index yet." % (", ".join(built["parts"]), name))
    if external:
        return head + (
            "Made elsewhere (see license.origin_detail) and taken in by `tools/art.ps1 intake` "
            "(tools/blender/sf_kit/intake.py): turned to face front, scaled to the game's size, reduced to budget, its "
            "image shrunk to a 1024 px JPEG, drawn rough and non-metallic with no normal map. Incoming file: %s. The "
            ".blend is a build output of the intake and is rewritten by it. The .glb carries one material with its own "
            "texture, and no vertex colours, colliders, rig or animation. " % built["source"]) + tail
    if textured:
        return head + (
            "The .blend is a build output of the generator script and is rewritten by `tools/art.ps1 build`; the script "
            "is the real source. Colour is the shared painted textures (tools/blender/textures/) times vertex colours, "
            "one mesh per texture; the .glb carries those materials, images and vertex colours, and no colliders, rig "
            "or animation. ") + tail
    return head + (
        "The .blend is a build output of the generator script and is rewritten by `tools/art.ps1 build`; the "
        "script is the real source. Colour is palette UVs only (game/Assets/Shipfaced/Art/sf_palette.png); the .glb "
        "carries no materials, textures, colliders, rig or animation. ") + tail


def glb_has_images(path):
    """True if the GLB embeds an image (a textured model)."""
    with open(path, "rb") as f:
        head = f.read(20)
        length = struct.unpack_from("<I", head, 12)[0]
        return bool(json.loads(f.read(length)).get("images"))


def external_problems(name, built, licences, media, licences_path=LICENCES):
    """What a taken-in model still lacks before it can be filed: its ABOUT entry, its made_with records, the licence
    facts Joel gives for its service, and its incoming file out of source/_intake. Empty when it can be filed."""
    problems = []
    if name not in ABOUT:
        problems.append("no entry in ABOUT (name, summary, subkind, pivot, tags) in tools/blender/register_art.py")
    made = built.get("made_with") or {}
    empty = [k for k in MADE_WITH if not _given_text(made.get(k))]
    if empty:
        problems.append("made_with in its spec (tools/blender/intake/%s.json) lacks %s" % (name, ", ".join(empty)))
    elif not _given_date(made["date"]):
        problems.append("made_with.date %r is not a date (YYYY-MM-DD)" % made["date"])
    service = made.get("service")
    facts = licences.get(service) if _given_text(service) else None
    if facts is None:
        problems.append("no licence facts for service %r in %s; Joel gives them: %s, and who gave them (%s)"
                        % (service, licences_path.replace("\\", "/"), ", ".join(GIVEN), ", ".join(GIVEN_RECORD)))
    else:
        problems += ["licence facts for service %r: %s" % (service, p) for p in licence_fact_problems(facts, media)]
    if "/_intake/" in built.get("source", "").replace("\\", "/"):
        problems.append("its incoming file %s is still in source/_intake; move it to source/_thirdparty/<service>/"
                        "shipfaced/, point the spec's source there and take it in again (README)" % built.get("source"))
    return problems


def _given_text(v):
    """A real piece of text: a non-empty string that is not a placeholder ("TODO(joel): ...")."""
    return isinstance(v, str) and v.strip() != "" and not v.strip().upper().startswith("TODO")


def _given_date(v):
    if not _given_text(v):
        return False
    try:
        return datetime.date.fromisoformat(v).isoformat() == v
    except ValueError:
        return False


ENGINES = ("unity", "godot", "roblox", "web")


def licence_fact_problems(facts, media):
    """Every licence fact present, of its real type, with a real value: text non-empty and not "TODO...", yes/no facts
    true or false (not text), dates real dates, evidence files that exist. One line per field that fails."""
    out = []

    def bad(key, why):
        out.append("%s %s (got %s)" % (key, why, json.dumps(facts.get(key)) if key in facts else "nothing"))

    for key in ("spdx", "reviewed_by", "given_by", "words"):
        if not _given_text(facts.get(key)):
            bad(key, "must be real text, not empty, null or TODO")
    for key in ("reviewed_on", "given_on"):
        if not _given_date(facts.get(key)):
            bad(key, "must be a real date, YYYY-MM-DD")
    for key in ("seat_bound", "commercial_use", "modification_allowed", "redistributable", "attribution_required",
                "nft_or_ai_training_restricted"):
        if not isinstance(facts.get(key), bool):
            bad(key, "must be true or false")
    url = facts.get("source_url")
    if not (_given_text(url) and url.startswith(("https://", "http://"))):
        bad("source_url", "must be the http(s) address of the terms or the service")
    if "order_ref" not in facts or not (facts["order_ref"] is None or _given_text(facts["order_ref"])):
        bad("order_ref", "must be the order or invoice id, or null when there is none")
    if "attribution_text" not in facts or not (_given_text(facts["attribution_text"]) or (
            facts["attribution_text"] is None and facts.get("attribution_required") is False)):
        bad("attribution_text", "must be the credit line, or null when attribution_required is false")
    engines = facts.get("engine_restrictions")
    if not (isinstance(engines, list) and all(e in ENGINES for e in engines)):
        bad("engine_restrictions", "must be a list of %s (empty for none)" % ", ".join(ENGINES))
    evidence = facts.get("evidence")
    if not (isinstance(evidence, list) and evidence and all(
            _given_text(e) and e.startswith("source/_library/provenance/") for e in evidence)):
        bad("evidence", "must list at least one file under source/_library/provenance/ (the library requires one for "
                        "anything not made in-house)")
    else:
        for ev in evidence:
            if not os.path.isfile(os.path.join(media, *ev.split("/"))):
                out.append("evidence %s does not exist in the media library" % ev)
    for key in sorted(set(facts) - set(GIVEN) - set(GIVEN_RECORD)):
        out.append("%s is not a licence fact this script knows (typo?)" % key)
    return out


def external_licence(name, built, licences):
    """The licence block of a taken-in model: Joel's facts for its service, with origin and AI detail from made_with."""
    made = built["made_with"]
    facts = licences[made["service"]]
    block = {k: facts[k] for k in GIVEN}
    block["origin"] = "ai-generated"
    block["acquired"] = made["date"]
    block["ai_involvement"] = "generated"
    block["origin_detail"] = (
        "Made with %s (model %s) on %s, job %s, from the concept picture %s; then taken in for Shipfaced by "
        "tools/art.ps1 intake. Licence facts given by %s on %s: %s"
        % (made["service"], made["model"], made["account"], made["job"], made["picture"], facts["given_by"],
           facts["given_on"], facts["words"]))
    block["ai_detail"] = (
        "%s %s image-to-3D, job %s, on %s, from the picture %s, which was made from the prompt: %s. Taken in by "
        "tools/blender/sf_kit/intake.py in Blender %s." % (made["service"], made["model"], made["job"], made["date"],
                                                         made["picture"], made["prompt"], built["blender"]))
    return block


def textured_licence(about, built, licences):
    """The licence block of a textured scripted model, written only once Joel's facts for the textures' service pass
    the gate (main checks textures_problems first): the mesh is the studio's own, the textures come under the service's
    terms, so the id names both and each yes/no fact is the stricter of the two."""
    facts = licences.get(TEXTURES_SERVICE)
    if facts is None:
        raise SystemExit("no %r licence facts: a textured model is not filed without them" % TEXTURES_SERVICE)
    block = {k: facts[k] for k in GIVEN}
    if facts["spdx"] != LICENSE["spdx"]:
        block["spdx"] = "%s AND %s" % (LICENSE["spdx"], facts["spdx"])
    for k in ALL_MUST_ALLOW:
        block[k] = LICENSE[k] and facts[k]
    for k in ANY_RESTRICTS:
        block[k] = LICENSE[k] or facts[k]
    block["origin"] = "ai-generated"
    block["acquired"] = TEXTURES_DATE
    block["ai_involvement"] = "generated"
    script = "tools/blender/assets/" + about["script"]
    block["origin_detail"] = (
        "Generated in-house for Shipfaced by a deterministic Blender Python script (%s in the shipfaced repo, on the "
        "shared kit tools/blender/sf_kit); no external mesh or generative mesh model was used, but %s. The mesh's "
        "licence id was chosen by the owner, Joel Z, on 2026-11-24. Licence facts for the textures given by %s on %s: %s"
        % (script, TEXTURES_MADE, facts["given_by"], facts["given_on"], facts["words"]))
    block["ai_detail"] = (
        "The generator script was first written by Claude Code (model claude-fable-5-2) on 2026-11-24 and rewritten by "
        "Claude Code (Claude Opus 5.5) on 2026-11-26 under the art direction B design "
        "(docs/superpowers/specs/2026-11-26-art-direction-b-design.md), to wear the kit's shared generated textures "
        "(tools/blender/textures/, six in all), and run in %s. The build is seeded and repeatable; the script is the prompt."
        % built["blender"])
    return block


def library_id_elsewhere(media, library_id, path):
    """Every sidecar under the media library's source tree that already holds `library_id` at a path other than
    `path` (where this run would file it)."""
    want = os.path.normcase(os.path.abspath(path))
    found = []
    for folder, _dirs, files in os.walk(os.path.join(media, "source")):
        for f in files:
            if not f.endswith(".asset.json"):
                continue
            p = os.path.join(folder, f)
            if os.path.normcase(os.path.abspath(p)) == want:
                continue
            try:
                held = json.load(open(p, encoding="utf-8")).get("id")
            except (OSError, ValueError, AttributeError):
                continue
            if held == library_id:
                found.append(p)
    return sorted(found)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", required=True)
    ap.add_argument("--media", required=True)
    ap.add_argument("--approve", default="", help="comma-separated models the owner has approved as they are now")
    ap.add_argument("--by", default="Joel Z")
    ap.add_argument("--note", default="")
    ap.add_argument("--reviews", default=REVIEWS, help="where approvals are kept (tests point this elsewhere)")
    ap.add_argument("--dry-run", action="store_true", help="check and print, write no sidecar")
    here = os.path.dirname(os.path.abspath(__file__))
    ap.add_argument("--manifest", default=os.path.join(here, "models.json"), help="tests point this elsewhere")
    ap.add_argument("--licences", default=LICENCES, help="Joel's licence facts per outside service")
    args = ap.parse_args()
    manifest = json.load(open(args.manifest, encoding="utf-8"))
    licences = json.load(open(args.licences, encoding="utf-8")) if os.path.isfile(args.licences) else {}
    schema = json.load(open(os.path.join(args.media, "index", "schemas", "asset.schema.json"), encoding="utf-8"))
    checker = jsonschema.validators.validator_for(schema)(schema, format_checker=jsonschema.FormatChecker())
    today = datetime.date.today().isoformat()
    if args.approve:
        approve([n for n in args.approve.split(",") if n], args.repo, args.by, args.note, args.reviews, today,
                manifest, licences, args.media, args.licences)
    reviews = load_reviews(args.reviews)

    failed = 0
    for name in sorted(manifest):
        built = manifest[name]
        lost = [p for p in [os.path.join(args.media, "source", *built.get("folder", "").split("/"), built.get("blend", "")),
                            glb_path(args.repo, name)] + crew_paths(args.repo, name) if not os.path.isfile(p)]
        if lost:
            failed += 1
            print("SF_REGISTER %s FAIL missing %s: run `%s` first (carrying on with the rest)"
                  % (name, " and ".join(p.replace("\\", "/") for p in lost), remedy(built)))
            continue
        if textured_scripted(built, glb_path(args.repo, name)):
            missing = textures_problems(licences, args.media, args.licences)
            if missing:
                failed += 1
                print("SF_REGISTER %s HELD at status review, no sidecar written: it wears the shared generated textures "
                      "and their licence is not confirmed; the library's licence block has no honest way to say "
                      "\"not known\" (origin unknown needs a source URL and an evidence file, a yes/no fact has no third "
                      "value), so it is not filed until it is given; missing:" % name)
                for m in missing:
                    print("SF_REGISTER %s   - %s" % (name, m))
                continue
        target = os.path.join(args.media, "source", *built["folder"].split("/"), "shipfaced_%s.asset.json" % name)
        elsewhere = library_id_elsewhere(args.media, built["library_id"], target)
        if elsewhere:
            failed += 1
            print("SF_REGISTER %s REFUSED: its library id %s is already filed at %s; this run would file it at %s. The "
                  "owner retires the old sidecar first (an agent does not touch it)."
                  % (name, built["library_id"], ", ".join(p.replace("\\", "/") for p in elsewhere),
                     target.replace("\\", "/")))
            continue
        if manifest[name].get("origin") == "external":
            missing = external_problems(name, manifest[name], licences, args.media, args.licences)
            if missing:
                failed += 1
                print("SF_REGISTER %s REFUSED: a model made elsewhere is filed only from facts Joel has given; missing:"
                      % name)
                for m in missing:
                    print("SF_REGISTER %s   - %s" % (name, m))
                continue
        elif name not in ABOUT:
            print("SF_REGISTER %s FAIL no entry in ABOUT" % name)
            failed += 1
            continue
        path, sidecar = sidecar_for(name, manifest[name], args.repo, args.media, today, reviews, licences)
        errors = sorted(checker.iter_errors(sidecar), key=lambda e: list(e.path))
        if errors:
            failed += 1
            for e in errors:
                print("SF_REGISTER %s FAIL %s: %s" % (name, "/".join(str(p) for p in e.path), e.message))
            continue
        if not args.dry_run:
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                json.dump(sidecar, f, indent=2)
                f.write("\n")
        print("SF_REGISTER %s ok %s v%s %s -> %s%s" % (name, sidecar["id"], sidecar["version"], sidecar["status"], path,
                                                       " (dry run, not written)" if args.dry_run else ""))
    print("SF_REGISTER_RESULT ok=%d failed=%d" % (len(manifest) - failed, failed))
    return failed == 0


if __name__ == "__main__":
    sys.exit(0 if main() else 1)
