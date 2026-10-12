import sys, bpy
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from game_art import clear, atlas, studio_render
root=Path(sys.argv[sys.argv.index('--')+1])
for folder in ['Assets/Resources/Weapons/Surfaces','Assets/Resources/Enemies/Roster/Surfaces']:
    clear(); atlas(root/folder)
for family in ['Weapons','Enemies']:
    surface=root/('Assets/Resources/Weapons/Surfaces' if family=='Weapons' else 'Assets/Resources/Enemies/Roster/Surfaces')
    for blend in (root/'Art'/family).rglob('*.blend'):
        bpy.ops.wm.open_mainfile(filepath=str(blend))
        for image in bpy.data.images:
            if not image.name.startswith('Roster_'): continue
            if image.packed_file: image.unpack(method='REMOVE')
            image.filepath=str(surface/(image.name if image.name.endswith('.png') else image.name+'.png'))
            image.reload(); image.pack()
        bpy.ops.wm.save_as_mainfile(filepath=str(blend))
        if blend.stem in ['PrimaryLiberator','PrimaryPunisher','SecondarySenator','TacticalMachineGun','TacticalArcThrower','TacticalAntiMaterielRifle','Trooper','Hulk','AnnihilatorTank','Gunship']:
            studio_render(root/'Art'/family/'Previews'/(blend.stem+'.png'),(0,.5,0),1.8 if family=='Weapons' else 3)
        print('SURFACE_UPDATED '+blend.stem,flush=True)
print('ROSTER_SURFACES_COMPLETE',flush=True)
