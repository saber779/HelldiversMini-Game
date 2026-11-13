"""Create a standalone review image from actual Blender renders."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
root=Path(__file__).resolve().parents[1]
items=[('自动霰弹枪 · Breaker','PrimaryBreaker'),('独头弹霰弹枪 · Slugger','PrimarySlugger'),
       ('战斗步枪 · Adjudicator','PrimaryAdjudicator'),('激光脉冲 · Sickle','PrimarySickle'),
       ('爆破步枪 · Eruptor','PrimaryEruptor'),('轻机枪 · Stalwart','TacticalStalwart'),
       ('反坦克发射器 · EAT-17','TacticalExpendableAT'),('制导发射器 · Spear','TacticalSpear'),
       ('蓄能炮 · Quasar','TacticalQuasar'),('空爆发射器 · Airburst','TacticalAirburstLauncher')]
cellw,cellh=420,355
sheet=Image.new('RGB',(cellw*5,cellh*2+80),(22,28,27));draw=ImageDraw.Draw(sheet)
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',18)
title=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',28)
draw.text((24,20),'2026.10.15 新增武器 · Blender 实际模型预览',fill=(232,224,203),font=title)
for i,(label,name) in enumerate(items):
    picture=Image.open(root/f'Art/ArsenalExpansion/Previews/{name}.png').convert('RGB')
    picture.thumbnail((cellw-10,cellh-42),Image.Resampling.LANCZOS)
    x=i%5*cellw;y=80+i//5*cellh
    sheet.paste(picture,(x+(cellw-picture.width)//2,y+(cellh-42-picture.height)//2))
    draw.text((x+12,y+cellh-32),label,font=font,fill=(228,225,206))
path=root/'Art/ArsenalExpansion/ArsenalOverview.jpg';sheet.save(path,quality=94)
print('ARSENAL_REVIEW_SHEET_READY',path)
