"""Arrange actual Unity pose captures; does not alter or synthesize the model."""
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageFont

root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2]
source = root / 'Logs/Polish'
destination = root / 'Art/Player/Previews'
destination.mkdir(parents=True, exist_ok=True)
poses = [('Idle', '静止抱枪'), ('Walk', '走路抱枪'), ('Run', '跑步抱枪'), ('Aim', '端枪瞄准'),
         ('Reload', '换弹取弹'), ('ThrowableHold', '手持投掷物'), ('ThrowReady', '预投蓄势'), ('Throw', '向前投掷')]
font_path = Path('C:/Windows/Fonts/msyh.ttc')
font = ImageFont.truetype(str(font_path), 23)
title_font = ImageFont.truetype(str(font_path), 30)
canvas = Image.new('RGB', (1600, 1165), '#181e24')
draw = ImageDraw.Draw(canvas)
draw.text((35, 18), '东海帝王 · 第一批骨骼动画 · Unity 实际姿态', font=title_font, fill='#eef3f7')
for index, (name, label) in enumerate(poses):
    frame = Image.open(source / f'TokaiTeio_{name}.png').convert('RGB')
    # The studio captures share a fixed full-body framing. Keep the complete gun,
    # arms, boots and ears inside each panel, rather than cropping to the face.
    frame = frame.crop((365, 95, 920, 665)).resize((390, 455), Image.Resampling.LANCZOS)
    x, y = 5 + index % 4 * 400, 76 + index // 4 * 510
    canvas.paste(frame, (x, y))
    draw.text((x + 18, y + 460), label, font=font, fill='#eef3f7')
draw.text((22, 1110), '原始模型外观保留；图示为 8 个基础动作；完整动作源：TokaiTeio_Actions.blend（23 个 Action）', font=font, fill='#afc3d1')
canvas.save(destination / 'PlayerActions_Overview.png')
for name, _ in poses:
    Image.open(source / f'TokaiTeio_{name}.png').save(destination / f'TokaiTeio_{name}.png')
print(destination / 'PlayerActions_Overview.png')
