"""Assemble actual Unity/player captures without repainting the source images."""
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageOps

root = Path(__file__).resolve().parents[1]
folder = root / 'Art/EliteField'
previews = folder / 'Previews'
font = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 22)
title = ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc', 33)
small = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 19)
items = [
    ('Charger_Attack.png', '冲锋虫 · 攻击与甲壳'),
    ('Titan_Attack.png', '泰坦 · 长肢与关节'),
    ('BileSpewer_Attack.png', '喷吐虫 · 腹部与口器'),
    ('Hulk_Attack.png', '重型机甲 · 装甲与管线'),
    ('AnnihilatorTank_Attack.png', '坦克 · 斜面、炮塔与舱盖'),
    ('Windows_ControlGuide.png', 'Windows 运行版 · 按键讲解'),
    ('Charger_Charge.png', '冲锋虫 · 冲锋阶段'),
    ('Titan_Charge.png', '泰坦 · 冲锋阶段'),
    ('Hulk_Charge.png', '重型机甲 · 冲锋阶段'),
]
sheet = Image.new('RGB', (1500, 1450), (17, 23, 26))
draw = ImageDraw.Draw(sheet)
draw.text((28, 18), '大型敌人精修与运行版检查 · 2026.11.10', font=title, fill=(241, 219, 159))
draw.text((30, 67), 'Unity 实际渲染；仅裁切与缩放。独立 2K 材质、高模法线烘焙和专属动作已接入。', font=small, fill=(167, 185, 180))
for index, (name, caption) in enumerate(items):
    x = 24 + (index % 3) * 494
    y = 112 + (index // 3) * 430
    path = previews / name
    with Image.open(path) as source:
        source = source.convert('RGB')
        if not name.startswith('Windows_'):
            mask = ImageChops.difference(source, Image.new('RGB', source.size, source.getpixel((0, 0))))
            mask = mask.convert('L').point(lambda p: 255 if p > 7 else 0)
            # Keep the main subject's row band if distant scenery is visible in
            # the inspection scene. This only changes the rectangular crop.
            bands = []
            start = None
            for row in range(mask.height + 1):
                occupied = row < mask.height and mask.crop((0, row, mask.width, row+1)).getbbox() is not None
                if occupied and start is None:
                    start = row
                if not occupied and start is not None:
                    bands.append((start, row))
                    start = None
            if bands:
                top_band, bottom_band = max(bands, key=lambda band: band[1]-band[0])
                bounds = mask.crop((0, top_band, mask.width, bottom_band)).getbbox()
                if bounds:
                    bounds = (bounds[0], bounds[1]+top_band, bounds[2], bounds[3]+top_band)
            else:
                bounds = None
            if bounds:
                left, top, right, bottom = bounds
                source = source.crop((max(0, left-30), max(0, top-30), min(source.width, right+30), min(source.height, bottom+30)))
        frame = ImageOps.contain(source, (478, 370), Image.Resampling.LANCZOS)
    sheet.paste(frame, (x + (478-frame.width)//2, y + (370-frame.height)//2))
    draw.text((x+8, y+382), caption, font=font, fill=(227, 232, 224))
draw.text((30, 1410), '当前仍是简化原型美术；下一步重点是轮廓、结构层次、材质分区与手工表演。', font=small, fill=(167, 185, 180))
sheet.save(folder / 'Review.jpg', quality=93)
print(folder / 'Review.jpg')
