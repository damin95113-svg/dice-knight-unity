// 막별 엘리트·보스 바리에이션 (사용자 2026-12-26, Core/Variants.cs): 층 후보 중 런마다 시드로 하나
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    // 옛 단위 검사(웹판 대조 등)는 기본 후보 전제: 그동안 후보 목록을 비운다
    static string[][] VarOff() { var k = R.STAGES.Select(g => g.bosses).ToArray(); foreach (var g in R.STAGES) g.bosses = null; return k; }
    static void VarBack(string[][] k) { for (int i = 0; i < k.Length; i++) R.STAGES[i].bosses = k[i]; }

    static void VariantTests()
    {
        int[] st = { 2, 5, 8, 11, 14, 17, 20, 23, 26, 29 };   // 4·5막(21·24·27·30층)도 같은 구조
        foreach (var s in st)
        {
            var c = R.BossCands(s); A(c.Length >= 2 && c[0] == R.STAGES[s].boss, "variant cands " + s);
            A(c.All(x => R.MON[x].elite == R.MON[c[0]].elite && (R.MON[x].elite || R.MON[x].boss)), "variant kind " + s);
            var seen = new HashSet<string>();
            for (int seed = 1; seed <= 60; seed++) { var S = R.NewGame(seed); var b = R.BossOf(S, s); seen.Add(b); A(b == R.BossOf(R.NewGame(seed), s), "variant same seed " + s); }
            A(seen.Count == c.Length, "variant all picked " + s + " " + string.Join(",", seen));
            if (R.MON[c[0]].elite) A(seen.All(x => true) && R.EliteFloor(s), "elite floor stays " + s);
        }
        // 전투에 실제로 그 후보가 선다 + 엘리트 대사 id 도 같은 후보
        for (int seed = 1; seed <= 12; seed++)
            foreach (var s in st)
            {
                var S = R.NewGame(seed); S.stage = s; R.StartStage(S); var want = R.BossOf(S, s);
                A(S.bossCol >= 0 && S.cols[S.bossCol].Count >= 1 && S.cols[S.bossCol][0].t == want, "variant on board " + s + " " + want);
                A(R.MON[want].elite ? R.EliteOf(S, s) == want : R.EliteOf(S, s) == null, "variant EliteOf " + s);
            }
        // 다른 층(후보 없는 층·무한)은 그대로
        A(R.BossOf(R.NewGame(3), 0) == null && R.BossOf(R.NewGame(3), 35) == R.Stage(35).boss, "variant others");
        // 물약 값은 막마다 오르지 않는다 (사용자 2026-12-26)
        { var P = R.NewGame(16, R.RunLoadout("knight")); var pot = new ShopItem { kind = "potion" }; for (int a = 0; a < 5; a++) { P.stage = a * 6 + 1; A(R.Price(P, pot) == R.PotionPrice, "potion flat " + a); } }
        Variant45Tests();
        System.Console.WriteLine("variants done, fails=" + fails);
    }

    // 4·5막 바리에이션 (21층 감시탑장·화약 대장, 24층 균열의 군주, 27층 파쇄 대장·성좌의 방패지기, 30층 쌍둥이 별)
    static void Variant45Tests()
    {
        // 감시탑장: 리롤마다 대기 −1, 엘리트는 WardenFloor 밑으로는 안 내려간다
        { var S = One(C(L("watch_warden"))); var m = S.cols[0][0]; m.cd = 4; S.rerolls = 5; S.dice = D((1, T0), (2, T0)); int a0 = m.atk; A(R.Badge45(m) == "감시", "warden badge");
          R.Reroll(S); A(m.cd == 3, "warden cd -1 on reroll " + m.cd); R.Reroll(S); R.Reroll(S); R.Reroll(S); A(m.cd == R.WardenFloor, "warden never under the floor " + m.cd);
          A(m.atk == a0 + 4 * R.WardenGrow && R.Badge45(m) == "감시 +" + 4 * R.WardenGrow, "each reroll adds to the warden's next strike: " + m.atk + " " + R.Badge45(m));
          m.cd = 1; S.block = 0; int h = S.hp; R.ResolveEnemies(S); A(h - S.hp == a0 + 4 * R.WardenGrow && m.atk == a0 && m.g1 == 0, "the stored strike lands once, then resets: " + (h - S.hp) + " atk " + m.atk);
          S.rerolls = 20; for (int i = 0; i < 12; i++) { S.dice = D((1, T0), (2, T0)); R.Reroll(S); } A(m.atk == a0 + R.WardenGrowMax, "the stored strike is capped at +" + R.WardenGrowMax + ": " + m.atk);
          var S2 = One(C(L("watcher"))); var w = S2.cols[0][0]; int wa = w.atk; S2.rerolls = 2; S2.dice = D((1, T0)); R.Reroll(S2); A(w.atk == wa, "the plain watcher does not grow"); }
        // 화약 대장: 껍질(tough) 미만은 튕기고, 화약 고블린 폭발은 껍질을 뚫는다. 행동할 때마다 옆에 화약 고블린 (최대 2)
        { A(R.KegBlastOf() >= R.MON["powder_chief"].tough, "keg blast gets through the chief's shell");
          var S = One(C(L("keg"), L("powder_chief"), L())); S.bossCol = 1; var m = S.cols[1][0]; m.hp = m.max = 300; m.cd = 9; S.dice = D((3, 1)); R.ResolvePlayer(S); A(m.hp == 300, "small hit bounces off the chief " + m.hp);
          var k = S.cols[0][0]; k.hp = 4; S.dice = D((4, 0)); R.ResolvePlayer(S); A(m.hp == 300 - R.KegBlastOf(), "keg blast hurts the chief " + m.hp);
          m.cd = 1; S.block = 99; R.ResolveEnemies(S); m.cd = 1; S.block = 99; R.ResolveEnemies(S); m.cd = 1; S.block = 99; R.ResolveEnemies(S);
          int kegs = S.cols.Sum(c => c.Count(x => x.t == "keg")); A(kegs == 2 && S.cols[0].Concat(S.cols[2]).Count(x => x.t == "keg") == 2, "the chief keeps two kegs next to itself " + kegs); }
        // 균열의 군주: 첫 적 턴 끝에 작은 균열, 살아 있으면 증원이 빨라지고, 닫으면 군주 대기 +RiftStagger, RiftReopen턴 뒤 다시 연다
        { var S = One(C(L(), L(), L("rift_lord"), L(), L())); S.bossCol = 2; var m = S.cols[2][0]; m.cd = 9; A(!R.PortalOn(S), "no fissure yet"); R.ResolveEnemies(S);
          int fc = S.cols.FindIndex(c => c.Any(x => x.t == "fissure")); A(fc >= 0 && fc != 2 && R.PortalOn(S) && S.cols[fc][0].atk == 0, "the lord opens a fissure " + fc);
          if (fc >= 0) { var f = S.cols[fc][0]; f.hp = 6; int cd0 = m.cd; S.dice = D((6, fc)); R.ResolvePlayer(S); A(!R.PortalOn(S) && m.cd == cd0 + R.RiftStagger && m.g1 == R.RiftReopen, "closing the fissure staggers the lord: cd " + m.cd);
            m.hp = m.max = 500; S.dice = D((6, 2)); R.ResolvePlayer(S); A(m.hp == 494 && R.Badge45(m) == "틈!", "fissure closed: the lord takes full damage " + m.hp);
            for (int i = 1; i < R.RiftReopen; i++) { R.ResolveEnemies(S); A(!R.PortalOn(S), "fissure stays closed " + i); }
            R.ResolveEnemies(S); A(R.PortalOn(S), "the fissure reopens after " + R.RiftReopen + " turns");
            int h0 = m.hp; S.dice = D((6, 2)); R.ResolvePlayer(S); A(h0 - m.hp == 3 && R.Badge45(m) == "보호 ½", "fissure open: the lord takes half " + (h0 - m.hp)); } }
        { var S = One(C(L(), L("skel"), L("skel"), L("rift_lord"), L("skel"), L())); S.stage = 23; S.bossCol = 3; int fc = R.SlotFor(S, "fissure", false); A(fc == 0 || fc == 5, "the fissure opens in an empty edge column " + fc); }
        // 파쇄 대장: 공격 턴에 방어칸 가장 낮은 주사위가 빠진다 (파쇄병 기믹 그대로)
        { var S = One(C(L("crusher"))); var m = S.cols[0][0]; m.cd = 1; S.dice = D((2, DF), (5, DF)); R.ResolvePlayer(S); A(R.BreakerNext(S), "crusher shows as a breaker");
          var ev = R.ResolveEnemies(S); A(ev.Any(e => e.k == "crush" && e.v == 2), "crusher crushes the lowest defense die"); A(R.Badge45(m) == "파쇄", "crusher badge"); }
        // 성좌의 방패지기: 겹방패 2, 공격할 때마다 한 겹 다시
        { var S = One(C(L("plate_warden"))); var m = S.cols[0][0]; m.hp = m.max = 200; m.cd = 9;
          S.dice = D((6, 0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(R.Plates(m) == 1 && m.hp == 200, "first hit strips a plate " + R.Plates(m));
          S.dice = D((6, 0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(R.Plates(m) == 0 && m.hp == 200, "second hit strips the last plate");
          S.dice = D((6, 0)); R.ResolvePlayer(S); A(m.hp == 194, "open: damage goes in " + m.hp); m.cd = 1; S.block = 99; R.ResolveEnemies(S); A(R.Plates(m) == 1, "a plate comes back when it attacks " + R.Plates(m));
          S.dice = D((6, 0)); R.ResolvePlayer(S); m.cd = 9; R.ResolveEnemies(S); S.dice = D((6, 0)); R.ResolvePlayer(S); A(m.hp == 188, "strip turn, then an open turn " + m.hp); }
        // 쌍둥이 별: 두 몸, 홀짝 반대, 한 턴씩 번갈아. 한쪽만 잡으면 절반 체력으로 맨 앞에 다시, 둘 다 잡으면 끝
        { var keep = R.STAGES[29].bosses; R.STAGES[29].bosses = new[] { "twin_star" };
          var S = R.NewGame(5); S.stage = 29; S.hp = S.max = 9999; R.StartStage(S); int bc = S.bossCol; var a = S.cols[bc - 1][0]; var b = S.cols[bc][0];
          A(a.t == "twin_star" && b.t == "twin_star" && a.noScrap && !b.noScrap, "two bodies, one reward");
          A(R.Parity(a) == 0 && R.Parity(b) == 1 && a.cd == 2 && b.cd == 3 && a.every == 2 && b.every == 3, "twins start on opposite parity, one on a 2-beat and one on a 3-beat: cd " + a.cd + "/" + b.cd);
          var loss = new List<int>(); for (int i = 0; i < 6; i++) { S.block = 0; int h = S.hp; R.ResolveEnemies(S); loss.Add(h - S.hp); }
          A(loss.SequenceEqual(new[] { 0, a.atk, a.atk, a.atk, 0, a.atk * 2 }), "2-beat and 3-beat: they strike together on turn 6: " + string.Join(",", loss));
          int sb = S.scrapBoss; a.hp = 1; S.dice = D((R.Parity(a) == 0 ? 1 : 2, bc - 1)); R.ResolvePlayer(S); A(S.cols[bc - 1].Count == 0 && S.scrapBoss == sb && !R.Cleared(S), "one twin down, no reward for the second body");
          R.ResolveEnemies(S); var all = S.cols.SelectMany(c => c).Where(x => x.t == "twin_star").ToList(); var n = all.FirstOrDefault(x => x != b);
          A(all.Count == 2 && n != null && n.hp == n.max / 2 && n.noScrap && R.Parity(n) != R.Parity(b) && n.every != b.every && n.cd == 1 && S.cols.Any(c => c.Count > 0 && c[0] == n), "the fallen twin stands back up at half, opposite to its mate");
          if (n != null) { int nc = S.cols.FindIndex(c => c.Contains(n)); n.hp = 1; b.hp = 1; S.dice = D((R.Parity(n) == 0 ? 1 : 2, nc), (R.Parity(b) == 0 ? 1 : 2, bc)); R.ResolvePlayer(S); A(R.Cleared(S) && S.scrapBoss > sb, "both twins in one turn ends the fight"); }
          R.STAGES[29].bosses = keep; }
        // 새 후보로 층을 끝까지 (쓰러지지 않는 체력, 난이도 아님): 규칙이 진행을 막지 않는다
        foreach (var (st, id) in new[] { (20, "watch_warden"), (20, "powder_chief"), (23, "rift_lord"), (26, "crusher"), (26, "plate_warden"), (29, "twin_star") })
        {
            var keep = R.STAGES[st].bosses; R.STAGES[st].bosses = new[] { id };
            var S = R.NewGame(4242 + st, new Loadout { faces = new[] { 6, 6, 6 } }); S.stage = st; S.hp = S.max = 99999; S.boons.Add("boon_die"); S.boons.Add("boon_die"); R.StartStage(S); int g = 0;
            A(S.cols[S.bossCol][0].t == id, "forced variant on board " + id);
            for (; g < 400; g++) { HitHard(S); R.ResolvePlayer(S); if (!R.Cleared(S)) R.ResolveEnemies(S); if (R.Cleared(S)) break; R.StartTurn(S); }
            A(R.Cleared(S), "variant floor " + (st + 1) + " " + id + " can be cleared (" + g + "t): " + string.Join(" | ", S.cols.Select(c => string.Join(",", c.Select(m => m.t + ":" + m.hp)))));
            System.Console.WriteLine("variant soak " + (st + 1) + "F " + id + " " + (g + 1) + "t");
            R.STAGES[st].bosses = keep;
        }
    }
}
