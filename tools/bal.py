#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Dice Knight 밸런스 표 도구. 수치는 balance/balance.json 하나에 있고, 게임은 거기서 만든 Assets/Scripts/Core/Balance.g.cs 를 컴파일한다.

  python tools/bal.py show orc                 몬스터 한 줄 (id 또는 한글 이름)
  python tools/bal.py show stage 3             3층 구성 (3-2 처럼 쓰면 3막 2층 = 14층)
  python tools/bal.py show shop                구역 전체 (curve endless combo scrap forge king player shop throw chest boss45 chars)
  python tools/bal.py set orc.hp 36            몬스터 값
  python tools/bal.py set stage.3.budget 30    층 값
  python tools/bal.py set shop.RelicPrice[1] 22
  python tools/bal.py set curve.Act3HpX[2] 1.8
  python tools/bal.py set knight.hp 32         캐릭터 값
  python tools/bal.py stage 3 add rat 2        3층 풀에 쥐떼 2장 추가 (뽑힐 확률이 오른다. 반드시 2마리가 나오는 것은 아님)
  python tools/bal.py stage 3 rm bat 1         3층 풀에서 박쥐 1장 빼기 (뒤에서부터)
  python tools/bal.py validate                 표 검사만
  python tools/bal.py gen [--check]            Balance.g.cs 다시 만들기 (--check: 최신인지 확인만)
  python tools/bal.py diff [git-ref]           git 기준(기본 HEAD)과 값 비교
  python tools/bal.py lab changes.json         밸런스 랩 "변경값 JSON 복사" 한 것을 표에 넣기 (키=게임 LiveApply 와 같음)

── 몹 배치 규칙 (balance/PLACEMENT.md 에 말 → 명령 예시) ──
  python tools/bal.py where orc                오크가 나오는 층·배치 규칙·끼워 넣기 한눈에
  python tools/bal.py place                    배치 규칙 전체 목록
  python tools/bal.py place orc colMax 1       규칙 넣기 (여러 개: place egg lane near boardMax 2)
  python tools/bal.py place orc -colMax        규칙 하나 빼기 / place orc clear 모두 빼기
  python tools/bal.py place hexer group disrupt boardMax 2   묶음: 같은 group 끼리 판 위 합계 제한
  python tools/bal.py place priest avoid hexer,thief         목록 값은 쉼표로
  python tools/bal.py pool moss 2..5 [장수]    몬스터를 여러 층 풀에 넣기 (층: 7 · 3-2 · 2..5 · 2-1..2-5 · 7,9,11)
  python tools/bal.py unpool moss 2..5 [장수|all]  여러 층 풀에서 빼기
  python tools/bal.py inject                   예산 밖 끼워 넣기 목록 (흑마법사 등)
  python tools/bal.py inject dark floors 0,0,1,1,2,0   막 안 1~6층별 마리 수
  python tools/bal.py inject dark acts 2,3     이 막에서만 (비우려면 acts -)
  python tools/bal.py inject new spiders mobs egg floors 0,0,0,1,1,0   새 끼워 넣기 / inject spiders rm 지우기

set·stage·place·pool·inject 는 저장 → 검사 → gen 까지 한 번에 한다. Balance.g.cs 는 직접 고치지 않는다.
migrate 는 한 번만 쓰는 이전 도구 (Rules.cs/Shop.cs 에서 수치를 뽑아 표로 옮기고 코드에서 지운다).
"""
import sys, os, re, json, hashlib, subprocess

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
JSON_PATH = os.path.join(ROOT, 'balance', 'balance.json')
GEN_PATH = os.path.join(ROOT, 'Assets', 'Scripts', 'Core', 'Balance.g.cs')
RULES = os.path.join(ROOT, 'Assets', 'Scripts', 'Core', 'Rules.cs')
SHOP = os.path.join(ROOT, 'Assets', 'Scripts', 'Core', 'Shop.cs')

# ── 표에 있는 상수: (구역, 이름, C# 선언 종류). 종류는 원래 코드와 같게 둔다 (const 는 const, 테스트가 바꾸는 값은 static) ──
CONSTS = [
    ('curve', 'Act1HpF', 'static double'), ('curve', 'ActHeal', 'static double'), ('curve', 'ActHealEmber', 'static double'), ('curve', 'Act3Hp', 'static double'), ('curve', 'Act3Atk', 'static double'),
    ('curve', 'Act3AtkF', 'static double'), ('curve', 'BossHp23', 'static double'),
    ('curve', 'Act3HpX', 'static readonly double[]'), ('curve', 'Act3AtkX', 'static readonly double[]'), ('curve', 'ActAtkX', 'static readonly double[]'),
    ('curve', 'AtkFixAdd', 'static readonly int[]'), ('curve', 'Act2Shift', 'static double'), ('curve', 'Act2Slope', 'static double'), ('curve', 'ActArmor', 'static readonly int[]'),
    ('curve', 'Act1AtkF', 'static double'), ('curve', 'HpBase', 'static double'), ('curve', 'HpPerAct', 'static double'), ('curve', 'HpPerFloor', 'static double'),
    ('curve', 'AtkBase', 'static double'), ('curve', 'AtkPerAct', 'static double'), ('curve', 'AtkPerFloor', 'static double'),
    ('curve', 'ActHpX', 'static readonly double[]'), ('curve', 'BossHpX', 'static readonly double[]'), ('curve', 'MinDmgFrac', 'static readonly double[]'), ('curve', 'QueueTick', 'static readonly int[]'), ('curve', 'AtkFixMul', 'static readonly double[]'), ('curve', 'CapDefX', 'static readonly double[]'), ('curve', 'EveryCut', 'static readonly int[]'), ('curve', 'ActFlat', 'static readonly int[]'), ('curve', 'NormHpX', 'static readonly double[]'), ('curve', 'NormAtkX', 'static readonly double[]'), ('curve', 'EliteHp', 'static readonly double[]'), ('curve', 'EliteAtk', 'static readonly double[]'), ('curve', 'BossHp', 'static readonly double[]'), ('curve', 'BossAtk', 'static readonly double[]'),
    ('endless', 'EndlessBudget', 'const int'), ('endless', 'EndlessHpX', 'const double'), ('endless', 'EndlessBoss', 'static readonly string[]'),
    ('combo', 'StraightMult', 'static double'), ('combo', 'TwoPairMult', 'const double'), ('combo', 'LongMult', 'const double'),
    ('combo', 'FullMult', 'const double'), ('combo', 'FourMult', 'const double'), ('combo', 'FiveMult', 'const double'),
    ('scrap', 'ScrapKill', 'const int'), ('scrap', 'ScrapBoss', 'const int'), ('scrap', 'ScrapMin', 'const int'), ('scrap', 'PerfectCap', 'const int'),
    ('scrap', 'SettleRate', 'const double'), ('scrap', 'GoldChance', 'const double'), ('scrap', 'GoldHit', 'const int'), ('scrap', 'FloorScrap', 'static double'), ('scrap', 'GoldBase', 'static int'), ('scrap', 'GoldPerAct', 'static int'),
    ('forge', 'FaceCost', 'static readonly int[]'), ('forge', 'MarkCost', 'const int'), ('forge', 'MarkUpCost', 'const int'), ('forge', 'BlueprintCost', 'const int'),
    ('king', 'KingGuardAtk', 'const int'), ('king', 'KingGroggy', 'const int'), ('king', 'KingCallEvery', 'const int'), ('king', 'KingCallMax', 'const int'),
    ('king', 'KingBombEvery', 'const int'), ('king', 'KingBombs', 'const int'), ('king', 'KingBombMax', 'const int'), ('king', 'KingRuneEvery', 'const int'),
    ('player', 'KillsPerCharge', 'const int'), ('player', 'MaxCharge', 'const int'), ('player', 'HealPct', 'static double'), ('player', 'MonkHeal', 'static int'),
    ('shop', 'ShopReroll', 'const int'), ('shop', 'PotionPrice', 'const int'), ('shop', 'RelicPrice', 'static readonly int[]'),
    ('shop', 'DiePrice', 'const int'), ('shop', 'ActMarkup', 'static readonly int[]'), ('shop', 'RelicSurcharge', 'const int'), ('shop', 'SurchargeFrom', 'const int'), ('shop', 'CloverPrice', 'const int'), ('shop', 'PotionPct', 'static double'), ('shop', 'PotionPerAct', 'static int'),
    ('shop', 'RunFaces', 'static readonly int[]'), ('shop', 'RunFaceCost', 'static readonly int[]'),
    ('throw', 'TiltAmp', 'const double'), ('throw', 'LuckAmp', 'const double'), ('throw', 'LuckMax', 'const int'), ('throw', 'GaugeSec', 'const double'), ('throw', 'HitZone', 'const double'),
    ('chest', 'MimicPct', 'const double'), ('chest', 'BigPct', 'const double'), ('chest', 'MimicDmg', 'const int'), ('chest', 'MimicScrap', 'const int'),
    # 4·5막 엘리트·보스 패턴 (Core/Acts45.cs, 2026-12-26 패턴 재설계)
    ('boss45', 'KegBlast', 'static int'), ('boss45', 'KegBlastLate', 'static int'), 
    
    
    
]
KIND = {n: k for _, n, k in CONSTS}
SECTIONS = []
for s, _, _ in CONSTS:
    if s not in SECTIONS: SECTIONS.append(s)
ARRLEN = {'Act3HpX': 6, 'Act3AtkX': 6, 'ActAtkX': 3, 'EndlessBoss': 3, 'FaceCost': 7, 'RelicPrice': 3, 'RunFaces': 3, 'RunFaceCost': 7, 'ActHpX': 3, 'BossHpX': 3, 'MinDmgFrac': 3, 'QueueTick': 3, 'AtkFixMul': 3, 'ActMarkup': 3, 'CapDefX': 3, 'EveryCut': 3, 'ActFlat': 3, 'NormHpX': 3, 'NormAtkX': 3, 'EliteHp': 3, 'EliteAtk': 3, 'BossHp': 3, 'BossAtk': 3}

# 필드 목록 (Rules.cs 클래스 정의와 같아야 한다. 새 필드를 코드에 넣으면 여기에도)
MON_FIELDS = {'id': str, 'name': str, 'desc': str, 'hp': int, 'hp1': int, 'atkL': int, 'hp2': int, 'atk': int, 'atk2': int, 'every': int, 'cost': int, 'armor': int, 'heal': int,
              'rune': bool, 'back': bool, 'reinfOnly': bool, 'hex': bool, 'boom': bool, 'boss': bool, 'split': str, 'summon': str, 'jinx': str,
              'ranged': bool, 'lockDef': bool, 'tome': bool, 'ban': bool, 'alt': bool, 'dodge': int, 'guard': int, 'grow': int, 'maxFace': int,
              'summonMax': int, 'summonLag': int, 'taunt': bool, 'divine': bool, 'brittle': bool, 'bind': bool, 'royal': bool, 'kguard': bool, 'gold': bool, 'barb': int, 'elite': bool,
              # 기믹 라이브러리 (Core/Gimmicks.cs, 2026-12-22)
              'regen': int, 'tough': int, 'leech': bool, 'drum': int, 'enrage': bool, 'undying': bool, 'phase': bool, 'hatch': str, 'portal': bool, 'twin': bool,
              # 3막 이후 재밸런스 (Core/Late.cs, 2026-12-22)
              'plates': int, 'sunder': bool, 'banner': bool, 'silence': bool,
              # 엘리트·보스 바리에이션 (Core/Acts45.cs Kin, 2026-12-26): 이 몹의 4·5막 기믹을 그대로 쓴다
              'kin': str,
              # 흑마법 주문서 (Core/DarkBoss.cs, 2026-12-26): spells "|" 페이즈 "," 차례 "+" 동시 "X>" 들어갈 때
              'spells': str, 'focus': int, 'soul': bool, 'atkP2': int, 'atkP3': int, 'everyP2': int, 'everyP3': int}
# 배치 규칙 (Core/Placement.cs PlaceDef). 이름: (타입, 설명)
PLACE_FIELDS = {'alone': (bool, '빈 열에만 선다'), 'noStack': (bool, '같은 종류 바로 뒤에 서지 않는다'), 'colMax': (int, '한 열에 이 종류 최대 수'),
                'boardMax': (int, '판 위 동시 최대 수 (group 이 있으면 그룹 합계)'), 'lateMax': (int, '3막부터 boardMax 대신 쓰는 판 위 최대 수'), 'lateGroup': (str, 'lateMax 를 함께 세는 묶음 (3막부터)'), 'group': (str, 'boardMax 를 함께 세는 묶음 이름'),
                'lane': (str, '선호 열: any / edge 가장자리 / center 가운데 / near 같은 종류 옆 / far 같은 종류와 떨어져 / boss 보스 옆 열 (보스가 없으면 far)'),
                'avoid': (list, '이 몹들이 있는 열에는 서지 않는다'), 'maxRow': (int, '이 줄(1=맨 앞)보다 뒤에는 서지 않는다'),
                'pair': (bool, '둘이 한 쌍으로 선다 (짝은 예산 밖)')}
LANES = ('any', 'edge', 'center', 'near', 'far', 'boss')
INJECT_FIELDS = {'id': str, 'mobs': list, 'acts': list, 'floors': list, 'first': int, 'spacing': int}
STAGE_FIELDS = {'cols': int, 'rows': int, 'budget': int, 'start': int, 'every': int, 'wide': int, 'pool': list, 'boss': str, 'once': list, 'bosses': list, 'forms': list}   # bosses: 런마다 하나 고르는 보스·엘리트 후보 (Core/Variants.cs), boss = 기본(첫 후보)
CHAR_FIELDS = {'id': str, 'name': str, 'line': str, 'desc': str, 'relic': str, 'hp': int, 'dice': int, 'rerolls': int, 'cost': int,
               'pair': float, 'triple': float, 'pierce': bool, 'storm': bool, 'color': 'hex', 'skill': str,
               'charges': int, 'chargeBy': str, 'recoil': bool, 'apen': int, 'rpen': int}
NSTAGES = 18   # Act = s/6: 3막 = 12..17 (4·5막은 2026-12-26 폐지, 사용자 "4막 5막은 완전히 폐지")

# ───────────────────────── 읽기·쓰기 ─────────────────────────
def load(path=JSON_PATH):
    return json.load(open(path, encoding='utf-8'))

def jv(v): return json.dumps(v, ensure_ascii=False)
def row(d): return '{' + ', '.join('%s: %s' % (jv(k), jv(v)) for k, v in d.items()) + '}'

def dumps(B):
    """사람이 읽기 좋은 고정 꼴: 몬스터·층·캐릭터는 한 줄에 하나"""
    out = ['{', '  "version": %d,' % B.get('version', 1)]
    if B.get('readme'): out.append('  "readme": %s,' % jv(B['readme']))
    for key in ('mon', 'stages', 'chars'):
        out.append('  "%s": [' % key)
        out.append(',\n'.join('    ' + row(r) for r in B[key]))
        out.append('  ],')
    for s in SECTIONS:
        out.append('  "%s": {' % s)
        out.append(',\n'.join('    %s: %s' % (jv(k), jv(v)) for k, v in B[s].items()))
        out.append('  },')
    P = B.get('place', {'rules': {}, 'inject': []})
    out.append('  "place": {')
    out.append('    "rules": {')
    out.append(',\n'.join('      %s: %s' % (jv(k), row(v)) for k, v in P.get('rules', {}).items()))
    out.append('    },')
    out.append('    "inject": [')
    out.append(',\n'.join('      ' + row(r) for r in P.get('inject', [])))
    out.append('    ]')
    out.append('  },')
    out.append('  "notes": {')
    out.append(',\n'.join('    %s: %s' % (jv(k), jv(v)) for k, v in B.get('notes', {}).items()))
    out.append('  }')
    out.append('}')
    return '\n'.join(out) + '\n'

def save(B):
    os.makedirs(os.path.dirname(JSON_PATH), exist_ok=True)
    with open(JSON_PATH, 'w', encoding='utf-8', newline='\n') as f: f.write(dumps(B))

def text_hash(path=JSON_PATH):
    t = open(path, 'rb').read().replace(b'\r', b'')
    return hashlib.sha256(t).hexdigest()

# ───────────────────────── 검사 ─────────────────────────
def validate(B):
    E, W = [], []
    ids = [m.get('id') for m in B['mon']]
    for i in ids:
        if ids.count(i) > 1 and i not in [e.split()[0] for e in E]: E.append('%s 몬스터 id 중복' % i)
    M = {m['id']: m for m in B['mon']}
    for m in B['mon']:
        for k, v in m.items():
            if k == 'note': continue
            if k not in MON_FIELDS: E.append('몬스터 %s: 모르는 필드 %s' % (m['id'], k)); continue
            t = MON_FIELDS[k]
            if t is int and not (isinstance(v, int) and not isinstance(v, bool)): E.append('몬스터 %s.%s 는 정수여야 함 (%r)' % (m['id'], k, v))
            if t is bool and not isinstance(v, bool): E.append('몬스터 %s.%s 는 true/false (%r)' % (m['id'], k, v))
            if t is str and not isinstance(v, str): E.append('몬스터 %s.%s 는 글자 (%r)' % (m['id'], k, v))
        for k in ('split', 'summon', 'kin'):
            if m.get(k) and m[k] not in M: E.append('몬스터 %s.%s → 없는 몬스터 %s' % (m['id'], k, m[k]))
        if m.get('every', 0) < 1: E.append('몬스터 %s.every 는 1 이상' % m['id'])
        if m.get('hp', 0) < 1: E.append('몬스터 %s.hp 는 1 이상' % m['id'])
    if len(B['stages']) != NSTAGES: E.append('층은 %d개여야 함 (지금 %d)' % (NSTAGES, len(B['stages'])))
    for i, s in enumerate(B['stages']):
        f = i + 1
        for k, v in s.items():
            if k in ('floor', 'note'): continue
            if k not in STAGE_FIELDS: E.append('%d층: 모르는 필드 %s' % (f, k))
        if s.get('floor', f) != f: E.append('%d층: floor 값이 %s' % (f, s.get('floor')))
        for p in s.get('pool', []):
            if p not in M: E.append('%d층 풀: 없는 몬스터 %s' % (f, p))
            elif M[p].get('boss'): E.append('%d층 풀: 보스 %s 는 풀에 못 넣음' % (f, p))
            elif M[p].get('cost', 0) <= 0: E.append('%d층 풀: %s 는 cost 0 (예산으로 못 뽑음)' % (f, p))
        if s.get('boss') and (s['boss'] not in M or not (M[s['boss']].get('boss') or M[s['boss']].get('elite'))): E.append('%d층 boss: %s 는 보스·엘리트가 아님' % (f, s['boss']))
        if s.get('boss') and s['boss'] in M and M[s['boss']].get('elite') and f % 6 == 0: E.append('%d층: 막 마지막 층에 엘리트' % f)
        if s.get('bosses'):
            bl = s['bosses']
            if not s.get('boss') or bl[0] != s['boss']: E.append('%d층 bosses: 첫 후보가 boss(%s)와 같아야 함' % (f, s.get('boss')))
            for x in bl:
                if x not in M: E.append('%d층 bosses: 없는 몬스터 %s' % (f, x)); continue
                if s.get('boss') in M and bool(M[x].get('elite')) != bool(M[s['boss']].get('elite')): E.append('%d층 bosses: %s 는 %s 와 종류(엘리트/보스)가 다름' % (f, x, s['boss']))
                if not (M[x].get('boss') or M[x].get('elite')): E.append('%d층 bosses: %s 는 보스·엘리트가 아님' % (f, x))
            if len(set(bl)) != len(bl): E.append('%d층 bosses: 겹치는 후보' % f)
        if s.get('wide', 0) > s.get('cols', 0): E.append('%d층: wide > cols' % f)
        if s.get('every', 0) < 1: E.append('%d층: every 는 1 이상' % f)
        if not s.get('pool'): E.append('%d층: 풀이 비었음' % f)
        for fm in s.get('forms') or []:   # 기믹 배치 "이름:열|열" (Core/Placement.cs)
            if ':' not in fm or ',' in fm or ';' in fm or '=' in fm: E.append('%d층 forms: 형식은 "이름:앞>뒤|앞|-" (쉼표·;·= 금지): %s' % (f, fm)); continue
            lanes = fm.split(':', 1)[1].split('|')
            if len(lanes) > s.get('cols', 0): E.append('%d층 forms: 열이 %d개 (층은 %d열): %s' % (f, len(lanes), s.get('cols', 0), fm))
            for ln in lanes:
                if ln == '-': continue
                ids = ln.split('>')
                if len(ids) > s.get('rows', 0): E.append('%d층 forms: 한 열에 %d마리 (층은 %d줄): %s' % (f, len(ids), s.get('rows', 0), fm))
                for x in ids:
                    x = x.split('*')[0]
                    if x not in M: E.append('%d층 forms: 없는 몬스터 %s' % (f, x))
                    elif M[x].get('boss') or M[x].get('elite'): E.append('%d층 forms: 보스·엘리트 %s 는 못 넣음' % (f, x))
        for p in s.get('once') or []:
            if p not in s.get('pool', []): E.append('%d층 once: %s 는 그 층 풀에 없음' % (f, p))
    for c in B['chars']:
        for k in c:
            if k not in CHAR_FIELDS and k != 'note': E.append('캐릭터 %s: 모르는 필드 %s' % (c.get('id'), k))
    for s, n, k in CONSTS:
        if n not in B.get(s, {}): E.append('%s.%s 가 없음' % (s, n)); continue
        v = B[s][n]
        if k.endswith('[]'):
            if not isinstance(v, list): E.append('%s.%s 는 목록' % (s, n))
            elif n in ARRLEN and len(v) != ARRLEN[n]: E.append('%s.%s 는 %d칸이어야 함 (지금 %d)' % (s, n, ARRLEN[n], len(v)))
        elif k.endswith('int') and not (isinstance(v, int) and not isinstance(v, bool)): E.append('%s.%s 는 정수 (%r)' % (s, n, v))
        elif not isinstance(v, (int, float)) or isinstance(v, bool): E.append('%s.%s 는 숫자 (%r)' % (s, n, v))
    for b in B.get('endless', {}).get('EndlessBoss', []):
        if b not in M or not M[b].get('boss'): E.append('endless.EndlessBoss: %s 는 보스가 아님' % b)
    for m in B['mon']:
        if m.get('hatch') and m['hatch'] not in M: E.append('몬스터 %s.hatch → 없는 몬스터 %s' % (m['id'], m['hatch']))
    P = B.get('place', {})
    for mid, r in P.get('rules', {}).items():
        if mid not in M: E.append('배치 규칙: 없는 몬스터 %s' % mid); continue
        for k, v in r.items():
            if k not in PLACE_FIELDS: E.append('배치 %s: 모르는 규칙 %s (쓸 수 있는 것: %s)' % (mid, k, ', '.join(PLACE_FIELDS))); continue
            t = PLACE_FIELDS[k][0]
            if t is int and not (isinstance(v, int) and not isinstance(v, bool) and v >= 0): E.append('배치 %s.%s 는 0 이상 정수 (%r)' % (mid, k, v))
            if t is bool and not isinstance(v, bool): E.append('배치 %s.%s 는 true/false' % (mid, k))
            if t is str and not isinstance(v, str): E.append('배치 %s.%s 는 글자' % (mid, k))
            if k == 'lane' and v not in LANES: E.append('배치 %s.lane 은 %s 중 하나 (%r)' % (mid, '/'.join(LANES), v))
            if k == 'avoid':
                for a in v:
                    if a not in M: E.append('배치 %s.avoid: 없는 몬스터 %s' % (mid, a))
        if r.get('pair') and r.get('boardMax', 0) == 1: E.append('배치 %s: pair 인데 boardMax 1 (짝이 못 선다, 2 이상)' % mid)
        if r.get('alone') and r.get('colMax', 0) > 1: W.append('배치 %s: alone 이면 colMax 는 의미 없음' % mid)
    ids_inj = []
    for d in P.get('inject', []):
        for k in d:
            if k not in INJECT_FIELDS: E.append('끼워 넣기 %s: 모르는 필드 %s' % (d.get('id'), k))
        if d.get('id') in ids_inj: E.append('끼워 넣기 id 중복 %s' % d.get('id'))
        ids_inj.append(d.get('id'))
        if len(d.get('floors', [])) != 6: E.append('끼워 넣기 %s.floors 는 막 안 1~6층 6칸' % d.get('id'))
        for x in d.get('mobs', []):
            if x not in M: E.append('끼워 넣기 %s: 없는 몬스터 %s' % (d.get('id'), x))
        for a in d.get('acts', []):
            if not (isinstance(a, int) and 1 <= a <= NSTAGES // 6): E.append('끼워 넣기 %s.acts: 막 번호 1~%d (%r)' % (d.get('id'), NSTAGES // 6, a))
        if d.get('spacing', 3) < 0 or d.get('first', 1) < 0: E.append('끼워 넣기 %s: first/spacing 은 0 이상' % d.get('id'))
    return E, W

# ───────────────────────── C# 만들기 ─────────────────────────
def cs_str(s): return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'
def cs_num(v, dbl=False):
    if isinstance(v, bool): return 'true' if v else 'false'
    if isinstance(v, int): return str(v)
    r = repr(float(v))
    if r.endswith('.0'): r = r[:-2]
    return r
def cs_val(k, v, fields):
    t = fields.get(k)
    if t == 'hex': return v
    if isinstance(v, bool): return 'true' if v else 'false'
    if isinstance(v, str): return cs_str(v)
    if isinstance(v, list): return 'new[] { ' + ', '.join(cs_str(x) for x in v) + ' }'
    if v is None: return 'null'
    return cs_num(v)
def cs_init(d, fields, skip=('note', 'floor')):
    return ', '.join('%s = %s' % (k, cs_val(k, v, fields)) for k, v in d.items() if k not in skip and not (k == 'boss' and v is None and fields is STAGE_FIELDS))
def cs_const(name, v):
    k = KIND[name]
    if k.endswith('[]'):
        el = k.split()[-1][:-2]
        vals = ', '.join(cs_str(x) if el == 'string' else cs_num(x) for x in v)
        return 'public %s %s = { %s };' % (k, name, vals)
    # const 는 실시간 밸런스가 바꿀 수 있게 static 으로 낸다 (표의 KIND 는 원래 종류 기록으로 둔다)
    return 'public %s %s = %s;' % (k.replace('const ', 'static '), name, cs_num(v))
def note_lines(n, ind):
    if not n: return []
    return [ind + '// ' + l for l in (n if isinstance(n, list) else [n])]

def gen_text(B, h):
    I2, I3 = ' ' * 8, ' ' * 12
    L = ['// <auto-generated> balance/balance.json 에서 tools/bal.py gen 이 만든 파일. 직접 고치지 말고 표를 고친 뒤 gen 을 돌린다.',
         '// 표 해시 (RulesTest 가 표 파일과 맞는지 본다): ' + h,
         'using System;', 'using System.Collections.Generic;', '', 'namespace DiceKnight', '{', '    public static partial class Rules', '    {',
         I2 + 'public const string BalanceHash = "%s";' % h, '']
    L.append(I2 + '// 몬스터 (balance.json "mon", 순서 유지: 무한 탑 풀이 이 순서를 쓴다)')
    L.append(I2 + 'static void BalMon()'); L.append(I2 + '{')
    for m in B['mon']:
        L += note_lines(m.get('note'), I3)
        L.append(I3 + 'M(new MonDef { %s });' % cs_init(m, MON_FIELDS))
    L.append(I2 + '}'); L.append('')
    P = B.get('place', {})
    L.append(I2 + '// 배치 규칙 (balance.json "place", Core/Placement.cs)')
    L.append(I2 + 'static void BalPlace()'); L.append(I2 + '{')
    for mid, r in P.get('rules', {}).items():
        parts = []
        for k, v in r.items():
            if isinstance(v, list): parts.append('%s = new[] { %s }' % (k, ', '.join(cs_str(x) for x in v)))
            else: parts.append('%s = %s' % (k, cs_val(k, v, {})))
        L.append(I3 + 'P(%s, new PlaceDef { %s });' % (cs_str(mid), ', '.join(parts)))
    L.append(I2 + '}')
    L.append(I2 + 'public static readonly InjectDef[] INJECT =')
    L.append(I2 + '{')
    for d in P.get('inject', []):
        L.append(I3 + 'new InjectDef { id = %s, mobs = new string[] { %s }, acts = new int[] { %s }, floors = new int[] { %s }, first = %d, spacing = %d },' % (
            cs_str(d['id']), ', '.join(cs_str(x) for x in d.get('mobs', [])), ', '.join(str(x) for x in d.get('acts', [])),
            ', '.join(str(x) for x in d.get('floors', [0] * 6)), d.get('first', 1), d.get('spacing', 3)))
    L.append(I2 + '};'); L.append('')
    L += note_lines(B.get('notes', {}).get('STAGES'), I2)
    L.append(I2 + 'public static readonly StageDef[] STAGES ='); L.append(I2 + '{')
    for i, s in enumerate(B['stages']):
        L += note_lines(s.get('note'), I3)
        L.append(I3 + 'new StageDef { %s },   // %d층' % (cs_init(s, STAGE_FIELDS), i + 1))
    L.append(I2 + '};'); L.append('')
    L += note_lines(B.get('notes', {}).get('CHARS'), I2)
    L.append(I2 + 'public static readonly Dictionary<string, CharDef> CHARS = new Dictionary<string, CharDef>'); L.append(I2 + '{')
    for c in B['chars']:
        L += note_lines(c.get('note'), I3)
        L.append(I3 + '[%s] = new CharDef { %s },' % (cs_str(c['id']), cs_init(c, CHAR_FIELDS)))
    L.append(I2 + '};')
    notes = B.get('notes', {})
    for s in SECTIONS:
        L.append(''); L.append(I2 + '// ' + s)
        for n, v in B[s].items():
            L += note_lines(notes.get(n), I2)
            L.append(I2 + cs_const(n, v))
    L += live_lines(B, I2, I3)
    L += ['    }', '}', '']
    return '\n'.join(L)

# ── 실시간 밸런스 (밸런스 랩, 웹판에서 팀이 같이 고친다): 키 → 필드 대입. 값 해석은 Core/Live.cs ──
#   구역.이름 = 값 · 구역.이름 = a,b,c (배열 전체) · 구역.이름[i] = 값 · mon.<id>.<필드> · stage.<1~30>.<필드> · char.<id>.<필드>
def live_lines(B, I2, I3):
    I4, I5 = I3 + '    ', I3 + '        '
    def conv(t):   # 타입 → (Live.cs 해석 함수)
        return {int: 'LI(v)', float: 'LD(v)', bool: 'LB(v)', str: 'LStr(v)', list: 'LSA(v)', 'hex': 'LHex(v)'}[t]
    L = ['', I2 + '// 실시간 밸런스 (Core/Live.cs, 밸런스 랩): 키 하나를 바꾼다. 모르는 키면 false',
         I2 + 'static bool LiveSetGen(string key, string v)', I2 + '{', I3 + 'switch (key)', I3 + '{']
    arrs = []
    for s in SECTIONS:
        for n in B[s]:
            k = KIND[n]
            if k.endswith('[]'):
                el = k.split()[-1][:-2]
                fn = {'int': 'LI', 'double': 'LD', 'string': 'LStr'}[el]
                L.append(I4 + 'case "%s.%s": LArr(%s, v, %s); return true;' % (s, n, n, fn))
                arrs.append((s, n, fn))
            else:
                fn = 'LI(v)' if k.split()[-1] == 'int' else 'LD(v)'
                L.append(I4 + 'case "%s.%s": %s = %s; return true;' % (s, n, n, fn))
    L.append(I3 + '}')
    L.append(I3 + 'int b = key.IndexOf(\'[\');')
    L.append(I3 + 'if (b > 0 && key.EndsWith("]"))'); L.append(I3 + '{')
    L.append(I4 + 'int i = LI(key.Substring(b + 1, key.Length - b - 2));')
    L.append(I4 + 'switch (key.Substring(0, b))'); L.append(I4 + '{')
    for s, n, fn in arrs:
        L.append(I5 + 'case "%s.%s": if (i < 0 || i >= %s.Length) return false; %s[i] = %s(v); return true;' % (s, n, n, n, fn))
    L.append(I4 + '}'); L.append(I4 + 'return false;'); L.append(I3 + '}')
    L.append(I3 + 'var p = key.Split(\'.\');')
    L.append(I3 + 'if (p.Length != 3) return false;')
    L.append(I3 + 'if (p[0] == "mon" && MON.TryGetValue(p[1], out var m))'); L.append(I3 + '{')
    L.append(I4 + 'switch (p[2])'); L.append(I4 + '{')
    for f, t in MON_FIELDS.items():
        if f == 'id': continue
        L.append(I5 + 'case "%s": m.%s = %s; return true;' % (f, f, conv(t)))
    L.append(I4 + '}'); L.append(I4 + 'return false;'); L.append(I3 + '}')
    L.append(I3 + 'if (p[0] == "stage" && int.TryParse(p[1], out int si) && si >= 1 && si <= STAGES.Length)'); L.append(I3 + '{')
    L.append(I4 + 'var st = STAGES[si - 1];')
    L.append(I4 + 'switch (p[2])'); L.append(I4 + '{')
    for f, t in STAGE_FIELDS.items():
        L.append(I5 + 'case "%s": st.%s = %s; return true;' % (f, f, conv(t)))
    L.append(I4 + '}'); L.append(I4 + 'return false;'); L.append(I3 + '}')
    L.append(I3 + 'if (p[0] == "char" && CHARS.TryGetValue(p[1], out var c))'); L.append(I3 + '{')
    L.append(I4 + 'switch (p[2])'); L.append(I4 + '{')
    for f, t in CHAR_FIELDS.items():
        if f == 'id': continue
        L.append(I5 + 'case "%s": c.%s = %s; return true;' % (f, f, conv(t)))
    L.append(I4 + '}'); L.append(I4 + 'return false;'); L.append(I3 + '}')
    # 배치 규칙: place.<몹>.<규칙> (규칙이 없던 몹이면 새로 만든다, 빈 값 = 규칙 빼기) · place.<몹>.clear=1
    L.append(I3 + 'if (p[0] == "place")'); L.append(I3 + '{')
    L.append(I4 + 'if (!MON.ContainsKey(p[1])) return false;')
    L.append(I4 + 'if (!PLACE.TryGetValue(p[1], out var q)) PLACE[p[1]] = q = new PlaceDef();')
    L.append(I4 + 'switch (p[2])'); L.append(I4 + '{')
    L.append(I5 + 'case "clear": PLACE.Remove(p[1]); return true;')
    pconv = {bool: 'LB(v)', int: 'LI0(v)', str: 'LStr(v)', list: 'LSA0(v)'}
    for f, (t, _) in PLACE_FIELDS.items():
        L.append(I5 + 'case "%s": q.%s = %s; return true;' % (f, f, pconv[t]))
    L.append(I4 + '}'); L.append(I4 + 'return false;'); L.append(I3 + '}')
    # 끼워 넣기: inject.<id>.<필드>
    L.append(I3 + 'if (p[0] == "inject")'); L.append(I3 + '{')
    L.append(I4 + 'var d = Array.Find(INJECT, x => x.id == p[1]); if (d == null) return false;')
    L.append(I4 + 'switch (p[2])'); L.append(I4 + '{')
    L.append(I5 + 'case "mobs": d.mobs = LSA0(v); return true;')
    L.append(I5 + 'case "acts": d.acts = LIA(v); return true;')
    L.append(I5 + 'case "floors": d.floors = LIA(v); if (d.floors.Length != 6) throw new FormatException("6칸"); return true;')
    L.append(I5 + 'case "first": d.first = LI(v); return true;')
    L.append(I5 + 'case "spacing": d.spacing = LI(v); return true;')
    L.append(I4 + '}'); L.append(I4 + 'return false;'); L.append(I3 + '}')
    L.append(I3 + 'return false;'); L.append(I2 + '}')
    return L

def gen(check=False):
    B = load(); E, W = validate(B)
    if E: die('표 오류:\n  ' + '\n  '.join(E))
    t = gen_text(B, text_hash())
    old = open(GEN_PATH, encoding='utf-8').read() if os.path.exists(GEN_PATH) else None
    if check:
        if old != t: die('Balance.g.cs 가 표와 다르다. python tools/bal.py gen 을 돌릴 것')
        print('Balance.g.cs 최신'); return
    if old != t:
        with open(GEN_PATH, 'w', encoding='utf-8', newline='\n') as f: f.write(t)
        print('Balance.g.cs 다시 만듦 (해시 %s)' % text_hash()[:12])
    else: print('Balance.g.cs 그대로')

def die(msg): print(msg); sys.exit(1)

# ───────────────────────── 찾기·고치기 ─────────────────────────
def fl(x):
    """층 번호: 13 또는 막-층 3-1 (= 13층)"""
    if '-' in str(x): a, b = str(x).split('-'); return (int(a) - 1) * 6 + int(b)
    return int(x)

def find_mon(B, key):
    for m in B['mon']:
        if m['id'] == key or m.get('name') == key: return m
    die('몬스터 없음: %s' % key)
def find_char(B, key):
    for c in B['chars']:
        if c['id'] == key or c.get('name') == key: return c
    return None
def parse_value(s, old):
    if s in ('true', 'false'): return s == 'true'
    if s in ('null', 'none'): return None
    try:
        if re.fullmatch(r'-?\d+', s) and not isinstance(old, float): return int(s)
        return float(s)
    except ValueError: return s

def cmd_show(B, a):
    if not a: die(__doc__)
    if a[0] == 'stage':
        f = fl(a[1]); s = B['stages'][f - 1]; M = {m['id']: m for m in B['mon']}
        print('%d층: %s' % (f, row({k: v for k, v in s.items() if k != 'pool'})))
        cnt = {}
        for p in s['pool']: cnt[p] = cnt.get(p, 0) + 1
        print('  풀 %d장: ' % len(s['pool']) + ', '.join('%s(%s)×%d' % (M[p]['name'], p, n) for p, n in cnt.items()))
        return
    if a[0] in SECTIONS:
        for k, v in B[a[0]].items(): print('%s.%s = %s' % (a[0], k, jv(v)))
        return
    if a[0] == 'chars':
        for c in B['chars']: print(row(c))
        return
    c = find_char(B, a[0])
    if c: print(row(c)); return
    m = find_mon(B, a[0]); print(row(m))
    used = [str(i + 1) for i, s in enumerate(B['stages']) if m['id'] in s['pool']]
    print('  나오는 층: ' + (', '.join(used) if used else '없음'))

def set_path(B, path, val):
    m = re.fullmatch(r'(.+?)(?:\[(\d+)\])?', path); path, idx = m.group(1), m.group(2)
    parts = path.split('.')
    if parts[0] == 'stage':
        tgt, key = B['stages'][fl(parts[1]) - 1], parts[2]; label = '%d층' % fl(parts[1])
    elif parts[0] in SECTIONS:
        tgt, key = B[parts[0]], parts[1]; label = parts[0]
        if key not in tgt: die('%s 에 %s 가 없음' % (parts[0], key))
    else:
        tgt = find_char(B, parts[0]) or find_mon(B, parts[0]); key = parts[1]; label = tgt['id']
    old = tgt.get(key)
    if idx is not None:
        old_el = old[int(idx)]; new = list(old); new[int(idx)] = parse_value(val, old_el); tgt[key] = new
    else:
        tgt[key] = parse_value(val, old)
    print('%s.%s: %s → %s' % (label, key + ('[%s]' % idx if idx else ''), jv(old), jv(tgt[key])))
    # 설명에 옛 숫자가 남아 있으면 알려 준다
    if isinstance(old, int) and 'desc' in tgt and re.search(r'(?<!\d)%d(?!\d)' % old, tgt['desc']):
        print('  주의: 설명에 옛 숫자 %d 가 있다 → "%s"' % (old, tgt['desc']))

def commit_edit(B):
    E, W = validate(B)
    if E: die('저장 안 함. 표 오류:\n  ' + '\n  '.join(E))
    save(B); gen()

def cmd_stage(B, a):
    f, op, mid = fl(a[0]), a[1], a[2]; n = int(a[3]) if len(a) > 3 else 1
    s = B['stages'][f - 1]; mid = find_mon(B, mid)['id']; before = len(s['pool'])
    if op == 'add': s['pool'] += [mid] * n
    elif op in ('rm', 'remove'):
        for _ in range(n):
            if mid not in s['pool']: die('%d층 풀에 %s 가 더 없음' % (f, mid))
            j = len(s['pool']) - 1 - s['pool'][::-1].index(mid); del s['pool'][j]
    else: die('stage <층> add|rm <몬스터> [장수]')
    print('%d층 풀 %d장 → %d장: %s' % (f, before, len(s['pool']), ', '.join(s['pool'])))

# ───────────────────────── 배치 규칙 ─────────────────────────
def place_val(k, v):
    t = PLACE_FIELDS[k][0]
    if t is bool: return v.lower() not in ('false', 'off', '0', 'no', '끔')
    if t is int: return int(v)
    if t is list: return [x for x in v.split(',') if x]
    return v

def place_str(r): return ', '.join('%s=%s' % (k, ','.join(v) if isinstance(v, list) else jv(v)) for k, v in r.items()) or '(규칙 없음)'

def floors_of(B, mid): return [i + 1 for i, s in enumerate(B['stages']) if mid in s['pool']]

def cmd_place(B, a):
    P = B.setdefault('place', {'rules': {}, 'inject': []}); R = P.setdefault('rules', {}); M = {m['id']: m for m in B['mon']}
    if not a:
        for mid, r in R.items(): print('%-12s %-10s %s' % (mid, M.get(mid, {}).get('name', '?'), place_str(r)))
        print('\n규칙 이름: ' + '; '.join('%s (%s)' % (k, v[1]) for k, v in PLACE_FIELDS.items())); return False
    mid = find_mon(B, a[0])['id']; rest = a[1:]; r = R.get(mid, {})
    if not rest: print('%s: %s' % (mid, place_str(r))); return False
    if rest[0] == 'clear': R.pop(mid, None); print('%s: 규칙 모두 뺌' % mid); return True
    i = 0
    while i < len(rest):
        k = rest[i]
        if k.startswith('-'):
            k = norm_key(k[1:]); r.pop(k, None); print('%s.%s 뺌' % (mid, k)); i += 1; continue
        k = norm_key(k)
        if i + 1 >= len(rest): die('%s 의 값이 없음' % k)
        old = r.get(k); r[k] = place_val(k, rest[i + 1]); print('%s.%s: %s → %s' % (mid, k, jv(old), jv(r[k]))); i += 2
    R[mid] = {k: v for k, v in r.items() if v not in (False, 0, '', [], None, 'any')}
    if not R[mid]: R.pop(mid)
    return True

def norm_key(k):
    for f in PLACE_FIELDS:
        if f.lower() == k.lower(): return f
    die('모르는 배치 규칙 %s. 쓸 수 있는 것: %s' % (k, ', '.join(PLACE_FIELDS)))

def floor_spec(spec):
    out = []
    for part in str(spec).split(','):
        if '..' in part: x, y = part.split('..'); out += list(range(fl(x), fl(y) + 1))
        else: out.append(fl(part))
    for f in out:
        if not 1 <= f <= NSTAGES: die('층 번호 %d 는 1~%d' % (f, NSTAGES))
    return out

def cmd_pool(B, a, add):
    if len(a) < 2: die('pool|unpool <몬스터> <층들> [장수]')
    m = find_mon(B, a[0]); mid = m['id']
    if m.get('boss') or m.get('cost', 0) <= 0: die('%s 는 보스이거나 cost 0 이라 풀에 못 넣음 (끼워 넣기는 inject)' % mid)
    n = a[2] if len(a) > 2 else '1'
    for f in floor_spec(a[1]):
        s = B['stages'][f - 1]
        if add: s['pool'] += [mid] * int(n)
        else:
            k = s['pool'].count(mid) if n == 'all' else min(int(n), s['pool'].count(mid))
            for _ in range(k): j = len(s['pool']) - 1 - s['pool'][::-1].index(mid); del s['pool'][j]
        print('%d층 풀 (%s %d장): %s' % (f, mid, s['pool'].count(mid), ', '.join(s['pool'])))
    return True

def cmd_inject(B, a):
    P = B.setdefault('place', {'rules': {}, 'inject': []}); L = P.setdefault('inject', [])
    if not a:
        for d in L: print('%-8s 몹 %s  막 %s  막 안 층별 %s  증원 줄 %d번째부터 %d칸 간격' % (d['id'], ','.join(d['mobs']), ','.join(map(str, d.get('acts', []))) or '전부', d['floors'], d.get('first', 1), d.get('spacing', 3)))
        return False
    if a[0] == 'new': d = {'id': a[1], 'mobs': [], 'acts': [], 'floors': [0] * 6, 'first': 1, 'spacing': 3}; L.append(d); a = a[2:]
    else:
        d = next((x for x in L if x['id'] == a[0]), None)
        if d is None: die('끼워 넣기 %s 없음 (새로: inject new <이름> ...)' % a[0])
        a = a[1:]
        if a and a[0] == 'rm': L.remove(d); print('끼워 넣기 %s 지움' % d['id']); return True
    for i in range(0, len(a) - 1, 2):
        k, v = a[i], a[i + 1]
        if k in ('mobs', 'acts', 'floors'):
            vals = [] if v == '-' else v.split(',')
            d[k] = [find_mon(B, x)['id'] for x in vals] if k == 'mobs' else [int(x) for x in vals]
        elif k in ('first', 'spacing'): d[k] = int(v)
        else: die('inject 값: mobs acts floors first spacing')
        print('%s.%s = %s' % (d['id'], k, jv(d[k])))
    return True

def cmd_where(B, a):
    m = find_mon(B, a[0]); mid = m['id']; R = B.get('place', {}).get('rules', {})
    print('%s (%s): %s' % (m['name'], mid, m.get('desc', '')))
    fs = floors_of(B, mid)
    print('  나오는 층: ' + (', '.join('%d(%d-%d)×%d' % (f, (f - 1) // 6 + 1, (f - 1) % 6 + 1, B['stages'][f - 1]['pool'].count(mid)) for f in fs) if fs else '풀에 없음'))
    bs = [i + 1 for i, s in enumerate(B['stages']) if s.get('boss') == mid or mid in (s.get('bosses') or [])]
    if bs: print('  보스·엘리트 층: ' + ', '.join(map(str, bs)))
    print('  표 필드: back=%s reinfOnly=%s cost=%s' % (m.get('back', False), m.get('reinfOnly', False), m.get('cost')))
    print('  배치 규칙: ' + place_str(R.get(mid, {})))
    for d in B.get('place', {}).get('inject', []):
        if mid in d['mobs']: print('  끼워 넣기 %s: 막 안 층별 %s' % (d['id'], d['floors']))
    for x in B['mon']:
        for k in ('summon', 'split', 'hatch'):
            if x.get(k) == mid: print('  %s 가 %s 로 만든다' % (x['id'], k))

def cmd_diff(a):
    ref = a[0] if a else 'HEAD'
    try: old = json.loads(subprocess.check_output(['git', 'show', '%s:balance/balance.json' % ref], cwd=ROOT).decode('utf-8'))
    except Exception as e: die('git 에서 %s 표를 못 읽음: %s' % (ref, e))
    new = load(); n = 0
    def cmp(label, x, y):
        nonlocal n
        if x != y: print('%s: %s → %s' % (label, jv(x), jv(y))); n += 1
    om, nm = {m['id']: m for m in old['mon']}, {m['id']: m for m in new['mon']}
    for i in sorted(set(om) | set(nm)):
        x, y = om.get(i, {}), nm.get(i, {})
        for k in sorted(set(x) | set(y)): cmp('%s.%s' % (i, k), x.get(k), y.get(k))
    for f, (x, y) in enumerate(zip(old['stages'], new['stages'])):
        for k in sorted(set(x) | set(y)): cmp('%d층.%s' % (f + 1, k), x.get(k), y.get(k))
    oc, nc = {c['id']: c for c in old['chars']}, {c['id']: c for c in new['chars']}
    for i in sorted(set(oc) | set(nc)):
        x, y = oc.get(i, {}), nc.get(i, {})
        for k in sorted(set(x) | set(y)): cmp('%s.%s' % (i, k), x.get(k), y.get(k))
    for s in SECTIONS:
        for k in sorted(set(old.get(s, {})) | set(new.get(s, {}))): cmp('%s.%s' % (s, k), old.get(s, {}).get(k), new.get(s, {}).get(k))
    cmp('place', old.get('place'), new.get('place'))
    print('바뀐 값 %d개 (%s 기준)' % (n, ref))

# ───────────────────────── 이전 (한 번만): Rules.cs/Shop.cs → 표 ─────────────────────────
def split_top(s, sep=','):
    out, d, q, cur = [], 0, False, ''
    for ch in s:
        if ch == '"': q = not q
        if not q:
            if ch in '{[(': d += 1
            if ch in '}])': d -= 1
            if ch == sep and d == 0: out.append(cur); cur = ''; continue
        cur += ch
    if cur.strip(): out.append(cur)
    return out
def cs_parse_val(v):
    v = v.strip()
    if v.startswith('"'): return v[1:-1].replace('\\"', '"').replace('\\\\', '\\')
    if v in ('true', 'false'): return v == 'true'
    if v == 'null': return None
    if v.startswith('new[]') or v.startswith('{'):
        inner = v[v.index('{') + 1:v.rindex('}')]
        return [cs_parse_val(x) for x in split_top(inner)]
    if v.startswith('0x'): return v
    if re.fullmatch(r'-?\d+', v): return int(v)
    return float(v)
def cs_parse_init(body):
    d = {}
    for kv in split_top(body):
        k, v = kv.split('=', 1); d[k.strip()] = cs_parse_val(v)
    return d
def code_comment(line):
    """줄을 (코드, 주석)으로 나눈다 (문자열 안 // 는 무시)"""
    q = False
    for i, ch in enumerate(line):
        if ch == '"': q = not q
        if not q and line[i:i + 2] == '//': return line[:i].rstrip(), line[i + 2:].strip()
    return line.rstrip(), ''

def migrate(dry=False):
    R = open(RULES, encoding='utf-8').read(); S = open(SHOP, encoding='utf-8').read()
    if 'BalMon()' in R: die('이미 옮겼다 (Rules.cs 에 BalMon 이 있음)')
    B = {'version': 1, 'readme': '주사위 기사 밸런스 표. 고친 뒤 python tools/bal.py gen (또는 set/stage 명령). 순서가 뽑기·무한 탑 풀에 쓰이니 몬스터·풀 순서는 바꾸지 말고 뒤에 붙인다.',
         'mon': [], 'stages': [], 'chars': [], 'notes': {}}
    for s in SECTIONS: B[s] = {}
    RL = R.split('\n')
    # 1) 정적 생성자의 몬스터 줄
    i0 = next(i for i, l in enumerate(RL) if l.strip() == 'static Rules()')
    assert RL[i0 + 1].strip() == '{'
    i1 = next(i for i in range(i0 + 2, len(RL)) if RL[i].strip() == '}')
    pend = []
    for l in RL[i0 + 2:i1]:
        t = l.strip()
        if not t: continue
        if t.startswith('//'): pend.append(t[2:].strip()); continue
        m = re.fullmatch(r'M\(new MonDef \{(.*)\}\);\s*(//.*)?', t)
        if not m: die('정적 생성자에 몬스터 말고 다른 줄이 있다: ' + t)
        d = cs_parse_init(m.group(1))
        if m.group(2): pend.append(m.group(2)[2:].strip())
        if pend: d['note'] = pend if len(pend) > 1 else pend[0]; pend = []
        B['mon'].append(d)
    RL[i0 + 2:i1] = ['            BalMon();   // 몬스터 표: balance/balance.json → Balance.g.cs']
    # 2) 블록 (STAGES, CHARS): 선언 줄 ~ 닫는 "};" 줄
    def take_block(L, head):
        a = [i for i, l in enumerate(L) if l.strip().startswith(head)]
        if len(a) != 1: die('블록 머리 %r 가 %d번' % (head, len(a)))
        a = a[0]; b = next(i for i in range(a + 1, len(L)) if L[i].strip() == '};')
        body = L[a + 2:b]; notes = []
        j = a
        while j > 0 and L[j - 1].strip().startswith('//'): j -= 1; notes.insert(0, L[j].strip()[2:].strip())
        return j, b, body, notes
    j, b, body, notes = take_block(RL, 'public static readonly StageDef[] STAGES')
    B['notes']['STAGES'] = notes; pend = []
    for l in body:
        t = l.strip()
        if not t: continue
        if t.startswith('//'): pend.append(t[2:].strip()); continue
        m = re.fullmatch(r'new StageDef \{(.*)\},?\s*(//.*)?', t)
        if not m: die('STAGES 안 모르는 줄: ' + t)
        d = cs_parse_init(m.group(1)); d = dict([('floor', len(B['stages']) + 1)] + list(d.items()))
        d.setdefault('wide', 0); d.setdefault('boss', None)
        if pend: d['note'] = pend if len(pend) > 1 else pend[0]; pend = []
        B['stages'].append(d)
    RL[j:b + 1] = ['        // 층 구성 STAGES 는 balance/balance.json "stages" (Balance.g.cs)']
    j, b, body, notes = take_block(RL, 'public static readonly Dictionary<string, CharDef> CHARS')
    pend = []
    for l in body:
        t = l.strip()
        if not t: continue
        if t.startswith('//'): pend.append(t[2:].strip()); continue
        m = re.fullmatch(r'\["(\w+)"\] = new CharDef \{(.*)\},?\s*(//.*)?', t)
        if not m: die('CHARS 안 모르는 줄: ' + t)
        d = cs_parse_init(m.group(2))
        if pend: d['note'] = pend if len(pend) > 1 else pend[0]; pend = []
        B['chars'].append(d)
    B['notes']['CHARS'] = notes
    RL[j:b + 1] = ['        // 캐릭터 CHARS 는 balance/balance.json "chars" (Balance.g.cs)']
    # 3) 상수 선언: 옮길 이름만 지우고 남은 선언은 그대로
    names = {n for _, n, _ in CONSTS}; found = {}
    def strip_consts(L, fname):
        out = []
        for l in L:
            code, com = code_comment(l)
            if not re.search(r'\b(const|static)\b', code) or '(' in code.split('=')[0] or not any(re.search(r'\b%s\s*=' % n, code) for n in names):
                out.append(l); continue
            ind = l[:len(l) - len(l.lstrip())]; keep = []; moved = []
            for st in [x.strip() for x in split_top(code, ';') if x.strip()]:
                m = re.match(r'(public\s+)?((?:static\s+readonly|static|const)\s+[\w\[\]<>, ]+?)\s+(\w+\s*=.*)$', st)
                if not m: keep.append(st); continue
                decls = split_top(m.group(3)); rest = []
                for dcl in decls:
                    n, v = [x.strip() for x in dcl.split('=', 1)]
                    if n in names:
                        if n in found: die('%s 가 두 번 선언됨' % n)
                        found[n] = (cs_parse_val(v), m.group(2).strip()); moved.append(n)
                    else: rest.append(dcl.strip())
                if rest: keep.append((m.group(1) or '') + m.group(2) + ' ' + ', '.join(rest))
            if keep: out.append(ind + '; '.join(keep) + ';' + ('   // ' + com if com else ''))   # 섞인 줄: 주석은 남는 선언 쪽에 둔다
            else:
                if com: B['notes'][' '.join(moved)] = com
                if out and out[-1].strip().startswith('//') and out[-1].strip().endswith('→ balance/balance.json'):   # 이어진 안내 줄은 하나로
                    out[-1] = out[-1][:-len(' → balance/balance.json')] + ', ' + ', '.join(moved) + ' → balance/balance.json'
                else: out.append(ind + '// %s → balance/balance.json' % ', '.join(moved))
        return out
    RL = strip_consts(RL, 'Rules.cs'); SL = strip_consts(S.split('\n'), 'Shop.cs')
    for s, n, k in CONSTS:
        if n not in found: die('상수 %s 를 못 찾음' % n)
        v, kind = found[n]
        if kind != k: die('%s 선언 종류가 %s (예상 %s)' % (n, kind, k))
        B[s][n] = v
    # 주석은 묶음 이름 대신 첫 이름에 붙인다 (gen 이 그 상수 위에 적는다)
    B['notes'] = {(k.split()[0] if k not in ('STAGES', 'CHARS') else k): v for k, v in B['notes'].items()}
    if 'PerfectCap' not in B['notes']: B['notes']['PerfectCap'] = '퍼펙트 처치 쇠조각 = 지금 콤보 (1, 2, 2, 2, …)'
    if 'KillsPerCharge' not in B['notes']: B['notes']['KillsPerCharge'] = '스킬 충전: 처치 몇 번에 1칸, 최대 몇 칸'
    E, W = validate(B)
    if E: die('옮긴 표가 검사에 걸림:\n  ' + '\n  '.join(E))
    if dry: print(dumps(B)); return
    save(B)
    with open(RULES, 'w', encoding='utf-8', newline='\n') as f: f.write('\n'.join(RL))
    with open(SHOP, 'w', encoding='utf-8', newline='\n') as f: f.write('\n'.join(SL))
    gen()
    print('옮김: 몬스터 %d, 층 %d, 캐릭터 %d, 상수 %d' % (len(B['mon']), len(B['stages']), len(B['chars']), len(CONSTS)))

# 밸런스 랩 (웹 페이지) 에서 "변경값 JSON 복사" 한 것을 표에 넣는다: {"mon.orc.hp": 40, "stage.3.pool": ["bat","rat"], "place.orc.colMax": null, ...}
# 값 null = 그 칸을 비운다 (배치 규칙이면 규칙 빼기). 키 모양은 게임의 Rules.LiveApply 와 같다
def cmd_lab(B, a):
    if not a: die('lab <변경값.json>')
    ch = json.load(open(a[0], encoding='utf-8'))
    if isinstance(ch, dict) and 'changes' in ch: ch = ch['changes']
    M = {m['id']: m for m in B['mon']}; C = {c['id']: c for c in B['chars']}
    P = B.setdefault('place', {'rules': {}, 'inject': []})
    for k, v in ch.items():
        p = k.split('.')
        if p[0] in SECTIONS and len(p) == 2 and p[1] in B[p[0]]: tgt, f = B[p[0]], p[1]
        elif p[0] == 'mon' and len(p) == 3 and p[1] in M and p[2] in MON_FIELDS: tgt, f = M[p[1]], p[2]
        elif p[0] == 'stage' and len(p) == 3 and p[2] in STAGE_FIELDS: tgt, f = B['stages'][int(p[1]) - 1], p[2]
        elif p[0] == 'char' and len(p) == 3 and p[1] in C and p[2] in CHAR_FIELDS: tgt, f = C[p[1]], p[2]
        elif p[0] == 'place' and len(p) == 3 and p[1] in M:
            r = P['rules'].setdefault(p[1], {})
            if p[2] == 'clear': P['rules'].pop(p[1], None); print('%s 배치 규칙 모두 뺌' % p[1]); continue
            if p[2] not in PLACE_FIELDS: die('모르는 배치 규칙: ' + k)
            tgt, f = r, p[2]
        elif p[0] == 'inject' and len(p) == 3:
            tgt = next((x for x in P['inject'] if x['id'] == p[1]), None); f = p[2]
            if tgt is None: die('끼워 넣기 없음: ' + k)
        else: die('모르는 키: ' + k)
        old = tgt.get(f)
        empty = v is None or v == '' or v is False and p[0] == 'place' or v == 0 and p[0] == 'place' and PLACE_FIELDS[f][0] is int
        if empty and (p[0] == 'place' or (p[0] in ('mon', 'char') and f not in ('id', 'name', 'hp', 'atk', 'every'))): tgt.pop(f, None)
        elif p[0] == 'mon' and v is False and f in MON_FIELDS and MON_FIELDS[f] is bool: tgt.pop(f, None)
        else:
            if isinstance(old, float) and isinstance(v, int) and not isinstance(v, bool): v = float(v)
            tgt[f] = v
        print('%s: %s → %s' % (k, jv(old), jv(tgt.get(f))))
    for mid in [m for m, r in P['rules'].items() if not r]: P['rules'].pop(mid)
    commit_edit(B)

def main(a):
    if not a or a[0] in ('-h', '--help', 'help'): print(__doc__); return
    c, a = a[0], a[1:]
    if c == 'migrate': return migrate(dry='--dry' in a)
    if c == 'gen': return gen(check='--check' in a)
    if c == 'diff': return cmd_diff(a)
    B = load()
    if c == 'validate':
        E, W = validate(B)
        for w in W: print('주의: ' + w)
        if E: die('표 오류:\n  ' + '\n  '.join(E))
        print('표 이상 없음 (몬스터 %d, 층 %d, 캐릭터 %d)' % (len(B['mon']), len(B['stages']), len(B['chars']))); return
    if c == 'show': return cmd_show(B, a)
    if c == 'set':
        if len(a) < 2 or len(a) % 2: die('set <경로> <값> [<경로> <값> ...]')
        for i in range(0, len(a), 2): set_path(B, a[i], a[i + 1])
        return commit_edit(B)
    if c == 'stage': cmd_stage(B, a); return commit_edit(B)
    if c == 'where': return cmd_where(B, a)
    if c == 'lab': return cmd_lab(B, a)
    if c == 'place':
        if cmd_place(B, a): commit_edit(B)
        return
    if c in ('pool', 'unpool'): cmd_pool(B, a, c == 'pool'); return commit_edit(B)
    if c == 'inject':
        if cmd_inject(B, a): commit_edit(B)
        return
    die('모르는 명령: %s\n%s' % (c, __doc__))

if __name__ == '__main__':
    if hasattr(sys.stdout, 'reconfigure'): sys.stdout.reconfigure(encoding='utf-8')
    main(sys.argv[1:])
