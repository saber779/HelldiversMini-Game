"""Refine current enemy skins and player PBR without changing rigs or animations.

Blender --background --python Tools/Blender/refine_character_surfaces.py -- PROJECT
First-run baselines make repeated exports deterministic rather than cumulative.
"""
import bpy,sys,math,json,shutil
import numpy as np
from pathlib import Path
from mathutils import Vector,Quaternion
sys.path.insert(0,str(Path(__file__).parent))
from game_art import Model,REGIONS

root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
art=root/'Art/CharacterRefinement';art.mkdir(parents=True,exist_ok=True)
baseline=art/'Baselines';baseline.mkdir(exist_ok=True)
bugs=['Warrior','Charger','Hunter','BileSpewer','Titan','HiveGuard','BroodCommander','Stalker','Shrieker','PheromoneCaller']
robots=['Trooper','Berserker','Devastator','ScoutStrider','Hulk','RocketTrooper','RocketDevastator','AnnihilatorTank','Gunship']
report={}

def save_image(path,data,color=False):
    h,w=data.shape[:2];image=bpy.data.images.new(path.stem,width=w,height=h,alpha=True)
    image.colorspace_settings.name='sRGB' if color else 'Non-Color'
    image.pixels.foreach_set(data.astype(np.float32).ravel());image.filepath_raw=str(path);image.file_format='PNG';image.save()
    bpy.data.images.remove(image)

def normal_map(height,strength=1):
    dx=(np.roll(height,-1,1)-np.roll(height,1,1))*strength
    dy=(np.roll(height,-1,0)-np.roll(height,1,0))*strength
    normals=np.stack((-dx,-dy,np.ones_like(dx)),axis=2);normals/=np.linalg.norm(normals,axis=2)[:,:,None]
    return np.concatenate((normals*.5+.5,np.ones((*height.shape,1))),axis=2)

def noise(n,grid,seed):
    rng=np.random.default_rng(seed);v=rng.random((grid+2,grid+2)).astype(np.float32)
    p=np.arange(n,dtype=np.float32)*grid/n;index=p.astype(int);t=p-index;t=t*t*(3-2*t)
    a=v[index[:,None],index[None,:]];b=v[index[:,None],index[None,:]+1]
    c=v[index[:,None]+1,index[None,:]];d=v[index[:,None]+1,index[None,:]+1]
    return (a*(1-t[None,:])+b*t[None,:])*(1-t[:,None])+(c*(1-t[None,:])+d*t[None,:])*t[:,None]

def roster_maps():
    n=2048;y,x=np.mgrid[0:n,0:n].astype(np.float32)/n
    broad=noise(n,14,27);grain=noise(n,260,28);fine=noise(n,680,29)
    color=np.ones((n,n,4),np.float32);mask=np.zeros_like(color);height=np.zeros((n,n),np.float32);ao=np.ones_like(color)
    settings={'armor':((.20,.23,.22),.06,.19),'steel':((.32,.35,.36),.83,.38),
        'rubber':((.027,.032,.029),0,.12),'ochre':((.31,.235,.135),0,.22),
        'green':((.17,.205,.11),0,.23),'tissue':((.13,.075,.065),0,.43),'optic':((.9,.055,.012),0,.72)}
    for name,(lo,hi) in REGIONS.items():
        select=(y>lo-.012)&(y<hi+.012);v=np.clip((y-lo)/(hi-lo),0,1)
        edge=np.clip(1-np.minimum(v,1-v)/.065,0,1)
        rgb,metal,smooth=settings[name];shade=.76+.43*broad+.14*(grain-.5)
        values=np.array(rgb)[None,None,:]*shade[:,:,None];h=.028*(fine-.5);occ=np.ones((n,n),np.float32)
        if name in ('green','ochre','tissue'):
            # Uneven cuticle growth and recessed seams rather than uniform glossy spheres.
            cuticle=noise(n,92,32)
            ridge=np.exp(-np.abs(cuticle-.52)*135)
            breaks=np.clip((grain-.43)*3,0,1)
            grooves=ridge*(.3+.7*breaks)
            pores=np.clip((fine-.69)*3.8,0,1)
            h+=.18*grooves-.055*pores
            values*=(1-.19*grooves-.06*pores)[:,:,None]
            values+=np.array((.035,.029,.018))[None,None,:]*edge[:,:,None]
            occ=1-.15*grooves-.09*edge
            gloss=smooth+.18*(broad-.5)-.07*pores
        elif name in ('armor','steel'):
            scratch=(np.cos((x*170+y*51+noise(n,30,31)*.3)*math.tau)>.994)*np.clip((grain-.52)*3,0,1)
            chips=edge*np.clip((grain-.45)*1.8,0,.65)
            rust=np.clip((broad-.64)*2,0,.28)*(1-edge*.7)
            values=values*(1-chips[:,:,None])+np.array((.40,.41,.38))*chips[:,:,None]
            values=values*(1-rust[:,:,None])+np.array((.19,.075,.027))*rust[:,:,None]
            h-=.10*scratch+.025*chips;metal=metal+(1-metal)*chips*.65
            gloss=smooth+.17*(broad-.5)-.18*rust;occ=1-.12*edge
        else:gloss=np.full((n,n),smooth)
        color[select,:3]=np.clip(values[select],0,1);mask[select,0]=np.broadcast_to(metal,(n,n))[select]
        mask[select,3]=np.clip(gloss[select],.08,.8);height[select]=h[select];ao[select,:3]=occ[select,None]
    folder=root/'Assets/Resources/Enemies/Roster/Surfaces'
    save_image(folder/'Roster_BaseColor.png',color,True);save_image(folder/'Roster_Normal.png',normal_map(height,3.2))
    save_image(folder/'Roster_MetallicSmoothness.png',mask);save_image(folder/'Roster_Occlusion.png',ao)

def player_maps():
    source=root/'Assets/Resources/Player/TokaiTeio/textures';dest=root/'Assets/Resources/Player/TokaiTeio/refined'
    names={'body':'tex_bdy1003_00_diff','face':'tex_chr1003_00_face_diff','eye':'tex_chr1003_00_eye0',
        'hair':'tex_chr1003_00_hair_diff','tail':'tex_tail0001_00_1003_diff'}
    for key,name in names.items():
        im=bpy.data.images.load(str(source/(name+'.png')));w,h=im.size
        rgba=np.array(im.pixels[:],np.float32).reshape(h,w,4);rgb=rgba[:,:,:3];y,x=np.mgrid[0:h,0:w]
        luma=rgb.mean(axis=2);rough=np.full((h,w),.7,np.float32);metal=np.zeros_like(rough);height=np.zeros_like(rough)
        if key=='body':
            r,g,b=rgb[:,:,0],rgb[:,:,1],rgb[:,:,2]
            gold=(r>g*1.15)&(g>b*1.5)&(r>.3)&(b<.16)
            skin=(r>g*1.03)&(g>b*1.03)&(b>.14)&(r>.3)&(~gold)
            fabric=(~skin)&(~gold)
            weave=(np.sin(x*math.pi*.73)*np.sin(y*math.pi*.68))*.045
            folds=(np.sin(x*.047+np.sin(y*.031)*1.9)*.5+.5)**7*.022
            height=(weave+folds)*fabric;rough[fabric]=.78+.06*np.sin(x[fabric]*.015)
            rough[skin]=.61;rough[gold]=.35;metal[gold]=.5
            # Smooth leather and covered boots receive broader, quieter highlights.
            dark=(luma<.065)&fabric;rough[dark]=.54;height[dark]*=.25
        elif key in ('hair','tail'):
            rough[:]=.53;height=np.sin(x*.31+np.sin(y*.015)*1.2)*.035
        elif key=='eye':rough[:]=.15
        else:rough[:]=.72
        mask=np.stack((metal,np.zeros_like(rough),np.zeros_like(rough),1-rough),axis=2)
        save_image(dest/(key+'_Normal.png'),normal_map(height,2))
        save_image(dest/(key+'_MetallicSmoothness.png'),mask)
    # Refresh packed maps in the editable avatar without changing a vertex or weight.
    editable=root/'Art/Player/TokaiTeio_Refined.blend';bpy.ops.wm.open_mainfile(filepath=str(editable))
    for image in bpy.data.images:
        path=dest/Path(image.filepath).name
        if path.is_file():
            if image.packed_file:image.unpack(method='REMOVE')
            image.filepath=str(path);image.reload();image.pack()
    bpy.ops.wm.save_as_mainfile(filepath=str(editable))
    print('PLAYER_SURFACE_REFINEMENT_READY originalMeshAndWeights=PRESERVED maps=10',flush=True)

roster_maps();player_maps()
for kind in bugs+robots:
    source=root/f'Art/Enemies/{kind}/{kind}_Skeletal.blend';backup=baseline/(kind+'.blend')
    if not backup.exists():shutil.copy2(source,backup)
    bpy.ops.wm.open_mainfile(filepath=str(backup));rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
    collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
    parts=[o for o in collection.objects if o.type=='MESH'];rest={b.name:(list(b.head_local),list(b.tail_local)) for b in rig.data.bones}
    rig.animation_data.action=None
    for pb in rig.pose.bones:pb.rotation_quaternion=Quaternion();pb.location=(0,0,0);pb.scale=(1,1,1)
    bpy.context.scene.frame_set(1);bpy.context.view_layer.update();sculpted=0
    m=Model.__new__(Model);m.name=kind;m.parts=[];m.rig=rig;m.source=collection;m.mat=parts[0].data.materials[0]
    for obj in parts:
        name=obj.name.lower();vs=obj.data.vertices
        if kind in bugs and name.startswith('compound eye'):
            c=sum((v.co for v in vs),Vector())/len(vs)
            for v in vs:v.co=c+(v.co-c)*.72
            sculpted+=1
        elif kind in bugs and name.startswith('dorsal crest spine') and kind not in ('BroodCommander','Titan'):
            low=min(v.co.z for v in vs)
            for v in vs:v.co.z=low+(v.co.z-low)*.72
            sculpted+=1
        elif kind in bugs and any(s in name for s in ('dorsal plate','cranial armour','brow ridge','carapace','flank scute')):
            low=Vector(tuple(min(v.co[j] for v in vs) for j in range(3)));high=Vector(tuple(max(v.co[j] for v in vs) for j in range(3)))
            c=(low+high)*.5;span=high-low
            for v in vs:
                if 'cranial armour' in name:
                    front=(v.co.y-low.y)/max(span.y,.01)
                    # An insect's shield narrows towards the biting end; keep the neck overlap.
                    v.co.x=c.x+(v.co.x-c.x)*(1-.24*front)
                    v.co.z=c.z+(v.co.z-c.z)*(.74 if kind in ('Hunter','Stalker','Warrior') else .86)
                u=(v.co.x-c.x)/max(span.x*.5,.01);t=(v.co.y-low.y)/max(span.y,.01)
                # Flatten bulbous crowns; small nonuniform growth ridges break the toy silhouette.
                z=(v.co.z-low.z)/max(span.z,.01)
                v.co.z+=span.z*(.045*math.sin(t*19+abs(u)*2.3)*math.sin(math.pi*max(0,min(1,z)))
                    -.045*max(0,z-.6))
                v.co.x+=span.x*.014*math.sin(t*27+z*3)*abs(u)**3
            obj.data.update();sculpted+=1
            if 'cranial armour' in name and obj.vertex_groups:
                owner=obj.vertex_groups[0].name
                for side in (-1,1):
                    # Overlapping cheek scutes and a recessed sensory brow share the head bone.
                    for layer in range(3):
                        yy=c.z+span.z*(.03-layer*.055);zz=c.y+span.y*(.02+layer*.13)
                        m.plate('Overlapping cranial cheek scute',(c.x+side*span.x*(.32-layer*.025),yy,zz),span.x*.16,span.y*.34,span.z*.11,owner,'ochre')
            # Attached ventral lip follows the source plate, with the same rigid bone owner.
            if 'dorsal plate' in name and obj.vertex_groups:
                owner=obj.vertex_groups[0].name
                for side in (-1,1):
                    pts=[(c.x+side*span.x*(.32+i*.035),low.z+span.z*(.35-i*.07),c.y+span.y*(.22-i*.15)) for i in range(3)]
                    m.tube('Cuticle interlocking lateral lip',pts,[span.x*.028,span.x*.02,.002],owner,'ochre',7)
        elif kind in robots and name.startswith(('chamfered breastplate','hip armour','recessed skull','leg.')) and 'bearing' not in name:
            # Keep actuator and joint centres intact; add inset fasteners only to armour panels.
            if not any(s in name for s in ('armour','breastplate','skull')) or not obj.vertex_groups:continue
            owner=obj.vertex_groups[0].name
            low=Vector(tuple(min(v.co[j] for v in vs) for j in range(3)));high=Vector(tuple(max(v.co[j] for v in vs) for j in range(3)));span=high-low
            if span.x<.07 or span.z<.10:continue
            for side in (-1,1):
                c=(low+high)*.5;p=(c.x+side*span.x*.32,c.z+span.z*.25,high.y+.002)
                m.tube('Recessed panel fixing',[(p[0],p[1],p[2]),(p[0],p[1],p[2]+.008)],[.012,.012],owner,'rubber',8)
            sculpted+=1
    attached=len(m.parts)
    for obj in m.parts:
        obj.parent=rig;mod=obj.modifiers.new('Weighted skeleton','ARMATURE');mod.object=rig
    parts.extend(m.parts)
    for obj in list(bpy.data.objects):
        if obj.type=='MESH' and obj.name in (kind+'_LOD0',kind+'_LOD1'):bpy.data.objects.remove(obj,do_unlink=True)
    for im in bpy.data.images:
        if im.name.startswith('Roster_'):
            path=root/'Assets/Resources/Enemies/Roster/Surfaces'/Path(im.filepath).name
            if path.is_file():
                if im.packed_file:im.unpack(method='REMOVE')
                im.filepath=str(path);im.reload();im.pack()
    m.parts=parts;near=m.join_export(kind+'_LOD0',parts);far=m.join_export(kind+'_LOD1',parts,.26)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in (near,far,rig):obj.select_set(True)
    bpy.context.view_layer.objects.active=near
    bpy.ops.export_scene.fbx(filepath=str(root/f'Assets/Resources/Enemies/Roster/{kind}/{kind}.fbx'),use_selection=True,
        object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
    near.hide_render=True;near.hide_set(True);far.hide_render=True;far.hide_set(True)
    assert rest=={b.name:(list(b.head_local),list(b.tail_local)) for b in rig.data.bones},kind+' skeleton changed'
    if bpy.data.actions.get('Idle'):
        rig.animation_data.action=bpy.data.actions['Idle']
        if hasattr(rig.animation_data.action,'slots') and len(rig.animation_data.action.slots):rig.animation_data.action_slot=rig.animation_data.action.slots[0]
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(source))
    report[kind]={'sculptedParts':sculpted,'attachedDetails':attached,
        'nearTriangles':len(near.data.polygons),'farTriangles':len(far.data.polygons),'bonesPreserved':len(rest)}
    print('CHARACTER_REFINEMENT_READY '+kind+' '+json.dumps(report[kind]),flush=True)
(art/'Characters.asset.json').write_text(json.dumps(report,indent=2),encoding='utf8')
print('CHARACTER_REFINEMENT_COMPLETE enemies=19 playerMaps=10',flush=True)
