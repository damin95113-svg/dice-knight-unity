# 크리처 1종 = codex 1호출: 모든 모션을 시트 한 장(행 = 모션)으로 뽑고 로컬에서 잘라 게임 스트립으로 설치.
# 사용: python tools/art/px_sheet.py <work> <id> [<id>...]      (codex 호출, 이미 sheet.png 있으면 재사용)
#       python tools/art/px_sheet.py --slice <sheet.png> <prefix> <cell>   (호출 없이 자르기만)
# 규칙: ArtConcepts/SPRITE_RULES.md "Codex 사용량 규칙". 실패해도 자동 재생성 안 함.
import sys, subprocess
from pathlib import Path
from PIL import Image

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / ".claude/skills/sprite-gen"))
from sprite_gen.frames.extract import _kcentroid_downscale
import px_cast   # CAST·NEW·CHAR 표와 베이스 경로, 모션 설명 재사용

EXE = px_cast.EXE
OUT = REPO / "Assets/Resources/Art/px"
ROWS = [("idle", 4, px_cast.IDLE), ("wind", 4, px_cast.WIND), ("hit", 2, px_cast.HIT), ("shock", 4, px_cast.SHOCK), ("dead", 6, px_cast.DEAD)]


def prompt(desc, rows, new=False):
    who = ("a NEW original character of our game, designed from this description, drawn in exactly the pixel size, outline and colour style of the attached images "
           "(they are other finished sprites of ours; do not copy their characters)") if new else "exactly the design of the FIRST attached image"
    lines = [f"A pixel-art animation sprite sheet of ONE character: {desc}, {who}.",
             f"The sheet has {len(rows)} horizontal rows, one animation per row, top to bottom; frames in a row go left to right, evenly spaced, "
             "every frame the same size, the whole body visible in every frame, feet on the same baseline within a row, clear empty space between frames and rows, no overlap:"]
    for i, (s, n, act) in enumerate(rows):
        lines.append(f"Row {i + 1} ({s}, {n} frames): {act.replace(px_cast.KEEP, '')}")
    lines += [px_cast.KEEP.replace("as the base image", "") if new else px_cast.KEEP, "Style: " + px_cast.STYLE + ". Fully transparent background, no grid lines, no labels, no text, no frame borders."]
    return "\n".join(lines)


def bands(mask_rows, min_gap):
    out, start, gap = [], None, 0
    for i, v in enumerate(mask_rows + [0] * (min_gap + 1)):
        if v:
            if start is None: start = i
            gap = 0; end = i
        elif start is not None:
            gap += 1
            if gap > min_gap: out.append((start, end + 1)); start = None
    return out


def fit_count(segs, n, total, dens=None):
    while len(segs) > 1:   # 떨어져 나온 작은 조각(무기 파편·이펙트)은 가까운 이웃 프레임에 붙임
        ws = sorted(b - a for a, b in segs); med = ws[len(ws) // 2]
        k = min(range(len(segs)), key=lambda i: segs[i][1] - segs[i][0])
        if segs[k][1] - segs[k][0] >= .4 * med: break
        j = k - 1 if k == len(segs) - 1 or (k > 0 and segs[k][0] - segs[k - 1][1] < segs[k + 1][0] - segs[k][1]) else k + 1
        a, b = min(k, j), max(k, j); segs[a:b + 1] = [(segs[a][0], segs[b][1])]
    while len(segs) > n:   # 가장 가까운 두 조각 합치기 (무기·이펙트가 떨어진 경우)
        k = min(range(len(segs) - 1), key=lambda i: segs[i + 1][0] - segs[i][1])
        segs[k:k + 2] = [(segs[k][0], segs[k + 1][1])]
    while len(segs) < n:   # 붙어 버린 프레임: 가장 넓은 조각을 가운데 60% 안에서 가장 비어 있는 세로줄로 자름
        k = max(range(len(segs)), key=lambda i: segs[i][1] - segs[i][0]); a, b = segs[k]
        if b - a < 1.6 * (segs[-1][1] - segs[0][0]) / n: segs.append(segs[-1]); continue   # 붙은 게 아니라 모델이 덜 그림: 마지막 프레임 반복
        lo, hi = a + (b - a) // 5, b - (b - a) // 5
        cut = min(range(lo, hi), key=lambda x: (dens[x] if dens else 0, abs(x - (a + b) / 2))) if hi > lo else (a + b) // 2
        segs[k:k + 1] = [(a, cut), (cut, b)]
    return segs


def slice_sheet(sheet, rows):
    im = Image.open(sheet).convert("RGBA"); a = im.getchannel("A").point(lambda v: 255 if v > 40 else 0)   # 사라지는 죽음 프레임(알파 60–120)도 잡히게
    W, H = im.size; px = a.load()
    rowsum = [sum(1 for x in range(0, W, 2) if px[x, y]) for y in range(H)]
    rb = [b for b in bands([v > 1 for v in rowsum], H // 80) if b[1] - b[0] > H // 20]
    rb = fit_count(rb, len(rows), H)
    frames = {}
    for (s, n, _), (y0, y1) in zip(rows, rb):
        dens = [sum(1 for y in range(y0, y1, 2) if px[x, y]) for x in range(W)]
        cs = fit_count([c for c in bands([d > 0 for d in dens], W // 120) if c[1] - c[0] > W // 60], n, W, dens)
        frames[s] = [im.crop((x0, y0, x1, y1)) for x0, x1 in cs]
    return frames


def despeck(f):
    # 떨어진 작은 덩어리(잔여 픽셀·이웃 프레임 조각) 제거 후 bbox로 자름: 프레임 면적의 0.4% 미만인 연결 덩어리
    import numpy as np
    from scipy import ndimage
    a = np.array(f.getchannel("A")) > 40; lab, n = ndimage.label(a)
    if n > 1:
        sizes = ndimage.sum(a, lab, range(1, n + 1)); keep = np.isin(lab, [i + 1 for i, v in enumerate(sizes) if v >= .004 * a.sum()])
        arr = np.array(f); arr[..., 3] = np.where(keep, arr[..., 3], 0); f = Image.fromarray(arr)
    return f.crop(f.getbbox())


def install(frames, prefix, cell, art_h=None, lift=None):   # lift = {모션: 바닥에서 띄울 px} (나는 몬스터)
    crops = {s: [despeck(f) for f in fs] for s, fs in frames.items()}
    faded = {id(f) for fs in crops.values() for f in fs if f.getchannel("A").getextrema()[1] < 200}   # 반투명으로 그린 프레임(사라지는 죽음)
    for fs in crops.values():
        for f in fs:
            if id(f) in faded: f.putalpha(f.getchannel("A").point(lambda v: 255 if v > 40 else 0))   # 축소에서 안 지워지게 불투명으로, 설치 때 150
    first = crops[next(iter(crops))]
    ref = max(f.height for f in first); refw = first[0].width   # 첫 프레임 폭 (죽음 줄만 설치할 땐 누운 프레임 폭은 빼야 함)
    k = min((art_h or cell - 6 - max((lift or {}).values(), default=0)) / ref, (cell - 2) / refw)   # 첫 모션(idle) 기준 크리처 하나에 배율 하나 (넓은 날개·지팡이도 칸 안에)
    # 죽음 줄만 첫 프레임(아직 서 있음)을 idle 키에 맞춤: 모델이 죽음 줄을 작게 그리는 경우 (±20%)
    rk = {s: k * (min(1.2, max(.85, ref / fs[0].height)) if s == "dead" and len(crops) > 1 else 1) for s, fs in crops.items()}
    small = {s: [_kcentroid_downscale(f, max(1, round(f.width * rk[s])), max(1, round(f.height * rk[s]))) for f in fs] for s, fs in crops.items()}
    fd = {s: [id(f) in faded for f in fs] for s, fs in crops.items()}
    allf = [f for fs in small.values() for f in fs]
    pal_src = Image.new("RGB", (sum(f.width for f in allf), max(f.height for f in allf)))
    x = 0
    for f in allf: pal_src.paste(f.convert("RGB"), (x, 0)); x += f.width
    pal = pal_src.quantize(32, Image.Quantize.FASTOCTREE)   # 시트 전체 한 팔레트
    for s, fs in small.items():
        strip = Image.new("RGBA", (cell * len(fs), cell), (0, 0, 0, 0))
        for i, f in enumerate(fs):
            q = f.convert("RGB").quantize(palette=pal, dither=Image.Dither.NONE).convert("RGBA")
            q.putalpha(f.getchannel("A").point(lambda v: (150 if fd[s][i] else 255) if v > 127 else 0))
            if q.width > cell or q.height > cell: q.thumbnail((cell, cell), Image.NEAREST)
            strip.alpha_composite(q, (i * cell + (cell - q.width) // 2, cell - q.height - (lift or {}).get(s, 0)))   # 발 = 셀 바닥
        strip.save(OUT / f"{prefix}_{s}.png"); print("ok", f"{prefix}_{s}.png", len(fs))
        if prefix.startswith("char_") and s == "idle":
            sil = strip.crop((0, 0, cell, cell)); al = sil.getchannel("A")
            Image.merge("RGBA", (*Image.new("RGB", sil.size, (0x93, 0x88, 0xaa)).split(), al)).save(OUT / f"{prefix}_sil.png")


def job(work, mid):
    prefix, cell, base, desc, _ = px_cast.spec(mid)
    rows = ROWS if prefix.startswith("mon_") else [("idle", 4, px_cast.BIDLE)]
    d = Path(work) / mid; d.mkdir(parents=True, exist_ok=True); sheet = d / "sheet.png"
    if not sheet.exists():
        new = not Path(base).exists()   # 디자인이 아직 없음: 설명 + 우리 스타일 참조 2장으로 디자인과 모션을 한 번에
        refs = [px_cast.AC / "raw/05_frogknight.png", px_cast.AC / "raw/06_wolfwarrior.png"] if new else [base]
        (d / "prompt.txt").write_text(prompt(desc, rows, new), encoding="utf-8")
        r = subprocess.run([str(EXE), "gen", "--provider", "codex", "--prompt-file", str(d / "prompt.txt"), *[a for f in refs for a in ("--ref", str(f))],
                            "--aspect-ratio", "3:2", "--transparent", "--out", str(sheet)], capture_output=True, text=True, encoding="utf-8",
                           env={**__import__("os").environ, "SPRITE_GEN_ROOT": str(px_cast.SG)})
        (d / "log.txt").write_text(r.stdout + r.stderr, encoding="utf-8")
        if r.returncode == 75 or "codex-unavailable" in r.stdout + r.stderr: sys.exit(f"{mid}: codex unavailable (exit 75) — stop, ask the user")
        if r.returncode: return print(mid, "FAIL gen", r.stderr[-300:])
    install(slice_sheet(sheet, rows), prefix, cell)


if __name__ == "__main__":
    if sys.argv[1] == "--slice":
        sheet, prefix, cell = sys.argv[2], sys.argv[3], int(sys.argv[4])
        rows = ROWS if prefix.startswith("mon_") else [("idle", 4, "")]
        install(slice_sheet(sheet, rows), prefix, cell)
    else:
        for mid in sys.argv[2:]: job(sys.argv[1], mid)   # 순서대로 하나씩: 병렬 호출 안 함
