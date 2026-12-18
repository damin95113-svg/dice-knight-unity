// 대장간 면 그림: 상아색(눈 + 각인 표시) / 무쇠 민면(자물쇠 + 값). art-bible §4. Hub.cs 전용.
using UnityEngine;

namespace DiceKnight
{
    public class FaceV
    {
        public Transform t; public SpriteRenderer sel, buy, edge, gap, ring2, body, keyGlow, keyhole;
        public float size; public int v; public bool locked;
        SpriteRenderer[] pip = new SpriteRenderer[9]; Transform[] diaG = new Transform[9]; SpriteRenderer[] dia = new SpriteRenderer[9], diaE = new SpriteRenderer[9];
        SpriteRenderer[] corner = new SpriteRenderer[4], hammer = new SpriteRenderer[3];
        Transform lockT; TextMesh cost, num; int order; Color bodyCol;
        int[] act = new int[0]; float dy = 1;
        static readonly int[][] P = { null, new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 }, new[] { 0, 2, 6, 8 }, new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 } };
        public static readonly Color Steel = Gfx.Hex(0x5d6b84), IvoryDk = Gfx.Hex(0xd6c7a4);

        public FaceV(Transform parent, float size, int order, Vector3 pos)
        {
            this.size = size; this.order = order; t = Gfx.Go("face", parent, pos).transform;
            var sh = Gfx.Panel(t, Vector2.one * size, Pal.Shadow, order, new Vector3(.05f, -.07f, 0), 14, "shadow");
            sel = Gfx.Panel(t, Vector2.one * (size + .1f), Pal.Gold, order + 1, default, 16, "sel"); sel.enabled = false;
            buy = Gfx.Panel(t, Vector2.one * (size + .1f), Pal.Ember, order + 1, default, 16, "buy"); buy.enabled = false;
            edge = Gfx.Panel(t, Vector2.one * size, IvoryDk, order + 2, default, 14, "edge");
            gap = Gfx.Panel(t, Vector2.one * size, Pal.Ivory, order + 3, default, 14, "gap");
            ring2 = Gfx.Panel(t, Vector2.one * size, Pal.Blue, order + 4, default, 14, "ring2");
            body = Gfx.Panel(t, Vector2.one * size, Pal.Ivory, order + 5, default, 14, "body");
            keyGlow = Gfx.GlowSpr(t, Pal.Violet, size * 1.2f, order + 5, default); keyGlow.enabled = false;
            keyhole = Ui.Disc(t, size * .22f, Pal.Violet, order + 6, new Vector3(0, size * .08f, 0), "kh");
            for (int i = 0; i < 9; i++)
            {
                var p = new Vector3((i % 3 - 1) * size * .27f, (1 - i / 3) * size * .27f, 0);
                pip[i] = Ui.Disc(t, size * .17f, Pal.Pip, order + 8, p, "pip");
                diaG[i] = Gfx.Go("diaG", t, p).transform;
                diaE[i] = Ui.Diamond(diaG[i], size * .15f, Pal.Gold, order + 7, default, "diaE");
                dia[i] = Ui.Diamond(diaG[i], size * .1f, Pal.Pip, order + 8, default, "dia");
            }
            for (int i = 0; i < 4; i++) corner[i] = Ui.Rect(t, new Vector2(size * .14f, size * .14f), Pal.Gold, order + 7, new Vector3((i % 2 * 2 - 1) * size * .43f, (i / 2 * 2 - 1) * size * .43f, 0), "corner");
            for (int i = 0; i < 3; i++) { hammer[i] = Ui.Rect(t, new Vector2(size * .2f, .035f), Gfx.Hex(0x3b455b), order + 6, new Vector3((i - 1) * size * .26f, (i == 1 ? .22f : -.25f) * size, 0), "hm"); hammer[i].transform.localEulerAngles = new Vector3(0, 0, 20 - i * 25); }
            lockT = Gfx.Go("lock", t, new Vector3(0, size * .12f, 0)).transform;
            Ui.Ring(lockT, size * .24f, Pal.Mute, order + 6, new Vector3(0, size * .13f, 0), "shackle");
            Ui.Rect(lockT, new Vector2(size * .26f, size * .2f), Pal.Mute, order + 7, default, "lockbody");
            Ui.Disc(lockT, size * .05f, Steel, order + 8, default, "hole");
            cost = Gfx.TextS(t, "", size * .24f, Pal.Ember, order + 9, new Vector3(0, -size * .27f, 0));
            num = Gfx.Text(t, "", size * .17f, Pal.Mute, order + 9, new Vector3(-size * .36f, size * .36f, 0));
        }

        void Inset(SpriteRenderer sr, float f) => sr.size = Vector2.one * (size * (1 - f));

        // mtype null = 각인 없음. locked면 무쇠 민면 + 값(costTxt)
        public void Set(int value, bool isLocked, string mtype, int mlv, string costTxt = "", Color? costCol = null)
        {
            v = value; locked = isLocked; bool mk = !locked && !string.IsNullOrEmpty(mtype) && mlv > 0; bool shield = mk && mtype == "shield", forge = mk && mtype == "forge", key = mk && mtype == "key";
            edge.color = locked ? Pal.Line : shield ? Pal.Blue : IvoryDk; Inset(edge, 0);
            gap.enabled = ring2.enabled = shield && mlv >= 2;
            if (gap.enabled) { Inset(gap, .05f); Inset(ring2, .1f); gap.color = Pal.Ivory; }
            Inset(body, shield ? (mlv >= 2 ? .16f : .08f) : .05f);
            bodyCol = locked ? Steel : Pal.Ivory; body.color = bodyCol;
            Color pc = shield ? Color.Lerp(Pal.Blue, Pal.Abyss, .35f) : key ? Pal.Violet : Pal.Pip;
            dy = mlv >= 2 ? 1.45f : 1; act = locked ? new int[0] : P[Mathf.Clamp(v, 1, 6)];
            for (int i = 0; i < 9; i++)
            {
                bool on = System.Array.IndexOf(act, i) >= 0;
                pip[i].enabled = on && !forge; pip[i].color = pc; pip[i].transform.localScale = Vector3.one * size * .17f;
                diaG[i].gameObject.SetActive(on && forge); diaG[i].localScale = new Vector3(1, dy, 1); diaG[i].GetChild(0).localScale = Vector3.one * size * .15f; diaG[i].GetChild(1).localScale = Vector3.one * size * .1f;
            }
            for (int i = 0; i < 4; i++) corner[i].enabled = forge && mlv >= 2;
            keyhole.enabled = key; keyhole.color = new Color(Pal.Violet.r, Pal.Violet.g, Pal.Violet.b, .22f); keyGlow.enabled = key && mlv >= 2; keyGlow.color = new Color(Pal.Violet.r, Pal.Violet.g, Pal.Violet.b, .45f);
            for (int i = 0; i < 3; i++) hammer[i].enabled = locked;
            lockT.gameObject.SetActive(locked);
            Gfx.SetText(cost, locked ? costTxt : ""); cost.color = costCol ?? Pal.Ember; Gfx.SetText(num, locked ? v.ToString() : "");
        }
        public void Heat(Color c, float k) { body.color = Color.LerpUnclamped(bodyCol, c, k); }
        // 달궈진 면에 비치는 눈 자리 (흰 점)
        public void Ghost(bool on, Color c) { for (int i = 0; i < 9; i++) { pip[i].enabled = on && System.Array.IndexOf(P[Mathf.Clamp(v, 1, 6)], i) >= 0; pip[i].color = c; } lockT.gameObject.SetActive(!on && locked); cost.gameObject.SetActive(!on); }
        public int PipCount => act.Length;
        // k번째 눈 스케일 배율 (찍히는 연출). 각인이 마름모면 그쪽도 같이.
        public void PipScale(int k, float s)
        {
            if (k < 0 || k >= act.Length) return; int i = act[k];
            pip[i].transform.localScale = Vector3.one * size * .17f * s; diaG[i].localScale = new Vector3(s, s * dy, 1);
        }
    }
}
