"""Original battlefield props with editable components, atlas UVs, and three static LODs."""
import bpy,math,random,sys,json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from game_art import Model,clear,material,point
from mathutils import Vector
root=Path(sys.argv[sys.argv.index('--')+1]); source=root/'Assets/Art/Battlefield/Source'; art=root/'Art/Environment/Battlefield'
surf=root/'Assets/Resources/Environment/Battlefield/Surfaces'; manifest={}

def off(p,d): return tuple(p[i]+d[i] for i in range(3))
def bolt(m,p,axis=(0,0,.04)):
    m.tube('Recessed fastener',[p,off(p,axis)],[.035,.035],None,'steel',8)
def box(m,name,p,s,region='armor',bevel=.035): return m.box(name,p,s,None,region,bevel)
def tube(m,name,path,radii,region='steel',sides=12): return m.tube(name,path,radii,None,region,sides)
def ball(m,name,p,r,region='green',seg=16,rings=8): return m.ball(name,p,r,None,region,seg,rings)
def ring(m,name,p,radius,minor,region='steel',steps=24):
    path=[off(p,(math.sin(i/steps*math.tau)*radius,0,math.cos(i/steps*math.tau)*radius)) for i in range(steps+1)]
    return tube(m,name,path,[minor]*(steps+1),region,8)
def beam(m,name,a,b,width,region='steel'):
    return tube(m,name,[a,b],[width,width],region,6)
def rotated(obj,angle): obj.rotation_euler[2]=math.radians(-angle)

names=['ChitinSpire','EggClutch','BileVent','RibFossil','RockArch','BasaltColumn','BurrowRim','ColonialRuin','BrokenAntenna',
       'SupplyCrate','FuelBarrels','SandbagWall','ConcreteBarrier','TankWreck','DropshipWreck','RadarMast','PipeManifold',
       'Generator','TrenchWall','SteelHedgehog','RuinedTower','CargoContainer']
for index,name in enumerate(names):
    clear(); images=tuple(bpy.data.images.load(str(surf/(f+'.png'))) for f in ['Battlefield_BaseColor','Battlefield_Normal','Battlefield_MetallicSmoothness'])
    m=Model(name,material(images)); rng=random.Random(181+index)
    if name=='ChitinSpire':
        for i in range(3):
            x=(i-1)*.82; h=[4.6,6.7,3.8][i]
            path=[(x,0,0),(x+.15,h*.27,.05),(x-.25,h*.62,.18),(x-.52,h*.9,.27),(x-.61,h,.39)]
            tube(m,'Weathered chitin fin',path,[.59,.52,.35,.14,.005],'green',16)
            for j in range(5):
                y=h*(.14+j*.13)
                tube(m,'Layered chitin ridge',[(x-.48,y,-.02),(x,y+.17,.45),(x+.35,y,.04)],[.055,.075,.045],'ochre',10)
        for i in range(8):
            a=i/8*math.tau; tube(m,'Ground root tendon',[(0,.2,0),(math.sin(a)*1.6,.14,math.cos(a)*1.6),(math.sin(a)*2,.015,math.cos(a)*2)],[.16,.08,.005],'tissue')
    elif name=='EggClutch':
        ball(m,'Folded organic bed',(0,.08,0),(1.55,.15,1.2),'tissue')
        for i in range(7):
            a=i*2.399; r=.25 if i==0 else .85; p=(math.sin(a)*r,.56+rng.random()*.14,math.cos(a)*r)
            ball(m,'Veined incubation sac',p,(.36,.62,.36),'green',20,12)
            for v in range(3):
                x=p[0]+(v-1)*.16
                tube(m,'Raised egg seam',[(x,.10,p[2]-.1),(x,p[1],p[2]-.31),(x,p[1]+.5,p[2]-.08)],[.018,.026,.01],'tissue',6)
    elif name=='BileVent':
        for i in range(6):
            a=i/6*math.tau; p=(math.sin(a)*.52,.48,math.cos(a)*.52)
            tube(m,'Vent fluted wall',[(p[0]*1.5,0,p[2]*1.5),p,(p[0]*.72,1.7,p[2]*.72)],[.33,.29,.15],'tissue',14)
        ring(m,'Open bile vent lip',(0,1.68,0),.36,.13,'green')
        ball(m,'Dark vent interior',(0,1.52,0),(.35,.025,.35),'rubber')
        for i in range(4): ball(m,'Bile blister',(math.sin(i)*.82,.2,math.cos(i)*.75),(.24,.22,.3),'green')
    elif name=='RibFossil':
        tube(m,'Exposed fossil spine',[(-3,.16,.15),(-1.5,.26,0),(0,.32,-.06),(1.5,.21,.07),(3.2,.13,.25)],[.18,.19,.2,.17,.07],'ochre')
        for i in range(8):
            x=-2.5+i*.7; h=1.3+math.sin(i/7*math.pi)*.8
            for side in [-1,1]: tube(m,'Weathered rib',[(x,.24,0),(x-.18,h*.72,side*.55),(x-.34,h,side*1.1),(x-.2,h*.65,side*1.65)],[.09,.1,.09,.015],'ochre',10)
    elif name=='RockArch':
        for side in [-1,1]:
            path=[(side*3.45,-.15,0),(side*3.35,1.6,.18),(side*2.65,3.7,.1),(side*1.55,5.1,-.1),(0,5.5,0)]
            tube(m,'Eroded stone arch buttress',path,[1.2,1.1,.85,.72,.64],'ochre',9)
        for i in range(7): ball(m,'Stratified arch fragments',(rng.uniform(-4.8,4.8),.15,rng.uniform(-1.5,1.5)),(.6,.35,.5),'ochre',9,5)
    elif name=='BasaltColumn':
        for i in range(7):
            a=i*2.399;r=0 if i==0 else 1.25;h=rng.uniform(2,5.5);p=(math.sin(a)*r,0,math.cos(a)*r)
            tube(m,'Fractured geological column',[p,off(p,(.08,h*.65,.06)),off(p,(.17,h,.15))],[.63,.61,.48],'ochre',6)
            for j in range(3): ring(m,'Sedimentary fracture',off(p,(.06,h*(j+1)/4,.05)),.615,.02,'tissue',12)
    elif name=='BurrowRim':
        for i in range(15):
            a=i/15*math.tau;r=1.45+rng.uniform(-.16,.16)
            ball(m,'Collapsed burrow edge',(math.sin(a)*r,.22,math.cos(a)*r),(.48,.3,.48),'ochre',10,6)
        ball(m,'Filled abandoned burrow',(0,.015,0),(1.22,.025,1.22),'tissue')
        for i in range(5): tube(m,'Abandoned chitin tendril',[(math.sin(i)*1.35,.18,math.cos(i)*1.35),(math.sin(i)*1.44,.6,math.cos(i)*1.44)],[.12,.008],'green',8)
    elif name=='ColonialRuin':
        box(m,'Broken concrete wall',(0,1.35,0),(5.6,2.7,.34),'ochre')
        box(m,'Remaining wall wing',(-2.65,1.8,1.4),(.32,3.6,3.1),'ochre')
        for i in range(5):
            h=2.2+rng.random()*1.5;box(m,'Shattered wall crown',(-2.1+i,2.7+h*.1,0),(.62,h*.2,.32),'ochre')
            beam(m,'Exposed reinforcing rod',(-2+i,2.5,0),(-2+i+.15,3.3+rng.random(),.05),.018)
        box(m,'Broken window sill',(-2.42,1.45,1.3),(.28,.13,1.15))
        for i in range(9): box(m,'Collapsed concrete block',(rng.uniform(-2.5,2.5),.08,rng.uniform(.4,2.8)),(.5,.18,.4),'ochre')
    elif name=='BrokenAntenna':
        box(m,'Electronics mounting',(0,.25,0),(1.1,.5,.95))
        tube(m,'Bent antenna mast',[(0,.4,0),(.05,2.2,0),(.45,3.1,.5),(1.8,3.55,.9)],[.09,.07,.06,.04])
        for i in range(4): beam(m,'Snapped receiving rod',(.4+i*.3,3.1+i*.1,.3),(.4+i*.3,3.1+i*.1,1.3),.023)
        box(m,'Broken battery',(1,.18,.6),(.8,.36,.5),'rubber')
    elif name=='SupplyCrate':
        box(m,'Weathered supply case',(0,.48,0),(1.4,.96,.94));box(m,'Hinged lid',(0,1,0),(1.46,.1,1))
        for x in [-.5,.5]:
            box(m,'Case reinforcement',(x,.5,-.49),(.085,.87,.05),'steel');box(m,'Lid latch',(x,.92,-.51),(.09,.13,.04),'ochre')
        box(m,'Recessed carrying handle',(0,.75,-.51),(.36,.06,.05),'rubber')
        for i in range(4): bolt(m,(-.54+i*.36,.19,-.48))
    elif name=='FuelBarrels':
        for x,z in [(-.6,0),(.55,.3),(0,-.75)]:
            tube(m,'Dented fuel drum',[(x,0,z),(x,.12,z),(x,.88,z),(x,1.18,z)],[.42,.44,.43,.4],'armor',20)
            for y in [.12,.58,1.05]: ring(m,'Drum rolled seam',(x,y,z),.433,.022)
            tube(m,'Filler cap',[(x+.18,1.18,z),(x+.18,1.22,z)],[.075,.075],'steel')
    elif name=='SandbagWall':
        for row in range(3):
            for i in range(6):
                p=(-2.0+i*.79+(row%2)*.2,.18+row*.33,0)
                ball(m,'Sagging packed sandbag',p,(.44,.22,.36),'ochre',12,7)
                tube(m,'Sack stitching',[off(p,(-.3,.14,-.17)),off(p,(0,.2,-.26)),off(p,(.3,.14,-.17))],[.012,.012,.012],'tissue',6)
    elif name=='ConcreteBarrier':
        vs=[(-2,0,-.55),(2,0,-.55),(2,0,.55),(-2,0,.55),(-2,1.3,-.26),(2,1.3,-.26),(2,1.3,.26),(-2,1.3,.26)]
        m.mesh('Sloped reinforced barrier',vs,[(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],None,'ochre')
        for i in range(7): rotated(box(m,'Faded hazard marking',(-1.65+i*.55,.85,-.344),(.16,.33,.015),'armor',.001),18)
        for x in [-1.4,1.4]: bolt(m,(x,1.32,0),(0,.04,0))
    elif name=='TankWreck':
        box(m,'Burnt armoured hull',(0,.75,0),(3.1,1.1,4.1),'armor',.12)
        for side in [-1,1]:
            box(m,'Broken track casing',(side*1.7,.55,0),(.64,.95,4.3),'rubber')
            for i in range(9):
                tube(m,'Exposed drive wheel',[(side*1.85,.52,-1.7+i*.43),(side*2.03,.52,-1.7+i*.43)],[.32,.32],'steel',12)
                box(m,'Ripped track shoe',(side*1.7,.99,-1.8+i*.43),(.69,.08,.24),'steel')
        box(m,'Collapsed turret',(.3,1.6,-.15),(1.9,.75,2.1),'armor',.1)
        tube(m,'Bent cannon',[(.4,1.75,.7),(.5,1.59,2.3),(.95,1.2,3.1)],[.12,.12,.08])
        box(m,'Open engine cavity',(0,1.315,-1.2),(1.8,.04,.85),'rubber')
        for i in range(7): box(m,'Engine grille',(-.72+i*.24,1.36,-1.2),(.08,.08,.81),'steel')
    elif name=='DropshipWreck':
        box(m,'Torn dropship central hull',(0,.8,0),(2.6,1.4,6.2),'armor',.15)
        box(m,'Smashed cockpit',(0,1.05,2.4),(2,1.2,1.25),'rubber')
        for side in [-1,1]:
            obj=box(m,'Broken wing',(side*2.5,.78,-.4),(3,.28,2.2));obj.rotation_euler[1]=math.radians(side*13)
            tube(m,'Turbine casing',[(side*3.1,.84,-1.4),(side*3.1,.84,.3)],[.64,.61],'steel',20)
            tube(m,'Turbine burnt bore',[(side*3.1,.84,.29),(side*3.1,.84,.36)],[.48,.48],'rubber',16)
            for i in range(6): box(m,'Ruptured fuselage ribs',(side*1.32,.8,-2.5+i*.72),(.09,1.1,.08),'steel')
        for i in range(4): box(m,'Fuselage hazard panel',(-.65+i*.44,1.52,1.8),(.18,.04,.3),'ochre')
    elif name=='RadarMast':
        box(m,'Communications pedestal',(0,.35,0),(2.2,.7,2.2),'ochre')
        for side in [-1,1]:
            for z in [-.6,.6]: beam(m,'Lattice tower column',(side*.6,.6,z),(side*.34,8.5,z*.6),.065)
        for j in range(7):
            y=.8+j;beam(m,'Lattice cross brace',(-.58,y,.6),(.58,y+1,.6),.028);beam(m,'Lattice cross brace',(.58,y,.6),(-.58,y+1,.6),.028)
        tube(m,'Dish spindle',[(0,8.2,0),(0,9,0)],[.18,.18]);
        for i in range(12):
            a=i/12*math.tau;beam(m,'Radar dish rib',(0,9,0),(math.sin(a)*1.45,9+math.cos(a)*1.45,.65),.04)
        path=[(math.sin(i/32*math.tau)*1.45,9+math.cos(i/32*math.tau)*1.45,.65) for i in range(33)]
        tube(m,'Dish perimeter',path,[.065]*33,'steel',8);beam(m,'Feed horn',(0,9,0),(0,9,1),.08)
        box(m,'Warning beacon',(0,10.55,0),(.15,.15,.15),'optic')
    elif name=='PipeManifold':
        for x in [-1.4,0,1.4]:
            tube(m,'Industrial elbow pipe',[(x,0,-1.2),(x,.35,-1.2),(x,1.7,-.95),(x,2,.0),(x,2.05,2.3)],[.2]*5)
            for z in [.3,1.9]:
                tube(m,'Flange collar',[(x,2.05,z),(x,2.05,z+.1)],[.29,.29])
                for i in range(6):
                    a=i/6*math.tau;bolt(m,(x+math.sin(a)*.24,2.05+math.cos(a)*.24,z-.03))
        for z in [0,1.5]: box(m,'Pipe support',(0,.75,z),(3.7,1.5,.22))
        ring(m,'Valve wheel',(0,2.5,.75),.33,.033,'optic')
    elif name=='Generator':
        box(m,'Reactor foundation',(0,.18,0),(3.6,.36,3),'ochre')
        box(m,'Ribbed generator housing',(0,1.05,0),(3,1.7,2.4));
        for i in range(12): box(m,'Heat exchanger fins',(-1.2+i*.22,1.08,1.25),(.07,1.3,.15),'steel')
        for x in [-1,1]: tube(m,'Exhaust riser',[(x,1.5,-.8),(x,3,-.8),(x,3.2,-.5)],[.12,.12,.1])
        box(m,'Inspection panel',(0,1.3,-1.24),(1,.65,.07),'rubber')
        for i in range(3): box(m,'Warning status lamp',(-.3+i*.3,1.38,-1.28),(.09,.08,.02),'optic')
    elif name=='TrenchWall':
        for side in [-1,1]:
            for i in range(5):
                box(m,'Corrugated earthwork facing',(side*2, .55,-2+i),( .13,1.1,.9),'armor')
                beam(m,'Earthwork support post',(side*1.88,0,-2+i),(side*1.88,1.3,-2+i),.065)
                ball(m,'Packed spoil bank',(side*2.6,.36,-2+i),(.85,.54,.78),'ochre',12,6)
        box(m,'Floor duckboard',(0,.04,0),(3.4,.08,4.7),'rubber')
        for i in range(13): box(m,'Separated floor plank',(0,.09,-2.2+i*.35),(3.2,.05,.22),'ochre')
    elif name=='SteelHedgehog':
        for axis in [(1,.85,0),(-1,.85,0),(0,.6,1)]:
            a=tuple(-v*.95+(.9 if i==1 else 0) for i,v in enumerate(axis));b=tuple(v*.95+(.9 if i==1 else 0) for i,v in enumerate(axis))
            beam(m,'Welded anti-vehicle beam',a,b,.13)
        for x in [-.13,.13]: bolt(m,(x,.92,.17))
    elif name=='RuinedTower':
        for x,z,h in [(-2,-1.8,12),(2,-1.8,10.3),(-2,1.8,8.1),(2,1.8,11.4)]:
            box(m,'Broken reinforced tower pillar',(x,h*.5,z),(.4,h,.4),'ochre')
        for y in [3,6,9]:
            box(m,'Broken upper floor',(0,y,-1.6),(4.5,.22,.8),'ochre')
            for x in [-2,2]: beam(m,'Diagonal tower brace',(x,y-2.8,-1.8),(x,y,1.8),.06)
        box(m,'Crumpled control cabin',(0,9.6,-1.4),(3.5,1.3,1))
        for i in range(3): box(m,'Dead observation window',(-1+i,9.65,-.87),(.65,.65,.04),'rubber')
    elif name=='CargoContainer':
        box(m,'Weathered container shell',(0,1.3,0),(5.8,2.6,2.5));
        for i in range(18):
            for side in [-1,1]: box(m,'Corrugated cargo wall',(-2.65+i*.31,1.3,side*1.27),(.055,2.25,.065),'steel')
        for z in [-.7,.7]: box(m,'Door locking bar',(2.94,1.35,z),(.07,2.3,.06),'steel')
        for x in [-2.6,2.6]:
            for z in [-1.1,1.1]: box(m,'Corner casting',(x,2.57,z),(.23,.12,.23),'steel')
    lods=[m.join_export(name+'_LOD'+str(i),m.parts,ratio) for i,ratio in enumerate([1,.42,.14])]
    bpy.ops.object.select_all(action='DESELECT')
    for obj in lods: obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(source/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS')
    for obj in lods: obj.hide_render=True;obj.hide_set(True)
    bpy.ops.wm.save_as_mainfile(filepath=str(art/(name+'.blend')))
    manifest[name]={'lodTriangles':[len(o.data.polygons) for o in lods],'editableParts':len(m.parts)}
    print('BATTLEFIELD_ASSET '+name+' '+json.dumps(manifest[name]),flush=True)
(art/'Battlefield.asset.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('BATTLEFIELD_BLENDER_COMPLETE models='+str(len(names)),flush=True)
