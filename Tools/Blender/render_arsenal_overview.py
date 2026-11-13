"""Render the added weapons from saved sources and produce a review contact sheet."""
import sys
from pathlib import Path
import bpy
sys.path.insert(0,str(Path(__file__).parent))
from game_art import studio_render
root=Path(sys.argv[sys.argv.index('--')+1])
for name in ('PrimarySlugger','TacticalStalwart','TacticalExpendableAT'):
    bpy.ops.wm.open_mainfile(filepath=str(root/f'Art/Weapons/{name}.blend'))
    studio_render(root/f'Art/ArsenalExpansion/Previews/{name}.png',(0,0,0),1.8)
print('ARSENAL_EXTRA_PREVIEWS_PASS',flush=True)
