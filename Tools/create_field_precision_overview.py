"""Arrange unretouched Unity captures for this iteration's local review."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

root = Path(__file__).resolve().parents[1]
folder = root / 'Art/FieldPrecision'
font = 'C:/Windows/Fonts/msyh.ttc'
panels = [
    ('Previews/SupportEmpty_1920x1080.png', '全屏界面：支援初始空槽，查看后自行装入'),
    ('Previews/DisplaySettings_1920x1080.png', '显示设置：自动适配分辨率，并可调整界面比例'),
    ('Previews/Warrior_Studio.png', '战士虫：侧腹甲、关节膜、口器与细分法线'),
    ('Previews/Trooper_Studio.png', '机器人步兵：液压、通风结构和装甲固定件'),
    ('Previews/Pistol_Reload.png', '保留原角色：手枪专属换弹'),
    ('Previews/Heavy_Reload.png', '重武器：支撑姿态及独立换弹轨迹'),
    ('Previews/Terminids_GroundNear.png', '地表：土壤颗粒细节，与原地形分区融合'),
    ('Previews/Terminids_RockNear.png', '岩石：近景矿物孔隙，随距离淡出'),
]
canvas = Image.new('RGB', (1620, 2500), (20, 27, 31))
draw = ImageDraw.Draw(canvas)
draw.text((26, 18), '界面、角色动作与近景材质', font=ImageFont.truetype(font, 34), fill=(237, 239, 227))
draw.text((28, 72), '2026.10.30 · Unity 实际渲染 · 仅缩放排版，模型细节图使用检查灯光', font=ImageFont.truetype(font, 20), fill=(165, 187, 185))
for index, (path, label) in enumerate(panels):
    x, y = 20 + index % 2 * 800, 122 + index // 2 * 590
    with Image.open(folder / path) as source:
        picture = ImageOps.contain(source.convert('RGB'), (780, 530), Image.Resampling.LANCZOS)
    canvas.paste(picture, (x+(780-picture.width)//2, y+(530-picture.height)//2))
    draw.text((x+4, y+544), label, font=ImageFont.truetype(font, 21), fill=(223, 231, 225))
output = folder / 'Review.jpg'
canvas.save(output, quality=94)
print(output)
