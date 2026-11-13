"""Anatomical layers and restrained mechanical construction on the existing game rigs."""
import bpy, math
from mathutils import Vector

def enrich(m, parts, rig, kind):
    if kind == 'Warrior':
        # Interleaved abdominal plates expose connective membrane between shells.
        for side, suffix in [(-1,'L'),(1,'R')]:
            for i in range(5):
                y=.13-i*.165
                m.plate('Overlapping pleural cuticle', (side*(.33-i*.025),.83-i*.012,y),
                        .105,.23,.065,'Thorax','ochre')
                m.tube('Recessed pleural connective tissue',
                       [(side*.27,.72,y+.06),(side*.36,.77,y),(side*.29,.73,y-.065)],
                       [.021,.017,.021],'Thorax','tissue',8)
            for i in range(3):
                bone='Leg.'+suffix+'.'+str(i)+'.Lower'
                if bone not in rig.data.bones: continue
                p=rig.data.bones[bone].head_local
                knee=Vector((p.x,p.z,p.y))
                m.ball('Knee arthrodial membrane',tuple(knee),(.056,.052,.055),bone,'tissue',12,8)
                for band in range(3):
                    q=knee+Vector((0,-.018+band*.016,0))
                    path=[tuple(q+Vector((math.cos(a)*.057,0,math.sin(a)*.051))) for a in [j*math.tau/16 for j in range(17)]]
                    m.tube('Flexible knee membrane fold',path,[.003]*17,bone,'rubber',5)
            jaw='Jaw.'+suffix;p=rig.data.bones[jaw].head_local
            m.ball('Mandibular adductor', (p.x,p.z,p.y),(.045,.044,.058),jaw,'tissue',14,8)
        for i in range(7):
            m.tube('Ventral abdominal fold', [(-.22,.64,-.13-i*.11),(0,.595,-.12-i*.11),(.22,.64,-.13-i*.11)],
                   [.013,.018,.013],'Thorax','tissue',8)
    else:
        # Double-acting cylinders and recessed drive shafts connect existing joints.
        for side,suffix in [(-1,'L'),(1,'R')]:
            upper=rig.data.bones['Arm.'+suffix]
            a=Vector((upper.head_local.x,upper.head_local.z,upper.head_local.y))
            b=Vector((upper.tail_local.x,upper.tail_local.z,upper.tail_local.y))
            offset=Vector((side*.037,0,-.055))
            m.tube('Upper arm hydraulic cylinder',[tuple(a+offset),tuple(a.lerp(b,.58)+offset)], [.026,.026],'Arm.'+suffix,'steel',12)
            m.tube('Hydraulic polished piston',[tuple(a.lerp(b,.50)+offset),tuple(b+offset)],[.012,.012],'Arm.'+suffix,'steel',10)
            for i in range(3):
                m.box('Recessed rib ventilation louvre',(side*.205,1.28-i*.066,.196),(.056,.018,.021),'Chest','rubber',.003)
            for i in range(5):
                m.ball('Chest seam weld bead',(side*(.024+i*.037),1.414-i*.012,.212),(.008,.006,.005),'Chest','steel',8,5)
            for level in [1.12,1.34]:
                m.tube('Recessed armour fastener',[(side*.175,level,.211),(side*.175,level,.219)],[.011,.011],'Chest','steel',6)
        m.box('Reactor identification plate',(0,1.155,-.196),(.12,.055,.009),'Chest','ochre',.003)
    print('ANATOMY_GEOMETRY_READY',kind,'newParts',len(m.parts),flush=True)

def bake_relief(near, folder, capture):
    """Bake a dense procedural relief source to the retained weighted game topology."""
    scene=bpy.context.scene
    high=near.copy();high.data=near.data.copy();scene.collection.objects.link(high)
    high.name='Sculpt relief source - authoring only'
    bpy.context.view_layer.objects.active=high
    for mod in list(high.modifiers): high.modifiers.remove(mod)
    sub=high.modifiers.new('Dense sculpt sampling','SUBSURF');sub.subdivision_type='SIMPLE';sub.levels=2
    bpy.ops.object.modifier_apply(modifier=sub.name)
    # Split-independent object-space relief remains continuous across UV seams.
    atlas=high.data.uv_layers.get('Atlas');tags=[.1]*len(high.data.vertices)
    for loop in high.data.loops: tags[loop.vertex_index]=atlas.data[loop.index].uv.y
    organic='Warrior' in near.name
    high.data.update()
    # Snapshot normals before moving vertices; querying them after each edit
    # forces an entire mesh normal rebuild per vertex on Blender 5.x.
    normals=[v.normal.copy() for v in high.data.vertices]
    print('SCULPT_SOURCE_READY',near.name,'vertices',len(normals),flush=True)
    for vertex,normal in zip(high.data.vertices,normals):
        p=vertex.co.copy();tag=tags[vertex.index]
        armor=.03<tag<.31 or .58<tag<.71
        tissue=.845<tag<.91
        if not armor and not tissue: continue
        if organic:
            ridge=math.sin(p.y*119+math.sin(p.x*35)*2.7+p.z*18)
            pores=math.sin(p.x*311+p.z*57)*math.sin(p.y*277-p.x*31)
            amount=(.0008*ridge+.00036*pores) if armor else .0016*math.sin(p.y*150+p.x*9)
        else:
            # Fine machining and shallow dings; no silhouette-scale deformation.
            amount=.00016*math.sin(p.x*420+p.z*13)+.00035*math.sin(p.x*87)*math.sin(p.y*79)
        vertex.co += normal*amount
    high.data.update();high.hide_render=False;high.hide_set(False)
    bpy.ops.object.select_all(action='DESELECT');near.hide_set(False);near.select_set(True);high.select_set(True)
    bpy.context.view_layer.objects.active=near
    scene.render.bake.use_selected_to_active=True;scene.render.bake.cage_extrusion=.009
    scene.render.bake.max_ray_distance=.04
    capture('Normal','NORMAL')
    scene.render.bake.use_selected_to_active=False
    print('SCULPT_NORMAL_BAKED',near.name,'sourceTriangles',len(high.data.polygons),flush=True)
    high.hide_render=True;high.hide_set(True)
    return high
