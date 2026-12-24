// 실시간 밸런스 (밸런스 랩, 사용자 2026-12-24 "플레이하면서 실시간 밸런스 수정, 팀원들이랑 같이"):
// 웹 페이지가 "키=값" 줄들을 보내면 Rules 의 표 값을 그 자리에서 바꾼다. 키는 balance.json 경로와 같다 (tools/bal.py live_lines 가 대입 코드를 만든다).
//   place.orc.colMax=2 · place.orc.lane=far · place.orc.clear=1 · inject.dark.floors=0,0,1,1,2,0
//   curve.Act3Hp=0.6 · shop.RelicPrice=20,32,48 · shop.RelicPrice[1]=30 · mon.orc.hp=40 · stage.3.pool=bat,goblin · stage.3.boss= · char.knight.hp=25
// 몬스터 값은 새로 나오는 몹부터 (이미 판 위에 선 몹의 체력·공격은 그대로, 기믹 플래그는 MonDef 를 바로 읽어 곧장 바뀐다).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DiceKnight
{
    public static partial class Rules
    {
        /// 바뀐 키 수. 모르거나 값이 틀린 키는 bad 에 담는다
        public static int LiveApply(string text, List<string> bad = null)
        {
            int n = 0;
            if (string.IsNullOrEmpty(text)) return 0;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) { bad?.Add(line); continue; }
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                bool ok;
                try { ok = LiveSetGen(k, v); } catch (Exception) { ok = false; }
                if (ok) n++; else bad?.Add(k);
            }
            if (n > 0) LiveVersion++;
            return n;
        }
        // "이 층 다시" (사용자 2026-12-24 "플레이중인 층 수정해서 체력이나 스킬이나 유물 상태 그대로 다시 수정된층부터 플레이 가능하게"):
        // StartStage 가 몹을 뽑기 직전의 런 상태를 복사해 둔다. 다시 하면 그 복사본으로 고친 표 값에 맞춰 몹을 새로 뽑는다 (같은 시드라 표가 같으면 같은 판)
        public static bool LiveKeep;   // LiveBalance 가 켠다 (봇·테스트는 끔 = 복사 안 함)
        static State liveEntry;
        static void LiveMark(State S)
        {
            if (!LiveKeep) return;
            if (S.reinf == null) S.reinf = new List<string>();   // 첫 층은 아직 없다 (StartStage 가 바로 새로 만든다)
            liveEntry = LiveCopy(S);
        }
        static State LiveCopy(State s)
        {
            var t = Clone(s);
            t.marks = s.marks?.Select(a => a?.Select(m => m == null ? null : new Mark { type = m.type, lv = m.lv }).ToArray()).ToArray();
            t.rust = s.rust?.ToArray();
            return t;
        }
        /// 지금 층을 처음부터. keepNow = 지금 체력·스킬 충전·유물을 그대로 가져감, 아니면 층에 들어올 때 상태. 기록이 없으면 null
        public static State LiveRestart(State now, bool keepNow)
        {
            if (liveEntry == null || now == null || liveEntry.stage != now.stage || liveEntry.endless != now.endless) return null;
            var T = LiveCopy(liveEntry);
            if (keepNow) { T.hp = now.hp; T.max = now.max; T.charge = now.charge; T.relics = new List<string>(now.relics); T.boons = new List<string>(now.boons); T.tossed = new List<string>(now.tossed); }
            StartStage(T);
            return T;
        }

        /// 실시간으로 몇 번 바뀌었나 (화면이 다시 그릴지 볼 때)
        public static int LiveVersion;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static int LI(string v) => (int)Math.Round(double.Parse(v, NumberStyles.Float, Inv));
        static double LD(string v) => double.Parse(v, NumberStyles.Float, Inv);
        static bool LB(string v) => v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
        static string LStr(string v) => v.Length == 0 || v == "null" ? null : v;
        static string[] LSA(string v) => v.Length == 0 || v == "null" ? (v.Length == 0 ? new string[0] : null) : Array.ConvertAll(v.Split(','), s => s.Trim());
        static int LI0(string v) => v.Length == 0 ? 0 : LI(v);   // 배치 규칙: 빈 값 = 제한 없음
        static string[] LSA0(string v) => v.Length == 0 ? null : Array.ConvertAll(v.Split(','), s => s.Trim());
        static int[] LIA(string v) => v.Length == 0 ? new int[0] : Array.ConvertAll(v.Split(','), s => LI(s.Trim()));
        static uint LHex(string v) => v.StartsWith("0x") || v.StartsWith("0X") ? uint.Parse(v.Substring(2), NumberStyles.HexNumber, Inv) : uint.Parse(v, Inv);
        // 배열은 길이를 그대로 두고 앞에서부터 채운다 (readonly 배열이라 바꿔 끼울 수 없다)
        static void LArr<T>(T[] a, string v, Func<string, T> f)
        {
            var p = v.Split(',');
            if (p.Length != a.Length) throw new FormatException("길이 " + a.Length + " 이어야 함");
            for (int i = 0; i < a.Length; i++) a[i] = f(p[i].Trim());
        }
    }
}
