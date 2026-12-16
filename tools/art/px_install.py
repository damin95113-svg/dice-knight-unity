# sprite-gen 런의 아틀라스(sprite-sheet-alpha.png + manifest.json)를 게임용 가로 스트립으로 설치한다.
# 사용: python tools/art/px_install.py <run-dir> <prefix>   예) ... runs/slime mon_slime
#   → Assets/Resources/Art/px/<prefix>_<state>.png  (정사각 프레임을 가로로 이어 붙임, 프레임 수 = 폭 / 높이)
# 계약: design/pixel-art.md §프레임 계약
import json, sys
from pathlib import Path
from PIL import Image

run, prefix = Path(sys.argv[1]), sys.argv[2]
out = Path(__file__).resolve().parents[2] / "Assets/Resources/Art/px"
out.mkdir(parents=True, exist_ok=True)
man = json.loads((run / "manifest.json").read_text(encoding="utf-8"))
lay = man["frame_layout"]
sheet = Image.open(run / lay.get("sheet", "sprite-sheet-alpha.png") if "sheet" in lay else run / "sprite-sheet-alpha.png").convert("RGBA")
for state, cells in lay["rows"].items():
    w, h = cells[0]["w"], cells[0]["h"]
    assert w == h, f"{state}: frames must be square ({w}x{h})"
    strip = Image.new("RGBA", (w * len(cells), h), (0, 0, 0, 0))
    for i, c in enumerate(cells):
        strip.paste(sheet.crop((c["x"], c["y"], c["x"] + w, c["y"] + h)), (i * w, 0))
    strip.save(out / f"{prefix}_{state}.png")
    print("ok", f"{prefix}_{state}.png", len(cells), "frames")
    if prefix.startswith("char_") and state == "idle":   # 잠긴 캐릭터 실루엣: idle 0번 프레임을 한 색으로
        sil = strip.crop((0, 0, w, h)); a = sil.getchannel("A")
        Image.merge("RGBA", (*Image.new("RGB", sil.size, (0x93, 0x88, 0xaa)).split(), a)).save(out / f"{prefix}_sil.png")
        print("ok", f"{prefix}_sil.png")
