"""Compose the Steam Workshop cover for MachineRealtime 1.0.0 from a real in-game tooltip screenshot."""
from PIL import Image, ImageDraw, ImageFont

W, H = 1024, 512
BG = Image.new("RGB", (W, H), (16, 20, 27))
d = ImageDraw.Draw(BG)
for y in range(H):
    t = y / H
    d.line([(0, y), (W, y)], fill=(int(16 + 14 * t), int(20 + 16 * t), int(27 + 20 * t)))

FONT = "C:/Windows/Fonts/"
f_title = ImageFont.truetype(FONT + "msyhbd.ttc", 44)
f_sub = ImageFont.truetype(FONT + "msyhbd.ttc", 24)
f_body = ImageFont.truetype(FONT + "msyhbd.ttc", 19)
f_small = ImageFont.truetype(FONT + "msyh.ttc", 17)

d.rectangle([0, 0, 5, H], fill=(255, 176, 64))

x0 = 36
d.text((x0, 58), "机器实时运转", font=f_title, fill=(245, 247, 252))
d.text((x0, 114), "Realtime Machines  ·  v1.0.0", font=f_sub, fill=(255, 176, 64))
d.text((x0, 150), "把过夜结算的机器改为白天持续实时推进", font=f_body, fill=(190, 197, 210))

features = [
    ("实时进度条", "原版 tooltip 风格 · 三行状态与进度"),
    ("电力门控", "电池槽 / 能源转换器 / 店铺电网"),
    ("材料感知", "没料显示等待原料，不假走进度"),
    ("过夜不双产出", "夜间屏蔽原版派发，进度保留"),
]
y = 214
for name, desc in features:
    d.text((x0, y), "• " + name, font=f_body, fill=(98, 214, 132))
    d.text((x0 + 18, y + 24), desc, font=f_small, fill=(168, 176, 192))
    y += 54


# right: real in-game screenshot, framed (leave 470px for the text column)
shot = Image.open("dist/workshop/screenshots/11-running-furnace.png").convert("RGB")
avail_w = W - 470 - 24
target_h = 466
scale = min(target_h / shot.height, avail_w / shot.width)
sw, sh = int(shot.width * scale), int(shot.height * scale)
shot = shot.resize((sw, sh), Image.LANCZOS)
sx = W - sw - 20
sy = (H - sh) // 2

shadow = Image.new("RGBA", (sw + 16, sh + 16), (0, 0, 0, 0))
sd = ImageDraw.Draw(shadow)
sd.rectangle([0, 0, sw + 15, sh + 15], fill=(0, 0, 0, 90))
BG.paste(shadow, (sx - 6, sy - 6), shadow)
d.rectangle([sx - 2, sy - 2, sx + sw + 1, sy + sh + 1], outline=(255, 176, 64), width=2)
BG.paste(shot, (sx, sy))

BG.save("dist/workshop/preview.png", "PNG", optimize=True)
print("cover:", BG.size)
