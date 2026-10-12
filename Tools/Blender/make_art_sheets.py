from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
root=Path(__file__).resolve().parents[2]
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',24)
big=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',30)
def sheet(title,items,out,columns=3,cell=(500,410)):
    w,h=cell; rows=(len(items)+columns-1)//columns
    canvas=Image.new('RGB',(w*columns,h*rows+90),(25,30,32)); draw=ImageDraw.Draw(canvas)
    draw.text((24,25),title,font=big,fill=(233,220,193))
    for i,(name,path) in enumerate(items):
        x=(i%columns)*w; y=90+(i//columns)*h
        image=Image.open(path).convert('RGB'); image.thumbnail((w-12,h-55),Image.Resampling.LANCZOS)
        canvas.paste(image,(x+(w-image.width)//2,y+(h-55-image.height)//2))
        draw.text((x+18,y+h-43),name,font=font,fill=(223,222,212))
    out.parent.mkdir(parents=True,exist_ok=True); canvas.save(out,quality=93)
weapons=[('突击步枪','PrimaryLiberator'),('散弹枪','PrimaryPunisher'),('左轮','SecondarySenator'),
         ('机枪','TacticalMachineGun'),('电弧枪','TacticalArcThrower'),('反器材步枪','TacticalAntiMaterielRifle')]
sheet('武器模型 · 16 种中的 6 种代表',[(n,root/'Art/Weapons/Previews'/(k+'.png')) for n,k in weapons],root/'Art/Weapons/Previews/Weapons_Overview.jpg')
bugs=[('战士','Warrior'),('冲锋虫','Charger'),('猎手','Hunter'),('喷吐虫','BileSpewer'),('泰坦','Titan'),
      ('巢穴守卫','HiveGuard'),('虫群指挥官','BroodCommander'),('潜伏虫','Stalker'),('飞行虫','Shrieker')]
robots=[('机器人步兵','Trooper'),('狂战士','Berserker'),('毁灭者','Devastator'),('侦察步行机','ScoutStrider'),
        ('重型机器人','Hulk'),('火箭步兵','RocketTrooper'),('火箭毁灭者','RocketDevastator'),('坦克','AnnihilatorTank'),('炮艇','Gunship')]
for title,items,file in [('虫族模型 · 分节甲壳与专属轮廓',bugs,'Terminids_Overview.jpg'),('机器人模型 · 装甲、执行器与武装',robots,'Automatons_Overview.jpg')]:
    sheet(title,[(n,root/'Art/Enemies/Previews'/(k+'.png')) for n,k in items],root/'Art/Enemies/Previews'/file)
poses=[('持枪','Idle'),('走路','Walk'),('跑步','Run'),('换弹','Reload'),('飞扑','Dive'),('起身','GetUp')]
for name,pose in poses:
    src=root/'Logs/Polish'/('TokaiTeio_'+pose+'.png')
    if src.exists():
        import shutil
        shutil.copyfile(src,root/'Art/Player/Previews'/src.name)
sheet('玩家游戏内姿态 · 保留东海帝王原模型',[(n,root/'Art/Player/Previews'/('TokaiTeio_'+k+'.png')) for n,k in poses],root/'Art/Player/Previews/Player_Overview.jpg')
print('ART_SHEETS_READY')
