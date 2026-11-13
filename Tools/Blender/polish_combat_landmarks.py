"""Refine original core assets without replacing the user's player or enemy rigs.

Blender --background --python this_file -- PROJECT
"""
import sys, json, math
from pathlib import Path
import bpy
from mathutils import Quaternion

sys.path.insert(0, str(Path(__file__).parent))
import refine_landmark_elite_art as art

root = art.root
results = {}


def industrial_detail(m):
    # Maintenance stairs reach the existing 3.4 m gallery; preserve the loading portal.
    for side in (-1, 1):
        for step in range(11):
            y = .18 + step * .30
            z = 7.9 - step * .34
            art.box(m, 'Gallery grated stair', (side * 7.8, y, z), (1.25, .10, .38), 'steel', bevel=.01)
            for stripe in range(3):
                art.box(m, 'Stair anti slip insert', (side * 7.8, y + .057, z - .12 + stripe * .1),
                        (1.05, .015, .025), 'rubber', bevel=.002)
        for edge in (-.56, .56):
            x = side * 7.8 + edge
            art.tube(m, 'Stair railing', [(x, 1.13, 7.9), (x, 4.13, 4.5)], [.035, .035])
            for step in (0, 5, 10):
                y = .18 + step * .30; z = 7.9 - step * .34
                art.tube(m, 'Stair railing post', [(x, y, z), (x, y + .95, z)], [.028, .028])
        for z in (-3.7, -.8, 2.1):
            art.box(m, 'Roof cooling bank base', (side * 4.6, 7.6, z), (2.2, .18, 1.8), 'rubber')
            for fin in range(9):
                art.box(m, 'Cooling bank louvers', (side * 4.6 - .8 + fin * .2, 7.9, z),
                        (.06, .55, 1.5), 'steel', bevel=.008)
        art.tube(m, 'Connected drainage downpipe', [(side * 6.6, 7.2, -4.8), (side * 6.6, .4, -4.8),
                     (side * 6.6, .15, -5.2)], [.07] * 3, 'steel')
        art.box(m, 'Drain catch basin', (side * 6.6, .04, -5.4), (.75, .08, .9), 'rubber')


def brood_detail(m):
    for i in range(9):
        angle = i / 9 * math.tau + .21
        p = (math.sin(angle) * 2.8, .35, math.cos(angle) * 2.8)
        art.ball(m, 'Translucent brood gland', p, (.18, .17, .23), 'tissue', seg=12, rings=8)
        art.tube(m, 'Ground attached gland membrane',
                 [art.off(p, (-.18, -.12, -.16)), art.off(p, (0, -.14, .05)), art.off(p, (.17, -.12, .2))],
                 [.018, .028, .018], 'green', sides=6)
    for side in (-1, 1):
        art.tube(m, 'Entrance growth ridge', [(side * .68, .45, .12), (side * .83, .63, .30),
                     (side * .84, .66, .61)], [.035, .045, .015], 'ochre', sides=8)


def export_landmarks():
    for name, builder, extra in [('IndustrialFactory', art.factory, industrial_detail),
                                  ('TerminidNest', art.nest, brood_detail)]:
        art.clear(); m = art.Model(name, art.material(art.landmark_surfaces()))
        builder(m); extra(m)
        exports = [m.join_export(name + '_LOD' + str(i), m.parts, ratio)
                   for i, ratio in enumerate((1, .44, .16))]
        bpy.ops.object.select_all(action='DESELECT')
        for obj in exports: obj.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(root / f'Assets/Art/Landmarks/Source/{name}.fbx'),
            use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
            add_leaf_bones=False, bake_anim=False, apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_UNITS', use_mesh_modifiers=False)
        for obj in exports: obj.hide_render=True; obj.hide_set(True)
        bpy.ops.file.pack_all()
        bpy.ops.wm.save_as_mainfile(filepath=str(root / f'Art/Environment/Landmarks/{name}.blend'))
        art.studio_render(root / f'Art/CombatMapPolish/Previews/{name}.png', (0, 2, 0),
                          26 if name == 'IndustrialFactory' else 9, view=(.9, .7, 1.1))
        results[name] = {'parts': len(m.parts), 'lod_triangles': [len(o.data.polygons) for o in exports]}
        print('COMBAT_LANDMARK_READY', name, results[name], flush=True)


def yup(v): return (v.x, v.z, v.y)


def export_elites():
    for kind in ['Charger', 'BroodCommander', 'BileSpewer', 'Titan', 'Hulk', 'Devastator']:
        source = root / f'Art/Enemies/{kind}/{kind}_Skeletal.blend'
        bpy.ops.wm.open_mainfile(filepath=str(source))
        rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
        collection = next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
        for obj in list(collection.objects):
            if obj.get('combat_map_polish'): bpy.data.objects.remove(obj, do_unlink=True)
        parts = [o for o in collection.objects if o.type == 'MESH']
        before = {b.name: (list(b.head_local), list(b.tail_local)) for b in rig.data.bones}
        rig.animation_data.action = None
        for bone in rig.pose.bones:
            bone.rotation_mode = 'QUATERNION'; bone.rotation_quaternion = Quaternion()
            bone.location = (0, 0, 0); bone.scale = (1, 1, 1)
        bpy.context.scene.frame_set(1); bpy.context.view_layer.update()
        for obj in bpy.data.objects:
            if obj.type == 'MESH': obj.hide_render = obj not in parts
        m = art.Model.__new__(art.Model); m.name = kind; m.mat = parts[0].data.materials[0]
        m.source = collection; m.parts = []; m.rig = rig
        robot = kind in ('Hulk', 'Devastator')
        for bone in rig.data.bones:
            if 'Lower' not in bone.name: continue
            a = bone.head_local.lerp(bone.tail_local, .15)
            b = bone.head_local.lerp(bone.tail_local, .82)
            thickness = max(.012, bone.length * .035)
            # Joint sleeves and a connected tendon/cable follow the existing lower limb.
            art.tube(m, 'Protected joint tendon' if not robot else 'Lower limb hydraulic sleeve',
                     [yup(a), yup(a.lerp(b, .5)), yup(b)], [thickness, thickness * 1.25, thickness],
                     'tissue' if not robot else 'rubber', bone.name, sides=8)
        if robot:
            heavy = kind == 'Hulk'; cy = 1.67 if heavy else 1.34; depth = .95 if heavy else .52
            for side in (-1, 1):
                for row in range(4):
                    art.box(m, 'Rear reactor armoured heat fin',
                            (side * (.57 if heavy else .35), cy - .23 + row * .15, -depth * .94),
                            (.19 if heavy else .13, .055, .11), 'steel', 'Chest', bevel=.007)
                for row in range(3):
                    art.box(m, 'Unit hazard identity stripe', (side * (.40 if heavy else .24), cy + .32,
                            depth * .61 + .015 + row * .0001), (.12, .028, .018), 'ochre', 'Chest', bevel=.002)
                    # Separate stripes vertically; keep them inside the existing chest silhouette.
                    m.parts[-1].location.z += row * .05
        for obj in m.parts:
            obj['combat_map_polish'] = True; obj.parent = rig
            modifier = obj.modifiers.new('Preserved skeleton deformation', 'ARMATURE'); modifier.object = rig
        parts.extend(m.parts)
        for obj in list(bpy.data.objects):
            if obj.type == 'MESH' and obj.name in (kind + '_LOD0', kind + '_LOD1'):
                bpy.data.objects.remove(obj, do_unlink=True)
        near = m.join_export(kind + '_LOD0', parts); far = m.join_export(kind + '_LOD1', parts, .30)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in (near, far, rig): obj.hide_set(False); obj.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(root / f'Assets/Resources/Enemies/Roster/{kind}/{kind}.fbx'),
            use_selection=True, object_types={'ARMATURE', 'MESH'}, axis_forward='-Z', axis_up='Y',
            add_leaf_bones=False, bake_anim=False, apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_UNITS', use_mesh_modifiers=False)
        near.hide_render = True; near.hide_set(True); far.hide_render = True; far.hide_set(True)
        assert before == {b.name: (list(b.head_local), list(b.tail_local)) for b in rig.data.bones}
        assert len(far.data.polygons) < len(near.data.polygons) * .5
        for obj in m.parts:
            assert obj.vertex_groups and all(g.name in rig.data.bones for g in obj.vertex_groups)
        bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(source))
        # Render rest and attack using the preserved authored skeleton/actions.
        art.render_actions(kind, rig, parts)
        results[kind] = {'added_parts': len(m.parts), 'preserved_bones': len(before),
                         'lod_triangles': [len(near.data.polygons), len(far.data.polygons)]}
        print('COMBAT_ELITE_READY', kind, results[kind], flush=True)


(root / 'Art/CombatMapPolish/Previews').mkdir(parents=True, exist_ok=True)
export_landmarks(); export_elites()
(root / 'Art/CombatMapPolish/Models.asset.json').write_text(json.dumps(results, indent=2), encoding='utf-8')
print('COMBAT_MAP_ART_PASS', flush=True)
