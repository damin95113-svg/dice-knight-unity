// 대장장이 눈 새기기 연출 (사용자 2026-12-23, 가마솥 장면 흐름 참고): 왼쪽 대장장이·모루, 오른쪽 도가니.
// 줄의 최대 눈 면이 모루로 → 쇠조각이 하나씩 도가니로 → 달아올라 불티 → 쇳물이 면으로 → 망치 3번 → 새 눈으로 바뀌며 빛남 → 줄로 돌아감. 약 2.1초.
// 시간표 하나(t)로 그린다: 클릭·Space·Enter면 그 자리에서 끝 상태로. 규칙(Rules.CarveRun)은 부르는 쪽이 먼저 끝낸다. 연출만.
// 인첸트 걸기 연출 (Enchant, 약 1초): 인첸트 칸에서 불티가 주사위로 흘러들고 → 망치 한 번 → 주사위가 희게 번쩍였다 인첸트 색으로 물든다.
// 그림: 대장장이·모루는 허브 픽셀 그림(px/smith_*) 재사용, 도가니는 코드로 찍은 임시 픽셀 그림.
// 대장장이 자세는 전부 smith_strike 한 장에서 꺼낸다 (1 = 망치를 모루에 내려놓고 선 자세 = 쉬는 자세, 0 = 들어올림): smith_idle 은 다른 그림 (키가 작고 수염이 없다, 발 자리도 6칸 다르다) 이라
// 쉬다가 두드릴 때 크기·자리가 튀었다 (2026-12-26 캡처). 같은 그림·같은 기준점만 쓰면 튀지 않는다. smith_strike 가 없을 때만 smith_idle 로 선다.
using System.Collections.Generic;
using System.Collections;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays
    {
        public static int QaCarveRow = -1; public static string QaFxShot;   // QA: 대장장이가 열리면 이 줄을 새기고 연출을 연속 캡처

        class ForgeStage
        {
            const float SK = 4 / 3f, AK = 1, PK = 4 / 3f, FaceS = .72f, T = 2.1f;   // 대장장이·도가니 4px, 모루 3px (허브와 같은 비율)
            // 한 단(주사위 3개 이하)일 때 판 안쪽 좌우 여백(-8.9~-5.7 / 5.7~8.9)에 들어가는 자리. 망치 끝(내려친 그림 +23.5, +9.5px) = 모루 윗면
            static readonly Vector3 SmithP = new Vector3(-8.0f, -1.85f, 0), AnvilP = new Vector3(-6.71f, -2.3f, 0), PotP = new Vector3(7.3f, -2.3f, 0);
            static readonly Vector3 HitP = SmithP + new Vector3(.94f, .38f, 0), FaceP = new Vector3(-6.78f, -1.13f, 0), Mouth = PotP + new Vector3(0, .9f, 0), From = new Vector3(-.26f, 2.56f, 0);
            static readonly Color LavaCold = Gfx.Hex(0x7a2618), LavaHot = Gfx.Hex(0xffd36a);

            readonly Overlays ov; readonly Transform root; readonly SpriteRenderer smith, anvil, pot, lava, fire, glow; readonly Sprite[] idle, hit;
            readonly bool keep; readonly int B; float vis, idleT, tapIn = 2.5f, tapT = -1, heat, heatTo, potK;
            public bool Talking;   // 말하는 동안 (대화창이 글을 찍는 동안) 몸이 1칸씩 까딱인다
            readonly List<ParticleSystem> fx = new List<ParticleSystem>();   // 연출이 뿌린 불티: 연출이 끝나면 남은 것을 지운다 (끝 장면에 불티가 남지 않게)

            public ForgeStage(Overlays ov, Transform panel, int B, bool keep)
            {
                this.ov = ov; this.B = B; this.keep = keep; vis = keep ? 1 : 0;
                root = Gfx.Go("forgeStage", panel).transform;
                idle = Gfx.Strip("smith_idle", true, SK); hit = Gfx.Strip("smith_strike", true, SK); var an = Gfx.Strip("smith_anvil_idle", true, AK);
                glow = Gfx.GlowSpr(root, Pal.Ember, 3.2f, B + 3, Mouth);
                smith = Gfx.Spr(root, hit != null && hit.Length >= 2 ? hit[1] : idle != null ? idle[0] : null, Color.white, B + 6, SmithP, "smith");
                anvil = Gfx.Spr(root, an != null ? an[0] : Gfx.Art("smith_anvil", 200), Color.white, B + 7, AnvilP, "anvil");
                fire = Gfx.GlowSpr(root, Pal.Ember, 1.5f, B + 5, PotP + new Vector3(0, .15f, 0));
                pot = Gfx.Spr(root, Pot(false), Color.white, B + 6, PotP, "pot");
                lava = Gfx.Spr(pot.transform, Pot(true), Color.white, B + 7, default, "lava");
                Tick(0);
            }

            // 고를 때도 매 프레임: 숨쉬기(idle 4프레임), 가끔 모루 두드림(한 단일 때만), 도가니 불빛
            public void Tick(float dt, bool busy = false)
            {
                idleT += dt; potK = Mathf.MoveTowards(potK, 0, dt * 6); heat = Mathf.MoveTowards(heat, heatTo, dt * 3);
                if (!busy && keep && hit != null) { tapIn -= dt; if (tapIn <= 0) { tapIn = Random.Range(4f, 6.5f); tapT = 0; } }
                if (tapT >= 0) { float p = tapT; tapT += dt; if (p < .16f && tapT >= .16f) { Ui.Snd("anvil_strike", 1, .25f); Spark(HitP, 4); } if (tapT > .3f || busy) tapT = -1; }
                if (!busy) Pose(tapT >= 0 ? (tapT < .16f ? 1 : 2) : 0);
                smith.transform.localPosition = SmithP + new Vector3(0, Talking && !busy && tapT < 0 && (int)(idleT * 9) % 2 == 0 ? SK * Gfx.Texel : 0, 0);
                float fl = Mathf.PerlinNoise(idleT * 3.1f, .4f);
                var w = A(Color.white, vis); smith.color = anvil.color = pot.color = w;
                lava.color = A(Color.Lerp(LavaCold, LavaHot, .25f + .75f * heat), vis);
                fire.color = A(Pal.Ember, vis * (.2f + .15f * fl + .45f * heat));
                glow.color = A(Pal.Ember, vis * (.05f + .04f * fl + .5f * heat));
                pot.transform.localScale = new Vector3(1 + .08f * potK, 1 - .08f * potK, 1);
            }
            // 0 쉼 (망치를 모루에 내려놓음) · 1 들어올림 · 2 내려침. 셋 다 smith_strike 그림이라 크기·발 자리가 같다
            void Pose(int f) { if (hit == null || hit.Length < 2) { if (idle != null) smith.sprite = idle[(int)(idleT * 6) % idle.Length]; } else smith.sprite = hit[f == 1 ? 0 : 1]; }
            Vector3 W(Vector3 p) { var q = root.TransformPoint(p); q.z = Layout.ZOverlay; return q; }
            ParticleSystem Fx(ParticleSystem p) { if (fx.Count > 24) fx.RemoveAll(x => !x); fx.Add(p); return p; }
            void ClearFx() { foreach (var p in fx) if (p) Object.Destroy(p.gameObject); fx.Clear(); }
            void Spark(Vector3 p, int n) => Fx(Gfx.Burst(W(p), Pal.Ember, n, 3f, .12f, .4f, 1.5f, B + 34));
            static float K01(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

            // newFace = 새로 생긴 눈, rowFace = 줄의 최대 눈 면(연출 동안 숨김, 날아가는 동안은 이전 눈 newFace-1), rows = 줄 묶음(어둡게), counter = 판 위 쇠조각 숫자
            public IEnumerator Play(int newFace, float rowSize, Transform rowFace, int cost, TextMesh counter, int before, int after, Fader rows)
            {
                Vector3 rp = rowFace.localPosition, lift = FaceP + new Vector3(0, .62f, 0); rowFace.gameObject.SetActive(false);
                float r0 = rowSize / FaceS; int n = Mathf.Clamp(cost / 3 + 1, 3, 7);
                var carry = new FaceV(root, FaceS, B + 20, rp); carry.Set(newFace - 1, false, null, 0); carry.t.localScale = Vector3.one * r0;
                var chips = new SpriteRenderer[n]; var jit = new Vector3[n];
                for (int i = 0; i < n; i++) { chips[i] = Ui.Diamond(root, .2f, Color.Lerp(Pal.Ember, Pal.Ivory, (i % 3) * .2f), B + 32, From, "chip"); chips[i].enabled = false; jit[i] = new Vector3(Random.Range(-.3f, .3f), 0, 0); }
                var blob = Ui.Disc(root, .3f, LavaHot, B + 33, Mouth, "blob"); var blobG = Gfx.GlowSpr(root, Pal.Ember, 1.3f, B + 32, Mouth); blob.enabled = blobG.enabled = false;
                var ring = Ui.Ring(root, 1f, Pal.Ivory, B + 31, FaceP, "ring"); ring.enabled = false;
                var cap = Gfx.TextS(root, "눈 " + newFace + " 새김", Ds.T36, Pal.Gold, B + 36, lift + new Vector3(0, .85f, 0)); cap.color = A(Pal.Gold, 0);
                float[] st = { 1.16f, 1.32f, 1.48f }; const float Rev = 1.58f, Back = 1.85f;
                float t = 0, pt = -1; int f = 0; Ui.Snd("forge_whoosh", 1, .4f);
                while (t < T)
                {
                    if (f++ > 0 && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) break;   // 확정 클릭과 같은 프레임은 건너뛴다
                    bool At(float x) => pt < x && t >= x;
                    // 줄은 어둡게, 두 단이면 무대가 나타난다
                    float dim = K01(t, 0, .15f) * (1 - K01(t, Back, Back + .2f));
                    rows.Set(1 - .88f * dim); if (!keep) vis = dim;
                    Tick(Time.deltaTime, true);
                    // a) 면이 줄에서 모루로
                    if (t < Rev) { float k = Ease.InOutQuad(K01(t, .08f, .4f)); carry.t.localPosition = Vector3.Lerp(rp, FaceP, k) + new Vector3(0, Mathf.Sin(k * Mathf.PI) * 1.1f, 0); carry.t.localScale = Vector3.one * Mathf.Lerp(r0, 1, k); }
                    if (At(.4f)) { Ui.Snd("land_thud", 1, .7f); ov.StartCoroutine(Tw.Squash(anvil.transform, .05f, .2f)); }
                    // b) 쇠조각이 하나씩 도가니로 (숫자도 같이 준다)
                    for (int i = 0; i < n; i++)
                    {
                        float a = .05f + i * .06f, k = K01(t, a, a + .3f); var c = chips[i];
                        if (!c) continue; c.enabled = t >= a && k < 1;
                        if (c.enabled) { c.transform.localPosition = Vector3.Lerp(From, Mouth + jit[i], Ease.InQuad(k)) + new Vector3(0, Mathf.Sin(k * Mathf.PI) * 1.4f, 0); c.transform.localEulerAngles = new Vector3(0, 0, 45 + k * 300); }
                        if (At(a + .3f))
                        {
                            Gfx.SetText(counter, (before - Mathf.RoundToInt((before - after) * (i + 1f) / n)).ToString());
                            Ui.Snd("scrap_tally", 1 + .06f * i, .45f); potK = 1; heatTo = .6f * (i + 1f) / n;
                            Fx(Gfx.Burst(W(Mouth), Pal.Ember, 3, 1.6f, .1f, .3f, -.4f, B + 34));
                        }
                    }
                    // c) 도가니가 달아오름: 빛 펄스 + 불티
                    if (At(.72f))
                    {
                        heatTo = 1; Ui.Snd("forge_whoosh", 1.25f, .7f); Lighting.Pulse(W(Mouth), Pal.Ember, 3.5f, 1.3f, .55f, order: B + 4);
                        Fx(Gfx.Burst(W(Mouth), Pal.Ember, 18, 3.2f, .14f, .7f, -.6f, B + 34)); Fx(Gfx.Burst(W(Mouth), LavaHot, 6, 1.5f, .2f, .4f, 0, B + 34));
                    }
                    // d) 쇳물 한 방울이 면으로
                    { float k = K01(t, .78f, 1.08f); blob.enabled = blobG.enabled = t >= .78f && k < 1; if (blob.enabled) { var p = Vector3.Lerp(Mouth, FaceP, k) + new Vector3(0, Mathf.Sin(k * Mathf.PI) * 2.4f, 0); blob.transform.localPosition = blobG.transform.localPosition = p; blobG.color = A(Pal.Ember, .7f); } }
                    if (At(1.08f)) { heatTo = .3f; carry.Heat(Pal.Ember, .85f); Ui.Snd("sparks", 1, .6f); Fx(Gfx.Burst(W(FaceP), LavaHot, 10, 2.2f, .12f, .4f, 1, B + 34)); }
                    // e) 망치 세 번 (들어올림 .09 · 내려침 .07)
                    int pose = 0;
                    for (int k = 0; k < st.Length; k++)
                    {
                        if (t >= st[k] - .09f && t < st[k]) pose = 1; else if (t >= st[k] && t < st[k] + .07f) pose = 2;
                        if (!At(st[k])) continue;
                        bool last = k == st.Length - 1;
                        Ui.Snd("anvil_strike", Mathf.Pow(2, 2 * k / 12f)); Spark(HitP, 14); Fx(Gfx.Burst(W(HitP), Pal.Ivory, 1, 0, .6f, .1f, 0, B + 35));
                        ov.StartCoroutine(Tw.Squash(anvil.transform, .06f, .14f));   // 다음 망치(.16 뒤) 전에 끝나야 기준 크기가 안 밀린다 ov.StartCoroutine(Tw.Shake(root.parent, last ? .06f : .035f, .14f));
                        Lighting.Pulse(W(HitP), Pal.Ember, 2.2f, .9f, .25f, order: B + 4);
                        carry.Heat(last ? Color.white : Pal.Ember, last ? 1 : .6f - .25f * k);
                    }
                    Pose(pose);
                    // f) 새 눈이 찍힌다: 흰 → 금 번쩍, 살짝 커졌다 돌아옴, 글자
                    if (At(Rev))
                    {
                        heatTo = 0; carry.Set(newFace, false, null, 0); for (int i = 0; i < carry.PipCount; i++) carry.PipScale(i, 0);
                        ring.enabled = true; Ui.Snd("quench", 1, .7f); Ui.Snd("face_unlock", 1, .8f);
                        Lighting.Pulse(W(lift), Pal.Gold, 3f, 1.2f, .5f, order: B + 4); Fx(Gfx.Burst(W(lift), Pal.Gold, 12, 2.4f, .12f, .5f, 0, B + 34));
                    }
                    if (t >= Rev)
                    {
                        float k = K01(t, Rev, Rev + .18f), b = K01(t, Back, Back + .22f), bk = Ease.InOutQuad(b);
                        for (int i = 0; i < carry.PipCount; i++) { float pk = K01(t, Rev + i * .025f, Rev + i * .025f + .1f); carry.PipScale(i, pk <= 0 ? 0 : Mathf.Lerp(1.5f, 1, pk)); }
                        carry.Heat(Color.Lerp(Color.white, Pal.Gold, K01(t, Rev, Rev + .1f)), 1 - K01(t, Rev + .08f, Rev + .3f));
                        var up = Vector3.LerpUnclamped(FaceP, lift, Ease.OutBack(k));
                        carry.t.localPosition = Vector3.Lerp(up, rp, bk) + new Vector3(0, Mathf.Sin(b * Mathf.PI) * .6f, 0);
                        float pop = Mathf.LerpUnclamped(1, 1.3f, Ease.OutBack(k)) - .3f * K01(t, Rev + .18f, Rev + .3f);
                        carry.t.localScale = Vector3.one * Mathf.Lerp(pop, r0, bk);
                        float rk = K01(t, Rev, Rev + .25f); ring.transform.localPosition = lift; ring.transform.localScale = Vector3.one * 2.4f * rk; ring.color = A(Pal.Ivory, 1 - rk); ring.enabled = rk < 1;
                        cap.transform.localPosition = lift + new Vector3(0, .8f + .25f * k, 0); cap.color = A(Pal.Gold, K01(t, Rev, Rev + .1f) * (1 - K01(t, Back, Back + .15f)));
                    }
                    pt = t; yield return null; t += Time.deltaTime;
                }
                // 끝 상태 (빨리감기도 같은 곳으로)
                Gfx.SetText(counter, after.ToString()); rows.Set(1); vis = keep ? 1 : 0; heatTo = heat = 0; Tick(0); ClearFx();
                foreach (var c in chips) if (c) Object.Destroy(c.gameObject);
                Object.Destroy(blob.gameObject); Object.Destroy(blobG.gameObject); Object.Destroy(ring.gameObject); Object.Destroy(cap.gameObject); Object.Destroy(carry.t.gameObject);
                rowFace.gameObject.SetActive(true);
            }

            // 인첸트 걸기 (약 1.05초). from = 고른 인첸트 칸, to = 주사위 눈 (둘 다 판 좌표), face = 그 눈 그림, icon = 인첸트 칸의 아이콘 (살짝 부푼다), sock = 그 주사위의 인첸트 자리 그림 (망치와 함께 또렷해지며 박힌다)
            // 불티 여섯이 호를 그리며 주사위로 (닿을 때마다 눈이 조금씩 물든다) → 망치 들어올림 · 내려침 → 눈이 희게 번쩍였다 인첸트 색으로, 고리 · 불티 · 인첸트 자리에 그림이 박힌다. 규칙(Rules.Enchant)은 부르는 쪽이 먼저 끝낸다
            public IEnumerator Enchant(Vector3 from, Vector3 to, FaceV face, Color col, Transform icon, SpriteRenderer sock)
            {
                const float Hit = .5f, End = 1.05f; const int n = 6;
                var sp = new SpriteRenderer[n]; var mid = new Vector3[n];
                for (int i = 0; i < n; i++) { sp[i] = Ui.Diamond(root, i % 2 == 0 ? .16f : .12f, Color.Lerp(col, Color.white, (i % 3) * .25f), B + 32, from, "spark"); sp[i].enabled = false; mid[i] = Vector3.Lerp(from, to, .5f) + new Vector3(Random.Range(-.5f, .5f), 1.1f + Random.Range(-.35f, .5f), 0); }
                var trail = Gfx.GlowSpr(root, col, 1.1f, B + 31, from); trail.enabled = false;
                var ring = Ui.Ring(root, 1f, col, B + 31, to, "ring"); ring.enabled = false;
                Vector3 fs0 = face.t.localScale, is0 = icon ? icon.localScale : Vector3.one, ss0 = sock ? sock.transform.localScale : Vector3.one;
                float t = 0, pt = -1; int f = 0; Ui.Snd("forge_whoosh", 1.3f, .5f);
                while (t < End)
                {
                    if (f++ > 0 && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) break;   // 확정 클릭과 같은 프레임은 건너뛴다
                    bool At(float x) => pt < x && t >= x;
                    Tick(Time.deltaTime, true);
                    if (icon) icon.localScale = is0 * (1 + .25f * Mathf.Sin(K01(t, 0, .3f) * Mathf.PI));
                    // a) 불티가 인첸트 칸에서 주사위로
                    Vector3 lead = from;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * .03f, k = K01(t, a, a + .3f), e = Ease.InQuad(k); var c = sp[i];
                        c.enabled = t >= a && k < 1;
                        if (c.enabled) { var p = Vector3.Lerp(Vector3.Lerp(from, mid[i], e), Vector3.Lerp(mid[i], to, e), e); c.transform.localPosition = p; c.transform.localEulerAngles = new Vector3(0, 0, 45 + k * 300); if (i == 0) lead = p; }
                        if (At(a + .3f)) { Ui.Snd("scrap_tally", 1.2f + .08f * i, .35f); face.Heat(col, .2f + .08f * i); Fx(Gfx.Burst(W(to), col, 3, 1.4f, .1f, .25f, 0, B + 34)); }
                    }
                    trail.enabled = sp[0].enabled; trail.transform.localPosition = lead; trail.color = A(col, .5f);
                    // b) 망치 한 번 (들어올림 .12 · 내려침 .1)
                    Pose(t >= Hit - .12f && t < Hit ? 1 : t >= Hit && t < Hit + .1f ? 2 : 0);
                    if (At(Hit))
                    {
                        Ui.Snd("anvil_strike"); Ui.Snd("mark_glint", 1, .8f); Ui.Snd("quench", 1.1f, .5f); Spark(HitP, 12);
                        ov.StartCoroutine(Tw.Squash(anvil.transform, .06f, .14f)); Lighting.Pulse(W(HitP), Pal.Ember, 2.2f, .9f, .25f, order: B + 4);
                        Lighting.Pulse(W(to), col, 2.6f, 1.1f, .4f, order: B + 4); Fx(Gfx.Burst(W(to), col, 20, 3f, .14f, .5f, .4f, B + 34)); Fx(Gfx.Burst(W(to), Color.white, 6, 1.6f, .18f, .3f, 0, B + 34));
                        ring.enabled = true;
                    }
                    // c) 눈이 희게 번쩍였다 인첸트 색으로 물든다: 살짝 커졌다 돌아옴, 고리. 인첸트 자리의 그림이 크게 찍혔다 제 크기로
                    if (t >= Hit)
                    {
                        float rk = K01(t, Hit, Hit + .3f);
                        face.Heat(Color.Lerp(Color.white, col, K01(t, Hit, Hit + .18f)), Mathf.Lerp(1, .5f, K01(t, Hit + .1f, Hit + .4f)));
                        face.t.localScale = fs0 * (Mathf.LerpUnclamped(1, 1.25f, Ease.OutBack(K01(t, Hit, Hit + .15f))) - .25f * K01(t, Hit + .15f, Hit + .32f));
                        ring.transform.localScale = Vector3.one * 2.6f * rk; ring.color = A(col, 1 - rk); ring.enabled = rk < 1;
                        if (sock) { sock.color = Color.white; sock.transform.localScale = ss0 * Mathf.LerpUnclamped(1.7f, 1, Ease.OutBack(K01(t, Hit, Hit + .22f))); }
                    }
                    pt = t; yield return null; t += Time.deltaTime;
                }
                // 끝 상태 (빨리감기도 같은 곳으로)
                face.t.localScale = fs0; face.Heat(col, .5f); if (icon) icon.localScale = is0; if (sock) { sock.color = Color.white; sock.transform.localScale = ss0; } Pose(0); Tick(0); ClearFx();
                foreach (var c in sp) if (c) Object.Destroy(c.gameObject);
                Object.Destroy(trail.gameObject); Object.Destroy(ring.gameObject);
            }

            // 임시 도가니 그림 32x26 (위에서 살짝 내려다본 쇠 도가니 + 다리 + 밑불). lava=true면 쇳물·불 칸만 흰색(색은 SpriteRenderer로)
            static Sprite potBody, potLava;
            static Sprite Pot(bool lavaLayer)
            {
                if (potBody) return lavaLayer ? potLava : potBody;
                const int Wd = 32, H = 26; var a = new Color32[Wd * H]; var b = new Color32[Wd * H];
                Color32 ol = Gfx.Hex(0x1b1424), iron = Gfx.Hex(0x4b4658), shade = Gfx.Hex(0x35303f), hi = Gfx.Hex(0x7b7490), rim = Gfx.Hex(0x625c76);
                bool In(int x, int y)
                {
                    float c = Mathf.Abs(x - 15.5f);
                    if (y == 2) return c <= 13; if (y >= 3 && y <= 5) return c <= 15;
                    if (y >= 6 && y <= 19) { float u = (y - 6) / 13f; return c <= 14.5f - 6 * u * u; }
                    if (y >= 20 && y <= 25) return c >= 5 && c <= 8 - (y - 20) * .3f;
                    return false;
                }
                bool Lava(int x, int y) { float c = Mathf.Abs(x - 15.5f); return (y == 3 || y == 4) && c <= 12; }
                bool Fire(int x, int y) { float c = Mathf.Abs(x - 15.5f); return y >= 20 && y <= 24 && c <= (24 - y) * .9f + .5f; }
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < Wd; x++)
                    {
                        int i = (H - 1 - y) * Wd + x; float cx = x - 15.5f;
                        if (Fire(x, y)) { byte v = (byte)(y >= 23 ? 255 : 200); b[i] = new Color32(v, v, v, 255); continue; }
                        if (!In(x, y)) continue;
                        bool edge = !In(x - 1, y) || !In(x + 1, y) || !In(x, y - 1) || !In(x, y + 1);
                        if (Lava(x, y)) { byte v = (byte)(Mathf.Abs(cx) < 6 && y == 3 ? 255 : 210); b[i] = new Color32(v, v, v, 255); continue; }
                        a[i] = edge ? ol : y <= 5 ? (y == 5 ? hi : rim) : cx < -7 ? hi : cx > 6 ? shade : iron;
                    }
                Sprite Mk(Color32[] px) { var tex = new Texture2D(Wd, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; tex.SetPixels32(px); tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, Wd, H), new Vector2(.5f, 0), Gfx.PxPPU / PK, 0, SpriteMeshType.FullRect); }
                potBody = Mk(a); potLava = Mk(b); return lavaLayer ? potLava : potBody;
            }
        }
    }
}
