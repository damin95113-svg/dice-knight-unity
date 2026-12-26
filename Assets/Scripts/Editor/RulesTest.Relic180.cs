// 유물 180종 확장 검산 (design/relics-180.md). 지표: 기사(페어 ×1.5, 트리플 ×3, 스트레이트 ×2, 투페어 ×2.5, 롱 ×4, 풀하우스 ×5, 포카드 ×6)
using System;
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static int Hp(State S, int c) => S.cols[c].Count > 0 ? S.cols[c][0].hp : 0;
    static State Arm(State S) { S.charge = Math.Max(S.charge, 1); R.ToggleFreeze(S); return S; }
    static void Relics180()
    {
        int f0 = fails; State S; List<Ev> ev;
        // 목록: 176종 (제안 170 + 고유 6; 거북이 등딱지·성벽 문장·외로운 방패·최후의 벽은 방어 배수 삭제로 뺐다 2026-12-20), 아이디 중복 없음, 설명·이름 있음
        var all = R.RELICS.Concat(R.UNIQUE).ToList();
        A(all.Count == 177 && all.Select(r => r.id).Distinct().Count() == 177 && all.All(r => r.name != "" && r.desc != ""), "177 relics (+ 도적 독 바른 단검) " + all.Count);
        A(all.Select(r => r.name).Distinct().Count() == 177, "names unique");

        // 곱적용 정비
        S = Play1(Fat(C(L("orc")), "halfstep", "lucky7"), (3, 0), (4, 0)); A(Lost(S) == 21, "small straight 1.5 + lucky7 1.5 -> 21 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "mirror"), (4, 0), (4, 0)); A(Lost(S) == 16, "mirror pair 1.5+0.5 -> 16 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "crown"), (2, 0), (2, 0), (2, 0)); A(Lost(S) == 21, "crown triple 3+0.5 -> 21 " + Lost(S));

        // 모으기
        S = Play1(Fat(C(L("orc")), "bigpair"), (6, 0), (6, 0)); A(Lost(S) == 24, "bigpair 12x2 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "bigpair"), (4, 0), (4, 0)); A(Lost(S) == 12, "bigpair not for 4s " + Lost(S));
        S = Play1(Fat(C(L("orc")), "lowpair"), (2, 0), (2, 0)); A(Lost(S) == 10, "lowpair 4x2.5 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "snakeeyes"), (1, 0), (1, 0)); A(Lost(S) == 18, "snakeeyes 1s count 6 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "snakeeyes", "ace"), (1, 0), (1, 0)); A(Lost(S) == 18, "snakeeyes+ace = bigger one " + Lost(S));
        S = Play1(Fat(C(L("orc")), "oddeven"), (1, 0), (3, 0), (5, 0)); A(Lost(S) == 11, "oddeven 9x1.25 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "oddeven"), (1, 0), (3, 0)); A(Lost(S) == 4, "oddeven needs 3 " + Lost(S));
        S = Play1(Fat(C(L("orc"), L("orc")), "pyramid"), (2, 0), (2, 0), (3, 1), (3, 1), (3, 1)); A(Lost(S, 0) == 8 && Lost(S, 1) == 32, "pyramid pair+triple +0.5 " + Lost(S, 0) + "/" + Lost(S, 1));
        S = Play1(Fat(C(L("orc"), L("orc")), "crescendo"), (4, 0), (2, 1), (2, 1)); A(Lost(S, 0) == 4 && Lost(S, 1) == 10, "crescendo last +1 " + Lost(S, 1));
        S = Play1(Fat(C(L("orc")), "fivefinger"), (1, 0), (1, 0), (2, 0), (4, 0), (6, 0)); A(Lost(S) == 35, "fivefinger 14x2.5 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "stepwall"), (1, 0), (2, 0), (3, 0)); A(S.block == 6, "stepwall 3 dice x2 " + S.block);
        S = Play1(Fat(C(L("orc")), "quadwall"), (2, 0), (2, 0), (2, 0), (2, 0)); A(S.block == 8, "quadwall sum " + S.block);
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "longjump"), (1, 1), (2, 1), (3, 1), (4, 1)); A(Lost(S, 1) == 40 && Lost(S, 0) == 40 && Lost(S, 2) == 40, "longjump sides " + Lost(S, 0));
        S = Play1(Fat(C(L("orc"), L("orc")), "fivebell"), (2, 1), (2, 1), (2, 1), (2, 1)); A(Lost(S, 1) == 48 + 24 && Lost(S, 0) == 24, "fivebell four of a kind half to all " + Lost(S, 0));
        S = One(C(L("orc")), "fhheal"); S.hp = 30; Play1(S, (3, 0), (3, 0), (3, 0), (5, 0), (5, 0)); A(S.hp == 32, "fhheal +2 " + S.hp);
        S = One(C(L("orc")), "tripleroll"); Play1(S, (3, 0), (3, 0), (3, 0)); R.StartTurn(S); A(S.rerolls == R.MaxRerolls(S) + 1, "tripleroll +1"); R.StartTurn(S); A(S.rerolls == R.MaxRerolls(S), "tripleroll once");

        // 흩기
        S = Play1(Fat(C(L("orc"), L("orc")), "lonewolf"), (5, 0), (3, 1)); A(Lost(S, 0) == 10 && Lost(S, 1) == 6, "lonewolf x2 " + Lost(S, 0));
        S = Play1(Fat(C(L("orc")), "sniper"), (6, 0)); S = Play1(Fat(C(L("skel")), "sniper"), (6, 0)); A(Lost(S) == 6, "sniper ignores armor " + Lost(S));
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc"), L("orc")), "scatter"), (1, 0), (1, 1), (1, 2), (1, 3)); A(Lost(S, 0) == 6, "scatter +5 " + Lost(S, 0));
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "edges"), (4, 0), (4, 1)); A(Lost(S, 0) == 6 && Lost(S, 1) == 4, "edges " + Lost(S, 0));
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "bullseye"), (4, 1)); A(Lost(S, 1) == 6, "bullseye odd " + Lost(S, 1));
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc"), L("orc")), "bullseye"), (4, 1), (4, 2), (4, 0)); A(Lost(S, 1) == 6 && Lost(S, 2) == 6 && Lost(S, 0) == 4, "bullseye even middle two");
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "checker"), (5, 0), (5, 2)); A(Lost(S, 0) == 7, "checker x1.3 " + Lost(S, 0));
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "checker"), (5, 0), (5, 1)); A(Lost(S, 0) == 5, "checker adjacent no");
        S = Play1(Fat(C(L("orc")), "onepunch"), (3, 0), (4, 0)); A(Lost(S) == 11, "onepunch x1.5 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "onepunch"), (3, 0), (4, 0), (1, DF)); A(Lost(S) == 7, "onepunch needs empty def " + Lost(S));
        S = Play1(Fat(C(L("orc"), L("orc")), "twinshot"), (3, 0), (4, 0), (6, 1), (1, 1)); A(Lost(S, 0) == 14 && Lost(S, 1) == 14, "twinshot equal sums x2");
        S = Fat(C(L("orc"), L("orc")), "pickoff", "giantslayer"); S.cols[1][0].hp = 500; Play1(S, (4, 1), (4, 0)); A(Hp(S, 1) == 494 && Lost(S, 0) == 6, "pickoff/giantslayer " + Hp(S, 1));
        S = Fat(C(L("orc")), "pickoff", "giantslayer"); Play1(S, (4, 0)); A(Lost(S) == 4, "pickoff needs 2 fronts");
        S = One(C(L("bat"), L("orc")), "soloheal"); S.hp = 40; Play1(S, (6, 0)); A(S.hp == 41, "soloheal " + S.hp);
        S = Play1(Fat(C(L("orc"), L("orc")), "spreadguard"), (1, 0), (1, 1)); A(S.block == 4, "spreadguard " + S.block);

        // 방어
        S = One(C(L("goblin")), "thickskin"); S.cols[0][0].cd = 1; S.dice = D((1, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(S.hp == 46, "thickskin -1 " + S.hp);
        S = One(C(L("orc")), "ironwill"); S.cols[0][0].cd = 1; S.dice = D((1, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(S.hp == 42, "ironwill cap 8 " + S.hp);
        S = One(C(L("orc")), "bunker"); S.cols[0][0].cd = 1; S.dice = D((1, DF), (1, DF), (1, DF)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(S.hp == 47, "bunker half 6 - block 3 " + S.hp);
        S = One(C(L("goblin")), "mirage"); for (int t = 0; t < 2; t++) { S.cols[0][0].cd = 1; S.dice = D((1, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); R.StartTurn(S); } A(S.hp == 45, "mirage first attack only " + S.hp);
        S = One(C(L("goblin")), "tumble"); for (int t = 0; t < 4; t++) { S.cols[0][0].cd = 1; S.dice = D((1, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); R.StartTurn(S); } A(S.hp == 35, "tumble every 4th " + S.hp);
        S = Play1(Fat(C(L("orc")), "heavysix"), (6, DF)); A(S.block == 9, "heavysix 9");
        S = One(C(L("orc")), "openguard"); S.turn = 0; R.StartTurn(S); A(S.block == 10, "openguard"); R.StartTurn(S); A(S.block == 0, "openguard first turn only");
        S = One(C(L("goblin")), "tempered"); S.cols[0][0].cd = 1; S.dice = D((1, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); R.StartTurn(S); A(S.block == 1, "tempered +1 " + S.block);
        S = One(C(L("goblin")), "stance"); S.dice = D((1, DF), (1, DF)); R.ResolvePlayer(S); R.ResolveEnemies(S); R.StartTurn(S); S.dice = D((4, 0)); A(R.PowerAt(S, 0).val == 8, "stance +4 " + R.PowerAt(S, 0).val);
        S = One(C(L("goblin"), L("orc")), "bastion"); S.cols[0][0].cd = 1; S.dice = D((5, DF)); R.ResolvePlayer(S); R.ResolveEnemies(S); R.StartTurn(S); S.dice = D((4, 1)); A(R.PowerAt(S, 1).val == 6, "bastion x1.5 after clean");
        S = One(C(L("goblin")), "overflowheal", "fang"); S.cols[0][0].hp = 1; Play1(S, (2, 0)); A(S.block == 1, "overflowheal fang 1 -> block " + S.block);
        S = One(C(L("orc")), "secondwind"); S.hp = 15; S.cols[0][0].cd = 1; S.dice = D((1, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(S.hp == 12, "secondwind 15-11+8 " + S.hp);
        S = One(C(L("goblin")), "pilgrim"); S.hp = 40; Play1(S, (2, DF), (2, DF)); A(S.hp == 42, "pilgrim");

        // 처치
        S = One(C(L("goblin")), "finisher"); Play1(S, (5, 0), (4, 0)); A(S.cols[0].Count == 0 && S.perfects == 0, "finisher kills <=4 not perfect");
        S = One(C(L("bat")), "exact"); S.hp = 40; Play1(S, (6, 0)); A(S.hp == 41 && S.perfects == 1, "exact perfect heal " + S.hp);
        S = One(C(L("bat")), "vampstaff"); S.hp = 40; Play1(S, (6, 0), (6, 0)); A(S.hp == 43, "vampstaff cap 3 " + S.hp);
        // 범용 유물 약화 (2026-12-26): 층당 상한·수치
        S = One(C(L("bat")), "vampstaff"); S.hp = 40; S.rv = S.rv ?? new Dictionary<string, int>(); S.rv["vampF#"] = 5; Play1(S, (6, 0), (6, 0)); A(S.hp == 41, "vampstaff floor cap 6 " + S.hp);
        S = One(C(L("bat")), "fang"); S.hp = 40; S.rv = S.rv ?? new Dictionary<string, int>(); S.rv["fang#"] = 3; Play1(S, (6, 0)); A(S.hp == 40, "fang floor cap 3 " + S.hp);
        S = One(C(L("bat")), "fang"); S.hp = 40; S.rv = S.rv ?? new Dictionary<string, int>(); S.rv["fang#"] = 2; Play1(S, (6, 0)); A(S.hp == 41, "fang under cap " + S.hp);
        S = Fat(C(L("orc")), "coil"); S.rv = S.rv ?? new Dictionary<string, int>(); S.rv["coil#"] = 2; S.dice = D((3, 0), (3, 0), (3, 0)); R.ResolvePlayer(S); A(S.charge == 0, "coil floor cap 2");
        S = One(C(L("orc")), "iron"); R.StartTurn(S); A(S.block == 2, "iron block 2 " + S.block);
        S = One(C(L("bat"), L("orc")), "bloodrage"); Play1(S, (6, 0), (6, 0), (4, 1)); A(Hp(S, 1) == 24 - 7, "bloodrage +3 right " + Hp(S, 1));
        S = One(C(L("bat"), L("bat"), L("bat"), L("orc")), "rerollbank"); Play1(S, (6, 0), (6, 1), (6, 2)); R.StartTurn(S); A(S.rerolls == R.MaxRerolls(S) + 1, "rerollbank 3 kills +1");
        S = One(C(L("bat"), L("bat"), L("orc")), "killstreak"); Play1(S, (6, 0), (6, 1)); R.StartTurn(S); S.dice = D((4, 2)); A(R.PowerAt(S, 2).val == 6, "killstreak 2 -> x1.5 " + R.PowerAt(S, 2).val);
        S = One(C(L("bat"), L("orc")), "momentum"); Play1(S, (6, 0)); R.StartTurn(S); S.dice = D((4, 1)); A(R.PowerAt(S, 1).val == 5, "momentum x1.25");
        S = Fat(C(L("orc")), "fame"); S.rv["fame"] = 2; S.dice = D((4, 0)); A(R.PowerAt(S, 0).val == 8, "fame +0.5x2");
        S = One(C(L("goblin")), "fame"); S.cols[0][0] = R.Mk("lich", 5, null); S.cols[0][0].hp = 3; Play1(S, (6, 0)); A(R.RV(S, "fame") == 1, "fame on boss kill");

        // 광역
        S = One(C(L("orc"), L("bat"), L("orc")), "firecracker"); Play1(S, (6, 1), (6, 1)); A(Hp(S, 0) == 21 && Hp(S, 2) == 21, "firecracker 3 sides " + Hp(S, 0));
        S = Fat(C(L("orc"), L("orc")), "thunderclock"); S.turn = 5; Play1(S, (1, T0)); A(Lost(S, 0) == 4 && Lost(S, 1) == 4, "thunderclock turn 5");
        S = Play1(Fat(C(L("orc"), L("orc")), "meteor"), (6, 0), (6, 1)); A(Lost(S, 0) == 16, "meteor 2 sixes -> 10 " + Lost(S, 0));
        S = Play1(Fat(C(L("orc"), L("orc")), "quake"), (3, 0), (3, 0), (3, 0)); A(Lost(S, 1) == 9 && Lost(S, 0) == 36, "quake sum 9 " + Lost(S, 1));
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "splash"), (6, 1), (6, 1)); A(Lost(S, 0) == 3 && Lost(S, 2) == 3, "splash 1/5");
        S = Fat(C(L("orc"), L("orc")), "nova"); Arm(S); S.block = 20; Play1(S, (1, T0)); A(Lost(S, 0) == 8, "nova half block cap 8 " + Lost(S, 0));
        S = Play1(Fat(C(L("orc"), L("orc")), "echo", "stormcloud"), (6, 0), (3, 1)); A(Lost(S, 1) == 3 + 5, "stormcloud +3 to echo " + Lost(S, 1));
        S = One(C(L("goblin")), "echo", "shock"); S.cols[0][0].cd = 1; S.dice = D((6, T0), (3, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(S.hp == 47, "shock -2 " + S.hp);

        // 리롤
        S = Fat(C(L("orc")), "freeroll"); S.rerolls = 2; S.dice = D((3, T0)); R.Reroll(S); A(S.rerolls == 2, "freeroll first free"); R.Reroll(S); A(S.rerolls == 1, "freeroll second costs");
        S = Fat(C(L("orc")), "allshake"); S.dice = D((4, 0)); S.rerolls = 0; S.rolled = 1; A(R.PowerAt(S, 0).val == 8, "allshake +4");
        S = Fat(C(L("orc")), "gambit"); S.dice = D((6, 0)); S.rolled = 3; A(R.PowerAt(S, 0).val == 8, "gambit x1.3");
        S = Fat(C(L("orc")), "rerollguard"); S.dice = D((6, 0)); S.rolled = 2; A(R.BonusBlock(S) == 4, "rerollguard");
        S = One(C(L("orc")), "rollsave"); S.dice = D((1, 0)); S.rerolls = 2; R.ResolvePlayer(S); R.StartTurn(S); A(S.rerolls == R.MaxRerolls(S) + 2, "rollsave +2");
        S = One(C(L("orc")), "deepbreath"); S.hp = 40; Play1(S, (1, 0)); A(S.hp == 42, "deepbreath");
        S = Play1(Fat(C(L("orc")), "jackpot"), (6, 0), (6, 0)); A(Lost(S) == 30, "jackpot +1 " + Lost(S));

        // 눈값
        S = Play1(Fat(C(L("orc")), "fiveglove"), (5, 0)); A(Lost(S) == 8, "fiveglove");
        S = Play1(Fat(C(L("orc")), "triangle"), (3, 0)); A(Lost(S) == 6, "triangle");
        S = Play1(Fat(C(L("orc")), "lowroad"), (1, 0), (3, 0)); A(Lost(S) == 6, "lowroad x1.5");
        S = Play1(Fat(C(L("orc")), "highroad"), (5, 0), (6, 0)); A(Lost(S) == 14, "highroad x1.3");
        S = Play1(Fat(C(L("orc")), "perfect10"), (4, 0), (6, 0)); A(Lost(S) == 20, "perfect10");
        S = Play1(Fat(C(L("orc"), L("orc")), "ascending"), (2, 0), (5, 1)); A(Lost(S, 0) == 3 && Lost(S, 1) == 7, "ascending x1.3");
        S = Play1(Fat(C(L("orc")), "dicecount"), (2, 0), (3, 0)); A(Lost(S) == 9, "dicecount +2 per die");

        // 스킬
        S = Fat(C(L("orc")), "overcharge"); S.charge = 1; S.dice = D((5, 0)); A(R.PowerAt(S, 0).val == 7, "overcharge x1.3"); R.ToggleFreeze(S); A(R.PowerAt(S, 0).val == 5, "overcharge off when spending");
        S = Fat(C(L("orc")), "spellecho"); Arm(S); S.dice = D((4, 0)); A(R.PowerAt(S, 0).val == 6, "spellecho preview"); R.ResolvePlayer(S); A(Lost(S) == 6, "spellecho x1.5");
        S = One(C(L("orc")), "spellward"); Arm(S); S.dice = D((1, T0)); A(R.BlockPreview(S) == 8, "spellward preview"); R.ResolvePlayer(S); A(S.block == 8, "spellward block");
        S = One(C(L("orc")), "meditate"); S.hp = 40; Arm(S); Play1(S, (1, T0)); A(S.hp == 42, "meditate");
        S = One(C(L("bat"), L("bat")), "refund"); Arm(S); Play1(S, (6, 0), (6, 1)); A(S.charge == 1, "refund charge back " + S.charge);
        S = R.NewGame(3); S.relics.Add("quickcharge"); S.charge = 0; R.StartStage(S); A(S.charge == 1, "quickcharge");

        // 템포
        S = One(C(L("goblin")), "alarm"); S.cols[0][0].hp = 99; S.cols[0][0].cd = 1; S.dice = D((4, 0)); A(R.PowerAt(S, 0).val == 6, "alarm x1.5");
        S = Fat(C(L("orc")), "blitz"); S.turn = 1; S.dice = D((4, 0)); A(R.PowerAt(S, 0).val == 6, "blitz"); S.turn = 2; A(R.PowerAt(S, 0).val == 4, "blitz first turn only");
        S = Fat(C(L("orc")), "latebloom"); S.turn = 5; S.dice = D((4, 0)); A(R.PowerAt(S, 0).val == 6, "latebloom");
        S = One(C(L("goblin")), "firstcontact"); int cd0 = S.cols[0][0].cd; Play1(S, (1, 0)); A(S.cols[0][0].cd == cd0 + 1, "firstcontact delay"); Play1(S, (1, 0)); A(S.cols[0][0].cd == cd0 + 1, "firstcontact once");
        S = One(C(L("goblin")), "firstcontact", "dazzle"); Play1(S, (1, 0)); A(Hp(S, 0) == 13 - 1 - 4, "dazzle 4 on delay " + Hp(S, 0));
        S = One(C(L("goblin"), L("orc")), "stall"); S.cols[0][0].cd = 1; S.dice = D((5, DF)); R.ResolvePlayer(S); int ocd = S.cols[1][0].cd; R.ResolveEnemies(S); A(S.cols[0][0].cd == 4 && S.cols[1][0].cd == ocd, "stall +1 " + S.cols[0][0].cd);

        // 성장
        S = R.NewGame(3); S.relics.AddRange(new[] { "strongbones", "training", "callus" }); int mx = S.max; R.NextStage(S); A(S.max == mx + 2 && R.RV(S, "training") == 1 && S.block >= 1, "clear growth");
        S = Fat(C(L("orc")), "collector", "iron"); S.dice = D((4, 0)); A(R.PowerAt(S, 0).val == 5, "collector 2 relics +1");
        S = Fat(C(L("orc")), "collector", "iron", "fang"); S.dice = D((4, 0)); A(R.PowerAt(S, 0).val == 5, "collector 3 relics +1");
        S = One(C(L("goblin"), L("orc")), "scars"); S.cols[0][0].cd = 1; S.dice = D((1, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); R.StartTurn(S); S.dice = D((4, 1)); A(R.PowerAt(S, 1).val == 5, "scars +1");

        // 대응
        S = One(C(L("rune")), "halfrune"); S.cols[0][0].rune = 5; Play1(S, (2, 0), (2, 0)); A(Hp(S, 0) == 16 - 3 && S.cols[0][0].rune == 5, "halfrune half, rune stays " + Hp(S, 0));
        S = Play1(Fat(C(L("skel")), "canopener"), (6, 0)); A(Lost(S) == 6, "canopener 9-3 " + Lost(S));
        S = Play1(Fat(C(L("shade")), "lightsout"), (2, 0), (2, 0), (2, 0)); A(Lost(S) == 9, "lightsout dodge half " + Lost(S));
        S = Play1(Fat(C(L("hexer")), "exorcist"), (4, 0)); A(Lost(S) == 6, "exorcist");
        S = Fat(C(L("orc")), "carver"); S.dice = D((4, 0)); S.dice[0].mark = new Mark { type = "forge", lv = 1 }; A(R.PowerAt(S, 0).val == 7, "carver x1.3 " + R.PowerAt(S, 0).val);

        // 주사위
        S = One(C(L("orc")), "sparedie"); S.hp = 20; R.StartTurn(S); A(S.dice.Count == R.Ch(S).dice + 1, "sparedie");
        S = One(C(L("orc")), "finaldie"); S.turn = 0; R.StartTurn(S); A(S.dice.Count == R.Ch(S).dice + 1, "finaldie first turn"); R.StartTurn(S); A(S.dice.Count == R.Ch(S).dice, "finaldie only first");

        // 모든 새 유물: 봇 몇 판 (예외 없음, 미리보기 = 결과)
        var ids = R.RELICS.Skip(79).Select(r => r.id).ToList(); int bad = 0;
        foreach (var id in ids)
        {
            StartRelic = id;
            try { for (int s = 1; s <= 3; s++) Play(s * 104729); }
            catch (Exception e) { bad++; Debug.LogError("RELIC180 " + id + " " + e.Message); }
        }
        StartRelic = null; A(bad == 0, "relic180 bot smoke " + bad);
        // 미리보기 = 결과: 무작위 판에서 Preview 피해와 실제 피해 대조
        int mis = 0; var rng = new System.Random(5);
        foreach (var id in ids)
            for (int k = 0; k < 6; k++)
            {
                var G = R.NewGame(1000 + k); G.relics.Add(id); G.relics.Add(R.RELICS[rng.Next(R.RELICS.Length)].id); R.StartStage(G);
                foreach (var d in G.dice) d.at = rng.Next(-2, G.cols.Count);
                var pv = R.Preview(G); var T = R.Clone(G); var ev2 = R.ResolvePlayer(T); var dealt = new int[G.cols.Count]; foreach (var e in ev2) if (e.k == "dmg" && e.b == 0 && e.c >= 0 && e.c < dealt.Length) dealt[e.c] += e.v;
                if (!dealt.SequenceEqual(pv.dealt)) { if (mis++ < 3) Debug.LogError("PREVIEW " + id + " " + string.Join(",", pv.dealt) + " vs " + string.Join(",", dealt)); }
            }
        A(mis == 0, "relic180 preview = result " + mis);
        Debug.Log("relics180 done, fails=" + (fails - f0));
    }
}
