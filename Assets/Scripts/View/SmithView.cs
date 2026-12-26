// 대장장이 (사용자 2026-12-26 "대장장이 대화창을 만들고 주사위 새길지 인챈트로 갈지를 선택하게 만들고 팝업"): 대화창 → 눈 새기기 팝업 / 인첸트 팝업.
// Overlays의 partial (ShopView.cs 와 같이 active·NewRoot·ScrapCount·PriceFly·ConfirmLeave 를 쓴다). 규칙은 Core/Shop.cs (SmithPay · SmithTied · CarveRun) · Core/Enchant.cs, 연출은 ForgeFx.cs (ForgeStage), 아이콘은 EnchIcon.cs.
//   대화창 (StTalk): 왼쪽 대장장이가 말하고 (말상자, 한 글자씩) 가운데 선택지 두 줄: [1] 주사위 눈 새기기 (한 번에 15) · [2] 인첸트 걸기 (30). 선택지에 마우스를 올리면 대장장이가 그 일을 설명한다
//   새기기 팝업 (StCarve): 원래 새기기 화면 그대로 (사용자 2026-12-26 "원래 UI대로"): 주사위 줄마다 "눈 N 새기기" + 값 15, 누를 때마다 15, 쇠조각이 닿는 만큼. 아직 안 새겼으면 뒤로 = 대화창
//   인첸트 팝업 (StEnch, 열 때 30): 한 화면에 인첸트 셋 (왼쪽) 과 주사위 (오른쪽). 어느 쪽이든 먼저 고르고, 아래에 1 > 2 > 3 개수 탭과 효과, "걸기". 고른 주사위에는 인첸트 그림이 미리 붙어 보인다
//   한 번 들르면 한쪽만: 한 번 새기면 인첸트는 못 하고, 인첸트 값을 내면 새기기는 못 한다. 인첸트 값을 낸 뒤에는 걸 때까지 닫히지 않는다 (낸 값을 버리지 않게). 건 인첸트는 못 바꾼다
// 그리는 차례 (B = 160): 판·대화창 B+1 ~ B+17 · 팝업 틀 B+20 · 팝업 내용 P = B+24 ~ · 대장장이 무대 SB = B+40 ~ (연출 불티 B+76 까지) · 값표 B+90
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays
    {
        public IEnumerator QaForge(State S) => Forge(S);   // QA 캡처용
        // QA: 열 화면 (0 대화창 · 1 새기기 팝업 · 2 인첸트 팝업, 아무것도 안 고름 · 3 인첸트 팝업, 주사위·인첸트를 고른 모습). 2·3은 열면서 인첸트 값 30을 낸다 (쇠조각이 모자라면 대화창에 남는다). 1은 값 없이 연다 (새길 때마다 15)
        // 3일 때: 주사위 번호 (0부터, -1 = 첫 빈 주사위) · 고른 인첸트 (제안에 없으면 첫 칸) · 개수 탭 (1~3, 0이면 2). QaEnchBuy = 고른 대로 걸고 그 연출을 QaFxShot 이름으로 연속 캡처
        public static int QaForgeStep, QaEnchDie = -1, QaEnchTier; public static string QaEnchSel; public static bool QaEnchBuy;
        static readonly string[] SmithHi = { "어서 오게. 오늘은 무얼 해 줄까?\n한 번 들르면 한 가지 일만 해 주네.", "왔나. 눈을 새길 텐가, 인첸트를 걸 텐가?\n둘 중 하나만 고르게.", "불은 달궈 놨네. 무얼 맡기겠나?\n한 번 들르면 한 가지 일만 해 주네." };
        static readonly KeyCode[] EnchKeys = { KeyCode.Q, KeyCode.W, KeyCode.E, KeyCode.R };
        const string EnchKeyNames = "QWER";

        // 인첸트 칸에서 주사위로 흘러가는 작은 불티 (둘 다 골랐을 때 가끔 하나씩)
        IEnumerator FlowSpark(Transform p, Vector3 from, Vector3 to, Color col, int order)
        {
            var d = Ui.Diamond(p, .12f, col, order, from, "flow"); var tr = d.transform; Vector3 mid = Vector3.Lerp(from, to, .5f) + new Vector3(0, .9f, 0);
            yield return Tw.Run(.55f, null, k => { if (!tr) return; float e = k * k * (3 - 2 * k); tr.localPosition = Vector3.Lerp(Vector3.Lerp(from, mid, e), Vector3.Lerp(mid, to, e), e); tr.localEulerAngles = new Vector3(0, 0, 45 + k * 240); d.color = A(col, Mathf.Sin(k * Mathf.PI)); }, d);
            if (tr) Destroy(tr.gameObject);
        }

        IEnumerator Forge(State S)
        {
            active++; var root = NewRoot("forge"); const int B = 160, P = B + 24, SB = B + 40, StTalk = 0, StCarve = 1, StEnch = 2;
            bool shut = false, back = false, buy = false, done, carved; int carve = -1, go = -1, pickDie = -1, pickE = -1, die = -1, sel = -1, doneDie = -1, shownStep = -1, hov = -1, hovOpt = -1, hovE = -1, hovD = -1, step; float warn = 0, flowT = 0; var btns = new List<Btn>();
            int qaRow = QaCarveRow, qaStep = qaRow >= 0 ? StCarve : Mathf.Clamp(QaForgeStep, 0, 3), qaDie = QaEnchDie, qaTier = QaEnchTier; string qaSel = QaEnchSel, qaShot = QaFxShot; bool qaBuy = QaEnchBuy, qaPick = qaBuy || qaStep == 3;
            QaCarveRow = -1; QaFxShot = null; QaForgeStep = 0; QaEnchDie = -1; QaEnchSel = null; QaEnchTier = 0; QaEnchBuy = false;   // QA 플래그는 열 때 한 번만 읽고 지운다 (먼저 열린 창이 가져가지 않게). QaCarveRow가 있으면 새기기 팝업으로 연다
            if (qaPick && qaRow < 0) qaStep = StEnch;
            if (qaStep == StEnch && !Rules.SmithUsed(S)) Rules.SmithPay(S, Rules.SmithEnch);   // QA: 인첸트 팝업은 값을 낸 상태로만 있다 (새기기 팝업은 값 없이 열린다)
            // 다시 열렸을 때: 이번 방문에 새긴 적이 있으면 새기기 팝업부터 (carved), 인첸트 값을 내고 아직 안 걸었으면 인첸트 팝업부터 (화면이 못 닫게 막지만 안전하게). 인첸트를 이미 걸었으면 대화창에 "이미 맡겼다"
            carved = Rules.SmithTied(S, Rules.SmithCarve); done = Rules.SmithTied(S, Rules.SmithEnch) && S.smithDone;
            step = Rules.SmithPaid(S, Rules.SmithEnch) ? StEnch : carved || qaStep == StCarve && !Rules.SmithUsed(S) ? StCarve : StTalk; hud.Sync(S);
            // 주사위마다 한 줄 (사용자 2026-12-20). 4개부터 두 단, 줄이 많으면 줄을 줄인다. Btn 판정이 panel 좌표라 부모를 늘이지 않고 크기를 직접 곱한다
            Rules.SyncFaces(S); int N = Rules.OwnedDice(S), cols = N > 3 ? 2 : 1, rows = (N + cols - 1) / cols;
            // 통짜 판 그림 하나 (shop_forge_panel 18.8 x 7.58, 중심 y .01). 안쪽 면 좌우 -8.90 ~ 8.92, 위 2.94 ~ 아래 가운데 장식 -2.84
            // 세로: 20 · 쇠조각 36 · 32 · 화면 묶음 (AreaTop 2.06 ~ AreaBot -2.2, 가운데) · 32 · 안내 24 · 8. 가운데 묶음 (대화창 · 팝업) 은 대장장이·도가니 사이 (-5.6 ~ 5.6)
            const float AreaTop = 2.06f, AreaBot = -2.2f, ScrapY = 2.56f, HintY = -2.64f, TitleY = 3.37f;
            float s = cols == 1 ? 1 : Mathf.Min(.8f, 5f / ((rows - 1) * 1.7f + 1)), lw = cols == 1 ? 1.2f : 1.04f, bg = cols == 1 ? Ds.S20 : Ds.S12, bw = cols == 1 ? 3.1f : 2.44f * s / .8f;
            float colW = lw + s + bg + bw, pitch = Ds.Snap(Mathf.Min(s + Ds.S52, (AreaTop - AreaBot - s) / Mathf.Max(1, rows - 1))), y0 = Ds.Snap((AreaTop + AreaBot) / 2 + (rows - 1) / 2f * pitch);
            Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, .6f), B);
            var panel = Gfx.Go("panel", root).transform;
            Ui.ArtBox(Ui.MakeBox(panel, new Vector2(18.8f, 7.58f), Pal.Panel, Pal.Ember, B + 1), "shop_forge_panel", new Vector2(0, .01f));
            var titleT = Gfx.TextS(panel, "대장장이", Ds.T24, Pal.Pip, B + 5, new Vector3(0, .01f, 0) + Ds.At(Ds.ForgeTitle, Ds.T24));   // 판 그림 왼쪽 위 크림 판 가운데
            Ui.Diamond(panel, .22f, Pal.Ember, B + 5, new Vector3(-.26f, ScrapY, 0));   // 가진 쇠조각: 판 가운데 위
            var sc = Gfx.TextS(panel, S.scrap.ToString(), Ds.T36, Pal.Ember, B + 5, new Vector3(-.02f, ScrapY, 0), TextAnchor.MiddleLeft);
            // 위 틀 위, 제목과 같은 높이: 닫기 (오른쪽 모서리 장식 왼쪽 20. 뒤로가 있는 화면과 인첸트 값을 낸 뒤 걸 때까지는 숨는다) · 그 왼쪽에 뒤로 (아직 안 새긴 새기기 팝업: 대화창으로)
            var close = new Btn(panel, new Vector2(7.58f, TitleY), Ds.BtnClose, Pal.Btn, Pal.Line, B + 5, "close"); Ui.ArtBox(close.box, "shop_close_btn"); close.Label("닫기 [Esc]", Ds.T24, Pal.Ink, Ds.At(Ds.CloseLabel, Ds.T24)); close.click = () => shut = true; btns.Add(close);
            var backB = new Btn(panel, new Vector2(7.58f - Ds.BtnClose.x - .2f, TitleY), Ds.BtnClose, Pal.Btn, Pal.Line, B + 5, "back"); Ui.ArtBox(backB.box, "shop_close_btn"); backB.Label("뒤로 [Esc]", Ds.T24, Pal.Ink, Ds.At(Ds.CloseLabel, Ds.T24)); backB.click = () => back = true;
            var hintT = Gfx.Text(panel, "", Ds.T24, Pal.Mute, B + 5, new Vector3(0, HintY, 0));
            var offer = Rules.EnchOffer(S); int K = offer.Length; Color cardOff = Pal.Dark(Pal.Panel); string keysN = "1~" + Mathf.Min(N, 9) + " 키", keysE = EnchKeyNames.Substring(0, Mathf.Min(K, EnchKeyNames.Length));
            var tileCol = new Color[K]; for (int i = 0; i < K; i++) tileCol[i] = Gfx.Hex(Rules.EnchColor(offer[i]));
            const string TalkHint = "1 · 2 키로 고른다 · 인첸트 그림에 마우스를 올리면 효과 · Esc 닫기";

            // ── 대화창: 말상자 (960 x 136, 왼쪽에 대장장이 쪽 꼬리) + 선택지 두 줄 (960 x 100, 사이 16). 대장장이·모루는 왼쪽, 도가니는 오른쪽에 늘 서 있다 (ForgeStage) ──
            //   말은 한 글자씩 찍힌다 (누르면 한 번에). 선택지에 마우스를 올리면 그 일의 값·규칙을 대장장이가 말한다: 인첸트 값 30을 고르는 순간 낸다는 것을 누르기 전에 알린다
            //   선택지 줄 = [번호] · 그림 (새기기: 가장 낮은 눈 > 다음 눈 / 인첸트: 이번 쉼터의 셋) · 이름 36 + 설명 24 · 오른쪽에 값. 못 고르는 쪽은 어두운 면 + 흐린 이름 + 설명 자리에 까닭, 누르면 거부
            var talkT = Gfx.Go("talk", panel).transform; var optBtns = new List<Btn>();
            const float SayW = 9.6f, SayH = 1.36f, SayY = 1.26f, OptW = 9.6f, OptH = 1f, OptY0 = -.36f, OptPitch = OptH + .16f, OptArtX = -2.95f, OptTextX = -1.6f, OptCostX = 4.4f, OptCostY = .14f;
            Ui.Diamond(talkT, .36f, Ui.Stone, B + 3, new Vector3(-SayW / 2 - .03f, SayY - .22f, 0), "tailEdge"); Ui.Diamond(talkT, .24f, cardOff, B + 4, new Vector3(-SayW / 2 - .01f, SayY - .22f, 0), "tailFace");   // 꼬리: 상자 뒤에 반쯤 숨은 마름모 (왼쪽 = 대장장이 쪽)
            Ui.MakeBox(talkT, new Vector2(SayW, SayH), cardOff, Ui.Stone, B + 5, new Vector3(0, SayY, 0));
            var sayText = Gfx.Text(talkT, "", Ds.T24, Pal.Ink, B + 9, new Vector3(-SayW / 2 + .44f, SayY + .3f, 0), TextAnchor.UpperLeft);   // 두 줄 (24 · 줄 32), 위 맞춤이라 둘째 줄이 찍혀도 첫 줄이 안 움직인다
            string say = ""; float sayClock = 0; int sayN = -1;
            void Say(string line) { if (line == say) return; say = line; sayClock = 0; sayN = -1; }
            var opt = new Btn[2]; var optName = new TextMesh[2]; var optDesc = new TextMesh[2]; var optCost = new TextMesh[2]; var optDia = new SpriteRenderer[2]; var optIconX = new float[K];
            for (int i = 0; i < 2; i++)
            {
                int ii = i; var b = opt[i] = new Btn(talkT, new Vector2(0, Ds.Snap(OptY0 - i * OptPitch)), new Vector2(OptW, OptH), cardOff, Ui.Stone, B + 5, i == 0 ? "opt_carve" : "opt_ench"); b.hoverScale = 1.015f;
                b.Label("[" + (i + 1) + "]", Ds.T24, Pal.Mute, new Vector3(-OptW / 2 + .44f, 0, 0));
                optName[i] = b.Label(i == 0 ? "주사위 눈 새기기" : "인첸트 걸기", Ds.T36, Pal.Ink, new Vector3(OptTextX, .17f, 0), TextAnchor.MiddleLeft);
                optDesc[i] = Gfx.Text(b.root, "", Ds.T24, Pal.Mute, B + 8, new Vector3(OptTextX, -.25f, 0), TextAnchor.MiddleLeft);
                optDia[i] = Ui.Diamond(b.root, .2f, Pal.Ember, B + 8); optCost[i] = b.Label("", Ds.T36, Pal.Ember, new Vector3(OptCostX, OptCostY, 0), TextAnchor.MiddleRight);
                b.click = () => go = ii; optBtns.Add(b);
            }
            const string PerCarve = "한 번에"; var optPer = Gfx.Text(opt[0].root, PerCarve, Ds.T24, Pal.Mute, B + 8, default, TextAnchor.MiddleRight);   // 새기기 값 앞: "한 번에 ◆15" (새길 때마다 낸다)
            int lowF = 5; for (int r = 0; r < N; r++) lowF = Mathf.Min(lowF, S.faces[r]); lowF = Mathf.Max(1, lowF);
            var optFrom = new FaceV(opt[0].root, .6f, B + 8, new Vector3(OptArtX - .5f, 0, 0)); optFrom.Set(lowF, false, null, 0);
            Gfx.Text(opt[0].root, ">", Ds.T24, Pal.Mute, B + 8, new Vector3(OptArtX, 0, 0));
            var optTo = new FaceV(opt[0].root, .6f, B + 8, new Vector3(OptArtX + .5f, 0, 0)); optTo.Set(lowF + 1, false, null, 0); optTo.Heat(Pal.Ember, .45f);
            for (int i = 0; i < K; i++)
            {
                var ip = new Vector3(optIconX[i] = Ds.Snap(OptArtX + (i - (K - 1) / 2f) * .72f), 0, 0);
                Ui.Rect(opt[1].root, new Vector2(.7f, .7f), A(Pal.Abyss, .55f), B + 8, ip, "slot"); Gfx.Spr(opt[1].root, EnchIcon.Get(offer[i]), Color.white, B + 9, ip, "icon");
            }
            // 선택지가 왜 안 되는지: 0 = 된다 · 1 = 이번 방문에 이미 다른 일을 했다 · 2 = 쇠조각이 모자란다 · 3 = 맡길 주사위가 없다
            int Why(int i)
            {
                string kind = i == 0 ? Rules.SmithCarve : Rules.SmithEnch; bool used = i == 0 ? Rules.SmithTied(S, Rules.SmithEnch) : Rules.SmithUsed(S);   // 새기기는 인첸트를 골랐을 때만 막힌다. 인첸트는 이번 방문에 무엇이든 했으면 막힌다
                return used ? 1 : !Rules.SmithHasJob(S, kind) ? 3 : S.scrap < Rules.SmithCost(S, kind) ? 2 : 0;
            }
            void Choice()
            {
                bool anyLow = false; for (int r = 0; r < N; r++) anyLow |= S.faces[r] < 6;
                for (int i = 0; i < 2; i++)
                {
                    int why = Why(i), c = Rules.SmithCost(S, i == 0 ? Rules.SmithCarve : Rules.SmithEnch); bool can = why == 0, poor = why == 2;
                    string ct = why == 0 || why == 2 ? c.ToString() : ""; float cw = Ui.TextW(ct, Ds.T36);
                    Ui.Set(optDesc[i], why == 1 ? (i == 1 && Rules.SmithTied(S, Rules.SmithCarve) ? "이번에는 새기기를 골랐다" : "이번에는 이미 맡겼다") : poor ? "쇠조각이 모자란다"
                        : i == 0 ? (why == 0 ? "눈을 하나씩 올린다 · 가진 만큼 여러 번" : anyLow ? "눈 6은 2막부터 새길 수 있다" : "더 새길 눈이 없다") : why == 0 ? "주사위 하나에 건다 · 고르면 바로 값을 낸다" : "인첸트를 걸 주사위가 없다");
                    optDesc[i].color = poor ? Pal.Red : Pal.Mute; optName[i].color = can ? Pal.Ink : Pal.Mute; opt[i].face = can ? cardOff : Color.Lerp(cardOff, Pal.Abyss, .6f);
                    Ui.Set(optCost[i], ct); optCost[i].color = optDia[i].color = poor ? Pal.Red : Pal.Ember; optDia[i].enabled = ct != "";
                    optDia[i].transform.localPosition = new Vector3(OptCostX - cw - .16f, OptCostY, 0);   // 마름모 20 · 6 · 값 (오른쪽 맞춤). 새기기는 그 앞에 "한 번에" · 14
                    if (i == 0) { Ui.Set(optPer, ct != "" ? PerCarve : ""); optPer.transform.localPosition = new Vector3(OptCostX - cw - .4f, OptCostY, 0); }
                }
            }
            string OptLine(int i)
            {
                int why = Why(i); bool half = Rules.BreakBonus(S, Rules.BreakSmith);   // 쉼터 같은 눈 덤 (Core/Break.cs)
                return why == 1 ? "오늘 일은 이미 맡았네.\n한 번 들르면 한 가지 일만 해 주네." : why == 2 ? "쇠조각이 모자라군.\n그 값으로는 망치를 못 들어." : why == 3 ? (i == 0 ? "더 새길 눈이 없군.\n그 주사위들은 이미 다 새겼어." : "인첸트를 걸 빈 주사위가 없군.\n한 번 건 인첸트는 못 바꾸네.")
                    : i == 0 ? "눈을 하나씩 더 새겨 주지. 한 번에 " + Rules.SmithCost(S, Rules.SmithCarve) + "일세.\n" + (half ? "같은 눈이 나왔으니 오늘은 절반 값이야." : "쇠조각이 닿는 만큼 몇 번이든 하게.")
                    : "주사위 하나에 인첸트를 걸어 주지. 값 " + Rules.SmithCost(S, Rules.SmithEnch) + " 쇠조각은 먼저 받네.\n" + (half ? "같은 눈이 나왔으니 오늘은 절반 값이야." : "받은 값은 못 돌려주고, 건 인첸트도 못 바꾸네.");
            }

            // ── 팝업 틀 (1110 x 440): 대화창 (960) 을 덮는다. 쇠조각 숫자와 안내 줄은 판의 것을 그대로 쓴다. 내용은 새기기 줄 묶음 또는 인첸트 묶음 ──
            const float PopW = 11.1f, PopH = 4.4f, PopY = -.07f;
            var popT = Gfx.Go("popup", panel).transform; Ui.MakeBox(popT, new Vector2(PopW, PopH), Pal.Panel, Ui.Stone, B + 20, new Vector3(0, PopY, 0));

            // ── 새기기 팝업 (원래 대장장이 화면): 주사위마다 한 줄 = 이름 · 가장 높은 눈 한 칸 · 새기기 버튼 (이름 + 값 15, 모자라면 값이 붉다), 줄 사이 52 (두 단은 눈 .8배). 사용자 2026-12-23: 6칸 → 최대 눈 하나 ──
            var fv = new FaceV[N]; var rb = new Btn[N]; var lab = new TextMesh[N]; var cnt = new TextMesh[N]; var encT = new TextMesh[N]; var costT = new TextMesh[N]; var cdia = new SpriteRenderer[N];
            var rowsT = Gfx.Go("rows", popT).transform; var carveBtns = new List<Btn>();   // 줄 묶음 (판 원점 그대로: Btn 판정 좌표 같음). 새기기 연출 동안 어둡게
            for (int r = 0; r < N; r++)
            {
                int rr = r; float L = cols == 1 ? Ds.Snap(-colW / 2) : r / rows == 0 ? -colW - Ds.S20 / 2 : Ds.S20 / 2,   /* 두 단 사이 20, 판 가운데 맞춤 */ y = y0 - (r % rows) * pitch;
                Gfx.TextS(rowsT, "주사위 " + (r + 1), Ds.T24, Pal.Ink, P, new Vector3(L, y + .14f, 0), TextAnchor.MiddleLeft);   // 이름 24 · 4 · 눈 범위 24
                cnt[r] = Gfx.Text(rowsT, "", Ds.T24, Pal.Mute, P, new Vector3(L, y - .14f, 0), TextAnchor.MiddleLeft);
                fv[r] = new FaceV(rowsT, s, P, new Vector3(L + lw + s / 2, y, 0));
                encT[r] = cols == 1 ? Gfx.TextS(rowsT, "", Ds.T24, Pal.Ivory, P, new Vector3(L + colW + .3f, y, 0), TextAnchor.MiddleLeft) : Gfx.TextS(rowsT, "", Ds.T24, Pal.Ivory, P + 10, new Vector3(L + lw + s / 2, y + s / 2 + .16f, 0));   // 인첸트 이름: 한 단이면 버튼 오른쪽, 두 단이면 눈 위
                var b = rb[r] = new Btn(rowsT, new Vector2(L + colW - bw / 2, y), cols == 1 ? Ds.BtnWood : Ds.BtnWoodS * (s / .8f), Pal.Btn, Pal.Ember, P, "carve"); if (s >= .78f) Ui.ArtBox(b.box, cols == 1 ? "shop_carve_btn" : "shop_carve_btn_s");   // 2단(.8배)은 작은 그림, 더 작으면 기존 상자
                lab[r] = b.Label("", Ds.T24, Pal.Ink, default, cols == 1 ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
                cdia[r] = Ui.Diamond(b.root, .14f, Pal.Ember, P + 3); costT[r] = b.Label("", Ds.T24, Pal.Ember, default, TextAnchor.MiddleLeft);
                b.enabled = () => Rules.CarveRunCost(S, rr) >= 0; b.click = () => carve = rr; carveBtns.Add(b);
            }
            void Row(int r)
            {
                int f = S.faces[r], c = Rules.CarveRunCost(S, r); bool can = Rules.CanCarveRun(S, r); Color cc = can ? Pal.Ember : Pal.Red; string en = Rules.EnchOf(S, r);
                fv[r].Set(f, false, null, 0); if (en != null) fv[r].Heat(Gfx.Hex(Rules.EnchColor(en)), .5f); else fv[r].Heat(Pal.Gold, f >= 6 ? .35f : 0);   // 다 새긴 주사위는 금빛, 인첸트는 그 색
                Ui.Set(cnt[r], "눈 1~" + f); Ui.Set(encT[r], en != null ? Rules.EnchName(en) + (cols == 1 ? " 인첸트" : "") : ""); if (en != null) encT[r].color = Gfx.Hex(Rules.EnchColor(en));
                // 큰 버튼(한 단): 이름 24 · 4 · 값 24 두 줄. 작은 버튼(두 단): 이름 · 12 · 마름모 · 값 한 줄 (면 높이 44px). 글자 자리 = 버튼 면 가운데
                string lt = c < 0 ? (f < 6 ? "눈 6은 2막부터" : "완성") : "눈 " + (f + 1) + " 새기기" + (cols == 1 && r < 9 ? " [" + (r + 1) + "]" : ""), ct = c < 0 ? "" : c.ToString();
                Ui.Set(lab[r], lt); Ui.Set(costT[r], ct); costT[r].color = cdia[r].color = cc; cdia[r].enabled = c >= 0;
                float lwid = Ui.TextW(lt, Ds.T24), cw = Ui.TextW(ct, Ds.T24), fy = cols == 1 ? .03f : .02f;
                if (cols == 1) { lab[r].transform.localPosition = new Vector3(0, fy + (c < 0 ? 0 : .14f), 0); cdia[r].transform.localPosition = new Vector3(-cw / 2 - .04f, fy - .14f, 0); costT[r].transform.localPosition = new Vector3(-cw / 2 + .08f, fy - .14f, 0); }
                else { float tot = lwid + (c < 0 ? 0 : Ds.S12 + .2f + Ds.S4 + cw), x0 = -tot / 2; lab[r].transform.localPosition = new Vector3(x0, fy, 0); cdia[r].transform.localPosition = new Vector3(x0 + lwid + Ds.S12 + .1f, fy, 0); costT[r].transform.localPosition = new Vector3(x0 + lwid + Ds.S12 + .2f + Ds.S4, fy, 0); }
            }

            // ── 인첸트 팝업: 위 = 왼쪽에 인첸트 셋 (정사각 칸 100, 아이콘 64, 아래 이름) · 오른쪽에 주사위 칸 (한 줄 4개까지, 더 많으면 두 줄). 구분선. 아래 = 왼쪽에 개수 탭 1 > 2 > 3 과 효과 띠, 오른쪽에 걸기 버튼 ──
            //   인첸트 칸: 고른 칸은 6 올라오고 그 색 틀 + 바깥 띠 + 뒤 후광, 나머지 아이콘은 흐리게. 마우스를 올리면 아래 효과가 그 인첸트 것으로 바뀐다 (떼면 고른 것으로)
            //   주사위 칸: 이름 · 가장 높은 눈 · 인첸트 자리 (어두운 홈, 비었으면 작은 마름모). 고른 칸은 그 인첸트 색 틀 (인첸트를 아직 안 골랐으면 금색). 고른 (또는 마우스를 올린) 주사위는 눈이 인첸트 색으로 물들고 홈에 인첸트 그림이 깜빡인다 = 걸면 이렇게 된다
            //   이미 건 주사위: 그 색 눈 + 홈에 인첸트 그림 + "이름 고정", 어둡게 덮이고 눌러도 안 된다 (한 번 걸면 못 바꾼다)
            //   둘 다 고르면 인첸트 칸에서 주사위로 불티가 하나씩 흘러가고 걸기 버튼이 켜진다. 걸면 ForgeStage.Enchant 연출 뒤 그 주사위가 고정으로 바뀌고 버튼은 닫기가 된다
            int tier = qaTier >= 1 && qaTier <= 3 ? qaTier : 2, shownKey = -1;
            var enchT = Gfx.Go("ench", popT).transform; var tileBtns = new List<Btn>(); var dieBtns = new List<Btn>(); var enchBtns = new List<Btn>();
            const float EX = -2.8f, DX = 2.8f, CapY = 1.88f, TileS = 1f, TilePitch = TileS + Ds.S32, TrayY = .66f, ENameY = -.26f, SepY = -.6f, InfoX = -1.8f, InfoW = 6.9f, TabY = -1.06f, TabPitch = 1.1f, BandH = .8f, BandY = -1.84f, BuyX = 3.55f, BuyY = -1.42f, DieAreaW = 4.7f, DieTop = 1.6f;
            Gfx.Text(enchT, "인첸트 · " + string.Join(" ", keysE.ToCharArray()) + " 키", Ds.T24, Pal.Mute, P, new Vector3(EX, CapY, 0)); Gfx.Text(enchT, "주사위 · " + keysN, Ds.T24, Pal.Mute, P, new Vector3(DX, CapY, 0));
            Ui.Rect(enchT, new Vector2((K - 1) * TilePitch + TileS + .5f, TileS + .42f), A(Pal.Abyss, .55f), P, new Vector3(EX, TrayY, 0), "tray");   // 트레이 바닥: 칸 묶음보다 25/21 넓은 어두운 판
            Ui.Rect(enchT, new Vector2(PopW - .6f, .02f), A(Pal.Line, .7f), P, new Vector3(0, SepY, 0), "sep");
            var selGlow = Gfx.GlowSpr(enchT, Color.clear, 2.4f, P + 1);
            var tileB = new Btn[K]; var tileIcon = new SpriteRenderer[K]; var tileRing = new SpriteRenderer[K]; var tileName = new TextMesh[K];
            for (int i = 0; i < K; i++)
            {
                int ii = i; string ek = offer[i];
                var b = tileB[i] = new Btn(enchT, new Vector2(Ds.Snap(EX + (i - (K - 1) / 2f) * TilePitch), TrayY), new Vector2(TileS, TileS), cardOff, Ui.Stone, P + 3, "ench_" + ek);
                b.box.shadow.color = Color.clear;   // 트레이에 박힌 칸이라 그림자 없이 (Btn.Tick이 shadow.enabled를 매 프레임 켜므로 색으로 지운다)
                tileRing[i] = Ui.Rect(b.root, Vector2.one * (TileS + .28f), Color.clear, P + 2, default, "ring");   // 고른 칸의 바깥 띠: 돌 틀(바깥 6) 밖으로 8 보인다. 모서리는 징이 덮는다
                tileIcon[i] = Gfx.Spr(b.root, EnchIcon.Get(ek), Color.white, P + 6, default, "icon");
                tileName[i] = Gfx.TextS(enchT, Rules.EnchName(ek), Ds.T24, tileCol[i], P, new Vector3(b.center.x, ENameY, 0));
                b.click = () => pickE = ii; tileBtns.Add(b);
            }
            // 주사위 칸: 4개까지 한 줄 (칸 높이 204: 이름 24 · 눈 76까지 · 인첸트 자리 68), 더 많으면 두 줄 (칸 높이 98: 눈 52 옆에 인첸트 자리 40, 그림은 반 크기 · 아래 이름). 폭은 묶음 470 안에서 나눈다. 좁으면 (100 미만) 이름 대신 번호만
            int per = N <= 4 ? Mathf.Max(1, N) : (N + 1) / 2, dRows = (N + per - 1) / per; bool dBig = dRows == 1;
            float dw = Mathf.Min(1.36f, Ds.Snap((DieAreaW - (per - 1) * Ds.S12) / per)), dh = dBig ? 2.04f : .98f, dfs = dBig ? Mathf.Min(.76f, Ds.Snap(dw - .36f)) : .52f, badgeK = dBig ? 1 : .5f, sockS = dBig ? .68f : .4f;
            float dFaceX = dBig ? 0 : -Ds.Snap(dw * .22f), dFaceY = dBig ? .2f : .15f, dSockX = dBig ? 0 : Ds.Snap(dw * .25f), dSockY = dBig ? -.6f : .15f, dLabY = dBig ? .78f : -.31f;
            var dieB = new Btn[N]; var dfv = new FaceV[N]; var dLab = new TextMesh[N]; var dRing = new SpriteRenderer[N]; var dBadge = new SpriteRenderer[N]; var dEmpty = new SpriteRenderer[N];
            for (int r = 0; r < N; r++)
            {
                int rr = r, row = r / per, inRow = Mathf.Min(per, N - row * per);
                var b = dieB[r] = new Btn(enchT, Ds.Snap(new Vector2(DX + (r % per - (inRow - 1) / 2f) * (dw + Ds.S12), DieTop - dh / 2 - row * (dh + Ds.S8))), new Vector2(dw, dh), cardOff, Ui.Stone, P + 3, "die" + (r + 1)); b.hoverScale = 1.03f;
                dRing[r] = Ui.Rect(b.root, new Vector2(dw + .2f, dh + .2f), Color.clear, P + 2, default, "ring");
                dfv[r] = new FaceV(b.root, dfs, P + 6, new Vector3(dFaceX, dFaceY, 0));
                dLab[r] = b.Label("", Ds.T24, Pal.Ink, new Vector3(0, dLabY, 0));
                var sp = new Vector3(dSockX, dSockY, 0);   // 인첸트 자리: 어두운 홈. 빈 자리는 작은 마름모, 걸렸거나 미리보기면 인첸트 그림
                Ui.Rect(b.root, Vector2.one * sockS, A(Pal.Abyss, .7f), P + 6, sp, "socket"); dEmpty[r] = Ui.Diamond(b.root, .12f * badgeK + .04f, Pal.Line, P + 7, sp, "empty");
                dBadge[r] = Gfx.Spr(b.root, null, Color.white, P + 7, sp, "badge"); dBadge[r].transform.localScale = Vector3.one * badgeK;
                b.enabled = () => Rules.EnchOf(S, rr) == null; b.click = () => pickDie = rr; dieBtns.Add(b);
            }
            // 개수 탭: "족보에 든 화염 주사위  [1] > [2] > [3]" 한 묶음을 왼쪽 칸 가운데에 (글은 오른쪽 맞춤이라 이름 길이가 달라도 탭은 제자리). 탭 그림 = icon_btn (31x35칸, 안쪽 면에 고른 색을 깐다)
            var tabSz = new Vector2(.62f, .7f); float capW = Ui.TextW("족보에 든 화염 주사위", Ds.T24), tabX = Ds.Snap(InfoX - (capW + Ds.S20 + 2 * TabPitch + tabSz.x) / 2);
            var capT = Gfx.Text(enchT, "", Ds.T24, Pal.Mute, P, new Vector3(tabX + capW, TabY, 0), TextAnchor.MiddleRight);
            var tabB = new Btn[3]; var tabT = new TextMesh[3]; var tabLit = new SpriteRenderer[3];
            for (int n = 0; n < 3; n++)
            {
                int nn = n + 1; Vector2 tc = Ds.Mid(new Vector2(tabX + capW + Ds.S20 + tabSz.x / 2 + n * TabPitch, TabY), tabSz);
                var b = tabB[n] = new Btn(enchT, tc, tabSz, Ui.WoodDark, Ui.Stone, P, "tier" + nn); Ui.ArtBox(b.box, "icon_btn");
                tabLit[n] = Ui.Rect(b.root, new Vector2(.4f, .32f), Color.clear, P + 2, new Vector3(.01f, .01f, 0), "lit");
                tabT[n] = b.Label(nn.ToString(), Ds.T36, Pal.Mute, new Vector3(.01f, 0, 0) + Ds.Ink(Ds.T36));
                b.click = () => tier = nn; enchBtns.Add(b);
                if (n < 2) Gfx.Text(enchT, ">", Ds.T24, Pal.Mute, P, new Vector3(Ds.Snap(tc.x + TabPitch / 2), TabY, 0));
            }
            // 효과 띠 (두 줄): 어두운 판 + 윗선 (인첸트 색) + 그 개수일 때 효과 한 줄 + 모으기 줄
            Ui.Rect(enchT, new Vector2(InfoW, BandH), A(Pal.Abyss, .55f), P, new Vector3(InfoX, BandY, 0), "band"); var bandLine = Ui.Rect(enchT, new Vector2(InfoW, .04f), Pal.Line, P + 1, new Vector3(InfoX, BandY + BandH / 2 - .02f, 0), "bandline");
            var effT = Gfx.TextS(enchT, "", Ds.T24, Pal.Ink, P + 1, new Vector3(InfoX, BandY + .16f, 0));
            var collT = Gfx.TextS(enchT, "", Ds.T24, Pal.Mute, P + 1, new Vector3(InfoX, BandY - .18f, 0));   // 모으기 줄: 지금 보유 수 → 걸면 얹히는 효과 (Rules.EnchCollLine). 띠의 둘째 줄, 인첸트 색
            // 걸기 버튼 (큰 나무 버튼): "주사위 N에 걸기" 24 · 4 · 고른 인첸트 이름 24 (그 색) 두 줄. 둘 다 고르기 전에는 무엇이 남았는지 적고 꺼져 있다. 건 뒤에는 "닫기 [Enter]"
            var buyB = new Btn(enchT, Ds.Mid(new Vector2(BuyX, BuyY), Ds.BtnWood), Ds.BtnWood, Pal.Btn, Pal.Ember, P, "buy"); Ui.ArtBox(buyB.box, "shop_carve_btn");
            var buyT = buyB.Label("", Ds.T24, Pal.Ink, new Vector3(0, .17f, 0)); var buyName = buyB.Label("", Ds.T24, Pal.Ember, new Vector3(0, -.11f, 0));
            buyB.enabled = () => done || die >= 0 && sel >= 0; buyB.click = () => buy = true;
            Vector3 TileAt(int i) => new Vector3(tileB[i].center.x, TrayY, 0); Vector3 FaceAt(int r) => new Vector3(dieB[r].center.x + dFaceX, dieB[r].center.y + dFaceY, 0);
            // 고른 것·마우스 올린 것·탭이 바뀔 때 (그리고 걸고 난 뒤): 인첸트 칸, 주사위 칸, 개수 탭, 효과 글, 걸기 버튼
            void Ench()
            {
                int showE = !done && hovE >= 0 ? hovE : sel, target = !done && hovD >= 0 ? hovD : die; bool on;
                for (int i = 0; i < K; i++)
                {
                    on = i == sel; tileB[i].face = on ? Color.Lerp(cardOff, tileCol[i], .3f) : cardOff; tileB[i].edge = on ? tileCol[i] : Ui.Stone; tileB[i].offPos = new Vector3(0, on ? .06f : 0, 0); tileRing[i].color = on ? tileCol[i] : Color.clear;
                    int own = Rules.EnchOwned(S, offer[i]); Ui.Set(tileName[i], Rules.EnchName(offer[i]) + (own > 0 ? " ×" + own : ""));   // 이미 가진 수 (모으기)
                    tileName[i].color = sel < 0 || on || i == showE ? tileCol[i] : Color.Lerp(tileCol[i], Pal.Abyss, .45f);
                }
                selGlow.enabled = sel >= 0; if (sel >= 0) selGlow.transform.localPosition = new Vector3(tileB[sel].center.x, TrayY + .06f, 0);
                for (int r = 0; r < N; r++)
                {
                    string en = Rules.EnchOf(S, r); bool fix = en != null, pre = !fix && r == target && showE >= 0; on = !fix && r == die; Color ec = fix ? Gfx.Hex(Rules.EnchColor(en)) : sel >= 0 ? tileCol[sel] : Pal.Gold, pc = pre ? tileCol[showE] : ec;
                    dfv[r].Set(S.faces[r], false, null, 0); if (fix) dfv[r].Heat(ec, .5f); else if (pre) dfv[r].Heat(pc, .38f);
                    dieB[r].face = fix ? Color.Lerp(cardOff, ec, .16f) : on ? Color.Lerp(cardOff, ec, .22f) : cardOff; dieB[r].edge = fix || on ? ec : Ui.Stone; dRing[r].color = on ? ec : Color.clear;
                    Ui.Set(dLab[r], fix ? Rules.EnchName(en) + (dw >= 1.3f ? " 고정" : "") : dw >= 1f ? "주사위 " + (r + 1) : (r + 1).ToString()); dLab[r].color = fix ? ec : Pal.Ink;
                    dBadge[r].enabled = fix || pre; dEmpty[r].enabled = !fix && !pre; if (fix || pre) { dBadge[r].sprite = EnchIcon.Get(fix ? en : offer[showE]); dBadge[r].color = Color.white; }
                }
                string ek = showE >= 0 ? offer[showE] : null, et = ek != null ? Rules.EnchTier(ek, tier) : "인첸트를 고르면 여기에 효과가 보인다"; Color ecol = showE >= 0 ? tileCol[showE] : Pal.Line;
                Ui.Set(capT, ek != null ? "족보에 든 " + Rules.EnchName(ek) + " 주사위" : "족보에 든 인첸트 주사위"); bandLine.color = ecol;
                for (int n = 0; n < 3; n++) { on = n + 1 == tier; tabLit[n].color = on ? A(showE >= 0 ? ecol : Pal.Mute, .45f) : Color.clear; tabT[n].color = on ? Pal.Ink : ek == null || Rules.EnchTierLv(ek, n + 1) > 0 ? Pal.Mute : Pal.Line; }
                Ui.Set(effT, et); effT.color = ek != null && Rules.EnchTierLv(ek, tier) > 0 ? Pal.Ink : Pal.Mute; effT.transform.localScale = Vector3.one * Mathf.Min(1, (InfoW - .4f) / Mathf.Max(.01f, Ui.TextW(et, Ds.T24)));
                string ct = ek != null ? Rules.EnchCollLine(S, ek, !done) : ""; Ui.Set(collT, ct); collT.color = showE >= 0 ? Color.Lerp(ecol, Pal.Ink, .25f) : Pal.Mute; collT.transform.localScale = Vector3.one * Mathf.Min(1, (InfoW - .4f) / Mathf.Max(.01f, Ui.TextW(ct, Ds.T24)));
                // 걸기 버튼: 글자 자리 = 버튼 면 가운데 (두 줄 .17 / -.11, 한 줄 .03)
                string l1, l2; Color c2 = sel >= 0 ? tileCol[sel] : Pal.Mute;
                if (done) { l1 = "닫기 [Enter]"; l2 = ""; }
                else if (die >= 0 && sel >= 0) { l1 = "주사위 " + (die + 1) + "에 걸기"; l2 = Rules.EnchName(offer[sel]) + " 인첸트"; }
                else if (sel >= 0) { l1 = "걸 주사위를 고른다"; l2 = Rules.EnchName(offer[sel]) + " 인첸트"; }
                else if (die >= 0) { l1 = "주사위 " + (die + 1); l2 = "인첸트를 고른다"; }
                else { l1 = "인첸트와 주사위를"; l2 = "하나씩 고른다"; }
                Ui.Set(buyT, l1); Ui.Set(buyName, l2); buyName.color = c2; buyT.transform.localPosition = new Vector3(0, l2 == "" ? .03f : .17f, 0);
            }
            int EnchKey() => sel + 8 * (die + 1) + 128 * (hovE + 1) + 1024 * (hovD + 1) + 16384 * tier + (done ? 1 << 18 : 0);

            // 화면이 바뀔 때 (그리고 값을 내거나 일을 한 뒤): 제목 · 닫기 · 뒤로 · 안내 · 묶음 켜고 끄기 (숨은 쪽 버튼은 Tick에서 live = false 라 눌리지 않는다) · 값과 글 새로
            void Step()
            {
                bool canBack = step == StCarve && !carved, canClose = step == StTalk || step == StCarve && carved || step == StEnch && done; string en = doneDie >= 0 ? Rules.EnchOf(S, doneDie) : null;
                Ui.Set(titleT, step == StTalk ? "대장장이" : step == StCarve ? "대장장이 · 눈 새기기" : "대장장이 · 인첸트"); close.root.gameObject.SetActive(canClose); backB.root.gameObject.SetActive(canBack);
                // 새기기 안내 = 원래 줄. 아직 안 새겼고 인첸트도 고를 수 있을 때만 앞에 "새기면 인첸트는 못 건다"를 붙인다
                Ui.Set(hintT, step == StEnch && done ? (en != null ? "주사위 " + (doneDie + 1) + "에 " + Rules.EnchName(en) + " 인첸트를 걸었다 · " : "") + "대장장이의 일은 끝났다 · Esc 닫기" : step == StTalk ? TalkHint
                    : step == StCarve ? (!carved && Rules.CanSmithPay(S, Rules.SmithEnch) ? "한 번 새기면 이번에는 인첸트를 못 건다 · 주사위마다 따로 · 이번 런 한정 · " : "주사위마다 따로 · 새 주사위는 1~3부터 · 이번 런 한정 · ") + keysN
                    : "값은 냈다 · 인첸트와 주사위를 하나씩 고른다 · 좌우 키 개수 · Enter 걸기 · 한 번 걸면 못 바꾼다");
                hintT.color = step == StEnch && done && en != null ? Gfx.Hex(Rules.EnchColor(en)) : Pal.Mute; hov = -1; warn = 0;
                talkT.gameObject.SetActive(step == StTalk); popT.gameObject.SetActive(step != StTalk); rowsT.gameObject.SetActive(step == StCarve); enchT.gameObject.SetActive(step == StEnch);
                Choice(); for (int q = 0; q < N; q++) Row(q);
                shownKey = EnchKey(); Ench();
            }
            if (step == StEnch && qaPick)   // QA로 고른 모습: 주사위 (없거나 이미 걸렸으면 첫 빈 주사위) · 인첸트 (제안에 없으면 첫 칸)
            {
                die = qaDie >= 0 && qaDie < N && Rules.EnchOf(S, qaDie) == null ? qaDie : -1; for (int r = 0; r < N && die < 0; r++) if (Rules.EnchOf(S, r) == null) die = r;
                sel = Mathf.Max(0, System.Array.IndexOf(offer, qaSel));
            }
            Say(done ? "오늘 일은 끝났네.\n조심해서 올라가게." : Why(0) != 0 && Why(1) != 0 ? OptLine(Why(0) == 2 || Why(1) == 2 ? (Why(0) == 2 ? 0 : 1) : 0) : SmithHi[Random.Range(0, SmithHi.Length)]);
            shownStep = step; Step();
            var stage = new ForgeStage(this, panel, SB, true);   // 왼쪽 대장장이·모루, 오른쪽 도가니: 대화 상대라 늘 보인다
            int qaF = 0; bool qaFx = false, instant = Qa.Active || Hud.AutoClick >= 0;   // QA: 말을 한 번에 찍는다 (캡처에 반쯤 찍힌 글이 안 남게)
            StartCoroutine(Tw.Run(.18f, Ease.OutBack, k => { if (panel) panel.localScale = Vector3.one * Mathf.LerpUnclamped(.92f, 1, k); }, panel));
            Ui.Snd("forge_whoosh", 1, .5f);
            yield return null; float fT = Time.unscaledTime;
            while (true)
            {
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); bool canBack = step == StCarve && !carved, canClose = step == StTalk || step == StCarve && carved || step == StEnch && done;
                foreach (var b in btns) b.Tick(m, canClose, dt); backB.Tick(m, canBack, dt); stage.Tick(Time.deltaTime);
                foreach (var b in optBtns) b.Tick(m, step == StTalk, dt); foreach (var b in carveBtns) b.Tick(m, step == StCarve, dt);
                foreach (var b in tileBtns) b.Tick(m, step == StEnch && !done, dt); foreach (var b in dieBtns) b.Tick(m, step == StEnch && !done, dt); foreach (var b in enchBtns) b.Tick(m, step == StEnch, dt); buyB.Tick(m, step == StEnch, dt);
                if (qaRow >= 0 && ++qaF == 20) { carve = Mathf.Min(qaRow, N - 1); qaRow = -1; qaFx = true; if (Qa.Active && qaShot != null) Qa.Burst(qaShot, 66, 2); }
                if (qaBuy && step == StEnch && ++qaF == 20) { buy = true; qaBuy = false; qaFx = true; if (Qa.Active) Qa.Burst(qaShot ?? "ENCH_fx", 36, 2); }
                bool esc = Input.GetKeyDown(KeyCode.Escape), fKey = Input.GetKeyDown(KeyCode.F), enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
                // 대화창: 말을 한 글자씩 (누르면 한 번에). 선택지에 마우스를 올리면 그 일을 설명한다. 말하는 동안 대장장이가 까딱인다
                if (step == StTalk)
                {
                    int ho = opt[0].Hover ? 0 : opt[1].Hover ? 1 : -1; if (ho != hovOpt) { hovOpt = ho; if (ho >= 0 && !done) Say(OptLine(ho)); }
                    sayClock += dt; if (instant || enter || Input.GetMouseButtonDown(0)) sayClock = 99;
                    int n = Mathf.Min(say.Length, (int)(sayClock * 42));
                    if (n != sayN) { sayN = n; Ui.Set(sayText, say.Substring(0, n)); if (n < say.Length && n % 3 == 1) Ui.Snd("ui_hover", 1.5f, .25f); }
                    stage.Talking = n < say.Length;
                }
                else stage.Talking = false;
                // 뒤로 (버튼 · Esc · 오른쪽 클릭 · F): 아직 안 새긴 새기기 팝업 → 대화창 (인첸트로 바꿀 수 있다)
                if (canBack && (back || esc || fKey || Input.GetMouseButtonDown(1))) { if (!back) Ui.Snd("ui_click"); step = StTalk; esc = fKey = false; }
                back = false;
                // 닫기 (버튼 · Esc · F): 대화창, 한 번이라도 새긴 새기기 팝업, 인첸트를 건 뒤 (Enter도). 인첸트 값을 내고 걸기 전에는 닫히지 않는다 (낸 값을 버리지 않게): 안내 줄이 잠깐 붉어진다
                if (!canClose) { shut = false; if (step == StEnch && (esc || fKey)) { warn = .8f; Ui.Snd("ui_deny"); } }
                else if (shut || esc || fKey || step == StEnch && done && (enter || buy))
                {
                    shut = buy = false; if (!Rules.ForgeUnused(S, done || carved)) break;   // 한 번이라도 새겼으면 묻지 않는다 (원래대로)
                    bool leave = false; yield return ConfirmLeave("아무것도 하지 않고 떠날까?", "이번 쉼터에서는 대장장이만 들를 수 있다. 떠나면 다음 층으로 올라간다.", "떠난다", "더 둘러본다", a => leave = a);
                    if (leave) break; yield return null; continue;   // 같은 프레임의 Esc로 다시 열리지 않게
                }
                if (warn > 0) { warn -= dt; hintT.color = warn > 0 ? Pal.Red : Pal.Mute; }
                // 숫자 키 (한 프레임에 하나, 지금 화면 것만): 대화창 1·2 (인첸트는 바로 값을 낸다) / 새기기 1~N = 그 주사위 새기기 (누를 때마다 15) / 인첸트 팝업 1~N = 그 주사위 고르기
                for (int r = 0; r < 9 && !done; r++)
                {
                    if (!Input.GetKeyDown(KeyCode.Alpha1 + r) && !Input.GetKeyDown(KeyCode.Keypad1 + r)) continue;
                    if (step == StTalk) { if (r < 2) { go = r; Ui.Snd("ui_click"); } }
                    else if (step == StCarve) { if (r < N) carve = r; }
                    else if (r < N) { pickDie = r; Ui.Snd("ui_click"); }
                    break;
                }
                if (go >= 0)
                {
                    int g = go; go = -1; string kind = g == 0 ? Rules.SmithCarve : Rules.SmithEnch;
                    if (step != StTalk || done) { }
                    else if (!Rules.CanSmithPay(S, kind)) { opt[g].Deny(); Ui.Snd("ui_deny"); Say(OptLine(g)); }
                    else if (g == 0) { Rules.SmithPay(S, kind); step = StCarve; }   // 새기기: 값 없이 팝업만 연다 (값은 새길 때마다). 아직 묶이지 않아 뒤로 돌아올 수 있다
                    else
                    {
                        // 인첸트: 고르는 순간 값을 낸다. 이제 이 방문은 인첸트로 묶인다: 대화창으로 못 돌아가고, 걸 때까지 못 닫는다
                        int before = S.scrap, paidC = Rules.SmithCost(S, kind); Rules.SmithPay(S, kind); step = StEnch;
                        Ui.Snd("scrap_tally"); ScrapCount(sc, before, S.scrap); hud.Sync(S);
                        StartCoroutine(PriceFly(panel, "-" + paidC, new Vector3(OptCostX - .3f, opt[g].center.y + OptCostY, 0), new Vector3(-.02f, ScrapY, 0), B + 90));
                    }
                }
                if (step == StEnch && !done)
                {
                    // Q·W·E = 인첸트 칸, 좌우 = 개수 탭, Enter·Space = 걸기. 마우스를 올린 칸은 미리보기 (hovE · hovD)
                    for (int i = 0; i < K && i < EnchKeys.Length; i++) if (Input.GetKeyDown(EnchKeys[i])) { pickE = i; Ui.Snd("ui_click"); }
                    int dx = (Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKeyDown(KeyCode.LeftArrow) ? 1 : 0);
                    if (dx != 0 && tier + dx >= 1 && tier + dx <= 3) { tier += dx; Ui.Snd("ui_click"); }
                    if (enter) buy = true;
                    if (pickE >= 0) sel = pickE;
                    if (pickDie >= 0) { if (Rules.EnchOf(S, pickDie) != null) { dieB[pickDie].Deny(); Ui.Snd("ui_deny"); } else die = pickDie; }   // 이미 건 주사위: 못 바꾼다
                    hovE = -1; for (int i = 0; i < K; i++) if (tileB[i].Hover) hovE = i;
                    hovD = -1; for (int r = 0; r < N; r++) if (dieB[r].Hover && Rules.EnchOf(S, r) == null) hovD = r;
                    int showE = hovE >= 0 ? hovE : sel, target = hovD >= 0 ? hovD : die; float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 6f);
                    for (int i = 0; i < K; i++) tileIcon[i].color = A(Color.white, sel < 0 || i == sel || tileB[i].Hover ? 1 : .6f);
                    if (sel >= 0) selGlow.color = A(tileCol[sel], .4f + .15f * pulse);
                    if (target >= 0 && showE >= 0 && Rules.EnchOf(S, target) == null) dBadge[target].color = A(Color.white, .55f + .45f * pulse);   // 미리보기 그림은 깜빡인다 (아직 안 걸렸다)
                    if (die >= 0 && sel >= 0) { flowT -= dt; if (flowT <= 0) { flowT = .42f; StartCoroutine(FlowSpark(enchT, TileAt(sel) + new Vector3(0, .06f, 0), FaceAt(die), tileCol[sel], P + 18)); } }
                }
                pickE = pickDie = -1;
                if (shownStep != step)
                {
                    bool pop = step != StTalk; shownStep = step; Step();
                    if (pop) { Ui.Snd("card_deal"); StartCoroutine(Tw.Run(.16f, Ease.OutBack, k => { if (popT) popT.localScale = Vector3.one * Mathf.LerpUnclamped(.94f, 1, k); }, popT)); }
                }
                if (step == StTalk && !done)
                {
                    // 인첸트 선택지의 그림 (칸 70)에 마우스: 안내 줄에 그 인첸트 효과 한 줄
                    int h = -1; float hx = m.x - opt[1].center.x, hy = m.y - opt[1].center.y; for (int i = 0; i < K; i++) if (Mathf.Abs(hx - optIconX[i]) <= .36f && Mathf.Abs(hy) <= .4f) h = i;
                    if (h != hov) { hov = h; Ui.Set(hintT, h < 0 ? TalkHint : Rules.EnchName(offer[h]) + " 인첸트 · " + Rules.EnchDesc(offer[h])); hintT.color = h < 0 ? Pal.Mute : tileCol[h]; }
                }
                if (step == StEnch && shownKey != EnchKey()) { shownKey = EnchKey(); Ench(); }
                if (buy)
                {
                    buy = false; string pick = sel >= 0 ? offer[sel] : null;
                    if (step != StEnch || done) { }
                    else if (die < 0 || sel < 0 || !Rules.CanEnchant(S, die, pick)) { buyB.Deny(); Ui.Snd("ui_deny"); }
                    else
                    {
                        // 걸었다 (값은 고를 때 냈다): 대장장이 일 끝. 연출 (불티가 주사위로 → 망치 → 주사위가 그 색으로, 인첸트 자리에 그림이 박힌다) 뒤 그 칸이 고정으로 바뀌고 닫기만 남는다
                        Rules.Enchant(S, die, pick); done = true; doneDie = die; hovE = hovD = -1; Color ecol = tileCol[sel];
                        if (Game.I != null && Game.I.dice != null) Game.I.dice.Sync(S); hud.Sync(S);
                        if (Hud.AutoClick < 0 || qaFx) { yield return stage.Enchant(TileAt(sel) + new Vector3(0, .06f, 0), FaceAt(die), dfv[die], ecol, tileIcon[sel].transform, dBadge[die]); fT = Time.unscaledTime; }   // 연출 동안 버튼·Esc 안 받음
                        else { Ui.Snd("anvil_strike"); Ui.Snd("forge_whoosh", 1.2f, .6f); }
                        shownStep = step; Step();
                    }
                }
                if (Hud.AutoClick >= 0 && qaRow < 0 && !qaBuy && carve < 0 && Time.unscaledTime - fT >= Hud.AutoClick) break;
                if (carve >= 0)
                {
                    int r = carve; carve = -1;
                    if (step != StCarve || done) { }
                    else if (!Rules.CanCarveRun(S, r)) { rb[r].Deny(); Ui.Snd("ui_deny"); }
                    else
                    {
                        // 새겼다 (그 자리에서 15): 이번 방문은 새기기로 묶인다 (뒤로 → 닫기). 쇠조각이 남으면 계속 새길 수 있다
                        int before = S.scrap, cost = Rules.CarveRunCost(S, r); Rules.CarveRun(S, r); carved = true; shownStep = step; Step();
                        var ft = fv[r].t;
                        if (Hud.AutoClick < 0 || qaFx) { yield return stage.Play(S.faces[r], s, ft, cost, sc, before, S.scrap, new Fader(rowsT)); fT = Time.unscaledTime; }   // 연출 동안 버튼·Esc 안 받음. 연출이 새 눈의 번쩍임·불티까지 다 보여 주므로 끝난 뒤에는 더 뿌리지 않는다 (끝 장면에 불티가 남지 않게)
                        else
                        {
                            // 연출 없이 (자동 진행): 소리 · 숫자 · 눈이 살짝 튀고 불티
                            Ui.Snd("anvil_strike"); Ui.Snd("forge_whoosh", 1.2f, .6f); ScrapCount(sc, before, S.scrap);
                            StartCoroutine(Tw.Run(.25f, Ease.OutBack, k => { if (ft) ft.localScale = Vector3.one * Mathf.LerpUnclamped(1.35f, 1, k); }, ft));
                            Gfx.Burst(new Vector3(ft.position.x, ft.position.y, Layout.ZOverlay), Pal.Ember, 14, 4, .14f, .5f, .6f, B + 90);
                        }
                        if (Game.I != null && Game.I.dice != null) Game.I.dice.Sync(S); hud.Sync(S);
                    }
                }
                yield return null;
            }
            Ui.Snd("ui_click"); Destroy(root.gameObject); active--;
        }
    }
}
