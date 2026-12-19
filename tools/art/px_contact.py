# 몬스터 모션 스트립 컨택트 시트: python tools/art/px_contact.py <out.png> <id> [<id>...]
import sys
from PIL import Image
px = "Assets/Resources/Art/px/"; rows = []
for i in sys.argv[2:]:
    for s in ["idle", "wind", "hit", "shock", "dead"]:
        try: im = Image.open(f"{px}mon_{i}_{s}.png").convert("RGBA")
        except FileNotFoundError: continue
        k = max(1, 144 // im.height); rows.append(im.resize((im.width * k, im.height * k), Image.NEAREST))
half = (len(rows) + 1) // 2; cols = [rows[:half], rows[half:]]
W = max(r.width for r in rows); H = sum(r.height + 4 for r in cols[0])
c = Image.new("RGBA", (W * 2 + 20, H), (40, 34, 56, 255))
for ci, col in enumerate(cols):
    y = 0
    for r in col: c.alpha_composite(r, (ci * (W + 20), y)); y += r.height + 4
c.save(sys.argv[1])
