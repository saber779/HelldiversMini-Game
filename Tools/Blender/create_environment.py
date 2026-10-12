"""Editable woodland and geology assets, original procedural PBR textures, three LODs."""
import bpy, bmesh, math, random, sys, json
import numpy as np
from pathlib import Path
from mathutils import Vector

root = Path(sys.argv[sys.argv.index('--') + 1])
source = root / 'Assets/Art/Environment/Source'
surfaces = root / 'Assets/Resources/Environment/Surfaces'
art = root / 'Art/Environment'
for directory in (source, surfaces, art): directory.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)

def save_image(name, pixels, color=True):
    n = pixels.shape[0]
    image = bpy.data.images.new(name, width=n, height=n, alpha=True)
    image.colorspace_settings.name = 'sRGB' if color else 'Non-Color'
    image.pixels.foreach_set(pixels.astype(np.float32).flatten())
    image.filepath_raw = str(surfaces / (name + '.png')); image.file_format = 'PNG'; image.save()
    return image

def noise_grid(n, seed):
    rng = np.random.default_rng(seed)
    values = np.zeros((n, n))
    # Periodic, smooth value noise gives isotropic material grain. Summing sine
    # waves made distant ground look like a repeated corrugated sheet.
    for frequency, strength in [(3,.24),(7,.15),(17,.09),(43,.05),(109,.025),(257,.012)]:
        grid = rng.uniform(-1, 1, (frequency,frequency))
        coordinate = np.arange(n)*frequency/n; cell = coordinate.astype(int); f=coordinate-cell
        f=f*f*(3-2*f); next_cell=(cell+1)%frequency
        a=grid[cell[:,None],cell[None,:]]*(1-f[None,:])+grid[cell[:,None],next_cell[None,:]]*f[None,:]
        b=grid[next_cell[:,None],cell[None,:]]*(1-f[None,:])+grid[next_cell[:,None],next_cell[None,:]]*f[None,:]
        values += (a*(1-f[:,None])+b*f[:,None])*strength
    return values + rng.normal(0, .009, (n, n))

def normal_image(name, height, strength):
    nx = (np.roll(height, 1, 1) - np.roll(height, -1, 1))*strength
    ny = (np.roll(height, 1, 0) - np.roll(height, -1, 0))*strength
    normal = np.stack((nx, ny, np.ones_like(nx)), 2)
    normal /= np.linalg.norm(normal, axis=2)[:, :, None]
    return save_image(name, np.concatenate((normal*.5+.5, np.ones((*height.shape, 1))), 2), False)

images = {}
n = 1024; yy, xx = np.mgrid[0:n, 0:n] / n
for name, base, seed in [('Soil', (.47, .39, .28), 45), ('ForestFloor', (.32, .38, .20), 87), ('Rock', (.51, .51, .46), 109)]:
    noise = noise_grid(n, seed)
    cracks = np.maximum(0, .014 - np.abs(noise_grid(n,seed+300))) / .014
    detail = 1 + noise*.75 - cracks*(.13 if name == 'Rock' else .03)
    rgba = np.ones((n, n, 4)); rgba[:, :, :3] = np.array(base)[None, None, :]*detail[:, :, None]
    if name == 'ForestFloor':
        # Scattered leaf litter embedded into soil, rather than a uniform green carpet.
        rng = np.random.default_rng(seed)
        for _ in range(280):
            cx, cy = rng.random(2); a = rng.uniform(0, math.tau)
            dx = (xx-cx+.5)%1-.5; dy = (yy-cy+.5)%1-.5
            u = dx*math.cos(a) + dy*math.sin(a); v = -dx*math.sin(a) + dy*math.cos(a)
            leaf = (u/.012)**2+(v/.025)**2 < 1
            rgba[leaf, :3] = np.array((.34, .26, .12))*rng.uniform(.7, 1.3)
    images[name] = (save_image(name+'_BaseColor', rgba), normal_image(name+'_Normal', noise-cracks*.02, 13))

grain = noise_grid(n, 17)
fissure = np.sin(xx*math.tau*52 + np.sin(yy*math.tau*5)*1.7 + grain*6)
bark_height = grain*.23 + np.abs(fissure)*.13
rgba = np.ones((n, n, 4)); rgba[:, :, :3] = np.array((.32, .25, .17))*(.68 + np.abs(fissure)[:, :, None]*.3 + grain[:, :, None]*.55)
birch = xx >= .5
white = .65 + grain*.35
rgba[birch, :3] = np.stack((white, white*.96, white*.86), 2)[birch]
scar = (np.sin(yy*math.tau*36 + grain*5) > .72) & (np.sin(xx*math.tau*9+grain*3) > .3) & birch
rgba[scar, :3] *= .24
images['Bark'] = (save_image('Bark_BaseColor', rgba), normal_image('Bark_Normal', bark_height, 9))

rgba = np.zeros((n, n, 4)); leaf_height = np.zeros((n, n))
def leaf(cx, cy, rx, ry, angle, tint):
    dx, dy = xx-cx, yy-cy
    u = dx*math.cos(angle)+dy*math.sin(angle); v = -dx*math.sin(angle)+dy*math.cos(angle)
    radius = (u/rx)**2+(v/ry)**2
    mask = radius < 1
    lighting = .78 + .24*(1-radius) + .05*np.sin(v/ry*20 + np.abs(u/rx)*12)
    rgba[mask, :3] = (np.array(tint)[None, None, :]*lighting[:, :, None])[mask]
    rgba[mask, 3] = 1; leaf_height[mask] = .01*(1-radius[mask])
    vein = mask & (np.abs(u/rx) < .038)
    rgba[vein, :3] *= 1.18

rng = random.Random(238)
# Atlas quadrants: broadleaf cluster, needle cluster, fern frond, grass blades.
for _ in range(126):
    leaf(rng.uniform(.045, .455), rng.uniform(.545, .955), rng.uniform(.008, .017), rng.uniform(.016, .029),
         rng.uniform(-math.pi, math.pi), (rng.uniform(.17, .25), rng.uniform(.29, .41), .12))
for _ in range(195):
    leaf(rng.uniform(.54, .96), rng.uniform(.54, .96), .003, rng.uniform(.016, .034),
         rng.uniform(-1.2, 1.2), (.15, rng.uniform(.26, .37), .13))
for i in range(18):
    cy = .055+i*.022
    for side in (-1, 1):
        leaf(.25+side*(.025+math.sin(i/18*math.pi)*.075), cy, .012, .04*(1-i/24), side*-.95, (.20, .43, .16))
leaf(.25, .245, .004, .21, 0, (.24, .46, .17))
for i in range(15):
    leaf(.54+i*.026, rng.uniform(.21, .27), rng.uniform(.004, .009), rng.uniform(.12, .21), rng.uniform(-.16, .16),
         (.31, rng.uniform(.40, .52), .17))
# Dilate RGB into transparent texels to keep mipmapped card edges free of black fringes.
for _ in range(12):
    rgb = rgba[:, :, :3]
    empty = np.max(rgb, 2) == 0
    for axis in (0, 1):
        for offset in (-1, 1):
            neighbor = np.roll(rgb, offset, axis)
            take = empty & (np.max(neighbor, 2) > 0)
            rgb[take] = neighbor[take]; empty[take] = False
images['Foliage'] = (save_image('Foliage_BaseColor', rgba), normal_image('Foliage_Normal', leaf_height, 10))

def material(name):
    mat = bpy.data.materials.new(name); mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get('Principled BSDF'); bsdf.inputs['Roughness'].default_value = .84
    tex = mat.node_tree.nodes.new('ShaderNodeTexImage'); tex.image = images[name][0]
    mat.node_tree.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    if name == 'Foliage':
        mat.surface_render_method = 'DITHERED'; mat.node_tree.links.new(tex.outputs['Alpha'], bsdf.inputs['Alpha'])
    return mat
materials = {name: material(name) for name in images}

class Geometry:
    def __init__(self): self.vertices=[]; self.faces=[]; self.uv=[]; self.colors=[]
    def tube(self, path, radii, sides, birch=False):
        start = len(self.vertices); length = 0
        for row, p in enumerate(path):
            if row: length += (Vector(p)-Vector(path[row-1])).length
            axis = (Vector(path[min(row+1, len(path)-1)])-Vector(path[max(0, row-1)])).normalized()
            a = axis.cross(Vector((0, 0, 1)))
            if a.length < .01: a = Vector((1, 0, 0))
            a.normalize(); b = axis.cross(a).normalized()
            for col in range(sides+1):
                t = col/sides*math.tau
                vertex = Vector(p)+(a*math.cos(t)+b*math.sin(t))*radii[row]*(1+.045*math.sin(col*2.7+row))
                self.vertices.append(tuple(vertex)); self.uv.append((col/sides*.44+(.53 if birch else .01), length*.28))
                self.colors.append((.94, .96, .91, 1))
        for row in range(len(path)-1):
            for col in range(sides):
                i=start+row*(sides+1)+col; self.faces.append((i, i+1, i+sides+2, i+sides+1))
        self.faces.append(tuple(start+i for i in reversed(range(sides))))
        self.faces.append(tuple(start+(len(path)-1)*(sides+1)+i for i in range(sides)))
    def card(self, center, width, height, rotation, quadrant, weight):
        c=Vector(center); axis=Vector((math.cos(rotation), math.sin(rotation), .14)).normalized()
        up=Vector((-.12*math.sin(rotation), .12*math.cos(rotation), 1)).normalized()
        start=len(self.vertices); u, v=quadrant
        for x, y in [(-.5, -.5), (.5, -.5), (.5, .5), (-.5, .5)]:
            self.vertices.append(tuple(c+axis*x*width+up*y*height))
            self.uv.append((u+(x+.5)*.49+.005, v+(y+.5)*.49+.005))
            self.colors.append((max(0, min(1, weight*(y+.55))), .83, .75+math.sin(rotation)*.1, 1))
        self.faces.append(tuple(start+i for i in range(4)))
    def object(self, name, mat):
        if not self.vertices: return None
        mesh=bpy.data.meshes.new(name); mesh.from_pydata(self.vertices, [], self.faces); mesh.update()
        obj=bpy.data.objects.new(name, mesh); bpy.context.scene.collection.objects.link(obj); mesh.materials.append(mat)
        uv=mesh.uv_layers.new(name='Surface atlas')
        colors=mesh.color_attributes.new(name='WindAndOcclusion' if mat.name == 'Foliage' else 'SurfaceColor', type='FLOAT_COLOR', domain='POINT')
        for i, color in enumerate(self.colors): colors.data[i].color=color
        for p in mesh.polygons:
            p.use_smooth=mat.name != 'Foliage'
            for loop in p.loop_indices: uv.data[loop].uv=self.uv[mesh.loops[loop].vertex_index]
        return obj

manifest={}
def save_asset(name, objects):
    objects=[o for o in objects if o is not None]
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects: obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.export_scene.fbx(filepath=str(source/(name+'.fbx')),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',bake_anim=False,apply_unit_scale=True)
    manifest[name]={o.name:sum(len(p.vertices)-2 for p in o.data.polygons) for o in objects}
    for obj in objects: obj.hide_render=not obj.name.endswith('LOD0'); obj.hide_set(obj.hide_render)
    bpy.context.scene.unit_settings.system='METRIC'; bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=str(art/(name+'.blend')))
    for obj in objects: bpy.data.objects.remove(obj, do_unlink=True)
    print('ENVIRONMENT_ASSET_READY '+name, flush=True)

def tree(name, kind, seed):
    result=[]
    for lod in range(3):
        rng=random.Random(seed); wood=Geometry(); leaves=Geometry()
        height=10 if kind=='pine' else 8.5 if kind=='oak' else 8 if kind=='birch' else 7.5
        radius=.26 if kind=='oak' else .19 if kind=='pine' else .14
        rows=12 if lod==0 else 7 if lod==1 else 4
        path=[(.24*math.sin(i/rows*2.7), .12*math.sin(i/rows*4), height*i/rows) for i in range(rows+1)]
        wood.tube(path,[radius*(1-i/rows)**.85+.015 for i in range(rows+1)], 12 if lod==0 else 8 if lod==1 else 5, kind=='birch')
        branches=38 if kind=='pine' else 20 if kind in ('oak','birch') else 14
        for branch in range(branches):
            a=branch*2.399+rng.uniform(-.24,.24); t=.30+.63*branch/branches
            length=(1-t)*4.3+.65 if kind=='pine' else rng.uniform(1.5, 2.8)*(1.1-t*.45)
            if kind=='oak':
                t=.39+.43*branch/branches
                length=2.1+math.sin(branch/branches*math.pi)*1.25+rng.uniform(-.22,.22)
            base=Vector((.24*math.sin(t*2.7), .12*math.sin(t*4), height*t))
            end=base+Vector((math.cos(a)*length, math.sin(a)*length, .35 if kind=='pine' else rng.uniform(.65, 1.8)))
            if branch % (1 if lod==0 else 2 if lod==1 else 4)==0:
                wood.tube([base, base.lerp(end,.55)+Vector((0,0,-.12)), end], [radius*.35, radius*.16, .017], 7 if lod==0 else 5, kind=='birch')
            if kind=='dead': continue
            clusters=4 if lod==0 else 3 if lod==1 else 1
            for cluster in range(clusters):
                c=base.lerp(end, .55+cluster*.12)+Vector((rng.uniform(-.35,.35),rng.uniform(-.35,.35),rng.uniform(-.1,.4)))
                size=(.95 if kind=='pine' else 1.55)*(1 if lod==0 else 1.16 if lod==1 else 1.9)
                if lod==2 and branch%2: continue
                for card in range(3 if lod==0 else 2):
                    leaves.card(c, size, size*.85, a+card*math.pi/3, (.5,.5) if kind=='pine' else (0,.5), (c.z/height)**1.3)
        # Root flare follows the trunk and sits partly below the terrain.
        if lod<2:
            for i in range(5):
                a=i*math.tau/5
                wood.tube([(0,0,.28),(math.cos(a)*.34,math.sin(a)*.34,.04),(math.cos(a)*.7,math.sin(a)*.7,-.06)], [.1,.06,.008], 6)
        result += [wood.object('Wood_LOD'+str(lod), materials['Bark']), leaves.object('Foliage_LOD'+str(lod), materials['Foliage'])]
    save_asset(name,result)

for name,kind,seed in [('Broadleaf','oak',61),('Pine','pine',19),('Birch','birch',37),('DeadTree','dead',89)]: tree(name,kind,seed)
for name,kind in [('Shrub','shrub'),('Fern','fern'),('Grass','grass')]:
    objects=[]
    for lod in range(3):
        rng=random.Random(121); wood=Geometry(); leaves=Geometry()
        count=(16 if kind=='shrub' else 11 if kind=='fern' else 9)//(lod+1)
        for i in range(count):
            a=i*2.399; h=rng.uniform(.6,1.4) if kind=='shrub' else rng.uniform(.3,.8)
            c=Vector((math.cos(a)*.35, math.sin(a)*.35, h*.5))
            if kind=='shrub':
                if lod==0: wood.tube([(0,0,-.02),(c.x,c.y,h*.5),(c.x*1.7,c.y*1.7,h)], [.035,.016,.004], 5)
                leaves.card(c+Vector((0,0,h*.3)), .9*(1+lod*.3), .85, a, (0,.5), .8)
                if lod==0: leaves.card(c, .8, .75, a+1, (0,.5), .6)
            else: leaves.card(c, .5 if kind=='fern' else .55, h, a, (0,0) if kind=='fern' else (.5,0), 1)
        objects += [wood.object('Wood_LOD'+str(lod),materials['Bark']),leaves.object('Foliage_LOD'+str(lod),materials['Foliage'])]
    save_asset(name,objects)

for variant in range(4):
    objects=[]
    for lod in range(3):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=4 if lod==0 else 3 if lod==1 else 2, radius=1)
        obj=bpy.context.object; obj.name='Stone_LOD'+str(lod)
        for v in obj.data.vertices:
            p=v.co.copy(); phase=variant*3.73
            n=math.sin(p.x*3.8+phase)*math.sin(p.y*4.3+1.7)*.14 + math.sin(p.z*7+p.x*2+phase)*.055
            p*=1+n; p.z*=.8
            # Broad fracture planes, with fine shape noise, produce weathered boulders.
            p.x=min(p.x,.87+.1*math.sin(p.z*3+phase)); p.z=min(p.z,.67+.08*math.sin(p.y*4+phase))
            v.co=p
        obj.data.materials.append(materials['Rock'])
        for p in obj.data.polygons: p.use_smooth=True
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(island_margin=.015); bpy.ops.object.mode_set(mode='OBJECT')
        colors=obj.data.color_attributes.new(name='SurfaceColor',type='FLOAT_COLOR',domain='POINT')
        for v in obj.data.vertices: colors.data[v.index].color=(.93,.95,.9,1)
        objects.append(obj)
    save_asset('Boulder'+str(variant),objects)

for name,fallen in [('FallenLog',True),('Stump',False)]:
    objects=[]
    for lod in range(3):
        wood=Geometry(); rows=12 if lod==0 else 7 if lod==1 else 4
        path=[(-2+4*i/rows,.09*math.sin(i),.23+.08*math.sin(i/rows*3)) if fallen else
              (.07*math.sin(i/rows*3),0,i/rows*.8) for i in range(rows+1)]
        wood.tube(path,[.24*(1-i/rows*.4) for i in range(rows+1)],12 if lod==0 else 8 if lod==1 else 5)
        objects.append(wood.object('Wood_LOD'+str(lod),materials['Bark']))
    save_asset(name,objects)

(art/'Environment.asset.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('ENVIRONMENT_COMPLETE assets='+str(len(manifest)),flush=True)
