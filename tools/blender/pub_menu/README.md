# The pub menu's pictures

Everything in `Resources/Ui/pub_*.png` is made by the two scripts here and nothing else: no bought, downloaded or generated
images. They are the studio's own work, under the repository's licence. The chalk letters and the words on the floor board are
set in Shantell Sans (SIL Open Font License, `Resources/Fonts/ShantellSans-OFL.txt`).

1. `textures.py`: slate, paper, chalk letters, ink rings, slider parts. Python with numpy, Pillow and opencv-python-headless.
   `python tools/blender/pub_menu/textures.py <work dir> game/Assets/Shipfaced/Resources/Ui`
2. `sprites.py`: signs, planks, rope, knife, chalkboard, slate, menu card, rendered in Blender (made with 5.3.1).
   `blender -b --factory-startup -P tools/blender/pub_menu/sprites.py -- <work dir> game/Assets/Shipfaced/Resources/Ui`

`pub_letters.png` and `pub_logo.png` are the game's own foam lettering (`menu_font.py`), brightened with a heavier outline by `textures.py`.
`timber_kit.py` holds the shapes and materials. The game draws all words live except "Crew wanted" and "Boat code" on
`pub_floorboard.png`. The board itself is `tavern_codeboard` in `tools/blender/assets/tavern.py`.
