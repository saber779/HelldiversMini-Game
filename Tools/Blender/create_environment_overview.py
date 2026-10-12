"""Arrange unmodified Unity captures for reviewing the actual environment update."""
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageFont

root=Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).resolve().parents[2]
folder=root/'Art/Environment/Previews';folder.mkdir(parents=True,exist_ok=True)
canvas=Image.new('RGB',(1600,1180),'#182128');draw=ImageDraw.Draw(canvas)
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',24)
heading=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',32)
draw.text((24,15),'山坡与树林 · Unity 实际地图预览',font=heading,fill='#eff5f8')
frames=[('Environment_Forest_Terminids','虫族地图 · 分枝树木与林下植物'),
        ('Environment_Forest_Automatons','机器人地图 · 松树、白桦与枯树'),
        ('Environment_Hills_Terminids','虫族地图 · 不规则山坡与风化岩石'),
        ('Environment_Hills_Automatons','机器人地图 · 山脊与分层地表材质')]
for index,(name,label) in enumerate(frames):
    source=root/'Logs/Polish'/f'{name}.png'
    frame=Image.open(source).convert('RGB');frame.save(folder/f'{name}.png')
    x=8+(index%2)*800;y=75+(index//2)*530
    canvas.paste(frame.resize((784,490),Image.Resampling.LANCZOS),(x,y))
    draw.text((x+12,y+495),label,font=font,fill='#eff5f8')
draw.text((24,1132),'13 类可编辑 Blender 资产 · 三档 LOD · 树干碰撞 · 坡地贴合 · 叶片风动',font=font,fill='#afc5ce')
canvas.save(folder/'Environment_Overview.png');print(folder/'Environment_Overview.png')
