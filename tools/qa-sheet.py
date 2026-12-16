# usage: sheet.py <dir> <out.png> <cols> name1 name2 ...  (each 480x270 thumbnail, labelled)
import sys, os
from PIL import Image, ImageDraw
d, out, cols = sys.argv[1], sys.argv[2], int(sys.argv[3]); names = sys.argv[4:]
W, H = 480, 270; rows = (len(names) + cols - 1) // cols
sh = Image.new("RGB", (cols * W, rows * (H + 18)), (0, 0, 0)); dr = ImageDraw.Draw(sh)
for i, n in enumerate(names):
    x, y = i % cols * W, i // cols * (H + 18)
    p = os.path.join(d, n + ".png")
    if os.path.exists(p): sh.paste(Image.open(p).convert("RGB").resize((W, H)), (x, y + 18))
    dr.text((x + 4, y + 3), n, fill=(255, 255, 0))
sh.save(out)
