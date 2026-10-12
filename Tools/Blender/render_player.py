import bpy, sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from game_art import studio_render
root=Path(sys.argv[sys.argv.index('--')+1])
bpy.ops.wm.open_mainfile(filepath=str(root/'Art/Player/TokaiTeio_Refined.blend'))
studio_render(root/'Art/Player/Previews/TokaiTeio_Model.png',(0,.9,0),1.8,(.8,.35,-1.4))
print('PLAYER_PREVIEW_READY')
