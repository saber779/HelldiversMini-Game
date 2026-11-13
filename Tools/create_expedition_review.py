"""Contact sheet from actual Unity captures, with no synthetic game imagery."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

root = Path(__file__).resolve().parents[1]
folder = root / 'Art/Expedition'
previews = folder / 'Previews'
items = [
    ('Routes_Terminids.png', '虫族侦察 · 安全浅滩与据点路线'),
    ('Routes_Automatons.png', '机器人侦察 · 供电节点与路线选择'),
    ('Workbench_Terminids.png', '现场改装 · 材料成本、两槽限制与代价'),
    ('Early_Confirmation_Terminids.png', '提前撤离 · 先说明损失，再确认请求'),
    ('Early_Settlement_Automatons.png', '未完成主线 · 撤离带回60%携带物资'),
    ('Full_Settlement.png', '正常完成主线 · 带回全部携带物资'),
]
title = ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc', 38)
font = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 24)
small = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 21)
sheet = Image.new('RGB', (1920, 1900), (17, 23, 26))
draw = ImageDraw.Draw(sheet)
draw.text((30, 18), '侦察、回收与现场改装 · 2026.11.11', font=title, fill=(241, 219, 159))
draw.text((32, 73), 'Unity 实际界面截图；仅缩放排版，原始图片保留在 Previews 文件夹。', font=small, fill=(173, 192, 185))
for index, (name, caption) in enumerate(items):
    x = 22 + (index % 2) * 950
    y = 120 + (index // 2) * 580
    with Image.open(previews / name) as source:
        assert source.width >= 960 and source.height >= 640, name + ' is not a useful capture resolution'
        picture = ImageOps.contain(source.convert('RGB'), (926, 522), Image.Resampling.LANCZOS)
    sheet.paste(picture, (x + (926-picture.width)//2, y + (522-picture.height)//2))
    draw.text((x+8, y+532), caption, font=font, fill=(231, 236, 228))
draw.text((32, 1865), '地图与工作台不会暂停战斗；阵亡物资可回收，任务、侦察、断供和本局组件在重部署后保留。', font=small, fill=(173, 192, 185))
sheet.save(folder / 'Review.jpg', quality=94)
print(folder / 'Review.jpg')
