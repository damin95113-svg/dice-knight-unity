# 픽셀 아트 일괄 생성: sprite-gen(codex)로 베이스 → 상태별 줄 → pixel-unfake 추출 → Art/px 설치.
# 사용: python tools/art/px_batch.py <작업 폴더> [id ...]   id = 몬스터 id(MON) 또는 EXTRA 이름(char_knight, smith ...)   (id 생략 = 전부, 이미 설치된 것은 건너뜀; --force 로 다시)
# 계약·결정: design/pixel-art.md. 스타일 기준은 슬라임 베이스(--style-ref)와 예전 그림(Art/mon_<id>.png)이다.
import json, os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SG = REPO / ".claude/skills/sprite-gen"
EXE = SG / ".venv/Scripts/sprite-gen.exe"
PX = REPO / "Assets/Resources/Art/px"

STYLE = ("true pixel art on a coarse grid of about 40 pixels tall, every pixel a clean square block, no anti-aliasing, no gradients, "
         "a 1-pixel dark plum outline (#1a1020), about 12 colours with hue-shifted shading, one bright highlight, front view, "
         "standing on the bottom edge, readable at small size, like a hand-placed 16-bit console sprite. Cute-creepy dungeon monster in a dark violet world.")
HIT = "hurt reaction: frame 1 recoiling squashed with eyes shut tight in pain, frame 2 recovering half-way back to the normal pose"

# id: (cell, key, 설명, 예비 동작)
MON = {
    "bat": (48, "green", "a small purple bat: round body, big leathery wings spread, pointy ears, yellow eyes, two tiny white fangs", "wings raised high, angry red eyes, mouth open wide with fangs, about to dive"),
    "goblin": (48, "magenta", "a goblin: big green head with long pointy ears, round yellow eyes, one snaggle tooth, brown leather tunic with a gold button", "angry red eyes and frown, mouth open with teeth, leaning forward ready to lunge"),
    "imp": (48, "green", "a red imp: round red body, dark curved horns, angry brows, yellow eyes, small fangs, a thin red tail with an arrow tip", "crouched low, red glowing eyes, grinning with fangs, tail whipping, about to charge"),
    "skel": (48, "green", "a skeleton shield-bearer: bone-white skull with cyan eye glints in dark sockets, rib cage, holding a steel-blue kite shield with a white cross", "shield raised in front, sockets glowing red, jaw open"),
    "rune": (48, "green", "a rune golem: blocky grey-violet stone body, stubby stone arms, a visor slit with cyan eyes, a glowing violet rune circle on its chest", "fists raised, eyes red, chest rune glowing hot pink"),
    "split": (48, "green", "a big blue slime with a crack down its middle, two pairs of small eyes as if about to split in two, glossy highlight", "angry red eyes, crack glowing, squashed low about to burst"),
    "slimelet": (32, "green", "a tiny light-blue slime blob, two dot eyes, small smile, glossy highlight", "angry tiny red eyes, squashed, about to hop"),
    "orc": (48, "green", "a hulking orc: broad brown-orange body, heavy brow, two big ivory tusks, small yellow eyes, scarred face", "fists clenched raised, red eyes, mouth roaring open with tusks"),
    "priest": (48, "magenta", "a hooded priest: deep blue robe and hood, face hidden in shadow with two cyan dot eyes, a gold holy cross on the chest, faint green healing glow", "arms raised, cross glowing bright green, eyes bright"),
    "hexer": (48, "blue", "a hex witch: tall purple pointed hat with a gold band, sickly green face with a frown, purple robe, holding a glowing violet magic orb", "orb held high and crackling violet, eyes red, mouth open casting"),
    "bomb": (48, "green", "a bomb bug: round black bomb body with six tiny legs, angry red eyes, a lit fuse on top with an orange spark", "body swelling and glowing orange-red from inside, fuse sparking hard, eyes furious"),
    "lich": (64, "green", "the lich king (boss): a skull with violet glowing eyes and a gold crown, tall dark purple robe with gold trim runes, holding a staff topped with a violet orb, floating", "arms spread, orb blazing violet, eyes red, robe flaring"),
    "warlock": (48, "green", "a short warlock in a hooded dark robe, face only darkness with two glowing dot eyes, holding a staff as tall as himself with a padlock hanging on it", "staff raised high, the padlock glowing violet"),
    "witch": (48, "green", "a dark witch with a wide-brimmed pointed hat, a pair of chipped blunt scissors in one hand and a snapped thread in the other", "scissors opened wide, thread pulled taut, red eyes"),
    "archer": (48, "green", "a skinny skeleton archer kneeling on one knee, bow lowered, three arrows in a quiver on its back, jaw rattling", "bow drawn to full, a spark of light on the arrow tip"),
    "shade": (48, "magenta", "a flat black shadow figure half-risen from the floor, edges dissolving like smoke, only two sharp silver daggers clearly drawn, two pale eyes", "body stretched long sideways, daggers crossed, eyes red"),
    "warden": (48, "magenta", "a shield warden: a tower shield wider than its body, only the top of a helmet visible behind it, small wing plates on both sides of the shield", "shield slammed into the ground, side wing plates spread open"),
    "ghoul": (48, "magenta", "a hunched starving ghoul: skinny grey-green body, long arms, a big vertical mouth with teeth on its belly", "down on all fours, belly mouth gaping wide, red eyes"),
    "wraith": (48, "magenta", "a wraith: a floating burial shroud torn at the bottom, an empty hood where the head should be, one hole in its chest, pale blue-white", "hood pouring forward and stretched, chest hole widening, red glint inside"),
    "jailer": (48, "magenta", "a fat jailer with an iron mask, a ring of keys at the waist, holding a chain that ends in a hook", "chain swung in a circle above the head, red eyes behind the mask"),
    "runeknight": (48, "magenta", "a rune knight in full plate armour, a round window on the chest plate showing a glowing rune number, leaning on a greatsword planted in the ground", "greatsword lifted over the shoulder, the chest rune window dark"),
    "archmage": (64, "green", "the archmage of the black book (boss): a thin old man with a long beard floating above the ground, a big open black book floating in front of him, pages with padlock and scissors marks", "both arms spread wide, book pages flipping fast, violet light"),
    "blindking": (64, "magenta", "the blind king (boss): a huge king seated on a throne, eyes covered with bandages, a crown set with blank bone-grey dice instead of gems, a small plate with a forbidden eye floating before his chest", "rising from the throne, sceptre swung back, bandages loosening"),
}

IDLE = "gentle idle loop: breathing or bobbing, small secondary motion; same size, same baseline"
BUST = "a head-and-shoulders portrait bust, centred, filling the frame"
# 캐릭터 초상·대장간: 이름 → (셀, 키, 예전 그림, 설명, 상태들)
EXTRA = {
    "char_knight": (48, "magenta", "char_knight", f"{BUST} of an apprentice knight: closed steel great-helm with a dark visor slit and two cyan eye glints, red plume, a gold rivet", {"idle": (4, 6, IDLE)}),
    "char_gambler": (48, "green", "char_gambler", f"{BUST} of a gambler girl: dark purple top hat with a gold band, pink hair, playful eyes, holding up one white die", {"idle": (4, 6, IDLE)}),
    "char_hunter": (48, "magenta", "char_hunter", f"{BUST} of a hooded hunter: tan pointed hood, face in shadow with two yellow eyes, a spear tip over the shoulder, olive cloak", {"idle": (4, 6, IDLE)}),
    "char_storm": (48, "magenta", "char_storm", f"{BUST} of a storm caller: spiky teal electric hair, pale face, teal eyes, dark navy robe with a lightning mark", {"idle": (4, 6, IDLE)}),
    "char_monk": (48, "green", "char_monk", f"{BUST} of a gentle monk: cream hood, round kind face, small smile, pink prayer beads, a small green potion", {"idle": (4, 6, IDLE)}),
    "char_mystic": (48, "green", "char_mystic", f"{BUST} of a mystic: deep purple hood, face only darkness with two white eyes and a faint smile, a violet spiral floating by the hood", {"idle": (4, 6, IDLE)}),
    "smith": (64, "magenta", "smith", "a big stout one-eyed blacksmith drawn large, about 60 pixels tall, filling the whole frame height: big round eye with a monocle-like brass ring, dark beard, leather apron, holding a small hammer whose head is a white die", {"idle": (4, 6, IDLE), "strike": (2, 8, "frame 1 hammer raised high over the head, frame 2 hammer slammed down in front at waist height")}),
    "smith_anvil": (48, "magenta", "smith_anvil", "a dark steel blacksmith anvil on a short stone base, side view", {"idle": (1, 1, "still")}),
    "hand": (32, "magenta", "hand", "a white cartoon glove hand pointing up with the index finger, dark outline", {"idle": (1, 1, "still")}),
}


def run(args, log):
    log.write("$ " + " ".join(map(str, args)) + "\n"); log.flush()
    r = subprocess.run([str(a) for a in args], stdout=log, stderr=subprocess.STDOUT, env={**os.environ, "SPRITE_GEN_ROOT": str(SG)})
    if r.returncode == 75: raise SystemExit("codex unavailable (exit 75): ask the user")
    if r.returncode: raise RuntimeError(f"exit {r.returncode}: {args[1]}")


def spec(mid):
    if mid in EXTRA:
        cell, key, old, desc, st = EXTRA[mid]
        return mid, cell, key, old, desc, {k: {"frames": f, "fps": fps, "loop": f > 1, "action": a} for k, (f, fps, a) in st.items()}
    cell, key, desc, wind = MON[mid]
    return "mon_" + mid, cell, key, "mon_" + mid, desc, {
        "idle": {"frames": 4, "fps": 6, "loop": True, "action": IDLE},
        "wind": {"frames": 4, "fps": 8, "loop": True, "action": f"attack wind-up held and trembling: {wind}; same size, same baseline"},
        "hit": {"frames": 2, "fps": 10, "loop": False, "action": HIT}}


def job(work, style_ref, mid, force):
    prefix, cell, key, oldname, desc, states = spec(mid)
    if not force and (PX / f"{prefix}_idle.png").exists(): return mid, "skip"
    d = work / mid; d.mkdir(parents=True, exist_ok=True)
    with open(d / "log.txt", "a", encoding="utf-8") as log:
        try:
            old = REPO / f"Assets/Resources/Art/{oldname}.png"
            refs = ["--ref", style_ref] + (["--ref", old] if old.exists() else [])
            lead = ("Match the pixel art style, outline and pixel size of the first reference image exactly. "
                    + ("Depict the same character as the second reference image. " if old.exists() else ""))
            if not (d / "base.png").exists():
                run([EXE, "gen", "--provider", "codex", *refs, "--transparent", "--chroma-key", "green" if key == "green" else "magenta",
                     "--out", d / "base.png", "--report", d / "base.json", "--prompt", f"{lead}Draw {desc}. Style: {STYLE}"], log)
            req = {"states": states}
            (d / "req.json").write_text(json.dumps(req), encoding="utf-8")
            run([EXE, "prepare", "--out-dir", d / "run", "--character-id", mid, "--base-image", d / "base.png", "--description", desc,
                 "--style", "true pixel art, 1px dark plum outline, limited palette, hue-shifted shading", "--cell-size", cell, "--safe-margin", 1,
                 "--request", d / "req.json", "--fit-pixel-unfake", "--fit-palette-size", 32, "--fit-align-x", "foot-centroid", "--fit-align-y", "bottom", "--force"], log)
            run([EXE, "gen-set", "--run-dir", d / "run", "--provider", "codex"], log)
            run([EXE, "extract", "--run-dir", d / "run"], log)
            run([EXE, "compose-atlas", "--run-dir", d / "run"], log)
            run([EXE, "compose-gif", "--run-dir", d / "run", "--out-dir", d / "run/previews"], log)
            run([sys.executable, REPO / "tools/art/px_install.py", d / "run", prefix], log)
            return mid, "ok"
        except Exception as e:
            log.write(f"FAIL {e}\n"); return mid, f"FAIL {e}"


if __name__ == "__main__":
    a = [x for x in sys.argv[1:] if x != "--force"]; force = "--force" in sys.argv
    work = Path(a[0]); ids = a[1:] or [*MON, *EXTRA]
    style_ref = work / "style_ref.png"
    assert style_ref.exists(), "work/style_ref.png (승인된 슬라임 베이스) 필요"
    with ThreadPoolExecutor(4) as ex:
        for mid, st in ex.map(lambda m: job(work, style_ref, m, force), ids): print(mid, st, flush=True)
