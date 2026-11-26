# Shipfaced: art direction B

Design, 2026-11-26, revised the same day after a fresh reader checked it against the code and Joel answered two
questions. Status: **awaiting Joel's approval. Nothing here is built.**
Parent designs: `2026-11-22-shipfaced-design.md` (the main design), `2026-11-24-tavern-lobby-design.md` (the tavern).
Branch: `art/direction-b`, cut from `feature/tavern-lobby`.
Replaces, once approved: the look in `docs/art/style-sheet.md` ("Bright daylight, chunky low-poly, flat colours").

Marks: **[Joel]** is something Joel said or chose. **[Call]** is the agent's proposal; reverse any of them.

Pictures this design leans on are in `docs/art/review/direction-b/`.

## 1. What this is and why

Joel saw the style slice and tavern stage 1 built, wrote notes on every asset, and changed the direction.

**[Joel]** "When I think REPO, I think a little darker but cartoon-y, but I think that this has moved too far in
the How to Fish direction, instead of something more Lethal Company, Peak, REPO, and some Sea of Thieves."

**[Joel]** "I don't mind the polygonal, but there are some places where it feels too blocky/robloxy."

**[Joel]** On the tavern: "a little bright, the floor and walls and bar are all a little repetitive... it's cute
but it's not quite right for what we are going for... and it's way way too small right now. There needs to be
more stuff around in the bar."

His notes called nine of the twenty models too polygonal or too plain (the chest most of all: "WAY WAY WAY too
polygonal and blocky"), and called the default font and panels "super AI".

Shown two generated concept pictures of the tavern, he picked **B: warmer, fuller, more painted**
(`concept-room-a-vs-b.jpg`). Shown a chest and a barrel made two ways and put in the game, he chose to
**use both ways** (`test-chest-two-ways.jpg`, `test-barrel-two-ways.jpg`, `test-ingame-*.png`).

The current style sheet demands the look he rejected: flat facets, one flat colour per face, no textures, a
bright room. So the rules change first, and one small piece of the game is rebuilt to the new rules for him to
judge before anything else is touched.

## 2. Goals, non-goals, anti-goals

**Goals**
1. The tavern reads like concept B in the game itself: warm lantern light with shadows, dark worn timber, a
   bigger room with things in it.
2. Props are low-poly but never boxy: curved where the real thing is curved, separate uneven planks, bevelled
   edges, painted wear.
3. Two repeatable ways of making a model, each used where it is strong, so thirty more props do not each need
   hand work.
4. Joel judges in-game screenshots, not renders or descriptions, and nothing ships without his look.

**Non-goals for this design** (each is real work with its own design or plan later; see section 9)
- The sailor and hats, the Scuttler, the notice board and knife, the panels and font, the bucket's handle and
  throw, the sea, the dinghy.
- Rolling the new look out to every asset. That waits for his verdict on the slice.
- Tavern stage 2 (bottles to throw, whacking, sound).

**Anti-goals** (it has failed if any of these is true, even if it "works")
- It looks photoreal, or like a painting: this is still a silly low-poly cartoon.
- A prop ignores the size the game gives it, so players collide with air or walk through wood.
- Each prop looks like it came from a different game.
- Anything generated ships without Joel's look, or without knowing its licence.
- The grey-box mode or the rules of the voyage change.

## 3. The new rules (style sheet v1)

The style sheet is rewritten to this. Where a row says "unchanged", today's rule stands.

| Thing | Today | Direction B |
|---|---|---|
| The look in one line | Bright daylight, chunky low-poly, flat colours. Sunny slapstick, not spooky. | **[Call]** Warm, worn and a little dark; a cartoon pirate world. Low-poly, never boxy. Still silly. |
| Shape | Flat-shaded facets; boxy pieces turned a degree. | Facets are fine. Every edge is bevelled. Curved things are curved. Wood is separate planks or staves with gaps, each a little different in width, length and tilt. A few modelled chips. Nothing perfectly square. |
| Surface | One flat palette swatch per face. No textures. | **Painted base-colour textures are allowed** on props and the room. No normal maps, no metal or gloss maps: one colour texture, drawn rough and non-metallic. |
| Colour | Bright, cream and honey wood. | Dark warm timber, stained and scuffed. Colour comes from the things in the room: bottles, cloth, brass, the crew. |
| Characters, hats, the knife handle | Palette swatches; a player's colour is a UV swap. | **Unchanged in method** (they stay on the palette so the colour swap keeps working). Their shapes change in a later piece of work. |
| Learned colours | Tape silver, paste cream, bung red, bucket green, Scuttler purple, crate tan. | Unchanged. A textured prop keeps its learned colour as its main colour. |
| Light at sea | Warm sun, cool sky. | Unchanged. Joel marked the deck and sailors at sea "good as is". |
| Light in the tavern | Warm and bright, "not a dim pub"; lanterns cast no shadows. | A tavern at night. Low warm fill, strong warm lanterns and candles, **shadows from the lanterns**, so things sit on the floor. Starting numbers in section 6. |
| Triangles | Chest 700, barrel 300, small prop 100 to 600. | **[Call]** Prop up to 3,000; a centrepiece up to 4,000; the room shell up to 12,000. The whole tavern as placed: aim under 150,000. |
| Texture size | None. | **[Call]** 1024 px at most per texture, JPEG or PNG. Shared textures for scripted models; one texture per generated prop. |
| Grey box (`-greybox`) | Primitives, M1 sea, sky and light. | Unchanged, and must stay so. |

## 4. Approaches

Three ways to make models were considered. The test built a chest and a barrel by the first two and put them in
the real tavern.

**1. Scripted Blender only, with painted textures.** A Python script builds the shape; a small shared set of
painted textures (wood, painted wood, iron, brass) covers it.
- For: exact game sizes; the same quality from every side; repeatable; crew-colour swaps keep working; costs
  only time.
- Against: flatter and duller than the target; wear is whatever the shared texture carries, so it repeats;
  weak at organic shapes and charm.

**2. Picture to 3D only (Tripo, reached through Higgsfield).** A concept picture goes in; a textured model of
about 2,700 triangles comes out. 9 credits a model.
- For: closest to the target on both props; keeps painted wear and chunky detail; fast.
- Against: it copies the picture's proportions, not the game's (its chest came out far smaller than the game's
  0.9 m chest); it invents whatever the picture did not show (the chest's back is smooth and plain); every
  model arrives at an arbitrary size and facing; each is its own look, so a set can drift; cannot do the
  crew-colour swap; licence to be confirmed.

**3. Both, each where it is strong.** **[Joel] chosen: "Yes, use both."**
- Picture to 3D for loose props and clutter, followed by a scripted clean-up that sets size, facing and origin.
- Scripted Blender for the room and for anything that must fit exact game sizes or take a crew colour.

What the test also showed, whichever way is used: the room is now the weakest thing in the picture. With no
lantern shadows every prop looks pasted on, and bright striped walls fight any better prop in front of them.

## 5. The two ways of making a model

### 5.1 Which way for which thing

| Made by | Things |
|---|---|
| Picture to 3D, then clean-up | Chest, barrels, crates, stools, round tables, tankards, bottles, rope, candles, and other loose clutter. |
| Scripted Blender with shared textures | The room shell (floor, walls, beams, door, windows), the bar counter and its shelves. Later, outside the first build: the notice board. |
| Scripted Blender on the palette (as today) | Lantern, sailor, hats, knife, Scuttler. None of these is rebuilt in the first build. |

**[Call]** The lantern stays as it is: Joel wrote "barely needs changes, looks great from here".

**[Call]** Sizes. A prop that already has a size in the game keeps it (the looks chest is 0.9 by 0.6 by 0.6 m), and
its concept picture is made to those proportions. The chest Joel saw in the test was nearly a cube because its
picture was. If he wants a different shape for a prop, he says so when he sees the concept pictures (5.2), and
the game's size and collider change with it.

### 5.2 Picture to 3D, step by step

1. **A concept picture per prop.** One object, three-quarter view from slightly above, whole object in frame,
   plain light-grey background, even light. Made with Higgsfield's image model from one fixed style paragraph
   plus a line describing the prop, with an approved earlier prop picture given as the style reference so the
   set stays together. Joel may supply a picture instead. These pictures are references and do not ship.
   **[Call]** **Joel sees all of a batch's concept pictures on one sheet before any is turned into 3D**, and
   marks each keep or redo. It costs about 2 credits a picture and stops a batch of models being made from a
   look he would reject.
2. **Tripo image-to-3D on Joel's own Tripo account** (**[Joel]**, 2026-11-26: "My own Tripo account"), with the
   settings the test used: at most 3,000 faces, texture on, PBR off, standard quality. The test's two models were
   made by Tripo H3.1 through Higgsfield; they are not used.
   Access, set up on 2026-11-26 at Joel's request: the Tripo Studio MCP server (`tripo`, in his user settings,
   signed in by him) and its skill `tripo-studio-mcp`. Nothing about it lives in the repo. A session started
   before that sign-in does not have the tools. The clean-up script takes a GLB file however it was made, so
   Joel running a generation himself in Tripo and dropping the file in the intake folder still works.
3. **Clean-up script in Blender** (new, in `tools/blender/`), driven by a small spec per prop that gives the
   game size and which way is the front:
   - turn it to face the game's front, put the origin at the centre of the base, stand it on the ground;
   - scale it to the game height, then compare its width and depth with the spec. **[Call]** Within 15 percent
     it is stretched to fit; outside that the script stops and the picture is redone to the right proportions;
   - reduce it if it is over the triangle budget; shrink its texture to 1024 px;
   - write a review sheet (front, side, back) so a plain or broken back is seen by a person.
4. **Into the game** as a GLB in `Resources/Models/`, drawn with its own texture (section 5.4).
5. **Records**: the source picture, the prompt, the service, model name and job id go in the model's sidecar in
   the media library, with status "review". Joel's look is the pass that lets it ship, as today.

A prop whose back or underside comes out wrong is either regenerated from a better picture, or the picture is
made from two views. Hand repair in Blender is the last resort and is recorded when it happens.

### 5.3 Scripted Blender with shared textures

- `tools/blender/sf_kit` gains what the test proved: bevelled planks and staves with seeded variation, mapping
  that runs the grain along each plank with a different offset per plank, and crevice darkening stored in vertex
  colours.
- A small set of shared, tileable painted textures lives in the repo under `tools/blender/textures/`, each with a
  note of how it was made. **[Call]** Start with six: dark timber, lighter timber, green paint, plaster, iron,
  brass. The test's brown wood was too dark and red against the target; the set is checked against concept B
  before use.
- **[Call]** The shared textures are made the way the test's were: Higgsfield's image model, about 1 credit each,
  then checked for tiling. They ship in the game on every scripted model, so they fall under the same unread
  licence terms as anything else generated (section 7). If those terms turn out wrong for this, the textures are
  remade another way and the scripts rebuild every model from them; no model is redone by hand.
- One mesh per material when exporting: Blender 5.2's exporter writes vertex colours only for the first material
  of a mesh, which the test found and worked round.

### 5.4 In the game

- `ArtLibrary.Attach` today throws away a model's own material and puts the palette on it. It gains a way to keep
  the model's own textured material. The test showed glTFast's own material draws correctly in the built game,
  vertex colours included, with no new shader.
- A model still hangs under a code-built body that keeps the collider. That rule does not change.
- With `-greybox`, textured models are not loaded and the primitives show, as today.

### 5.5 Tools and checks that assume the old rules

These exist today and have to change with the rules, or the new models cannot pass them:
- `tools/blender/sf_kit/validate.py` rejects any UV that is not on the centre of a palette swatch. It needs a
  second set of checks for textured models (budget, scale, origin, names, one UV set, texture size).
- `tools/art.ps1 build` builds only from scripts. It needs a path for a scripted model with shared textures, and
  one that takes a generated GLB through the clean-up script.
- `register_art.py` writes sidecars for script-made models only. A generated model's sidecar records an outside
  service as its origin.
- The scenario check `modelsWearThePalette` (in `ArtScenarios`) covers the loose props at sea. It is untouched by
  the first build and will need changing when the crate and bucket are redone.

## 6. The first build: one judged slice

The slice is the smallest piece that lets Joel say yes or no to the direction in the game itself.

**The room, at its new size and in its new light.**
- **[Call]** 14 m by 10 m inside and 3.6 m high, up from 9 by 7 by 3.2. That is about two and a half times the
  floor. The board, the chest, the bar and the eight standing spots move with it. This changes game numbers in
  `TavernBuilder` and the scenarios that stand players at those places; the rules of the lobby do not change.
- Scripted shell: dark plank floor with uneven boards, timber-framed walls with stained plaster, heavy beams,
  the door and two windows.
- Scripted bar counter and shelves.
- Light, starting from the test's night values: fill sky (0.16, 0.11, 0.07), middle (0.13, 0.09, 0.06), ground
  (0.07, 0.05, 0.035); lanterns colour (1, 0.66, 0.36), brightness 2.6, range 6 m. **Lantern shadows switched
  on** in the project's render settings (today `m_AdditionalLightShadowsSupported` is 0). **[Call]** More
  lanterns than today's four, and a few candles that are lights without shadows, because a room this size will
  be too dark otherwise; the builder tunes the count and the numbers against concept B.
- **A limit the builder must deal with.** The project draws with URP's Forward path, which lights each object
  with at most four extra lights (`m_AdditionalLightsPerObjectLimit: 4`). The room shell is one object, so with
  more than four lanterns and candles some would not light it. Either the render path changes to one without
  that limit (Forward+; to be checked against the Unity 6.3 documentation before it is touched) or the shell is
  split into pieces. Render settings are set by `BuildTools.TunePipeline`, not by editing the asset by hand.

**One dressed end of the room**, holding the bar and the looks chest, with about twelve picture-to-3D props: the
looks chest, two barrels, a crate, two stools, a round table, two tankards, three bottle shapes, a rope coil.
- **[Call]** These are fixed set dressing, not the things players will throw in stage 2. Stools, tables, barrels,
  the crate and the chest get colliders; tankards, bottles and rope sitting on a table or shelf do not. Stage 2
  chooses its own throwable models and sizes and may reuse these.
- **[Call]** Today's flat-colour tables, barrels and chest are taken out of the room, so the slice never shows
  the old and new looks side by side. The far end stays nearly empty until the verdict.

**What does not change in the slice**: the notice board, knife, sailors, hats and panels are today's. They will
look out of place in the new room. That is expected and is the next piece of work.

**How Joel judges it.** In-game screenshots from fixed spots, each beside today's room and beside concept B:
from the door, the bar end close up, the board wall, and looking back at the door. Plus the build itself to
walk. He says yes, no, or what to change.

**What "done" means for the slice**
- The screenshots exist and were looked at by the builder, with what falls short said plainly.
- All EditMode tests pass, and every scenario passes both with art and with `-greybox`.
- **[Joel]**, 2026-11-26: the tavern holds 60 frames a second or better on this PC at 1600 by 900. The frame
  time is measured before and after and reported. If it cannot hold 60, fewer lanterns cast shadows. The weakest
  PC the game must run on is not decided: `TODO(joel):` name it before release.
- Every new model is in the media library at "review" with its records.

## 7. Limits

- **Spending.** On Higgsfield, a concept picture costs 1 to 2 credits and a shared texture about 1. **[Call]**
  The slice may spend up to 60 Higgsfield credits on pictures and textures without asking again; past that the
  builder stops and asks. The balance was 1,086 on 2026-11-26. What a model costs on Joel's Tripo account is not
  known: `TODO(joel):` say what the slice may spend there.
- **Licence.** Not confirmed. What was found on 2026-11-26, from help pages and not from the binding terms:
  - Higgsfield's help centre says it does not claim ownership of outputs and does not restrict commercial use on
    any plan. Its terms were updated on 2026-08-27 and were not read. Protection against third-party claims is
    on its Enterprise plan only.
  - Tripo's help pages say paid users have full commercial rights and that Tripo keeps the rights to free
    users' outputs. Models will be made on Joel's own Tripo account, so which plan it is on matters.
  - **[Joel]**, 2026-11-26: "I have a paid Tripo account that we can use, it's all good." So the props are made
    on a paid plan, which Tripo's help pages say carries full commercial rights. The agent has not read Tripo's
    binding terms.
  - `TODO(joel):` read the Higgsfield terms (they cover the shared textures) before any generated texture is
    approved to ship.
- **Steam.** Steam's content survey asks developers to disclose AI-made content that ships with the game and is
  seen by players. This already applies to the scripted models, whose scripts an AI wrote. Checked from news
  reports of Valve's January 2026 wording, not from the Steamworks page.
- **The human pass.** Unchanged: a model is "review" until Joel names it approved. Changing an approved model
  (the crate, bucket and Scuttler will change) puts it back to "review".
- **Media.** `.blend` files, source pictures and full-size generated files go to `Q:\PFS-Media`, not the repo.
  The repo holds the GLBs, the small shared textures and small review pictures.
- **Untouched.** Branches `m1/dinghy-greybox`, `art/style-slice`, `feature/tavern-lobby`, the M1 playtest zip,
  and `spike/art-b-test` (the throwaway test; never merged).

## 8. Decisions

**Joel's, 2026-11-26**
- The direction: darker but cartoony; low-poly is fine, blocky is not.
- Tavern concept B, "warmer".
- Use both ways of making models.
- Generated models are made on his own Tripo account, which is a paid one.
- The tavern holds 60 frames a second on his current PC.
- Sailors: variant a; "commit to the color thing, axe this weird fleshy bit"; "the golf ball heads are fine, they
  just need to be consistent"; a clear head, body and legs so cosmetics socket on.

**The agent's calls in this design, each for Joel to reverse**
1. The slice is the room and one dressed end, not the whole tavern and not the characters.
2. The room becomes 14 by 10 by 3.6 m.
3. Budgets: 3,000 triangles a prop, 1024 px textures, 150,000 triangles for the tavern as placed.
4. A generated prop within 15 percent of its game size is stretched to fit; outside that it is redone.
5. Up to 60 Higgsfield credits for the slice's pictures and textures without asking again.
6. The lantern is kept as it is.
10. A prop that already has a game size keeps it; its picture is made to fit.
11. Joel sees a sheet of concept pictures before any becomes a model.
12. The shared textures are made with Higgsfield's image model.
13. The slice's props are fixed set dressing; small ones on tables and shelves have no collider.
14. Today's flat-colour tables, barrels and chest are removed from the room for the slice.
7. Characters, hats and the knife stay on the palette so the crew-colour swap keeps working.
8. The sea, the deck and sailors at sea keep today's daylight look.
9. The style sheet's one-line look becomes "Warm, worn and a little dark; a cartoon pirate world. Low-poly,
   never boxy. Still silly."

## 9. After the slice, in this order

Each is its own plan, and the order is **[Call]**.
1. **Sailor and hats.** All crew colour, no skin tone; round faceted head, torso and legs as clear parts; hats
   refitted. Scripted, on the palette. Whether hands also lose the skin tone is open: the agent assumed yes.
2. **The rest of the tavern**: remaining props and clutter, the notice board and poster, the knife ("research
   pirate knives"; "the knives need to really stick into the poster").
3. **The Scuttler**: "a combination between a weird sea critter and like a chipmunk", less goofy "by a little",
   with research first. The first generated concept came out angry, not sly.
4. **Panels and font**: a pirate-style font and a UI pass; the "Your look" menu redone.
5. **At sea**: crate ("feels a little flat on one side"), bucket (an arched handle, and a throw-the-water
   animation "ala Sea of Thieves"), the dinghy hull, and "more water physics" (what Joel means by that is not
   yet settled).

## 10. Left to the builder

- The exact shapes, plank counts and seeds; the style paragraph for concept pictures; the lantern and candle
  count and the final light numbers, tuned against concept B.
- Where the board, chest, bar and standing spots go in the bigger room, keeping the board on a wall facing the
  door and the chest reachable.
- How the clean-up script measures "front" and how the review sheet is laid out.
- Whether shadows come from every lantern or the nearest few, decided by the 60 frames a second floor.
- Whether the four-lights-per-object limit is met by changing the render path or by splitting the shell.
- The order of work inside the slice. The scripted room and light do not wait on Tripo access; the props do.

## 11. Not known yet

- How the room looks with lantern shadows on. The test had none.
- Whether twelve generated props hold together as one set.
- What lantern shadows and a room this size cost in frame time.
- Whether resizing the room disturbs scenario timings that walk or teleport players across it.
- The licence position, as in section 7.
- Whether a person finds the bigger room better to wait in. Only playing it answers that.
