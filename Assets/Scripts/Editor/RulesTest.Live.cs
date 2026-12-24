// 실시간 밸런스 (Core/Live.cs, 밸런스 랩): 키=값 줄이 표 값을 바꾸고, 원래 값으로 되돌리면 그대로 돌아온다
using System.Collections.Generic;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void LiveTests()
    {
        var bad = new List<string>();
        int orc = R.MON["orc"].hp, b3 = R.STAGES[2].budget; var pool3 = R.STAGES[2].pool; var rp = (int[])R.RelicPrice.Clone(); double a3 = R.Act3Hp, hb = R.HpBase; int kh = R.ScrapBoss;
        var dark = R.INJECT[0].floors; bool hadOrcRule = R.PLACE.ContainsKey("orc"); int orcCol = R.Place("orc").colMax;
        try
        {
            int n = R.LiveApply("mon.orc.hp=41\nstage.3.budget=31\nstage.3.pool=bat, rat\nshop.RelicPrice=1,2,3\nshop.RelicPrice[1]=9\ncurve.Act3Hp=0.7\ncurve.HpBase=1.4\nscrap.ScrapBoss=30\n"
                + "place.orc.colMax=2\nplace.orc.lane=far\nplace.moss.clear=1\ninject.dark.floors=0,0,0,1,1,0\nchar.knight.hp=25\nmon.orc.rune=true\n# 주석\nnope.x=1\nmon.orc.zz=1\ncurve.ActHpX=1,2", bad);
            A(n == 14, "live applied 14 " + n);
            A(bad.Count == 3 && bad.Contains("nope.x") && bad.Contains("mon.orc.zz") && bad.Contains("curve.ActHpX"), "live bad keys " + string.Join(",", bad));
            A(R.MON["orc"].hp == 41 && R.MON["orc"].rune && R.STAGES[2].budget == 31 && R.STAGES[2].pool.Length == 2 && R.STAGES[2].pool[1] == "rat", "live mon/stage");
            A(R.RelicPrice[0] == 1 && R.RelicPrice[1] == 9 && R.Act3Hp == .7 && R.HpBase == 1.4 && R.ScrapBoss == 30, "live consts");
            A(R.Place("orc").colMax == 2 && R.Place("orc").lane == "far" && !R.PLACE.ContainsKey("moss") && R.INJECT[0].floors[3] == 1 && R.CHARS["knight"].hp == 25, "live place/inject/char");
            A(R.Mk("orc", 0, R.NewGame(1, new Loadout())).max != 0, "live spawn ok");
        }
        finally
        {
            R.LiveApply("mon.orc.hp=" + orc + "\nmon.orc.rune=false\nstage.3.budget=" + b3 + "\nstage.3.pool=" + string.Join(",", pool3) + "\nshop.RelicPrice=" + string.Join(",", rp)
                + "\ncurve.Act3Hp=" + a3.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\ncurve.HpBase=" + hb.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\nscrap.ScrapBoss=" + kh
                + "\ninject.dark.floors=" + string.Join(",", dark) + "\nchar.knight.hp=20");
            if (!hadOrcRule) R.PLACE.Remove("orc"); else { R.LiveApply("place.orc.colMax=" + orcCol + "\nplace.orc.lane="); }
            R.LiveApply("place.moss.colMax=1");
        }
        A(R.MON["orc"].hp == orc && R.RelicPrice[1] == rp[1] && R.Place("moss").colMax == 1 && R.Place("orc").lane == null, "live restore");
        // 이 층 다시: 층 시작 상태로 같은 판, 표를 바꾸면 그 값으로 다시 뽑고, keepNow 는 지금 체력·충전·유물을 가져간다
        R.LiveKeep = true;
        try
        {
            var S = R.NewGame(7, new Loadout()); string Board(State x) => string.Join(",", x.cols.ConvertAll(c => string.Join("+", c.ConvertAll(m => m.t))));
            string b0 = Board(S); int hp0 = S.hp, st = S.stage;
            S.hp -= 5; S.charge = 1; S.kills += 3; S.cols[0].Clear(); S.relics.Add("fourth");
            var T = R.LiveRestart(S, false);
            A(T != null && T.stage == st && T.hp == hp0 && T.kills == 0 && Board(T) == b0 && !T.relics.Contains("fourth"), "live restart = floor start " + (T == null ? "null" : Board(T) + " vs " + b0));
            var U = R.LiveRestart(S, true);
            A(U != null && U.hp == hp0 - 5 && U.charge == 1 && U.relics.Contains("fourth") && U.kills == 0, "live restart keepNow");
            int bud = R.STAGES[0].budget; R.LiveApply("stage.1.budget=" + (bud + 20));
            var V = R.LiveRestart(S, false); int n0 = 0, n1 = 0; foreach (var c in T.cols) n0 += c.Count; n0 += T.reinf.Count; foreach (var c in V.cols) n1 += c.Count; n1 += V.reinf.Count;
            R.LiveApply("stage.1.budget=" + bud);
            A(n1 > n0, "live restart uses new table " + n0 + "→" + n1);
            R.NextStage(V); A(R.LiveRestart(S, false) == null, "live restart other floor = null");
        }
        finally { R.LiveKeep = false; }
        Debug.Log("live done, fails=" + fails);
    }
}
