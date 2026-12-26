// 막별 엘리트·보스 바리에이션 (사용자 2026-12-26 "12345 막 각각 엘리트랑 보스 바리에이션 짜줘").
// 층 표(balance.json stages)의 bosses = 그 층 후보 목록, boss = 기본(첫 후보). 런마다 시드로 하나를 고른다.
// 고르기는 vseed(새 런 시드에서만 나옴)의 해시라 전투·유물 난수 순서를 흔들지 않고, 같은 시드면 같은 바리에이션.
// 한 층 후보는 모두 같은 종류(엘리트끼리 / 보스끼리)여야 한다 (tools/bal.py validate).
using System;

namespace DiceKnight
{
    public partial class StageDef { public string[] bosses; }   // 후보 목록 (없으면 boss 하나)
    public partial class State { public int vseed; }

    public static partial class Rules
    {
        public static string[] BossCands(int stage)
        {
            if (stage < 0) return new string[0];
            var G = Stage(stage);
            if (!Endless(stage) && G.bosses != null && G.bosses.Length > 0) return G.bosses;
            return G.boss != null ? new[] { G.boss } : new string[0];
        }

        public static int VarIdx(State S, int stage)
        {
            var c = BossCands(stage); if (c.Length <= 1 || S == null) return 0;
            uint h = (uint)S.vseed * 2654435761u ^ (uint)(stage + 1) * 40503u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
            return (int)(h % (uint)c.Length);
        }

        // 이번 런 이 층의 보스·엘리트 id (없으면 null). S == null 이면 기본 후보
        public static string BossOf(State S, int stage) { var c = BossCands(stage); return c.Length == 0 ? null : c[VarIdx(S, stage)]; }
        public static string EliteOf(State S, int stage) { var b = BossOf(S, stage); return b != null && EliteFloor(stage) && MON[b].elite ? b : null; }
    }
}
