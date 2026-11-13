from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

root=Path(__file__).resolve().parents[1]
art=root/'Art/MaterialPipeline'
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',26)
small=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',19)
sheet=Image.new('RGB',(1500,1290),(22,29,35));draw=ImageDraw.Draw(sheet)
draw.text((30,18),'材质、场景资产与人物动作 · Unity 实际渲染',font=font,fill=(235,238,226))
items=[('岩石层理',art/'Previews/Boulder0.png'),('树木与树皮',art/'Previews/Broadleaf.png'),
       ('工业工厂',root/'Art/Environment/Landmarks/Previews/Live/Automatons_Entrance.png'),
       ('虫巢甲壳',root/'Art/Environment/Landmarks/Previews/Live/Terminids_Entrance.png')]
for i,(label,path) in enumerate(items):
    pic=ImageOps.contain(Image.open(path).convert('RGB'),(350,292))
    x=25+i*370;sheet.paste(pic,(x+(350-pic.width)//2,66));draw.text((x+7,365),label,font=small,fill=(206,222,204))
items=[('跑步与脚部接地','Art/Player/Previews/Live/Run_94.png'),('换弹与托枪','Art/Player/Previews/Live/Reload.png'),('飞扑举枪','Art/Player/Previews/Live/Dive_flight_30.png')]
for i,(label,relative) in enumerate(items):
    pic=ImageOps.contain(Image.open(root/relative).convert('RGB'),(470,355))
    x=25+i*490;sheet.paste(pic,(x+(470-pic.width)//2,415));draw.text((x+8,775),label,font=small,fill=(206,222,204))
for i,faction in enumerate(['Terminids','Automatons']):
    path=art/'Previews'/('Environment_Forest_'+faction+'.png')
    pic=ImageOps.fit(Image.open(path).convert('RGB'),(714,400))
    x=25+i*737;sheet.paste(pic,(x,824));draw.text((x+8,1236),'虫族林地' if i==0 else '机器人林地',font=small,fill=(206,222,204))
sheet.save(art/'Overview.jpg',quality=91)
print('ART_PIPELINE_REVIEW_READY')
