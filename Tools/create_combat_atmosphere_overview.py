"""Contact sheet of actual Unity renders; no retouching or generated scene imagery."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

root=Path(__file__).resolve().parents[1]
folder=root/'Art/CombatAtmosphere'
previews=folder/'Previews'
font_path='C:/Windows/Fonts/msyh.ttc'
title=ImageFont.truetype(font_path,36)
caption=ImageFont.truetype(font_path,24)
small=ImageFont.truetype(font_path,20)
image=Image.new('RGB',(1600,1480),(17,22,27))
draw=ImageDraw.Draw(image)
draw.text((32,22),'Mini Helldivers · 战斗反馈与阵营氛围',font=title,fill=(232,235,228))
draw.text((34,76),'2026.10.25  |  Unity 实际渲染 · 原始游戏资产',font=small,fill=(151,173,176))
panels=[('Terminids_Forest.png','虫族 · 林下自然光'),('Automatons_Forest.png','机器人 · 冷色森林'),
        ('Terminids_Objective.png','虫巢 · 暖色地表与雾'),('Automatons_Objective.png','工厂 · 冷光与炉火')]
for index,(name,label) in enumerate(panels):
    x=24+(index%2)*788;y=126+(index//2)*460
    tile=ImageOps.fit(Image.open(previews/name).convert('RGB'),(764,420))
    image.paste(tile,(x,y));draw.text((x,y+423),label,font=caption,fill=(216,225,226))
labels=[('Soil','泥土扬尘'),('Wood','木质碎屑'),('Metal','金属火花'),('Chitin','甲壳与体液'),
        ('ResistedMetal','装甲受阻'),('BrokenMetal','金属破甲'),('BrokenChitin','虫甲破裂')]
for index,(name,label) in enumerate(labels):
    x=24+index*224;y=1060
    tile=Image.open(previews/('Impact_'+name+'.png')).convert('RGB')
    # Equal center crops make the small particles legible in the contact sheet.
    tile=tile.crop((130,130,350,350)).resize((208,208),Image.Resampling.LANCZOS)
    image.paste(tile,(x,y));draw.text((x,y+218),label,font=small,fill=(214,219,212))
draw.text((32,1334),'命中提示：黄色命中 / 灰色装甲受阻 / 青色破甲 / 红色击杀',font=caption,fill=(222,222,205))
draw.text((32,1384),'特效粒子受预算控制；实际伤害、弹道与敌方攻击预警独立计算。',font=small,fill=(151,173,176))
image.save(folder/'Overview.jpg',quality=93)
print(folder/'Overview.jpg')
