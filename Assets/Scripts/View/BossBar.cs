// 보스 체력바 (사용자 2026-12-26 "보스 HP는 인게임 중앙 위쪽에 뜨고 123페이즈 나눠줘")
// 보스·엘리트 층이면 위 가운데 제목판이 보스 이름판이 된다: 이름 · 체력 · N/3페이즈(페이즈 이름) + 제목판 아래 가장자리 붉은 체력 줄과 페이즈 눈금.
// 데이터는 Rules.BossBar(S) (Core/DarkBoss.cs). 보스가 없는 층은 원래 층 이름.
using UnityEngine;

namespace DiceKnight
{
    public partial class Hud
    {
        SpriteRenderer bbBack, bbFill, bbLag; readonly SpriteRenderer[] bbTick = new SpriteRenderer[2]; Rules.BossBarInfo bb; float bbShow = -1, bbLagV = -1;
        const float BbW = 4.1f, BbH = .07f; static readonly Vector3 BbAt = new Vector3(-.01f, 4.86f, 0);

        void BuildBossBar(Transform p)
        {
            bbBack = Ui.Rect(p, new Vector2(BbW + .04f, BbH + .04f), new Color(.16f, .06f, .08f, .9f), O + 1, BbAt, "bossBarBack");
            bbLag = Ui.Rect(p, new Vector2(BbW, BbH), new Color(1f, .85f, .55f, .9f), O + 2, BbAt, "bossBarLag");
            bbFill = Ui.Rect(p, new Vector2(BbW, BbH), Pal.Red, O + 3, BbAt, "bossBarFill");
            for (int i = 0; i < bbTick.Length; i++) bbTick[i] = Ui.Rect(p, new Vector2(.035f, BbH + .1f), Ui.InkDark, O + 4, BbAt, "bossBarTick");
            ShowBossBar(false);
        }
        void ShowBossBar(bool on) { if (bbBack == null) return; bbBack.enabled = bbFill.enabled = bbLag.enabled = on; foreach (var t in bbTick) t.enabled = false; }

        // Sync에서: 제목판 글자를 보스 줄로 (보스 층이 아니면 false → 원래 층 이름)
        bool SyncBossBar(State s)
        {
            bb = s == null ? null : Rules.BossBar(s); if (bbBack == null) return false;
            if (bb == null) { ShowBossBar(false); bbShow = bbLagV = -1; return false; }
            ShowBossBar(true);
            for (int i = 0; i < bbTick.Length; i++)
            {
                bool on = i < bb.marks.Length; bbTick[i].enabled = on; if (!on) continue;
                bbTick[i].transform.localPosition = BbAt + new Vector3(-BbW / 2 + BbW * bb.marks[i] / Mathf.Max(1, bb.max), 0, 0);
            }
            string ph = bb.phases > 1 ? " · " + bb.phase + "/" + bb.phases + "페이즈" + (bb.phaseName != null ? " " + bb.phaseName : "") : "";
            string st = bb.hidden ? " · 근위대 " + bb.guards : bb.focusLeft >= 0 ? " · 영창 끊기 " + bb.focusLeft : "";
            Ui.Set(stageTxt, Ui.Fit(bb.name + "  " + Mathf.Max(0, bb.hp) + "/" + bb.max + ph + st, .3f, Layout.ReinfQueueSize.x - .3f));
            stageTxt.transform.localPosition = new Vector3(-.01f, 4.99f + .04f, 0) + Ds.At(Ds.StageTitle, Ds.T24);
            return true;
        }

        // Update에서: 줄을 부드럽게 (맞은 만큼 밝은 잔상이 따라 줄어든다)
        void TickBossBar(float dt)
        {
            if (bb == null || bbBack == null) return;
            float v = Mathf.Clamp01((float)bb.hp / Mathf.Max(1, bb.max));
            if (bbShow < 0) bbShow = bbLagV = v;
            bbShow += (v - bbShow) * (1 - Mathf.Exp(-14 * dt)); if (bbLagV < bbShow) bbLagV = bbShow; else bbLagV += (bbShow - bbLagV) * (1 - Mathf.Exp(-3 * dt));
            Place(bbFill, bbShow); Place(bbLag, bbLagV);
        }
        static void Place(SpriteRenderer r, float v) { r.transform.localScale = new Vector3(BbW * v, BbH, 1); r.transform.localPosition = BbAt + new Vector3(-BbW / 2 + BbW * v / 2, 0, 0); }
    }
}
