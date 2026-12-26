// 흑마법 주문서 (사용자 2026-12-26 "최종보스 패턴, 3막 엘리트 보스 패턴을 흑마법을 자유자재로 부리는 얘들로 … 123페이즈 나눠줘", Core/DarkBoss.cs)
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void DarkBossTests()
    {
        int f0 = fails;
        // 빈 판 가운데 열에 시전자 하나 (15층 = stage 14)
        (State S, Mon m) One(string id, int st = 14)
        {
            var S = R.NewGame(3); S.stage = st; R.StartStage(S); foreach (var c in S.cols) c.Clear(); S.reinf.Clear(); S.curse = 0; S.mute = null; S.bind = false; S.defLock = false;
            S.bossCol = 2; var m = R.Mk(id, st, S); S.cols[2].Add(m); S.hp = S.max = 999; S.block = 0; R.SpellInit(S); return (S, m);
        }
        void Act(State S, Mon m) { m.cd = 1; R.ResolveEnemies(S); }

        A(R.BossPhases(R.MON["blindking"]) == 3 && R.BossPhases(R.MON["pale_queen"]) == 3 && R.BossPhases(R.MON["hex_weaver"]) == 1, "spell book phases");
        A(R.DoomMax(R.MON["abyss_bishop"]) == 20 && R.DoomMax(R.MON["pale_queen"]) == 22, "doom max");
        A(R.Stage(14).bosses.SequenceEqual(new[] { "hex_weaver", "necromancer", "abyss_bishop" }) && R.Stage(17).bosses.SequenceEqual(new[] { "blindking", "pale_queen" }), "floor 15/18 candidates");

        // 망령 주술사: 저주 → 망령 → 잠금, 머리 위에 다음 주문
        {
            var (S, m) = One("hex_weaver"); A(R.BadgeDark(m) == "저주" && R.SpecialNext(m) == 3, "weaver shows next spell " + R.BadgeDark(m));
            Act(S, m); A(S.curse == 1, "weaver hexes"); A(R.BadgeDark(m) == "소환" && R.SpecialNext(m) == 1, "next = summon");
            Act(S, m); A(S.cols.Sum(c => c.Count(x => x.t == "wraith" && x.noScrap)) == 1, "weaver calls a wraith");
            Act(S, m); A(S.bind, "weaver binds");
            var C = R.Clone(S); A(C.cols[2][0].dsp == m.dsp, "clone keeps spell index");
        }
        // 심연의 대주교: 사슬+보호막 → 파멸 영창(20). 집중(체력 15%)만큼 맞으면 끊긴다
        {
            var (S, m) = One("abyss_bishop"); int b0 = m.atk;
            Act(S, m); A(S.defLock && m.shield, "bishop chains + wards");
            A(m.dchan && m.atk == 20 && R.BadgeDark(m).StartsWith("영창"), "bishop channels doom 20 " + m.atk);
            int hp0 = S.hp; Act(S, m); A(hp0 - S.hp == 20 && !m.dchan && m.atk == b0, "unbroken doom hits 20 then resets " + (hp0 - S.hp));
            var rid = R.RELICS.First(r => !new[] { "fourth", "shadow", "tiny", "bigdie", "oath", "grail", "brim" }.Contains(r.id)).id; S.relics.Add(rid);
            Act(S, m); A(S.mute == rid, "bishop mutes the newest relic " + S.mute); A(m.dchan, "second doom channels");
            m.shield = false; m.armor = 0; int need = m.max * 15 / 100; R.Hit(S, 2, need + 1, false, new List<Ev>());
            hp0 = S.hp; var ev = new List<Ev>(); m.cd = 1; ev = R.ResolveEnemies(S);
            A(ev.Any(e => e.k == "pop" && e.t == "주문 끊김!") && hp0 - S.hp == b0, "focus breaks doom: base attack only " + (hp0 - S.hp));
        }
        // 강령술사: 층 시작에 옆 열 앞에 묶인 영혼(봉인). 영혼이 살아 있으면 피해 절반, 영혼이 봉인을 건다
        {
            var (S, m) = One("necromancer"); var souls = S.cols.SelectMany(c => c).Where(x => x.t == "soul_seal").ToList();
            A(souls.Count == 1 && S.cols[2].Count == 1 && (S.cols[1].FirstOrDefault()?.t == "soul_seal" || S.cols[3].FirstOrDefault()?.t == "soul_seal"), "necro raises a seal soul beside");
            A(R.Jinx(S, "seal"), "soul seals rerolls");
            m.armor = 0; int h = m.hp; R.Hit(S, 2, 10, false, new List<Ev>()); A(h - m.hp == 5, "soul shield halves " + (h - m.hp));
            Act(S, m); A(S.cols.SelectMany(c => c).Count(x => x.t == "soul_dull") == 1, "next raise = dull soul");
            Act(S, m); A(S.cols.SelectMany(c => c).Count(x => x.t == "soul_seal") == 1, "seal soul not doubled");
            foreach (var c in S.cols) c.RemoveAll(x => x.t.StartsWith("soul_")); h = m.hp; R.Hit(S, 2, 10, false, new List<Ev>()); A(h - m.hp == 10, "no soul -> full damage");
        }
        // 창백한 왕비: 2/3 관문 → 적 턴 끝 2페이즈(묶인 영혼), 1/3 → 3페이즈(보호막·영창, 2턴마다, 공격 16)
        {
            var (S, m) = One("pale_queen", 17); A(R.BossPhase(m) == 1 && R.SpellGate(m) == m.max * 2 / 3, "queen phase 1 gate");
            m.hp = m.max * 2 / 3; R.ResolveEnemies(S); A(R.BossPhase(m) == 2 && S.cols.SelectMany(c => c).Any(x => x.t == "soul_seal"), "queen phase 2 raises soul " + R.BossPhase(m));
            var bb = R.BossBar(S); A(bb != null && bb.phase == 2 && bb.phases == 3 && bb.phaseName == "영혼 사슬" && bb.marks.Length == 2, "boss bar info");
            foreach (var c in S.cols) c.RemoveAll(x => x.t.StartsWith("soul_")); S.mute = null;
            m.hp = m.max / 3; R.ResolveEnemies(S); A(R.BossPhase(m) == 3 && m.shield && m.every == 2 && m.dbase == 16 && m.dchan && m.atk == 22 && R.SpellGate(m) == 0, "queen phase 3: ward, every 2, base 16, doom 26 " + m.atk + "/" + m.every);
        }
        // 눈먼 왕 3페이즈: 봉인을 건 채 영창, 다음 주문 때 봉인이 풀린다
        {
            var S = R.NewGame(1); S.stage = 17; R.StartStage(S); S.reinf.Clear(); var k = R.King(S);
            if (k == null) { var ix = R.Stage(17); }
            else
            {
                foreach (var c in S.cols) c.RemoveAll(x => x != k); S.hp = S.max = 9999; k.mode = 2; k.dph = 1; k.dsp = 0; k.hp = k.max / 3; R.ResolveEnemies(S);
                A(k.dph == 2 && R.SpellAura(k, "seal") && R.Jinx(S, "seal") && k.dchan && k.atk == 18, "king phase 3: seal + doom 18 " + k.dph + "/" + k.atk);
                k.cd = 1; R.ResolveEnemies(S); A(!R.SpellAura(k, "seal") && !k.dchan, "doom fired, seal lifted");
            }
        }
        Debug.Log("dark boss done, fails=" + (fails - f0));
    }
}
