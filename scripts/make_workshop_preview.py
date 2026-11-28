"""Generate a Steam Workshop cover image for MachineRealtime 1.0.0."""
from PIL import Image, ImageDraw, ImageFont

W, H = 1024, 512
img = Image.new("RGB", (W, H), (18, 22, 30))
d = ImageDraw.Draw(img)

# vertical gradient
for y in range(H):
    t = y / H
    r = int(18 + 18 * t)
    g = int(22 + 20 * t)
    b = int(30 + 26 * t)
    d.line([(0, y), (W, y)], fill=(r, g, b))

# accent glow blocks
d.rectangle([0, 0, 6, H], fill=(255, 176, 64))
d.rectangle([0, H - 6, W, H], fill=(255, 176, 64))

font_dir = "C:/Windows/Fonts/"
f_title = ImageFont.truetype(font_dir + "msyhbd.ttc", 64)
f_sub = ImageFont.truetype(font_dir + "msyh.ttc", 34)
f_small = ImageFont.truetype(font_dir + "msyh.ttc", 24)
f_tiny = ImageFont.truetype(font_dir + "msyh.ttc", 20)

d.text((56, 96), "机器实时运转", font=f_title, fill=(255, 255, 255))
d.text((56, 176), "Realtime Machines  ·  v1.0.0", font=f_sub, fill=(255, 176, 64))
d.text((56, 232), "把过夜结算的机器改为白天持续实时推进", font=f_small, fill=(200, 206, 218))
d.text((56, 268), "Probably Stolen 0.46D  ·  原生 ModLoader（无需 MelonLoader / EZapi）", font=f_tiny, fill=(150, 158, 172))

# progress bar illustration
bar_x, bar_y, bar_w, bar_h = 56, 336, 640, 34
d.rounded_rectangle([bar_x, bar_y, bar_x + bar_w, bar_y + bar_h], radius=8, fill=(48, 54, 68))
fill_w = int(bar_w * 0.72)
d.rounded_rectangle([bar_x, bar_y, bar_x + fill_w, bar_y + bar_h], radius=8, fill=(98, 214, 132))
d.text((bar_x + bar_w + 20, bar_y + 2), "72%  ·  18s", font=f_tiny, fill=(220, 226, 236))

d.text((56, 400), "实时进度条  ·  电力门控  ·  材料感知  ·  过夜不双产出", font=f_small, fill=(170, 178, 194))

img.save("dist/workshop/preview.png", "PNG", optimize=True)
print("preview.png written")
