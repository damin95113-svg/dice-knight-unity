# 새 캐스트(ArtConcepts 승인 스프라이트)를 게임 스트립으로: 승인 베이스 → 상태별 줄(gen-set) → pixel-unfake 추출 → Art/px 설치.
# 사용: python tools/art/px_cast.py <작업 폴더> [id ...] [--force]
#   id = 몬스터 id 또는 char_<직업>. 베이스는 CAST 표의 ArtConcepts 원본 PNG. 매핑: ArtConcepts/MAPPING.md
# 셀은 예전의 1.5배(48→72, 64→96, 32→48)이고 게임은 k=2/3으로 불러 화면 크기를 유지한다 (design/decisions.md).
import json, os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SG = REPO / ".claude/skills/sprite-gen"
EXE = SG / ".venv/Scripts/sprite-gen.exe"
PX = REPO / "Assets/Resources/Art/px"
AC = REPO / "ArtConcepts/sprites"

STYLE = ("true pixel art with big clean square pixels, continuous 1-pixel dark coloured outline, bold saturated high-contrast colours, "
         "flat colour clusters with hard shadow shapes, no dithering, no anti-aliasing")
KEEP = "Keep the exact same character design, proportions, palette and outline as the base image in every frame; same size, same baseline, feet planted. "
IDLE = KEEP + "gentle idle loop: breathing, small bob, a tiny secondary motion (ears, cloth, weapon tip); loops seamlessly"
WIND = KEEP + "attack wind-up held and trembling: weapon or arms drawn back, leaning forward, angry eyes, ready to strike"
HIT = KEEP + "hurt reaction: frame 1 recoiling squashed with eyes shut tight in pain, frame 2 recovering half-way back to the normal pose"
SHOCK = KEEP + ("shocked and scared, realising it is about to die: eyes wide open with tiny pupils, mouth open in a gasp, body stiff and leaning back, "
                "a small sweat drop, trembling slightly between frames; loops")
DEAD = KEEP + ("death: frame 1 struck and recoiling, frame 2 knees buckling, frame 3 falling over sideways, frame 4 collapsed on the ground, "
               "frame 5 lying flat and starting to fade, frame 6 lying flat as a faint grey-tinted body")


def mon_states():
    return {"idle": (4, 6, True, IDLE), "wind": (4, 8, True, WIND), "hit": (2, 10, False, HIT),
            "shock": (4, 10, True, SHOCK), "dead": (6, 10, False, DEAD)}


# id: (셀, 베이스 PNG(ArtConcepts 기준), 설명)
CAST = {
    "goblin": (72, "raw/01_chicken_v2.png", "a plump cream hen adventurer with a red comb, googly eyes, a leather bandolier of potions and a short sword"),
    "orc": (72, "raw/02_ogre_v2.png", "a huge round teal ogre with tusks, a red nose, belly straps, a skull buckle and a cleaver"),
    "shade": (72, "raw/03_swampcloak_v2.png", "a small swamp creature hidden under a huge mossy green camouflage cloak with two horn-ears and peeking yellow eyes"),
    "brute": (72, "raw/04_gorilla_v2.png", "a blocky hunched orange gorilla brute with long arms and a tall spear"),
    "paladin": (72, "raw/05_frogknight.png", "a small frog knight with big orange eyes, brown leather armour, a sword and a round orange shield"),
    "ghoul": (72, "raw/06_wolfwarrior.png", "a stocky dark navy wolf-bear warrior with tan ears, red eyes and a double-bladed axe"),
    "thief": (72, "raw/08_maskedrogue_v3.png", "a hunched rogue under a teal quilted hood with a big white mask and two kunai"),
    "runeknight": (72, "raw/10_antlerknight_v3.png", "a squat knight in a purple bucket helm with branching antlers, a war hammer and a round shield"),
    "ironclad": (72, "batch2/raw/13_gingerknight.png", "a stout knight with a ginger beard, grey plate coat, blue gauntlets, sword and round shield"),
    "jailer": (72, "batch2/raw/14_beardwarrior.png", "a long-haired bearded warrior in dark scale armour with a tan cloak and a dagger"),
    "hexer": (72, "batch2/raw/15_robedsword.png", "a long-haired swordsman in a flowing black robe with a red-hilted sword"),
    "priest": (72, "batch2/raw/17_frogguard.png", "a frog guardsman with a crested black helmet and red plume, white coat, striped trousers and a sabre"),
    "warden": (72, "batch2/raw/20_pillbug.png", "a pillbug knight with a green segmented shell hood, a striped spear and an orange shield"),
    "skel": (72, "batch2/raw/19_lizardspear.png", "a lizard spearman with blue fins, a tail, a spear and a round shield"),
    "bomb": (72, "batch2/raw/22_bambooocto.png", "an octopus creature with a cone bamboo-shoot shell head and tan tentacles"),
    "blindking": (96, "batch2/raw/21_pomegranate.png", "the pomegranate king (boss): a red pomegranate fruit head with a crown-shaped top, crimson armour, a white sword and a shield"),
}
# 새 디자인(베이스가 아직 없음 → ArtConcepts/sprites/new/raw/<id>.png 로 먼저 생성): px_new.py
NEW = ["slime", "bat", "imp", "rune", "split", "slimelet", "warlock", "witch", "archer", "wraith", "lich", "archmage"]
NEWCELL = {"slimelet": 48, "lich": 96, "archmage": 96}


# 직업: 전신 스프라이트 → 상반신 베이스(ArtConcepts/sprites/busts/<id>.png, 없으면 codex로 생성) → char_<id> (72 셀, HUD·카드) + char_<id>_big (160 셀, 허브 가운데)
CHAR = {"knight": "raw/09_hornknight_v2.png", "mystic": "raw/07_musketeermage_v3.png", "monk": "batch2/raw/16_alchemist.png",
        "storm": "batch2/raw/11_squidmonk.png", "hunter": "batch2/raw/12_redhat.png", "gambler": "batch2/raw/18_fishrogue.png"}
BUST = ("An upper-body bust portrait of the character in the FIRST attached image: exactly the same design, face, headwear, colours and outfit, "
        "head, shoulders and chest filling the whole frame, centred, facing three-quarter right, holding or showing their signature item near the chest. "
        "High-detail but clean pixel art: about 150 art pixels tall, every art pixel a crisp square block (about 7 image pixels each), "
        "continuous 1-pixel dark coloured outline, bold saturated high-contrast colours, flat colour clusters with hard shadow shapes, 3-4 tone shading lit from the top-left, "
        "no dithering, no anti-aliasing, no blur. Fully transparent background, no frame, no text. "
        "The other attached images are our finished sprites: match their outline and colour style.")
BIDLE = "Keep the exact same bust design, framing and palette in every frame; gentle idle loop: breathing, a slow blink in one frame, a tiny sway of hair or cloth"


def bust_base(cid, log):
    out = AC / f"busts/{cid}.png"; out.parent.mkdir(parents=True, exist_ok=True)
    if not out.exists():
        run([EXE, "gen", "--provider", "codex", "--ref", AC / CHAR[cid], "--ref", AC / "raw/05_frogknight.png", "--ref", AC / "raw/06_wolfwarrior.png",
             "--transparent", "--aspect-ratio", "1:1", "--out", out, "--prompt", BUST], log)
    return out


def run(args, log):
    log.write("$ " + " ".join(map(str, args)) + "\n"); log.flush()
    r = subprocess.run([str(a) for a in args], stdout=log, stderr=subprocess.STDOUT, env={**os.environ, "SPRITE_GEN_ROOT": str(SG)})
    if r.returncode == 75: raise SystemExit("codex unavailable (exit 75): ask the user")
    if r.returncode: raise RuntimeError(f"exit {r.returncode}: {args[1]}")


def spec(mid, log=None):
    if mid.startswith("char_"):
        cid = mid[5:].removesuffix("_big"); big = mid.endswith("_big")
        return mid, 160 if big else 72, bust_base(cid, log), f"upper-body bust of the {cid} hero", {"idle": (4, 6, True, BIDLE)}
    if mid in CAST:
        cell, base, desc = CAST[mid]; return "mon_" + mid, cell, AC / base, desc, mon_states()
    if mid in NEW:
        return "mon_" + mid, NEWCELL.get(mid, 72), AC / f"new/raw/{mid}.png", (AC / f"new/raw/{mid}.txt").read_text(encoding="utf-8").split("Character: ")[-1].strip(), mon_states()
    raise KeyError(mid)


def job(work, mid, force):
    if not force and (work / mid / "installed").exists(): return mid, "skip"
    d = work / mid; d.mkdir(parents=True, exist_ok=True)
    with open(d / "log.txt", "a", encoding="utf-8") as log:
        try:
            prefix, cell, base, desc, states = spec(mid, log)
            assert base.exists(), f"no base {base}"
            req = {"states": {k: {"frames": f, "fps": fps, "loop": lp, "action": a} for k, (f, fps, lp, a) in states.items()}}
            (d / "req.json").write_text(json.dumps(req), encoding="utf-8")
            if not (d / "run" / "gen-set-done").exists():
              run([EXE, "prepare", "--out-dir", d / "run", "--character-id", mid, "--base-image", base, "--description", desc,
                 "--style", STYLE, "--cell-size", cell, "--safe-margin", 1,
                 "--request", d / "req.json", "--fit-pixel-unfake", "--fit-palette-size", 32, "--fit-align-x", "foot-centroid", "--fit-align-y", "bottom", "--force"], log)
              run([EXE, "gen-set", "--run-dir", d / "run", "--provider", "codex"], log); (d / "run" / "gen-set-done").write_text("ok")
            run([EXE, "extract", "--run-dir", d / "run", "--edge-pixel-threshold", 200, "--min-used-pixels", 20], log)   # 셀 여백 1px이라 넓은 자세는 가장자리에 닿는다 (잘림 아님)
            run([EXE, "compose-atlas", "--run-dir", d / "run", "--min-used-pixels", 20], log)
            run([sys.executable, REPO / "tools/art/px_install.py", d / "run", prefix], log)
            (d / "installed").write_text("ok")
            return mid, "ok"
        except Exception as e:
            log.write(f"FAIL {e}\n"); return mid, f"FAIL {e}"


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if x != "--force"]; force = "--force" in sys.argv
    work = Path(a[0]); ids = a[1:] or [*CAST, *NEW]
    with ThreadPoolExecutor(4) as ex:
        for mid, st in ex.map(lambda m: job(work, m, force), ids): print(mid, st, flush=True)
