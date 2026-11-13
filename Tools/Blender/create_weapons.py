"""Create the complete selectable weapon set, with independent reload parts."""
import sys, math, json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
import bpy
from game_art import Model, clear, atlas, material, point, studio_render
root=Path(sys.argv[sys.argv.index('--')+1])
folder=root/'Assets/Resources/Weapons'; art=root/'Art/Weapons'
names=['PrimaryLiberator','PrimaryPunisher','PrimaryDiligence','PrimaryScorcher',
       'SecondaryPeacemaker','SecondaryRedeemer','SecondarySenator','SecondaryVerdict',
       'TacticalMachineGun','TacticalLaserCannon','TacticalArcThrower','TacticalFlamethrower',
       'TacticalRailgun','TacticalAutocannon','TacticalGrenadeLauncher','TacticalAntiMaterielRifle',
       'TacticalHeavyMachineGun','TacticalRecoillessRifle','TacticalCommando',
       'PrimaryBreaker','PrimarySlugger','PrimaryAdjudicator','PrimarySickle','PrimaryEruptor',
       'TacticalStalwart','TacticalExpendableAT','TacticalSpear','TacticalQuasar','TacticalAirburstLauncher']
if '--only' in sys.argv:
    requested=sys.argv[sys.argv.index('--only')+1].split(',')
    if any(name not in names for name in requested): raise ValueError('Unknown weapon')
    names=requested
manifest=json.loads((art/'Weapons.asset.json').read_text(encoding='utf-8')) if (art/'Weapons.asset.json').exists() else {}
for name in names:
    clear(); images=atlas(folder/'Surfaces') if not (folder/'Surfaces/Roster_BaseColor.png').exists() else tuple(
        bpy.data.images.load(str(folder/'Surfaces'/(f+'.png'))) for f in ['Roster_BaseColor','Roster_Normal','Roster_MetallicSmoothness'])
    m=Model(name,material(images)); pistol=name.startswith('Secondary')
    width=.115 if pistol else .16; length=.28 if pistol else .57
    muzzle=.40 if pistol else .90
    if name in ['PrimaryDiligence','TacticalRailgun','TacticalAntiMaterielRifle','PrimaryEruptor','TacticalSpear']: muzzle=1.12
    if name in ['TacticalMachineGun','TacticalAutocannon','TacticalLaserCannon']: muzzle=1.04
    m.box('Upper receiver',(0,.045,.045),(width,.13,length),None)
    m.box('Lower receiver',(0,-.045,-.025),(width*.87,.065,length*.64),None)
    m.box('Rear pistol grip',(0,-.145,-.10),(width*.65,.18,.10),None,'rubber')
    # Open trigger guard formed by three slender members, with a visible trigger.
    m.box('Trigger guard bottom',(0,-.122,.005),(.032,.016,.12),None,'steel',.006)
    m.box('Trigger guard front',(0,-.087,.065),(.032,.07,.018),None,'steel',.005)
    m.box('Trigger',(0,-.08,.005),(.024,.055,.017),None,'steel',.004)
    for side in (-1,1):
        m.box('Receiver side plate '+str(side),(side*width*.51,.026,.01),(.012,.10,length*.78),None,'armor',.005)
        for z in [-.10,.12]:
            m.tube('Receiver pin',[(side*width*.50,.02,z),(side*width*.55,.02,z)],[.010,.010],None,'steel',8)
    if not pistol:
        m.box('Stock spine',(0,.02,-.39),(.09,.07,.27),None,'steel')
        m.box('Stock shoulder pad',(0,-.025,-.535),(.12,.20,.06),None,'rubber')
        m.box('Cheek rest',(0,.075,-.37),(.12,.05,.21),None,'rubber')
        m.box('Ventilated handguard',(0,.02,.39),(.16,.14,.32),None,'armor')
        for side in (-1,1):
            for i in range(5):
                m.box('Handguard cooling port',(side*.082,.04,.27+i*.055),(.008,.048,.034),None,'rubber',.002)
        m.box('Lower support rail',(0,-.06,.39),(.06,.025,.30),None,'steel',.005)
        for i in range(13):
            m.box('Picatinny tooth',(0,.125,-.15+i*.048),(.065,.018,.025),None,'steel',.004)
    m.tube('Barrel',[(0,.04,length*.5),(0,.04,muzzle-.06)],[.024 if pistol else .033]*2,None,'steel',16)
    m.tube('Muzzle brake',[(0,.04,muzzle-.075),(0,.04,muzzle)],[.042 if pistol else .05]*2,None,'rubber',16)
    # Dark bore is inset inside a bevelled outer muzzle ring.
    m.tube('Muzzle rim',[(0,.04,muzzle-.008),(0,.04,muzzle+.006)],[.045,.043],None,'steel',16)
    m.tube('Bore recess',[(0,.04,muzzle+.006),(0,.04,muzzle+.008)],[.023,.023],None,'rubber',16)
    m.box('Front sight',(0,.103,muzzle-.1),(.026,.07,.028),None,'steel',.004)
    m.box('Rear sight',(0,.13,-.06),(.065,.045,.035),None,'steel',.005)
    if name in ['PrimaryDiligence','TacticalAntiMaterielRifle','PrimaryEruptor']:
        m.box('Scope mount',(0,.15,.04),(.055,.08,.14),None,'rubber')
        m.tube('Long range scope',[(0,.225,-.15),(0,.225,.24)],[.058,.058],None,'rubber',20)
        for z in [-.15,.24]: m.tube('Scope lens rim',[(0,.225,z-.015),(0,.225,z+.015)],[.065,.065],None,'steel',20)
    elif not pistol:
        m.box('Reflex base',(0,.155,.04),(.07,.035,.10),None,'rubber')
        for x in [-.043,.043]: m.box('Reflex housing',(x,.20,.04),(.015,.10,.04),None,'steel',.003)
        m.box('Reflex arch',(0,.245,.04),(.095,.015,.04),None,'steel',.003)
    bolt=m.box('Bolt',(width*.57,.075,-.06),(.034,.035,.09),None,'steel',.006)
    mag_parts=[]
    start=len(m.parts)
    mag_center=(0,-.18,.10) if not pistol else (0,-.15,-.095)
    if name in ['TacticalAutocannon','TacticalGrenadeLauncher','TacticalMachineGun','TacticalHeavyMachineGun','TacticalStalwart','PrimaryBreaker']:
        m.tube('Magazine drum',[(-.095,-.20,.1),(.095,-.20,.1)],[.12,.12],None,'armor',24)
        for x in [-.10,.10]: m.tube('Drum cap',[(x-.005,-.20,.1),(x+.005,-.20,.1)],[.106,.106],None,'steel',20)
    elif name=='SecondarySenator':
        m.tube('Revolver cylinder',[(0,.04,-.065),(0,.04,.095)],[.075,.075],None,'steel',24)
        # Revolver loading component uses the same reload API with a coherent cylinder.
    else:
        m.box('Magazine body',mag_center,(.075 if pistol else .105,.19 if pistol else .245,.095 if pistol else .14),None,'armor')
        for side in [-1,1]:
            for i in range(3): m.box('Magazine rib',(side*(.039 if pistol else .055),mag_center[1]-.045+i*.048,mag_center[2]),(.009,.012,.075 if pistol else .115),None,'steel',.003)
        m.box('Magazine base',(mag_center[0],mag_center[1]-(.10 if pistol else .13),mag_center[2]),(.09 if pistol else .125,.022,.115 if pistol else .165),None,'rubber')
    mag_parts=m.parts[start:]
    # Unique silhouettes for shotgun, energy, arc, flamethrower and heavy support weapons.
    if name=='PrimaryPunisher':
        m.tube('Shotgun tubular magazine',[(0,-.035,.24),(0,-.035,muzzle-.12)],[.03,.03],None,'steel')
        m.box('Ribbed pump',(0,-.02,.42),(.175,.14,.24),None,'rubber')
        for i in range(7): m.box('Pump rib',(0,-.076,.33+i*.03),(.18,.015,.013),None,'steel',.003)
    if name in ['PrimaryScorcher','TacticalLaserCannon','TacticalRailgun','TacticalArcThrower']:
        for side in [-1,1]:
            m.box('Accelerator housing',(side*.11,.045,.65),(.045,.12,.44),None,'armor')
            for i in range(5): m.box('Radiator fin',(side*.14,.04,.42+i*.08),(.045,.11,.014),None,'steel',.004)
        m.box('Energy cell',(0,.12,-.07),(.12,.10,.17),None,'green')
    if name=='TacticalArcThrower':
        for side in [-1,1]: m.tube('Arc electrode',[(side*.09,.04,.78),(side*.11,.04,1.01)],[.024,.013],None,'steel')
    if name=='TacticalFlamethrower':
        for side in [-1,1]:
            m.tube('Fuel cylinder',[(side*.14,-.12,-.14),(side*.14,.13,-.14)],[.08,.08],None,'ochre',20)
            m.tube('Fuel line',[(side*.13,-.04,-.10),(side*.12,-.075,.18),(side*.045,-.04,.69)],[.015]*3,None,'rubber')
        m.tube('Igniter nozzle',[(.055,.01,.80),(.055,.01,.94)],[.012,.01],None,'steel')
    if name in ['TacticalMachineGun','TacticalAntiMaterielRifle','TacticalAutocannon']:
        for side in [-1,1]: m.tube('Folded bipod',[(side*.055,-.04,.62),(side*.10,-.10,.85)],[.015,.012],None,'steel')
    if name=='TacticalHeavyMachineGun':
        m.tube('Heavy barrel shroud',[(0,.04,.53),(0,.04,.85)],[.058,.058],None,'steel',20)
        for i in range(7): m.box('Cooling ribs',(0,.11,.53+i*.04),(.13,.018,.018),None,'armor',.003)
        m.box('Carry handle',(0,.25,.03),(.055,.045,.25),None,'rubber')
        for side in [-1,1]: m.tube('HMG bipod',[(side*.07,-.04,.56),(side*.15,-.13,.8)],[.017,.014],None,'steel')
    if name=='TacticalRecoillessRifle':
        m.tube('Launcher tube',[(0,.06,-.52),(0,.06,.87)],[.09,.09],None,'ochre',24)
        m.tube('Backblast vent',[(0,.06,-.6),(0,.06,-.5)],[.12,.09],None,'steel',24)
        m.box('Shoulder rest',(0,-.06,-.32),(.2,.07,.28),None,'rubber')
        for z in [-.42,.15,.73]: m.tube('Tube collar',[(0,.06,z),(0,.06,z+.03)],[.102,.102],None,'steel',24)
    if name=='TacticalCommando':
        for x in [-.072,.072]:
            for y in [-.025,.115]:
                m.tube('Rocket launch tube',[(x,y,-.36),(x,y,.89)],[.067,.067],None,'ochre',20)
                m.tube('Launch tube rim',[(x,y,.87),(x,y,.91)],[.073,.073],None,'steel',20)
        m.box('Four tube brace',(0,.045,.42),(.31,.31,.06),None,'armor')
    if name in ['PrimaryBreaker','PrimarySlugger']:
        m.tube('Shotgun lower tube',[(0,-.025,.23),(0,-.025,muzzle-.1)],[.029,.029],None,'steel',20)
        for i in range(8):m.box('Gripped shotgun fore-end',(0,-.055,.30+i*.028),(.18,.035,.018),None,'rubber',.004)
    if name=='PrimaryAdjudicator':
        m.box('Reinforced battle rifle receiver',(0,.06,-.03),(.19,.14,.43),None,'armor')
        m.box('Adjustable stock comb',(0,.115,-.37),(.14,.065,.24),None,'rubber')
    if name in ['PrimarySickle','TacticalQuasar']:
        for side in [-1,1]:
            m.box('Energy accelerator casing',(side*.105,.04,.52),(.065,.18,.58),None,'green')
            for i in range(9):m.box('Heat exchanger fin',(side*.15,.04,.27+i*.05),(.028,.17,.015),None,'steel',.003)
            m.tube('Power cable',[(side*.1,-.04,-.16),(side*.17,-.12,.06),(side*.13,-.10,.35)],[.018]*3,None,'rubber',12)
        m.box('Removable power cell',(0,-.13,.08),(.15,.16,.2),None,'ochre')
    if name=='PrimaryEruptor':
        m.tube('Heavy fluted barrel',[(0,.04,.52),(0,.04,1.04)],[.045,.045],None,'steel',24)
        m.box('Large ported brake',(0,.04,1.07),(.14,.11,.12),None,'steel')
    if name=='TacticalStalwart':
        m.box('Belt feed cover',(0,.15,.02),(.18,.06,.30),None,'armor')
        for i in range(7):m.tube('Linked cartridge',[(-.16-i*.014,-.03+i*.018,.06),(-.16-i*.014,-.03+i*.018,.16)],[.012,.009],None,'ochre',10)
    if name in ['TacticalExpendableAT','TacticalSpear','TacticalAirburstLauncher']:
        m.tube('Shoulder launcher casing',[(0,.065,-.50),(0,.065,muzzle-.025)],[.105,.105],None,'green',32)
        for z in [-.46,-.13,.34,muzzle-.08]:m.tube('Launch tube machined collar',[(0,.065,z),(0,.065,z+.035)],[.116,.116],None,'steel',32)
        m.box('Shoulder pad',(0,-.07,-.29),(.23,.07,.26),None,'rubber')
        if name=='TacticalSpear':
            m.box('Guidance electronics enclosure',(.13,.19,.08),(.17,.16,.35),None,'armor')
            m.tube('Guidance seeker optic',[(.13,.19,.23),(.13,.19,.29)],[.057,.057],None,'optic',24)
    static=[p for p in m.parts if p not in mag_parts and p!=bolt]
    main=m.join_export('WeaponBody',static); magazine=m.join_export('Magazine',mag_parts)
    magazine.location=point(mag_center)
    for vertex in magazine.data.vertices: vertex.co-=point(mag_center)
    bolt_center=point((width*.57,.075,-.06)); bolt.location=bolt_center
    for vertex in bolt.data.vertices: vertex.co-=bolt_center
    empty=bpy.data.objects.new(name,None); bpy.context.scene.collection.objects.link(empty)
    for p in [main,magazine,bolt]: p.parent=empty
    for label,p in [('MuzzleAnchor',(0,.04,muzzle+.008)),('SupportGrip',(0,-.06,.38 if not pistol else .08)),('RearGrip',(0,-.12,-.10))]:
        e=bpy.data.objects.new(label,None); bpy.context.scene.collection.objects.link(e); e.parent=empty; e.location=point(p)
    bpy.ops.object.select_all(action='DESELECT')
    for p in [empty]+list(empty.children): p.select_set(True)
    folder.mkdir(parents=True,exist_ok=True); art.mkdir(parents=True,exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(folder/(name+'.fbx')),use_selection=True,object_types={'MESH','EMPTY'},
        axis_forward='-Z',axis_up='Y',bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS')
    for p in [main,magazine]: p.hide_render=True; p.hide_set(True)
    # Bolt is one editable source component and remains visible in the source studio.
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D': area.spaces.active.shading.type='MATERIAL'; area.spaces.active.region_3d.view_distance=1.8
    bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(art/(name+'.blend')))
    manifest[name]={'editable_parts':len(m.parts),'triangles':sum(len(p.vertices)-2 for o in [main,magazine,bolt] for p in o.data.polygons),'muzzle_forward_metres':muzzle,'reload_parts':['Magazine','Bolt']}
    if name in ['PrimaryLiberator','PrimaryPunisher','SecondarySenator','TacticalMachineGun','TacticalArcThrower','TacticalAntiMaterielRifle']:
        studio_render(art/'Previews'/(name+'.png'),(0,0,.18),1.1)
    print('WEAPON_READY '+name,flush=True)
(art/'Weapons.asset.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('WEAPONS_COMPLETE count='+str(len(names)),flush=True)
