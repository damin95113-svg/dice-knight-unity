# 밸런스 랩 썸네일 한 장: 몹·캐릭터 idle 첫 프레임을 64px 칸에 (그림 없는 몹은 게임과 같은 대체 그림 + 틴트)
# python tools/lab/make_thumbs.py  →  tools/lab/thumbs.png + thumbs.json
import json, re, os
from PIL import Image
R = os.path.join(os.path.dirname(__file__), '..', '..')
PX, ART = R + '/Assets/Resources/Art/px/', R + '/Assets/Resources/Art/'
B = json.load(open(R + '/balance/balance.json', encoding='utf-8'))
src = open(R + '/Assets/Scripts/View/MonsterView.cs', encoding='utf-8').read()
stand = {}
for m in re.finditer(r'\["([a-z_0-9]+)"\] = \("([a-z_0-9]+)", new Color\(([^)]*)\)\)', src):
    c = [float(x.strip().rstrip('f')) for x in m.group(3).split(',')]
    stand[m.group(1)] = (m.group(2), (c + [1])[:4])
def frame(name):
    p = PX + name + '_idle.png'
    if os.path.exists(p):
        im = Image.open(p).convert('RGBA'); h = im.height; return im.crop((0, 0, h, h))
    for p in (PX + name + '.png', ART + name + '.png'):
        if os.path.exists(p): return Image.open(p).convert('RGBA')
    return None
def tint(im, c):
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]; px[x, y] = (int(r * c[0]), int(g * c[1]), int(b * c[2]), int(a * c[3]))
    return im
C = 64
items = []
for m in B['mon']:
    t = m['id']; im = frame('mon_' + t)
    if im is None and t in stand: a, c = stand[t]; im = frame('mon_' + a); im = im and tint(im, c)
    items.append(('mon.' + t, im))
for ch in B['chars']: items.append(('char.' + ch['id'], frame('char_' + ch['id'])))
cols = 12; rows = (len(items) + cols - 1) // cols
sheet = Image.new('RGBA', (cols * C, rows * C)); idx = {}
for i, (k, im) in enumerate(items):
    if im is None: continue
    bb = im.getbbox()
    if bb: im = im.crop(bb)
    s = C / max(im.size)
    if s >= 1: s = int(s); im = im.resize((im.width * s, im.height * s), Image.NEAREST)
    else: im = im.resize((max(1, round(im.width * s)), max(1, round(im.height * s))), Image.BOX)
    x, y = (i % cols) * C, (i // cols) * C
    sheet.paste(im, (x + (C - im.width) // 2, y + (C - im.height) // 2), im); idx[k] = [x, y]
sheet.save(os.path.dirname(__file__) + '/thumbs.png', optimize=True)
json.dump({'cell': C, 'w': sheet.width, 'h': sheet.height, 'at': idx}, open(os.path.dirname(__file__) + '/thumbs.json', 'w'))
print(len(idx), 'of', len(items), 'thumbs', sheet.size, [k for k, im in items if im is None])
