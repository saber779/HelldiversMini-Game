"""Shared Blender geometry, UV atlas, weighted export and review rendering helpers."""
import bpy, bmesh, math, random, numpy as np
from pathlib import Path
from mathutils import Vector, Euler, Quaternion

REGIONS={'armor':(.04,.30),'steel':(.34,.43),'rubber':(.47,.55),'ochre':(.59,.70),
         'green':(.74,.82),'tissue':(.85,.90),'optic':(.935,.975)}
def point(p): return Vector((p[0],p[2],p[1]))
def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system='METRIC'
    bpy.context.scene.render.fps=60
def atlas(folder):
    folder.mkdir(parents=True,exist_ok=True)
    n=1024; y,x=np.mgrid[0:n,0:n].astype(np.float32)/n
    noise=np.random.default_rng(773).random((n,n)).astype(np.float32)
    patches=(np.sin(x*63+np.sin(y*41))*np.sin(y*87+x*29)+1)*.5
    rgba=np.zeros((n,n,4),np.float32); rgba[:,:,3]=1
    mask=np.zeros((n,n,4),np.float32); height=np.zeros((n,n),np.float32)
    # Painted armour is dielectric; only exposed steel uses a high metal value.
    settings={'armor':((.30,.345,.31),.06,.28),'steel':((.45,.49,.51),.82,.45),
        'rubber':((.045,.054,.058),0,.17),'ochre':((.43,.26,.115),0,.33),
        'green':((.31,.39,.105),0,.30),'tissue':((.20,.115,.085),0,.25),'optic':((.95,.055,.012),0,.75)}
    for name,(lo,hi) in REGIONS.items():
        selected=(y>lo-.014)&(y<hi+.014); color,metal,smooth=settings[name]
        local=(y-lo)/(hi-lo); edge=np.clip(1-np.minimum(local,1-local)/.09,0,1)
        values=np.array(color)[None,None,:]*(.87+.19*patches[:,:,None]+.045*noise[:,:,None])
        if name in ('armor','steel'): values=values+edge[:,:,None]*.045
        rgba[selected,:3]=values[selected]; mask[selected,0]=metal; mask[selected,3]=smooth
        height[selected]=(.02*noise+.025*patches)[selected]
    def image(name,pixels,space):
        im=bpy.data.images.new(name,width=n,height=n,alpha=True); im.colorspace_settings.name=space
        im.pixels.foreach_set(pixels.astype(np.float32).flatten()); im.filepath_raw=str(folder/(name+'.png'))
        im.file_format='PNG'; im.save(); return im
    color=image('Roster_BaseColor',rgba,'sRGB'); gloss=image('Roster_MetallicSmoothness',mask,'Non-Color')
    normal=np.stack((-(np.roll(height,-1,1)-np.roll(height,1,1)),
                     -(np.roll(height,-1,0)-np.roll(height,1,0)),np.ones_like(height)),axis=2)
    normal/=np.linalg.norm(normal,axis=2)[:,:,None]
    normal=image('Roster_Normal',np.concatenate((normal*.5+.5,np.ones((n,n,1))),axis=2),'Non-Color')
    return color,normal,gloss
def material(images):
    mat=bpy.data.materials.new('Roster_PBR'); mat.use_nodes=True
    mat.diffuse_color=(.25,.29,.22,1)
    nodes=mat.node_tree.nodes; links=mat.node_tree.links
    bsdf=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    c=nodes.new('ShaderNodeTexImage'); c.image=images[0]; links.new(c.outputs['Color'],bsdf.inputs['Base Color'])
    n=nodes.new('ShaderNodeTexImage'); n.image=images[1]
    nm=nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value=.3
    links.new(n.outputs['Color'],nm.inputs['Color']); links.new(nm.outputs['Normal'],bsdf.inputs['Normal'])
    g=nodes.new('ShaderNodeTexImage'); g.image=images[2]
    split=nodes.new('ShaderNodeSeparateColor'); links.new(g.outputs['Color'],split.inputs['Color'])
    links.new(split.outputs['Red'],bsdf.inputs['Metallic'])
    inv=nodes.new('ShaderNodeMath'); inv.operation='SUBTRACT'; inv.inputs[0].default_value=1
    links.new(g.outputs['Alpha'],inv.inputs[1]); links.new(inv.outputs[0],bsdf.inputs['Roughness'])
    return mat
class Model:
    def __init__(self,name,mat):
        self.name=name; self.mat=mat; self.parts=[]; self.bones={}; self.legs=[]
        self.source=bpy.data.collections.new('01 - Editable parts'); bpy.context.scene.collection.children.link(self.source)
        self.rig=None
    def mesh(self,name,verts,faces,bone='Root',region='armor',uv=None):
        data=bpy.data.meshes.new(name); data.from_pydata([point(v) for v in verts],[],faces); data.update()
        bm=bmesh.new(); bm.from_mesh(data); bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces)); bm.to_mesh(data); bm.free()
        obj=bpy.data.objects.new(name,data); self.source.objects.link(obj); data.materials.append(self.mat)
        layer=data.uv_layers.new(name='Atlas'); lo,hi=REGIONS[region]
        for poly in data.polygons:
            poly.use_smooth=True
            for loop in poly.loop_indices:
                i=data.loops[loop].vertex_index
                u,v=uv[i] if uv else ((verts[i][0]*.7+verts[i][2]*.4)%1, (verts[i][1]*.8+verts[i][2]*.6)%1)
                layer.data[loop].uv=(u,lo+v*(hi-lo))
        if bone:
            g=obj.vertex_groups.new(name=bone); g.add(list(range(len(verts))),1,'REPLACE')
        self.parts.append(obj); return obj
    def ball(self,name,c,r,bone='Root',region='armor',seg=20,rings=10):
        vs=[]; uv=[]; fs=[]
        for row in range(rings+1):
            t=row/rings*math.pi
            for col in range(seg+1):
                a=col/seg*math.tau
                vs.append((c[0]+math.sin(t)*math.cos(a)*r[0],c[1]+math.cos(t)*r[1],c[2]+math.sin(t)*math.sin(a)*r[2]))
                uv.append((col/seg,row/rings))
        for row in range(rings):
            for col in range(seg):
                i=row*(seg+1)+col; fs.append((i,i+1,i+seg+2,i+seg+1))
        return self.mesh(name,vs,fs,bone,region,uv)
    def tube(self,name,path,radii,bone='Root',region='steel',sides=12):
        vs=[]; fs=[]; uv=[]
        for row,p in enumerate(path):
            d=(Vector(path[min(row+1,len(path)-1)])-Vector(path[max(row-1,0)])).normalized()
            n=d.cross(Vector((0,1,0))).normalized()
            if n.length<.01: n=Vector((1,0,0))
            b=d.cross(n).normalized()
            for col in range(sides+1):
                a=col/sides*math.tau
                vs.append(Vector(p)+(n*math.cos(a)+b*math.sin(a))*radii[row]); uv.append((col/sides,row/(len(path)-1)))
        for row in range(len(path)-1):
            for col in range(sides):
                i=row*(sides+1)+col; fs.append((i,i+1,i+sides+2,i+sides+1))
        fs.extend([tuple(reversed(range(sides))),tuple((len(path)-1)*(sides+1)+i for i in range(sides))])
        return self.mesh(name,vs,fs,bone,region,uv)
    def box(self,name,c,s,bone='Root',region='armor',bevel=.025):
        vs=[(c[0]+x*s[0]/2,c[1]+y*s[1]/2,c[2]+z*s[2]/2) for x,y,z in
            [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
        fs=[(0,1,2,3),(4,7,6,5),(0,4,5,1),(3,2,6,7),(0,3,7,4),(1,5,6,2)]
        obj=self.mesh(name,vs,fs,bone,region)
        bpy.context.view_layer.objects.active=obj
        mod=obj.modifiers.new('Machined edge radii','BEVEL'); mod.width=min(bevel,min(s)*.18); mod.segments=2
        bpy.ops.object.modifier_apply(modifier=mod.name)
        for p in obj.data.polygons: p.use_smooth=False
        return obj
    def plate(self,name,c,w,length,h,bone='Root',region='ochre'):
        vs=[]; fs=[]; uv=[]; seg=20; rows=10
        for row in range(rows+1):
            t=row/rows; width=math.sin(math.pi*t)**.55*w
            for col in range(seg+1):
                a=col/seg*math.tau; x=math.cos(a)*width; top=math.sin(a)
                arch=max(0,top)**.7*h+max(0,top)**4*h*.18-max(0,-top)*h*.18
                vs.append((c[0]+x,c[1]+arch,c[2]+(t-.5)*length+abs(x/w)*length*.09)); uv.append((col/seg,t))
        for row in range(rows):
            for col in range(seg):
                i=row*(seg+1)+col; fs.append((i,i+1,i+seg+2,i+seg+1))
        return self.mesh(name,vs,fs,bone,region,uv)
    def bone(self,name,head,tail,parent=None): self.bones[name]=(head,tail,parent)
    def make_rig(self):
        data=bpy.data.armatures.new(self.name+'_Skeleton'); rig=bpy.data.objects.new(self.name+'_Rig',data)
        bpy.context.scene.collection.objects.link(rig); bpy.context.view_layer.objects.active=rig; rig.select_set(True)
        bpy.ops.object.mode_set(mode='EDIT')
        for name,(head,tail,parent) in self.bones.items():
            b=data.edit_bones.new(name); b.head=point(head); b.tail=point(tail)
            if parent: b.parent=data.edit_bones[parent]
        bpy.ops.object.mode_set(mode='OBJECT'); self.rig=rig; rig.show_in_front=True
        for obj in self.parts:
            obj.parent=rig; mod=obj.modifiers.new('Weighted skeleton','ARMATURE'); mod.object=rig
        return rig
    def join_export(self,name,parts,decimate=1):
        bpy.ops.object.select_all(action='DESELECT')
        copies=[]
        for obj in parts:
            c=obj.copy(); c.data=obj.data.copy(); bpy.context.scene.collection.objects.link(c); copies.append(c); c.select_set(True)
        bpy.context.view_layer.objects.active=copies[0]; bpy.ops.object.join(); result=bpy.context.object; result.name=name
        for mod in list(result.modifiers): result.modifiers.remove(mod)
        if decimate<1:
            mod=result.modifiers.new('Distant mesh','DECIMATE'); mod.ratio=decimate; bpy.ops.object.modifier_apply(modifier=mod.name)
        mod=result.modifiers.new('Game triangles','TRIANGULATE'); bpy.ops.object.modifier_apply(modifier=mod.name)
        if self.rig:
            mod=result.modifiers.new('Weighted skeleton','ARMATURE'); mod.object=self.rig
        return result
    def export_skin(self,folder,art):
        folder.mkdir(parents=True,exist_ok=True); art.mkdir(parents=True,exist_ok=True)
        near=self.join_export(self.name+'_LOD0',self.parts); far=self.join_export(self.name+'_LOD1',self.parts,.3)
        bpy.ops.object.select_all(action='DESELECT')
        for o in [near,far,self.rig]: o.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(folder/(self.name+'.fbx')),use_selection=True,
            object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
        for o in [near,far]: o.hide_render=True; o.hide_set(True)
        bpy.ops.object.select_all(action='DESELECT'); self.rig.select_set(True); bpy.context.view_layer.objects.active=self.rig
        for screen in bpy.data.screens:
            for area in screen.areas:
                if area.type=='VIEW_3D': area.spaces.active.shading.type='MATERIAL'; area.spaces.active.region_3d.view_distance=4
        bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(art/(self.name+'.blend')))
        return {'parts':len(self.parts),'bones':len(self.bones),'triangles':len(near.data.polygons),'far_triangles':len(far.data.polygons)}

def studio_render(path,focus,diameter,view=(.85,.55,.9)):
    scene=bpy.context.scene; scene.render.engine='CYCLES'; scene.cycles.samples=16; scene.cycles.use_denoising=True
    try:
        prefs=bpy.context.preferences.addons['cycles'].preferences; prefs.compute_device_type='OPTIX'; prefs.get_devices()
        for d in prefs.devices: d.use=d.type!='CPU'
        if any(d.use for d in prefs.devices): scene.cycles.device='GPU'
    except Exception: pass
    scene.world=bpy.data.worlds.new('Studio'); scene.world.use_nodes=True
    bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND'); bg.inputs['Strength'].default_value=.35
    cam=bpy.data.objects.new('Review camera',bpy.data.cameras.new('Review camera')); scene.collection.objects.link(cam); scene.camera=cam
    visible=[o.matrix_world @ v.co for o in scene.objects if o.type=='MESH' and not o.hide_render for v in o.data.vertices]
    low=Vector(tuple(min(v[i] for v in visible) for i in range(3)))
    high=Vector(tuple(max(v[i] for v in visible) for i in range(3)))
    target=(low+high)*.5; cam.location=target+point(view)*diameter
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler(); cam.data.type='ORTHO'; cam.data.ortho_scale=diameter*1.5
    camera_rotation=cam.rotation_euler.to_quaternion().inverted()
    projected=[camera_rotation @ (v-target) for v in visible]
    horizontal=max(v.x for v in projected)-min(v.x for v in projected)
    vertical=max(v.y for v in projected)-min(v.y for v in projected)
    cam.data.ortho_scale=max(horizontal,vertical*(850/650))*1.22
    for name,p,power,color in [('Key',(1,2,1),150,(1,.87,.74)),('Fill',(-1,1,0),90,(.68,.83,1)),('Rim',(0,1,-1),160,(1,.75,.45))]:
        light=bpy.data.lights.new(name,'AREA'); light.energy=power*diameter*diameter; light.size=diameter*1.5; light.color=color
        obj=bpy.data.objects.new(name,light); scene.collection.objects.link(obj); obj.location=target+point(p)*diameter
        obj.rotation_euler=(target-obj.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.mesh.primitive_plane_add(size=diameter*200,location=(0,0,low.z-.012))
    floor=bpy.context.object; mat=bpy.data.materials.new('Studio floor'); mat.diffuse_color=(.085,.10,.105,1); floor.data.materials.append(mat)
    scene.render.resolution_x=850; scene.render.resolution_y=650; scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'; scene.render.filepath=str(path); scene.view_settings.view_transform='AgX'
    path.parent.mkdir(parents=True,exist_ok=True); bpy.ops.render.render(write_still=True)
