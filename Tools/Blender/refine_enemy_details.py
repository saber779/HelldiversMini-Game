"""Bounded geometry and baked surface polish; no runtime detail objects or plugins."""
import math
import bpy
import numpy as np
from mathutils import Vector
from game_art import Model, REGIONS


def bake_surfaces(folder):
    n = 2048
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n
    grain = np.random.default_rng(71011).random((n, n)).astype(np.float32)
    mottle = (np.sin(x*47 + np.sin(y*23)*2.4)*np.sin(y*79+x*31)+1)*.5
    ridges = (np.sin(x*240 + np.sin(y*59)*2.0)*.5+.5)**6
    pores = np.clip((grain-.88)*8, 0, 1)
    scratches = np.clip((np.sin(x*611+y*147+np.sin(y*97)*1.1)-.96)*22, 0, 1)
    rgba = np.ones((n, n, 4), np.float32)
    mask = np.zeros_like(rgba)
    height = np.zeros((n, n), np.float32)
    settings = {'armor':((.23,.275,.25),.04,.27), 'steel':((.40,.44,.46),.86,.48),
                'rubber':((.035,.045,.04),0,.19), 'ochre':((.40,.24,.09),0,.34),
                'green':((.22,.29,.075),0,.32), 'tissue':((.17,.095,.065),0,.38),
                'optic':((.95,.065,.015),0,.78)}
    for name, (lo, hi) in REGIONS.items():
        selected = (y > lo-.012) & (y < hi+.012)
        color, metal, gloss = settings[name]
        v = np.clip((y-lo)/(hi-lo), 0, 1)
        edge = np.maximum(0, 1-np.minimum(v, 1-v)/.10)**2
        organic = name in ('ochre', 'green', 'tissue')
        light = .68+.48*mottle+.06*grain
        values = np.array(color, np.float32)[None,None,:]*light[:,:,None]
        h = .02*grain
        if organic:
            lip = edge*(.45 if name != 'tissue' else .12)
            values = values*(1-lip[:,:,None])+np.array((.60,.40,.16))*lip[:,:,None]
            values *= (1-.20*pores)[:,:,None]
            h += .22*ridges-.12*pores+.08*mottle
        elif name in ('armor', 'steel'):
            wear = np.clip(edge*(.4+.8*mottle)+scratches*.30,0,.85)
            values = values*(1-wear[:,:,None])+np.array((.44,.47,.46))*wear[:,:,None]
            mask[selected,0] = (metal+(1-metal)*wear*.85)[selected]
            h += -.12*scratches+.025*mottle
        if organic or name not in ('armor','steel'): mask[selected,0] = metal
        rgba[selected,:3] = np.clip(values[selected],0,1)
        mask[selected,3] = np.clip(gloss + .09*(mottle[selected]-.5)-pores[selected]*.08,0,1)
        height[selected] = h[selected]
    normal = np.stack((-(np.roll(height,-1,1)-np.roll(height,1,1))*3,
                       -(np.roll(height,-1,0)-np.roll(height,1,0))*3,np.ones_like(height)),axis=2)
    normal /= np.linalg.norm(normal,axis=2)[:,:,None]
    maps = [('Roster_BaseColor',rgba,'sRGB'),
            ('Roster_Normal',np.concatenate((normal*.5+.5,np.ones((n,n,1))),axis=2),'Non-Color'),
            ('Roster_MetallicSmoothness',mask,'Non-Color')]
    folder.mkdir(parents=True,exist_ok=True)
    for name, pixels, space in maps:
        im = bpy.data.images.new(name,width=n,height=n,alpha=True)
        im.colorspace_settings.name = space
        im.pixels.foreach_set(pixels.astype(np.float32).ravel())
        im.filepath_raw = str(folder/(name+'.png')); im.file_format='PNG'; im.save()
        bpy.data.images.remove(im)


def refine_parts(kind, organic, rig, collection, parts):
    if kind == 'Scavenger':
        # This model has its own detailed atlas and UV regions; preserve those.
        return {'added_parts':0,'surface':'original detailed chitin atlas'}
    model = Model.__new__(Model)
    model.name=kind; model.mat=parts[0].data.materials[0]; model.source=collection
    model.parts=[]; model.rig=rig
    for obj in list(parts):
        name = obj.name.lower()
        if not obj.vertex_groups: continue
        owner=obj.vertex_groups[0].name
        vertices=[v.co.copy() for v in obj.data.vertices]
        low=Vector(tuple(min(v[i] for v in vertices) for i in range(3)))
        high=Vector(tuple(max(v[i] for v in vertices) for i in range(3)))
        center=(low+high)*.5; size=high-low
        def p(v): return (v.x,v.z,v.y)
        if organic and 'plate' in name and len(vertices)==231:
            # Follow the actual upper shell surface, rather than attaching a
            # straight decoration that would float above a curved plate.
            rim=[vertices[3*21+i]+Vector((0,0,.005)) for i in range(11)]
            radius=max(.003,min(.010,size.x*.010))
            model.tube('Refined chitin growth rim',list(map(p,rim)),[radius]*len(rim),owner,'ochre',6)
        if organic and 'tibia' in name:
            # A tactile longitudinal ridge reinforces the insect leg silhouette.
            index=sorted(range(len(vertices)), key=lambda i: vertices[i].z)
            start=vertices[index[len(index)//4]]; end=vertices[index[len(index)*3//4]]
            if (end-start).length>.08:
                outward=Vector((math.copysign(.004,center.x),0,0))
                model.tube('Refined tibial ridge',[p(start+outward),p((start+end)*.5+outward),p(end+outward)],
                           [.005,.006,.003],owner,'ochre',6)
        if not organic and any(term in name for term in ('breastplate','front shield','side armour','vehicle hull')):
            # Recessed seams and fasteners are baked into the two consolidated LODs.
            front=high.y+.004
            for side in (-1,1):
                for vertical in (-1,1):
                    c=(center.x+side*size.x*.38,center.z+vertical*size.z*.35,front)
                    radius=min(.020,size.x*.025,size.z*.04)
                    model.ball('Refined recessed fastener',c,(radius,radius,radius*.40),owner,'steel',8,4)
            for side in (-1,1):
                a=(center.x+side*size.x*.28,center.z-size.z*.22,front)
                b=(a[0],center.z+size.z*.20,front)
                model.tube('Refined armour panel seam',[a,b],[.006,.006],owner,'rubber',6)
        if not organic and 'exhaust stack' in name:
            for i in range(3):
                z=low.z+size.z*(.2+i*.22)
                model.tube('Refined exhaust heat collar',[(center.x,z,center.y),(center.x,z+.012,center.y)],
                           [size.x*.55]*2,owner,'steel',10)
    for obj in model.parts:
        obj.parent=rig
        mod=obj.modifiers.new('Weighted skeleton','ARMATURE'); mod.object=rig
    parts.extend(model.parts)
    for image in bpy.data.images:
        if not image.name.startswith('Roster_'): continue
        if image.packed_file: image.unpack(method='REMOVE')
        image.reload(); image.pack()
    return {'added_parts':len(model.parts),'surface':'2048 baked chitin / metal wear / roughness / normals'}
