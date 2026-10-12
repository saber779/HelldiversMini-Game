"""Distinct editable, weighted models for all remaining enemy classes."""
import sys, math, json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
import bpy
from mathutils import Vector, Euler
from game_art import Model, clear, atlas, material, point, studio_render
root=Path(sys.argv[sys.argv.index('--')+1])
folder=root/'Assets/Resources/Enemies/Roster'; art=root/'Art/Enemies'
bugs=['Warrior','Charger','Hunter','BileSpewer','Titan','HiveGuard','BroodCommander','Stalker','Shrieker','PheromoneCaller']
robots=['Trooper','Berserker','Devastator','ScoutStrider','Hulk','RocketTrooper','RocketDevastator','AnnihilatorTank','Gunship']
manifest={}
def offset(a,b): return tuple(a[i]+b[i] for i in range(3))
def leg(m,prefix,hip,knee,foot,r,region,mechanical):
    m.bone(prefix+'.Upper',hip,knee,'Root'); m.bone(prefix+'.Lower',knee,foot,prefix+'.Upper')
    m.bone(prefix+'.Foot',foot,offset(foot,(0,.1,0)),prefix+'.Lower')
    m.legs.append(prefix)
    m.ball(prefix+' hip bearing',hip,(r*1.2,)*3,'Root','rubber',16,8)
    if mechanical:
        m.tube(prefix+' thigh piston',[hip,knee],[r*.7,r*.7],prefix+'.Upper','steel')
        m.box(prefix+' thigh armour',tuple((hip[i]+knee[i])*.5 for i in range(3)),(r*2.2,abs(hip[1]-knee[1])*.8,r*1.8),prefix+'.Upper',region)
        m.tube(prefix+' shin actuator',[knee,foot],[r*.58,r*.46],prefix+'.Lower','steel')
        m.box(prefix+' shin armour',tuple((knee[i]+foot[i])*.5 for i in range(3)),(r*1.8,abs(knee[1]-foot[1])*.8,r*1.8),prefix+'.Lower',region)
        m.box(prefix+' boot',offset(foot,(0,-.035,.045)),(r*2.2,.14,r*3),prefix+'.Foot','rubber')
        m.tube(prefix+' knee bearing',[offset(knee,(-r,0,0)),offset(knee,(r,0,0))],[r*.9,r*.9],prefix+'.Lower','steel',16)
    else:
        mid=tuple((hip[i]+knee[i])*.5 for i in range(3))
        m.tube(prefix+' femur',[hip,offset(mid,(0,r*.4,0)),knee],[r,r*1.12,r*.55],prefix+'.Upper',region,14)
        m.ball(prefix+' knee membrane',knee,(r*.59,)*3,prefix+'.Lower','tissue',16,8)
        m.tube(prefix+' tibia',[knee,tuple((knee[i]+foot[i])*.5 for i in range(3)),foot],[r*.54,r*.5,r*.23],prefix+'.Lower',region)
        m.tube(prefix+' hooked claw',[foot,offset(foot,(0,-.025,r*1.4)),offset(foot,(0,-.035,r*2.2))],[r*.25,r*.14,.003],prefix+'.Foot','rubber')
        m.tube(prefix+' spur',[mid,offset(mid,(math.copysign(r*1.1,hip[0]),r*.6,-r*.4))],[r*.26,.002],prefix+'.Upper','ochre',8)

selected=sys.argv[sys.argv.index('--')+2:]
for name in [kind for kind in bugs+robots if not selected or kind in selected]:
    clear(); images=atlas(folder/'Surfaces') if not (folder/'Surfaces/Roster_BaseColor.png').exists() else tuple(
        bpy.data.images.load(str(folder/'Surfaces'/(f+'.png'))) for f in ['Roster_BaseColor','Roster_Normal','Roster_MetallicSmoothness'])
    m=Model(name,material(images)); m.bone('Root',(0,0,0),(0,.2,0))
    vehicle=name in ['AnnihilatorTank','Gunship']
    if name in bugs:
        titan=name=='Titan'; charger=name=='Charger'; spewer=name in ['BileSpewer','PheromoneCaller']
        warrior=name in ['Warrior','HiveGuard','BroodCommander']; hunter=not (titan or charger or spewer or warrior)
        height=3.5 if titan else 1.12 if charger else .99 if spewer else 1.05 if name=='BroodCommander' else .82 if warrior else .63
        width=1.55 if titan else 1.05 if charger else .84 if spewer else .54 if warrior else .40
        length=3.0 if titan else 2.7 if charger else 2.15 if spewer else 1.75 if warrior else 1.4
        cy=height; center=(0,cy,-.22 if not spewer else -.4)
        region='armor' if charger else 'green' if warrior or titan or spewer else 'ochre'
        body_r=(width*(.66 if spewer else 1),.50 if charger else .35 if spewer else .45 if titan else .26 if warrior else .17,length*(.32 if spewer else .43))
        m.ball('Soft jointed abdomen',center,body_r,'Root','tissue',24,12)
        if spewer:
            m.ball('Large bile reservoir',(0,cy,-.68),(.78,.67,.98),'Root','green',32,16)
            for side in [-1,1]:
                for i in range(5): m.tube('Raised reservoir vein',[(side*.25,cy+.47,-1.25+i*.3),(side*.52,cy+.4,-1.18+i*.3),(side*.72,cy+.2,-1.1+i*.3)],[.023,.028,.018],'Root','tissue')
            if name=='PheromoneCaller':
                # A recognisable stationary sentinel: orange glands and upright dorsal vents.
                for side in [-1,1]:
                    for i in range(3):
                        p=(side*.42,cy+.40,-.9+i*.32)
                        m.ball('Amber pheromone gland',p,(.19,.21,.20),'Root','ochre',20,10)
                        m.tube('Pheromone exhaust stalk',[p,offset(p,(side*.10,.30,-.06)),offset(p,(side*.07,.48,.02))],
                               [.10,.075,.065],'Root','rubber',14)
                        m.ball('Vent rim',offset(p,(side*.07,.48,.02)),(.09,.04,.09),'Root','ochre',16,8)
        else:
            for i in range(6):
                z=center[2]+length*(.28-i*.12)
                w=width*(.85 if charger else .8)*(1-.35*(i/6)**2)
                m.plate('Overlapping dorsal plate '+str(i),(0,cy+.17,z),w,length*.29,.44 if charger else .32 if titan else .18,'Root',region)
                if not charger:
                    m.tube('Dorsal crest spine',[(0,cy+.36,z),(0,cy+.55 if not titan else cy+.85,z-.13)],[.06 if not titan else .13,.002],'Root','ochre',10)
        hz=1.85 if titan else 1.25 if charger else 1.12 if spewer else .82 if warrior else .73
        hy=3.6 if titan else 1.12 if charger else .9 if spewer else 1.03 if warrior else .68
        head=(0,hy,hz); hs=.48 if titan else .44 if charger else .285 if warrior else .22
        m.bone('Head Joint',head,offset(head,(0,.2,0)),'Root')
        m.ball('Wedge cranial armour',head,(hs,hs*.54,hs*1.1),'Head Joint',region,24,12)
        m.plate('Cranial brow ridge',offset(head,(0,hs*.39,.04)),hs*.9,hs*1.8,hs*.23,'Head Joint','ochre' if hunter else region)
        for side,suffix in [(-1,'L'),(1,'R')]:
            m.ball('Compound eye '+suffix,offset(head,(side*hs*.88,hs*.12,hs*.4)),(hs*.14,hs*.12,hs*.25),'Head Joint','rubber',18,10)
            jaw=offset(head,(side*hs*.6,-hs*.24,hs*.65)); m.bone('Jaw.'+suffix,jaw,offset(jaw,(0,.1,0)),'Head Joint')
            m.tube('Curved mandible '+suffix,[jaw,offset(jaw,(side*hs*.35,-hs*.1,hs*.6)),offset(jaw,(-side*hs*.45,0,hs*.95))],
                   [hs*.18,hs*.15,.003],'Jaw.'+suffix,'rubber',14)
            for i in range(3): m.tube('Mandible tooth',[offset(jaw,(side*hs*.1,0,hs*(.3+i*.16))),offset(jaw,(-side*hs*.25,0,hs*(.36+i*.16)))],[hs*.065,.002],'Jaw.'+suffix,'ochre',8)
            antenna=offset(head,(side*hs*.55,hs*.45,hs*.35)); m.bone('Antenna.'+suffix,antenna,offset(antenna,(0,.1,0)),'Head Joint')
            m.tube('Sensory antenna '+suffix,[antenna,offset(antenna,(side*hs*.6,hs*.3,hs*.7)),offset(antenna,(side*hs*.65,hs*.4,hs*1.25))],[hs*.04,hs*.03,.003],'Antenna.'+suffix,'ochre',10)
        pairs=2 if titan or charger else 3
        for side,suffix in [(-1,'L'),(1,'R')]:
            for i in range(pairs):
                z=length*(.26-i*.52/(pairs-1))+center[2]
                hip=(side*width*.7,cy-body_r[1]*.4,z)
                knee=(side*width*(1.5 if titan else 1.12 if charger else 1.4),cy*(.64 if titan else .53),z*1.15)
                foot=(side*width*(2.2 if titan else 1.3 if charger else 1.9),.065,z*1.55)
                r=.20 if titan else .22 if charger else .11 if spewer else .095 if warrior else .067
                leg(m,'Leg.'+suffix+'.'+str(i),hip,knee,foot,r,region,False)
        if warrior:
            for side,suffix in [(-1,'L'),(1,'R')]:
                shoulder=(side*.44,cy+.13,.45); elbow=(side*.8,cy-.15,.95)
                m.bone('Arm.'+suffix,shoulder,elbow,'Root'); m.bone('Forearm.'+suffix,elbow,offset(elbow,(0,.1,0)),'Arm.'+suffix)
                m.tube('Raptorial arm',[shoulder,elbow],[.13,.09],'Arm.'+suffix,region)
                m.tube('Swept scythe',[elbow,offset(elbow,(side*.04,.16,.36)),offset(elbow,(-side*.2,.46,.59))],[.125,.105,.003],'Forearm.'+suffix,'rubber',16)
                for i in range(4): m.tube('Scythe serration',[offset(elbow,(0,.08+i*.07,.10+i*.10)),offset(elbow,(-side*.11,.10+i*.07,.13+i*.10))],[.03,.002],'Forearm.'+suffix,'ochre',8)
        if name=='HiveGuard':
            for side in [-1,1]: m.plate('Frontal shield plate',(side*.32,1.12,.72),.35,.83,.27,'Root','armor')
        if name=='BroodCommander':
            for i in range(5):
                x=(i-2)*.095
                m.tube('Commander cranial crown',[(x,hy+.14,hz),(x,hy+.47-abs(x)*.5,hz-.12)],[.055,.003],'Head Joint','rubber')
            m.ball('Commander swollen abdomen',(0,cy,-.83),(.54,.3,.56),'Root','tissue')
        if hunter:
            for side,suffix in [(-1,'L'),(1,'R')]:
                origin=(side*.32,.78,-.12); m.bone('Wing.'+suffix,origin,offset(origin,(0,.16,0)),'Root')
                span=1.75 if name=='Shrieker' else .82 if name=='Stalker' else .48
                # A real tapered membrane with a rib structure, distinct from the crawler body.
                m.mesh('Swept wing membrane '+suffix,[origin,offset(origin,(side*span,.18,-.24)),offset(origin,(side*span*.65,-.08,-.86)),offset(origin,(side*.05,-.05,-.64))],[(0,1,2),(0,2,3)],'Wing.'+suffix,'ochre',[(0,0),(1,.2),(.8,1),(0,1)])
                for tip in [(side*span,.18,-.24),(side*span*.65,-.08,-.86)]:
                    m.tube('Wing structural rib',[origin,offset(origin,tip)],[.045,.012],'Wing.'+suffix,region,10)
        if charger:
            m.ball('Rear exposed weakpoint',(0,.94,-1.28),(.55,.33,.45),'Root','ochre',24,12)
            m.plate('Heavy frontal impact shield',(0,1.22,1.18),.65,.92,.38,'Head Joint','armor')
        if titan:
            m.ball('Underside bile gland',(0,3.12,-.38),(.67,.3,1.04),'Root','green',28,14)
        if spewer or titan:
            m.tube('Acid mouth nozzle',[offset(head,(0,-.12,.1)),offset(head,(0,-.24,hs*1.3))],[hs*.27,hs*.21],'Head Joint','tissue',16)
        focus=(0,cy*.65,0); diameter=max(width*3,length,cy*1.5)
    elif not vehicle:
        hulk=name=='Hulk'; strider=name=='ScoutStrider'; heavy=name in ['Devastator','RocketDevastator'] or hulk
        berserker=name=='Berserker'; width=1.65 if hulk else 1.08 if strider else .98 if heavy else .62
        cy=1.67 if hulk else 1.94 if strider else 1.34 if heavy else 1.19
        ch=1.2 if hulk else .86 if strider else .85 if heavy else .64; depth=.95 if hulk else .8 if strider else .52 if heavy else .33
        m.box('Load bearing torso',(0,cy,0),(width,ch,depth),'Root','rubber')
        m.box('Chamfered breastplate',(0,cy+.03,depth*.48),(width*.86,ch*.76,.12),'Root','armor')
        for side in [-1,1]:
            m.box('Chest raised border',(side*width*.45,cy,depth*.5),(.06,ch*.8,.07),'Root','steel')
            m.box('Hip armour',(side*width*.3,cy-ch*.65,0),(width*.36,.18,depth*.85),'Root')
            for i in range(3): m.box('Chest vent',(side*width*.23,cy+.10-i*.055,depth*.55),(width*.25,.025,.015),'Root','rubber',.004)
        m.tube('Spine piston',[(0,cy-ch*.7,-.05),(0,cy-ch*.3,-.05)],[width*.09,width*.09],'Root','steel')
        hy=2.3 if hulk else 2.12 if strider else 1.82 if heavy else 1.72 if berserker else 1.62
        head=(0,hy,.31 if strider else .08); hs=.28 if hulk else .24 if strider else .18
        m.bone('Head Joint',head,offset(head,(0,.2,0)),'Root')
        m.box('Recessed skull',(0,hy,head[2]),(hs*2,hs*1.65,hs*1.6),'Head Joint','steel')
        m.box('Dark optics slit',offset(head,(0,.012,hs*.85)),(hs*1.6,hs*.36,.025),'Head Joint','rubber',.005)
        for side in [-1,1]: m.box('Red optical lens',offset(head,(side*hs*.42,.015,hs*.94)),(hs*.35,.035,.012),'Head Joint','optic',.003)
        m.box('Jaw vent',offset(head,(0,-hs*.43,hs*.83)),(hs,.035,.025),'Head Joint','rubber',.004)
        m.box('Rear reactor',(0,cy,-depth*.66),(width*.64,ch*.67,depth*.4),'Root','steel')
        for i in range(5): m.box('Reactor cooling slit',(0,cy-ch*.25+i*ch*.12,-depth*.89),(width*.5,.026,.013),'Root','rubber',.004)
        for side,suffix in [(-1,'L'),(1,'R')]:
            hip=(side*width*.3,1.61 if strider else 1.06 if hulk else .87,-.03)
            knee=(side*width*.39,.88 if strider else .56 if hulk else .43,-.34 if strider else .05)
            foot=(side*width*.42,.11,.22 if strider else .16)
            leg(m,'Leg.'+suffix+'.0',hip,knee,foot,.27 if hulk else .17 if strider else .12,'armor',True)
            if not strider:
                shoulder=(side*width*.68,cy+ch*.28,0); elbow=offset(shoulder,(side*.06,-ch*.48,.14))
                m.bone('Arm.'+suffix,shoulder,elbow,'Root'); m.bone('Forearm.'+suffix,elbow,offset(elbow,(0,.1,0)),'Arm.'+suffix)
                m.box('Shoulder pauldron',shoulder,(width*.36,ch*.33,depth*.95),'Arm.'+suffix)
                m.tube('Upper arm actuator',[shoulder,elbow],[.18 if heavy else .08]*2,'Arm.'+suffix,'steel')
                m.ball('Elbow rotary joint',elbow,(.15 if heavy else .09,)*3,'Forearm.'+suffix,'rubber',18,10)
                if berserker or (hulk and side<0):
                    blade=offset(elbow,(0,-.08,.4)); size=.98 if hulk else .77
                    m.box('Chainblade central guide',blade,(.09,.19,size),'Forearm.'+suffix,'steel')
                    for i in range(14):
                        for s in [-1,1]: m.box('Chainblade cutting tooth',offset(blade,(0,s*.11,(i/13-.5)*size)),(.13,.042,.038),'Forearm.'+suffix,'steel',.006)
                elif heavy and side>0:
                    for i in range(6):
                        a=i/6*math.tau; p=offset(elbow,(math.cos(a)*.095,math.sin(a)*.095,.1))
                        m.tube('Rotary cannon barrel',[p,offset(p,(0,0,.64))],[.027,.027],'Forearm.'+suffix,'steel')
                    m.tube('Cannon collar',[offset(elbow,(0,0,.10)),offset(elbow,(0,0,.17))],[.145,.145],'Forearm.'+suffix,'armor',20)
                else:
                    m.box('Forearm armour',offset(elbow,(0,-.10,.15)),(.17,.19,.29),'Forearm.'+suffix)
                    m.box('Robot fingers',offset(elbow,(0,-.17,.30)),(.12,.055,.11),'Forearm.'+suffix,'rubber')
                    if side>0:
                        m.box('Rifle receiver',offset(elbow,(0,-.09,.43)),(.13,.14,.38),'Forearm.'+suffix,'rubber')
                        m.tube('Rifle barrel',[offset(elbow,(0,-.07,.55)),offset(elbow,(0,-.07,.97))],[.031,.031],'Forearm.'+suffix,'steel')
                        m.box('Rifle magazine',offset(elbow,(0,-.24,.39)),(.09,.23,.12),'Forearm.'+suffix)
            m.tube('Exhaust stack',[(side*width*.28,cy+.15,-depth*.58),(side*width*.28,cy+ch*.68,-depth*.58)],[.095 if heavy else .042]*2,'Root','steel',14)
        if strider:
            m.box('Walker front shield',(0,cy+.08,.5),(1.18,.83,.13),'Root')
            for side in [-1,1]: m.tube('Walker cannon',[(side*.22,1.58,.33),(side*.22,1.58,1.04)],[.06,.05],'Root','steel')
        if name=='Devastator': m.box('Ballistic shield',(-.82,1.12,.57),(.64,1.32,.15),'Arm.L')
        if name in ['RocketTrooper','RocketDevastator']:
            for side in [-1,1]:
                m.box('Shoulder missile rack',(side*width*.68,cy+.5,-.03),(.33,.31,.44),'Root')
                for i in range(3): m.tube('Launcher tube',[(side*width*.68+(i-1)*.085,cy+.5,-.23),(side*width*.68+(i-1)*.085,cy+.5,.40)],[.032,.032],'Root','rubber',12)
        if berserker:
            for i in range(5): m.tube('Back trophy spike',[((i-2)*.11,cy+.24,-.20),((i-2)*.16,cy+.56,-.28)],[.045,.003],'Root','steel')
        focus=(0,cy*.65,0); diameter=3.3 if hulk else 2.55
    else:
        tank=name=='AnnihilatorTank'; head=(0,1.22,.10) if tank else (0,.25,.56)
        m.bone('Turret Joint',head,offset(head,(0,.2,0)),'Root')
        m.box('Armoured vehicle hull',(0,.61 if tank else .15,0),(2.6,.68,3.5) if tank else (1.5,.43,1.7),'Root')
        m.box('Rotating sensor turret',head,(1.5,.5,1.5) if tank else (.65,.36,.58),'Turret Joint')
        m.box('Target acquisition optics',offset(head,(0,.04,.78 if tank else .31)),(.37,.06,.025),'Turret Joint','optic',.006)
        if tank:
            m.tube('Long cannon',[(0,1.25,.72),(0,1.25,3.02)],[.105,.105],'Turret Joint','steel',20)
            for i in range(5): m.tube('Cannon reinforcement sleeve',[(0,1.25,.82+i*.37),(0,1.25,.88+i*.37)],[.14,.14],'Turret Joint','armor',20)
            for side in [-1,1]:
                m.box('Track housing',(side*1.35,.36,0),(.58,.61,3.5),'Root','rubber')
                for i in range(16):
                    for y in [.075,.67]: m.box('Individual track shoe',(side*1.35,y,-1.65+i*.22),(.64,.075,.14),'Root','steel',.01)
                for i in range(7): m.tube('Road wheel',[(side*1.54,.34,-1.35+i*.45),(side*1.66,.34,-1.35+i*.45)],[.215,.215],'Root','armor',20)
                m.box('Hull side armour',(side*1.02,.69,0),(.14,.36,3.3),'Root')
            for i in range(8): m.box('Rear engine grille',(0,.978,-1.15+i*.06),(.95,.02,.028),'Root','rubber',.005)
        else:
            for side,suffix in [(-1,'L'),(1,'R')]:
                wing=(side*.7,.20,0); m.bone('Wing.'+suffix,wing,offset(wing,(0,.1,0)),'Root')
                m.box('Wing spar',wing,(1.0,.11,.48),'Wing.'+suffix)
                m.tube('Engine shroud',[(side*1.07,.17,-.72),(side*1.07,.17,.61)],[.28,.24],'Wing.'+suffix,'rubber',24)
                for z in [-.72,.61]: m.tube('Engine intake rim',[(side*1.07,.17,z-.035),(side*1.07,.17,z+.035)],[.285,.285],'Wing.'+suffix,'steel',24)
                m.tube('Engine nozzle',[(side*1.07,.17,-.74),(side*1.07,.17,-.78)],[.18,.18],'Wing.'+suffix,'optic',20)
                m.tube('Underwing cannon',[(side*.5,-.1,.15),(side*.5,-.1,1.1)],[.043,.043],'Root','steel',16)
            m.box('Tail stabiliser',(0,.3,-.87),(.13,.42,.34),'Root')
        focus=(0,.6 if tank else .1,.25); diameter=5 if tank else 3.4
    m.make_rig()
    stats=m.export_skin(folder/name,art/name); manifest[name]=stats
    studio_render(art/'Previews'/(name+'.png'),focus,diameter)
    print('ENEMY_READY '+name+' '+json.dumps(stats),flush=True)
manifest_path=art/'Enemies.asset.json'
existing=json.loads(manifest_path.read_text(encoding='utf-8')) if selected and manifest_path.exists() else {}
existing.update(manifest)
manifest_path.write_text(json.dumps(existing,indent=2),encoding='utf-8')
print('ENEMY_ROSTER_COMPLETE count='+str(len(manifest)),flush=True)
