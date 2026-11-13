"""Original swept-wing support craft and finned ordnance, with a shared weapon atlas."""
import sys,json
from pathlib import Path
import bpy
sys.path.insert(0,str(Path(__file__).parent))
from game_art import Model,clear,material,studio_render
root=Path(sys.argv[sys.argv.index('--')+1]);report={}
folder=root/'Assets/Resources/Support';folder.mkdir(parents=True,exist_ok=True)
art=root/'Art/ArsenalExpansion'
for name in ('SupportAircraft','SupportBomb'):
    clear();images=tuple(bpy.data.images.load(str(root/'Assets/Resources/Weapons/Surfaces'/(f+'.png'))) for f in ('Roster_BaseColor','Roster_Normal','Roster_MetallicSmoothness'))
    m=Model(name,material(images))
    if name=='SupportAircraft':
        # A tapered hull and swept wings have separate top/bottom surfaces.
        stations=[(-5,.18,.20),(-3.8,.75,.65),(-1.8,1.0,.8),(1,.72,.65),(3.5,.38,.30),(5.8,.035,.05)]
        vertices=[]
        for z,w,h in stations:vertices.extend([(-w,0,z),(-w*.65,h,z),(w*.65,h,z),(w,0,z),(w*.55,-h*.48,z),(-w*.55,-h*.48,z)])
        faces=[]
        for i in range(len(stations)-1):
            for k in range(6):faces.append((i*6+k,i*6+(k+1)%6,(i+1)*6+(k+1)%6,(i+1)*6+k))
        faces.extend([tuple(reversed(range(6))),tuple((len(stations)-1)*6+i for i in range(6))]);m.mesh('Tapered armoured fuselage',vertices,faces,None,'armor')
        for side in (-1,1):
            vs=[(side*x,y,z) for x,y,z in [(0,.05,1.1),(1.2,.05,1),(6.7,.05,-2.4),(6.1,.05,-3.3),(1,.05,-1.8),(0,.05,-2.3),(0,-.12,1.1),(1.2,-.12,1),(6.7,-.12,-2.4),(6.1,-.12,-3.3),(1,-.12,-1.8),(0,-.12,-2.3)]]
            fs=[tuple(range(6)),tuple(reversed(range(6,12)))]+[(i,(i+1)%6,(i+1)%6+6,i+6) for i in range(6)]
            m.mesh('Swept lifting wing',vs,fs,None,'armor')
            m.box('Engine nacelle',(side*1.25,.10,-2.6),(.85,.75,3.9),None,'steel',.08)
            m.tube('Recessed turbine nozzle',[(side*1.25,.10,-4.7),(side*1.25,.10,-4.4)],[.37,.32],None,'rubber',24)
            m.tube('Hot exhaust core',[(side*1.25,.10,-4.72),(side*1.25,.10,-4.74)],[.20,.20],None,'optic',24)
            m.mesh('Canted tail stabilizer',[(side*.6,.45,-3),(side*.9,2.2,-4.2),(side*1.0,1.9,-5.0),(side*.72,.2,-4.7)],[(0,1,2,3)],None,'steel')
            for x in (2.5,3.8,5):m.box('Underwing ordnance rack',(side*x,-.25,-1.1-(x-2.5)*.3),(.18,.25,.7),None,'steel')
            for i in range(7):m.box('Engine cooling vane',(side*1.25,.49,-3.7+i*.27),(.7,.018,.06),None,'rubber',.004)
            m.box('High visibility wing stripe',(side*4.9,.063,-2.1),(.55,.015,.8),None,'ochre',.002)
        m.ball('Armoured cockpit canopy',(0,.66,1.0),(.53,.43,1.2),None,'optic',24,12)
        m.box('Nose sensor',(0,-.18,3.6),(.38,.24,.45),None,'rubber')
    else:
        m.tube('Ordnance body',[(0,0,-.6),(0,0,-.40),(0,0,.35),(0,0,.55)],[.05,.16,.16,.035],None,'green',24)
        for side in (-1,1):
            m.mesh('Horizontal tail fin',[(0,0,-.55),(side*.31,0,-.55),(side*.28,0,-.18),(0,0,-.30)],[(0,1,2,3)],None,'steel')
            m.mesh('Vertical tail fin',[(0,0,-.55),(0,side*.31,-.55),(0,side*.28,-.18),(0,0,-.30)],[(0,1,2,3)],None,'steel')
        for z in (-.15,.25):m.tube('Safety identification band',[(0,0,z),(0,0,z+.04)],[.162,.162],None,'ochre',24)
    mesh=m.join_export(name,m.parts)
    bpy.ops.object.select_all(action='DESELECT');mesh.select_set(True);bpy.context.view_layer.objects.active=mesh
    bpy.ops.export_scene.fbx(filepath=str(folder/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS')
    for obj in m.parts:obj.hide_render=True
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(art/(name+'.blend')))
    studio_render(art/'Previews'/(name+'.png'),(0,0,0),15 if name=='SupportAircraft' else 2)
    report[name]={'triangles':len(mesh.data.polygons),'editable_parts':len(m.parts)}
(art/'SupportModels.asset.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('SUPPORT_MODELS_PASS aircraftAndOrdnance=YES')
