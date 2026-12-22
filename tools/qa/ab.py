# 전후 비교 GIF: 왼쪽 이전, 오른쪽 이후. 사용: python ab.py <beforeDir> <afterDir> <prefix> <out.gif> [ms=33] [each width=560] [crop x0,y0,x1,y1]
import sys, glob, os
from PIL import Image, ImageDraw

bd, ad, pre, out = sys.argv[1:5]
ms = int(sys.argv[5]) if len(sys.argv) > 5 else 33
w = int(sys.argv[6]) if len(sys.argv) > 6 else 560
box = tuple(int(v) for v in sys.argv[7].split(",")) if len(sys.argv) > 7 else None
pick = lambda d: sorted(glob.glob(os.path.join(d, pre + "_[0-9][0-9].png")))
B, A = pick(bd), pick(ad)
n = min(len(B), len(A)); assert n, "no frames"
fr = []
for i in range(n):
    ims = []
    for f in (B[i], A[i]):
        im = Image.open(f).convert("RGB")
        if box: im = im.crop(box)
        ims.append(im.resize((w, im.height * w // im.width), Image.LANCZOS))
    h = ims[0].height; s = Image.new("RGB", (w * 2 + 4, h), (0, 0, 0))
    s.paste(ims[0], (0, 0)); s.paste(ims[1], (w + 4, 0))
    dr = ImageDraw.Draw(s); dr.text((6, 4), "BEFORE", fill=(255, 255, 255)); dr.text((w + 10, 4), "AFTER", fill=(255, 220, 120))
    fr.append(s.quantize(colors=255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE))
fr[0].save(out, save_all=True, append_images=fr[1:], duration=ms, loop=0, optimize=True)
print(out, n, "frames", os.path.getsize(out) // 1024, "KB")
