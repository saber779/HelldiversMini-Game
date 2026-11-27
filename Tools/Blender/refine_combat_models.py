"""Rebuild the Unity close meshes from the editable combat models.

blender -b --python-exit-code 1 --python Tools/Blender/refine_combat_models.py -- PROJECT [model names...]
The source layers and distant meshes are retained so the pass can be rerun.
"""
from pathlib import Path
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
import bpy
import bmesh
import json
import sys

sys.path.insert(0, str(Path(__file__).parent))
from game_art import Model, material

args = sys.argv[sys.argv.index('--') + 1:]
root = Path(args[0]).resolve()
selected = set(args[1:])
TAG = 'combat_finish'
ACCENT = 'Combat finish atlas'
bpy.context.preferences.filepaths.save_version = 0

# Finish colour, feature count, and the receiver patch size for each visual family.
# All dimensions below are applied to the existing model, never to gameplay data.
weapon_style = {
    'PrimaryLiberator': ('armor', 4, .74), 'PrimaryAdjudicator': ('green', 5, .92),
    'PrimaryDiligence': ('steel', 3, 1.00), 'PrimaryEruptor': ('ochre', 3, 1.05),
    'PrimaryPunisher': ('steel', 6, .78), 'PrimarySlugger': ('green', 5, .84),
    'PrimaryBreaker': ('ochre', 4, .90), 'PrimaryScorcher': ('optic', 4, .92),
    'PrimarySickle': ('optic', 6, .83),
    'SecondaryPeacemaker': ('steel', 4, .64), 'SecondaryRedeemer': ('armor', 6, .81),
    'SecondarySenator': ('ochre', 3, .70), 'SecondaryVerdict': ('steel', 3, 1.03),
    'TacticalMachineGun': ('green', 5, 1.08), 'TacticalStalwart': ('armor', 4, .92),
    'TacticalHeavyMachineGun': ('ochre', 6, 1.13), 'TacticalAutocannon': ('steel', 4, 1.08),
    'TacticalAntiMaterielRifle': ('green', 3, 1.11), 'TacticalGrenadeLauncher': ('ochre', 5, 1.04),
    'TacticalRailgun': ('optic', 5, .96), 'TacticalArcThrower': ('optic', 3, .95),
    'TacticalLaserCannon': ('optic', 6, 1.08), 'TacticalQuasar': ('optic', 4, 1.15),
    'TacticalFlamethrower': ('ochre', 5, 1.01), 'TacticalRecoillessRifle': ('green', 4, 1.05),
    'TacticalCommando': ('ochre', 4, 1.06), 'TacticalExpendableAT': ('armor', 3, .95),
    'TacticalSpear': ('optic', 3, 1.11), 'TacticalAirburstLauncher': ('ochre', 3, 1.12),
}
# Front/back service plates vary by chassis. Pairs are (bone, outward axis,
# fractional surface sample, fractional span, ribs, material). +Y faces forward.
robot_style = {
    'Trooper': [('Chest', -2, (.50,.58), (.61,.48), 4, 'steel'), ('Head Joint', 2, (.50,.68), (.63,.25), 0, 'armor'), ('Arm.L', -1, (.51,.74), (.65,.37), 2, 'ochre')],
    'RocketTrooper': [('Chest', -2, (.52,.51), (.70,.51), 4, 'armor'), ('Forearm.R', 1, (.52,.61), (.51,.37), 3, 'ochre'), ('Head Joint', 2, (.50,.67), (.61,.22), 0, 'steel')],
    'Berserker': [('Chest', -2, (.48,.52), (.71,.62), 5, 'steel'), ('Forearm.L', -1, (.48,.64), (.66,.27), 3, 'ochre'), ('Forearm.R', 1, (.48,.64), (.66,.27), 3, 'ochre')],
    'Devastator': [('Chest', 2, (.48,.66), (.65,.35), 3, 'armor'), ('Chest', -2, (.51,.69), (.60,.49), 5, 'steel'), ('Arm.L', -1, (.54,.75), (.56,.38), 3, 'steel')],
    'RocketDevastator': [('Chest', -2, (.47,.57), (.70,.40), 5, 'armor'), ('Arm.L', -1, (.56,.73), (.50,.36), 4, 'ochre'), ('Arm.R', 1, (.56,.73), (.50,.36), 4, 'ochre')],
    'ScoutStrider': [('Chest', 2, (.51,.59), (.75,.42), 3, 'armor'), ('Chest', -2, (.51,.57), (.49,.53), 4, 'steel'), ('Leg.L.0.Upper', -1, (.48,.54), (.56,.41), 2, 'ochre'), ('Leg.R.0.Upper', 1, (.48,.54), (.56,.41), 2, 'ochre')],
    'Hulk': [('Chest', -2, (.49,.62), (.59,.49), 7, 'steel'), ('Arm.L', -1, (.51,.69), (.59,.48), 4, 'armor'), ('Arm.R', 1, (.51,.68), (.57,.45), 3, 'ochre')],
    'AnnihilatorTank': [('Root', 3, (.48,.24), (.43,.37), 6, 'steel'), ('Turret Joint', -2, (.48,.62), (.62,.37), 5, 'armor'), ('Root', -1, (.46,.56), (.58,.45), 4, 'ochre'), ('Root', 1, (.46,.56), (.58,.45), 4, 'ochre')],
    'Gunship': [('Root', 3, (.51,.46), (.57,.47), 6, 'armor'), ('Wing.L', 3, (.46,.55), (.52,.37), 4, 'steel'), ('Wing.R', 3, (.54,.55), (.52,.37), 4, 'steel'), ('Turret Joint', -1, (.46,.59), (.49,.43), 3, 'ochre'), ('Turret Joint', 1, (.46,.59), (.49,.43), 3, 'ochre')],
}


def xyz(p):
    return (p[0], p[2], p[1])


def bounds(points):
    return tuple(Vector(f(p[i] for p in points) for i in range(3)) for f in (min, max))


class Surface:
    def __init__(self, obj, bone=None):
        local = obj.matrix_world
        pts = [local @ v.co for v in obj.data.vertices]
        if bone:
            idx = obj.vertex_groups[bone].index
            allowed = {v.index for v in obj.data.vertices if any(g.group == idx and g.weight >= .55 for g in v.groups)}
        else:
            allowed = set(range(len(pts)))
        if not allowed:
            raise ValueError(f'{obj.name}: no vertices for {bone}')
        self.lo, self.hi = bounds([pts[i] for i in allowed])
        faces = [tuple(p.vertices) for p in obj.data.polygons if all(i in allowed for i in p.vertices)]
        self.tree = BVHTree.FromPolygons(pts, faces)

    def sample(self, side, u, v):
        axis = abs(side)-1
        a,b = (i for i in range(3) if i != axis)
        origin = self.lo.lerp(self.hi,.5)
        origin[a],origin[b] = self.lo[a]+u*(self.hi-self.lo)[a], self.lo[b]+v*(self.hi-self.lo)[b]
        sign = 1 if side > 0 else -1
        outward = Vector((0,0,0)); outward[axis] = sign
        origin[axis] = (self.hi if sign > 0 else self.lo)[axis]+sign*.12
        point,normal,_,_ = self.tree.ray_cast(origin, -outward)
        if point is None or abs(normal.dot(outward)) < .33:
            return None
        return point, outward, a, b


def shaped_panel(m, name, center, normal, a, b, w, h, depth, bone, region):
    # Flat inner edge, smaller outer face. A real bevel catches the light at game scale.
    outline = [(-.38,-.5),(.34,-.5),(.5,-.27),(.5,.32),(.32,.5),(-.35,.5),(-.5,.28),(-.5,-.26)]
    verts, uv = [], []
    for level,scale in ((-.45,1),(.18,1),(.55,.85)):
        for u,v in outline:
            p = center + normal * (depth*level)
            p[a] += u*w*scale; p[b] += v*h*scale; verts.append(xyz(p))
            uv.append((.5+u*.61*scale,.5+v*.62*scale))
    faces = [tuple(range(7,-1,-1)),tuple(range(16,24))]
    faces += [(i+j*8,(i+1)%8+j*8,(i+1)%8+(j+1)*8,i+(j+1)*8) for i in range(8) for j in range(2)]
    obj = m.mesh(name,verts,faces,bone,region,uv)
    for poly in obj.data.polygons: poly.use_smooth = False
    return obj


def panel(m, surface, side, uv, span, ribs, region, bone, label, limit):
    # Probe the actual shell so these sit on the armor, including alternate chassis shapes.
    u,v = uv
    hits = [surface.sample(side, u+du, v+dv) for du,dv in ((0,0),(-.09,0),(.09,0),(0,-.08),(0,.08),(-.1,.09),(.1,-.09))]
    hit = next((h for h in hits if h is not None),None)
    if hit is None: return
    p,n,a,b = hit
    size = surface.hi-surface.lo
    w,h = min(limit[0],size[a]*span[0]), min(limit[1],size[b]*span[1])
    if min(w,h)<.012: return
    d = min(w,h)*.14
    shaped_panel(m,label+' gasket',p-n*d*.18,n,a,b,w*1.07,h*1.08,d,bone,'rubber')
    shaped_panel(m,label,p+n*d*.12,n,a,b,w,h,d,bone,region if region!='optic' else 'armor')
    if ribs:
        for i in range(ribs):
            c = p + n*d*.66
            c[a] += (-.32+.64*(i+.5)/ribs)*w; c[b] -= .06*h
            shaped_panel(m,label+' recessed channel',c,n,a,b,w*.30/ribs,h*.48,d*.31,bone,'rubber')
            if region=='optic':
                c[b] += .26*h
                shaped_panel(m,label+' energy witness',c+n*.001,n,a,b,w*.42/ribs,h*.13,d*.37,bone,'optic')
    for edge in (-1,1):
        c=p+n*d*.69; c[a]+=edge*w*.34; c[b]+=h*.32
        m.tube(label+' flush pin',[xyz(c-n*d*.12),xyz(c+n*d*.34)],[d*.39,d*.36],bone,'steel',8)


def baseline(obj, label):
    original = bpy.data.objects.get(label)
    if original is None:
        original=obj.copy();original.data=obj.data.copy();original.name=label
        bpy.context.scene.collection.objects.link(original)
    return original


def editor(base, rig, atlas=None):
    m=Model.__new__(Model); m.name=base.name; m.rig=rig; m.mat=atlas or base.data.materials[0]; m.parts=[]
    m.source=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
    return m


def rebuild(m, base, name):
    for part in m.parts:
        part[TAG]=True
        if base.data.uv_layers.active:
            part.data.uv_layers.active.name=base.data.uv_layers.active.name
        if m.rig:
            part.parent=m.rig
            mod=part.modifiers.new('Combat detail weights','ARMATURE');mod.object=m.rig
        part.hide_set(True);part.hide_render=True
    joined=m.join_export(name,[base]+m.parts)
    joined.hide_set(False);joined.hide_render=False
    return joined


def export(path, objects, body, skinned):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects: obj.hide_set(False);obj.select_set(True)
    bpy.context.view_layer.objects.active=body
    result=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,
        object_types={'ARMATURE','MESH'} if skinned else {'MESH','EMPTY'},
        axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=not skinned)
    if 'FINISHED' not in result: raise RuntimeError(str(path))


def reassemble_action(m, base, pieces):
    # These components exist both as editable objects and baked into the original
    # close mesh. Remove their exact faces before exporting the moving copy.
    def key(point): return tuple(round(x,4) for x in point)
    coords=set(key(o.matrix_world@v.co) for o in pieces for v in o.data.vertices)
    clean=base.copy();clean.data=base.data.copy();bpy.context.scene.collection.objects.link(clean)
    bm=bmesh.new();bm.from_mesh(clean.data)
    matches=[f for f in bm.faces if all(key(base.matrix_world@v.co) in coords for v in f.verts)]
    if len(matches)<len(pieces)*10:raise ValueError('Failed to split authored action mesh')
    bmesh.ops.delete(bm,geom=matches,context='FACES')
    bm.to_mesh(clean.data);bm.free()
    return clean


def equipment_shell(m, name, rows, bone, region):
    # Chamfered cross-sections, laid out from tail to nose, forming a single shell.
    vertices, uv = [], []
    for y,x,z,w,h in rows:
        for u,v in ((-.7,-1),(.7,-1),(1,-.68),(1,.68),(.7,1),(-.7,1),(-1,.68),(-1,-.68)):
            vertices.append((x+u*w,z+v*h,y))
            uv.append((.2+.6*(y-rows[0][0])/(rows[-1][0]-rows[0][0]),.5+.25*u+.06*v))
    n=len(vertices)
    faces=[tuple(range(7,-1,-1)),tuple(range(n-8,n))]
    faces += [(i+j*8,(i+1)%8+j*8,(i+1)%8+(j+1)*8,i+(j+1)*8)
              for i in range(8) for j in range(len(rows)-1)]
    obj=m.mesh(name,vertices,faces,bone,region,uv)
    for face in obj.data.polygons: face.use_smooth=False
    return obj


def robot_silhouette(m,name):
    if name=='Gunship':
        equipment_shell(m,'Sloped avionics shell',[(-.76,0,.32,.46,.16),(-.28,0,.40,.64,.21),(.30,0,.39,.55,.16),(.70,0,.32,.32,.10)],'Root','armor')
        for side in (-1,1):
            bone='Wing.L' if side<0 else 'Wing.R'
            equipment_shell(m,'Angular thrust nacelle',[(-.79,side*.99,.17,.22,.19),(-.57,side*1.01,.18,.33,.29),(.23,side*1.0,.19,.36,.31),(.56,side*.96,.17,.24,.22),(.72,side*.94,.15,.14,.13)],bone,'steel')
            equipment_shell(m,'Nacelle service spine',[(-.53,side*1.02,.47,.16,.07),(-.27,side*1.04,.51,.19,.085),(.22,side*1.02,.50,.145,.07),(.46,side*.99,.42,.10,.055)],bone,'armor')
            for i in range(3):
                m.box('Insulated nacelle vents',(side*1.05,.560-i*.006,-.48+i*.095),(.225,.030,.038),bone,'rubber',.006)
        return
    if name=='AnnihilatorTank':
        equipment_shell(m,'Slanted upper glacis',[(-.50,0,.81,1.15,.13),(.20,0,.85,1.24,.14),(1.25,0,.72,1.35,.12),(1.62,0,.62,1.26,.08)],'Root','armor')
        for side in (-1,1):
            equipment_shell(m,'Guarded turret shoulder',[(-.54,side*.58,1.19,.13,.17),(-.34,side*.60,1.20,.22,.24),(.35,side*.59,1.18,.22,.23),(.67,side*.53,1.13,.11,.14)],'Turret Joint','steel')
        return
    if name=='ScoutStrider':
        equipment_shell(m,'Angled forward shield',[(-.11,0,1.98,.39,.38),(.30,0,1.99,.60,.47),(.44,0,2.04,.54,.40)],'Chest','armor')
        for side in (-1,1):
            m.tube('Shield edge reinforcement',[(side*.49,1.72,.39),(side*.52,2.20,.39),(side*.38,2.47,.26)],[.037,.042,.031],'Chest','steel',8)
        return
    # Overlapping helmet plates keep the sensor front and the shoulder joints clear.
    if name in ('Trooper','RocketTrooper','Berserker','Devastator','RocketDevastator','Hulk'):
        b=m.rig.data.bones['Head Joint'].head_local
        heavy=name=='Hulk';w=.265 if heavy else .17
        equipment_shell(m,'Swept protective brow',[(b.y-.18,0,b.z+.08,w*.78,.078),(b.y-.05,0,b.z+.13,w,.093),(b.y+.11,0,b.z+.125,w*.91,.072),(b.y+.19,0,b.z+.095,w*.65,.041)],'Head Joint','armor')
    if name in ('Hulk','Devastator','RocketDevastator'):
        b=m.rig.data.bones['Chest'].head_local
        wide=.38 if name=='Hulk' else .25
        for side in (-1,1):
            equipment_shell(m,'Sloped breastplate corner',[(-.16,side*wide,b.z-.04,wide*.60,.20),(.17,side*wide,b.z-.01,wide*.75,.22),(.37,side*wide,b.z-.09,wide*.52,.136)],'Chest','steel')


def weapon(path, name):
    O=bpy.data.objects; rig=O[name]; old=O['WeaponBody']; far=O['WeaponBody_LOD1']
    sockets=[o for o in rig.children if o.type=='EMPTY']; anchors={o.name:o.matrix_world.copy() for o in sockets}
    base=baseline(old,'Combat finish source body'); base.hide_set(False)
    for obj in list(O):
        if obj.get(TAG) or obj == old or obj.name=='ShotCycle': O.remove(obj,do_unlink=True)
    m=editor(base,None); surf=Surface(base)
    color,count,scale=weapon_style[name]; pistol=name.startswith('Secondary')
    for side in (-1,1):
        # The right side remains clear of the animated action part. Top-side finish is visible in play.
        bounds_y=surf.hi.y-surf.lo.y; bounds_z=surf.hi.z-surf.lo.z
        y=.055 if not pistol else .12
        z=.103 if not pistol else .061
        u=(y-surf.lo.y)/bounds_y;v=(z-surf.lo.z)/bounds_z
        panel(m,surf,side,(u,v),(.13*scale,.14*scale),count,color,None,'Receiver service insert',(.19 if not pistol else .105,.078))
        if not pistol:
            panel(m,surf,side,(u+.19,v-.05),(.16*scale,.14), max(2,count-1),'armor',None,'Forward shroud scallops',(.21,.064))
    if pistol:
        # The fixed slide gets closely spaced grooves; the existing side action remains separate.
        panel(m,surf,3,(.48,.28),(.62,.18),count,color,None,'Slide grip relief',(.105,.093))
    else:
        panel(m,surf,3,(.48,.56),(.48,.12),count,color,None,'Top cover witness strip',(.12,.15))
    if not m.parts: raise ValueError(name+' no detected receiver surfaces')
    parts=len(m.parts)
    slide=pistol and name!='SecondarySenator'
    prefixes=('Upper receiver','Rear sight','Front sight','Receiver side plate') if slide else {
        'PrimaryPunisher':('Ribbed pump','Pump rib'), 'PrimarySlugger':('Gripped shotgun fore-end',)
    }.get(name,())
    moving=[o for o in O if o.type=='MESH' and prefixes and o.name.startswith(prefixes)]
    cycle=None
    if moving:
        clean=reassemble_action(m,base,moving)
        if slide:
            moving+=m.parts
            for part in m.parts: part[TAG]=True;part.hide_set(True);part.hide_render=True
            m.parts=[]
        cycle=m.join_export('ShotCycle',moving);cycle.parent=rig;cycle.hide_render=False
        body=rebuild(m,clean,'WeaponBody');O.remove(clean,do_unlink=True)
    else:
        if prefixes: raise ValueError(name+' missing moving source parts')
        body=rebuild(m,base,'WeaponBody')
    body.parent=rig
    export(root/f'Assets/Resources/Weapons/{name}.fbx',[rig,body,far,O['Magazine'],O['Bolt']]+sockets+([cycle] if cycle else []),body,False)
    assert all(o.matrix_world == anchors[o.name] for o in sockets),name+' changed anchors'
    base.hide_set(True);base.hide_render=True;far.hide_set(True);far.hide_render=True
    return body, far, parts


def robot(path,name):
    O=bpy.data.objects; rig=next(o for o in O if o.type=='ARMATURE');old=O[name+'_LOD0'];far=O[name+'_LOD1']
    base=baseline(old,'Combat finish source skin');base.hide_set(False)
    for obj in list(O):
        if obj.get(TAG) or obj==old: O.remove(obj,do_unlink=True)
    action=rig.animation_data.action if rig.animation_data else None
    slot=rig.animation_data.action_slot if action and hasattr(rig.animation_data,'action_slot') else None
    transforms={b.name:b.matrix_basis.copy() for b in rig.pose.bones}
    rest={b.name:b.matrix_local.copy() for b in rig.data.bones}
    if action: rig.animation_data.action=None
    for b in rig.pose.bones: b.matrix_basis=Matrix.Identity(4)
    bpy.context.view_layer.update()
    atlas=None
    if name in ('Trooper','Hulk','AnnihilatorTank'):
        atlas=bpy.data.materials.get(ACCENT)
        if atlas is None:
            folder=root/'Assets/Resources/Enemies/Roster/Surfaces'
            images=[bpy.data.images.load(str(folder/('Roster_'+n+'.png')),check_existing=False) for n in ('BaseColor','Normal','MetallicSmoothness')]
            for img in images[1:]:img.colorspace_settings.name='Non-Color'
            atlas=material(images);atlas.name=ACCENT
    m=editor(base,rig,atlas)
    panels=0
    for bone,side,uv,span,ribs,color in robot_style[name]:
        if bone not in base.vertex_groups: continue
        length_limit=(.46,.29) if name not in ('Gunship','AnnihilatorTank','Hulk') else (.84,.50)
        before=len(m.parts)
        panel(m,Surface(base,bone),side,uv,span,ribs,color,bone,bone+' service housing',length_limit)
        panels+=int(len(m.parts)>before)
    if panels<2: raise ValueError(f'{name}: only {panels} panels on shell')
    robot_silhouette(m,name)
    skin=rebuild(m,base,name+'_LOD0');skin.parent=rig
    export(root/f'Assets/Resources/Enemies/Roster/{name}/{name}.fbx',[rig,skin,far],skin,True)
    assert rest=={b.name:b.matrix_local.copy() for b in rig.data.bones},name+' changed rest pose'
    for obj in (base,skin,far):obj.hide_set(True);obj.hide_render=True
    for b in rig.pose.bones:b.matrix_basis=transforms[b.name]
    if action:
        rig.animation_data.action=action
        if slot:rig.animation_data.action_slot=slot
    if atlas:bpy.ops.file.pack_all()
    return skin,far,len(m.parts)


jobs = [(n,root/f'Art/Weapons/{n}.blend',weapon) for n in weapon_style]
jobs += [(n,root/f'Art/Enemies/{n}/{n}_Skeletal.blend',robot) for n in robot_style]
for name,path,run in jobs:
    if selected and name not in selected:continue
    bpy.ops.wm.open_mainfile(filepath=str(path))
    near,far,parts=run(path,name)
    bpy.ops.wm.save_as_mainfile(filepath=str(path))
    print('COMBAT_MODEL_READY',name,json.dumps({'nearTriangles':len(near.data.polygons),'farTriangles':len(far.data.polygons),'addedParts':parts}),flush=True)
