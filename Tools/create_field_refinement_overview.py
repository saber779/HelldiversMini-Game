"""Arrange unretouched Unity screenshots from the field-refinement checks."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

root = Path(__file__).resolve().parents[1]
folder = root / "Art/FieldRefinement"
font = "C:/Windows/Fonts/msyh.ttc"
title = ImageFont.truetype(font, 34)
caption = ImageFont.truetype(font, 22)
small = ImageFont.truetype(font, 19)
sheet = Image.new("RGB", (1600, 1620), (18, 23, 27))
draw = ImageDraw.Draw(sheet)
draw.text((28, 20), "Mini Helldivers · 林下细节与目标据点", font=title, fill=(235, 236, 224))
draw.text((30, 72), "2026.10.25 · Unity 实际渲染 · Blender 原创场景模块", font=small, fill=(160, 180, 177))
panels = [("Terminids_ForestFloor", "虫族：蕨类、落叶与林下接地"),
          ("Automatons_ForestFloor", "机器人：林下细节与冷色光照"),
          ("Terminids_Compound", "虫巢：甲壳拱架、卵群与地表脉络"),
          ("Automatons_Compound", "工厂：附属车间、管线与装卸物资"),
          ("Terminids_Ruins", "巢穴摧毁后：残骸与外围骨架保留"),
          ("Automatons_Ruins", "工厂摧毁后：周边设施保留")]
for i, (name, label) in enumerate(panels):
    x = 24 + i % 2 * 788
    y = 116 + i // 2 * 470
    tile = ImageOps.fit(Image.open(folder / "Previews" / (name + ".png")).convert("RGB"), (764, 425))
    sheet.paste(tile, (x, y))
    draw.text((x, y + 430), label, font=caption, fill=(220, 228, 223))
draw.text((28, 1540), "敌人：朝向识别 → 警觉 → 调查 → 确认交战 / 丢失目标后搜索", font=caption, fill=(220, 228, 223))
draw.text((30, 1580), "角色侧移支撑与反向过渡、敌人攻击收势同步调整。", font=small, fill=(160, 180, 177))
sheet.save(folder / "Overview.jpg", quality=93)
print(folder / "Overview.jpg")
