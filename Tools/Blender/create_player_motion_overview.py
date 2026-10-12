"""Contact sheet of the actual rendered Unity player, without altering the poses."""
from pathlib import Path
import sys
from PIL import Image, ImageDraw, ImageFont

root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2]
folder = root / 'Art/Player/Previews/Live'
poses = [('Run_103', '抱枪跑步'), ('WalkLeft', '侧向移动'), ('TurnLeft', '原地转身'),
         ('Jump_rise_side', '起跳 · 侧面检查'), ('Jump_fall', '下落预备'), ('Dive_flight', '飞扑'),
         ('Dive_recover', '飞扑起身'), ('Beacon_throw', '投掷后收手'), ('Reload', '换弹')]
font_path = 'C:/Windows/Fonts/msyh.ttc'
font = ImageFont.truetype(font_path, 25)
heading = ImageFont.truetype(font_path, 33)
canvas = Image.new('RGB', (1380, 1260), '#182128')
draw = ImageDraw.Draw(canvas)
draw.text((28, 19), '东海帝王 · 骨骼动作精修 · Unity 实际渲染', font=heading, fill='#edf3f7')
for index, (name, caption) in enumerate(poses):
    frame = Image.open(folder / (name + '.png')).convert('RGB')
    frame = frame.resize((450, 360), Image.Resampling.LANCZOS)
    x, y = 10 + index % 3 * 460, 82 + index // 3 * 387
    canvas.paste(frame, (x, y))
    draw.text((x + 10, y + 360), caption, font=font, fill='#edf3f7')
canvas.save(folder / 'MotionPolishOverview.jpg', quality=94)
print(folder / 'MotionPolishOverview.jpg')
