# 유물 아이콘 23종: codex로 6x4 시트 한 장 → 격자로 칸 자르기 → 24px 픽셀 아이콘(relic_<id>_idle.png, 1프레임).
# 사용: python tools/art/px_relics.py <작업 폴더>   (<작업 폴더>/style_ref.png 필요 = 승인된 슬라임 base)
import os, subprocess, sys
from pathlib import Path
from PIL import Image

REPO = Path(__file__).resolve().parents[2]
SG = REPO / ".claude/skills/sprite-gen"; EXE = SG / ".venv/Scripts/sprite-gen.exe"
PX = REPO / "Assets/Resources/Art/px"
N = 24   # 아이콘 칸(텍셀). 22텍셀 안에 그림, 1텍셀 여백
RELICS = [
    ("echo", "a small bronze bell with sound rings"), ("mirror", "a hand mirror with a twin reflection"), ("crown", "a gold crown with three points"),
    ("weight", "a grey lead plumb weight on a string"), ("fourth", "a white die with four pips"), ("thorns", "a green chest armour covered in thorns"),
    ("iron", "a blue iron kite shield"), ("fang", "a single red-tipped vampire fang"), ("odd", "an orange amulet with a 3-pip die face"),
    ("six", "a gold wax seal stamped with a 6-pip die face"), ("glass", "a sand hourglass"), ("hammer", "a big brown giant's war hammer"),
    ("grail", "a pink-gold chalice of life with a heart"), ("arrow", "a teal piercing arrowhead"), ("shadow", "a purple shadowy eye"),
    ("pouch", "a small tan leather coin pouch tied with string"), ("brim", "a cup overflowing with cyan liquid"), ("joker", "a pink jester hat with bells"),
    ("ladder", "blue stepping stones in a row"), ("fork", "a red two-pronged spear head"), ("parry", "a steel sword crossing a buckler with a spark"),
    ("spike", "a rusty floor plate with spikes"), ("hmark", "a green hunter's target mark with an arrow"),
]


def run(args):
    r = subprocess.run([str(a) for a in args], env={**os.environ, "SPRITE_GEN_ROOT": str(SG)})
    if r.returncode == 75: raise SystemExit("codex unavailable (exit 75)")
    if r.returncode: raise SystemExit(f"failed: {args[1]}")


def to_px(im):
    """잘린 칸(투명 배경) → N×N 픽셀 아이콘: 알파 bbox를 22텍셀 안에 맞춰 BOX 축소, 알파 문턱, 32색."""
    im = im.convert("RGBA"); bb = im.getchannel("A").point(lambda a: 255 if a > 96 else 0).getbbox()
    if not bb: return None
    im = im.crop(bb); k = (N - 2) / max(im.size); w, h = max(1, round(im.width * k)), max(1, round(im.height * k))
    sm = im.resize((w, h), Image.BOX); a = sm.getchannel("A").point(lambda v: 255 if v > 110 else 0)
    rgb = sm.convert("RGB").quantize(32, method=Image.Quantize.MEDIANCUT).convert("RGB")
    out = Image.new("RGBA", (N, N)); out.paste(Image.merge("RGBA", (*rgb.split(), a)), ((N - w) // 2, N - 1 - h)); return out


def main(work):
    work = Path(work); d = work / "relics"; d.mkdir(parents=True, exist_ok=True); sheet = d / "sheet.png"
    if not sheet.exists():
        cells = "; ".join(f"{i + 1}. {t}" for i, (_, t) in enumerate(RELICS))
        prompt = ("Match the chunky pixel art style, outline and shading of the reference. A 6 columns x 4 rows grid sheet of 24 separate small game item icons, "
                  "each centred in its own equal cell with wide empty gaps, plain flat magenta background, no text, no labels, no grid lines. "
                  f"Reading order left to right, top to bottom: {cells}; 24. leave empty.")
        run([EXE, "gen", "--provider", "codex", "--ref", work / "style_ref.png", "--transparent", "--chroma-key", "magenta",
             "--aspect-ratio", "3:2", "--out", sheet, "--report", d / "sheet.json", "--prompt", prompt])
    sh = Image.open(sheet).convert("RGBA"); cw, ch = sh.width / 6, sh.height / 4   # 칸이 넓게 떨어져 있어 단순 격자 자르기로 충분
    for i, (rid, _) in enumerate(RELICS):
        c, r = i % 6, i // 6; icon = to_px(sh.crop((round(c * cw), round(r * ch), round((c + 1) * cw), round((r + 1) * ch))))
        if icon is None: print("MISSING", rid); continue
        icon.save(PX / f"relic_{rid}_idle.png"); print("ok", rid)


if __name__ == "__main__":
    main(sys.argv[1])
