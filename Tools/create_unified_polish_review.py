"""Contact sheet from actual Unity captures; no repainting or synthetic previews."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps, ImageChops

root=Path(__file__).resolve().parents[1]
folder=root/'Art/UnifiedPolish'
previews=folder/'Previews'
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',22)
title=ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc',34)
small=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',18)
items=[
    (previews/'ControlGuide_1920x1080.png','ESC → 设置 → 按键讲解'),
    (previews/'Player_Current.png','原角色 · 服装材质与持枪'),
    (previews/'Enemy_Hunter.png','虫族 · 甲壳与关节连接'),
    (previews/'Enemy_Devastator.png','机器人 · 装甲轮廓与密封连接'),
    (previews/'Weapon_PrimaryLiberator.png','枪械 · 枪口内壁与加工细节'),
    (root/'Logs/Polish/Terminids_Shore.png','地图 · 风化地表与贴合河岸'),
]
sheet=Image.new('RGB',(1500,1170),(17,23,26));draw=ImageDraw.Draw(sheet)
draw.text((28,18),'模型、动作与新兵操作手册 · 2026.11.03',font=title,fill=(241,219,159))
draw.text((30,67),'Unity 实际渲染；模型与地表使用检查灯光，界面为实际暂停设置页。',font=small,fill=(167,185,180))
for index,(path,caption) in enumerate(items):
    col=index%3;row=index//3;x=24+col*494;y=110+row*504
    with Image.open(path) as source:
        source=source.convert('RGB')
        # Only crop/resize for the contact sheet. Keep all original captures intact.
        if path.name.startswith(('Enemy_','Weapon_')):
            background=Image.new('RGB',source.size,source.getpixel((0,0)))
            mask=ImageChops.difference(source,background).convert('L').point(lambda p:255 if p>7 else 0)
            bounds=mask.getbbox()
            if bounds:
                left,top,right,bottom=bounds
                source=source.crop((max(0,left-25),max(0,top-25),min(source.width,right+25),min(source.height,bottom+25)))
        elif path.name=='Player_Current.png':source=source.crop((280,135,740,615))
        elif path.name=='ControlGuide_1920x1080.png':source=source.crop((604,176,1316,912))
        frame=ImageOps.contain(source,(478,438),Image.Resampling.LANCZOS)
    sheet.paste(frame,(x+(478-frame.width)//2,y+(438-frame.height)//2))
    draw.text((x+8,y+450),caption,font=font,fill=(227,232,224))
draw.text((30,1128),'保留原模型与动作资源继续精修；当前仍是原型资产，后续可逐类制作专属高模、贴图与动作。',font=small,fill=(167,185,180))
sheet.save(folder/'Review.jpg',quality=92)
print(folder/'Review.jpg')
