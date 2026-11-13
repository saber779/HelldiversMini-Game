"""Original editable forest-floor and objective-compound meshes, with three LODs."""
import bpy, math, random, json, sys
from pathlib import Path
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).parent))
from game_art import Model

root=Path(sys.argv[sys.argv.index('--')+1]).resolve();report={}
art=root/'Art/FieldRefinement/Sources';art.mkdir(parents=True,exist_ok=True)

def make(name,natural=False,texture='Bark'):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mat=bpy.data.materials.new(name+' PBR');mat.use_nodes=True
    folder=root/'Assets/Resources/Environment'
    path=folder/'Surfaces'/(texture+'_BaseColor.png') if natural else folder/'Landmarks/Surfaces/Landmark_BaseColor.png'
    image=bpy.data.images.load(str(path));node=mat.node_tree.nodes.new('ShaderNodeTexImage');node.image=image
    mat.node_tree.links.new(node.outputs['Color'],mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
    mat.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.8
    return Model(name,mat)

def export(m,natural=False):
    exports=[]
    for lod,ratio in enumerate((1,.46,.16)):
        obj=m.join_export(('Wood_LOD' if natural else m.name+'_LOD')+str(lod),m.parts,ratio)
        if natural:
            uv=obj.data.uv_layers.active
            for poly in obj.data.polygons:
                for loop in poly.loop_indices:
                    p=obj.data.vertices[obj.data.loops[loop].vertex_index].co
                    uv.data[loop].uv=(p.x*.7+p.z*.21,p.y*.7+p.z*.34)
        exports.append(obj)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in exports:obj.select_set(True)
    bpy.context.view_layer.objects.active=exports[0]
    folder=root/('Assets/Art/Environment/Source' if natural else 'Assets/Art/Landmarks/Source');folder.mkdir(parents=True,exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(folder/(m.name+'.fbx')),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',bake_anim=False,apply_unit_scale=True)
    for obj in exports:obj.hide_set(True);obj.hide_render=True
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(art/(m.name+'.blend')))
    report[m.name]={'editableParts':len(m.parts),'lodTriangles':[len(o.data.polygons) for o in exports]}
    print('FIELD_DETAIL_ASSET_READY '+m.name,flush=True)

def leaf(m,c,length,width,angle,tilt=0):
    v=[]
    for row in range(5):
        t=row/4;w=math.sin(math.pi*t)*width
        for side in (-1,0,1):
            x=side*w;z=t*length-length*.5
            v.append((c[0]+x*math.cos(angle)+z*math.sin(angle),c[1]+math.sin(t*math.pi)*.018+abs(side)*.008+t*tilt,
                c[2]-x*math.sin(angle)+z*math.cos(angle)))
    f=[]
    for row in range(4):
        for col in range(2):
            a=row*3+col;f.append((a,a+3,a+4,a+1))
    m.mesh('Curled leaf',v,f,None,'green')

r=random.Random(99128)
m=make('LeafLitter',True,'Soil')
for i in range(30):leaf(m,(r.uniform(-.8,.8),r.uniform(.005,.025),r.uniform(-.7,.7)),r.uniform(.15,.32),r.uniform(.035,.075),r.random()*math.tau)
export(m,True)
m=make('MossCushion',True,'ForestFloor')
for i in range(12):
    a=i*2.399;x=math.cos(a)*r.uniform(.15,.65);z=math.sin(a)*r.uniform(.15,.6)
    m.ball('Interlocking moss mound',(x,.025,z),(r.uniform(.18,.34),r.uniform(.035,.09),r.uniform(.16,.3)),None,'green',12,5)
export(m,True)
m=make('RootTangle',True)
for i in range(7):
    a=i*2.399
    path=[(math.sin(a+t*.3)*t*.34,.045+math.sin(t*.9)*.025,math.cos(a+t*.25)*t*.34) for t in range(5)]
    m.tube('Exposed curving root',path,[.08,.065,.045,.028,.006],None,'tissue',7)
export(m,True)
m=make('Bracken',True,'ForestFloor')
for frond in range(9):
    a=frond*2.399;length=r.uniform(.6,.95)
    path=[(math.sin(a)*t*length,.09+math.sin(t*math.pi*.85)*.55,math.cos(a)*t*length) for t in (0,.2,.4,.6,.8,1)]
    m.tube('Arched fern rachis',path,[.01]*6,None,'green',5)
    for row in range(1,11):
        t=row/11;c=(math.sin(a)*t*length,.09+math.sin(t*math.pi*.85)*.55,math.cos(a)*t*length)
        for side in (-1,1):leaf(m,c,(1-t)*.3+.035,(1-t)*.035+.007,a+side*1.15,-.02)
export(m,True)
m=make('HollowLog',True)
v=[];n=18
for x,rad in ((-1.7,.36),(1.7,.30),(-1.7,.23),(1.7,.19)):
    for i in range(n):
        a=i/n*math.tau;v.append((x,.33+math.cos(a)*rad,math.sin(a)*rad*(1+.06*math.sin(i*3))))
f=[]
for i in range(n):
    j=(i+1)%n
    f.extend(((i,j,n+j,n+i),(2*n+i,3*n+i,3*n+j,2*n+j),(i,2*n+i,2*n+j,j),(n+i,n+j,3*n+j,3*n+i)))
m.mesh('Hollow bark and exposed end grain',v,f,None,'tissue')
for i in range(4):m.tube('Snapped branch',[(r.uniform(-1,1),.45,0),(r.uniform(-1,1),.7,r.uniform(.2,.5))],[.09,.025],None,'tissue',7)
export(m,True)

m=make('FactoryServiceWing')
m.box('Concrete plinth',(0,.12,0),(6.6,.35,4.7),None,'rubber')
m.box('Service shed',(0,1.8,0),(6,3.5,4),None,'armor',.07)
m.box('Standing seam roof',(0,3.7,0),(6.5,.23,4.5),None,'steel')
for x in (-2.2,0,2.2):
    m.box('Recessed shutter',(x,1.65,2.02),(1.45,2.3,.08),None,'rubber')
    for y in (.7,1,1.3,1.6,1.9,2.2,2.5):m.box('Shutter rib',(x,y,2.08),(1.42,.045,.035),None,'steel',.008)
for x in (-3,3):
    for z in (-1.9,-.6,.6,1.9):m.box('Wall upright',(x,1.8,z),(.14,3.6,.15),None,'steel')
for z in (-1.6,-.8,0,.8,1.6):m.box('Roof channel',(0,3.85,z),(6.4,.07,.055),None,'steel',.008)
export(m)
m=make('FactoryPipeRack')
for x in (-2.6,2.6):
    for z in (-.7,.7):m.box('Pipe rack upright',(x,1.6,z),(.16,3.2,.16),None,'steel')
    m.box('Pipe rack crossbar',(x,3.05,0),(.22,.18,1.9),None,'ochre')
for z in (-.5,0,.5):
    m.tube('Elbow service pipe',[(-3.4,.2,z),(-3.4,2.55,z),(-3.1,2.85,z),(2.8,2.85,z),(3.15,2.55,z),(3.15,.2,z)],
        [.12]*6,None,'steel',12)
    for x in (-2.5,0,2.5):m.tube('Pipe flange',[(x-.06,2.85,z),(x+.06,2.85,z)],[.17,.17],None,'rubber',12)
export(m)
m=make('FactoryBarrier')
for side in (-1,1):
    m.box('Gate pier',(side*2.55,1.25,0),(.4,2.5,.45),None,'armor')
    m.box('Perimeter wall',(side*3.4,.9,0),(1.3,1.8,.3),None,'armor')
    m.box('Warning paint',(side*3.4,1.75,.17),(1.2,.15,.035),None,'ochre')
for y in (1.6,2.15):m.tube('Open overhead conduit',[(-2.5,y,0),(-2.5,2.7,0),(2.5,2.7,0),(2.5,y,0)],[.035]*4,None,'steel',6)
export(m)
m=make('LoadingCrates')
for x,z,s in ((-.8,0,1.1),(.5,.2,.85),(.4,-.9,.7)):
    m.box('Shipping case',(x,s*.5,z),(s,s,s),None,'armor',.04)
    for side in (-1,1):m.box('Case reinforcement',(x+side*s*.35,s*.5,z),(s*.07,s*1.03,s*1.03),None,'steel',.012)
export(m)
m=make('NestRibArch')
for side in (-1,1):
    m.tube('Chitin arch rib',[(side*2.4,0,0),(side*2.2,1.4,0),(side*1.45,2.8,0),(side*.2,3.4,0)],
        [.42,.31,.23,.045],None,'tissue',12)
    for h in (1,1.6,2.2):m.ball('Calcified ridge',(side*(2.5-h*.22),h,0),(.26,.17,.4),None,'green',12,6)
export(m)
m=make('NestEggBed')
for i in range(16):
    a=i*2.399;d=r.uniform(.25,1.6);x=math.sin(a)*d;z=math.cos(a)*d
    m.ball('Layered egg membrane',(x,.35,z),(.3,r.uniform(.35,.65),.27),None,'green',16,9)
    m.tube('Feeding tendril',[(0,.03,0),(x*.5,.05,z*.5),(x,.15,z)],[.055,.04,.025],None,'tissue',6)
export(m)
m=make('NestVeinMat')
for i in range(10):
    a=i*2.399
    m.tube('Organic surface vein',[(0,.04,0),(math.sin(a)*1.1,.08,math.cos(a)*1.1),(math.sin(a+.4)*2.3,.01,math.cos(a+.4)*2.3)],
        [.15,.085,.008],None,'tissue',7)
export(m)
for name,organic in (('FactoryRubble',False),('NestCollapse',True)):
    m=make(name)
    for i in range(45):
        x=r.uniform(-4 if not organic else -2.2,4 if not organic else 2.2);z=r.uniform(-3,3)
        if organic:m.ball('Collapsed shell',(x,.14,z),(r.uniform(.2,.65),r.uniform(.12,.4),r.uniform(.2,.6)),None,'tissue',10,5)
        else:
            o=m.box('Broken masonry and plate',(x,r.uniform(.1,.7),z),(r.uniform(.3,1.6),r.uniform(.15,.4),r.uniform(.4,1.4)),None,'rubber' if i%3==0 else 'armor')
            o.rotation_euler=(r.uniform(-.4,.4),r.uniform(-.4,.4),r.uniform(-1,1))
    export(m)
(root/'Art/FieldRefinement/FieldKit.asset.json').write_text(json.dumps(report,indent=2),encoding='utf8')
