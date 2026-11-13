from pathlib import Path
import shutil
from PIL import Image, ImageDraw, ImageFont, ImageOps

root=Path(__file__).resolve().parents[1];art=root/'Art/ForestMotionPolish';preview=art/'Previews'
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',28)
small=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',21)
sheet=Image.new('RGB',(1600,1500),(23,29,32));draw=ImageDraw.Draw(sheet)
draw.text((24,16),'森林、林谷与动作精修 · Unity 实际渲染 · 2026-10-24',font=font,fill=(233,237,224))
scenes=[('虫族密林：高大乔木与中层树冠','Terminids_ForestInterior_7.png'),
        ('机器人密林：林荫与林间通道','Automatons_ForestInterior_6.png'),
        ('仰视树冠：枝叶遮蔽与天空间隙','Terminids_Canopy_7.png'),
        ('林谷地形与树林外缘','Automatons_Valley_7.png')]
for i,(label,name) in enumerate(scenes):
    x=24+(i%2)*790;y=65+(i//2)*470
    pic=ImageOps.fit(Image.open(preview/name).convert('RGB'),(762,428))
    sheet.paste(pic,(x,y));draw.text((x+4,y+433),label,font=small,fill=(204,221,201))
details=[('人物转身与持枪','Art/Player/Previews/Live/TurnLeft.png'),
         ('换弹与双手接触','Art/Player/Previews/Live/Reload.png'),
         ('战士虫攻击姿态','Art/Enemies/Previews/Skeletal/Warrior_Attack_385.png'),
         ('机器人步兵细节','Art/Enemies/Previews/Skeletal/Trooper_Walk_230.png')]
for i,(label,relative) in enumerate(details):
    src=root/relative;copy=preview/('Detail_'+src.name);shutil.copyfile(src,copy)
    pic=ImageOps.fit(Image.open(copy).convert('RGB'),(368,368))
    x=24+i*395;sheet.paste(pic,(x,1014));draw.text((x+4,1391),label,font=small,fill=(204,221,201))
draw.text((28,1447),'原角色骨架保留 · 人物与敌人真实帧回归通过 · 场景与动作源可继续编辑',font=small,fill=(166,185,186))
sheet.save(art/'Overview.jpg',quality=93)
print('FOREST_REVIEW_READY')
