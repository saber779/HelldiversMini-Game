"""Preserve the supplied Tokai Teio meshes, refine joint weights and prepare PBR maps."""
import bpy, numpy as np, json, sys, math
from pathlib import Path
from mathutils import Vector
root=Path(sys.argv[sys.argv.index('--')+1])
out=root/'Assets/Resources/Player/TokaiTeio/refined'; out.mkdir(parents=True,exist_ok=True)
art=root/'Art/Player'; art.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(root/'Assets/Resources/Player/TokaiTeio/source/1003_Tokai Teio.fbx'))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
originals={o.name:len(o.data.vertices) for o in meshes}
adjusted=0
for obj in meshes:
    # Refine only joints already weighted to two adjacent bones; keep face, outfit,
    # hair and silhouette intact. Blend 8% with edge neighbours, never across seams.
    if not obj.name.startswith('mtl_bdy'): continue
    groups={g.index:g.name for g in obj.vertex_groups}
    relevant=('Arm_', 'Elbow_', 'Thigh_', 'Knee_', 'Wrist_')
    weights=[{g.group:g.weight for g in v.groups} for v in obj.data.vertices]
    neighbours=[set() for v in obj.data.vertices]
    for edge in obj.data.edges:
        a,b=edge.vertices; neighbours[a].add(b); neighbours[b].add(a)
    for v in obj.data.vertices:
        current=weights[v.index]
        if sum(1 for g,w in current.items() if groups[g].startswith(relevant) and w>.035)<2: continue
        same=[weights[n] for n in neighbours[v.index] if set(weights[n]).issubset(set(current))]
        if not same: continue
        result={g:.92*w+.08*sum(n.get(g,0) for n in same)/len(same) for g,w in current.items()}
        total=sum(result.values())
        for g,w in result.items(): obj.vertex_groups[g].add([v.index],w/total,'REPLACE')
        adjusted+=1

paths={'body':'tex_bdy1003_00_diff','eye':'tex_chr1003_00_eye0','face':'tex_chr1003_00_face_diff',
       'hair':'tex_chr1003_00_hair_diff','tail':'tex_tail0001_00_1003_diff'}
maps={}
for key,file in paths.items():
    tex=bpy.data.images.load(str(root/'Assets/Resources/Player/TokaiTeio/textures'/(file+'.png')),check_existing=True)
    w,h=tex.size; pixels=np.array(tex.pixels[:],dtype=np.float32).reshape(h,w,4)
    y,x=np.mgrid[0:h,0:w]; luma=pixels[:,:,:3].mean(axis=2)
    saturation=pixels[:,:,:3].max(axis=2)-pixels[:,:,:3].min(axis=2)
    # Fine cloth weave is restricted to the clothes atlas. Face and eyes stay smooth.
    rough=np.full((h,w),.72,dtype=np.float32)
    metallic=np.zeros((h,w),dtype=np.float32)
    if key=='body':
        gold=(pixels[:,:,0]>.5)&(pixels[:,:,1]>.24)&(pixels[:,:,2]<pixels[:,:,1]*.7)
        metallic[gold]=.32; rough[gold]=.38
        dark=(luma<.22); rough[dark]=.62
        height=(np.sin(x*math.pi*.5)*np.sin(y*math.pi*.5))*.035
        dx=np.roll(height,-1,1)-np.roll(height,1,1); dy=np.roll(height,-1,0)-np.roll(height,1,0)
    elif key in ('hair','tail'):
        rough[:]=.58
        height=np.sin(x*.42+np.sin(y*.023))*.02
        dx=np.roll(height,-1,1)-np.roll(height,1,1); dy=np.roll(height,-1,0)-np.roll(height,1,0)
    else:
        rough[:]=.24 if key=='eye' else .76
        dx=np.zeros((h,w)); dy=np.zeros((h,w))
    def save(name,array):
        image=bpy.data.images.new(name,width=w,height=h,alpha=True); image.colorspace_settings.name='Non-Color'
        image.pixels.foreach_set(array.astype(np.float32).flatten()); image.filepath_raw=str(out/(name+'.png'))
        image.file_format='PNG'; image.save(); return image
    mask=np.stack((metallic,np.zeros_like(rough),np.zeros_like(rough),1-rough),axis=2)
    normal=np.stack((-dx,-dy,np.ones_like(dx)),axis=2); normal/=np.linalg.norm(normal,axis=2)[:,:,None]
    normal=save(key+'_Normal',np.concatenate((normal*.5+.5,np.ones((h,w,1))),axis=2))
    gloss=save(key+'_MetallicSmoothness',mask)
    maps[key]=(tex,normal,gloss)

for mat in bpy.data.materials:
    key='body'
    for k in ('eye','face','hair','tail'):
        if k in mat.name: key=k
    if 'mayu' in mat.name: key='face'
    mat.use_nodes=True; nodes=mat.node_tree.nodes; links=mat.node_tree.links
    bsdf=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    for link in list(links):
        if link.to_node==bsdf: links.remove(link)
    tex,normal,gloss=maps[key]
    img=nodes.new('ShaderNodeTexImage'); img.image=tex; links.new(img.outputs['Color'],bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value=.58 if key=='hair' else .76
    if key in ('eye','hair','face'):
        links.new(img.outputs['Alpha'],bsdf.inputs['Alpha'])
        mat.surface_render_method='DITHERED'
    n=nodes.new('ShaderNodeTexImage'); n.image=normal
    nm=nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value=.35
    links.new(n.outputs['Color'],nm.inputs['Color']); links.new(nm.outputs['Normal'],bsdf.inputs['Normal'])

bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=str(out/'TokaiTeio_Refined.fbx'),use_selection=True,
    object_types={'MESH','ARMATURE'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,
    bake_anim=False,use_mesh_modifiers=True,apply_unit_scale=True,path_mode='RELATIVE')
# A separate working scale makes the editable source convenient in metres.
world_points=[o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
height=max(v.z for v in world_points)-min(v.z for v in world_points)
if height<.3: # Some FBX authoring tools leave the skeleton in Y-up object space.
    height=max(v.y for v in world_points)-min(v.y for v in world_points)
scale=1.78/max(.001,height)
helper=bpy.data.objects.new('Editable player scale (metres)',None); bpy.context.scene.collection.objects.link(helper)
for o in [o for o in bpy.context.scene.objects if o.parent is None and o!=helper]: o.parent=helper
helper.scale=(scale,scale,scale)
scene=bpy.context.scene; scene.unit_settings.system='METRIC'
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.shading.type='MATERIAL'
            area.spaces.active.region_3d.view_distance=2.6
            area.spaces.active.region_3d.view_location=(0,0,.9)
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active=rig
for image in bpy.data.images:
    replacement=root/'Assets/Resources/Player/TokaiTeio/textures'/Path(image.filepath).name
    if image.filepath and not Path(bpy.path.abspath(image.filepath)).exists() and replacement.exists():
        image.filepath=str(replacement); image.reload()
bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(art/'TokaiTeio_Refined.blend'))
(art/'Player.asset.json').write_text(json.dumps({'source':'User supplied Tokai Teio FBX','preserved_meshes':originals,
    'bones':len(rig.data.bones),'joint_vertices_refined':adjusted,'pbr_maps':list(paths),'height_metres':1.78},indent=2),encoding='utf-8')
print('PLAYER_REFINED_READY meshes=%d jointVertices=%d'%(len(meshes),adjusted))
