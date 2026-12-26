// 3막 이후 재밸런스 기믹 (사용자 2026-12-22 "3막부터 밸런스 다시짜 … 새로운 기믹 마음껏", Fable 설계).
// 커진 빌드(주사위 수·유물 수·한 칸 몰빵·광역 삭제·방어 쌓기)에 적이 하나씩 답하게 한다. 필드는 MonDef라 balance.json 어느 몹에도 붙는다.
//  plates N 겹방패: 주사위 공격 한 번에 한 겹만 벗겨지고 피해는 없다 (유물 피해는 막힘). 다 벗기면 그때부터 맞는다. 한 턴 동안 안 맞으면 적 턴 끝에 1겹 다시 (최대 N)
//  sunder   파갑:   이 적의 공격은 방어 주사위로 절반까지만 막힌다 (나머지는 그대로 들어온다)
//  banner   군기:   살아 있는 동안 다른 앞줄 적은 한 번에 최대 체력의 절반까지만 맞는다 (한 방에 못 잡는다). 폭탄벌레(boom)는 빼고 (사용자 2026-12-24 "군기수랑 자폭병 같이뜨면 무조건 죽음")
//  silence  침묵:   앞줄에서 행동할 때마다 가장 최근에 얻은 유물 하나를 잠재운다 (고유·주사위 수·최대 체력 유물 제외). 이 적이 앞줄에서 사라지면 깨어난다
// 보스 관문 (Gate): 보스는 한 턴에 다음 페이즈 경계 아래로 내려가지 않는다 (페이즈를 건너뛰지 못함)
// 강타 (Sunder 상수): 종지기 타종·마지막 눈 종말은 방어로 절반까지만 막는다
// Rules.cs 쪽 훅: Hit(LateBlock·Gate) · ResolveEnemies(Sundered·LateAct·LateEnd) · StartTurn(LateTurn) · Has(S.mute)
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class MonDef
    {
        public int plates;     // 겹방패 수
        public bool sunder;    // 파갑 공격
        public int atkL;       // 보스·엘리트: 3~5막 자기 층에서 쓰는 공격력 그대로 (곡선 무시, 사용자 2026-12-24 최악 피해 상한)
        public bool banner;    // 군기 (다른 앞줄 적 한 방 피해 상한 = 최대 체력 절반)
        public bool silence;   // 침묵 (유물 하나 잠재움)
        public int hp1;        // 1막 고정 체력 (막별 체력 고정이 켜졌을 때만, 0 = 배율대로; 사용자 2026-12-23 "닭 체력 1막 12")
    }
    public partial class Mon { public int pl = -1; }   // 남은 겹방패 (-1 = 아직 안 셌다)
    public partial class State { public string mute; }  // 침묵으로 잠든 유물 id (null = 없음)

    public static partial class Rules
    {
        // 막별 체력 고정 (사용자 2026-12-23 "층별로 인플레가 너무 심해. 막별로 인플레를 고정"): 일반 몹은 한 막 안에서 층이 올라도 체력·공격 배율이 같다.
        // 값 = 그 막 6층의 옛 배율(층 곡선 × Act3HpX/Act3AtkX × ActHpX) 평균. ActFlat[막] 0이면 옛 층별 배율. 보스·엘리트·무한 탑은 그대로
        static double NormHpRaw(int s) => HpK(s) * (s >= 12 && s < STAGES.Length ? Act3HpX[s % 6] * ActHpX[Math.Min(Act(s), ActHpX.Length - 1)] : 1);
        static double NormAtkRaw(int s) => AtkK(s) * (s >= 12 && s < STAGES.Length ? Act3AtkX[s % 6] : 1);
        static bool Flat(int s) => s < STAGES.Length && ActFlat[Math.Min(Act(s), ActFlat.Length - 1)] > 0;
        static double ActMean(Func<int, double> f, int s) { int a0 = Act(s) * 6; double t = 0; for (int i = 0; i < 6; i++) t += f(a0 + i); return t / 6; }
        public static int Act1Hp(MonDef m, int s) => m.hp1 > 0 && Act(s) == 0 && Flat(s) && !m.boss && !m.elite ? m.hp1 : 0;
        // 막별 고정 배수 (사용자 2026-12-25 "막별곡선 사라지게해. 막별로 전부 고정이고 막이 오를때마다 상승후 고정"): 일반 몹 체력·공격 = 기본값 × NormHpX/NormAtkX[막] 하나.
        // 공격 배수에는 막별 공격 배수(ActAtkX)까지 들어 있다. 처음 값은 그때 실제 값과 같게 옛 곡선 평균에서 옮겨 왔다. ActFlat 0(테스트용)·무한 탑은 옛 층별 곡선
        public static double NormHpK(int s) => Flat(s) ? NormHpX[Math.Min(Act(s), NormHpX.Length - 1)] : NormHpRaw(s);
        // 보스·엘리트: 막마다 숫자 하나 (EliteHp/EliteAtk/BossHp/BossAtk, 공격엔 막별 공격 배수까지 들어 있음). 처음 값은 옛 곡선의 그 막 엘리트·보스 층 값. ActFlat 0·무한 탑은 옛 곡선
        public static double BigHpK(MonDef m, int s) { int a = Act(s); if (Flat(s)) return (m.boss ? BossHp : EliteHp)[Math.Min(a, BossHp.Length - 1)]; return HpK(s) * (m.boss && a > 0 ? BossHp23 * BossHpX[Math.Min(a, BossHpX.Length - 1)] / BossHpX[1] : 1); }
        public static double BigAtkK(MonDef m, int s) { int a = Act(s); if (Flat(s)) return (m.boss ? BossAtk : EliteAtk)[Math.Min(a, BossAtk.Length - 1)]; return (AtkK(s) - (m.boss ? (Act3Atk + Act3AtkF * (s % 6)) * (a / 2) : 0)) * ActAtkX[Math.Min(a, ActAtkX.Length - 1)]; }
        public static double NormAtkK(int s) => Flat(s) ? NormAtkX[Math.Min(Act(s), NormAtkX.Length - 1)] : NormAtkRaw(s) * ActAtkX[Math.Min(Act(s), ActAtkX.Length - 1)];

        public static int Plates(Mon m) { if (m.pl < 0) m.pl = MON[m.t].plates; return m.pl; }
        public static bool BannerOn(State S) => S.cols.Any(col => col.Any(x => MON[x.t].banner));

        // Hit: 방어도·보호막 뒤, 기믹 라이브러리 앞. true = 이 피해는 통째로 막혔다 (겹방패)
        public static bool LateBlock(State S, int c, Mon m, ref int d, bool dice, List<Ev> ev)
        {
            var T = MON[m.t];
            if (T.plates > 0 && Plates(m) > 0 && !dice) { ev.Add(new Ev { k = "miss", c = c, t = "겹방패" }); return true; }   // 유물 피해는 겹방패에 막힌다 (벗기는 건 주사위 공격만)
            if (T.plates > 0 && Plates(m) > 0) { m.pl--; m.hurt = true; ev.Add(new Ev { k = "miss", c = c, t = m.pl > 0 ? "겹방패 " + m.pl : "방패 깨짐" }); return true; }
            if (!T.banner && !T.boss && !T.boom && d > 1 && BannerOn(S)) { int cap = Math.Max(1, (m.max + 1) / 2); if (d > cap) { d = cap; ev.Add(new Ev { k = "cap", c = c, v = cap }); } }
            return false;
        }

        // 보스 관문: 이번 페이즈의 바닥 체력 (0 = 없음). 페이즈가 바뀌는 건 적 턴 끝이라, 그 전까지 이 밑으로는 안 내려간다
        public static int GateFloor(Mon m)
        {
            if (m.t == "fate") return m.g1 == 0 ? m.max * 2 / 3 : m.g1 == 1 ? m.max / 3 : 0;
            if (m.t == "bellkeeper") return m.mode == 0 ? m.max / 2 : 0;
            if (MON[m.t].royal) return m.mode != 2 ? m.max / 2 : 0;
            if (m.t == "archmage") return 0;
            return 0;
        }
        public static int Gate(State S, int c, Mon m, int d, List<Ev> ev)
        {
            int f = GateFloor(m); if (f <= 0 || m.hp <= f) return d;
            if (m.hp - d >= f) return d;
            ev.Add(new Ev { k = "pop", c = c, t = "관문", b = 3 }); return m.hp - f;
        }

        // 적 공격이 방어에 막히는 양. 파갑이면 절반까지만
        //  일반 몹의 파갑은 방어칸 주사위가 족보(페어 이상)면 전부 막힌다 (2026-12-26 "주변 몹도 논리적으로 파훼 가능하게": 파성추에 주사위로 푸는 답). 보스·엘리트의 파갑·강타는 그대로 절반
        public static int Sundered(State S, Mon m, int raw) => MON[m.t].sunder && !SunderBraced(S, m) ? Math.Min(S.block, (raw + 1) / 2) : Math.Min(S.block, raw);
        public static bool DefHand(State S) => !S.noDef && !Has(S, "oath") && S.dice != null && Hand(ComboAt(S, Def).tag);
        public static bool SunderBraced(State S, Mon m) { var T = MON[m.t]; return !T.boss && !T.elite && !T.royal && DefHand(S); }
        // 보스 강타 (방어로 절반까지만)
        public static int HeavyHit(State S, int c, Mon m, int raw, List<Ev> ev)
        {
            int b = Math.Min(S.block, (raw + 1) / 2); S.block -= b; S.hp -= raw - b;
            ev.Add(new Ev { k = "hit", c = c, v = raw - b, b = b, t = m.t }); return raw - b;
        }

        // 적 행동 하나 뒤 (GimAct 옆): 침묵
        public static void LateAct(State S, int c, int r, Mon m, List<Ev> ev)
        {
            if (!MON[m.t].silence || r != 0) return;
            if (MON[m.t].elite && (m.gx++ & 1) == 1) return;   // 엘리트(거울 군주)는 두 번 행동에 한 번
            string pick = null; for (int i = S.relics.Count - 1; i >= 0 && pick == null; i--) { var id = S.relics[i]; if (id != S.mute && !MuteImmune.Contains(id) && UNIQUE.All(u => u.id != id) && RELICS.Any(x => x.id == id)) pick = id; }
            if (pick == null) return; S.mute = pick;   // 가장 최근에 얻은 유물부터 (예측할 수 있게)
            ev.Add(new Ev { k = "pop", c = c, t = "침묵: " + Relic(S.mute).name, b = 3 });
        }
        // 침묵이 건드리지 않는 유물: 주사위 수·최대 체력을 바꾸는 것 (전투 중 주사위 수가 바뀌거나 맹세가 꺼져 오히려 이득이 되지 않게)
        static readonly HashSet<string> MuteImmune = new HashSet<string> { "fourth", "shadow", "tiny", "bigdie", "oath", "grail", "brim" };
        // 적 턴 끝 (GimEnd 옆, hurt 초기화 전): 이번 턴 안 맞은 겹방패 1겹 재생
        public static void LateEnd(State S, List<Ev> ev)
        {
            for (int c = 0; c < S.cols.Count; c++)
            {
                var col = S.cols[c]; if (col.Count == 0) continue; var m = col[0]; int n = MON[m.t].plates;
                if (n > 0 && Plates(m) < n && !m.hurt && !Held(S, c)) { m.pl++; ev.Add(new Ev { k = "pop", c = c, t = "겹방패 " + m.pl, b = 3 }); }
            }
            LateMuteCheck(S);
        }
        // 침묵한 적이 앞줄에 없으면 유물이 깨어난다 (턴 시작·처치 뒤)
        public static void LateMuteCheck(State S)
        {
            if (S.mute == null) return;
            bool any = false; for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0 && MON[S.cols[c][0].t].silence) any = true;
            if (!any) S.mute = null;
        }

        // 층 시작: 3막부터(QueueTick 막) 일반 몹의 첫 대기를 열·줄마다 엇갈리게 (2 … every, 1·2턴 몹은 every 또는 every+1). 뒷줄 대기가 흐르는 막이라 다 같이 덤비는 한 방을 막는다
        // 3막부터 일반 몹 공격 주기를 EveryCut[막] 만큼 줄인다 (3턴 이상 공격 몹만: 폭탄·회복·소환·부화 제외): 한 방은 작게, 대신 자주 (사용자 2026-12-24 "공격턴 나눠")
        public static int LateEvery(MonDef m, int s) => m.every >= 3 && m.atk > 0 && m.heal == 0 && m.summon == null && m.hatch == null && !m.boss && !m.elite && !m.boom && !m.royal && !m.kguard ? Math.Max(2, m.every - EveryCut[Math.Min(Act(s), EveryCut.Length - 1)]) : m.every;

        // 회복 몹(사제): 3막부터 막 체력 배율(ActHpX)은 회복량에 얹지 않는다. 체력을 크게 올려도 회복이 따라 불어나 끝없이 버티지 않게 (2026-12-24)
        public static double HealDiv(MonDef m, int s) => !m.boss && !m.elite && Act(s) >= 2 && s < STAGES.Length ? Math.Max(1, ActHpX[Math.Min(Act(s), ActHpX.Length - 1)]) : 1;

        public static void LateStagger(State S)
        {
            Init45(S);   // 4·5막 엘리트·보스의 첫 턴 상태 (Core/Acts45.cs). 막과 무관하게 먼저
            if (QueueTick[Math.Min(Act(S.stage), QueueTick.Length - 1)] <= 0) return;
            for (int c = 0; c < S.cols.Count; c++) for (int r = 0; r < S.cols[c].Count; r++)
            {
                var m = S.cols[c][r]; var T = MON[m.t]; if (T.boss || T.elite || T.royal || T.kguard || T.boom) continue;   // 근위대는 창을 세운 채(대기 1) 나온다
                m.cd = m.every <= 2 ? m.every + (c + r) % 2 : 2 + (c + r) % (m.every - 1);   // 1·2턴 몹은 이웃 칸끼리 한 턴씩 어긋난다 (사용자 2026-12-24 "공격턴 나눠")
            }
        }

        // 2막부터 고정 공격 = atk2 × 막 배율 + 막 덧셈 (배율은 3막 이후 재밸런스 2026-12-22: 덧셈만 쓰면 매 턴 무는 쥐·임프가 너무 세진다)
        public static int AtkFix(int atk2, int s) { int a = Math.Min(Act(s), AtkFixAdd.Length - 1); return JsRound(atk2 * AtkFixMul[Math.Min(a, AtkFixMul.Length - 1)]) + AtkFixAdd[a]; }

        // 머리 위 표시 (Badge45·BadgeGim 앞)
        public static string BadgeLate(Mon m)
        {
            var T = MON[m.t];
            if (T.plates > 0) return Plates(m) > 0 ? "겹방패 " + m.pl : null;
            if (T.banner) return "군기";
            if (T.silence) return "침묵";
            if (T.sunder) return "파갑";
            return null;
        }
    }
}
