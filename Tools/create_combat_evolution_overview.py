"""Arrange unretouched Unity captures of this iteration's model and animation work."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

root = Path(__file__).resolve().parents[1]
folder = root / 'Art/CombatEvolution'
font = 'C:/Windows/Fonts/msyh.ttc'
canvas = Image.new('RGB', (1496, 1420), (20, 26, 30))
draw = ImageDraw.Draw(canvas)
draw.text((28, 20), '战斗体验 · 怪物样板与角色动作',
          font=ImageFont.truetype(font, 34), fill=(235, 239, 228))
draw.text((30, 74), '2026.10.27 · Unity 实际渲染 · 仅缩放排版，未修饰模型',
          font=ImageFont.truetype(font, 20), fill=(158, 180, 178))
panels = [
    ('Art/CombatEvolution/Previews/Warrior.png', '战士虫：弯曲镰刃、口器、甲壳与专用贴图'),
    ('Art/CombatEvolution/Previews/Trooper.png', '机器人步兵：胸壳、机械连接与专用贴图'),
    ('Art/Player/Previews/Live/Run_103.png', '角色：跑步屈膝与双手托枪'),
    ('Art/Player/Previews/Live/Dive_side_30.png', '角色：飞扑过头举枪与屈膝姿态'),
]
for index, (path, label) in enumerate(panels):
    x = 20 + index % 2 * 740
    y = 122 + index // 2 * 644
    with Image.open(root / path) as source:
        picture = ImageOps.contain(source.convert('RGB'), (716, 594), Image.Resampling.LANCZOS)
    canvas.paste(picture, (x + (716-picture.width)//2, y + (594-picture.height)//2))
    draw.text((x + 4, y + 606), label, font=ImageFont.truetype(font, 21), fill=(220, 228, 223))
output = folder / 'ModelsAndMotion.jpg'
canvas.save(output, quality=93)
print(output)
