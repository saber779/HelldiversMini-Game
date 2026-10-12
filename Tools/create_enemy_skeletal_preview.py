"""Arrange actual Unity skeletal captures; no synthetic poses or image edits."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
FOLDER = ROOT / "Art/Enemies/Previews/Skeletal"
FONT = Path("C:/Windows/Fonts/msyh.ttc")
TITLE_FONT = ImageFont.truetype(str(FONT), 30)
TEXT_FONT = ImageFont.truetype(str(FONT), 22)
CAPTION_FONT = ImageFont.truetype(str(FONT), 17)


def sheet(filename, title, rows, columns, caption):
    width, height, gap = 420, 336, 16
    output = Image.new("RGB", (gap + len(columns) * (width + gap),
                               112 + len(rows) * (height + 64)), (20, 29, 37))
    draw = ImageDraw.Draw(output)
    draw.text((gap, 12), title, font=TITLE_FONT, fill=(229, 239, 242))
    draw.text((gap, 58), caption, font=CAPTION_FONT, fill=(156, 178, 189))
    for row, (kind, label) in enumerate(rows):
        top = 100 + row * (height + 64)
        draw.text((gap, top), label, font=TEXT_FONT, fill=(134, 218, 194))
        for col, (action, action_label) in enumerate(columns):
            left = gap + col * (width + gap)
            with Image.open(FOLDER / f"{kind}_{action}.png") as source:
                frame = source.convert("RGB").resize((width, height), Image.Resampling.LANCZOS)
            output.paste(frame, (left, top + 30))
            draw.text((left + 8, top + height + 34), action_label,
                      font=CAPTION_FONT, fill=(214, 226, 232))
    output.save(FOLDER / filename)
    print(FOLDER / filename)


if __name__ == "__main__":
    actors = [("Warrior", "虫族战士"), ("Trooper", "机器人步兵")]
    actions = [("Idle", "待机"), ("Walk_215", "巡逻步态"),
               ("Attack_355", "攻击前摇"), ("Attack_385", "击打与收势")]
    sheet("SkeletonActions.png", "怪物骨骼动作 · Unity 实际运行截图", actors, actions,
          "上半身关键帧混合 + 腿部距离步态与地面 IK；保留原始渲染图像。")
    sheet("HeavySkeletonActions.png", "重型单位骨骼动作 · Unity 实际运行截图",
          [("Titan", "泰坦"), ("AnnihilatorTank", "坦克")], actions,
          "泰坦分节躯干与高足；坦克炮塔、炮管及轮组骨骼。")
    sheet("WalkSequence.png", "巡逻步态 · 四个连续采样", actors,
          [(f"Walk_{frame}", f"+{(frame - 200) / 60:.2f} 秒") for frame in (200, 215, 230, 245)],
          "同一段真实移动动作：每隔 15 帧截取一次（模拟帧率 60 Hz）。")
