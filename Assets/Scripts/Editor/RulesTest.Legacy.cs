using System.Collections.Generic;
using R = DiceKnight.Rules;

// 단위 검사용 옛 몹 기본값 (2026-12-26 기본값을 1막 실제 값으로 바꾸기 전, 웹판 대조·옛 층 곡선 전제). 게임엔 안 쓴다
public static partial class RulesTest
{
    static readonly Dictionary<string, (int hp, int atk, int heal, int hp1)> LegacyBase = new Dictionary<string, (int, int, int, int)> {
        {"slime", (9, 3, 0, 0)},
        {"bat", (6, 2, 0, 0)},
        {"goblin", (13, 5, 0, 12)},
        {"imp", (5, 4, 0, 0)},
        {"skel", (14, 4, 0, 0)},
        {"rune", (16, 6, 0, 0)},
        {"split", (14, 3, 0, 0)},
        {"slimelet", (5, 2, 0, 0)},
        {"orc", (36, 11, 0, 0)},
        {"priest", (10, 0, 6, 0)},
        {"hexer", (11, 2, 0, 0)},
        {"warlock", (6, 2, 0, 0)},
        {"witch", (7, 2, 0, 0)},
        {"archer", (7, 3, 0, 0)},
        {"shade", (7, 5, 0, 0)},
        {"warden", (10, 3, 0, 0)},
        {"ghoul", (13, 4, 0, 0)},
        {"wraith", (5, 5, 0, 0)},
        {"jailer", (6, 3, 0, 0)},
        {"runeknight", (15, 7, 0, 0)},
        {"archmage", (120, 12, 0, 0)},
        {"blindking", (125, 12, 0, 0)},
        {"kg_shield", (12, 5, 0, 0)},
        {"kg_rune", (12, 5, 0, 0)},
        {"kg_shade", (9, 5, 0, 0)},
        {"kg_wraith", (9, 5, 0, 0)},
        {"kg_holy", (10, 5, 0, 0)},
        {"bomb", (8, 14, 0, 0)},
        {"thief", (9, 2, 0, 0)},
        {"brute", (18, 3, 0, 0)},
        {"paladin", (8, 4, 0, 0)},
        {"ironclad", (12, 5, 0, 0)},
        {"goldgob", (12, 0, 0, 0)},
        {"rat", (5, 2, 0, 0)},
        {"briar", (11, 4, 0, 0)},
        {"lich", (115, 7, 0, 0)},
        {"orc_chief", (44, 7, 0, 0)},
        {"iron_captain", (64, 7, 0, 0)},
        {"rune_lord", (62, 9, 0, 0)},
        {"clockwright", (12, 2, 0, 0)},
        {"keg", (10, 3, 0, 0)},
        {"watcher", (13, 4, 0, 0)},
        {"bulwark", (24, 3, 0, 0)},
        {"breaker", (15, 3, 0, 0)},
        {"oddeye", (15, 3, 0, 0)},
        {"mirror", (16, 3, 0, 0)},
        {"ambusher", (10, 4, 0, 0)},
        {"winder", (66, 8, 0, 0)},
        {"mirrorlord", (66, 5, 0, 0)},
        {"bellkeeper", (140, 8, 0, 0)},
        {"fate", (170, 9, 0, 0)},
        {"moss", (22, 4, 0, 0)},
        {"beetle", (16, 5, 0, 0)},
        {"vampbat", (12, 5, 0, 0)},
        {"drummer", (10, 0, 0, 0)},
        {"berserker", (30, 8, 0, 0)},
        {"revenant", (26, 8, 0, 0)},
        {"specter", (4, 7, 0, 0)},
        {"egg", (10, 0, 0, 0)},
        {"spider", (18, 8, 0, 0)},
        {"rift", (28, 0, 0, 0)},
        {"twin", (22, 7, 0, 0)},
        {"platebearer", (14, 5, 0, 0)},
        {"rammer", (30, 9, 0, 0)},
        {"bannerman", (12, 0, 0, 0)},
        {"mutemonk", (12, 3, 0, 0)} };

    // 옛 기본값 + 옛 1막 배수 1로 바꾸고, 되돌리는 함수를 돌려준다
    static System.Action UseLegacyBase()
    {
        var keep = new Dictionary<string, (int, int, int, int)>(); var l1 = (double[])R.Legacy1.Clone();
        foreach (var kv in LegacyBase) { if (!R.MON.TryGetValue(kv.Key, out var m)) continue; keep[kv.Key] = (m.hp, m.atk, m.heal, m.hp1); (m.hp, m.atk, m.heal, m.hp1) = kv.Value; }
        for (int i = 0; i < R.Legacy1.Length; i++) R.Legacy1[i] = 1;
        return () => { foreach (var kv in keep) { var m = R.MON[kv.Key]; (m.hp, m.atk, m.heal, m.hp1) = kv.Value; } for (int i = 0; i < l1.Length; i++) R.Legacy1[i] = l1[i]; };
    }
}
