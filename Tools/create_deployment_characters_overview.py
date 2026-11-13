"""Arrange actual Unity captures without retouching the rendered assets."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps

root = Path(__file__).resolve().parents[1]
folder = root / 'Art/DeploymentCharacters'
previews = folder / 'Previews'
font_path = 'C:/Windows/Fonts/msyh.ttc'
title = ImageFont.truetype(font_path, 32)
caption = ImageFont.truetype(font_path, 21)
small = ImageFont.truetype(font_path, 18)


def sheet(filename, heading, panels, columns, cell_width, cell_height):
    rows = (len(panels) + columns - 1) // columns
    canvas = Image.new('RGB', (32 + columns * cell_width, 126 + rows * cell_height), (18, 23, 27))
    draw = ImageDraw.Draw(canvas)
    draw.text((28, 20), heading, font=title, fill=(235, 236, 224))
    draw.text((30, 70), '2026.10.27 · Unity 实际画面 · 仅缩放排版', font=small, fill=(160, 180, 177))
    for index, (source, label) in enumerate(panels):
        x, y = 16 + index % columns * cell_width, 110 + index // columns * cell_height
        frame = (cell_width - 16, cell_height - 52)
        with Image.open(previews / (source + '.png')) as image:
            thumbnail = ImageOps.contain(image.convert('RGB'), frame, Image.Resampling.LANCZOS)
        canvas.paste(thumbnail, (x + (frame[0] - thumbnail.width) // 2, y + (frame[1] - thumbnail.height) // 2))
        draw.text((x + 4, y + frame[1] + 10), label, font=caption, fill=(220, 228, 223))
    target = folder / filename
    canvas.save(target, quality=93)
    print(target)


sheet('InterfaceOverview.jpg', '部署流程与窗口设置', [
    ('Tasks_1280x720', '① 独立任务选择'),
    ('Deployment_Terminids_1280x720', '② 选择安全落点'),
    ('PrimaryLast_1280x720', '③ 配装：滚轮浏览到列表末尾'),
    ('DisplaySettings_1280x720', '设置：窗口尺寸与无边框全屏'),
], 2, 784, 476)

sheet('CharacterOverview.jpg', '角色与敌人材质、局部模型精修', [
    ('Player_Terminids', '玩家：服装、皮肤、头发材质'),
    ('Warrior', '虫族：头甲、复眼与侧缘甲片'),
    ('Charger', '重型虫族：甲壳与撞击盾'),
    ('Player_Automatons', '玩家：机器人战区实际光照'),
    ('Trooper', '机器人：装甲固定与金属表面'),
    ('Devastator', '重型机器人：装甲与粗糙度'),
], 3, 528, 564)
