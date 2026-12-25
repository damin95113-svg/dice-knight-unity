// 층 사이 쉼터 (사용자 2026-12-21, 12-23 주사위): 영수증 → 1·2·3 주사위로 황금마차 / 대장장이 / 보물상자 중 하나.
// 황금마차: 상점 주인(임시로 황금 고블린 그림)이 판다. 1 물약 · 2 네잎클로버 · 3·4·5 유물 · 리롤 10 · 첫 방문 안내창. 눈 새기기·인첸트는 대장장이에서만 (Forge, 인첸트 아이콘은 EnchIcon.cs).
// Overlays의 partial: active·NewRoot·DiscardStep·CardIn을 같이 쓴다. 규칙은 Core/Shop.cs (Rules.OpenShop/Buy/RerollShop/LeaveShop/CarveRun).
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays
    {
        public static int QaTip = -1;   // QA 훅 (일렬 좌판에선 안 씀, QaScript 호환)
        class ShopSlot { public Btn b; public Transform cg, pg; public TextMesh price, soldT; public SpriteRenderer dia; }
        const float ShopCY = .16f;   // card_shop 188칸(짝수). 6칸 카드(169칸)는 .15
        static readonly Vector3 KeeperPos = new Vector3(-7.3f, .35f, 0), BubblePos = new Vector3(-7.3f, 2.75f, 0), ScrapPos = new Vector3(7.08f, 4.08f, 0);   // 쇠조각 칩 면(6.51~8.79, 그림 중심보다 3px 위) 안: 12 · 마름모 · 8 · 숫자 36 … 이름 24 · 12
        static readonly string[] KeeperHi = { "황금마차에 어서 옵쇼!", "쇠조각만 있으면 뭐든 드립죠.", "오늘 물건은 쓸 만합니다요.", "둘러보세요. 흥정은 안 받습니다요.", "유물은 귀하신 몸이라 좀 비쌉죠." };
        static readonly string[] KeeperThx = { "탁월한 안목이십니다요!", "잘 쓰시라굽쇼.", "거래 감사합니다요." };

        // ───────────────────────── 층 사이 쉼터: 주사위로 셋 중 하나 (Game.BetweenFloors → Hud.FloorBreak → 여기, 굴림 화면은 BreakView.cs) ─────────────────────────
        public IEnumerator FloorBreak(State S)
        {
            Rules.PayFloor(S); hud.Sync(S);
            if (!Qa.Active) yield return Receipt(S);   // 지난 쉼터 뒤 번 쇠조각 (층 쇠조각 포함)
            Rules.MarkReceipt(S);
            string dest;
            if (Rules.RestBreak(S.stage)) { bool rest = false; yield return RestChoice(S, r => rest = r); dest = rest ? Rules.BreakRest : Rules.BreakSmith; }   // 보스 앞: 휴식 / 대장장이 고르기 (사용자 2026-12-25)
            else { int roll = 1; yield return BreakRoll(S, r => roll = r); dest = Rules.BreakOf(roll); }   // 1 황금마차 · 2 대장장이 · 3 보물상자 (사용자 2026-12-23)
            StartCoroutine(DropBreakDim());
            if (dest == Rules.BreakRest) { hud.Sync(S); yield break; }
            if (dest == Rules.BreakShop) yield return Shop(S);
            else if (dest == Rules.BreakSmith) yield return Forge(S);
            else yield return BreakChest(S);
            hud.Sync(S);
        }

        // 쇠조각 숫자를 .3초 동안 세어 내린다
        void ScrapCount(TextMesh t, int from, int to) { if (t) StartCoroutine(Tw.Run(.3f, Ease.OutCubic, k => { if (t) Gfx.SetText(t, Mathf.RoundToInt(Mathf.Lerp(from, to, k)).ToString()); }, t)); }
        // 값표가 쇠조각 쪽으로 날아가며 흐려진다
        IEnumerator PriceFly(Transform p, string s, Vector3 from, Vector3 to, int order)
        {
            var t = Gfx.TextS(p, s, Ds.T36, Pal.Ember, order, from); var tr = t.transform;
            yield return Tw.Run(.3f, Ease.InCubic, k => { if (!tr) return; tr.localPosition = Vector3.Lerp(from, to, k); t.color = A(Pal.Ember, 1 - .7f * k); }, t);
            if (t) Destroy(t.gameObject);
        }

        // ───────────────────────── 상점 (Hud.Shop → 여기) ─────────────────────────
        public IEnumerator Shop(State S)
        {
            var items = Rules.OpenShop(S); hud.Sync(S); int n = items.Count;
            active++; var root = NewRoot("shop"); const int B = 100; bool live = false;
            var dim = Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, 0), B);
            var og = Gfx.Go("shop", root).transform;   // 유물 교체 단계에서 통째로 숨긴다
            Gfx.TextS(og, "황금마차", Ds.D72, Pal.Gold, B + 10, new Vector3(0, 4.05f, 0));   // 제목 72 · 12 · 부제 24
            Gfx.Text(og, "1~" + n + " 키 사기 · R 리롤 · Space 떠나기", Ds.T24, Pal.Mute, B + 10, new Vector3(0, 3.45f, 0));
            // 보유 쇠조각
            Ui.ArtBox(Ui.MakeBox(og, new Vector2(2.76f, 1.02f), Pal.Panel, Pal.Ember, B + 10, new Vector3(7.7f, 4.05f, 0)), "shop_scrap_chip");   // 오른쪽 여백 52, 위 84
            Ui.Diamond(og, .26f, Pal.Ember, B + 14, new Vector3(6.82f, 4.08f, 0));
            var scrapT = Gfx.TextS(og, S.scrap.ToString(), Ds.T36, Pal.Ember, B + 14, ScrapPos, TextAnchor.MiddleLeft);
            Gfx.Text(og, "쇠조각", Ds.T24, Pal.Mute, B + 14, new Vector3(8.67f, 4.08f, 0), TextAnchor.MiddleRight);

            var btns = new List<Btn>(); var slots = new ShopSlot[n]; int want = -1; bool wantReroll = false, wantLeave = false;
            bool six = n > 5;   // 6칸이면 카드를 좁혀 대장장이와 안 겹치게
            var ShopCard = six ? new Vector2(2.2f, 3.38f) : new Vector2(2.44f, 3.76f); float ShopPitch = ShopCard.x + (six ? Ds.S12 : Ds.S20), ShopCX = six ? 1.9f : 1.3f, ShopY = six ? .15f : ShopCY;   // 카드 그림(card_shop6/card_shop) 크기 그대로
            float hw = ShopCard.x / 2, hh = ShopCard.y / 2;
            // 카드 내용 (리롤하면 다시 그린다)
            void Fill(int i)
            {
                var s = slots[i]; var it = items[i]; if (s.cg) Destroy(s.cg.gameObject);
                // 카드 안쪽 면(위 hh-.42 ~ 가격 홈) 세로 배치: 8 · 꼬리표 24 · 4 · 그림 72 · 8 · 이름 24 · 8 · 선 2 · 12 · 설명 24 (3줄까지 줄 32) · 8 (Ds 여백)
                const float TagY = .62f, IconY = 1.14f, Icon = .72f, NameY = 1.7f, RuleY = 1.91f, DescTop = 2.04f, DescBot = .82f;
                var cg = s.cg = Gfx.Go("c", s.b.root).transform; var ig = Gfx.Go("icon", cg, new Vector3(0, hh - IconY, 0)).transform;
                string name, desc, tag; Color edge, tagCol = Pal.Mute;
                if (it.kind == "relic")
                {
                    var d = Rules.Relic(it.id); int r = Mathf.Clamp(Rules.Rarity(it.id), 0, Rules.RarityName.Length - 1); edge = tagCol = RareCol(r);
                    name = d.name; desc = Ui.Desc(d.desc); tag = Rules.RarityName[r] + (string.IsNullOrEmpty(d.tag) ? "" : " · " + d.tag);
                    if (r == 2) Gfx.GlowSpr(cg, Pal.Gold, 3.2f, B + 19);   // 전설: 은은한 금빛
                    if (PxArt.Icon(ig, "relic_" + d.id, Icon, B + 24) == null) Ui.LetterTile(ig, Icon, Gfx.Hex(d.color), Ui.First(d.name), B + 24);
                }
                else if (it.kind == "die")
                {
                    edge = Pal.Blue; name = Rules.DieName(it.id); desc = Ui.Desc(Rules.DieDesc(it.id) + " (" + Rules.DieTurns(it.id) + "회 사용)"); tag = "임시 주사위";
                    var dd = new Ui.Die2D(ig, Icon - .08f, B + 23, default); dd.Set(it.id == "low" ? 2 : it.id == "high" ? 5 : it.id == "reset" ? 1 : 3);
                }
                else if (it.kind == "clover")
                {
                    edge = Pal.Green; name = "네잎클로버"; tag = "행운";
                    desc = Ui.Desc("행운 +1: 게이지 끝 칸으로 노린 눈이 더 잘 나온다 (" + S.luck + " → " + Mathf.Min(Rules.LuckMax, S.luck + 1) + ")");
                    Gfx.Spr(ig, Ui.Clover(), Color.white, B + 24, default, "clover").transform.localScale = Vector3.one * 2;
                }
                else
                {
                    edge = Pal.Green; name = "회복 물약"; int amt = Rules.PotionAmt(S); tag = "소모품";
                    desc = Ui.Desc("체력 " + amt + " 회복 (" + S.hp + " → " + Mathf.Min(S.max, S.hp + amt) + ")");
                    Ui.Disc(ig, .52f, Pal.Green, B + 24, new Vector3(0, -.1f, 0)); Ui.Rect(ig, new Vector2(.16f, .2f), Pal.Mute, B + 24, new Vector3(0, .22f, 0));
                    Ui.Rect(ig, new Vector2(.24f, .08f), Pal.Ivory, B + 25, new Vector3(0, .32f, 0)); Ui.Disc(ig, .12f, A(Pal.Ivory, .7f), B + 25, new Vector3(-.1f, -.04f, 0));
                }
                s.b.edge = edge;
                Gfx.Text(cg, tag, Ds.T24, tagCol, B + 24, new Vector3(hw - .34f, hh - TagY, 0), TextAnchor.MiddleRight);
                var nT = Gfx.TextS(cg, Ui.Fit(name, Ds.T24, ShopCard.x - .5f), Ds.T24, Pal.Ink, B + 24, new Vector3(0, hh - NameY, 0));
                var rl = Ui.Rect(cg, new Vector2(ShopCard.x - .68f, .02f), A(Pal.Line, .9f), B + 24, new Vector3(0, hh - RuleY, 0));   // 이름과 설명 사이 구분선
                var dT = Gfx.Text(cg, "", Ds.T24, Pal.Ink, B + 24, new Vector3(0, hh - DescTop, 0), TextAnchor.UpperCenter); Ui.DescFit(dT, desc, ShopCard.x - .5f, 2 * hh - DescTop - DescBot);
                HoverFace(s.b, ig, nT, name, rl.transform, dT, desc, ShopCard.x - .5f, B + 24, new Vector4(hh - IconY, hh - NameY, hh - RuleY, hh - DescTop), new Vector4(hh - 1.02f, hh - 1.38f, hh - 1.5f, hh - 1.6f), -hh + DescBot);   // 호버: 유물 카드와 같은 전환
            }
            // 값표·팔림 표시 (쇠조각이 바뀔 때마다)
            void Price(int i)
            {
                var s = slots[i]; var it = items[i]; s.soldT.gameObject.SetActive(it.sold); s.pg.gameObject.SetActive(!it.sold); if (it.sold) return;
                bool full = it.kind == "potion" && S.hp >= S.max, cfull = it.kind == "clover" && S.luck >= Rules.LuckMax; full |= cfull;
                string txt = cfull ? "행운 가득" : full ? "체력 가득" : it.price.ToString(); bool dia = !full;
                Gfx.SetText(s.price, txt); s.price.color = full ? Pal.Mute : S.scrap >= it.price ? Pal.Ember : Pal.Red;
                float tw = Ui.TextW(txt, Ds.T24); s.price.transform.localPosition = new Vector3(dia ? .16f : 0, 0, 0);   // 마름모 24 · 8 · 값 을 한 묶음으로 가운데
                s.dia.enabled = dia; s.dia.transform.localPosition = new Vector3(-tw / 2 - .04f, 0, 0); s.dia.color = s.price.color;
            }
            for (int i = 0; i < n; i++)
            {
                int ii = i; var s = slots[i] = new ShopSlot();
                var b = s.b = new Btn(og, new Vector2(Ds.Snap(ShopCX + (i - (n - 1) / 2f) * ShopPitch), ShopY), ShopCard, Pal.Panel, Pal.Line, B + 20, "card"); Ui.ArtBox(b.box, six ? "card_shop6" : "card_shop");
                b.hoverLift = .12f; b.hoverScale = 1.04f; b.enabled = () => live && !items[ii].sold; b.click = () => { if (want < 0) want = ii; };
                Gfx.Text(b.root, "[" + (i + 1) + "]", Ds.T24, Pal.Mute, B + 24, new Vector3(-hw + .34f, hh - .62f, 0), TextAnchor.MiddleLeft);
                s.pg = Gfx.Go("price", b.root, new Vector3(0, -hh + (six ? .56f : .6f), 0)).transform;   // 그림 아래 가격 홈 가운데
                s.dia = Ui.Diamond(s.pg, .17f, Pal.Ember, B + 26); s.price = Gfx.TextS(s.pg, "", Ds.T24, Pal.Ember, B + 26);
                s.soldT = Gfx.TextS(b.root, "팔림", Ds.D48, Pal.Mute, B + 31, new Vector3(0, .2f, 0)); s.soldT.transform.localEulerAngles = new Vector3(0, 0, 12);
                Fill(i); Price(i); btns.Add(b); b.offPos = new Vector3(0, -8, 0); b.scaleX = 0; StartCoroutine(CardIn(b, i));
            }

            // 상점 주인 (임시 그림: 황금 고블린, 전용 그림은 나중에) + 말풍선
            var glow = Gfx.GlowSpr(og, Pal.Gold, 4.6f, B + 9, KeeperPos);
            var kSr = Gfx.Spr(og, null, Color.white, B + 13, KeeperPos, "keeperSpr");
            if (!PxArt.Show(kSr, "mon_goldgob", 2.6f)) { kSr.enabled = false; Ui.LetterTile(Gfx.Go("keeperTile", og, KeeperPos).transform, 1.6f, Pal.Gold, "상", B + 13); }
            Gfx.Text(og, "상점 주인", Ds.T24, Pal.Mute, B + 14, KeeperPos + new Vector3(0, -1.75f, 0));
            var bub = Gfx.Go("bubble", og, BubblePos + new Vector3(-.01f, 0, 0)).transform;   // 그림 197x85 (홀수 칸), 왼쪽 여백 32
            Ui.ArtBox(Ui.MakeBox(bub, new Vector2(3.94f, 1.7f), Pal.Panel, Pal.Ember, B + 10), "shop_bubble");   // 꼬리는 그림에 있다
            var sayT = Gfx.Text(bub, "", Ds.T24, Pal.Ink, B + 14, new Vector3(0, -.17f, 0));   // 면(꼬리 아래 3.72 x 1.16) 가운데
            void Say(string line)
            {
                Ui.Set(sayT, Ui.Wrap(line, Ds.T24, 3.72f - 2 * Ds.S12));
                StartCoroutine(Tw.Run(.15f, Ease.OutBack, k => { if (bub) bub.localScale = Vector3.one * Mathf.LerpUnclamped(.9f, 1, k); }, bub));
            }
            Say(KeeperHi[Random.Range(0, KeeperHi.Length)]);

            // 아래 버튼: 리롤 · 떠나기
            // 카드 줄 가운데(ShopCX)에 맞춘 한 쌍: 보조 나무 2.44 · 20 · 진행 금 2.8 (글자 줄 높이 같게). 나무 면 ±1.03 안: 12 · 리롤 … 마름모 · 값 … [R] · 12
            const float PairW = 2.44f + Ds.S20 + 2.8f, BtnY = -3.11f;
            var rBtn = new Btn(og, new Vector2(ShopCX - PairW / 2 + 1.22f, BtnY + .03f), Ds.BtnWoodS, Pal.Btn, Pal.Line, B + 10, "reroll");
            Ui.ArtBox(rBtn.box, "shop_carve_btn_s"); rBtn.Label("리롤", Ds.T24, Pal.Ink, new Vector3(-.9f, .01f, 0), TextAnchor.MiddleLeft); Ui.Diamond(rBtn.root, .16f, Pal.Ember, B + 13, new Vector3(-.1f, .02f, 0));
            rBtn.Label(Rules.ShopReroll.ToString(), Ds.T24, Pal.Ember, new Vector3(.1f, .01f, 0), TextAnchor.MiddleLeft); rBtn.Label("[R]", Ds.T24, Pal.Mute, new Vector3(.9f, .01f, 0), TextAnchor.MiddleRight);
            rBtn.enabled = () => live && Rules.CanRerollShop(S); rBtn.click = () => wantReroll = true; btns.Add(rBtn);
            var lBtn = new Btn(og, new Vector2(ShopCX + PairW / 2 - 1.4f, BtnY), Ds.BtnGold, Pal.Gold, Pal.Dark(Pal.Gold), B + 10, "leave"); Ui.ArtBox(lBtn.box, "start_btn");   // 금 버튼 그림
            var lLab = lBtn.Label("", Ds.T24, Pal.Pip, Ds.At(Ds.GoldLabel, Ds.T24));   // 확인 창의 "떠나기 [Enter]"와 같은 한 줄
            lBtn.enabled = () => live; lBtn.click = () => wantLeave = true; btns.Add(lBtn);
            void LeaveLabel() => Ui.Set(lLab, "떠나기 [Space]");
            void Refresh() { for (int i = 0; i < n; i++) Price(i); LeaveLabel(); Ui.Set(scrapT, S.scrap.ToString()); }
            LeaveLabel();
            foreach (var bb in new[] { rBtn, lBtn }) { bb.offPos = new Vector3(0, -1.5f, 0); StartCoroutine(Tw.Run(.3f, Ease.OutBack, k => bb.offPos = new Vector3(0, -1.5f * (1 - k), 0))); }
            StartCoroutine(Tw.Run(.25f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * k)));

            float t0 = Time.unscaledTime, autoT = -1; bool tipDone = Meta.Tip("tip_shop"); int auto = 0;
            while (true)
            {
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); float now = Time.unscaledTime;
                live = now - t0 > .5f + .08f * n;
                foreach (var b in btns) b.Tick(m, true, dt);
                glow.color = A(Pal.Gold, .14f + .05f * Mathf.Sin(now * 2f));
                if (!live) { yield return null; continue; }
                // 첫 방문 안내
                if (!tipDone) { tipDone = true; live = false; yield return ShopTip(S); yield return null; autoT = Time.unscaledTime; continue; }
                if (autoT < 0) autoT = now;
                for (int i = 0; i < n; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) want = i;
                if (Input.GetKeyDown(KeyCode.R)) wantReroll = true;
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) wantLeave = true;
                // QA 자동 진행: 살 수 있는 첫 물건 하나 → 떠나기
                if (Hud.AutoClick >= 0 && now - autoT >= Mathf.Max(.3f, Hud.AutoClick))
                {
                    autoT = now;
                    if (auto++ == 0) { for (int i = 0; i < n; i++) if (Rules.CanBuy(S, i)) { want = i; break; } if (want < 0) wantLeave = true; }
                    else wantLeave = true;
                }

                if (wantReroll)
                {
                    wantReroll = false;
                    if (!Rules.CanRerollShop(S)) { rBtn.Deny(); Ui.Snd("ui_deny"); if (S.scrap < Rules.ShopReroll) Say("리롤도 공짜는 아닙죠."); }
                    else
                    {
                        int before = S.scrap; var flip = new bool[n]; for (int i = 0; i < n; i++) flip[i] = !items[i].sold && (items[i].kind == "relic" || items[i].kind == "die");
                        Rules.RerollShop(S); Ui.Snd("card_deal"); ScrapCount(scrapT, before, S.scrap); hud.Sync(S); Say("새 물건 꺼내 왔습니다요.");
                        StartCoroutine(PriceFly(og, "-" + Rules.ShopReroll, rBtn.root.localPosition + new Vector3(0, .5f, 0), ScrapPos, B + 40));
                        live = false;
                        for (int i = 0; i < n; i++)
                        {
                            if (!flip[i]) continue; var b = slots[i].b; int ii = i;
                            StartCoroutine(Flip(b, .06f * i, () => { Fill(ii); Price(ii); }));
                        }
                        float tw = Time.unscaledTime; while (Time.unscaledTime - tw < .3f + .06f * n) { foreach (var b in btns) b.Tick(new Vector2(99, 99), false, Time.unscaledDeltaTime); yield return null; }
                        Refresh(); Ui.Set(scrapT, S.scrap.ToString()); autoT = Time.unscaledTime;
                    }
                }
                if (want >= 0)
                {
                    int i = want; want = -1; var it = items[i];
                    if (!Rules.CanBuy(S, i))
                    {
                        slots[i].b.Deny(); Ui.Snd("ui_deny");
                        if (!it.sold) Say(it.kind == "potion" && S.hp >= S.max ? "멀쩡하신데 물약은 왜요?" : it.kind == "clover" && S.luck >= Rules.LuckMax ? "행운은 이미 가득입죠." : "쇠조각이 모자라십니다요.");
                    }
                    else
                    {
                        string drop = null; bool ok = true;
                        if (Rules.NeedsDrop(S, i))   // 유물 칸이 가득 → 버릴 유물 고르기. Esc = 사지 않음
                        {
                            live = false; og.gameObject.SetActive(false);
                            yield return DiscardStep(root, S, Rules.Relic(it.id), r => drop = r, B);
                            og.gameObject.SetActive(true); yield return null; ok = drop != null; if (!ok) Ui.Snd("ui_click");
                        }
                        int before = S.scrap, price = it.price; string kind = it.kind;
                        if (ok && Rules.Buy(S, i, drop))
                        {
                            var s = slots[i]; Ui.Snd(kind == "potion" ? "heal_chime" : "relic_get");
                            if (price > 0) StartCoroutine(PriceFly(og, "-" + price, s.b.root.localPosition + s.pg.localPosition, ScrapPos, B + 40));
                            ScrapCount(scrapT, before, S.scrap);
                            Gfx.Burst(new Vector3(s.b.center.x, s.b.center.y, Layout.ZOverlay), kind == "potion" ? Pal.Green : Pal.Gold, 12, 4, .14f, .5f, .5f, B + 40);
                            StartCoroutine(Flip(s.b, 0, () => Price(i)));
                            hud.Sync(S); Say(KeeperThx[Random.Range(0, KeeperThx.Length)]);
                            for (int k = 0; k < n; k++) if (k != i) { if (S.shop[k].kind == "potion" && !S.shop[k].sold) Fill(k); Price(k); }   // 산 뒤 다른 물건 값·살 수 있는지 다시 표시
                            LeaveLabel(); autoT = Time.unscaledTime;
                        }
                        else if (ok) { slots[i].b.Deny(); Ui.Snd("ui_deny"); }
                    }
                }
                if (wantLeave)
                {
                    wantLeave = false; if (!Rules.ShopUnused(S)) break;
                    bool go = false; yield return ConfirmLeave("아무것도 사지 않고 떠날까?", "이번 쉼터에서는 상점만 들를 수 있다. 떠나면 다음 층으로 올라간다.", "떠난다", "더 둘러본다", r => go = r);
                    if (go) break; autoT = Time.unscaledTime;
                }
                yield return null;
            }
            // 퇴장
            live = false; Ui.Snd("ui_click");
            foreach (var b in btns) { var bb = b; StartCoroutine(Tw.Run(.2f, Ease.InCubic, k => bb.offPos = new Vector3(0, -9 * k, 0))); }
            float tt = Time.unscaledTime; while (Time.unscaledTime - tt < .2f) { foreach (var b in btns) b.Tick(new Vector2(99, 99), false, Time.unscaledDeltaTime); yield return null; }
            og.gameObject.SetActive(false);
            yield return Tw.Run(.2f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * (1 - k)));
            Rules.LeaveShop(S);
            hud.Sync(S); Destroy(root.gameObject); active--;
        }
        // 카드 뒤집기: 반쯤 접혔을 때 mid() (내용 바꾸기)
        IEnumerator Flip(Btn b, float delay, System.Action mid)
        {
            if (delay > 0) yield return Tw.Wait(delay);
            yield return Tw.Run(.12f, Ease.InCubic, k => b.scaleX = 1 - k);
            mid(); Ui.Snd("card_deal", 1.1f, .6f);
            yield return Tw.Run(.14f, Ease.OutBack, k => b.scaleX = k);
            b.scaleX = 1;
        }

        // ───────────────────────── 대장장이: 눈 새기기 · 인첸트 (이번 런 한정) ─────────────────────────
        public IEnumerator QaForge(State S) => Forge(S);   // QA 캡처용
        public static int QaForgeStep, QaEnchDie = -1, QaEnchTier; public static string QaEnchSel;   // QA: 열 화면 (0 고르기 · 1 새기기 · 2 인첸트 걸 주사위 · 3 인첸트 고르기). 2·3은 열면서 인첸트 값 30을 낸다 (쇠조각이 모자라면 고르기 화면에 남는다). 1은 값 없이 연다 (새길 때마다 15). 3일 때: 주사위 번호 (0부터, -1 = 첫 빈 주사위) · 고른 인첸트 (제안에 없으면 첫 칸) · 개수 탭 (1~3, 0이면 2)
        public IEnumerator QaConfirm() { Hud.AutoClick = -1; return ConfirmLeave("그냥 떠날까요?", "아직 쇠조각이 남았다. 이대로 떠나면 다음 상점까지 쓸 수 없다.", "떠나기", "더 둘러보기", _ => { }); }
        // 대장장이는 한 번 들를 때 새기기·인첸트 중 한쪽만 해 준다 (사용자 2026-12-26 "선택지는 두개: 새기기 or 인챈트하기", 규칙은 Rules.SmithPay · SmithTied).
        // 새기기는 원래 화면 그대로 (사용자 2026-12-26 "눈금 해금은 있는돈 다 털 수 있게끔. 대신 한번당 15원. 원래 UI대로"): 주사위 줄마다 "눈 N 새기기" 버튼 + 값, 누를 때마다 15를 내고 쇠조각이 닿는 만큼 몇 번이든.
        // 인첸트는 고르는 순간 30을 낸다 (사용자 2026-12-26 "인챈트는 선택시 30 사용"): 그 뒤 주사위·인첸트를 고르는 데는 값이 없다.
        // 창을 덮지 않고 같은 판 안에서 화면을 바꾼다 (사용자 2026-12-25 "같은 테두리에 새 화면"):
        //   고르기 (StChoice) ─ 새기기 (StCarve): 주사위 줄에서 누르면 새긴다 (모루 연출). 고르는 데는 값이 없다
        //                    └ 인첸트 걸 주사위 (StDie, 여기 올 때 30) ⇄ 인첸트 (StEnch): 정사각 아이콘 트레이 · 이름 · 1 > 2 > 3 · 효과 · 걸기 (사용자 2026-12-26 "주사위 선택 후 인첸트로")
        //   새기기: 아직 안 새겼으면 뒤로 = 고르기 화면 (인첸트로 바꿀 수 있다). 한 번 새기면 (carved) 이번 방문은 새기기로 묶여 뒤로가 닫기로 바뀐다 (언제든 닫는다)
        //   인첸트: 값을 낸 뒤에는 고르기 화면으로 못 돌아가고, 걸 때까지 닫기도 없다 (낸 값을 모르고 버리지 않게). 뒤로는 인첸트 → 주사위 사이에서만. 걸면 (done) 결과만 남고 닫기만 된다
        //   쇠조각이 모자라거나 맡길 주사위가 없는 쪽은 처음부터 못 고른다 (까닭을 적는다)
        IEnumerator Forge(State S)
        {
            active++; var root = NewRoot("forge"); const int B = 160, StChoice = 0, StCarve = 1, StDie = 2, StEnch = 3;
            bool shut = false, back = false, buy = false, done, carved; int carve = -1, go = -1, pickDie = -1, die = -1, doneDie = -1, shownStep = -1, hov = -1, step; float warn = 0; var btns = new List<Btn>();
            int qaRow = QaCarveRow, qaStep = qaRow >= 0 ? StCarve : Mathf.Clamp(QaForgeStep, StChoice, StEnch), qaDie = QaEnchDie, qaTier = QaEnchTier; string qaSel = QaEnchSel, qaShot = QaFxShot;
            QaCarveRow = -1; QaFxShot = null; QaForgeStep = 0; QaEnchDie = -1; QaEnchSel = null; QaEnchTier = 0;   // QA 플래그는 열 때 한 번만 읽고 지운다 (먼저 열린 창이 가져가지 않게). QaCarveRow가 있으면 새기기 화면으로 연다
            if (qaStep >= StDie && !Rules.SmithUsed(S)) Rules.SmithPay(S, Rules.SmithEnch);   // QA: 인첸트 화면들은 값을 낸 상태로만 있다 (새기기 화면은 값 없이 열린다)
            // 다시 열렸을 때: 이번 방문에 새긴 적이 있으면 새기기 화면부터 (carved), 인첸트 값을 내고 아직 안 걸었으면 주사위 화면부터 (화면이 못 닫게 막지만 안전하게). 인첸트를 이미 걸었으면 고르기 화면에 "이미 맡겼다"
            carved = Rules.SmithTied(S, Rules.SmithCarve); done = Rules.SmithTied(S, Rules.SmithEnch) && S.smithDone;
            step = Rules.SmithPaid(S, Rules.SmithEnch) ? (qaStep == StEnch ? StEnch : StDie) : carved || qaStep == StCarve && !Rules.SmithUsed(S) ? StCarve : StChoice; hud.Sync(S);
            // 주사위마다 한 줄 (사용자 2026-12-20). 4개부터 두 단, 줄이 많으면 줄을 줄인다. Btn 판정이 panel 좌표라 부모를 늘이지 않고 크기를 직접 곱한다
            Rules.SyncFaces(S); int N = Rules.OwnedDice(S), cols = N > 3 ? 2 : 1, rows = (N + cols - 1) / cols;
            // 통짜 판 그림 하나 (shop_forge_panel 18.8 x 7.58, 중심 y .01). 안쪽 면 좌우 -8.90 ~ 8.92, 위 2.94 ~ 아래 가운데 장식 -2.84
            // 세로: 20 · 쇠조각 36 · 32 · 화면 묶음 (AreaTop 2.06 ~ AreaBot -2.2, 가운데) · 32 · 안내 24 · 8. 가로는 주사위 3개까지 대장장이·도가니 사이 (-5.6 ~ 5.6), 4개부터는 둘이 숨어 판 폭을 다 쓴다
            const float AreaTop = 2.06f, AreaBot = -2.2f, ScrapY = 2.56f, HintY = -2.64f, TitleY = 3.37f;
            float s = cols == 1 ? 1 : Mathf.Min(.8f, 5f / ((rows - 1) * 1.7f + 1)), lw = cols == 1 ? 1.2f : 1.04f, bg = cols == 1 ? Ds.S20 : Ds.S12, bw = cols == 1 ? 3.1f : 2.44f * s / .8f;
            float colW = lw + s + bg + bw, pitch = Ds.Snap(Mathf.Min(s + Ds.S52, (AreaTop - AreaBot - s) / Mathf.Max(1, rows - 1))), y0 = Ds.Snap((AreaTop + AreaBot) / 2 + (rows - 1) / 2f * pitch);
            Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, .6f), B);
            var panel = Gfx.Go("panel", root).transform;
            Ui.ArtBox(Ui.MakeBox(panel, new Vector2(18.8f, 7.58f), Pal.Panel, Pal.Ember, B + 1), "shop_forge_panel", new Vector2(0, .01f));
            var titleT = Gfx.TextS(panel, "대장장이", Ds.T24, Pal.Pip, B + 5, new Vector3(0, .01f, 0) + Ds.At(Ds.ForgeTitle, Ds.T24));   // 판 그림 왼쪽 위 크림 판 가운데
            Ui.Diamond(panel, .22f, Pal.Ember, B + 5, new Vector3(-.26f, ScrapY, 0));   // 가진 쇠조각: 판 가운데 위
            var sc = Gfx.TextS(panel, S.scrap.ToString(), Ds.T36, Pal.Ember, B + 5, new Vector3(-.02f, ScrapY, 0), TextAnchor.MiddleLeft);
            // 위 틀 위, 제목과 같은 높이: 닫기 (오른쪽 모서리 장식 왼쪽 20. 뒤로가 있는 화면과 인첸트 값을 낸 뒤 걸 때까지는 숨는다) · 그 왼쪽에 뒤로 (인첸트 화면: 주사위 다시 고르기 / 아직 안 새긴 새기기 화면: 고르기 화면으로)
            var close = new Btn(panel, new Vector2(7.58f, TitleY), Ds.BtnClose, Pal.Btn, Pal.Line, B + 5, "close"); Ui.ArtBox(close.box, "shop_close_btn"); close.Label("닫기 [Esc]", Ds.T24, Pal.Ink, Ds.At(Ds.CloseLabel, Ds.T24)); close.click = () => shut = true; btns.Add(close);
            var backB = new Btn(panel, new Vector2(7.58f - Ds.BtnClose.x - .2f, TitleY), Ds.BtnClose, Pal.Btn, Pal.Line, B + 5, "back"); Ui.ArtBox(backB.box, "shop_close_btn"); backB.Label("뒤로 [Esc]", Ds.T24, Pal.Ink, Ds.At(Ds.CloseLabel, Ds.T24)); backB.click = () => back = true;
            var hintT = Gfx.Text(panel, "", Ds.T24, Pal.Mute, B + 5, new Vector3(0, HintY, 0));
            var offer = Rules.EnchOffer(S); int K = offer.Length; Color cardOff = Pal.Dark(Pal.Panel); string keysN = "1~" + Mathf.Min(N, 9) + " 키"; const string ChoiceHint = "한 번 들르면 한쪽만 · 인첸트는 고르면 바로 값을 낸다 · 인첸트 그림에 마우스를 올리면 효과 · 1 · 2 키";

            // ── 고르기 화면: 큰 칸 둘 (460 x 300, 사이 32). 위부터 그림 · 이름 36 · 한 줄 설명 24 · 값 36. 새기기 값은 "한 번에 15" (누를 때는 값 없이 새기기 화면만 연다), 인첸트는 누르면 바로 30을 낸다 (Rules.SmithPay) ──
            //   새기기 그림 = 가장 낮은 눈 > 그 다음 눈 (달군 색). 인첸트 그림 = 이번 쉼터에 나온 인첸트 셋 (Rules.EnchOffer)과 그 이름: 값을 내기 전에 볼 수 있는 것은 이것뿐이라
            //   그림에 마우스를 올리면 아래 안내 줄에 그 인첸트 효과 한 줄 (Rules.EnchDesc)
            //   못 고르는 쪽 (쇠조각 모자람 · 맡길 주사위 없음 · 이미 다른 쪽을 함): 어두운 면 + 흐린 이름 + 설명 자리에 까닭, 누르면 거부
            var choiceT = Gfx.Go("choice", panel).transform; var choiceBtns = new List<Btn>();
            const float ChW = 4.6f, ChH = 3f, ChY = -.08f, ChArtY = .72f, ChIconY = .86f, ChTagY = .3f, ChNameY = -.2f, ChDescY = -.6f, ChCostY = -1.08f;
            var chB = new Btn[2]; var chName = new TextMesh[2]; var chDesc = new TextMesh[2]; var chCost = new TextMesh[2]; var chDia = new SpriteRenderer[2]; var chIconX = new float[K];
            for (int i = 0; i < 2; i++)
            {
                int ii = i; var b = chB[i] = new Btn(choiceT, new Vector2(Ds.Snap((i - .5f) * (ChW + Ds.S32)), ChY), new Vector2(ChW, ChH), cardOff, Ui.Stone, B + 5, i == 0 ? "choice_carve" : "choice_ench"); b.hoverScale = 1.02f;
                b.Label("[" + (i + 1) + "]", Ds.T24, Pal.Mute, new Vector3(-ChW / 2 + .4f, ChH / 2 - .36f, 0));
                chName[i] = b.Label(i == 0 ? "주사위 새기기" : "인첸트", Ds.T36, Pal.Ink, new Vector3(0, ChNameY, 0));
                chDesc[i] = Gfx.Text(b.root, "", Ds.T24, Pal.Mute, B + 8, new Vector3(0, ChDescY, 0));
                chDia[i] = Ui.Diamond(b.root, .2f, Pal.Ember, B + 8); chCost[i] = b.Label("", Ds.T36, Pal.Ember, default, TextAnchor.MiddleLeft);
                b.click = () => go = ii; choiceBtns.Add(b);
            }
            const string PerCarve = "한 번에"; var chPer = Gfx.Text(chB[0].root, PerCarve, Ds.T24, Pal.Mute, B + 8, default, TextAnchor.MiddleRight);   // 새기기 값 앞: "한 번에 ◆15" (새길 때마다 낸다)
            int lowF = 5; for (int r = 0; r < N; r++) lowF = Mathf.Min(lowF, S.faces[r]); lowF = Mathf.Max(1, lowF);
            var chFrom = new FaceV(chB[0].root, .8f, B + 8, new Vector3(-.76f, ChArtY, 0)); chFrom.Set(lowF, false, null, 0);
            Gfx.Text(chB[0].root, ">", Ds.T36, Pal.Mute, B + 8, new Vector3(0, ChArtY, 0));
            var chTo = new FaceV(chB[0].root, .8f, B + 8, new Vector3(.76f, ChArtY, 0)); chTo.Set(lowF + 1, false, null, 0); chTo.Heat(Pal.Ember, .45f);
            for (int i = 0; i < K; i++)
            {
                var ip = new Vector3(chIconX[i] = Ds.Snap((i - (K - 1) / 2f) * .92f), ChIconY, 0);
                Ui.Rect(chB[1].root, new Vector2(.8f, .8f), A(Pal.Abyss, .55f), B + 8, ip, "slot"); Gfx.Spr(chB[1].root, EnchIcon.Get(offer[i]), Color.white, B + 9, ip, "icon");
                Gfx.Text(chB[1].root, Rules.EnchName(offer[i]), Ds.T24, Gfx.Hex(Rules.EnchColor(offer[i])), B + 8, new Vector3(ip.x, ChTagY, 0));
            }
            void Choice()
            {
                bool anyLow = false; for (int r = 0; r < N; r++) anyLow |= S.faces[r] < 6;
                for (int i = 0; i < 2; i++)
                {
                    string kind = i == 0 ? Rules.SmithCarve : Rules.SmithEnch; int c = Rules.SmithCost(kind); bool job = Rules.SmithHasJob(S, kind), can = Rules.CanSmithPay(S, kind);
                    bool used = i == 0 ? Rules.SmithTied(S, Rules.SmithEnch) : Rules.SmithUsed(S), poor = job && !used && S.scrap < c;   // 새기기는 인첸트를 골랐을 때만 막힌다. 인첸트는 이번 방문에 무엇이든 했으면 막힌다
                    string ct = job && !used ? c.ToString() : ""; float cw = Ui.TextW(ct, Ds.T36), sh = i == 0 && ct != "" ? (Ui.TextW(PerCarve, Ds.T24) + .14f) / 2 : 0;
                    Ui.Set(chDesc[i], used ? (i == 1 && Rules.SmithTied(S, Rules.SmithCarve) ? "이번에는 새기기를 골랐다" : "이번에는 이미 맡겼다") : poor ? "쇠조각이 모자란다"
                        : i == 0 ? (job ? "눈을 하나씩 올린다 · 가진 만큼 여러 번" : anyLow ? "눈 6은 2막부터 새길 수 있다" : "더 새길 눈이 없다") : job ? "주사위 하나에 인첸트를 건다" : "인첸트를 걸 주사위가 없다");
                    chDesc[i].color = poor ? Pal.Red : Pal.Mute; chName[i].color = can ? Pal.Ink : Pal.Mute; chB[i].face = can ? cardOff : Color.Lerp(cardOff, Pal.Abyss, .6f);
                    Ui.Set(chCost[i], ct); chCost[i].color = chDia[i].color = poor ? Pal.Red : Pal.Ember; chDia[i].enabled = ct != "";
                    chDia[i].transform.localPosition = new Vector3(-cw / 2 - .06f + sh, ChCostY, 0); chCost[i].transform.localPosition = new Vector3(-cw / 2 + .12f + sh, ChCostY, 0);   // 마름모 20 · 4 · 값, 묶음을 칸 가운데에 (새기기는 앞에 "한 번에" · 14)
                    if (i == 0) { Ui.Set(chPer, ct != "" ? PerCarve : ""); chPer.transform.localPosition = new Vector3(-cw / 2 - .3f + sh, ChCostY, 0); }
                }
            }

            // ── 새기기 화면 (원래 대장장이 화면): 주사위마다 한 줄 = 이름 · 가장 높은 눈 한 칸 · 새기기 버튼 (이름 + 값 15, 모자라면 값이 붉다), 줄 사이 52 (두 단은 눈 .8배). 사용자 2026-12-23: 6칸 → 최대 눈 하나 ──
            var fv = new FaceV[N]; var rb = new Btn[N]; var lab = new TextMesh[N]; var cnt = new TextMesh[N]; var encT = new TextMesh[N]; var costT = new TextMesh[N]; var cdia = new SpriteRenderer[N];
            var rowsT = Gfx.Go("rows", panel).transform; var carveBtns = new List<Btn>();   // 줄 묶음 (판 원점 그대로: Btn 판정 좌표 같음). 새기기 연출 동안 어둡게
            for (int r = 0; r < N; r++)
            {
                int rr = r; float L = cols == 1 ? Ds.Snap(-colW / 2) : r / rows == 0 ? -colW - Ds.S20 / 2 : Ds.S20 / 2,   /* 두 단 사이 20 = 판 좌우 여백, 판 가운데 맞춤 */ y = y0 - (r % rows) * pitch;
                Gfx.TextS(rowsT, "주사위 " + (r + 1), Ds.T24, Pal.Ink, B + 5, new Vector3(L, y + .14f, 0), TextAnchor.MiddleLeft);   // 이름 24 · 4 · 눈 범위 24
                cnt[r] = Gfx.Text(rowsT, "", Ds.T24, Pal.Mute, B + 5, new Vector3(L, y - .14f, 0), TextAnchor.MiddleLeft);
                fv[r] = new FaceV(rowsT, s, B + 5, new Vector3(L + lw + s / 2, y, 0));
                encT[r] = cols == 1 ? Gfx.TextS(rowsT, "", Ds.T24, Pal.Ivory, B + 5, new Vector3(L + colW + .3f, y, 0), TextAnchor.MiddleLeft) : Gfx.TextS(rowsT, "", Ds.T24, Pal.Ivory, B + 6, new Vector3(L + lw + s / 2, y + s / 2 + .16f, 0));   // 인첸트 이름: 한 단이면 버튼 오른쪽, 두 단이면 눈 위
                var b = rb[r] = new Btn(rowsT, new Vector2(L + colW - bw / 2, y), cols == 1 ? Ds.BtnWood : Ds.BtnWoodS * (s / .8f), Pal.Btn, Pal.Ember, B + 5, "carve"); if (s >= .78f) Ui.ArtBox(b.box, cols == 1 ? "shop_carve_btn" : "shop_carve_btn_s");   // 2단(.8배)은 작은 그림, 더 작으면 기존 상자
                lab[r] = b.Label("", Ds.T24, Pal.Ink, default, cols == 1 ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
                cdia[r] = Ui.Diamond(b.root, .14f, Pal.Ember, B + 8); costT[r] = b.Label("", Ds.T24, Pal.Ember, default, TextAnchor.MiddleLeft);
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

            // ── 인첸트 걸 주사위 화면: 머리글 24 · 주사위 카드 한 줄 (240 x 290, 사이 32. 주사위가 많으면 폭을 줄인다) ──
            //   카드 = 이름 · 가장 높은 눈 · 눈 범위 · 빈 주사위는 "고르기 [N]", 이미 건 주사위는 아이콘 + 인첸트 이름 + 고정 (그 색 틀·면, 눌러도 안 된다: 한 번 걸면 못 바꾼다)
            var dieT = Gfx.Go("dice", panel).transform; var dieBtns = new List<Btn>();
            const float DcH = 2.9f, DcY = -.34f, DcHeadY = 1.58f; float dcW = Mathf.Min(2.4f, Ds.Snap((17.2f - (N - 1) * Ds.S32) / N)), dcF = Mathf.Min(1f, Ds.Snap(dcW - .6f));
            var dieHead = Gfx.TextS(dieT, "", Ds.T24, Pal.Ink, B + 5, new Vector3(0, DcHeadY, 0));
            var dieB = new Btn[N]; var dfv = new FaceV[N]; var dCnt = new TextMesh[N]; var dPick = new TextMesh[N]; var dName = new TextMesh[N]; var dFix = new TextMesh[N]; var dIcon = new SpriteRenderer[N];
            for (int r = 0; r < N; r++)
            {
                int rr = r; var b = dieB[r] = new Btn(dieT, Ds.Snap(new Vector2((r - (N - 1) / 2f) * (dcW + Ds.S32), DcY)), new Vector2(dcW, DcH), cardOff, Ui.Stone, B + 5, "die" + (r + 1)); b.hoverScale = 1.03f;
                b.Label("주사위 " + (r + 1), Ds.T24, Pal.Ink, new Vector3(0, 1.1f, 0));
                dfv[r] = new FaceV(b.root, dcF, B + 8, new Vector3(0, .36f, 0));
                dCnt[r] = Gfx.Text(b.root, "", Ds.T24, Pal.Mute, B + 8, new Vector3(0, -.4f, 0));
                dPick[r] = b.Label("", Ds.T24, Pal.Ember, new Vector3(0, -.92f, 0));
                dIcon[r] = Gfx.Spr(b.root, null, Color.white, B + 8, default, "icon"); dName[r] = b.Label("", Ds.T24, Pal.Ink, default, TextAnchor.MiddleLeft); dFix[r] = Gfx.Text(b.root, "", Ds.T24, Pal.Mute, B + 8, default, TextAnchor.MiddleLeft);
                b.click = () => pickDie = rr; dieBtns.Add(b);
            }
            void Die(int r)
            {
                string en = Rules.EnchOf(S, r); bool fix = en != null; Color ec = fix ? Gfx.Hex(Rules.EnchColor(en)) : Pal.Ink;
                dfv[r].Set(S.faces[r], false, null, 0); if (fix) dfv[r].Heat(ec, .5f);
                Ui.Set(dCnt[r], "눈 1~" + S.faces[r]); dieB[r].face = fix ? Color.Lerp(cardOff, ec, .16f) : cardOff; dieB[r].edge = fix ? ec : Ui.Stone;
                Ui.Set(dPick[r], fix || done ? "" : "고르기" + (r < 9 ? " [" + (r + 1) + "]" : "")); dIcon[r].enabled = fix; Ui.Set(dName[r], fix ? Rules.EnchName(en) : ""); Ui.Set(dFix[r], fix ? "고정" : "");
                if (!fix) return;
                // 아이콘 64 · 14 · 이름 24 / 고정 24 두 줄: 묶음을 카드 가운데에
                float tx = Mathf.Max(Ui.TextW(Rules.EnchName(en), Ds.T24), Ui.TextW("고정", Ds.T24)), x0 = Ds.Snap(-(EnchIcon.Size + .14f + tx) / 2);
                dIcon[r].sprite = EnchIcon.Get(en); dIcon[r].transform.localPosition = new Vector3(x0 + EnchIcon.Size / 2, -.9f, 0); dName[r].color = ec;
                dName[r].transform.localPosition = new Vector3(x0 + EnchIcon.Size + .14f, -.76f, 0); dFix[r].transform.localPosition = new Vector3(x0 + EnchIcon.Size + .14f, -1.04f, 0);
            }

            // ── 인첸트 화면 (고른 주사위에 걸 인첸트). 세로 (AreaTop 2.06 ~ AreaBot -2.2): 아이콘 트레이 · 이름 36 · 개수 탭 70 · 효과 띠 56 · 걸기 버튼 102, 사이 10~13 ──
            //   트레이 = 이번 쉼터에 나온 인첸트 (Rules.EnchOffer, 셋)의 정사각 칸 100 (아이콘 64만). 고른 칸은 6 올라오고 그 색 틀 + 바깥 띠 + 뒤 후광, 나머지 아이콘은 흐리게
            //   이름 = 고른 인첸트 (그 색). 탭 1 > 2 > 3 = 한 칸의 족보에 든 같은 인첸트 주사위 수 (3 = 3개 이상). 누르면 아래 띠에 그 수일 때 효과 (Rules.EnchTier)
            //   걸기 버튼 = "주사위 N에 걸기" · 고른 인첸트 이름 (값은 고르기 화면에서 이미 냈다). 걸면 주사위 화면으로 돌아가 그 주사위가 고정으로 보인다
            int sel = Mathf.Max(0, System.Array.IndexOf(offer, qaSel)), tier = qaTier >= 1 && qaTier <= 3 ? qaTier : 2, shownSel = -1, shownTier = -1;
            var enchT = Gfx.Go("ench", panel).transform; var enchBtns = new List<Btn>();
            const float TileS = 1f, TilePitch = TileS + Ds.S32, TrayY = 1.5f, NameY = .54f, TabY = -.1f, TabPitch = 1.1f, BandW = 9.4f, BandH = .56f, BandY = -.86f, BuyY = -1.75f;   // 칸 사이 32: 돌 틀 모서리 징(15)이 서로 닿지 않게
            Ui.Rect(enchT, new Vector2((K - 1) * TilePitch + TileS + .5f, TileS + .42f), A(Pal.Abyss, .55f), B + 4, new Vector3(0, TrayY, 0), "tray");   // 트레이 바닥: 칸 묶음보다 25/21 넓은 어두운 판
            var selGlow = Gfx.GlowSpr(enchT, Color.clear, 2.4f, B + 5);
            var tileB = new Btn[K]; var tileCol = new Color[K]; var tileIcon = new SpriteRenderer[K]; var tileRing = new SpriteRenderer[K];
            for (int i = 0; i < K; i++)
            {
                int ii = i; string ek = offer[i]; tileCol[i] = Gfx.Hex(Rules.EnchColor(ek));
                var b = tileB[i] = new Btn(enchT, new Vector2(Ds.Snap((i - (K - 1) / 2f) * TilePitch), TrayY), new Vector2(TileS, TileS), cardOff, Ui.Stone, B + 7, "ench_" + ek);
                b.box.shadow.color = Color.clear;   // 트레이에 박힌 칸이라 그림자 없이 (Btn.Tick이 shadow.enabled를 매 프레임 켜므로 색으로 지운다)
                tileRing[i] = Ui.Rect(b.root, Vector2.one * (TileS + .28f), Color.clear, B + 6, default, "ring");   // 고른 칸의 바깥 띠: 돌 틀(바깥 6) 밖으로 8 보인다. 모서리는 징이 덮는다
                tileIcon[i] = Gfx.Spr(b.root, EnchIcon.Get(ek), Color.white, B + 10, default, "icon");
                b.click = () => sel = ii; enchBtns.Add(b);
            }
            var nameT = Gfx.TextS(enchT, "", Ds.T36, Pal.Ink, B + 5, new Vector3(0, NameY, 0));
            // 개수 탭: "족보에 든 화염 주사위  [1] > [2] > [3]" 한 묶음을 판 가운데에 (글은 오른쪽 맞춤이라 이름 길이가 달라도 탭은 제자리). 탭 그림 = icon_btn (31x35칸, 안쪽 면 x 6~25 · y 9~24칸에 고른 색을 깐다)
            var tabSz = new Vector2(.62f, .7f); float capW = Ui.TextW("족보에 든 화염 주사위", Ds.T24), tabX = Ds.Snap(-(capW + Ds.S20 + 2 * TabPitch + tabSz.x) / 2);
            var capT = Gfx.Text(enchT, "", Ds.T24, Pal.Mute, B + 5, new Vector3(tabX + capW, TabY, 0), TextAnchor.MiddleRight);
            var tabB = new Btn[3]; var tabT = new TextMesh[3]; var tabLit = new SpriteRenderer[3];
            for (int n = 0; n < 3; n++)
            {
                int nn = n + 1; Vector2 tc = Ds.Mid(new Vector2(tabX + capW + Ds.S20 + tabSz.x / 2 + n * TabPitch, TabY), tabSz);
                var b = tabB[n] = new Btn(enchT, tc, tabSz, Ui.WoodDark, Ui.Stone, B + 5, "tier" + nn); Ui.ArtBox(b.box, "icon_btn");
                tabLit[n] = Ui.Rect(b.root, new Vector2(.4f, .32f), Color.clear, B + 7, new Vector3(.01f, .01f, 0), "lit");
                tabT[n] = b.Label(nn.ToString(), Ds.T36, Pal.Mute, new Vector3(.01f, 0, 0) + Ds.Ink(Ds.T36));
                b.click = () => tier = nn; enchBtns.Add(b);
                if (n < 2) Gfx.Text(enchT, ">", Ds.T24, Pal.Mute, B + 5, new Vector3(Ds.Snap(tc.x + TabPitch / 2), TabY, 0));
            }
            // 효과 띠: 어두운 판 + 윗선 (인첸트 색) + 그 개수일 때 효과 한 줄
            Ui.Rect(enchT, new Vector2(BandW, BandH), A(Pal.Abyss, .55f), B + 4, new Vector3(0, BandY, 0), "band"); var bandLine = Ui.Rect(enchT, new Vector2(BandW, .04f), Pal.Line, B + 5, new Vector3(0, BandY + BandH / 2 - .02f, 0), "bandline");
            var effT = Gfx.TextS(enchT, "", Ds.T24, Pal.Ink, B + 5, new Vector3(0, BandY - .02f, 0));
            // 걸기 버튼 (큰 나무 버튼): "주사위 N에 걸기" 24 · 4 · 고른 인첸트 이름 24 (그 색) 두 줄, 글자 자리 = 버튼 면 가운데
            var buyB = new Btn(enchT, Ds.Mid(new Vector2(0, BuyY), Ds.BtnWood), Ds.BtnWood, Pal.Btn, Pal.Ember, B + 5, "buy"); Ui.ArtBox(buyB.box, "shop_carve_btn");
            var buyT = buyB.Label("", Ds.T24, Pal.Ink, new Vector3(0, .17f, 0)); var buyName = buyB.Label("", Ds.T24, Pal.Ember, new Vector3(0, -.11f, 0));
            buyB.click = () => buy = true; enchBtns.Add(buyB);
            // 고른 칸·탭이 바뀔 때: 칸 틀·면·띠·후광, 이름, 탭 불빛·숫자 색 (효과 없는 개수는 흐리게), 효과 글
            void Sel()
            {
                string ek = offer[sel], et = Rules.EnchTier(ek, tier); Color ecol = tileCol[sel]; bool on;
                for (int i = 0; i < K; i++) { on = i == sel; tileB[i].face = on ? Color.Lerp(cardOff, tileCol[i], .3f) : cardOff; tileB[i].edge = on ? tileCol[i] : Ui.Stone; tileB[i].offPos = new Vector3(0, on ? .06f : 0, 0); tileRing[i].color = on ? tileCol[i] : Color.clear; }
                selGlow.transform.localPosition = new Vector3(tileB[sel].center.x, TrayY + .06f, 0); selGlow.color = A(ecol, .5f);
                Ui.Set(nameT, Rules.EnchName(ek)); nameT.color = ecol; Ui.Set(capT, "족보에 든 " + Rules.EnchName(ek) + " 주사위"); bandLine.color = ecol; Ui.Set(buyName, Rules.EnchName(ek) + " 인첸트"); buyName.color = ecol;
                for (int n = 0; n < 3; n++) { on = n + 1 == tier; tabLit[n].color = on ? A(ecol, .45f) : Color.clear; tabT[n].color = on ? Pal.Ink : Rules.EnchTierLv(ek, n + 1) > 0 ? Pal.Mute : Pal.Line; }
                Ui.Set(effT, et); effT.color = Rules.EnchTierLv(ek, tier) > 0 ? Pal.Ink : Pal.Mute; effT.transform.localScale = Vector3.one * Mathf.Min(1, (BandW - .4f) / Mathf.Max(.01f, Ui.TextW(et, Ds.T24)));
            }
            // 화면이 바뀔 때 (그리고 값을 내거나 일을 한 뒤): 제목 · 닫기 · 뒤로 · 안내 · 묶음 켜고 끄기 (숨은 쪽 버튼은 Tick에서 live = false 라 눌리지 않는다) · 값과 글 새로
            void Step()
            {
                bool canBack = !done && (step == StEnch || step == StCarve && !carved), canClose = step == StChoice || done || step == StCarve && carved; string en = doneDie >= 0 ? Rules.EnchOf(S, doneDie) : null;
                Ui.Set(titleT, step == StChoice ? "대장장이" : step == StCarve ? "대장장이 · 눈 새기기" : "대장장이 · 인첸트"); close.root.gameObject.SetActive(canClose); backB.root.gameObject.SetActive(canBack);
                // 새기기 안내 = 원래 줄. 아직 안 새겼고 인첸트도 고를 수 있을 때만 앞에 "새기면 인첸트는 못 건다"를 붙인다
                Ui.Set(hintT, done ? "대장장이의 일은 끝났다 · Esc 닫기" : step == StChoice ? ChoiceHint
                    : step == StCarve ? (!carved && Rules.CanSmithPay(S, Rules.SmithEnch) ? "한 번 새기면 이번에는 인첸트를 못 건다 · 주사위마다 따로 · 이번 런 한정 · " : "주사위마다 따로 · 새 주사위는 1~3부터 · 이번 런 한정 · ") + keysN
                    : step == StDie ? "값은 냈다 · 인첸트를 걸 주사위를 고른다 · 한 번 걸면 못 바꾼다 · " + keysN : "1~" + K + " 키 인첸트 · 좌우 키 개수 · Enter 걸기 · Esc 주사위 다시 고르기");
                hintT.color = Pal.Mute; hov = -1; warn = 0;
                choiceT.gameObject.SetActive(step == StChoice); rowsT.gameObject.SetActive(step == StCarve); dieT.gameObject.SetActive(step == StDie); enchT.gameObject.SetActive(step == StEnch);
                Choice(); for (int q = 0; q < N; q++) { Row(q); Die(q); }
                Ui.Set(dieHead, en != null ? "주사위 " + (doneDie + 1) + "에 " + Rules.EnchName(en) + " 인첸트를 걸었다" : "인첸트를 걸 주사위"); dieHead.color = en != null ? Gfx.Hex(Rules.EnchColor(en)) : Pal.Ink;
                Ui.Set(buyT, "주사위 " + (die + 1) + "에 걸기");
            }
            if (step == StEnch) { die = qaDie >= 0 && qaDie < N && Rules.EnchOf(S, qaDie) == null ? qaDie : -1; for (int r = 0; r < N && die < 0; r++) if (Rules.EnchOf(S, r) == null) die = r; if (die < 0) step = StDie; }   // QA로 바로 연 인첸트 화면: 걸 주사위가 없으면 주사위 화면
            shownStep = step; Step(); shownSel = sel; shownTier = tier; Sel();
            var stage = new ForgeStage(this, panel, B, cols == 1);   // 왼쪽 대장장이·모루, 오른쪽 도가니. 두 단이면 자리가 없어 새길 때만 나타난다
            int qaF = 0; bool qaFx = false;
            StartCoroutine(Tw.Run(.18f, Ease.OutBack, k => { if (panel) panel.localScale = Vector3.one * Mathf.LerpUnclamped(.92f, 1, k); }, panel));
            Ui.Snd("forge_whoosh", 1, .5f);
            yield return null; float fT = Time.unscaledTime;
            while (true)
            {
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); bool canBack = !done && (step == StEnch || step == StCarve && !carved), canClose = step == StChoice || done || step == StCarve && carved;
                foreach (var b in btns) b.Tick(m, canClose, dt); backB.Tick(m, canBack, dt); stage.Tick(Time.deltaTime);
                foreach (var b in choiceBtns) b.Tick(m, step == StChoice, dt); foreach (var b in carveBtns) b.Tick(m, step == StCarve, dt);
                foreach (var b in dieBtns) b.Tick(m, step == StDie && !done, dt); foreach (var b in enchBtns) b.Tick(m, step == StEnch && !done, dt);
                if (qaRow >= 0 && ++qaF == 20) { carve = Mathf.Min(qaRow, N - 1); qaRow = -1; qaFx = true; if (Qa.Active && qaShot != null) Qa.Burst(qaShot, 66, 2); }
                // 뒤로 (버튼 · Esc · 오른쪽 클릭): 인첸트 → 주사위 다시 고르기 (값을 낸 뒤라 고르기 화면으로는 못 돌아간다) / 아직 안 새긴 새기기 → 고르기 화면 (F도 받는다: 원래 이 화면의 닫기 키)
                bool esc = Input.GetKeyDown(KeyCode.Escape), fKey = Input.GetKeyDown(KeyCode.F), enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
                if (canBack && (back || esc || Input.GetMouseButtonDown(1) || fKey && step == StCarve)) { if (!back) Ui.Snd("ui_click"); step = step == StEnch ? StDie : StChoice; esc = fKey = false; }
                back = false;
                // 닫기 (버튼 · Esc · F): 고르기 화면, 한 번이라도 새긴 새기기 화면, 인첸트를 건 뒤. 인첸트 값을 내고 걸기 전에는 닫히지 않는다 (낸 값을 버리지 않게): 안내 줄이 잠깐 붉어진다
                if (!canClose) { shut = false; if (esc || fKey) { warn = .8f; Ui.Snd("ui_deny"); } }
                else if (shut || esc || fKey || done && enter)
                {
                    shut = false; if (!Rules.ForgeUnused(S, done || carved)) break;   // 한 번이라도 새겼으면 묻지 않는다 (원래대로)
                    bool leave = false; yield return ConfirmLeave("아무것도 하지 않고 떠날까?", "이번 쉼터에서는 대장장이만 들를 수 있다. 떠나면 다음 층으로 올라간다.", "떠난다", "더 둘러본다", a => leave = a);
                    if (leave) break; yield return null; continue;   // 같은 프레임의 Esc로 다시 열리지 않게
                }
                if (warn > 0) { warn -= dt; hintT.color = warn > 0 ? Pal.Red : Pal.Mute; }
                // 숫자 키 (한 프레임에 하나, 지금 화면 것만): 고르기 1·2 (인첸트는 바로 값을 낸다) / 새기기 1~N = 그 주사위 새기기 (누를 때마다 15) / 주사위 1~N = 그 주사위 고르기 / 인첸트 1~3 = 트레이 칸
                for (int r = 0; r < 9 && !done; r++)
                {
                    if (!Input.GetKeyDown(KeyCode.Alpha1 + r) && !Input.GetKeyDown(KeyCode.Keypad1 + r)) continue;
                    if (step == StChoice) { if (r < 2) { go = r; Ui.Snd("ui_click"); } }
                    else if (step == StCarve) { if (r < N) carve = r; }
                    else if (step == StDie) { if (r < N) { pickDie = r; Ui.Snd("ui_click"); } }
                    else if (r < K && r != sel) { sel = r; Ui.Snd("ui_click"); }
                    break;
                }
                if (go >= 0)
                {
                    int g = go; go = -1; string kind = g == 0 ? Rules.SmithCarve : Rules.SmithEnch;
                    if (step != StChoice || done) { }
                    else if (!Rules.CanSmithPay(S, kind)) { chB[g].Deny(); Ui.Snd("ui_deny"); }
                    else if (g == 0) { Rules.SmithPay(S, kind); step = StCarve; }   // 새기기: 값 없이 화면만 연다 (값은 새길 때마다). 아직 묶이지 않아 뒤로 돌아올 수 있다
                    else
                    {
                        // 인첸트: 고르는 순간 값을 낸다. 이제 이 방문은 인첸트로 묶인다: 고르기 화면으로 못 돌아가고, 걸 때까지 못 닫는다
                        int before = S.scrap, paidC = Rules.SmithCost(kind); Rules.SmithPay(S, kind); step = StDie;
                        Ui.Snd("scrap_tally"); ScrapCount(sc, before, S.scrap); hud.Sync(S);
                        StartCoroutine(PriceFly(panel, "-" + paidC, new Vector3(chB[g].center.x, chB[g].center.y + ChCostY, 0), new Vector3(-.02f, ScrapY, 0), B + 40));
                    }
                }
                if (pickDie >= 0)
                {
                    int r = pickDie; pickDie = -1;
                    if (step != StDie || done) { }
                    else if (Rules.EnchOf(S, r) != null) { dieB[r].Deny(); Ui.Snd("ui_deny"); }   // 이미 건 주사위: 못 바꾼다
                    else { die = r; step = StEnch; }
                }
                else if (step == StEnch && !done)
                {
                    // 좌우 = 개수 탭, Enter·Space = 걸기 (주사위를 고른 프레임에는 받지 않는다)
                    int dx = (Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKeyDown(KeyCode.LeftArrow) ? 1 : 0);
                    if (dx != 0 && tier + dx >= 1 && tier + dx <= 3) { tier += dx; Ui.Snd("ui_click"); }
                    if (enter) buy = true;
                    for (int i = 0; i < K; i++) tileIcon[i].color = A(Color.white, i == sel || tileB[i].Hover ? 1 : .6f);
                }
                if (shownStep != step) { shownStep = step; Step(); }
                if (step == StChoice && !done)
                {
                    // 인첸트 그림 (칸 80 + 아래 이름)에 마우스: 안내 줄에 그 인첸트 효과 한 줄
                    int h = -1; float hx = m.x - chB[1].center.x, hy = m.y - chB[1].center.y; for (int i = 0; i < K; i++) if (Mathf.Abs(hx - chIconX[i]) <= .46f && hy <= ChIconY + .4f && hy >= ChTagY - .14f) h = i;
                    if (h != hov) { hov = h; Ui.Set(hintT, h < 0 ? ChoiceHint : Rules.EnchName(offer[h]) + " 인첸트 · " + Rules.EnchDesc(offer[h])); hintT.color = h < 0 ? Pal.Mute : tileCol[h]; }
                }
                if (shownSel != sel || shownTier != tier) { shownSel = sel; shownTier = tier; Sel(); }
                if (buy)
                {
                    buy = false; string pick = offer[sel];
                    if (step != StEnch || done || die < 0) { }
                    else if (!Rules.CanEnchant(S, die, pick)) { buyB.Deny(); Ui.Snd("ui_deny"); }
                    else
                    {
                        // 걸었다 (값은 고를 때 냈다): 대장장이 일 끝. 주사위 화면으로 돌아가 그 카드가 고정으로 바뀐 것을 보여 준다
                        Rules.Enchant(S, die, pick); done = true; doneDie = die; step = shownStep = StDie; Step();
                        var db = dieB[die]; var pop = dfv[die].t; Ui.Snd("anvil_strike"); Ui.Snd("forge_whoosh", 1.2f, .6f);
                        StartCoroutine(Tw.Run(.25f, Ease.OutBack, k => { if (pop) pop.localScale = Vector3.one * Mathf.LerpUnclamped(1.35f, 1, k); }, pop));
                        Gfx.Burst(new Vector3(db.center.x, db.center.y + .36f, Layout.ZOverlay), Gfx.Hex(Rules.EnchColor(pick)), 18, 4, .14f, .5f, .6f, B + 20);
                        if (Game.I != null && Game.I.dice != null) Game.I.dice.Sync(S); hud.Sync(S);
                    }
                }
                if (Hud.AutoClick >= 0 && qaRow < 0 && carve < 0 && Time.unscaledTime - fT >= Hud.AutoClick) break;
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
                        if (Hud.AutoClick < 0 || qaFx) { yield return stage.Play(S.faces[r], s, ft, cost, sc, before, S.scrap, new Fader(rowsT)); fT = Time.unscaledTime; }   // 연출 동안 버튼·Esc 안 받음. QA: 연출 뒤 화면이 찍히게 자동 닫기 시간을 다시 센다
                        else { Ui.Snd("anvil_strike"); Ui.Snd("forge_whoosh", 1.2f, .6f); ScrapCount(sc, before, S.scrap); }
                        StartCoroutine(Tw.Run(.25f, Ease.OutBack, k => { if (ft) ft.localScale = Vector3.one * Mathf.LerpUnclamped(1.35f, 1, k); }, ft));
                        Gfx.Burst(new Vector3(ft.position.x, ft.position.y, Layout.ZOverlay), Pal.Ember, 14, 4, .14f, .5f, .6f, B + 20);
                        if (Game.I != null && Game.I.dice != null) Game.I.dice.Sync(S); hud.Sync(S);
                    }
                }
                yield return null;
            }
            Ui.Snd("ui_click"); Destroy(root.gameObject); active--;
        }

        // ───────────────────────── 황금마차 영수증 (사용자 2026-12-18) ─────────────────────────
        // 종이가 위에서 내려오고 → 줄마다 찍히며 숫자가 오르고 → 합계 → 쇠조각 불꽃이 HUD로 → 도장. 누르면 끝까지, 한 번 더 누르면 상점으로
        public IEnumerator Receipt(State S)
        {
            var lines = Rules.Receipt(S); if (lines.Count == 0) yield break;
            int gained = Rules.Gained(S), n = lines.Count;
            active++; var root = NewRoot("receipt"); const int B = 160; var ink = Pal.Pip;
            var dim = Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, 0), B);
            const float W = 5.6f, rowH = .52f; float h = 2.9f + n * rowH, top = h / 2, rest = .3f;
            var paper = Gfx.Go("paper", root).transform; paper.localRotation = Quaternion.Euler(0, 0, -2.5f);
            Ui.Rect(paper, new Vector2(W, h), Pal.Shadow, B + 1, new Vector3(.1f, -.12f, 0));
            Ui.Rect(paper, new Vector2(W, h), Pal.Ivory, B + 2);
            for (float x = -W / 2 + .15f; x < W / 2; x += .3f) Ui.Diamond(paper, .3f, Pal.Ivory, B + 2, new Vector3(x, -top, 0));   // 찢긴 아래 톱니
            Gfx.Text(paper, "황금마차 영수증", Ds.T36, ink, B + 3, new Vector3(0, top - .5f, 0));
            Gfx.Text(paper, Rules.ReceiptFloors(S) + " 정산", Ds.T24, A(ink, .6f), B + 3, new Vector3(0, top - .98f, 0));
            void DotLine(float y) { for (float x = -W / 2 + .35f; x < W / 2 - .3f; x += .2f) Ui.Rect(paper, new Vector2(.08f, .04f), A(ink, .45f), B + 3, new Vector3(x, y, 0)); }
            DotLine(top - 1.3f);
            var rows = new List<(GameObject go, TextMesh val, int v)>();
            for (int i = 0; i < n; i++)
            {
                float y = top - 1.68f - i * rowH; var go = Gfx.Go("row" + i, paper); var tr = go.transform;
                Gfx.Text(tr, lines[i].name, Ds.T24, ink, B + 3, new Vector3(-W / 2 + .4f, y, 0), TextAnchor.MiddleLeft);
                if (lines[i].detail != "") Gfx.Text(tr, lines[i].detail, Ds.T24, A(ink, .55f), B + 3, new Vector3(-.35f, y, 0), TextAnchor.MiddleLeft);
                rows.Add((go, Gfx.Text(tr, "+0", Ds.T24, ink, B + 3, new Vector3(W / 2 - .4f, y, 0), TextAnchor.MiddleRight), lines[i].v)); go.SetActive(false);
            }
            float yT = top - 1.68f - n * rowH - .05f; var sepGo = Gfx.Go("sep", paper); var sepT = sepGo.transform;
            for (float x = -W / 2 + .35f; x < W / 2 - .3f; x += .2f) Ui.Rect(sepT, new Vector2(.08f, .04f), A(ink, .45f), B + 3, new Vector3(x, yT + .2f, 0));
            var totGo = Gfx.Go("total", paper); var totT = totGo.transform;
            Gfx.Text(totT, "합계", Ds.T24, ink, B + 3, new Vector3(-W / 2 + .4f, yT - .2f, 0), TextAnchor.MiddleLeft);
            var totV = Gfx.Text(totT, "+0", Ds.T36, Pal.Dark(Pal.Ember), B + 3, new Vector3(W / 2 - .4f, yT - .2f, 0), TextAnchor.MiddleRight);
            Gfx.Text(totT, "지갑 " + S.scrap, Ds.T24, A(ink, .6f), B + 3, new Vector3(W / 2 - .4f, yT - .66f, 0), TextAnchor.MiddleRight);
            var stamp = Gfx.Go("stamp", paper).transform; stamp.localPosition = new Vector3(-W / 2 + 1.35f, yT - .62f, 0); stamp.localRotation = Quaternion.Euler(0, 0, 9);
            foreach (var (sz, ps) in new[] { (new Vector2(2.3f, .05f), new Vector3(0, .3f, 0)), (new Vector2(2.3f, .05f), new Vector3(0, -.3f, 0)), (new Vector2(.05f, .6f), new Vector3(-1.15f, 0, 0)), (new Vector2(.05f, .6f), new Vector3(1.15f, 0, 0)) }) Ui.Rect(stamp, sz, Pal.Red, B + 4, ps);   // 도장 테두리
            Gfx.Text(stamp, "황금마차로 →", Ds.T24, Pal.Red, B + 5);
            sepGo.SetActive(false); totGo.SetActive(false); stamp.gameObject.SetActive(false);
            float tLine0 = .45f, tSep = tLine0 + n * .18f, tTot = tSep + .1f, tSpark = tTot + .35f, tStamp = tSpark + .3f, tEnd = tStamp + .2f;
            float yIn = top + 6.6f, yRest = rest; paper.localPosition = new Vector3(0, yIn, 0);
            Ui.Snd("card_deal"); int printed = 0; bool sparked = false, stamped = false, go2 = false; float t = 0, tDone = -1;
            while (!go2)
            {
                bool press = Input.anyKeyDown || Input.GetMouseButtonDown(0) || Qa.Clicked;
                if (press) { if (t < tEnd) t = tEnd; else go2 = true; }
                if (tDone >= 0 && Hud.AutoClick >= 0 && Time.unscaledTime - tDone >= Hud.AutoClick) go2 = true;
                dim.color = A(Layout.Dim, .6f * Mathf.Clamp01(t / .3f));
                paper.localPosition = new Vector3(0, Mathf.LerpUnclamped(yIn, yRest, Ease.OutBack(Mathf.Clamp01(t / .35f))), 0);
                for (int i = 0; i < n; i++)
                {
                    float k = (t - tLine0 - i * .18f) / .15f; if (k < 0) continue;
                    if (!rows[i].go.activeSelf) { rows[i].go.SetActive(true); if (t < tEnd) Ui.Snd("scrap_tally", 1 + .06f * i, .7f); printed++; }
                    Gfx.SetText(rows[i].val, (rows[i].v < 0 ? "" : "+") + Mathf.RoundToInt(rows[i].v * Mathf.Clamp01(k)));   // 황금 고블린 도둑맞음은 음수
                }
                if (t >= tSep) sepGo.SetActive(true);
                if (t >= tTot) { totGo.SetActive(true); Gfx.SetText(totV, (gained < 0 ? "" : "+") + Mathf.RoundToInt(gained * Ease.OutCubic(Mathf.Clamp01((t - tTot) / .35f)))); }
                if (t >= tSpark && !sparked) { sparked = true; Ui.Snd("scrap_get"); var from = root.InverseTransformPoint(totV.transform.position); for (int s = 0; s < Mathf.Clamp(gained / 4, 4, 10); s++) StartCoroutine(Spark(root, from, B + 8, s)); }
                if (t >= tStamp && !stamped) { stamped = true; stamp.gameObject.SetActive(true); Ui.Snd("title_stamp"); }
                if (stamped) stamp.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, Ease.OutCubic(Mathf.Clamp01((t - tStamp) / .15f)));
                if (t >= tEnd && tDone < 0) tDone = Time.unscaledTime;
                t += Qa.Active ? Time.deltaTime : Time.unscaledDeltaTime; yield return null;   // QA는 고정 프레임 시간으로 찍는다
            }
            Ui.Snd("ui_click");
            yield return Tw.Run(.22f, Ease.InCubic, k => { if (paper) paper.localPosition = new Vector3(0, Mathf.Lerp(yRest, yIn, k), 0); if (dim) dim.color = A(Layout.Dim, .6f * (1 - k)); }, root);
            Destroy(root.gameObject); active--;
        }
        // 쇠조각 불꽃: 합계에서 HUD 쇠조각 칸으로 호를 그리며
        IEnumerator Spark(Transform root, Vector3 from, int order, int i)
        {
            var d = Ui.Diamond(root, .16f, Pal.Gold, order, from); var tr = d.transform; var s0 = tr.localScale; Vector3 to = new Vector3(Layout.ScrapChip.x, Layout.ScrapChip.y, 0);
            Vector3 mid = Vector3.Lerp(from, to, .5f) + new Vector3(Random.Range(-1.2f, 1.2f), 1.4f + Random.Range(0, .8f), 0); float delay = i * .03f;
            for (float w = 0; w < delay; w += Time.unscaledDeltaTime) yield return null;
            yield return Tw.Run(.45f, Ease.InQuad, k => { if (!tr) return; tr.localPosition = Vector3.Lerp(Vector3.Lerp(from, mid, k), Vector3.Lerp(mid, to, k), k); tr.localScale = s0 * (1 - .5f * k); }, d);
            if (tr) Destroy(tr.gameObject);
        }

        // ───────────────────────── 쓰지 않고 떠나기 확인 (사용자 2026-12-22) ─────────────────────────
        // Enter = 떠난다(예), Esc = 취소. QA 자동 진행이면 묻지 않고 예
        IEnumerator ConfirmLeave(string title, string body, string yes, string no, System.Action<bool> done)
        {
            if (Hud.AutoClick >= 0) { done(true); yield break; }
            active++; var root = NewRoot("confirmLeave"); const int B = 260; int res = -1;
            Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, .5f), B);
            var panel = Gfx.Go("panel", root).transform;
            // ov_dialog 안쪽 면: 좌우 ±3.02, 가운데 열 위 1.54 ~ 아래 -1.76. 아래 20 · 버튼 줄(금 2.8 · 20 · 나무 2.44, 가운데 맞춤) · 그 위 남는 높이 가운데에 질문 36 · 20 · 설명 24(줄 32)
            Ui.ArtBox(Ui.MakeBox(panel, Ds.Dialog, Pal.Panel, Pal.Ember, B + 1), "ov_dialog", new Vector2(.01f, 0));   // 그림 폭이 홀수 칸
            Gfx.TextS(panel, "확인", Ds.T24, Pal.Pip, B + 5, new Vector3(.01f, 0, 0) + Ds.At(Ds.DialogTitle, Ds.T24));   // 위 크림 판
            const float FaceTop = 1.54f, BtnTop = -1.76f + Ds.S20 + .9f, BtnW = 2.8f + Ds.S20 + 2.44f; string wb = Ui.Wrap(body, Ds.T24, 6.04f - 2 * Ds.S32);
            float blockH = Ds.T36 + Ds.S20 + Ui.DescH(wb, Ds.T24, 1), headTop = Mathf.Round((FaceTop - (FaceTop - BtnTop - blockH) / 2) * 100) / 100;
            Gfx.TextS(panel, title, Ds.T36, Pal.Gold, B + 5, new Vector3(0, headTop - Ds.T36 / 2, 0));
            Gfx.Text(panel, wb, Ds.T24, Pal.Ink, B + 5, new Vector3(0, headTop - Ds.T36 - Ds.S20, 0), TextAnchor.UpperCenter);
            var yb = new Btn(panel, new Vector2(-BtnW / 2 + 1.4f, BtnTop - .45f), Ds.BtnGold, Pal.Gold, Pal.Dark(Pal.Gold), B + 5, "yes"); Ui.ArtBox(yb.box, "start_btn"); yb.Label(yes + " [Enter]", Ds.T24, Pal.Pip, Ds.At(Ds.GoldLabel, Ds.T24)); yb.click = () => res = 1;
            var nb = new Btn(panel, new Vector2(BtnW / 2 - 1.22f, BtnTop - .48f), Ds.BtnWoodS, Pal.Btn, Pal.Line, B + 5, "no"); Ui.ArtBox(nb.box, "shop_carve_btn_s"); nb.Label(no + " [Esc]", Ds.T24, Pal.Ink, Ds.At(Ds.WoodLabel, Ds.T24)); nb.click = () => res = 0;   // 큰 나무 버튼(3.1)은 금 버튼과 나란히 판 안에 안 들어간다
            StartCoroutine(Tw.Run(.18f, Ease.OutBack, k => { if (panel) panel.localScale = Vector3.one * Mathf.LerpUnclamped(.92f, 1, k); }, panel));
            Ui.Snd("card_deal");
            yield return null;
            while (res < 0)
            {
                var m = Ui.Mouse(); float dt = Time.unscaledDeltaTime; yb.Tick(m, true, dt); nb.Tick(m, true, dt);
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) res = 1;
                if (Input.GetKeyDown(KeyCode.Escape)) res = 0;
                yield return null;
            }
            Ui.Snd("ui_click"); Destroy(root.gameObject); active--; done(res == 1);
        }

        // ───────────────────────── 상점 안내 (첫 방문 한 번) ─────────────────────────
        IEnumerator ShopTip(State S)
        {
            active++; var root = NewRoot("shopTip"); const int B = 180; bool ok = false;
            Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, .5f), B);
            var lines = new List<string> { "물건은 쇠조각으로 산다", "리롤 " + Rules.ShopReroll + ": 안 팔린 유물을 새로", "눈 새기기는 대장장이에게 (쉼터 주사위 2)", "층을 깰 때마다 쉼터 주사위로 황금마차·대장장이·보물상자 중 하나 (보스·엘리트 층 뒤는 제외)" };
            // 안쪽 여백 32: 제목 48 · 32 · 줄 24(사이 20) · 32 · 버튼 90 · 32
            const float RowStep = Ds.T24 + Ds.S20; float h = Ds.Snap(2 * Ds.S32 + Ds.D48 + Ds.S32 + Ds.T24 + (lines.Count - 1) * RowStep + Ds.S32 + .9f), top = h / 2;
            var panel = Gfx.Go("panel", root).transform;
            Ui.MakeBox(panel, new Vector2(9.4f, h), Pal.Panel, Pal.Gold, B + 1);
            Gfx.TextS(panel, "황금마차", Ds.D48, Pal.Gold, B + 5, new Vector3(0, top - Ds.S32 - Ds.D48 / 2, 0));
            for (int i = 0; i < lines.Count; i++)
            {
                float y = top - Ds.S32 - Ds.D48 - Ds.S32 - Ds.T24 / 2 - i * RowStep; bool last = false;
                Ui.Diamond(panel, .14f, last ? Pal.Gold : Pal.Ember, B + 5, new Vector3(-4.7f + Ds.S32 + .1f, y, 0));
                Gfx.Text(panel, lines[i], Ds.T24, last ? Pal.Gold : Pal.Ink, B + 5, new Vector3(-4.7f + Ds.S32 + .2f + Ds.S12, y, 0), TextAnchor.MiddleLeft);
            }
            var btn = new Btn(panel, new Vector2(0, Ds.Mid(-top + Ds.S32 + .45f, 45)), Ds.BtnGold, Pal.Gold, Pal.Dark(Pal.Gold), B + 5, "ok"); Ui.ArtBox(btn.box, "start_btn"); btn.Label("알겠다", Ds.T24, Pal.Pip, Ds.At(Ds.GoldLabel, Ds.T24)); btn.click = () => ok = true;
            StartCoroutine(Tw.Run(.2f, Ease.OutBack, k => { if (panel) panel.localScale = Vector3.one * Mathf.LerpUnclamped(.9f, 1, k); }, panel));
            Ui.Snd("card_deal");
            yield return null; float t0 = Time.unscaledTime;
            while (!ok)
            {
                btn.Tick(Ui.Mouse(), true, Time.unscaledDeltaTime);
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Escape)) ok = true;
                if (Hud.AutoClick >= 0 && Time.unscaledTime - t0 >= Hud.AutoClick) ok = true;
                yield return null;
            }
            Meta.SetTip("tip_shop"); Ui.Snd("ui_click"); Destroy(root.gameObject); active--;
        }
    }
}
