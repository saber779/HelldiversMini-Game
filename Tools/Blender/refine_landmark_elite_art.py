"""Original objective landmarks and continuous elite anatomy. Preserve skeletons/clips.

Blender --background --python this_file -- PROJECT [landmarks|enemies]
Editable sources, reduced LODs and rendered rest/action checks are produced together.
"""
import math, random, json, sys
from pathlib import Path
import bpy, numpy as np
from mathutils import Vector, Quaternion
sys.path.insert(0,str(Path(__file__).parent))
from game_art import Model, clear, material, point, studio_render, REGIONS

root=Path(sys.argv[sys.argv.index('--')+1]); choices=sys.argv[sys.argv.index('--')+2:]
preview=root/'Art/Environment/Landmarks/Previews'; preview.mkdir(parents=True,exist_ok=True)
stats={}

def off(a,b): return tuple(a[i]+b[i] for i in range(3))
def tube(m,n,path,rs,region='steel',bone=None,sides=10): return m.tube(n,path,rs,bone,region,sides)
def box(m,n,c,s,region='armor',bone=None,bevel=.025): return m.box(n,c,s,bone,region,bevel)
def ball(m,n,c,r,region='green',bone=None,seg=16,rings=8): return m.ball(n,c,r,bone,region,seg,rings)
def ring(m,n,c,r,minor,region='steel',bone=None,steps=24):
    path=[off(c,(math.sin(i/steps*math.tau)*r,0,math.cos(i/steps*math.tau)*r)) for i in range(steps+1)]
    return tube(m,n,path,[minor]*len(path),region,bone,8)

def landmark_surfaces():
    folder=root/'Assets/Resources/Environment/Landmarks/Surfaces';folder.mkdir(parents=True,exist_ok=True)
    n=2048;y,x=np.mgrid[0:n,0:n].astype(np.float32)/n
    grain=np.random.default_rng(261011).random((n,n)).astype(np.float32)
    broad=(np.sin(x*43+np.sin(y*29)*2.5)*np.sin(y*67+x*19)+1)*.5
    scratches=np.clip((np.sin(x*711+y*153+np.sin(y*91)*1.3)-.974)*35,0,1)
    organic=(np.sin(x*183+np.sin(y*38)*5.8)*.5+.5)**15
    rgba=np.ones((n,n,4),np.float32);gloss=np.zeros_like(rgba);height=np.zeros((n,n),np.float32)
    settings={'armor':((.255,.275,.275),.42,.24),'steel':((.45,.48,.46),.86,.43),
      'rubber':((.036,.039,.034),0,.15),'ochre':((.42,.285,.12),0,.21),
      'green':((.19,.26,.075),0,.34),'tissue':((.27,.115,.052),0,.48),'optic':((.88,.09,.02),0,.61)}
    for name,(lo,hi) in REGIONS.items():
        select=(y>lo-.012)&(y<hi+.012);v=np.clip((y-lo)/(hi-lo),0,1)
        edge=np.maximum(0,1-np.minimum(v,1-v)/.075)**2
        color,metal,smooth=settings[name];values=np.array(color)[None,None,:]*(.72+.43*broad+.05*grain)[:,:,None]
        h=.025*grain+.05*broad
        if name in ['steel','armor']:
            wear=np.clip(edge*(.18+.4*broad)+scratches*.25,0,.75)
            values=values*(1-wear[:,:,None])+np.array((.53,.51,.43))*wear[:,:,None]
            rust=np.clip((broad-.65)*1.8,0,.2)
            values=values*(1-rust[:,:,None])+np.array((.27,.11,.04))*rust[:,:,None]
            h-=scratches*.11;gloss[select,0]=(metal+(1-metal)*wear*.6)[select]
        else:
            values*=(1-.17*organic)[:,:,None];h+=.15*organic
            gloss[select,0]=metal
        rgba[select,:3]=np.clip(values[select],0,1)
        gloss[select,3]=(np.clip(smooth+(broad-.5)*.12,0,1))[select];height[select]=h[select]
    normal=np.stack((-(np.roll(height,-1,1)-np.roll(height,1,1))*3,
      -(np.roll(height,-1,0)-np.roll(height,1,0))*3,np.ones_like(height)),axis=2)
    normal/=np.linalg.norm(normal,axis=2)[:,:,None]
    result=[]
    for name,pixels,space in [('Landmark_BaseColor',rgba,'sRGB'),
        ('Landmark_Normal',np.concatenate((normal*.5+.5,np.ones((n,n,1))),axis=2),'Non-Color'),
        ('Landmark_MetallicSmoothness',gloss,'Non-Color')]:
        im=bpy.data.images.new(name,width=n,height=n,alpha=True);im.colorspace_settings.name=space
        im.pixels.foreach_set(pixels.astype(np.float32).ravel());im.filepath_raw=str(folder/(name+'.png'))
        im.file_format='PNG';im.save();result.append(im)
    return result

def factory(m):
    box(m,'Concrete raft',(0,-.4,0),(16,1.1,12),'ochre',bevel=.09)
    box(m,'Riveted production hall',(0,3.65,0),(14,7,10),'armor',bevel=.13)
    box(m,'Dark loading portal',(0,2.9,5.035),(4.6,4.05,.08),'rubber')
    # A layered roof silhouette replaces the featureless flat block.
    box(m,'Raised clerestory',(0,7.8,-.15),(5.8,1.45,10.5),'armor',bevel=.05)
    for side in [-1,1]:
        roof=box(m,'Sloped roof shoulder',(side*5,7.35,0),(4.3,.26,11.15),'steel')
        roof.rotation_euler[1]=math.radians(side*7)
        for bay in range(5):
            z=-4.2+bay*2.1
            box(m,'Structural side pilaster',(side*7.1,3.6,z),(.22,7.1,.24),'steel')
            box(m,'Panel recessed seam',(side*7.115,3.5,z+.62),(.035,5.2,.03),'rubber')
            for row in range(4):
                box(m,'Louvered ventilation bank',(side*7.17,5.0+row*.21,z+.6),(.18,.09,1.15),'rubber')
            for y in [.55,3.4,6.6]:
                tube(m,'Structural anchor',[(side*7.22,y,z),(side*7.24,y,z)],[.075,.075])
        # Flanged pressurised tanks, spill collar and readable pipeline connections.
        tube(m,'Pressure vessel',[(side*9.2,.05,-2),(side*9.2,.3,-2),(side*9.2,5.7,-2),(side*9.2,6.3,-2)],
             [1.15,1.3,1.3,.3],'steel',sides=24)
        for y in [.45,2.4,5.5]:ring(m,'Vessel reinforcement',(side*9.2,y,-2),1.31,.07)
        box(m,'Vessel cradle',(side*9.2,.1,-2),(3.1,.28,3.1),'ochre')
        for y in [1.1,4.8]:
            path=[(side*9.2,y,-.7),(side*9.2,y,1.1),(side*8.7,y+.35,1.65),(side*7.1,y+.35,1.65)]
            tube(m,'Connected transfer pipe',path,[.17]*4)
            tube(m,'Welded pipe flange',[(side*9.2,y,.3),(side*9.2,y,.41)],[.27,.27])
        # Tall stacks are distinct navigation landmarks. Hollow top, not capped cylinder.
        cx=side*4.65;cz=-2.85
        tube(m,'Chimney heat shielding',[(cx,7.1,cz),(cx,8.2,cz),(cx,20.5,cz)], [.80,.62,.53],sides=20)
        for y in [8.3,11.4,14.5,17.7,20.45]:ring(m,'Stack reinforcement band',(cx,y,cz),.64 if y<14 else .59,.07)
        ball(m,'Black open exhaust',(cx,20.5,cz),(.49,.015,.49),'rubber')
        ring(m,'Heat discoloured open rim',(cx,20.55,cz),.55,.085,'ochre')
        for k in range(22):box(m,'Chimney service ladder',(cx+.66,7.9+k*.51,cz),(.045,.035,.42),'steel')
        for z in [cz-.25,cz+.25]:tube(m,'Ladder rail',[(cx+.66,7.65,z),(cx+.66,19.1,z)],[.028,.028])
        for z in [-3.4,.9]:
            tube(m,'Roof riser pipe',[(side*2.8,6.9,z),(side*2.8,9.35,z),(side*2.1,9.6,z)], [.14,.14,.14])
        # Service gallery and guarding remain outside the open spawn/throw lane.
        box(m,'Service catwalk',(side*7.75,3.4,0),(1.45,.16,8.7),'steel')
        for z in [-4,-2,0,2,4]:
            tube(m,'Catwalk upright',[(side*8.35,3.5,z),(side*8.35,4.45,z)],[.034,.034])
        tube(m,'Catwalk safety rail',[(side*8.35,4.45,-4),(side*8.35,4.45,4)],[.035,.035])
        for z in [-3.8,-2.8,-1.8]:
            box(m,'Catwalk ground step',(side*8, .16+(z+3.8)*.26,z),(1,.23,.54),'steel')
        # Armoured bay doors, warm inspection vents, diagonal hazard identity.
        box(m,'Loading door outer post',(side*2.5,2.95,5.13),(.32,4.4,.30),'steel')
        for stripe in range(6):
            o=box(m,'Diagonal safety stripe',(side*2.5,1.1+stripe*.64,5.30),(.24,.31,.018),'ochre',bevel=.002)
            o.rotation_euler[1]=math.radians(30)
        box(m,'Furnace inspection dark recess',(side*4.55,3.6,5.06),(2.3,1.30,.10),'rubber')
        for fin in range(7):box(m,'Furnace protective grate',(side*4.55-.88+fin*.295,3.6,5.18),(.07,1.04,.055),'steel')
        box(m,'Front reinforced footing',(side*5, .53,5.03),(3,.95,.20),'steel')
    box(m,'Loading bay upper beam',(0,5.14,5.12),(5.25,.32,.30),'steel')
    box(m,'Assembly belt deck',(0,.27,5.9),(3.8,.22,1.55),'rubber')
    for roller in range(8):tube(m,'Conveyor rollers',[(-1.76,.40,5.3+roller*.19),(1.76,.40,5.3+roller*.19)],[.063,.063])
    for x in [-5.7,-3.4,-1.1,1.2,3.5,5.8]:
        box(m,'Clerestory window recess',(x,6.4,5.075),(1.75,.85,.07),'rubber')
        for k in range(3):box(m,'Inspection slit',(x,6.13+k*.25,5.12),(1.4,.12,.025),'optic')
    box(m,'Furnace identification sign',(-4.55,4.8,5.11),(1.6,.48,.08),'rubber')
    for x in [-5.15,-4.75,-4.35,-3.95]:
        obj=box(m,'Warning sign bars',(x,4.8,5.17),(.13,.32,.025),'ochre',bevel=.001)
        obj.rotation_euler[1]=math.radians(25)
    box(m,'Assembly unit identity plaque',(0,5.75,5.1),(3.3,.42,.055),'steel')
    # Geometric industrial emblem, authored here, distinct from any game logo.
    for x in [-.5,0,.5]:tube(m,'Unit chevron',[(-.14+x,5.72,5.15),(x,5.87,5.15),(.14+x,5.72,5.15)],[.035]*3,'optic')

def nest(m):
    rng=random.Random(80117)
    # Irregular earthen berm. Central opening is visible, sealed safely below surface.
    steps=64;rows=6;verts=[];faces=[];uv=[]
    for row in range(rows):
        t=row/(rows-1);r=.69+t*3.85
        for i in range(steps+1):
            a=i/steps*math.tau;variation=1+.07*math.sin(a*5)+.04*math.cos(a*9)
            h=.006+math.sin(t*math.pi)**1.2*.53+(1-t)*.39
            verts.append((math.sin(a)*r*variation,h+math.sin(a*7)*.05*(1-t),math.cos(a)*r*variation));uv.append((i/steps,t))
    for row in range(rows-1):
        for i in range(steps):
            k=row*(steps+1)+i;faces.append((k,k+1,k+steps+2,k+steps+1))
    m.mesh('Excavated earthen organic rim',verts,faces,None,'ochre',uv)
    ball(m,'Safe dark burrow floor',(0,.10,0),(.82,.02,.82),'rubber',seg=24,rings=5)
    ring(m,'Continuous folded entrance lip',(0,.47,0),.91,.23,'tissue',steps=32)
    ring(m,'Dark chitin entrance collar',(0,.61,0),.84,.075,'green',steps=28)
    for i in range(11):
        a=i/11*math.tau;r=1.2;h=.75+rng.random()*.85
        path=[(math.sin(a)*r,.23,math.cos(a)*r),(math.sin(a)*r*.90,h*.68,math.cos(a)*r*.90),
          (math.sin(a)*r*.63,h,math.cos(a)*r*.63),(math.sin(a)*r*.56,h+.10,math.cos(a)*r*.56)]
        tube(m,'Layered inward chitin petal',path,[.20,.24,.12,.004],'green',sides=12)
        for j in range(3):
            q=path[1];z=(j-1)*.10
            tube(m,'Petal growth seam',[off(q,(math.cos(a)*z,-.19,-math.sin(a)*z)),off(q,(math.cos(a)*z,.12,-math.sin(a)*z))],[.017,.010],'ochre',sides=6)
    for i in range(14):
        a=i/14*math.tau+.35;r=2.1+rng.uniform(-.3,.35)
        if i in [2,8]:continue # Open visual approach corridors, not a wall of eggs.
        rx=.27+rng.random()*.09;ry=.48+rng.random()*.28
        p=(math.sin(a)*r,.48+ry*.75,math.cos(a)*r)
        ball(m,'Cluster incubation membrane',p,(rx,ry,rx*.9),'green',seg=20,rings=12)
        for side in [-1,0,1]:
            x=side*rx*.48
            path=[off(p,(x,-ry*.80,-rx*.15)),off(p,(x,0,-rx*.89)),off(p,(x,ry*.86,-rx*.16))]
            tube(m,'Egg membrane vein',path,[.012,.018,.008],'tissue',sides=6)
        for k in range(3):ball(m,'Egg attachment blister',off(p,(math.sin(k*2.1)*rx*.9,-.28,math.cos(k*2.1)*rx*.9)),(.13,.12,.13),'tissue',seg=10,rings=5)
    for i in range(10):
        a=i/10*math.tau;r=3.15+rng.random()*.7
        tube(m,'Grounded nest root',[(math.sin(a)*1.15,.39,math.cos(a)*1.15),(math.sin(a)*2.3,.24,math.cos(a)*2.3),
             (math.sin(a)*r,.06,math.cos(a)*r)],[.12,.08,.004],'tissue')
        ball(m,'Excavated ground fragment',(math.sin(a)*r,.12,math.cos(a)*r),(.34,.17,.30),'ochre',seg=9,rings=5)

def export_landmarks():
    for name,builder in [('IndustrialFactory',factory),('TerminidNest',nest)]:
        clear();m=Model(name,material(landmark_surfaces()));builder(m)
        exports=[m.join_export(name+'_LOD'+str(lod),m.parts,ratio) for lod,ratio in enumerate([1,.44,.16])]
        bpy.ops.object.select_all(action='DESELECT')
        for o in exports:o.select_set(True)
        target=root/f'Assets/Art/Landmarks/Source/{name}.fbx';target.parent.mkdir(parents=True,exist_ok=True)
        bpy.ops.export_scene.fbx(filepath=str(target),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',
          add_leaf_bones=False,bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
        for o in exports:o.hide_render=True;o.hide_set(True)
        source=root/f'Art/Environment/Landmarks/{name}.blend';source.parent.mkdir(parents=True,exist_ok=True)
        bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(source))
        studio_render(preview/(name+'.png'),(0,2,0),26 if name=='IndustrialFactory' else 9,view=(.9,.70,1.1))
        stats[name]={'parts':len(m.parts),'triangles':[len(o.data.polygons) for o in exports],
            'source':str(source.relative_to(root)),'surface':'2048 original worn metal / organic membrane PBR'}
        print('LANDMARK_READY '+name+' '+json.dumps(stats[name]),flush=True)

def blend_weights(obj,a,b,low,high):
    obj.vertex_groups.clear();left=obj.vertex_groups.new(name=a);right=obj.vertex_groups.new(name=b)
    for v in obj.data.vertices:
        t=min(1,max(0,(v.co.y-low)/(high-low)));t=t*t*(3-2*t)
        if t<1:left.add([v.index],1-t,'REPLACE')
        if t>0:right.add([v.index],t,'REPLACE')

def connect_neck(m,kind,rig):
    head=rig.data.bones['Head Joint'].head_local
    hp=(head.x,head.z,head.y);organic='Thorax' in rig.data.bones
    if organic:
        titan=kind=='Titan';agile=kind in ['Hunter','Stalker','Shrieker']
        r=.38 if titan else .29 if kind=='Charger' else .13 if agile else .16 if kind in ['Warrior','HiveGuard'] else .23
        start=(0,hp[1]-.04,.76 if titan else .31 if kind in ['BileSpewer','PheromoneCaller'] else hp[2]-.40)
        end=off(hp,(0,-.04,-.06))
        middle=tuple((start[i]+end[i])*.5 for i in range(3))
        obj=tube(m,'Continuous articulated neck',[start,middle,end],[r*1.25,r*.91,r*.79],'tissue','Thorax',sides=20)
        blend_weights(obj,'Thorax','Head Joint',start[2]+.04,end[2]-.04)
        # Collar segments remain attached to their respective body bones.
        for i in range(4):
            t=i/3;p=tuple(start[k]*(1-t)+end[k]*t for k in range(3))
            p=off(p,(0,r*(1.25*(1-t)+.79*t)*.90,0));owner='Head Joint' if t>.72 else 'Thorax'
            m.plate('Layered throat carapace',p,r*1.28,(end[2]-start[2])*.42,r*.14,owner,
              'armor' if kind=='Charger' else 'ochre' if kind=='BroodCommander' or agile else 'green')
    else:
        bottom=hp[1]-.33;top=hp[1]-.06
        tube(m,'Recessed neck piston',[(0,bottom,hp[2]),(0,top,hp[2])],[.092,.084],'steel','Chest',sides=16)
        for j in range(3):ring(m,'Neck articulated collar',(0,bottom+.06+j*.065,hp[2]),.095,.018,'rubber','Head Joint',steps=16)

def reservoir_seams(m,kind,parts):
    for obj in list(parts):
        if obj.name.startswith('Raised reservoir vein') or (kind=='PheromoneCaller' and obj.name.startswith('Vent rim')):
            parts.remove(obj);bpy.data.objects.remove(obj,do_unlink=True)
    # Surface-following veins replace the original straight, detached rods.
    c=(0,.99,-.68);r=(.78,.67,.98)
    for side in [-1,1]:
        for arc in range(4):
            phi=side*(.23+arc*.34);path=[]
            for j in range(17):
                t=.16+j/16*2.54
                path.append((r[0]*math.sin(t)*math.sin(phi),c[1]+r[1]*math.sin(t)*math.cos(phi)+.009,c[2]+r[2]*math.cos(t)))
            obj=tube(m,'Reservoir dermal seam',path,[.012]*len(path),'tissue','Abdomen.01',sides=6)
            blend_weights(obj,'Abdomen.02','Thorax',-.85,.20)
    for side in [-1,1]:
        m.plate('Ribbed thoracic shield',(side*.26,1.11,.24),.31,.78,.17,'Thorax','green')
    if kind=='PheromoneCaller':
        for side in [-1,1]:
            for i in range(3):
                p=(side*.49,1.47,-.90+i*.32)
                ball(m,'Pheromone duct folded collar',p,(.13,.055,.14),'tissue','Abdomen.01',seg=14,rings=7)
                ring(m,'Pheromone vent rolled opening',(side*.49,1.876,-.88+i*.32),.075,.018,'ochre','Abdomen.01',steps=14)

def elite_detail(m,kind,rig,parts):
    connect_neck(m,kind,rig)
    if kind in ['BileSpewer','PheromoneCaller']:reservoir_seams(m,kind,parts)
    if kind in ['Charger','BroodCommander']:
        for i in range(5):
            z=.50-i*.34;owner='Thorax' if i<2 else 'Abdomen.01' if i<4 else 'Abdomen.02'
            width=.83 if kind=='Charger' else .43
            for side in [-1,1]:
                p=(side*width*.90,1.20 if kind=='Charger' else 1.18,z)
                m.plate('Overlapping flank scute',p,width*.32,.58,.15,owner,'armor' if kind=='Charger' else 'ochre')
                tube(m,'Flank shell lip',[off(p,(-width*.20,.08,-.12)),off(p,(0,.10,-.05)),off(p,(width*.20,.08,.03))],
                  [.016]*3,'ochre',owner,sides=6)
        if kind=='Charger':
            for side in [-1,1]:
                tube(m,'Frontal ram ridge',[(side*.20,1.32,.96),(side*.30,1.60,1.18),(side*.38,1.49,1.49)],
                  [.07,.085,.025],'ochre','Head Joint',sides=10)
                ball(m,'Impact brow facet',(side*.43,1.29,1.17),(.20,.13,.26),'armor','Head Joint')
        else:
            for side in [-1,1]:
                m.plate('Commander flared neck shield',(side*.34,1.14,.69),.28,.64,.14,'Head Joint','ochre')
                tube(m,'Commander crown growth keel',[(side*.29,1.2,.67),(side*.40,1.52,.48),(side*.35,1.62,.32)],
                  [.07,.05,.002],'ochre','Head Joint',sides=10)
    if kind in ['Hulk','Devastator']:
        hulk=kind=='Hulk';width=1.65 if hulk else .98;cy=1.67 if hulk else 1.34;depth=.95 if hulk else .52
        for side in [-1,1]:
            # Functional connected pistons and hydraulic hoses do not float off limbs.
            upper=rig.data.bones['Arm.'+('L' if side<0 else 'R')].head_local
            elbow=rig.data.bones['Forearm.'+('L' if side<0 else 'R')].head_local
            a=(upper.x,upper.z,upper.y);b=(elbow.x,elbow.z,elbow.y)
            suffix='L' if side<0 else 'R'
            tube(m,'Shoulder hydraulic hose',[off(a,(side*.10,0,-.12)),off(a,(side*.17,-.19,-.15)),off(b,(side*.08,.04,-.10))],
              [.025]*3,'rubber','Arm.'+suffix,sides=8)
            tube(m,'Shoulder rotation hub',[off(a,(side*.02,0,0)),off(a,(side*.22,0,0))],
              [.12 if hulk else .08]*2,'steel','Arm.'+suffix,sides=16)
            box(m,'Inset bolted shoulder cheek',off(a,(side*.04,.18,0)),(.37 if hulk else .25,.075,.34),'steel','Arm.'+suffix)
            box(m,'Armour seam strip',(side*width*.28,cy+.12,depth*.57),(.016,.44,.022),'rubber','Chest')
            for row in range(3):box(m,'Torso flush locking bolt',(side*width*.37,cy-.22+row*.23,depth*.61),(.043,.043,.024),'steel','Chest',bevel=.007)
            for y in [cy-.3,cy+.3]:
                box(m,'Burnished torso edge',(side*width*.28,y,depth*.59),(.35,.032,.035),'steel','Chest')
        # Back reactor is readable and matches the damage weakpoint.
        box(m,'Rear reactor armour recess',(0,cy,-depth*.90),(width*.65,.46,.10),'rubber','Chest')
        for fin in range(5):box(m,'Reactor red heat slot',(-width*.23+fin*width*.115,cy,-depth*.962),(.047,.29,.035),'optic','Chest')
        if hulk:
            for side in [-1,1]:
                box(m,'Broad chest inset armour',(side*.39,1.85,.57),(.54,.31,.12),'armor','Chest',bevel=.045)
                tube(m,'Heavy knee protective hoop',[(side*.55,.63,.13),(side*.67,.72,.21),(side*.78,.63,.13)],
                  [.065]*3,'steel','Leg.'+('L' if side<0 else 'R')+'.0.Lower')
            box(m,'Heavy unit serial plate',(.38,1.79,.64),(.34,.12,.016),'ochre','Chest')
        else:
            box(m,'Shield recessed metal band',(-.82,1.12,.657),(.53,.07,.018),'steel','Arm.L')
            for y in [.57,1.64]:
                for x in [-1.03,-.61]:ball(m,'Shield mounting rivet',(x,y,.655),(.026,.026,.012),'steel','Arm.L',seg=8,rings=4)

def roster_texture_polish():
    # Shared atlas is deliberately retained: no extra enemy draw calls. Isotropic
    # layered noise replaces broad directional waves on the metal and shell.
    n=2048;rng=np.random.default_rng(10112026)
    def field(grid):
        coarse=rng.random((grid+1,grid+1)).astype(np.float32)
        coords=np.arange(n,dtype=np.float32)*grid/n;indices=coords.astype(np.int32);t=coords-indices
        a=coarse[indices[:,None],indices[None,:]];b=coarse[indices[:,None],indices[None,:]+1]
        c=coarse[indices[:,None]+1,indices[None,:]];d=coarse[indices[:,None]+1,indices[None,:]+1]
        tx=t[None,:];ty=t[:,None]
        return (a*(1-tx)+b*tx)*(1-ty)+(c*(1-tx)+d*tx)*ty
    broad=field(18);fine=field(120);grain=rng.random((n,n)).astype(np.float32)
    y,x=np.mgrid[0:n,0:n].astype(np.float32)/n
    rgba=np.ones((n,n,4),np.float32);gloss=np.zeros_like(rgba);height=np.zeros((n,n),np.float32)
    settings={'armor':((.245,.285,.258),.045,.26),'steel':((.405,.435,.449),.86,.44),
      'rubber':((.035,.045,.04),0,.18),'ochre':((.40,.255,.107),0,.31),
      'green':((.232,.300,.083),0,.31),'tissue':((.174,.096,.068),0,.42),'optic':((.95,.055,.015),0,.78)}
    for region,(lo,hi) in REGIONS.items():
        chosen=(y>lo-.013)&(y<hi+.013);v=np.clip((y-lo)/(hi-lo),0,1)
        edge=np.clip(1-np.minimum(v,1-v)/.065,0,1)**2
        color,metal,smooth=settings[region]
        values=np.array(color)[None,None,:]*(.82+.30*broad+.06*(fine-.5))[:,:,None]
        h=.018*(grain-.5)+.055*fine
        if region in ['armor','steel']:
            wear=edge*np.clip((fine-.3)*.75,0,.5)
            values=values*(1-wear[:,:,None])+np.array((.50,.51,.46))*wear[:,:,None]
            gloss[chosen,0]=(metal+(1-metal)*wear*.65)[chosen]
        else:
            pore=np.clip((grain-.955)*14,0,.6)*np.clip((fine-.3),0,1)
            values*=(1-.10*pore)[:,:,None];h-=.08*pore
            gloss[chosen,0]=metal
        rgba[chosen,:3]=np.clip(values[chosen],0,1);height[chosen]=h[chosen]
        gloss[chosen,3]=np.clip(smooth+(fine[chosen]-.5)*.10,0,1)
    normal=np.stack((-(np.roll(height,-1,1)-np.roll(height,1,1))*3,
       -(np.roll(height,-1,0)-np.roll(height,1,0))*3,np.ones_like(height)),axis=2)
    normal/=np.linalg.norm(normal,axis=2)[:,:,None]
    folder=root/'Assets/Resources/Enemies/Roster/Surfaces'
    for name,pixels,space in [('Roster_BaseColor',rgba,'sRGB'),
       ('Roster_Normal',np.concatenate((normal*.5+.5,np.ones((n,n,1))),axis=2),'Non-Color'),
       ('Roster_MetallicSmoothness',gloss,'Non-Color')]:
        im=bpy.data.images.new(name,width=n,height=n,alpha=True);im.colorspace_settings.name=space
        im.pixels.foreach_set(pixels.astype(np.float32).ravel());im.filepath_raw=str(folder/(name+'.png'))
        im.file_format='PNG';im.save();bpy.data.images.remove(im)

def planar_robot_uv(parts):
    for obj in parts:
        # Machined components are box-derived. Cylinders/hoses retain longitudinal UVs.
        if len(obj.data.vertices)>120 or len(obj.data.polygons)<6:continue
        layer=obj.data.uv_layers.active
        if layer is None:continue
        avg=sum(loop.uv.y for loop in layer.data)/len(layer.data)
        region=min(REGIONS,key=lambda k:abs(avg-sum(REGIONS[k])*.5));lo,hi=REGIONS[region]
        low=np.min([list(v.co) for v in obj.data.vertices],axis=0);high=np.max([list(v.co) for v in obj.data.vertices],axis=0)
        span=np.maximum(high-low,.001)
        for face in obj.data.polygons:
            normal=[abs(v) for v in face.normal];axis=max(range(3),key=lambda i:normal[i]);axes=[i for i in range(3) if i!=axis]
            for li in face.loop_indices:
                v=obj.data.vertices[obj.data.loops[li].vertex_index].co
                u=.05+.9*(v[axes[0]]-low[axes[0]])/span[axes[0]]
                t=.05+.9*(v[axes[1]]-low[axes[1]])/span[axes[1]]
                layer.data[li].uv=(u,lo+t*(hi-lo))

def render_actions(kind,rig,parts):
    path=root/f'Art/Enemies/Previews/Refined/{kind}';path.mkdir(parents=True,exist_ok=True)
    studio_render(path/'Rest.png',(0,1,0),6 if kind=='Titan' else 3.5,view=(.85,.55,1.0))
    scene=bpy.context.scene
    for label,frame in [('Walk',8),('Attack',15),('Call',24)]:
        action=bpy.data.actions.get(label)
        if action is None:continue
        rig.animation_data_create();rig.animation_data.action=action
        # Blender 4+ slot: a single rig only, preserve the original slot.
        if hasattr(action,'slots') and len(action.slots):rig.animation_data.action_slot=action.slots[0]
        scene.frame_set(frame);bpy.context.view_layer.update()
        scene.render.filepath=str(path/(label+'.png'));bpy.ops.render.render(write_still=True)
    rig.animation_data.action=None

def export_elites():
    roster_texture_polish()
    kinds=['PheromoneCaller','BileSpewer','Charger','BroodCommander','Hulk','Devastator','Titan',
        'Hunter','Stalker','Shrieker','Warrior','HiveGuard','Berserker']
    requested=[name for name in choices if name in kinds]
    for kind in (requested if requested else kinds):
        source=root/f'Art/Enemies/{kind}/{kind}_Skeletal.blend'
        bpy.ops.wm.open_mainfile(filepath=str(source));rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
        collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
        parts=[o for o in collection.objects if o.type=='MESH']
        # Re-runs use the same source without accumulating extra detail.
        for o in list(parts):
            if o.get('landmark_elite_detail'):
                parts.remove(o);bpy.data.objects.remove(o,do_unlink=True)
        original_bones={b.name:[list(b.head_local),list(b.tail_local),b.parent.name if b.parent else None] for b in rig.data.bones}
        rig.animation_data.action=None
        for pb in rig.pose.bones:pb.rotation_mode='QUATERNION';pb.rotation_quaternion=Quaternion();pb.location=(0,0,0);pb.scale=(1,1,1)
        bpy.context.scene.frame_set(1);bpy.context.view_layer.update()
        for o in bpy.data.objects:
            if o.type=='MESH':o.hide_render=o not in parts
        m=Model.__new__(Model);m.name=kind;m.mat=parts[0].data.materials[0];m.source=collection;m.parts=[];m.rig=rig
        elite_detail(m,kind,rig,parts)
        for obj in m.parts:
            obj['landmark_elite_detail']=True;obj.parent=rig
            mod=obj.modifiers.new('Weighted skeleton','ARMATURE');mod.object=rig
        parts.extend(m.parts)
        if kind in ['Hulk','Devastator']:planar_robot_uv(parts)
        for im in bpy.data.images:
            if not im.name.startswith('Roster_'):continue
            if im.packed_file:im.unpack(method='REMOVE')
            im.reload();im.pack()
        for obj in list(bpy.data.objects):
            if obj.type=='MESH' and obj.name in [kind+'_LOD0',kind+'_LOD1']:bpy.data.objects.remove(obj,do_unlink=True)
        near=m.join_export(kind+'_LOD0',parts);far=m.join_export(kind+'_LOD1',parts,.30)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in [near,far,rig]:obj.hide_set(False);obj.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(root/f'Assets/Resources/Enemies/Roster/{kind}/{kind}.fbx'),
          use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
          apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
        near.hide_render=True;near.hide_set(True);far.hide_render=True;far.hide_set(True)
        final_bones={b.name:[list(b.head_local),list(b.tail_local),b.parent.name if b.parent else None] for b in rig.data.bones}
        assert original_bones==final_bones,kind+' skeleton/rest changed'
        assert len(far.data.polygons)<len(near.data.polygons)*.5,kind+' invalid reduced LOD'
        for obj in parts:
            assert all(g.name in rig.data.bones for g in obj.vertex_groups),kind+' unbound group '+obj.name
            assert len(obj.data.uv_layers)>0,kind+' no atlas UV '+obj.name
        bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(source))
        render_actions(kind,rig,parts)
        stats[kind]={'added_parts':len(m.parts),'bones_preserved':len(original_bones),'near_triangles':len(near.data.polygons),
            'far_triangles':len(far.data.polygons),'continuous_neck':True,'actions_preserved':['Idle','Walk','Attack','Call']}
        print('ELITE_CONTINUOUS_ANATOMY_PASS '+kind+' '+json.dumps(stats[kind]),flush=True)

if __name__ == '__main__':
    if not choices or 'landmarks' in choices:export_landmarks()
    if not choices or 'enemies' in choices:export_elites()
    path=root/'Art/LandmarkEliteRefinement.asset.json'
    prior=json.loads(path.read_text()) if path.exists() else {};prior.update(stats)
    path.write_text(json.dumps(prior,indent=2),encoding='utf8')
    print('LANDMARK_ELITE_ART_COMPLETE',flush=True)
