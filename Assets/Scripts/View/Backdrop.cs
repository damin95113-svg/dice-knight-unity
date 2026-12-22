// 던전 배경 (art-bible: Abyss + 상단 광원 #5A2458 마젠타, 은은한 벽돌·횃불, 비네트, 느린 티끌). 주사위가 가장 밝아야 하므로 전부 낮은 대비.
using System.Collections;
using UnityEngine;

namespace DiceKnight
{
    public class Backdrop : MonoBehaviour
    {
        SpriteRenderer[] torch, torchGlow, torchHalo, dust, ember; float[] dph, eph; Vector3[] dbase, ebase; SpriteRenderer furnace, baseFill;
        SpriteRenderer top; SpriteRenderer[] wall; static Backdrop I; float rustK, rustTo;
        Transform scroll; float off, climbed;   // 층 오를 때 벽(벽돌·기둥·횃불)이 아래로 흐른다. 한 장 = 10.8u, 두 장을 위아래로 이어 루프
        const float TileH = 10.8f;
        static readonly Color TopN = Gfx.Hex(0xb88ae0, .3f), TopR = Gfx.Hex(0x4a2418, .45f), WallN = new Color(.86f, .94f, 1f, .55f), WallR = new Color(1f, .62f, .45f, .55f);
        // 녹슨 탑 (불씨 단계): 광원·벽돌은 녹빛, 횃불은 푸른 녹(파티나), 티끌은 쇳가루
        public static void Retint(bool rusted) { if (I != null) I.rustTo = rusted ? 1 : 0; }
        // 막별 배경색 (사용자 2026-12-21): 1막은 원래 마젠타, 2막은 차가운 푸른 동굴빛, 3막은 핏빛, 4막 톱니 시계탑은 녹청+황동, 5막 공허의 성좌는 남흑+창백한 금 (2026-12-22).
        // 무한 탑은 마지막 막 색. 녹슨 탑(불씨)이면 녹빛이 위에 덮인다
        static readonly Color[] ActTop = { TopN, Gfx.Hex(0x1f4f78, .5f), Gfx.Hex(0x7a1f26, .5f), Gfx.Hex(0x1e6e63, .5f), Gfx.Hex(0x2a1f66, .55f) };
        static readonly Color[] ActWall = { WallN, new Color(.66f, .84f, 1f, .5f), new Color(1f, .62f, .58f, .52f), new Color(.86f, .78f, .52f, .5f), new Color(.82f, .8f, 1f, .48f) };
        // 벽 바탕색 (폴리싱 2026-12-22): 1막은 타이틀 대장간의 차가운 푸른 돌, 나머지 막은 원래 어둠(Pal.Void)
        static readonly Color[] ActBase = { Gfx.Hex(0x2a1020), Pal.Void, Pal.Void, Pal.Void, Pal.Void };
        // 막별 티끌 색 (그래픽 2026-12-22): 1막 금빛 먼지, 2막 차가운 물방울빛, 3막 잿불, 4막 녹청 포자, 5막 창백한 별가루. 세기는 그대로, 색만
        static readonly Color[] ActDust = { new Color(1f, .82f, .45f), new Color(.62f, .86f, 1f), new Color(1f, .5f, .38f), new Color(.6f, 1f, .82f), new Color(.86f, .84f, 1f) };
        int act = -1, prevAct; float actK = 1;   // 막 전환은 .6초 교차 (예전엔 즉시)
        public static void SetAct(int a) { if (I == null) return; a = Mathf.Clamp(a, 0, ActTop.Length - 1); if (I.act == a) return; I.prevAct = I.act < 0 ? a : I.act; I.act = a; I.actK = I.act == I.prevAct ? 1 : 0; I.Paint(); }
        Color ActLerp(Color[] arr) => Color.Lerp(arr[prevAct], arr[Mathf.Max(0, act)], actK);
        Vector4 ActLerp(Vector4[] arr) => Vector4.Lerp(arr[prevAct], arr[Mathf.Max(0, act)], actK);
        // 막별 횃불·티끌·고유광 (그래픽 2라운드 2026-12-22, design/gfx-act-mood.md 표). 1막 열은 예전 상수 그대로. 2~5막은 1막보다 밝지 않게
        static readonly Color[] TorchCore = { new Color(1, .68f, .32f, 1), new Color(.78f, .92f, 1, .78f), new Color(1, .3f, .2f, 1), new Color(1, .8f, .42f, .84f), new Color(.92f, .86f, 1, .7f) };
        static readonly Color[] TorchGlowC = { new Color(1, .54f, .24f, 1), new Color(.55f, .8f, 1, .72f), new Color(1, .22f, .16f, 1), new Color(1, .72f, .3f, .72f), new Color(.8f, .72f, 1, .62f) };
        static readonly Vector4[] Flick = { new Vector4(.8f, .2f, 6, 0), new Vector4(.9f, .08f, 1.2f, 0), new Vector4(.66f, .3f, 11, 0), new Vector4(.86f, .08f, 3, 0), new Vector4(.94f, .05f, .5f, 0) };
        static readonly Vector4[] Flick2 = { new Vector4(.08f, 13, 0, 0), new Vector4(.02f, 2, 0, 0), new Vector4(.12f, 2.3f, 0, 0), new Vector4(0, 0, .14f, 0), new Vector4(.015f, .8f, 0, 0) };
        static readonly float[] EmberK = { 1, .25f, 1, .6f, .35f };
        static readonly Vector4[] DustV = { new Vector4(0, .12f, .4f, .32f), new Vector4(0, -.28f, .06f, .28f), new Vector4(.05f, .34f, .7f, .32f), new Vector4(.22f, .02f, .1f, .26f), new Vector4(0, .015f, .05f, .17f) };   // vx, vy, 흔들림, 알파
        static readonly Vector4[] DustB = { new Vector4(0, 1, 0, 0), new Vector4(0, 2.4f, 0, 0), new Vector4(0, 1, 0, 0), new Vector4(0, 1, 0, 0), new Vector4(.13f, 1, 0, 0) };   // 반짝임 진폭, 세로 늘림
        static readonly Color[] SigCol = { new Color(0, 0, 0, 0), Gfx.Hex(0x9fd8ff, .09f), Gfx.Hex(0xc0202a, .095f), Gfx.Hex(0xe0a848, .09f), Gfx.Hex(0xe8dca0, .09f) };
        static readonly Vector4[] SigPos = { Vector4.zero, new Vector4(-7.4f, 1.6f, 3.2f, 9), new Vector4(7.4f, 1f, 5, 8), new Vector4(0, 3.2f, 4, 4), new Vector4(5.8f, 3.6f, 2.2f, 2.2f) };   // x, y, w, h
        static readonly Vector4[] SigMot = { Vector4.zero, new Vector4(0, 0, .15f, .4f), new Vector4(0, 0, .25f, 1.1f), new Vector4(2.4f, 1.5708f, 0, 0), new Vector4(0, 0, .3f, .7f) };   // 좌우 진폭, 각속도, 숨쉬기, 각속도
        SpriteRenderer sig; float[] dsz; float dustX, dustY;
        float Fl(int a, int i, float t) { var f = Flick[a]; var g = Flick2[a]; return f.x + f.y * Mathf.PerlinNoise(t * f.z + i * 10, 0) + g.x * Mathf.Sin(t * g.y + i * 2) + g.z * Mathf.Pow(1 - Mathf.Repeat(t, 1), 6); }
        void Paint()   // 석판 벽 그림 (사용자 2026-12-22): 1막은 그림 색 그대로, 다른 막은 막 색을 곱한다
        {
            baseFill.color = Color.Lerp(ActLerp(ActBase), Pal.Void, rustK);
            var tc = Color.Lerp(Color.Lerp(ActLerp(ActTop), TopR, rustK), TopGold, gold); tc.a *= dim; top.color = tc;
            Color W(int k) => k == 0 ? Color.white : ActWall[k];
            var wc = Color.Lerp(W(prevAct), W(Mathf.Max(0, act)), actK); wc.a = 1; var wr = WallR; wr.a = 1; float wd = Mathf.Lerp(.35f, 1, dim);
            foreach (var w in wall) { var c = Color.Lerp(wc, wr, rustK) * wd; c.a = 1; w.color = c; }
        }
        // 퍼펙트 등 큰 순간: 티끌이 잠깐 반짝인다 (1초에 걸쳐 원래대로)
        float sparkle; public static void Sparkle(float k = 1) { if (I != null) I.sparkle = Mathf.Max(I.sparkle, k); }
        // 보스 장면 (그래픽 업그레이드 2026-12-22): 배경을 잠깐 가라앉혔다(dim<1) 되돌린다 — 밝기는 올리지 않고 대비로만. gold = 상단광 색을 금빛 쪽으로 (보스 처치)
        float dim = 1, dimTo = 1, dimSpd = 4, gold, goldTo, safety; static readonly Color TopGold = Gfx.Hex(0xffc860, .3f);
        public static void Dim(float to, float speed = 4) { if (I != null) { I.dimTo = Mathf.Clamp01(to); I.dimSpd = speed; I.safety = to < 1 ? 4 : 0; } }   // 연출이 끊겨도 4초 뒤엔 저절로 복귀
        public static void Gold(float to) { if (I != null) I.goldTo = Mathf.Clamp01(to); }

        public static void Build(Transform world)
        {
            var root = Gfx.Go("Backdrop", world, new Vector3(0, 0, Layout.ZBack)); var bd = root.AddComponent<Backdrop>(); I = bd;
            // 상단 광원: 화면 위 중앙, 반경 9u (지름 18)
            bd.baseFill = Gfx.Spr(root.transform, Gfx.Pixel(), ActBase[0], -100, Vector3.zero, "base"); bd.baseFill.transform.localScale = new Vector3(19.6f, 11.2f, 1);
            var top = bd.top = Gfx.Spr(root.transform, Gfx.Glow(), TopN, -49, new Vector3(0, 5.4f, 0), "topLight"); top.transform.localScale = new Vector3(18, 18, 1); // 비네팅(-50) 위에 약하게 (사용자 2026-12-19)
            // 벽 묶음 (벽돌·기둥·횃불): 같은 장을 y=0, y=10.8 두 벌 만들어 스크롤 루프. 벽돌 18줄(짝수)이라 위아래 이음매가 맞는다
            bd.scroll = Gfx.Go("wallScroll", root.transform, Vector3.zero).transform; var brick = BrickSprite();
            bd.wall = new SpriteRenderer[2]; bd.torch = new SpriteRenderer[4]; bd.torchGlow = new SpriteRenderer[4]; bd.torchHalo = new SpriteRenderer[4];
            for (int k = 0; k < 2; k++)
            {
                float oy = k * TileH; var sc = bd.scroll;
                bd.wall[k] = Gfx.Spr(sc, brick, Color.white, -99, new Vector3(0, oy, 0), "wall");
                // 횃불 받침 (기둥 세로 그림자는 석판 벽에서 세로줄로 보여 뺌, 사용자 2026-12-22)
                for (int i = -1; i <= 1; i += 2) { Gfx.Panel(sc, new Vector2(1.0f, .3f), Gfx.Hex(0x1d1a33, .6f), -97, new Vector3(i * 5.0f, oy + 3.3f, 0), 4, "cap"); }
                // 횃불 두 개
                for (int i = 0; i < 2; i++)
                {
                    int n = k * 2 + i; float x = i == 0 ? -4.9f : 4.9f; var g = Gfx.Go("torch", sc, new Vector3(x, oy + 2.9f, 0)).transform;
                    Gfx.Panel(g, new Vector2(.12f, .5f), Gfx.Hex(0x2a2038), -96, new Vector3(0, -.25f, 0), 3); Gfx.Panel(g, new Vector2(.34f, .1f), Gfx.Hex(0x3a2f4f), -96, new Vector3(0, 0, 0), 3);
                    bd.torchHalo[n] = Gfx.GlowSpr(g, Pal.Ember, 9f, -95, new Vector3(0, .1f, 0)); bd.torchGlow[n] = Gfx.GlowSpr(g, Pal.Ember, 5.2f, -95, new Vector3(0, .35f, 0)); bd.torch[n] = Gfx.GlowSpr(g, Pal.Ember, .5f, -94, new Vector3(0, .25f, 0));   // 횃불이 벽을 실제로 비춘다 (빛 웅덩이 + 넓은 무리)
                }
            }
            // 티끌
            bd.dust = new SpriteRenderer[14]; bd.dph = new float[14]; bd.dbase = new Vector3[14]; bd.dsz = new float[14];
            for (int i = 0; i < 14; i++) { var d = Gfx.Spr(root.transform, Gfx.Disc(), new Color(.75f, .7f, .95f, .22f), -93, Vector3.zero, "dust"); bd.dsz[i] = Random.Range(.04f, .09f); d.transform.localScale = Vector3.one * bd.dsz[i]; bd.dust[i] = d; bd.dph[i] = Random.value * 60; bd.dbase[i] = new Vector3(Random.Range(-9f, 9f), Random.Range(-5f, 5f), 0); }
            // 불씨: 오른쪽(화로 쪽, 버튼 위 빈 곳)과 횃불에서 떠오르는 주황 불티
            bd.ember = new SpriteRenderer[12]; bd.eph = new float[12]; bd.ebase = new Vector3[12];
            for (int i = 0; i < 12; i++) { var e = Gfx.Spr(root.transform, Gfx.Pixel(), new Color(1, .65f, .3f, 0), -47, Vector3.zero, "ember"); e.transform.localScale = Vector3.one * Gfx.Texel * (i % 3 == 0 ? 2 : 1); bd.ember[i] = e; bd.eph[i] = Random.value; bd.ebase[i] = i < 7 ? new Vector3(Random.Range(6.3f, 9.4f), -2.6f, 0) : new Vector3((i % 2 == 0 ? -4.9f : 4.9f) + Random.Range(-.25f, .25f), 3.2f, 0); }
            // 판 뒤 청록 보조광 (황혼 장미 D2, 사용자 2026-12-22): 와인색 벽과 보색 대비, 아주 약하게
            var spot = Gfx.GlowSpr(root.transform, Gfx.Hex(0x40b0c0, .22f), 1, -92, new Vector3(0, .9f, 0)); spot.transform.localScale = new Vector3(11, 8.5f, 1);
            bd.sig = Gfx.GlowSpr(root.transform, Color.clear, 1, -92); bd.sig.enabled = false;   // 막 고유광 (2~5막, 1막 없음)
            // 비네트
            var vg = Gfx.Spr(root.transform, VignetteSprite(), Color.white, -50, Vector3.zero, "vignette"); vg.transform.localScale = new Vector3(19.2f, 19.2f, 1);   // 스프라이트가 1 x 144/256u 라 두 축 모두 19.2배 = 19.2 x 10.8
            // 온도 대비 (타이틀 구도): 왼쪽은 차가운 돌빛, 오른쪽 아래는 화로 불빛 (턴 종료 금 버튼 쪽)
            var cold = Gfx.GlowSpr(root.transform, Gfx.Hex(0x2a7090, .1f), 1, -48, new Vector3(-9.6f, .8f, 0)); cold.transform.localScale = new Vector3(11, 14, 1);
            bd.furnace = Gfx.GlowSpr(root.transform, Gfx.Hex(0xff6a20, .16f), 1, -48, new Vector3(9.4f, -5.6f, 0)); bd.furnace.transform.localScale = new Vector3(13, 10, 1);
            var warm = Gfx.GlowSpr(root.transform, Gfx.Hex(0xff7a30, .07f), 1, -48, new Vector3(9.6f, 1.5f, 0)); warm.transform.localScale = new Vector3(9, 12, 1);
        }

        // UI 틀 마우스 광원 (사용자 2026-12-22 시안 B): 반경 4.6u, 세기 .8, 기본 밝기 62%, 높이 .8u. 터치·화면 밖이면 서서히 꺼진다
        static readonly int MouseId = Shader.PropertyToID("_DkMouse"), LightId = Shader.PropertyToID("_DkLight");
        float mouseOn;
        // -qamouse: 자동 캡처용 가짜 마우스 경로 (왼쪽 패널 → 주사위 판 → 턴 종료 → 위 바), 4초 한 바퀴
        static readonly bool qaMouse = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-qamouse") >= 0;
        static readonly Vector2[] QaPath = { new Vector2(-8.4f, -4f), new Vector2(-3.6f, -3.6f), new Vector2(0, -4f), new Vector2(4.4f, -3.6f), new Vector2(8f, -3.7f), new Vector2(8f, -.6f), new Vector2(6.4f, 4.9f), new Vector2(0, 5f), new Vector2(-7.2f, 4.9f) };
        void UiLight()
        {
            var mp = Input.mousePosition;
            bool on = Input.touchCount == 0 && mp.x >= 0 && mp.y >= 0 && mp.x <= Screen.width && mp.y <= Screen.height;
            mouseOn = Mathf.MoveTowards(mouseOn, on ? 1 : 0, Time.unscaledDeltaTime * 3);
            var m = Ui.Mouse();
            if (qaMouse) { on = true; mouseOn = 1; float u = Mathf.Repeat(Time.realtimeSinceStartup / 4f, 1) * (QaPath.Length - 1); int k = Mathf.Min((int)u, QaPath.Length - 2); float f = u - k; f = f * f * (3 - 2 * f); m = Vector2.Lerp(QaPath[k], QaPath[k + 1], f); }
            Shader.SetGlobalVector(MouseId, new Vector4(m.x, m.y, mouseOn, 0)); Shader.SetGlobalVector(LightId, new Vector4(4.6f, .8f, .62f, .8f));
        }

        void Update()
        {
            float t = Time.time;
            UiLight();
            if (safety > 0 && (safety -= Time.unscaledDeltaTime) <= 0) { dimTo = 1; goldTo = 0; dimSpd = 1.5f; }
            sparkle = Mathf.MoveTowards(sparkle, 0, Time.unscaledDeltaTime);
            if (rustK != rustTo || dim != dimTo || gold != goldTo || actK < 1) { actK = Mathf.MoveTowards(actK, 1, Time.unscaledDeltaTime / .6f); rustK = Mathf.MoveTowards(rustK, rustTo, Time.unscaledDeltaTime * 1.5f); dim = Mathf.MoveTowards(dim, dimTo, Time.unscaledDeltaTime * dimSpd); gold = Mathf.MoveTowards(gold, goldTo, Time.unscaledDeltaTime * 2); Paint(); }
            int A = Mathf.Max(0, act); Color rT = new Color(.55f, 1f, .78f, 1), rG = new Color(.37f, .77f, .63f, 1);
            Color tc = Color.Lerp(ActLerp(TorchCore), rT, rustK), gc = Color.Lerp(ActLerp(TorchGlowC), rG, rustK), dc = Color.Lerp(Color.Lerp(ActLerp(ActDust), new Color(.95f, .55f, .35f), rustK), new Color(1f, .9f, .55f), sparkle * .6f);
            Color tc0 = Color.Lerp(TorchCore[0], rT, rustK), gc0 = Color.Lerp(TorchGlowC[0], rG, rustK);   // 화로 불티는 모든 막에서 같은 불
            for (int n = 0; n < torch.Length; n++)
            {
                int i = n % 2; float f = Mathf.Lerp(Fl(prevAct, i, t), Fl(A, i, t), actK) * (.15f + .85f * dim);   // 막마다 불의 성격. 보스 장면엔 횃불도 잦아든다
                torchGlow[n].color = new Color(gc.r, gc.g, gc.b, .19f * gc.a * f); torchHalo[n].color = new Color(gc.r * .8f, gc.g * .5f, gc.b * .5f, .15f * gc.a * f); torch[n].color = new Color(tc.r, tc.g, tc.b, .7f * tc.a * f); torch[n].transform.localScale = new Vector3(.4f, .5f * f, 1);
            }
            Vector4 dv = ActLerp(DustV), db = ActLerp(DustB); dustX += Time.deltaTime * dv.x; dustY += Time.deltaTime * dv.y;   // 적분: 막이 바뀌어도 티끌이 순간이동하지 않는다
            for (int i = 0; i < dust.Length; i++)
            {
                float tt = t * .15f + dph[i], m = .6f + (i % 3) * .3f; float y = Mathf.Repeat(dbase[i].y + 5f + dustY * m - (climbed + off) * (1.2f + (i % 3) * .25f), 10f) - 5f;   // 오를 때 티끌은 벽보다 조금 빨리 (가까운 층)
                dust[i].transform.localPosition = new Vector3(Mathf.Repeat(dbase[i].x + 10 + dustX * m, 20) - 10 + Mathf.Sin(tt * 3) * dv.z, y, 0); dust[i].transform.localScale = new Vector3(dsz[i], dsz[i] * db.y, 1);
                float edge = Mathf.Min(1, (5f - Mathf.Abs(y)) * 1.5f); dust[i].color = new Color(dc.r, dc.g, dc.b, Mathf.Max(0, dv.w + db.x * Mathf.Sin(t * .9f + dph[i]) + .45f * sparkle) * Mathf.Clamp01(edge));
            }
            { int k = actK < .5f ? prevAct : A; float fade = Mathf.Abs(2 * actK - 1); var sc = SigCol[k]; var sp = SigPos[k]; var sm = SigMot[k];   // 막 고유광: 교차 가운데(알파 0)에서 자리를 바꾼다
              float a = sc.a * (1 + sm.z * Mathf.Sin(t * sm.w)) * fade * (.15f + .85f * dim) * (1 - rustK); sig.enabled = a > .001f;
              if (sig.enabled) { sig.transform.localPosition = new Vector3(sp.x + sm.x * Mathf.Sin(t * sm.y), sp.y, 0); sig.transform.localScale = new Vector3(sp.z, sp.w, 1); sig.color = new Color(sc.r, sc.g, sc.b, a); } }
            furnace.color = new Color(1, .42f, .13f, .14f + .03f * Mathf.PerlinNoise(t * 1.7f, 3));
            for (int i = 0; i < ember.Length; i++)
            {
                bool low = i < 7; float life = low ? 5.5f : 2.2f, k = Mathf.Repeat(t / life + eph[i], 1f);
                float y = ebase[i].y + k * (low ? 4.8f : 1.4f), x = ebase[i].x + Mathf.Sin((t + eph[i] * 9) * 2.1f) * .18f - (low ? k * .9f : 0);
                ember[i].transform.localPosition = new Vector3(Gfx.SnapTexel(x), Gfx.SnapTexel(y), 0);
                float a = Mathf.Sin(k * Mathf.PI) * (low ? 1 : Mathf.Lerp(EmberK[prevAct], EmberK[A], actK)); Color ec = low ? tc0 : tc, eg = low ? gc0 : gc;
                ember[i].color = Color.Lerp(new Color(ec.r, ec.g, ec.b, .85f * a), new Color(eg.r, eg.g * .6f, eg.b * .5f, .5f * a), k);
            }
        }

        // 층을 오를 때: 벽이 한 장(10.8u) 아래로 흘러 위층으로 올라가는 느낌. 끝나면 제자리와 같은 모습 (루프)
        public static IEnumerator Ascend(float dur = 1.1f)
        {
            if (I == null) yield break; var b = I;
            yield return Tw.Run(dur, Ease.InOutQuad, k => { b.off = k * TileH; b.scroll.localPosition = new Vector3(0, -b.off, 0); }, b);
            if (!b) yield break; b.climbed = Mathf.Repeat(b.climbed + TileH, 1000f); b.off = 0; b.scroll.localPosition = Vector3.zero;
        }

        static Sprite BrickSprite()
        {
            // 석판 벽 그림 (도트 1칸 = 1080p 2px, 화면 한 장 크기 960×540). 없으면 예전 코드 벽돌
            var art = Resources.Load<Texture2D>("Art/px/wall_slab");
            if (art != null) { art.filterMode = FilterMode.Point; art.wrapMode = TextureWrapMode.Clamp; return Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(.5f, .5f), art.width / 19.2f, 0, SpriteMeshType.FullRect); }
            const int W = 960, H = 540; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point }; var px = new Color32[W * H];
            int bw = 64, bh = 30; var line = new Color32(12, 10, 28, 90); Color32 tone = new Color32(78, 82, 112, 26), face = new Color32(78, 82, 112, 8), hi = new Color32(150, 152, 196, 46), sh = new Color32(6, 4, 16, 80), shB = new Color32(3, 2, 8, 175);   // 서브웨이 타일 면취: 위·왼쪽 밝은 모서리, 아래·오른쪽 그림자
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    int row = y / bh; int xo = (x + (row % 2) * (bw / 2)); int col = xo / bw; bool mortar = (y % bh) < 2 || (xo % bw) < 2;
                    uint h = (uint)(row * 73856093 ^ col * 19349663); bool lit = ((h >> 4) & 3) == 0;
                    int iy = y % bh, ix = xo % bw; px[y * W + x] = mortar ? line : (iy >= bh - 2 || ix < 4) ? hi : iy < 4 ? shB : ix >= bw - 2 ? sh : lit ? tone : face;
                }
            tex.SetPixels32(px); tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), W / 19.2f, 0, SpriteMeshType.FullRect);
        }
        static Sprite VignetteSprite()
        {
            const int W = 256, H = 144; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; var px = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    float dx = (x / (float)(W - 1) - .5f) * 2f, dy = (y / (float)(H - 1) - .5f) * 2f; float d = Mathf.Sqrt(dx * dx * .75f + dy * dy); float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01((d - .12f) / 1.1f));
                    px[y * W + x] = new Color32(4, 3, 8, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), W, 0, SpriteMeshType.FullRect);
        }
    }
}
