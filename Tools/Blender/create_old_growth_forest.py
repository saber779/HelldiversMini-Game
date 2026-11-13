"""Metre-scale, rooted woodland: connected branch structure and curved leaf sprays."""
import bpy, math, random, sys, json
from pathlib import Path
from mathutils import Vector

root=Path(sys.argv[sys.argv.index('--')+1])
source=root/'Assets/Art/Environment/Source';art=root/'Art/Environment'
bpy.ops.wm.read_factory_settings(use_empty=True)

def material(name,texture):
    mat=bpy.data.materials.new(name);mat.use_nodes=True
    nodes=mat.node_tree.nodes;bsdf=nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=.88
    tex=nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(root/'Assets/Resources/Environment/Surfaces'/(texture+'_BaseColor.png')))
    mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
    if name=='Canopy':
        mat.surface_render_method='DITHERED';mat.node_tree.links.new(tex.outputs['Alpha'],bsdf.inputs['Alpha'])
    return mat
bark=material('Bark','Bark');canopy=material('Canopy','Canopy')

class Shape:
    def __init__(self): self.v=[];self.f=[];self.uv=[];self.c=[];self.normals=[]
    def tube(self,path,radii,sides,birch=False):
        start=len(self.v);distance=0
        for row,p in enumerate(path):
            p=Vector(p)
            if row: distance+=(p-Vector(path[row-1])).length
            axis=(Vector(path[min(row+1,len(path)-1)])-Vector(path[max(0,row-1)])).normalized()
            a=axis.cross(Vector((0,0,1)))
            if a.length<.01:a=Vector((1,0,0))
            a.normalize();b=axis.cross(a).normalized()
            for col in range(sides+1):
                t=col/sides*math.tau;normal=a*math.cos(t)+b*math.sin(t)
                ridge=1+.07*math.cos(t*7+row*.34)
                self.v.append(tuple(p+normal*radii[row]*ridge));self.normals.append(tuple(normal))
                self.uv.append((.53+col/sides*.44 if birch else .01+col/sides*.44,distance*.24))
                shade=.72+.25*min(1,max(0,p.z)/2)
                self.c.append((shade,shade,shade*.96,1))
        for row in range(len(path)-1):
            for col in range(sides):
                i=start+row*(sides+1)+col;self.f.append((i,i+1,i+sides+2,i+sides+1))
        self.f.append(tuple(start+i for i in reversed(range(sides))))
        self.f.append(tuple(start+(len(path)-1)*(sides+1)+i for i in range(sides)))
    def spray(self,center,size,angle,tilt,variant,height,lod):
        # Nine vertices curve the spray across a branch, avoiding flat square slabs.
        c=Vector(center);right=Vector((math.cos(angle),math.sin(angle),0))
        forward=Vector((-math.sin(angle)*math.sin(tilt),math.cos(angle)*math.sin(tilt),math.cos(tilt)))
        start=len(self.v);u=(variant%2)*.5;v=(1-variant//2)*.5
        for row in range(3):
            y=row/2-.5
            for col in range(3):
                x=col/2-.5
                p=c+right*x*size+forward*y*size*.85+Vector((0,0,-abs(x)*.12*size))
                self.v.append(tuple(p));self.uv.append((u+.014+col/2*.472,v+.014+row/2*.472))
                normal=(Vector((c.x*.05,c.y*.05,.8))+right*x*.4).normalized();self.normals.append(tuple(normal))
                self.c.append((max(.05,min(1,p.z/height))*(.25+.75*row/2),.66+.23*row/2,.45+variant*.1,1))
        for row in range(2):
            for col in range(2):
                i=start+row*3+col;self.f.append((i,i+1,i+4,i+3))
    def obj(self,name,mat):
        mesh=bpy.data.meshes.new(name);mesh.from_pydata(self.v,[],self.f);mesh.update()
        obj=bpy.data.objects.new(name,mesh);bpy.context.scene.collection.objects.link(obj);mesh.materials.append(mat)
        uv=mesh.uv_layers.new(name='Branch spray atlas');colors=mesh.color_attributes.new(name='WindAndOcclusion' if mat==canopy else 'SurfaceColor',type='FLOAT_COLOR',domain='POINT')
        for i,color in enumerate(self.c):colors.data[i].color=color
        for face in mesh.polygons:
            face.use_smooth=True
            for loop in face.loop_indices:uv.data[loop].uv=self.uv[mesh.loops[loop].vertex_index]
        mesh.normals_split_custom_set_from_vertices(self.normals)
        return obj

report={}
for name,height,radius,kind,seed in [('Broadleaf',11.8,.34,'broad',61),('Pine',12.2,.26,'pine',19),
    ('Birch',10.5,.20,'birch',37),('GiantBroadleaf',33,1.0,'broad',243),('GiantConifer',37,.82,'pine',241),
    ('UnderstoryTree',6.4,.16,'broad',117)]:
    giant=name.startswith('Giant');objects=[]
    for lod in range(3):
        rng=random.Random(seed);wood=Shape();leaves=Shape();segments=[16,9,5][lod];sides=[14 if giant else 10,8,5][lod]
        path=[]
        for i in range(segments+1):
            t=i/segments;path.append((math.sin(t*2.4)*height*.018,math.sin(t*3.3)*height*.012,height*t))
        wood.tube(path,[radius*((1-i/segments)**.85*.93+.04) for i in range(segments+1)],sides,kind=='birch')
        # Buttress roots are attached to the trunk and sink below the ground plane.
        for i in range([8 if giant else 6,5,3][lod]):
            a=i*2.399;extent=radius*(3.3 if giant else 2.8)
            wood.tube([(0,0,radius*1.9),(math.cos(a)*radius,math.sin(a)*radius,radius*.4),
                (math.cos(a)*extent,math.sin(a)*extent,-.09)], [radius*.36,radius*.30,.025],max(4,sides-3),kind=='birch')
        branches=32 if kind=='pine' else 19 if giant else 15
        for b in range(branches):
            a=b*2.399+rng.uniform(-.17,.17);t=.43+.51*b/branches if kind=='pine' else .47+.38*b/branches
            length=(1-t)*height*.60+height*.035 if kind=='pine' else height*(.19+math.sin(b/branches*math.pi)*.13)
            base=Vector((math.sin(t*2.4)*height*.018,math.sin(t*3.3)*height*.012,height*t))
            end=base+Vector((math.cos(a)*length,math.sin(a)*length,height*(.028 if kind=='pine' else .07)))
            if b%[1,2,3][lod]==0:
                wood.tube([base,base.lerp(end,.46)+Vector((0,0,-height*.008)),end],
                    [radius*.32*(1-t*.5),radius*.16,.012],max(4,sides-4),kind=='birch')
            clusters=[5,4,2][lod]
            for c in range(clusters):
                fraction=.44+c/(clusters-1)*.58;anchor=base.lerp(end,fraction)
                anchor+=Vector((math.cos(a+1.4)*length*.12*math.sin(c*2.4),math.sin(a+1.4)*length*.12*math.sin(c*2.4),height*.01*math.sin(c)))
                size=height*(.115 if kind=='pine' else .145)*[1,1.12,1.5][lod]
                for card in range(2 if lod<2 else 1):
                    # Horizontal sprays cast a closed overhead canopy; tilted sprays
                    # provide a soft silhouette when viewed from inside the forest.
                    leaves.spray(anchor,size,a+card*1.5,[.48,1.18][card] if lod<2 else .65,
                        1 if kind=='pine' else (0 if kind=='birch' else 2+b%2),height,lod)
        objects.extend([wood.obj('Wood_LOD'+str(lod),bark),leaves.obj('Foliage_LOD'+str(lod),canopy)])
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.export_scene.fbx(filepath=str(source/(name+'.fbx')),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',bake_anim=False,apply_unit_scale=True)
    report[name]={o.name:sum(len(p.vertices)-2 for p in o.data.polygons) for o in objects}
    for o in objects:o.hide_set(not o.name.endswith('LOD0'));o.hide_render=not o.name.endswith('LOD0')
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(art/(name+'.blend')))
    for o in objects:bpy.data.objects.remove(o,do_unlink=True)
    print('OLD_GROWTH_TREE_READY '+name,flush=True)
(root/'Art/ForestMotionPolish/Trees.asset.json').write_text(json.dumps(report,indent=2),encoding='utf8')
