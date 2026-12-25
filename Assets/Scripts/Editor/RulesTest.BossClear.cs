// 보스 처치 = 층 클리어 (사용자 2026-12-23): 보스 층에서 보스가 쓰러지면 남은 몹·증원 없이 바로 끝, 남은 몹은 보상 없음. 엘리트 층·일반 몹 처치는 그대로
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void BossClearTests()
    {
        // 판: 가운데 보스/엘리트 + 다른 열에 오크 하나 + 증원 대기. 보스 열과 오크 열 앞 적을 한 방에 잡히게
        (State S, int bc, int oc) Setup(int st)
        {
            var S = R.NewGame(7); S.stage = st; R.StartStage(S); int bc = S.bossCol, oc = bc == 0 ? 1 : 0;
            foreach (var c in S.cols) if (c.Count > 0 && !c[0].Def.boss && !c[0].Def.elite) c.Clear();
            var o = R.Mk("orc", st, null); o.hp = 2; o.armor = 0; S.cols[oc].Add(o); S.cols[oc].Add(R.Mk("orc", st, null));
            S.reinf.Clear(); S.reinf.Add("orc"); S.reinf.Add("orc");
            var b = S.cols[bc][0]; b.hp = 3; b.armor = 0; b.shield = false; b.rune = 0; b.ban = 0;
            return (S, bc, oc);
        }
        // 보스 처치: 남은 몹·증원이 있어도 층 끝, 남은 몹 쇠조각·처치 없음
        {
            var (S, bc, oc) = Setup(5); A(R.MON[S.cols[bc][0].t].boss, "floor 6 has a boss");
            int k0 = S.kills, sk = S.scrapKill;
            S.dice = new List<Die> { new Die { v = 3, at = bc } }; R.ResolvePlayer(S);
            A(R.Cleared(S) && S.cols.All(c => c.Count == 0) && S.reinf.Count == 0, "boss kill clears floor with mobs + reinf left");
            A(S.kills == k0 + 1 && S.scrapKill == sk && S.scrapBoss == 0, "leftover mobs give no kills/scrap (scrap only from perfects) " + (S.kills - k0) + " " + (S.scrapKill - sk));
        }
        // 적 턴 처치 (가시 갑옷 반격): 보스가 공격하다 쓰러져도 층 끝
        {
            var (S, bc, oc) = Setup(5); var b = S.cols[bc][0]; b.cd = 1; b.mode = 0; b.sc = 0; S.relics.Add("thorns"); S.hp = S.max = 999;
            S.dice = new List<Die>(); R.ResolveEnemies(S);
            A(R.Cleared(S) && S.cols.All(c => c.Count == 0) && S.reinf.Count == 0, "thorns boss kill on enemy turn clears floor");
        }
        // 보스 층 일반 몹 처치: 그대로 진행
        {
            var (S, bc, oc) = Setup(5);
            S.dice = new List<Die> { new Die { v = 2, at = oc } }; R.ResolvePlayer(S);
            A(!R.Cleared(S) && S.cols[bc].Count == 1 && S.cols[oc].Count == 1 && S.reinf.Count == 2, "mob kill on boss floor does not clear");
        }
        // 엘리트 층: 엘리트를 잡아도 남은 몹·증원은 그대로
        {
            var (S, bc, oc) = Setup(2); A(R.MON[S.cols[bc][0].t].elite, "floor 3 has an elite");
            S.dice = new List<Die> { new Die { v = 3, at = bc } }; R.ResolvePlayer(S);
            A(S.cols[bc].Count == 0 && !R.Cleared(S) && S.cols[oc].Count == 2 && S.reinf.Count == 2, "elite kill does not wipe the floor");
        }
    }
}
