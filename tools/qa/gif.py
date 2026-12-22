# PNG 연속 프레임 → GIF. 사용: python gif.py <dir> <prefix> <out.gif> [ms/frame=50] [width=640]
# prefix가 같은 <prefix>_NN.png 또는 <prefix>*.png 를 이름 순으로 묶는다.
import sys, glob, os
from PIL import Image

d, pre, out = sys.argv[1], sys.argv[2], sys.argv[3]
ms = int(sys.argv[4]) if len(sys.argv) > 4 else 50
w = int(sys.argv[5]) if len(sys.argv) > 5 else 640
files = sorted(glob.glob(os.path.join(d, pre + "_[0-9][0-9].png"))) or sorted(glob.glob(os.path.join(d, pre + "*.png")))
assert files, "no frames for " + pre
fr = []
for f in files:
    im = Image.open(f).convert("RGB")
    im = im.resize((w, im.height * w // im.width), Image.LANCZOS)
    fr.append(im.quantize(colors=255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE))
fr[0].save(out, save_all=True, append_images=fr[1:], duration=ms, loop=0, optimize=True)
print(out, len(fr), "frames", os.path.getsize(out) // 1024, "KB")
