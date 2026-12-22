# PNG 연속 프레임 → GIF (공유 규칙: 3MB 이하, 가로 960 이하, 128색 공유 팔레트).
# 사용: python gif.py <dir> <prefix[,prefix2...]> <out.gif> [ms/frame=66] [width=640] [step=1]
# prefix마다 <prefix>_NN.png 를 이름 순으로 이어 붙인다 (없으면 <prefix>*.png).
import sys, glob, os
from PIL import Image

d, pres, out = sys.argv[1], sys.argv[2].split(","), sys.argv[3]
ms = int(sys.argv[4]) if len(sys.argv) > 4 else 66
w = int(sys.argv[5]) if len(sys.argv) > 5 else 640
step = int(sys.argv[6]) if len(sys.argv) > 6 else 1
files = []
for pre in pres:
    files += (sorted(glob.glob(os.path.join(d, pre + "_[0-9][0-9].png"))) or sorted(glob.glob(os.path.join(d, pre + "*.png"))))[::step]
assert files, "no frames"
fr = [Image.open(f).convert("RGB") for f in files]
fr = [im.resize((w, im.height * w // im.width), Image.LANCZOS) for im in fr]
k = min(8, len(fr)); strip = Image.new("RGB", (w, fr[0].height * k))
for i in range(k): strip.paste(fr[i * len(fr) // k], (0, i * fr[0].height))
pal = strip.quantize(colors=128, method=Image.Quantize.MEDIANCUT)
q = [im.quantize(palette=pal, dither=Image.Dither.NONE) for im in fr]
q[0].save(out, save_all=True, append_images=q[1:], duration=ms, loop=0, optimize=True)
print(out, len(q), "frames", os.path.getsize(out) // 1024, "KB")
