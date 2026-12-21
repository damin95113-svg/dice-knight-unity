#!/usr/bin/env python3
"""QA 런 리뷰 (tools/qa). 표준 라이브러리만 쓴다.

사용:
  python tools/qa/review.py tools/qa/out                 # 전체 리포트 → 화면 + tools/qa/out/report.md
  python tools/qa/review.py tools/qa/out --seed 7        # 한 런 타임라인 (turns.jsonl 필요: 러너에 --trace)
  python tools/qa/review.py tools/qa/out --compare tools/qa/out_old   # 두 결과 비교 (밸런스 변경 전후)
"""
import json, os, sys, collections, statistics as st

TARGET = 80  # 효율 목표 %


def load(d, name):
    p = os.path.join(d, name)
    if not os.path.exists(p):
        return []
    with open(p, encoding="utf-8") as f:
        return [json.loads(l) for l in f if l.strip()]


def pct(a, b):
    return 100.0 * a / b if b else float("nan")


def act_of(floor):
    return (floor - 1) // 6 + 1


def mark(v):
    return "" if v != v else (" ✅" if v >= TARGET else " ⚠️")


def summary(runs):
    n = len(runs)
    wins = sum(r["win"] for r in runs)
    return {
        "n": n, "win": pct(wins, n), "floor": st.mean(r["floor"] for r in runs) if n else 0,
        "ms": st.mean(r["ms"] for r in runs) if n else 0,
    }


def report(d, runs, turns):
    L = []
    w = L.append
    s = summary(runs)
    chars = collections.Counter(r["ch"] for r in runs)
    w(f"# QA 런 리뷰 — {d}\n")
    w(f"- 런 {s['n']}개 ({', '.join(f'{c} {k}' for c, k in chars.items())}), 승리 {s['win']:.0f}%, 평균 도달 층 {s['floor']:.1f}, 런당 {s['ms']/1000:.1f}초 (코어 1개 기준)")
    res = collections.Counter(r["result"] for r in runs)
    w(f"- 결과: " + ", ".join(f"{k} {v}" for k, v in res.most_common()))
    w("")

    # 효율 KPI
    w("## 플레이 효율 (목표 80% 이상)\n")
    w("| 지표 | 값 | 정의 |\n| --- | --- | --- |")
    aP = [r["auditP"] for r in runs if r["auditP"] >= 0]
    aR = [r["auditR"] for r in runs if r["auditR"] >= 0]
    if aP:
        v = 100 * st.mean(aP); w(f"| 배치 효율 | {v:.0f}%{mark(v)} | 전수 탐색 최선 대비 (최악=0, 최선=100), 감사한 턴만 |")
    if aR:
        v = 100 * st.mean(aR); w(f"| 리롤 효율 | {v:.0f}%{mark(v)} | 모든 보관 조합 × 표본 48개 오라클 대비 (안 굴림=0, 최선=100) |")
    if not aP and not aR:
        w("| 배치·리롤 효율 | — | 러너에 `--audit 0.1` 을 주면 잰다 |")
    pa, pt = sum(r["perfAvail"] for r in runs), sum(r["perfTaken"] for r in runs)
    w(f"| 퍼펙트 전환 | {pct(pt, pa):.0f}% | 퍼펙트가 가능한 배치가 있던 턴 중 퍼펙트를 낸 턴 ({pt}/{pa}). 더 나은 수가 있으면 일부러 안 낸다 |")
    ra, rp = sum(r["parryAvail"] for r in runs), sum(r["parries"] for r in runs)
    w(f"| 패링 전환 | {pct(rp, ra):.0f}% | 패링 가능한 턴 중 패링 ({rp}/{ra}) |")
    cg, cu = sum(r["chargesGot"] for r in runs), sum(r["chargesUsed"] for r in runs)
    v = pct(cu, cg); w(f"| 스킬 사용률 | {v:.0f}%{mark(v)} | 얻은 충전 중 쓴 충전 ({cu}/{cg}) |")
    ru, rh = sum(r["rerollsUsed"] for r in runs), sum(r["rerollsHad"] for r in runs)
    w(f"| 리롤 사용률 | {pct(ru, rh):.0f}% | 가진 리롤 중 쓴 것 ({ru}/{rh}). 낮아도 효율이 높으면 정상 |")
    w("")

    # 층별 도달률·사망
    w("## 층별 도달·사망\n")
    maxf = max([r["floor"] for r in runs] + [1])
    deaths = collections.Counter(r["floor"] for r in runs if r["result"] == "dead")
    w("| 층 | 도달 | 사망 | 평균 턴 | 평균 피해 | 끝난 뒤 체력% |\n| --- | --- | --- | --- | --- | --- |")
    for f in range(1, min(30, maxf) + 1):
        reach = sum(1 for r in runs if r["floor"] >= f)
        tl = [r["turnsByFloor"][f - 1] for r in runs if len(r["turnsByFloor"]) >= f]
        ll = [r["lossByFloor"][f - 1] for r in runs if len(r["lossByFloor"]) >= f]
        hl = [100 * r["hpByFloor"][f - 1] / max(1, r["max"]) for r in runs if len(r["hpByFloor"]) >= f]
        tag = " 엘리트" if f % 6 == 3 else " 보스" if f % 6 == 0 else ""
        w(f"| {f}{tag} | {pct(reach, len(runs)):.0f}% | {deaths.get(f, 0)} | {st.mean(tl) if tl else 0:.1f} | {st.mean(ll) if ll else 0:.1f} | {st.mean(hl) if hl else 0:.0f} |")
    w("")

    # 사망 원인
    w("## 사망 원인 (마지막 적 턴에 때린 몬스터)\n")
    kc = collections.Counter()
    for r in runs:
        if r["result"] == "dead" and r["killer"]:
            for m in set(r["killer"].split(",")):
                kc[(act_of(r["floor"]), m)] += 1
    for (a, m), c in kc.most_common(15):
        w(f"- {a}막 {m}: {c}")
    w("")

    # 유물
    w("## 유물 (가진 런 승률 − 전체 승률, 런 5개 이상)\n")
    base = s["win"]
    have = collections.defaultdict(list)
    for r in runs:
        for x in set(r["relics"]):
            have[x].append(r)
    rows = []
    for x, rs in have.items():
        if len(rs) >= 5:
            rows.append((pct(sum(q["win"] for q in rs), len(rs)) - base, st.mean(q["floor"] for q in rs), x, len(rs)))
    rows.sort(reverse=True)
    if rows:
        w("| 유물 | 런 | 승률 차 | 평균 층 |\n| --- | --- | --- | --- |")
        show = rows[:12] + rows[-12:] if len(rows) > 24 else rows
        for dv, fl, x, n in show:
            w(f"| {x} | {n} | {dv:+.0f}%p | {fl:.1f} |")
    else:
        w("런이 적어 생략 (유물마다 5런 이상 필요)")
    w("")

    # 쉼터 선택
    w("## 쉼터 선택 (막별)\n")
    bc = collections.defaultdict(collections.Counter)
    for r in runs:
        for b in r["breaks"]:
            f, kind = b.split(":", 1)
            bc[act_of(int(f))][kind.split(" ")[0]] += 1
    for a in sorted(bc):
        tot = sum(bc[a].values())
        w(f"- {a}막: " + ", ".join(f"{k} {pct(v, tot):.0f}%" for k, v in bc[a].most_common()))
    w("")

    # 이상 징후
    w("## 이상 징후\n")
    bad = [r for r in runs if r["result"] in ("error", "stall", "guard")]
    for r in bad:
        w(f"- **{r['result']}** {r['ch']} seed {r['seed']} 층 {r['floor']}: {r.get('error') or ''}  → 재현: `--ch {r['ch']} --seeds {r['seed']} --jobs 1 --trace`")
    if turns:
        for t in turns:
            if t["hp1"] > t["max"]:
                w(f"- 체력이 최대치를 넘음: seed {t['seed']} {t['floor']}층 {t['turn']}턴 {t['hp1']}/{t['max']}")
        streak = collections.Counter()
        for t in turns:
            key = (t["ch"], t["seed"], t["floor"])
            streak[key] = streak[key] + 1 if t["dealt"] == 0 and not t["cleared"] else 0
            if streak[key] == 6:
                w(f"- 6턴 연속 피해 0 (교착 의심): {t['ch']} seed {t['seed']} {t['floor']}층 {t['turn']}턴")
        slow = sorted(turns, key=lambda t: -t["ms"])[:3]
        w("- 가장 오래 걸린 턴: " + ", ".join(f"seed {t['seed']} {t['floor']}층 {t['turn']}턴 {t['ms']:.0f}ms" for t in slow))
    if not bad and not turns:
        w("- 에러·교착 없음 (턴 단위 검사는 `--trace` 로 돌렸을 때만)")
    elif not bad:
        w("- 에러·교착 없음")
    return "\n".join(L)


def timeline(runs, turns, seed, ch=None):
    r = next((x for x in runs if x["seed"] == seed and (ch is None or x["ch"] == ch)), None)
    if not r:
        return f"seed {seed} 없음"
    L = [f"# {r['ch']} seed {seed}: {r['result']} {r['floor']}층, 체력 {r['hp']}/{r['max']}, {r['turns']}턴",
         f"유물: {', '.join(r['relics'])}", f"눈: {r['faces']}", f"상자: {'; '.join(r['picks'])}", f"쉼터: {'; '.join(r['breaks'])}", ""]
    ts = [t for t in turns if t["seed"] == seed and t["ch"] == r["ch"]]
    if not ts:
        L.append("(턴 기록 없음: 러너에 --trace)")
    cur = None
    for t in ts:
        if t["floor"] != cur:
            cur = t["floor"]; L.append(f"\n## {cur}층")
        k = " → ".join(t["keeps"]) if t["keeps"] else "그대로"
        extra = []
        if t["perf"]: extra.append(f"퍼펙트 {t['perf']}")
        elif t["perfAvail"]: extra.append("퍼펙트 가능했음")
        if t["parry"]: extra.append("패링")
        if t["skill"]: extra.append("스킬 " + t["skill"])
        if t["hits"]: extra.append("맞음: " + ",".join(t["hits"]))
        L.append(f"- {t['turn']}턴 체력 {t['hp0']}→{t['hp1']} | 눈 {t['dice0']} 보관 {k} 최종 {t['dice1']} | 배치 {t['place']} | 피해 {t['dealt']} 처치 {t['kills']} 방어 {t['block']} 위협 {t['threat']} {' · '.join(extra)}")
    return "\n".join(L)


def main():
    a = sys.argv[1:]
    if not a:
        print(__doc__); return
    d = a[0]
    runs, turns = load(d, "runs.jsonl"), load(d, "turns.jsonl")
    if "--seed" in a:
        seed = int(a[a.index("--seed") + 1]); ch = a[a.index("--ch") + 1] if "--ch" in a else None
        print(timeline(runs, turns, seed, ch)); return
    out = report(d, runs, turns)
    if "--compare" in a:
        o = a[a.index("--compare") + 1]; old = load(o, "runs.jsonl"); s0, s1 = summary(old), summary(runs)
        out += f"\n\n## 비교: {o} → {d}\n- 승리 {s0['win']:.0f}% → {s1['win']:.0f}%\n- 평균 층 {s0['floor']:.1f} → {s1['floor']:.1f}\n"
        for f in range(1, 31):
            r0 = pct(sum(1 for r in old if r['floor'] >= f), len(old)); r1 = pct(sum(1 for r in runs if r['floor'] >= f), len(runs))
            if f % 6 == 0: out += f"- {f}층 도달 {r0:.0f}% → {r1:.0f}%\n"
    print(out)
    with open(os.path.join(d, "report.md"), "w", encoding="utf-8") as f:
        f.write(out)


if __name__ == "__main__":
    main()
