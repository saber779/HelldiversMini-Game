"""Editable Blender studies for the two front-line bugs, Tokai Teio and the Liberator."""
import math
import sys
from pathlib import Path
import bpy
import numpy as np
sys.path.insert(0, str(Path(__file__).parent))
from game_art import Model, material, point

root = Path(sys.argv[sys.argv.index('--')+1]).resolve()
resources = root / 'Assets/Resources'
art = root / 'Art/FieldPrecision'
bpy.context.preferences.filepaths.save_version = 0


def save_png(path, data, srgb=False):
    h, w = data.shape[:2]
    image = bpy.data.images.new(path.stem, width=w, height=h, alpha=True)
    image.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
    image.pixels.foreach_set(data.astype(np.float32).ravel())
    image.filepath_raw = str(path); image.file_format = 'PNG'; image.save()
    bpy.data.images.remove(image)


def rgba(rgb, a):
    return np.dstack((*rgb, a))


def normal(height, strength):
    dy, dx = np.gradient(height)
    n = np.stack((-dx*strength, -dy*strength, np.ones_like(dx)), axis=2)
    n /= np.linalg.norm(n, axis=2)[:, :, None]
    return np.dstack((n*.5+.5, np.ones_like(dx)))


def cuticle_maps(folder):
    folder.mkdir(parents=True, exist_ok=True)
    n = 1024
    y, x = np.mgrid[0:n, 0:n] / n
    noise = np.random.default_rng(18571).random((n,n)) - .5
    flow = np.sin(x*19+np.cos(y*45))*np.sin(y*61+x*9)
    grain = (flow+.25*np.sin(y*222+x*162)+noise*.14)
    ridges = (.5+.5*np.cos(y*650+x*55+flow*2)) ** 6
    pores = np.maximum(0,noise-.39)*7
    height = noise * .022
    colors = np.zeros((n,n,3)); gloss = np.zeros((n,n))
    for lo, hi, color, rough, relief in [(.03,.31,(.23,.16,.064),.76,.35),
            (.58,.71,(.37,.276,.128),.59,.23),(.84,.91,(.103,.034,.028),.36,.72)]:
        mask = (y>lo)&(y<hi)
        shade = .89 + grain*.15 - pores*.09
        colors[mask] = np.asarray(color)[None,:]*shade[mask,None] + (.036*ridges[mask])[:,None]
        gloss[mask] = 1-rough+flow[mask]*.063-noise[mask]*.018
        height[mask] += (ridges[mask]*.13 + grain[mask]*.065 - pores[mask]*.05)*relief
    black = np.zeros_like(x)
    save_png(folder/'BaseColor.png', np.dstack((colors, np.ones_like(x))), True)
    save_png(folder/'Normal.png', normal(height, 5.5))
    save_png(folder/'MetallicSmoothness.png', rgba((black,black,black),gloss))


def open_source(path):
    bpy.ops.wm.open_mainfile(filepath=str(path))
    bpy.context.preferences.filepaths.save_version = 0


def select(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.hide_set(False); obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def export(path, objects, animated=False):
    select(objects)
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward='-Z', axis_up='Y',
        object_types={'MESH','ARMATURE','EMPTY'}, add_leaf_bones=False, use_mesh_modifiers=False,
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_anim=animated,
        bake_anim_use_all_actions=animated, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0)


def detail_model(kind, folder):
    small = kind == 'Scavenger'
    open_source(root/('Art/Scavenger/Scavenger.blend' if small else 'Art/Enemies/Warrior/Warrior_Skeletal.blend'))
    rig = next(o for o in bpy.data.objects if o.type=='ARMATURE')
    near, far = (bpy.data.objects[kind+'_LOD'+str(i)] for i in (0,1))
    saved_action = rig.animation_data.action
    rig.animation_data.action = None
    for bone in rig.pose.bones: bone.matrix_basis.identity()
    bpy.context.view_layer.update()
    m = Model(kind + ' cuticle', material([bpy.data.images.load(str(folder/(name+'.png'))) for name in ('BaseColor','Normal','MetallicSmoothness')]))
    m.mat.name = 'FieldCuticle'; m.rig = rig
    # Add overlapping side scutes at existing articulation seams; the abdomen
    # stays exposed below rather than turning into another armoured sphere.
    for side in (-1, 1):
        for i in range(3):
            x, y, z, w, length, rise = ((.188,-.16-i*.146,.546-i*.019,.124,.23,.11) if small
                else (.322,-.02-i*.229,1.10-i*.034,.214,.35,.133))
            bone = 'Abdomen' if small else 'Abdomen.01' if i<2 else 'Abdomen.02'
            part = m.plate('Overlapping flank scute', (x*side,z,y), w,length,rise,bone,'armor')
            # Roll the exposed lip around the flank instead of adding a flat dorsal strip.
            for v in part.data.vertices:
                v.co.z -= (side*v.co.x-x)*.48
            for j in range(2):
                m.tube('Folded intersegmental membrane',[(side*(x+w*.68),z-.038-j*.034,y+.09),
                    (side*(x+w*.92),z-.059-j*.035,y+.042),(side*(x+w*.94),z-.065-j*.04,y-.027)],
                    [.017 if small else .026,.02 if small else .03,.011 if small else .016],bone,'tissue',7)
        jaw = 'Jaw.L' if side<0 else 'Jaw.R'
        for j in range(3):
            y = (.84 if small else 1.17) + j*(.052 if small else .068)
            x = (.127 if small else .171) - j*.017
            z = .391 if small else .91
            s = .76 if small else 1
            m.tube('Independent inner mandibular tooth',[(side*x,z,y),(side*(x-.026*s),z+.018*s,y+.019*s),
                (side*(x-.051*s),z+.027*s,y+.039*s)],[.022*s,.014*s,.003*s],jaw,'ochre',8)
        x,y,z=(.074,.835,.408) if small else (.109,1.16,.98)
        m.tube('Soft palp below mandible',[(side*x,z,y),(side*x*.83,z-.041,y+.046),
            (side*x*.59,z-.056,y+.111)],[x*.42,x*.27,x*.12],jaw,'tissue',9)
    for obj in m.parts:
        obj.parent = rig
        obj.data.uv_layers[0].name = near.data.uv_layers[0].name
    near.hide_set(False)
    polished = m.join_export(kind+'_FieldNear',[near]+m.parts)
    near.name = kind+'_BaseNear'; polished.name = kind+'_LOD0'
    polished.parent = rig
    if small:
        rig.animation_data.action = saved_action
        bpy.context.scene.frame_set(1)
    path = resources/('Enemies/Scavenger/Scavenger.fbx' if small else 'Enemies/Roster/Warrior/Warrior.fbx')
    export(path,[rig, polished, far],small)
    for obj in m.parts+[near,far]: obj.hide_set(True); obj.hide_render = True
    polished.hide_render = False
    bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(art/(kind+'_FieldStudy.blend')))
    print('FIELD_CUTICLE',kind,len(polished.data.polygons),len(far.data.polygons),flush=True)


def liberator():
    name='PrimaryLiberator'
    open_source(root/('Art/Weapons/'+name+'.blend'))
    receiver = bpy.data.objects['WeaponBody']; far = bpy.data.objects['WeaponBody_LOD1']; parent = bpy.data.objects[name]
    mag = bpy.data.objects['Magazine']; bolt = bpy.data.objects['Bolt']
    m = Model(name+' field details',receiver.data.materials[0])
    # A recessed annular crown keeps the tracer origin outside the visible bore.
    front = bpy.data.objects['MuzzleAnchor'].location.y-.002
    path = [(front-.065,.042),(front-.011,.052),(front+.003,.045),(front+.003,.017),(front-.029,.017)]
    vertices = [(r*math.cos(i*math.tau/24),.04+r*math.sin(i*math.tau/24),z) for z,r in path for i in range(24)]
    faces = [(k*24+i,k*24+(i+1)%24,(k+1)*24+(i+1)%24,(k+1)*24+i) for k in range(4) for i in range(24)]
    faces.append(tuple(4*24+i for i in range(24)))
    m.mesh('Counterbored muzzle crown',vertices,faces,None,'steel')
    m.box('Overmoulded left thumb shelf',(-.095,-.024,.182),(.051,.069,.205),None,'rubber',.008)
    for t in range(6):
        m.box('Thumb rest wet-grip ribs',(-.123,-.029,.106+t*.029),(.014,.035,.014),None,'armor',.002)
    for side in (-1,1):
        m.box('Charging handle guide', (side*.099,.108,-.084),(.027,.018,.125),None,'steel',.003)
        m.box('Receiver worn panel', (side*.096,.055,.095),(.009,.050,.105),None,'ochre',.002)
    receiver.hide_set(False)
    body=m.join_export('Liberator field upper',[receiver]+m.parts); body.parent=parent
    receiver.name='WeaponBody_Base'; body.name='WeaponBody'
    bpy.data.objects['SupportGrip'].location = point((-.075,-.055,.145))
    export(resources/'Weapons/PrimaryLiberator.fbx',[parent,body,far,mag,bolt]+[o for o in parent.children if o.type=='EMPTY'])
    for obj in m.parts+[receiver,far]: obj.hide_set(True); obj.hide_render=True
    for obj in (body,mag,bolt): obj.hide_render=False
    bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(art/'PrimaryLiberator_FieldStudy.blend'))


def outfit():
    source=resources/'Player/TokaiTeio'; dest=source/'refined'
    im=bpy.data.images.load(str(source/'textures/tex_bdy1003_00_diff.png')); w,h=im.size
    rgb=np.array(im.pixels[:],dtype=np.float32).reshape(h,w,4)[:,:,:3]
    y,x=np.mgrid[0:h,0:w]; r,g,b=rgb.transpose(2,0,1)
    luma=rgb.mean(axis=2)
    gold=(r>g*1.15)&(g>b*1.5)&(r>.3)&(b<.16)
    skin=(r>g*1.03)&(g>b*1.03)&(b>.14)&(r>.3)&(~gold)
    leather=(luma<.085)&(~skin)&(~gold); fabric=(~skin)&(~gold)&(~leather)
    weave=np.sin((x+y)*1.86)*np.sin((x-y)*1.89)
    pebble=np.random.default_rng(1003).random((h,w))-.5
    seam=np.minimum(1,np.linalg.norm(np.stack(np.gradient(luma)),axis=0)*13)
    seam*= (~skin)&(luma>.024)
    stitch=(np.sin(x*.96+y*.85)>.30)*seam
    height=fabric*(weave*.038 + .06*stitch) + leather*(pebble*.039+seam*.07) + gold*seam*.019
    gloss=np.select([fabric,leather,skin,gold],[.23+weave*.024,.40+pebble*.019,.37,.64],default=.29)
    metal=gold*.37; black=np.zeros_like(luma)
    save_png(dest/'body_Normal.png',normal(height,2.2))
    save_png(dest/'body_MetallicSmoothness.png',rgba((metal,black,black),gloss))
    open_source(root/'Art/Player/TokaiTeio_Refined.blend')
    for im in bpy.data.images:
        path=dest/Path(im.filepath).name
        if path.name in ('body_Normal.png','body_MetallicSmoothness.png'):
            if im.packed_file: im.unpack(method='REMOVE')
            im.filepath=str(path); im.reload(); im.pack()
    bpy.ops.wm.save_as_mainfile(filepath=str(art/'TokaiTeio_FieldStudy.blend'))


if __name__ == '__main__':
    folder=resources/'Enemies/Roster/Surfaces/FieldCuticle'
    cuticle_maps(folder)
    for kind in ('Scavenger','Warrior'): detail_model(kind,folder)
    liberator(); outfit()
