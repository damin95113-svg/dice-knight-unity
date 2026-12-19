# 전투 화면 성벽 배경 + 나무/양피지 패널 질감 (사용자 시안 2026-12-19). 사용: python tools/art/ui_castle.py
# 출력: Assets/Resources/Art/ui/bg_castle.png (640x360 = 19.2x10.8u, 1텍셀 = Gfx.Texel), tex_wood.png, tex_parch.png (흰 바탕 결, 코드가 색을 곱한다)
import random, os
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Art", "ui")
W, H = 640, 360
FLOOR_Y = 212   # 벽/바닥 경계 (화면 y ≈ -1.0u)
rnd = random.Random(7)

def hexc(h, a=255): return ((h >> 16) & 255, (h >> 8) & 255, h & 255, a)
MORTAR = hexc(0x2b241f); STONE = [hexc(0x5e544a), hexc(0x675b4c), hexc(0x564c43), hexc(0x6d6152), hexc(0x4f463d)]
HI = hexc(0x776b5c); SH = hexc(0x3f372f)

def bricks(d, x0, y0, x1, y1, bw, bh, pal, hi, sh, mortar, seed):
    r = random.Random(seed); d.rectangle([x0, y0, x1 - 1, y1 - 1], fill=mortar)
    row = 0
    for y in range(y0, y1, bh):
        off = (bw // 2) if row % 2 else 0
        for x in range(x0 - off, x1, bw):
            c = r.choice(pal); bx0, by0, bx1, by1 = max(x + 1, x0), y + 1, min(x + bw - 1, x1) - 1, min(y + bh - 1, y1) - 1
            if bx1 <= bx0 or by1 <= by0: continue
            d.rectangle([bx0, by0, bx1, by1], fill=c)
            d.line([bx0, by0, bx1, by0], fill=hi); d.line([bx0, by1, bx1, by1], fill=sh)
            if r.random() < .18:   # 금·얼룩
                cx, cy = r.randint(bx0 + 2, max(bx0 + 2, bx1 - 2)), r.randint(by0 + 1, max(by0 + 1, by1 - 1)); d.point((cx, cy), fill=sh); d.point((cx + 1, cy), fill=sh)
        row += 1

img = Image.new("RGBA", (W, H), MORTAR); d = ImageDraw.Draw(img)
# 위 벽
bricks(d, 0, 0, W, FLOOR_Y, 22, 11, STONE, HI, SH, MORTAR, 1)
# 벽 위쪽 어둡게 (천장 그늘) + 아래 걸레받이
over = Image.new("RGBA", (W, H), (0, 0, 0, 0)); od = ImageDraw.Draw(over)
for y in range(0, 40): od.line([0, y, W, y], fill=(18, 14, 12, int(150 * (1 - y / 40) ** 1.5)))
img = Image.alpha_composite(img, over); d = ImageDraw.Draw(img)
d.rectangle([0, FLOOR_Y - 6, W, FLOOR_Y - 1], fill=hexc(0x4a4138)); d.line([0, FLOOR_Y - 6, W, FLOOR_Y - 6], fill=HI); d.line([0, FLOOR_Y - 1, W, FLOOR_Y - 1], fill=hexc(0x221c18))

# 바닥: 큰 판석, 아래로 갈수록 어둡게
FLOOR = [hexc(0x4d453d), hexc(0x534a40), hexc(0x484037), hexc(0x564c42)]
bricks(d, 0, FLOOR_Y, W, H, 30, 12, FLOOR, hexc(0x62584c), hexc(0x302923), hexc(0x231d19), 2)
over = Image.new("RGBA", (W, H), (0, 0, 0, 0)); od = ImageDraw.Draw(over)
for y in range(FLOOR_Y, H):
    k = (y - FLOOR_Y) / (H - FLOOR_Y); od.line([0, y, W, y], fill=(16, 14, 20, int(240 * min(1, k * 1.15) ** 1.8)))
img = Image.alpha_composite(img, over); d = ImageDraw.Draw(img)

def pillar(cx, w=30):
    x0, x1 = cx - w // 2, cx + w // 2
    bricks(d, x0, 30, x1, FLOOR_Y - 6, w // 2, 10, [hexc(0x6a5f52), hexc(0x716555), hexc(0x655a4d)], hexc(0x85786a), SH, MORTAR, cx)
    d.line([x0, 30, x0, FLOOR_Y - 6], fill=hexc(0x2a221d)); d.line([x1, 30, x1, FLOOR_Y - 6], fill=hexc(0x2a221d))
    d.line([x1 - 1, 30, x1 - 1, FLOOR_Y - 6], fill=SH); d.line([x0 + 1, 30, x0 + 1, FLOOR_Y - 6], fill=HI)
    for y, ww in ((26, w + 8), (FLOOR_Y - 14, w + 8)):   # 기둥머리·받침
        d.rectangle([cx - ww // 2, y, cx + ww // 2, y + 7], fill=hexc(0x6f6456)); d.line([cx - ww // 2, y, cx + ww // 2, y], fill=HI); d.line([cx - ww // 2, y + 7, cx + ww // 2, y + 7], fill=hexc(0x2a221d))

def banner(cx, top, col, emblem):
    w, h = 24, 58; x0 = cx - w // 2
    d.rectangle([x0 - 4, top - 3, x0 + w + 3, top - 1], fill=hexc(0x3b2a1c)); d.point((x0 - 5, top - 2), fill=hexc(0xc8a04a)); d.point((x0 + w + 4, top - 2), fill=hexc(0xc8a04a))   # 봉
    base, dark, light = col
    poly = [(x0, top), (x0 + w, top), (x0 + w, top + h), (cx, top + h - 9), (x0, top + h)]
    d.polygon(poly, fill=base)
    for i in range(0, h - 6, 1):   # 접힌 주름
        d.point((x0 + 6, top + i), fill=dark); d.point((x0 + w - 7, top + i), fill=dark); d.point((x0 + 1, top + i), fill=light)
    d.rectangle([x0, top, x0 + w, top + 3], fill=dark)
    d.line([x0 + 2, top + h - 13, cx, top + h - 23 + 9], fill=hexc(0xc8a04a)); d.line([cx, top + h - 14, x0 + w - 2, top + h - 13], fill=hexc(0xc8a04a))
    g = hexc(0xd9b25a); cy = top + 24
    if emblem == 0:   # 방패
        d.polygon([(cx - 6, cy - 7), (cx + 6, cy - 7), (cx + 6, cy + 2), (cx, cy + 8), (cx - 6, cy + 2)], outline=g); d.line([cx, cy - 6, cx, cy + 6], fill=g); d.line([cx - 5, cy - 2, cx + 5, cy - 2], fill=g)
    elif emblem == 1:   # 백합
        d.line([cx, cy - 8, cx, cy + 6], fill=g); d.line([cx - 5, cy - 3, cx - 1, cy + 2], fill=g); d.line([cx + 5, cy - 3, cx + 1, cy + 2], fill=g); d.line([cx - 4, cy + 4, cx + 4, cy + 4], fill=g)
        d.point((cx - 6, cy - 4), fill=g); d.point((cx + 6, cy - 4), fill=g)
    else:   # 새
        d.line([cx - 8, cy - 4, cx, cy + 1], fill=g); d.line([cx + 8, cy - 4, cx, cy + 1], fill=g); d.line([cx, cy - 6, cx, cy + 8], fill=g); d.line([cx - 3, cy + 8, cx + 3, cy + 8], fill=g)

def sconce(cx, cy):   # 횃불 받침 (불은 Backdrop.cs 가 그린다)
    d.rectangle([cx - 4, cy, cx + 4, cy + 3], fill=hexc(0x3a3029)); d.line([cx - 4, cy, cx + 4, cy], fill=hexc(0x7a6a58))
    d.polygon([(cx - 3, cy + 3), (cx + 3, cy + 3), (cx + 1, cy + 14), (cx - 1, cy + 14)], fill=hexc(0x2e2520))
    d.rectangle([cx - 2, cy - 6, cx + 2, cy - 1], fill=hexc(0x4a3424))

def gate(cx, top, w=56, h=96):
    x0 = cx - w // 2; bot = top + h
    # 아치 돌테
    d.rectangle([x0 - 8, top + w // 2, x0 + w + 7, bot], fill=hexc(0x6a5f52))
    d.ellipse([x0 - 8, top - 8, x0 + w + 7, top + w + 8], fill=hexc(0x6a5f52))
    for a in range(0, 181, 18):   # 아치 돌 이음
        import math
        r0, r1 = w / 2, w / 2 + 8; ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        d.line([cx + ca * r0, top + w / 2 - sa * r0, cx + ca * r1, top + w / 2 - sa * r1], fill=hexc(0x2b241f))
    d.rectangle([x0, top + w // 2, x0 + w - 1, bot], fill=hexc(0x141014)); d.ellipse([x0, top, x0 + w - 1, top + w], fill=hexc(0x141014))
    bar = hexc(0x4c4a4c); bl = hexc(0x6e6a6a)
    for x in range(x0 + 5, x0 + w, 8): d.line([x, top + 4, x, bot], fill=bar); d.line([x + 1, top + 4, x + 1, bot], fill=bl)
    for y in range(top + 18, bot, 14): d.line([x0 + 2, y, x0 + w - 3, y], fill=bar); d.line([x0 + 2, y + 1, x0 + w - 3, y + 1], fill=hexc(0x2a282a))
    d.rectangle([x0 + w - 16, top + 52, x0 + w - 10, top + 58], fill=hexc(0x8a7a4a))   # 자물쇠

def arch_window(cx, top, w=40):   # 막힌 장식 아치 (왼쪽)
    d.ellipse([cx - w // 2 - 6, top - 6, cx + w // 2 + 6, top + w + 6], outline=hexc(0x6a5f52), width=6)
    d.ellipse([cx - w // 2, top, cx + w // 2, top + w], fill=hexc(0x3c342d))

PIL_X = lambda u: int((u + 9.6) / 19.2 * W)   # 화면 x(유닛) → 텍셀
gate(PIL_X(6.9), 70)
for u in (-4.9, 4.9): pillar(PIL_X(u))
for u in (-8.6, 8.6): pillar(PIL_X(u), 26)
banner(PIL_X(-3.35), 48, (hexc(0x8e2a2a), hexc(0x6a1c1e), hexc(0xb04038)), 0)
banner(PIL_X(-1.95), 48, (hexc(0x2e4470), hexc(0x1f2f52), hexc(0x40609a)), 2)
banner(PIL_X(1.95), 48, (hexc(0x8e2a2a), hexc(0x6a1c1e), hexc(0xb04038)), 1)
banner(PIL_X(3.35), 48, (hexc(0x2e4470), hexc(0x1f2f52), hexc(0x40609a)), 2)
for u in (-4.9, 4.9): sconce(PIL_X(u), 92)
img.save(os.path.join(OUT, "bg_castle.png"))

# 나무 판자 (가로 결, 판자 높이 8, 흰 바탕 → 코드가 색을 곱함)
ww, wh = 48, 24; wood = Image.new("RGBA", (ww, wh)); r = random.Random(3)
for y in range(wh):
    plank = y // 8; base = 228 + (plank * 11) % 20
    for x in range(ww):
        v = base + int(10 * __import__("math").sin((x + plank * 17) * .35 + y * .9)) + r.randint(-5, 5)
        if y % 8 == 0: v = 150
        elif y % 8 == 1: v = min(255, v + 18)
        if (x + plank * 19) % 48 == 0: v = 160   # 판자 이음
        v = max(0, min(255, v)); wood.putpixel((x, y), (v, v, v, 255))
wood.save(os.path.join(OUT, "tex_wood.png"))

# 양피지 (얼룩)
pw = 64; parch = Image.new("RGBA", (pw, pw)); r = random.Random(5)
for y in range(pw):
    for x in range(pw):
        import math
        v = 246 + int(5 * math.sin(x * .21 + y * .13) + 4 * math.sin(x * .07 - y * .19)) + r.randint(-3, 3)
        if r.random() < .015: v -= 14
        v = max(0, min(255, v)); parch.putpixel((x, y), (v, v, v, 255))
parch.save(os.path.join(OUT, "tex_parch.png"))
print("ok")
