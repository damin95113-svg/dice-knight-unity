# 유물 아이콘 2차(157종): 기존 23종 아이콘을 6x4로 확대한 시트를 스타일 참조로, codex로 24칸 시트 여러 장 → px_relics.to_px로 24텍셀 아이콘.
# 사용: python tools/art/px_relics2.py <작업 폴더> [시트 번호...]   이미 있는 relic_<id>_idle.png 는 건너뛴다.
import sys
from pathlib import Path
from PIL import Image
sys.path.insert(0, str(Path(__file__).parent))
from px_relics import EXE, PX, run, to_px

RELICS = [
    ("allin", "a red fist slamming three dice together"), ("ricochet", "a silver bullet bouncing off with a zigzag trail"), ("buckler", "two small round steel bucklers"),
    ("nearrune", "a crooked purple key"), ("sandbag", "a tan burlap sandbag"), ("breath", "a light blue shield with a circular arrow"),
    ("loot", "an open gold loot sack spilling coins"), ("halfstep", "two small dice showing 1 and 2 side by side"), ("stairs", "a blue wizard staff shaped like stairs"),
    ("twopair", "a lilac ring with two pairs of gems"), ("feast", "a dining table with roast chicken"), ("pairguard", "two small blue shields linked together"),
    ("bulwark", "a grey stone castle wall crest"), ("volley", "three yellow-green arrows flying in parallel"), ("lonekey", "a single lilac key with one tooth"),
    ("siege", "an olive battle formation of spears"), ("domino", "a row of falling domino tiles"), ("hone", "a grey whetstone with a spark"),
    ("vanguard", "a red vanguard banner flag on a pole"), ("chase", "running boot footprints with motion lines"), ("tiny", "a very small white die"),
    ("bigdie", "a big chunky white die"), ("oath", "a red berserker skull helmet with horns"), ("flip", "a die flipping with a curved arrow"),
    ("pin", "a steel pushpin stuck in a die"), ("blood", "a blood red contract scroll with a drop"), ("toss", "a cup throwing all dice into the air"),
    ("calm", "a calm blue still water drop"), ("even", "a blue amulet with a 4-pip die face"), ("smallfry", "a tiny red chili pepper"),
    ("lucky7", "a four-leaf clover with a gold coin"), ("ace", "an ace playing card"), ("wild6", "a rainbow die showing six"),
    ("brand", "a glowing orange branding iron"), ("chains", "a broken iron chain"), ("bash", "a shield with a big impact burst"),
    ("gate", "a heavy iron portcullis gate"), ("bandage", "a white rolled bandage"), ("cornerstone", "a single grey stone block with a small shield"),
    ("riposte", "a shield with a curved counter-attack arrow"), ("ward", "a teal protective charm talisman"), ("overkill", "a fist punching through with leftover energy"),
    ("axe", "a big executioner axe"), ("hydra", "a forked chain lightning bolt"), ("shard", "a glowing purple rune shard"),
    ("twinbolt", "two twin yellow lightning bolts"), ("coil", "a copper tesla coil with sparks"), ("horn", "a brown hunting horn"),
    ("eye", "a swirling storm eye cyclone"), ("timethief", "a thief hand stealing a pocket watch"), ("growcrown", "a small gold crown with a green sprout"),
    ("ram", "a wooden battering ram with an iron head"), ("prism", "a crystal prism splitting a rainbow"), ("resonance", "two singing tuning forks"),
    ("chainrx", "a relay baton with chain links"), ("catapult", "a wooden catapult"), ("phoenix", "a fiery orange phoenix feather"),
    ("bigpair", "two big dice showing six and six"), ("lowpair", "two small dice showing one and one"), ("snakeeyes", "a green snake with two red eyes"),
    ("stepwall", "a stepped stone wall like a staircase"), ("longjump", "a jumping boot with a long arc"), ("oddeven", "a black and white yin-yang die"),
    ("pyramid", "a golden pyramid"), ("crescendo", "rising music bars getting bigger"), ("fivefinger", "a tower of five stacked dice"),
    ("fhheal", "a small house gift box with a heart"), ("quadwall", "four layered shields"), ("fivebell", "four small golden bells together"),
    ("tripleroll", "three dice with circular arrows"), ("lonewolf", "a grey wolf head howling"), ("sniper", "a sniper crosshair scope"),
    ("scatter", "seeds scattering in four directions"), ("edges", "two shields at left and right edges"), ("bullseye", "a red and white bullseye target"),
    ("checker", "a black and white checkerboard"), ("onepunch", "a single huge red boxing glove"), ("twinshot", "two identical arrows side by side"),
    ("pickoff", "a small arrow hitting a tiny skull"), ("giantslayer", "a sword against a giant's skull"), ("soloheal", "a single green heart with a die"),
    ("spreadguard", "small shields spread apart"), ("thickskin", "a thick brown hide leather patch"), ("lastwall", "a cracked red last stand wall"),
    ("turtle", "a green turtle shell"), ("heavysix", "a heavy iron shield with six studs"), ("openguard", "a shield raised with a starting flag"),
    ("tempered", "a tempered steel chestplate glowing"), ("ironwill", "an iron fist clenched"), ("tumble", "a rolling dodge swirl with a boot"),
    ("stance", "a fencing stance sword raised"), ("bunker", "a sandbag bunker dome"), ("killstreak", "three skulls in a row with flames"),
    ("vampstaff", "a dark red vampire staff with a bat"), ("finisher", "a dagger with a finishing slash"), ("rerollbank", "a piggy bank with a die"),
    ("bloodrage", "an angry red face with blood drops"), ("exact", "a gold measuring scale balanced"), ("momentum", "a rolling boulder with speed lines"),
    ("quake", "a cracked ground with tremor lines"), ("splash", "a blue water splash"), ("firecracker", "a red firecracker exploding"),
    ("thunderclock", "a clock with a lightning bolt"), ("meteor", "a flaming meteor falling"), ("nova", "a bright white starburst"),
    ("shock", "a crackling electric spark ball"), ("allshake", "a shaking dice cup"), ("rollsave", "a jar saving dice"),
    ("rerollguard", "a shield with dice embedded"), ("freeroll", "a die with a free ticket"), ("gambit", "a chess pawn with a die"),
    ("deepbreath", "a blue wind breath swirl"), ("fiveglove", "a glove showing five fingers"), ("triangle", "a golden triangle"),
    ("lowroad", "a muddy low dirt road"), ("highroad", "a tall golden top hat"), ("perfect10", "a gold medal with a star"),
    ("ascending", "ascending bar chart arrow"), ("dicecount", "a pile of many small dice"), ("quickcharge", "a battery with a lightning bolt"),
    ("spellward", "a magic shield with runes"), ("meditate", "a lotus flower glowing"), ("overcharge", "an overflowing glowing blue orb"),
    ("spellecho", "a magic wand with echoing rings"), ("refund", "a coin with a return arrow"), ("snooze", "a sleeping cap with Zzz"),
    ("stall", "a slow snail"), ("alarm", "a ringing red alarm bell"), ("firstcontact", "a handshake glove"),
    ("blitz", "a lightning fast dash arrow"), ("latebloom", "a flower blooming late on a branch"), ("strongbones", "a big white bone"),
    ("training", "a wooden training dummy"), ("callus", "a rough tan palm with callus"), ("fame", "a gold medal with a dragon skull"),
    ("scars", "a face with crossed scars"), ("collector", "an open display box of trinkets"), ("halfrune", "a rune stone cracked in half"),
    ("canopener", "a can opener cutting a tin"), ("lightsout", "an extinguished candle with smoke"), ("exorcist", "a holy cross with light rays"),
    ("sparedie", "a spare die in a small pouch"), ("finaldie", "a die with a starting flag"), ("carver", "a carving chisel and a carved die"),
    ("jackpot", "a slot machine with three cherries"), ("overflowheal", "an overflowing heart potion"), ("dazzle", "a purple dizzy bomb with stars"),
    ("stormcloud", "a dark yellow storm cloud"), ("bastion", "a purple tower shield with a sword"), ("pilgrim", "a green pilgrim walking staff"),
    ("mirage", "a translucent teal ghostly mirage"), ("secondwind", "a purple swirling wind with a heart"), ("kshield", "a gold knight's heater shield with a cross"),
    ("stash", "a gold gambler's coin purse with dice"), ("stormrod", "a blue thunder rod scepter"), ("phantom", "a lilac haunted mirror with a ghost"),
    ("beads", "a pink buddhist prayer bead necklace"),
]


def style_ref(path):
    """기존 23종 아이콘을 6x4 격자로 8배 확대해 마젠타 위에 깐 참조 시트."""
    old = sorted(p for p in PX.glob("relic_*_idle.png") if p.stem[6:-5] not in {r for r, _ in RELICS})[:24]
    S = 24 * 8; G = S + 64; sh = Image.new("RGBA", (G * 6, G * 4), (255, 0, 255, 255))
    for i, p in enumerate(old):
        im = Image.open(p).convert("RGBA").resize((S, S), Image.NEAREST); sh.alpha_composite(im, ((i % 6) * G + 32, (i // 6) * G + 32))
    sh.convert("RGB").save(path)


def main(work, only):
    work = Path(work); work.mkdir(parents=True, exist_ok=True); ref = work / "style_ref.png"
    if not ref.exists(): style_ref(ref)
    sheets = [RELICS[i:i + 24] for i in range(0, len(RELICS), 24)]
    for k, part in enumerate(sheets):
        if only and k not in only: continue
        if all((PX / f"relic_{rid}_idle.png").exists() for rid, _ in part): continue
        sheet = work / f"sheet{k}.png"
        if not sheet.exists():
            cells = "; ".join(f"{i + 1}. {t}" for i, (_, t) in enumerate(part))
            prompt = ("Match exactly the chunky 24x24 pixel art style, dark outline, palette and shading of the reference icon sheet. A 6 columns x 4 rows grid sheet of separate small game relic item icons, "
                      "each centred in its own equal cell with wide empty gaps, one simple bold readable silhouette per icon, plain flat magenta background, no text, no letters, no numbers, no labels, no grid lines. "
                      f"Reading order left to right, top to bottom: {cells}" + ("" if len(part) == 24 else f"; leave cells {len(part) + 1} to 24 empty."))
            run([EXE, "gen", "--provider", "codex", "--ref", ref, "--transparent", "--chroma-key", "magenta",
                 "--aspect-ratio", "3:2", "--out", sheet, "--report", work / f"sheet{k}.json", "--prompt", prompt])
        sh = Image.open(sheet).convert("RGBA"); cw, ch = sh.width / 6, sh.height / 4
        for i, (rid, _) in enumerate(part):
            c, r = i % 6, i // 6; icon = to_px(sh.crop((round(c * cw), round(r * ch), round((c + 1) * cw), round((r + 1) * ch))))
            if icon is None: print("MISSING", rid); continue
            icon.save(PX / f"relic_{rid}_idle.png"); print("ok", rid)


if __name__ == "__main__":
    main(sys.argv[1], {int(a) for a in sys.argv[2:]})
