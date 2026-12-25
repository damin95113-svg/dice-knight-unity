#!/usr/bin/env python3
# 유물 하나의 값어치: 같은 층·같은 시드에서 그 유물을 하나 더 들었을 때 순손실이 얼마나 줄어드는지 잰다.
# 기준 빌드 = ev-rules.json 프로필, 단 relicPick = random (아무 유물이나 든 보통 런). 그 위에 유물 X를 꼭 넣는다(fixedRelics).
# 사용: python3 tools/ev/relic-value.py [--floors 5,10,16,22,28] [--trials 16] [--set 키=값]... [id ...]
#      id를 안 주면 아래 DEFAULT(일반 등급 방어·회복 유물). 결과: tools/ev/out/relic-value.md · relic-value.json
import json, os, subprocess, sys, copy

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
EV = os.path.join(ROOT, 'tools', 'ev')
DEFAULT = ['thorns', 'fang', 'grail', 'parry', 'buckler', 'breath', 'pairguard', 'bandage', 'stepwall', 'fhheal',
           'soloheal', 'spreadguard', 'heavysix', 'openguard', 'exact', 'rerollguard', 'deepbreath', 'meditate',
           'strongbones', 'callus', 'overflowheal', 'pilgrim', 'blood']

def args():
    a = sys.argv[1:]; floors, trials, sets, ids = '5,10,16,22,28', '16', [], []
    i = 0
    while i < len(a):
        if a[i] == '--floors': floors = a[i + 1]; i += 2
        elif a[i] == '--trials': trials = a[i + 1]; i += 2
        elif a[i] == '--set': sets += ['--set', a[i + 1]]; i += 2
        else: ids.append(a[i]); i += 1
    return floors, trials, sets, ids or DEFAULT

def run(rules, out, floors, trials, sets):
    cmd = ['bash', os.path.join(EV, 'ev.sh'), 'floors', '--rules', rules, '--out', out, '--floors', floors, '--trials', trials, '--no-sens'] + sets
    subprocess.run(cmd, cwd=ROOT, check=True, stdout=subprocess.DEVNULL)
    ev = json.load(open(os.path.join(out, 'ev.json'), encoding='utf-8'))
    fl = ev['classes']['knight']['floors']
    return {f['floor']: (f['netMean'], f['mean']) for f in fl}

def main():
    floors, trials, sets, ids = args()
    base = json.load(open(os.path.join(EV, 'ev-rules.json'), encoding='utf-8'))
    base['policy']['relicPick'] = 'random'; base['classes'] = ['knight']
    tmp = os.path.join(EV, 'out', 'relicval'); os.makedirs(tmp, exist_ok=True)
    def with_relic(rid):
        r = copy.deepcopy(base)
        for row in r['profiles']['default']: row['fixedRelics'] = [rid] if rid else []
        p = os.path.join(tmp, (rid or '_base') + '.json'); json.dump(r, open(p, 'w', encoding='utf-8'), ensure_ascii=False); return p
    b = run(with_relic(None), os.path.join(tmp, '_base'), floors, trials, sets)
    res = {}
    for rid in ids:
        print('…', rid, flush=True)
        res[rid] = run(with_relic(rid), os.path.join(tmp, rid), floors, trials, sets)
    fls = sorted(b)
    rows = []
    for rid, v in res.items():
        d = [b[f][0] - v[f][0] for f in fls]; g = [b[f][1] - v[f][1] for f in fls]
        rows.append((rid, sum(d) / len(d), d, g))
    rows.sort(key=lambda x: -x[1])
    md = ['# 유물 하나의 값어치 (견습 기사, 체력 50)', '',
          f'층 {floors} · 층마다 {trials}판 · 기준 = 프로필 유물을 무작위로 든 빌드 · 값 = 그 유물을 하나 더 들었을 때 줄어든 순손실 (+ = 덜 맞음). 괄호 = 맞은 피해 감소.', '',
          '| 유물 | 평균 | ' + ' | '.join(f'{f}층' for f in fls) + ' |', '| --- | --- | ' + ' | '.join('---' for _ in fls) + ' |']
    md.append('| (기준 순손실) | | ' + ' | '.join(f'{b[f][0]:.1f}' for f in fls) + ' |')
    for rid, avg, d, g in rows:
        md.append(f'| {rid} | **{avg:+.1f}** | ' + ' | '.join(f'{x:+.1f} ({y:+.1f})' for x, y in zip(d, g)) + ' |')
    open(os.path.join(EV, 'out', 'relic-value.md'), 'w', encoding='utf-8').write('\n'.join(md) + '\n')
    json.dump({'floors': fls, 'base': b, 'relics': res}, open(os.path.join(EV, 'out', 'relic-value.json'), 'w', encoding='utf-8'), ensure_ascii=False)
    print('\n'.join(md))

if __name__ == '__main__': main()
