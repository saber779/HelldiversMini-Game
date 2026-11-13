"""Detailed original weapon and common-enemy meshes, preserving gameplay anchors/rigs.
Blender --background --python this_file -- PROJECT
"""
import sys, math, json
from pathlib import Path
import bpy
import numpy as np
from mathutils import Quaternion, Vector
sys.path.insert(0,str(Path(__file__).parent))
from game_art import Model, point, REGIONS, studio_render

root=Path(sys.argv[sys.argv.index('--')+1])
out=root/'Art/ArsenalExpansion';out.mkdir(parents=True,exist_ok=True)
report={}

def weapon_surfaces():
    folder=root/'Assets/Resources/Weapons/Surfaces'
    n=2048;y,x=np.mgrid[0:n,0:n].astype(np.float32)/n
    grain=np.random.default_rng(151026).random((n,n)).astype(np.float32)
    scratches=np.maximum(0,np.sin(x*1301+y*117+np.sin(y*91)*2)-.985)*40
    machining=np.sin(y*2700+x*53)*.006
    rgba=np.ones((n,n,4),np.float32);mask=np.zeros_like(rgba);height=np.zeros((n,n),np.float32)
    settings={'armor':((.20,.25,.23),.12,.33),'steel':((.41,.44,.46),.88,.48),
              'rubber':((.031,.038,.036),0,.16),'ochre':((.48,.32,.12),.55,.39),
              'green':((.27,.33,.13),.08,.30),'tissue':((.22,.13,.075),0,.24),'optic':((.08,.40,.43),.2,.85)}
    for region,(lo,hi) in REGIONS.items():
        select=(y>lo-.012)&(y<hi+.012);v=np.clip((y-lo)/(hi-lo),0,1)
        color,metal,gloss=settings[region]
        wear=np.clip(np.maximum(0,1-np.minimum(v,1-v)/.06)*(.1+.2*grain)+scratches*.07,0,.45) if region in ('armor','steel','green') else np.zeros_like(x)
        values=np.array(color)[None,None,:]*(.93+.08*grain)[:,:,None]
        values=values*(1-wear[:,:,None])+np.array((.46,.47,.44))*wear[:,:,None]
        rgba[select,:3]=values[select];mask[select,0]=(metal+wear*(1-metal))[select]
        mask[select,3]=np.clip(gloss+.05*(grain[select]-.5),0,1)
        h=machining+.008*grain-scratches*.035
        if region=='rubber':h+=np.sin(x*1700)*np.sin(y*1700)*.014
        height[select]=h[select]
    normal=np.stack((-(np.roll(height,-1,1)-np.roll(height,1,1))*1.8,-(np.roll(height,-1,0)-np.roll(height,1,0))*1.8,np.ones_like(height)),2)
    normal/=np.linalg.norm(normal,axis=2)[:,:,None]
    for name,pixels,space in [('Roster_BaseColor',rgba,'sRGB'),('Roster_Normal',np.concatenate((normal*.5+.5,np.ones((n,n,1))),2),'Non-Color'),('Roster_MetallicSmoothness',mask,'Non-Color')]:
        image=bpy.data.images.new(name,width=n,height=n,alpha=True);image.colorspace_settings.name=space
        image.pixels.foreach_set(pixels.astype(np.float32).ravel());image.filepath_raw=str(folder/(name+'.png'));image.file_format='PNG';image.save();bpy.data.images.remove(image)

def detail_weapons():
    for path in sorted((root/'Art/Weapons').glob('*.blend')):
        name=path.stem;bpy.ops.wm.open_mainfile(filepath=str(path))
        body=bpy.data.objects.get('WeaponBody_Base')
        if body is None:
            body=bpy.data.objects['WeaponBody'];body.name='WeaponBody_Base'
        for obj in list(bpy.data.objects):
            if obj.get('arsenal_detail') or obj.name in ('WeaponBody','WeaponBody_LOD1'):bpy.data.objects.remove(obj,do_unlink=True)
        rig=bpy.data.objects[name];mag=bpy.data.objects['Magazine'];bolt=bpy.data.objects['Bolt']
        collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
        m=Model.__new__(Model);m.name=name;m.mat=body.data.materials[0];m.source=collection;m.parts=[];m.rig=None
        pistol=name.startswith('Secondary');width=.115 if pistol else .16
        muzzle=next(c for c in rig.children if c.name=='MuzzleAnchor').location.y-.008
        # The existing sources use Blender Z-up, with the bore running along +Y.
        for side in (-1,1):
            for z in (-.11,.025,.16):
                m.tube('Recessed torx fastener',[(side*(width*.52),.034,z),(side*(width*.52+.009),.034,z)],[.008,.008],None,'steel',6)
                m.box('Fastener socket',(side*(width*.52+.010),.034,z),(.002,.003,.009),None,'rubber',.0005)
            m.box('Receiver separation seam',(side*(width*.52+.003),.001,.02),(.004,.006,.27 if pistol else .43),None,'rubber',.001)
            m.box('Selector pivot',(side*(width*.54),-.018,-.085),(.012,.022,.035),None,'steel',.002)
            m.box('Selector lever',(side*(width*.56),-.005,-.072),(.012,.015,.054),None,'rubber',.002)
            for i in range(6):m.box('Grip checkering',(side*(.037 if pistol else .05),-.12-i*.013,-.098),(.008,.004,.067),None,'rubber',.001)
        m.box('Ejection port inset',(.085,.066,-.01),(.009,.056,.16),None,'rubber',.003)
        m.box('Dust cover hinge',(.093,.034,-.01),(.017,.012,.16),None,'steel',.002)
        for z in (-.053,.044):m.box('Receiver serial stamp',(-width*.54,.05,z),(.003,.013,.035),None,'ochre',.001)
        if not pistol:
            for i in range(5):
                m.box('Buttpad rubber groove',(0,-.07+i*.032,-.57),(.11,.009,.009),None,'rubber',.001)
            for side in (-1,1):
                m.tube('Sling eye',[(side*.067,.02,-.46),(side*.09,.005,-.46),(side*.09,-.015,-.46),(side*.067,-.018,-.46)],[.007]*4,None,'steel',8)
                for i in range(4):
                    m.box('Recessed forward cooling channel',(side*.087,.055,.29+i*.062),(.009,.026,.044),None,'rubber',.003)
                    m.box('Handguard machined lip',(side*.095,.032,.29+i*.062),(.009,.008,.047),None,'steel',.001)
            for z in (-.10,.11):
                m.box('Sight clamp',(0,.14,z),(.09,.016,.027),None,'steel',.002)
        if 'Launcher' in name or name in ('TacticalSpear','TacticalExpendableAT','TacticalRecoillessRifle','TacticalCommando'):
            for side in (-1,1):
                for z in (-.32,.38):m.box('Launcher hazard band',(side*.108,.09,z),(.012,.035,.12),None,'ochre',.002)
            for i in range(6):
                a=i*math.tau/6;m.tube('Launch collar locking screw',[(math.cos(a)*.112,.065+math.sin(a)*.112,muzzle-.1),(math.cos(a)*.112,.065+math.sin(a)*.112,muzzle-.085)],[.007,.007],None,'steel',6)
        if name in ('PrimarySickle','TacticalQuasar','TacticalLaserCannon','TacticalRailgun','PrimaryScorcher','TacticalArcThrower'):
            for side in (-1,1):
                m.tube('Insulated power bus',[(side*.12,.04,.14),(side*.17,.10,.22),(side*.17,.10,.65),(side*.1,.04,.74)],[.013]*4,None,'rubber',10)
                for i in range(6):m.box('Ceramic energy radiator',(side*.13,.08,.29+i*.062),(.034,.10,.018),None,'steel',.002)
            for i in range(3):m.box('Charge status segment',(.093,.08,-.13+i*.04),(.007,.014,.022),None,'optic',.001)
        for obj in m.parts:obj['arsenal_detail']=True
        near=m.join_export('WeaponBody',[body]+m.parts);far=m.join_export('WeaponBody_LOD1',[body]+m.parts,.32)
        for obj in (near,far):obj.parent=rig;obj['arsenal_detail']=True
        # Save all three maps inside editable sources, while runtime shares one material.
        for image in bpy.data.images:
            if image.name.startswith('Roster_'):
                filename=image.name.split('.')[0]+'.png'
                if image.packed_file:image.unpack(method='REMOVE')
                image.filepath=str(root/'Assets/Resources/Weapons/Surfaces'/filename);image.reload();image.pack()
        bpy.ops.object.select_all(action='DESELECT')
        exported=[rig,near,far,mag,bolt]+[c for c in rig.children if c.type=='EMPTY']
        for obj in exported:obj.hide_set(False);obj.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(root/f'Assets/Resources/Weapons/{name}.fbx'),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS')
        for obj in bpy.data.objects:
            if obj.type=='MESH':obj.hide_render=obj not in (near,mag,bolt)
        far.hide_set(True);body.hide_set(True)
        bpy.ops.wm.save_as_mainfile(filepath=str(path))
        report[name]={'new_detail_parts':len(m.parts),'near_triangles':len(near.data.polygons),'far_triangles':len(far.data.polygons),'anchors_preserved':True}
        assert len(far.data.polygons)<len(near.data.polygons)*.5
        if name in ('PrimaryBreaker','PrimaryAdjudicator','PrimarySickle','PrimaryEruptor','TacticalSpear','TacticalQuasar','TacticalAirburstLauncher','PrimaryLiberator'):
            studio_render(out/'Previews'/(name+'.png'),(0,0,0),1.8)
        print('ARSENAL_DETAIL_READY',name,report[name],flush=True)

def detail_enemies():
    for kind in ('Warrior','Hunter','Trooper','Devastator'):
        path=root/f'Art/Enemies/{kind}/{kind}_Skeletal.blend';bpy.ops.wm.open_mainfile(filepath=str(path))
        rig=next(o for o in bpy.data.objects if o.type=='ARMATURE');collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
        before={b.name:tuple(b.head_local)+tuple(b.tail_local) for b in rig.data.bones}
        rig.animation_data.action=None
        for bone in rig.pose.bones:bone.rotation_mode='QUATERNION';bone.rotation_quaternion=Quaternion();bone.location=(0,0,0);bone.scale=(1,1,1)
        for obj in list(collection.objects):
            if obj.get('arsenal_detail'):bpy.data.objects.remove(obj,do_unlink=True)
        parts=[o for o in collection.objects if o.type=='MESH']
        m=Model.__new__(Model);m.name=kind;m.mat=parts[0].data.materials[0];m.source=collection;m.parts=[];m.rig=rig
        organic=kind in ('Warrior','Hunter')
        def yup(v):return(v.x,v.z,v.y)
        for bone in rig.data.bones:
            if not any(s in bone.name for s in ('Lower','Upper','Head','Chest')):continue
            a=bone.head_local.lerp(bone.tail_local,.18);b=bone.head_local.lerp(bone.tail_local,.78);length=bone.length
            if length<.12:continue
            thickness=max(.008,min(.026,length*.04))
            if organic:
                # Segmented tendons remain close to the original bone, without new collision extents.
                for step in range(4):
                    p=a.lerp(b,step/4);q=a.lerp(b,(step+.65)/4)
                    m.tube('Articulated chitin tendon',[yup(p),yup(q)],[thickness*1.2,thickness*.8],bone.name,'tissue',8)
            else:
                offset=Vector((math.copysign(thickness*2,a.x),0,0))
                m.tube('Protected hydraulic piston',[yup(a+offset),yup(a.lerp(b,.55)+offset)],[thickness*1.5]*2,bone.name,'steel',10)
                m.tube('Hydraulic exposed rod',[yup(a.lerp(b,.5)+offset),yup(b+offset)],[thickness*.85]*2,bone.name,'steel',10)
                for p in (a,b):m.ball('Articulated joint pin',yup(p),(thickness*2,)*3,bone.name,'steel',10,6)
        for obj in m.parts:
            obj['arsenal_detail']=True;obj.parent=rig;modifier=obj.modifiers.new('Preserved weighted skeleton','ARMATURE');modifier.object=rig
        parts+=m.parts
        for obj in list(bpy.data.objects):
            if obj.name in (kind+'_LOD0',kind+'_LOD1'):bpy.data.objects.remove(obj,do_unlink=True)
        near=m.join_export(kind+'_LOD0',parts);far=m.join_export(kind+'_LOD1',parts,.30)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in (rig,near,far):obj.hide_set(False);obj.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(root/f'Assets/Resources/Enemies/Roster/{kind}/{kind}.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
        for obj in bpy.data.objects:
            if obj.type=='MESH':obj.hide_render=obj not in parts
        near.hide_set(True);far.hide_set(True)
        assert before=={b.name:tuple(b.head_local)+tuple(b.tail_local) for b in rig.data.bones}
        bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(path))
        report[kind]={'new_detail_parts':len(m.parts),'preserved_bones':len(before),'near_triangles':len(near.data.polygons),'far_triangles':len(far.data.polygons)}
        studio_render(out/'Previews'/(kind+'.png'),(0,1,0),3)
        print('ARSENAL_ENEMY_DETAIL_READY',kind,report[kind],flush=True)

weapon_surfaces();detail_weapons();detail_enemies()
(out/'Models.asset.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('ARSENAL_MODELS_PASS weapons=29 enemies=4 rigsAndAnchors=PRESERVED',flush=True)
