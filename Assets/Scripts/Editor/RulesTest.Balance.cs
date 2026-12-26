// 밸런스 표 검사 (balance/balance.json ↔ Core/Balance.g.cs). 표를 고치면 python tools/bal.py gen 으로 Balance.g.cs 를 다시 만든다
// 덤으로 balance/effective.tsv 를 쓴다: 층마다 실제 몬스터 체력·공격 (Rules.Mk). 밸런스 계산기(dk.py verify)가 자기 계산과 대조한다
using System.IO;
using System.Linq;
using System.Text;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    public static string BalanceHashOnDisk()
    {
        var path = Path.Combine(Directory.GetCurrentDirectory(), "balance", "balance.json");
        if (!File.Exists(path)) return null;
        var bytes = File.ReadAllBytes(path).Where(b => b != 13).ToArray();   // Windows 줄바꿈(\r)은 빼고 잰다
        using (var sha = System.Security.Cryptography.SHA256.Create()) return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2")));
    }

    static void BalanceTable()
    {
        var h = BalanceHashOnDisk();
        A(h != null, "balance/balance.json 없음");
        A(h == null || h == R.BalanceHash, "balance.json 이 Balance.g.cs 와 다르다 → python tools/bal.py gen (" + h + " vs " + R.BalanceHash + ")");
        A(R.STAGES.Length == 18, "층 18개 " + R.STAGES.Length);
        for (int s = 0; s < R.STAGES.Length; s++)
        {
            var st = R.STAGES[s];
            foreach (var p in st.pool) A(R.MON.ContainsKey(p) && !R.MON[p].boss && R.MON[p].cost > 0, (s + 1) + "층 풀 " + p);
            if (st.boss != null) A(R.MON.ContainsKey(st.boss) && (R.MON[st.boss].boss || R.MON[st.boss].elite), (s + 1) + "층 보스 " + st.boss);
            A(st.every >= 1 && (st.wide == 0 || st.wide <= st.cols), (s + 1) + "층 every/wide");
        }
        foreach (var m in R.MON.Values) { if (m.split != null) A(R.MON.ContainsKey(m.split), m.id + " split"); if (m.summon != null) A(R.MON.ContainsKey(m.summon), m.id + " summon"); }
        foreach (var b in R.EndlessBoss) A(R.MON.ContainsKey(b) && R.MON[b].boss, "무한 보스 " + b);
        // 층별 실제 수치 (1~18층 + 무한 1~6웨이브)
        var sb = new StringBuilder("id\tfloor\thp\tatk\theal\n");
        foreach (var id in R.MON.Keys)
            for (int s = 0; s < R.STAGES.Length + 6; s++)
            {
                var m = R.Mk(id, s, null);
                sb.Append(id).Append('\t').Append(s + 1).Append('\t').Append(m.hp).Append('\t').Append(m.atk).Append('\t').Append(m.heal).Append('\n');
            }
        try { File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "balance", "effective.tsv"), sb.ToString()); } catch (IOException) { }
    }
}
