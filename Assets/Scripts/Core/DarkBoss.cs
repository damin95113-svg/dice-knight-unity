// 흑마법 주문서: 3막 엘리트(15층)·최종 보스(18층) (사용자 2026-12-26 "최종보스 패턴, 3막 엘리트 보스 패턴을 흑마법을 자유자재로 부리는 얘들로 패턴 독특하게 짜줘. 기존에 있던 시스템 활용해서. 보스 HP는 인게임 중앙 위쪽에 뜨고 123페이즈 나눠줘.")
// Fable 설계. 기존 흑마법 장치(저주·잠금·방어칸 사슬·봉인·무딤·침묵·금지 눈·천상 보호막·소환)를 표의 주문 문자열로 엮는다.
//
// MonDef.spells: "|" 페이즈 나눔 · "," 돌아가며 · "+" 한 번에 여럿 · "X>" 그 페이즈 들어갈 때(1페이즈는 층 시작) 한 번
//   hex 저주 · bind 잠금 · chain 방어칸 사슬 · seal 봉인 · dull 무딤 · mute 침묵 · ban 금지 눈 · ward 보호막
//   call:id:max 소환(판에 max까지) · kcall 왕의 특수 몹 · raise:id 옆 열 맨 앞에 묶인 영혼(살아 있으면 건너뜀) · doom:N 파멸 영창
// 규칙
//  · 행동 = 공격 + 주문 하나. 머리 위에 다음 주문이 보인다.
//  · 봉인·무딤·침묵은 그 시전자의 다음 주문까지만 (죽거나 페이즈가 바뀌어도 풀린다).
//  · 영창(doom:N): 앞 주문 뒤 공격 숫자가 N으로 바뀐다. 그동안 최대 체력의 focus% 만큼 때리면 끊긴다(보통 공격).
//  · soul: 흑마법 몹(봉인·무딤 계열)이 하나라도 살아 있으면 피해 절반.
//  · 페이즈: 체력 2/3·1/3 관문 (한 턴에 다음 페이즈 밑으로는 안 깎인다, Late.Gate). 적 턴 끝에 바뀌고, 바뀌면 자기 저주를 거두고 2턴 숨 고른다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class MonDef { public string spells; public int focus, atkP2, atkP3, everyP2, everyP3; public bool soul; }
    public partial class Mon { public int dph, dsp, dfoc, daura, dbase; public bool dchan; }   // 페이즈(0~) · 다음 주문 번호 · 영창 중 받은 피해 · 건 저주 비트(1 봉인 2 무딤 4 침묵) · 페이즈 공격 · 영창 중

    public static partial class Rules
    {
        class Book { public string[][][] rot; public string[][] entry; }
        static readonly Dictionary<string, Book> books = new Dictionary<string, Book>();
        static Book BookOf(MonDef T)
        {
            if (T.spells == null) return null;
            if (books.TryGetValue(T.spells, out var b)) return b;
            var ph = T.spells.Split('|'); b = new Book { rot = new string[ph.Length][][], entry = new string[ph.Length][] };
            for (int i = 0; i < ph.Length; i++)
            {
                var s = ph[i]; int g = s.IndexOf('>');
                if (g >= 0) { b.entry[i] = s.Substring(0, g).Split('+'); s = s.Substring(g + 1); }
                b.rot[i] = s.Split(',').Where(x => x.Length > 0).Select(x => x.Split('+')).ToArray();
            }
            books[T.spells] = b; return b;
        }

        public static int BossPhases(MonDef T) { var b = BookOf(T); return b == null ? 1 : b.rot.Length; }
        public static int BossPhase(Mon m) => MON[m.t].spells == null ? 1 : m.dph + 1;
        static int FocusNeed(Mon m) => Math.Max(1, m.max * MON[m.t].focus / 100);
        static string[] NextSpell(Mon m) { var b = BookOf(MON[m.t]); if (b == null) return null; var r = b.rot[Math.Min(m.dph, b.rot.Length - 1)]; return r.Length == 0 ? null : r[m.dsp % r.Length]; }
        static int DoomOf(string[] g) { if (g == null || g.Length != 1 || !g[0].StartsWith("doom:")) return 0; return int.Parse(g[0].Substring(5)); }
        public static int DoomMax(MonDef T) { var b = BookOf(T); if (b == null) return 0; int x = 0; foreach (var r in b.rot) foreach (var g in r) x = Math.Max(x, DoomOf(g)); return x; }

        // 봉인·무딤 (Rules.Jinx 가 같이 본다)
        public static bool SpellAura(Mon m, string j) => (m.daura & (j == "seal" ? 1 : 2)) != 0;
        public static bool SpellMuting(State S) => S.cols.Any(col => col.Any(m => (m.daura & 4) != 0));
        static bool AnyJinxMob(State S) => S.cols.Any(col => col.Any(m => MON[m.t].jinx != null));

        static string MutePick(State S) { for (int i = S.relics.Count - 1; i >= 0; i--) { var id = S.relics[i]; if (id != S.mute && !MuteImmune.Contains(id) && UNIQUE.All(u => u.id != id) && RELICS.Any(x => x.id == id)) return id; } return null; }

        static void DropAura(State S, Mon m) { if ((m.daura & 4) != 0 && !S.cols.Any(col => col.Any(x => x != m && (x.daura & 4) != 0 || MON[x.t].silence))) S.mute = null; m.daura = 0; }

        // 주문 한 묶음을 건다 (c = 시전자 열)
        static void Cast(State S, int c, Mon m, string[] g, List<Ev> ev)
        {
            if (g == null) return;
            foreach (var s in g)
            {
                var p = s.Split(':');
                switch (p[0])
                {
                    case "hex": S.curse = Math.Min(S.curse + 1, 2); ev.Add(new Ev { k = "hex", c = c }); break;
                    case "bind": S.bind = true; ev.Add(new Ev { k = "bind", c = c }); break;
                    case "chain": S.defLock = true; ev.Add(new Ev { k = "chain", c = c }); break;
                    case "seal": m.daura |= 1; ev.Add(new Ev { k = "page", c = c, v = 0 }); break;
                    case "dull": m.daura |= 2; ev.Add(new Ev { k = "page", c = c, v = 1 }); break;
                    case "mute": { var id = MutePick(S); if (id == null) break; S.mute = id; m.daura |= 4; ev.Add(new Ev { k = "pop", c = c, t = "침묵: " + Relic(id).name, b = 3 }); break; }
                    case "ban": m.ban = RuneRoll(S); ev.Add(new Ev { k = "pop", c = c, t = "금지 눈 " + m.ban, b = 3 }); break;
                    case "ward": m.shield = true; ev.Add(new Ev { k = "pop", c = c, t = "보호막", b = 3 }); break;
                    case "call": SpellCall(S, c, p[1], p.Length > 2 ? int.Parse(p[2]) : 2, ev); break;
                    case "kcall": SpellCall(S, c, PickR(S, KingCalls), KingCallMax, ev, KingCalls); break;
                    case "raise": Raise(S, c, p[1], ev); break;
                }
            }
        }
        static void SpellCall(State S, int c, string t, int max, List<Ev> ev, string[] group = null)
        {
            var g = group ?? new[] { t }; if (S.cols.Sum(col => col.Count(x => x.noScrap && g.Contains(x.t))) >= max) return;
            int o = SlotFor(S, t, false, false); if (o < 0) return;
            var sm = Mk(t, S.stage, S); sm.noScrap = true; S.cols[o].Add(sm); ev.Add(new Ev { k = "summon", c = o, v = c, t = t });
        }
        // 묶인 영혼: 시전자 옆 열 맨 앞에 끼어든다 (왼쪽 먼저, 가까운 열부터). 같은 영혼이 살아 있으면 건너뜀
        static void Raise(State S, int c, string t, List<Ev> ev)
        {
            if (S.cols.Any(col => col.Any(x => x.t == t))) return;
            for (int d = 1; d < S.cols.Count; d++)
                foreach (int o in new[] { c - d, c + d })
                {
                    if (o < 0 || o >= S.cols.Count || o == S.bossCol || S.cols[o].Count >= S.rows) continue;
                    var sm = Mk(t, S.stage, S); sm.noScrap = true; S.cols[o].Insert(0, sm); if (S.hold != null && o < S.hold.Length) S.hold[o] = false;
                    ev.Add(new Ev { k = "summon", c = o, v = c, t = t }); return;
                }
        }
        // 다음이 영창이면 지금 건다: 공격 숫자가 파멸 값으로
        static void Arm(Mon m)
        {
            int n = DoomOf(NextSpell(m)); if (n <= 0) return;
            m.dchan = true; m.dfoc = 0; m.atk = n; m.dsp++;
        }

        // 층 시작 (LateStagger 옆): 1페이즈 들어가는 주문
        public static void SpellInit(State S)
        {
            for (int c = 0; c < S.cols.Count; c++) foreach (var m in S.cols[c].ToList())
                {
                    var b = BookOf(MON[m.t]); if (b == null) continue;
                    m.dph = 0; m.dsp = 0; m.daura = 0; m.dchan = false; m.dbase = m.atk;
                    var ev = new List<Ev>(); Cast(S, c, m, b.entry[0], ev); Arm(m);
                }
        }
        // 행동 직전 (공격 앞): 영창이 집중만큼 맞았으면 끊긴다
        public static void SpellPre(State S, int c, Mon m, List<Ev> ev)
        {
            if (!m.dchan || m.dfoc < FocusNeed(m)) return;
            m.dchan = false; m.atk = m.dbase; m.dfoc = 0; ev.Add(new Ev { k = "pop", c = c, t = "주문 끊김!", b = 3 });
        }
        // 행동 뒤 (공격 다음): 자기 저주를 거두고 다음 주문. 영창이 터진 행동이면 주문 대신 숨 고르기
        public static void SpellAct(State S, int c, Mon m, List<Ev> ev)
        {
            var b = BookOf(MON[m.t]); if (b == null) return;
            DropAura(S, m);
            if (m.dchan) { m.dchan = false; m.atk = m.dbase; m.dfoc = 0; }
            else { Cast(S, c, m, NextSpell(m), ev); m.dsp++; }
            Arm(m);
        }
        // 적 턴 끝 (KingTurn 옆): 페이즈 바뀜
        public static void SpellEnd(State S, List<Ev> ev)
        {
            for (int c = 0; c < S.cols.Count; c++) foreach (var m in S.cols[c].ToList())
                {
                    var T = MON[m.t]; var b = BookOf(T); if (b == null || T.royal && m.mode != 2) continue;
                    int n = b.rot.Length; if (m.dph >= n - 1 || m.hp > m.max * (n - 1 - m.dph) / n) continue;
                    NextPhase(S, c, m, ev);
                }
        }
        public static void NextPhase(State S, int c, Mon m, List<Ev> ev)
        {
            var T = MON[m.t]; var b = BookOf(T); if (b == null || m.dph >= b.rot.Length - 1) return;
            m.dph++; m.dsp = 0; DropAura(S, m); m.ban = 0; m.rune = 0; m.shield = false; m.dchan = false; m.dfoc = 0;
            int a = m.dph == 1 ? T.atkP2 : T.atkP3, e = m.dph == 1 ? T.everyP2 : T.everyP3;
            if (a > 0) m.dbase = a; m.atk = m.dbase; if (e > 0) m.every = e; m.cd = Math.Max(2, Math.Min(m.every, 2));
            Cast(S, c, m, b.entry[m.dph], ev); Arm(m);
            ev.Add(new Ev { k = "phase2", c = c, v = m.dph + 1, t = m.t });
        }
        // 맞을 때 (관문 앞): 영혼 방패 절반 · 영창 집중
        public static int SpellHit(State S, int c, Mon m, int d, List<Ev> ev)
        {
            var T = MON[m.t]; if (T.spells == null && !T.soul) return d;
            if (T.soul && d > 0 && AnyJinxMob(S)) { d = (d + 1) / 2; ev.Add(new Ev { k = "pop", c = c, t = "영혼 방패 ½", b = 3 }); }
            if (m.dchan) m.dfoc += d;
            return d;
        }
        // 관문: 페이즈 바닥 체력 (Late.GateFloor 가 먼저 묻는다)
        public static int SpellGate(Mon m)
        {
            var T = MON[m.t]; int n = BossPhases(T);
            if (T.royal) return m.mode != 2 ? m.max * 2 / 3 : m.dph <= 1 ? m.max / 3 : 0;
            return m.dph < n - 1 ? m.max * (n - 1 - m.dph) / n : 0;
        }
        // 대기 동그라미 색 (SpecialNext): 소환 1 · 방해 3
        public static int SpellNext(Mon m) { var g = NextSpell(m); if (m.dchan) return 3; if (g == null) return 0; return g.Any(s => s.StartsWith("call") || s.StartsWith("kcall") || s.StartsWith("raise")) ? 1 : 3; }

        static readonly Dictionary<string, string> SpellName = new Dictionary<string, string> {
            ["hex"] = "저주", ["bind"] = "잠금", ["chain"] = "사슬", ["seal"] = "봉인", ["dull"] = "무딤", ["mute"] = "침묵", ["ban"] = "금지 눈",
            ["ward"] = "보호막", ["call"] = "소환", ["kcall"] = "소환", ["raise"] = "영혼" };
        public static string SpellLabel(string[] g) => g == null ? null : string.Join("·", g.Select(s => SpellName.TryGetValue(s.Split(':')[0], out var n) ? n : s));
        // 머리 위 표시 (BadgeLate 앞)
        public static string BadgeDark(Mon m)
        {
            if (MON[m.t].spells == null) return null;
            if (m.dchan) return "영창 " + Math.Max(0, FocusNeed(m) - m.dfoc);
            return SpellLabel(NextSpell(m));
        }

        // 보스 체력바 (View/BossBar.cs): 보스·엘리트 층이면 그 몹, 아니면 null
        public class BossBarInfo { public Mon m; public string name, phaseName, next; public int hp, max, phase, phases, focusLeft = -1; public int[] marks; public bool hidden; public int guards; }
        static readonly Dictionary<string, string[]> PhaseNames = new Dictionary<string, string[]> {
            ["blindking"] = new[] { "근위대의 장막", "금지된 눈", "마지막 저주" },
            ["pale_queen"] = new[] { "유령의 장막", "영혼 사슬", "마지막 영창" } };
        // 페이즈 배너 (BoardView "phase2", v = 새 페이즈 번호)
        public static (string title, string sub)? PhaseBanner(string id, int ph)
        {
            switch (id + ph)
            {
                case "blindking2": return ("눈먼 왕이 눈을 뜬다", "2페이즈 금지된 눈 — 그 눈은 통하지 않는다. 폭탄벌레가 온다");
                case "blindking3": return ("마지막 저주", "3페이즈 — 봉인한 채 파멸을 영창한다. 큰 피해로 끊어라");
                case "pale_queen2": return ("영혼 사슬", "2페이즈 — 묶인 영혼이 살아 있으면 피해 절반. 영혼부터");
                case "pale_queen3": return ("마지막 영창", "3페이즈 — 보호막과 파멸 영창. 2턴마다 움직인다");
            }
            if (MON.TryGetValue(id, out var T) && T.spells != null) return (T.name + " — " + ph + "페이즈", PhaseName(id, ph) ?? "주문이 바뀐다");
            return null;
        }
        public static string PhaseName(string id, int ph) => PhaseNames.TryGetValue(id, out var a) && ph >= 1 && ph <= a.Length ? a[ph - 1] : null;
        public static BossBarInfo BossBar(State S)
        {
            if (S == null || S.bossCol < 0 || S.bossCol >= S.cols.Count) return null;
            var m = S.cols[S.bossCol].FirstOrDefault(x => MON[x.t].boss || MON[x.t].elite); if (m == null) return null;
            var T = MON[m.t]; int n = BossPhases(T), ph = BossPhase(m);
            var marks = new List<int>(); for (int i = n - 1; i >= 1; i--) marks.Add(m.max * i / n);
            return new BossBarInfo { m = m, name = T.name, hp = m.hp, max = m.max, phase = ph, phases = n, marks = marks.ToArray(), phaseName = PhaseName(m.t, ph),
                next = SpellLabel(NextSpell(m)), focusLeft = m.dchan ? Math.Max(0, FocusNeed(m) - m.dfoc) : -1, hidden = T.royal && m.mode == 0, guards = T.royal ? GuardsLeft(S) : 0 };
        }
    }
}
