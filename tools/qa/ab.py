# 전후 비교 GIF: 왼쪽 이전, 오른쪽 이후. 공유 규칙: 파일당 3MB 이하, 가로 960 이하, 12~15fps, 128색.
# 사용: python ab.py <beforeDir> <afterDir> <prefix> <out.gif> [ms=66] [each width=476] [crop x0,y0,x1,y1|-] [step=1] [first,last|-]
import sys, glob, os
from PIL import Image, ImageDraw

bd, ad, pre, out = sys.argv[1:5]
arg = lambda i, d: sys.argv[i] if len(sys.argv) > i and sys.argv[i] != "-" else d
ms, w, step = int(arg(5, 66)), int(arg(6, 476)), int(arg(8, 1))
box = tuple(int(v) for v in arg(7, "").split(",")) if arg(7, "") else None
rng = [int(v) for v in arg(9, "").split(",")] if arg(9, "") else None
pick = lambda d: sorted(glob.glob(os.path.join(d, pre + "_[0-9][0-9].png")))
B, A = pick(bd), pick(ad)
n = min(len(B), len(A)); assert n, "no frames"
idx = list(range(rng[0], min(n, rng[1] + 1)) if rng else range(n))[::step]
fr = []
for i in idx:
    ims = []
    for f in (B[i], A[i]):
        im = Image.open(f).convert("RGB")
        if box: im = im.crop(box)
        ims.append(im.resize((w, im.height * w // im.width), Image.LANCZOS))
    h = ims[0].height; s = Image.new("RGB", (w * 2 + 4, h), (0, 0, 0))
    s.paste(ims[0], (0, 0)); s.paste(ims[1], (w + 4, 0))
    dr = ImageDraw.Draw(s); dr.text((6, 4), "BEFORE", fill=(255, 255, 255)); dr.text((w + 10, 4), "AFTER", fill=(255, 220, 120))
    fr.append(s)
# 팔레트 128색 하나를 전 프레임에 공유 (프레임마다 팔레트가 바뀌면 깜빡이고 커진다)
strip = Image.new("RGB", (fr[0].width, fr[0].height * min(6, len(fr))))
for k in range(min(6, len(fr))): strip.paste(fr[k * len(fr) // min(6, len(fr))], (0, k * fr[0].height))
pal = strip.quantize(colors=128, method=Image.Quantize.MEDIANCUT)
q = [f.quantize(palette=pal, dither=Image.Dither.NONE) for f in fr]
q[0].save(out, save_all=True, append_images=q[1:], duration=ms, loop=0, optimize=True)
print(out, len(q), "frames", os.path.getsize(out) // 1024, "KB")
