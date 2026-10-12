"""Create a compact review sheet from the five Blender renders (requires Pillow)."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[2] / 'Art' / 'Scavenger' / 'Previews'
font = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 28)
small = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 22)
sheet = Image.new('RGB', (1600, 1390), (24, 30, 32))
draw = ImageDraw.Draw(sheet)
draw.text((28, 20), '六足拾荒虫 · 基础虫族小怪 / Blender 第一版', font=font, fill=(231, 220, 193))
draw.text((28, 64), '分节甲壳 · 六足骨骼 · 触角与下颚 · 待机 / 爬行 / 咬击', font=small, fill=(173, 185, 179))
views = [('Scavenger_ThreeQuarter', '整体轮廓'), ('Scavenger_Side', '侧面与关节'),
         ('Scavenger_Top', '六足与甲壳'), ('Scavenger_Bite', '咬击动作')]
for index, (file, title) in enumerate(views):
    x = (index % 2) * 800
    y = 112 + (index // 2) * 630
    preview = Image.open(root / (file + '.png')).convert('RGB').resize((800, 618), Image.Resampling.LANCZOS)
    sheet.paste(preview, (x, y))
    draw.rectangle((x + 12, y + 12, x + 240, y + 58), fill=(24, 30, 32))
    draw.text((x + 26, y + 20), title, font=small, fill=(231, 220, 193))
sheet.save(root / 'Scavenger_Overview.jpg', quality=93)
print(root / 'Scavenger_Overview.jpg')
