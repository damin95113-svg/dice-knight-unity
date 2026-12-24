# balance/effective.tsv (RulesTest 출력) → 밸런스 랩 builds/<id>/effective.json  {몹: [[층, 체력, 공격], …]}
# python tools/lab/eff_json.py balance/effective.tsv out.json   (아티팩트 호스트가 .tsv 를 안 내줘서 JSON 으로)
import json, sys
o = {}
for ln in open(sys.argv[1], encoding='utf-8').read().strip().split('\n')[1:]:
    p = ln.split('\t'); o.setdefault(p[0], []).append([int(p[1]), int(p[2]), int(p[3])])
json.dump(o, open(sys.argv[2], 'w'), separators=(',', ':'))
print(len(o), 'mobs')
