// 보드: 레인·타일·공격칸, 몬스터 배치(Sync), 예상 피해 칩, 층 도입/클리어, 플레이어 공격·적 턴 연출 (B02, B08, B10~B17).
// 규칙은 이미 State에 적용된 상태로 부른다: 뷰는 자기가 가진 "이전 모습"(MonsterView.m 참조)에서 Ev를 재생하며 새 상태로 가고, 마지막에 Sync(S)로 정확히 맞춘다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public class BoardView : MonoBehaviour
    {
        // 이 파일의 스케일 계산은 0.04u 짜리 픽셀 기준 (Gfx.Pixel은 1u라서 그대로 쓰면 25배로 커진다)
        static Sprite px; static Sprite Px() => px ? px : px = Sprite.Create(Gfx.Pixel().texture, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 100);
        public static BoardView I;
        public bool drawDefSlot = true;        // 방어칸 점선 테두리도 여기서 그린다 (Hud가 따로 그리면 끄기)

        State st; int cols, rows, hoverAt = -99, thawIn;
        Transform monRoot, laneHold, fxRoot;
        Transform[] lane; SpriteRenderer[][] tiles; List<MonsterView>[] L;
        Slot[] slots; Slot defSlot; float[] danger; Material dangerMat; Mesh[] dangerMesh; MeshRenderer[] dangerMr; Vector2[][] dangerUv; Color[][] dangerCol; float[] dangerBoost; float dangerScroll;
        Transform frost; bool freezeArmed; int[] monCount;
        static Sprite tileSpr; static Texture2D stripeTex;

        // ── 불꽃/티끌 풀 ──
        struct P { public bool on; public Vector3 pos; public Vector2 vel; public float life, max, size, grav; public bool shrink; public Color col; }
        P[] ps = new P[200]; SpriteRenderer[] psr; int psNext; Material defMat;

        class Slot
        {
            public Transform root; public Transform[] dash; public SpriteRenderer[] dsr; public Vector2 size; public float flow, hover, perim;
            public SpriteRenderer chip, art; public TextMesh num, tag, label, sub; public Vector3 center;
        }

        void Awake() { I = this; }

        static string Sfx(string cue, float pitch = 1, float vol = 1) { if (Game.I && Game.I.sfx) Game.I.sfx.Play(cue, pitch, vol); return cue; }
        static uint MonColor(string t)
        {
            switch (t) { case "slime": return 0x59d17d; case "bat": return 0x9a6ae0; case "goblin": return 0x8fbf55; case "imp": return 0xe2483d; case "skel": return 0xeee6d2; case "rune": return 0x77728c; case "split": return 0x4fb7e0; case "slimelet": return 0x82d6f2; case "orc": return 0xb5654a; case "priest": return 0x4b5fc1; case "hexer": return 0x7fbf6a; case "bomb": return 0x575468; default: return 0xb06bff; }
        }

        // ═══ 층 시작: 레인·타일·슬롯 ═══
        public void Build(State S)
        {
            I = this; st = S;
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            cols = S.cols.Count; rows = S.rows; Layout.FrontY = Layout.FrontYFor(rows); hoverAt = -99; selAt = -99; freezeArmed = false; thawIn = 0;
            laneHold = Gfx.Go("lanes", transform).transform; monRoot = Gfx.Go("mons", transform).transform; fxRoot = Gfx.Go("fx", transform).transform;
            lane = new Transform[cols]; tiles = new SpriteRenderer[cols][]; L = new List<MonsterView>[cols]; slots = new Slot[cols]; danger = new float[cols]; dangerBoost = new float[cols]; monCount = new int[cols];
            float top = Layout.FrontY + (rows - 1) * Layout.RowStep + .72f;
            if (tileSpr == null) { tileSpr = MakeTile(); stripeTex = MakeStripe(); }
            if (dangerMat == null) { dangerMat = new Material(Shader.Find("Sprites/Default")); dangerMat.mainTexture = stripeTex; }
            dangerMesh = new Mesh[cols]; dangerMr = new MeshRenderer[cols]; dangerUv = new Vector2[cols][]; dangerCol = new Color[cols][];
            for (int c = 0; c < cols; c++)
            {
                float x = Layout.LaneX(c, cols); L[c] = new List<MonsterView>();
                var lt = lane[c] = Gfx.Go("lane" + c, laneHold, new Vector3(x, 0, 0)).transform;
                // 레인 세로 배경·보스 테두리·띠 없음: 타일과 공격칸만 (사용자 2026-12-19)
                tiles[c] = new SpriteRenderer[rows];
                for (int r = 0; r < rows; r++)
                {
                    var tr = Gfx.Spr(lt, StoneTiles.Pick(c, r, S.stage), Color.white, 3, new Vector3(0, Layout.FrontY + r * Layout.RowStep, 0), "tile"); tiles[c][r] = tr; if (Lighting.LitMat) tr.sharedMaterial = Lighting.LitMat;   // 사건 빛이 돌 모서리를 훑는다 (광원 없으면 그대로)
                    if (r == 0) Gfx.Panel(lt, new Vector2(Layout.Tile, .06f), Pal.Line, 3, new Vector3(0, Layout.FrontY - .74f, 0), 4, "stage");
                }
                slots[c] = MakeSlot(lt, new Vector2(0, Layout.SlotY), Layout.SlotSize, true);
                // 위험 띠
                var dg = Gfx.Go("danger", transform, new Vector3(x, Layout.DangerY, 0)); var mf = dg.AddComponent<MeshFilter>(); var mr = dangerMr[c] = dg.AddComponent<MeshRenderer>(); mr.sharedMaterial = dangerMat; mr.sortingOrder = 4;
                var mesh = dangerMesh[c] = new Mesh(); float hw = Layout.DangerSize.x / 2, hh = Layout.DangerSize.y / 2;
                mesh.vertices = new[] { new Vector3(-hw, -hh), new Vector3(hw, -hh), new Vector3(hw, hh), new Vector3(-hw, hh) }; mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                dangerUv[c] = new Vector2[4]; dangerCol[c] = new Color[4]; mesh.uv = dangerUv[c]; mesh.colors = dangerCol[c]; mf.sharedMesh = mesh; mr.enabled = false;
            }
            defSlot = drawDefSlot ? MakeSlot(laneHold, Layout.DefSlot, Layout.DefSlotSize, false) : null;
            // 서리 테두리 (빙결 예약 중)
            frost = Gfx.Go("frost", transform, new Vector3(0, .95f, 0)).transform; var fc = new Color(Pal.Blue.r, Pal.Blue.g, Pal.Blue.b, .15f);
            Gfx.Panel(frost, new Vector2(8.4f, .12f), fc, 5, new Vector3(0, 3.6f), 4); Gfx.Panel(frost, new Vector2(8.4f, .12f), fc, 5, new Vector3(0, -3.6f), 4);
            Gfx.Panel(frost, new Vector2(.12f, 7.3f), fc, 5, new Vector3(-4.2f, 0), 4); Gfx.Panel(frost, new Vector2(.12f, 7.3f), fc, 5, new Vector3(4.2f, 0), 4); frost.gameObject.SetActive(false);
            // 불꽃 풀
            psr = new SpriteRenderer[ps.Length]; for (int i = 0; i < ps.Length; i++) { psr[i] = Gfx.Spr(fxRoot, Gfx.Glow(), Color.white, 61, Vector3.zero, "p"); psr[i].enabled = false; }
            defMat = psr[0].sharedMaterial;
            Sync(S);
        }

        Slot MakeSlot(Transform parent, Vector2 center, Vector2 size, bool lane)
        {
            var s = new Slot { size = size, center = lane ? new Vector3(center.x, center.y) : new Vector3(center.x, center.y) };
            s.root = Gfx.Go("slot", parent, new Vector3(center.x, center.y, 0)).transform;
            s.perim = 2 * (size.x + size.y); int n = Mathf.FloorToInt(s.perim / .2f); s.dash = new Transform[n]; s.dsr = new SpriteRenderer[n];
            for (int i = 0; i < n; i++) { s.dsr[i] = Gfx.Spr(s.root, Px(), Pal.Line, 3, Vector3.zero, "d"); s.dash[i] = s.dsr[i].transform; }
            PlaceDashes(s);
            foreach (var d in s.dsr) d.color = Color.clear;   // 칸 틀은 통짜 아틀라스 그림. 점선은 끌어다 놓을 때만 (UpdateSlot)
            if (lane) s.art = Ui.AtlasSpr(s.root, "attack_slot", 2);   // 방어칸 그림은 플레이어 패널 그림 안에 있다
            if (lane)
            {
                s.chip = Gfx.Panel(s.root, new Vector2(.8f, .34f), Pal.Gold, 6, new Vector3(-.2f, Layout.ProjChipY - Layout.SlotY), 8, "chip");
                s.num = Gfx.Text(s.root, "", Ds.T24, Pal.Pip, 7, new Vector3(-.2f, Layout.ProjChipY - Layout.SlotY));
                s.tag = Gfx.Text(s.root, "", Ds.T12, Pal.Gold, 7, new Vector3(.36f, Layout.ProjChipY - Layout.SlotY), TextAnchor.MiddleLeft);
                s.label = Gfx.Text(s.root, "공격", Ds.T24, Pal.Line, 7, Vector3.zero);   // 빈 칸 가운데
                s.sub = Gfx.Text(s.root, "", Ds.T12, Pal.Blue, 7, new Vector3(0, Layout.ProjChipY - Layout.SlotY + .28f));   // 칩 위
            }
            else
            {   // 방어칸: 오른쪽 위에 막을 양 칩
                var cp = new Vector3(size.x / 2 - .25f, size.y / 2 + .05f);
                s.chip = Gfx.Panel(s.root, new Vector2(.7f, .34f), Pal.Blue, 6, cp, 8, "chip");
                s.num = Gfx.Text(s.root, "", Ds.T24, Pal.Pip, 7, cp);
                s.tag = Gfx.Text(s.root, "", Ds.T12, Pal.Blue, 7, cp + new Vector3(.4f, 0), TextAnchor.MiddleLeft);
                s.label = Gfx.Text(s.root, "방어", Ds.T24, Pal.Blue, 7, Vector3.zero);   // 공격칸의 "공격"처럼 빈 방어칸에 이름 (빠진 설명 보충)
            }
            return s;
        }
        void PlaceDashes(Slot s)
        {
            int n = s.dash.Length; float w = s.size.x, h = s.size.y, sp = s.perim / n, len = sp * .6f;
            for (int i = 0; i < n; i++)
            {
                float d = ((i * sp + s.flow) % s.perim + s.perim) % s.perim; Vector3 p; bool horiz;
                float a = -w / 2, b = h / 2;
                if (d < w) { p = new Vector3(a + d, b); horiz = true; }
                else if (d < w + h) { p = new Vector3(w / 2, b - (d - w)); horiz = false; }
                else if (d < 2 * w + h) { p = new Vector3(w / 2 - (d - w - h), -b); horiz = true; }
                else { p = new Vector3(-w / 2, -b + (d - 2 * w - h)); horiz = false; }
                s.dash[i].localPosition = p; s.dash[i].localScale = horiz ? new Vector3(len / .04f, .03f / .04f, 1) : new Vector3(.03f / .04f, len / .04f, 1);
            }
        }

        static Sprite MakeTile()
        {
            const int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; var px = new Color32[n * n];
            Color a = Gfx.Hex(0x231b35), b = Gfx.Hex(0x1f182f), e = Gfx.Hex(0x352b4d); float rad = .12f / 1.3f * n, bw = .02f / 1.3f * n;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + .5f, rad, n - rad), cy = Mathf.Clamp(y + .5f, rad, n - rad); float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy));
                    float al = Mathf.Clamp01(rad - d + .5f); Color c = ((x + y) / 9) % 2 == 0 ? a : b; if (rad - d < bw) c = Color.Lerp(c, e, Mathf.Clamp01(bw - (rad - d)));
                    // 가장자리 직선 구간 테두리
                    float edge = Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y)); if (edge < bw) c = e;
                    c.a = al; px[y * n + x] = c;
                }
            tex.SetPixels32(px); tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n / Layout.Tile);
        }
        static Texture2D MakeStripe()
        {
            const int n = 32; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) px[y * n + x] = new Color32(255, 255, 255, 128);   // 줄무늬 없이 단색 채움, 진하기는 예전 줄무늬 평균 (사용자 2026-12-23)
            tex.SetPixels32(px); tex.Apply(); return tex;
        }

        // ═══ 위치 ═══
        float RowCenterY(int r) => Layout.FrontY + r * Layout.RowStep + .05f;
        // 앞 적이 쓰러진 열: 뒤 적은 적 턴 끝까지 한 칸 위에서 쉰다
        int Up(int c) => st != null && Rules.Held(st, c) ? 1 : 0;
        const float FootDY = -.02f;   // 바위 타일 그림 중심 기준 (윗면 가운데 ≈ +.15)
        Vector3 FeetPos(int c, int r, MonsterView v)
        {
            r += Up(c);
            return new Vector3(Layout.LaneX(c, cols), Layout.FrontY + r * Layout.RowStep + FootDY, Layout.ZMon);   // 크기와 상관없이 발은 타일 윗면 가운데 살짝 아래 (사용자 2026-12-19)
        }
        MonsterView Front(int c) => c >= 0 && c < cols && L[c].Count > 0 ? L[c][0] : null;

        public Vector3 MonsterPos(int c)
        {
            var v = Front(c); float x = Layout.LaneX(c, cols);
            return v ? new Vector3(x, RowCenterY(0), Layout.ZMon) : new Vector3(x, RowCenterY(0), Layout.ZMon);
        }
        public Vector3 SlotPos(int at, int k)
        {
            if (at == Rules.Def) { var g = Layout.GridPos(Layout.DefSlot, Layout.DefGridY, k); return new Vector3(g.x, g.y, Layout.ZDice); }
            if (at == Rules.Tray) return new Vector3(Layout.Tray.x, Layout.Tray.y, Layout.ZDice);
            var p = Layout.GridPos(new Vector2(Layout.LaneX(at, Mathf.Max(cols, 1)), Layout.SlotY), Layout.SlotGridY, k); return new Vector3(p.x, p.y, Layout.ZDice);
        }
        public int SlotAt(Vector3 w)
        {
            if (Mathf.Abs(w.x - Layout.Tray.x) <= Layout.TraySize.x / 2 && Mathf.Abs(w.y - Layout.Tray.y) <= Layout.TraySize.y / 2) return Rules.Tray;
            if (Mathf.Abs(w.x - Layout.DefSlot.x) <= Layout.DefSlotSize.x / 2 + .1f && Mathf.Abs(w.y - Layout.DefSlot.y) <= Layout.DefSlotSize.y / 2 + .1f) return Rules.Def;
            float top = Layout.FrontY + (rows - 1) * Layout.RowStep + .72f;
            if (w.y >= -2.8f && w.y <= top) for (int c = 0; c < cols; c++) if (Mathf.Abs(w.x - Layout.LaneX(c, cols)) <= Layout.LanePitch / 2) return c;
            return -99;
        }
        public void SetHover(int at) { hoverAt = at; }
        public int selAt = -99;   // 숫자키 배치용으로 고른 칸 (클릭으로 고르고 다시 누르면 해제)
        public void SetFreezeArmed(bool on) { freezeArmed = on; if (frost) frost.gameObject.SetActive(on); }

        // 데미지 칩(노란 칸) 위인가: 주사위가 놓인 공격칸 번호, 아니면 -99
        public int ChipAt(Vector2 w)
        {
            if (st == null || slots == null) return -99;
            for (int c = 0; c < cols && c < slots.Length; c++)
                if (slots[c] != null && slots[c].chip.gameObject.activeSelf && Mathf.Abs(w.x - (Layout.LaneX(c, cols) + .05f)) < .65f && Mathf.Abs(w.y - Layout.ProjChipY) < .24f) return c;
            return -99;
        }
        public bool HoverInfo(Vector3 w, out string title, out string stats, out string desc, out string art)
        {
            title = stats = desc = art = null; if (L == null) return false;
            for (int c = 0; c < cols; c++) for (int r = 0; r < L[c].Count; r++)
                {
                    var v = L[c][r]; if (!v || v.dying) continue; var tp = new Vector2(Layout.LaneX(c, cols), Layout.FrontY + (r + Up(c)) * Layout.RowStep);
                    if (Mathf.Abs(w.x - tp.x) > Layout.Tile / 2 || Mathf.Abs(w.y - tp.y) > Layout.Tile / 2) continue;
                    var d = v.m.Def; title = d.name; art = "mon_" + d.id;
                    stats = "체력 " + v.m.hp + "/" + v.m.max + (v.m.atk > 0 ? " · 공격 " + v.m.atk : "") + (v.m.heal > 0 ? " · 회복 " + v.m.heal : "") + " · " + v.m.every + "턴마다" + (v.m.armor > 0 ? " · 방어도 " + v.m.armor : "") + (v.m.rune > 0 ? " · 룬 " + v.m.rune : "") + (v.m.ban > 0 ? " · 금지된 눈 " + v.m.ban : "") + (d.boss ? " · 보스" : "");
                    desc = d.desc; return true;
                }
            return false;
        }

        // ═══ 상시 갱신 (애니메이션 없이 즉시) ═══
        public void Sync(State S)
        {
            st = S; if (freezeArmed && !S.freeze) SetFreezeArmed(false);   // 빙결이 적 턴에 쓰이면 서리 테두리도 끈다 (예전엔 층 끝·영수증까지 남았다, 사용자 2026-12-23)
            if (L == null || S.cols.Count != cols) return;
            if (thawIn > 0 && --thawIn == 0) Thaw();
            SyncDef(S); SyncLit(S);
            for (int c = 0; c < cols; c++)
            {
                var want = S.cols[c]; var old = L[c]; var nl = new List<MonsterView>(want.Count);
                for (int i = 0; i < want.Count; i++)
                {
                    MonsterView v = null; for (int k = 0; k < old.Count; k++) if (old[k] && old[k].m == want[i] && !old[k].dying) { v = old[k]; old[k] = null; break; }
                    if (!v) v = MonsterView.Create(monRoot, want[i], (S.bossCol == c || want[i].Def.twin && want[i].Def.boss) && (want[i].Def.boss || want[i].Def.elite));   // 엘리트도 보스 크기·등장 연출
                    nl.Add(v);
                }
                foreach (var o in old) if (o) o.Poof();
                L[c] = nl; var col = want;
                for (int r = 0; r < nl.Count; r++)
                {
                    var v = nl[r]; v.SyncFromMon(); v.SetBlend(r + Up(c) == 0 ? 1 : 0); v.transform.localPosition = FeetPos(c, r, v); v.fx.localScale = Vector3.one; v.fx.localPosition = Vector3.zero; v.liftY = 0; v.extraRot = 0; v.bloat = 1; v.hurtJit = 0;
                    bool wasK = v.kill, wasP = v.perfect; int wasS = v.splash; v.proj = 0; v.kill = false; v.perfect = false; v.splash = 0; v.armed = false; v.teleKind = 0; v.gameObject.SetActive(true);
                    if (r == 0 && Up(c) == 0)
                    {
                        int pj = Rules.ProjDmg(S, c); v.proj = pj; v.kill = pj > 0 && pj >= v.m.hp; v.perfect = v.kill && Rules.ProjPerfect(S, c); v.splash = Rules.ProjSplash(S, c);
                        if (Game.I != null && Game.I.phase == Phase.Input)   // 배치로 처치·퍼펙트·파편이 새로 켜지는 순간 한 번 반짝
                        {
                            if (v.perfect && !wasP) { v.Punch(1f); Burst(v.Center, Gfx.Hex(0xffd84a), 14, 2.6f, .13f, .5f, 0, true); Sfx("charge_chime", 1.25f, .55f); }
                            else if (v.kill && !v.perfect && !wasK) { v.Punch(.6f); Burst(v.Center, Pal.Ivory, 8, 1.8f, .1f, .35f, 0, true); Sfx("tile_pop", 1.35f, .45f); }
                            if (v.splash > 0 && wasS == 0) { v.Punch(.4f); Burst(v.Center, Gfx.Hex(0xffe9a0), 6, 1.4f, .09f, .35f, 0, true); }
                        }
                        bool acts = v.m.cd == 1 && (v.m.atk > 0 || v.m.heal > 0 || v.m.Def.hex);
                        v.teleKind = v.m.heal > 0 && v.m.atk == 0 ? 2 : v.m.Def.hex ? 3 : 1;
                        v.armed = acts && !v.kill && !(S.freeze && (Rules.Ch(S).skill == "freeze" || Rules.Ch(S).skill == "confuse")) && !v.frozen;
                    }
                    v.Refresh();
                }
                if (tiles != null) for (int r = 0; r < rows; r++) { var tc = tiles[c][r].color; tc.a = 1f; tiles[c][r].color = tc; }   // 빈 칸도 불투명 (사용자 2026-12-19)
                SyncSlot(S, c);
                bool dg = nl.Count > 0 && nl[0].ShowDanger && WillHit(nl[0].m); danger[c] = dg ? .18f : 0;   // 소환·회복·부화만 하는 차례엔 빨간 공격칸 없음 (사용자 2026-12-24)
            }
        }

        // 이번 행동이 플레이어를 때리는가: 공격력 0(회복·북·도둑), 번갈아 소환 차례(리치), 부화(거미 알)는 아니다
        static bool WillHit(Mon m) { if (m == null || m.atk <= 0) return false; var T = m.Def; return !(T.alt && m.mode == 1) && T.hatch == null && !T.gold; }

        void SyncDef(State S)
        {
            if (defSlot == null) return; var p = Rules.PowerAt(S, Rules.Def); bool has = false; foreach (var d in S.dice) if (d.at == Rules.Def) has = true;
            defSlot.chip.gameObject.SetActive(has); defSlot.num.gameObject.SetActive(has); defSlot.tag.gameObject.SetActive(has); if (defSlot.label) defSlot.label.gameObject.SetActive(!has);
            Gfx.SetText(defSlot.num, p.val.ToString()); Gfx.SetText(defSlot.tag, p.tag);   // 방어는 배수 없음: 족보 이름만 (염주·순례자 조건)
        }

        void SyncSlot(State S, int c)
        {
            var sl = slots[c]; int n = 0; foreach (var d in S.dice) if (d.at == c) n++;
            var p = Rules.PowerAt(S, c); var v = Front(c);
            bool has = n > 0; sl.label.gameObject.SetActive(!has); sl.chip.gameObject.SetActive(has); sl.num.gameObject.SetActive(has); sl.tag.gameObject.SetActive(has); Gfx.SetText(sl.sub, "");
            if (!has) return;
            int pj = Rules.ProjDmg(S, c); bool rb = Rules.RuneBlocked(S, c);
            Gfx.SetText(sl.num, pj.ToString()); sl.chip.color = rb ? Pal.Violet : v ? Pal.Gold : Pal.Mute; sl.num.color = rb ? Pal.Ink : Pal.Pip;
            bool ks = Rules.KShieldCol(S) == c;
            Gfx.SetText(sl.tag, Rules.SlotTag(S, c));   // 족보 없는 칸도 배수가 붙으면 보인다 (기사의 방패·조준 등. 전엔 페어 칸 ×1.5만 보여 방패가 그 칸에 붙은 듯 보였다)
            if (rb) Gfx.SetText(sl.sub, "룬 " + S.cols[c][0].rune + " 필요"); sl.sub.color = rb ? Pal.Violet : Pal.Blue;
            int ban = S.cols[c].Count > 0 ? S.cols[c][0].ban : 0; bool bb = false; if (!rb && ban > 0 && !(Rules.SkillLive(S, "aim") && n == 1)) foreach (var d in S.dice) if (d.at == c && !d.rusty && d.v == ban) bb = true;   // 눈먼 왕: 금지된 눈이 섞이면 빗나감
            if (bb) { Gfx.SetText(sl.sub, "금지 " + ban + " 섞임"); sl.sub.color = Pal.Red; sl.chip.color = Pal.Red; }
            bool arm = !rb && !bb && v != null && v.shownArmor > 0 && p.val > 0;
            if (arm) Gfx.SetText(sl.sub, p.val + " − " + Mathf.Min(p.val, v.shownArmor));
            else if (!rb && !bb && ks) { Gfx.SetText(sl.sub, "기사의 방패 +0.5"); sl.sub.color = Pal.Gold; }   // 방패 배수를 받는 칸 표시
            if (v != null) v.runeShake = rb;
        }

        void Thaw()
        {
            for (int c = 0; c < cols; c++) foreach (var v in L[c]) if (v && v.frozen)
                    {
                        v.frozen = false; v.SetTint(Color.white, 0);
                        for (int i = 0; i < 4; i++) Spark(v.Center + new Vector3((i % 2 - .5f) * .8f, (i / 2 - .5f) * .8f, -.2f), new Vector2(0, -.5f), Gfx.Hex(0xcfeeff), .12f, .3f, 1.5f, true);
                        if (v.shards != null) { Destroy(v.shards.gameObject); v.shards = null; }
                    }
            Sfx("freeze_thaw");
        }

        // ═══ 유물 발동 ═══
        int turnKills; readonly Dictionary<int, List<string>> contrib = new Dictionary<int, List<string>>();
        // 해결 직전에 부른다: 칸 값을 바꾼 유물(빼고 다시 계산하면 값이 달라지는 유물)을 열마다 기억 → 그 열 박자에 반짝. 배수·가산 유물은 Ev가 없어서.
        public void Snapshot(State S)
        {
            contrib.Clear();
            for (int c = 0; c < S.cols.Count; c++)
            {
                var l = Contrib(S, c); if (l != null) contrib[c] = l;
            }
        }
        // 그 칸 값을 바꾸는 유물: 하나씩 빼고 다시 계산해 값이 달라지면 기여 (배수·가산 모두)
        static List<string> Contrib(State S, int at)
        {
            if (!S.dice.Exists(d => d.at == at)) return null; int v0 = Rules.PowerAt(S, at).val; List<string> l = null;
            for (int i = 0; i < S.relics.Count; i++) { var id = S.relics[i]; S.relics[i] = "_"; int v = Rules.PowerAt(S, at).val; S.relics[i] = id; if (v != v0) (l = l ?? new List<string>()).Add(id); }   // "_" 자리 표시: 개수 유지 (수집가)
            return l;
        }
        // 배치 중: 지금 칸 값에 기여하는 유물을 HUD에서 은은하게 켜 둔다 (사용자 2026-12-18 "효과 발동될 때 옆에서 유물이 빛나게")
        readonly HashSet<string> lit = new HashSet<string>();
        void SyncLit(State S)
        {
            lit.Clear();
            if (Game.I != null && Game.I.phase == Phase.Input)
            {
                for (int c = Rules.Def; c < S.cols.Count; c++) { if (c == Rules.Tray) continue; var l = Contrib(S, c); if (l != null) foreach (var id in l) lit.Add(id); }
                if (Rules.KShieldCol(S) >= 0) lit.Add("kshield");
            }
            if (Game.I != null && Game.I.hud != null) Game.I.hud.SetLit(lit);
        }
        static RelicDef RelicOf(string id) { foreach (var r in Rules.RELICS) if (r.id == id) return r; foreach (var r in Rules.UNIQUE) if (r.id == id) return r; return null; }
        // HUD 아이콘 반짝 + 이름, (대상이 있으면) 대상 칸에 유물 색 반짝임
        public void RelicProc(string id, Vector3? tgt = null, int k = 0)
        {
            var rd = RelicOf(id); if (rd == null || Game.I == null || Game.I.hud == null) return; Game.I.hud.PulseRelic(id); if (Game.I.S != null && Rules.Has(Game.I.S, id)) PxFx.Play(fxRoot, "fx_relic", Z(Game.I.hud.RelicPos(id)), .7f, Color.Lerp(Gfx.Hex(rd.color), Color.white, .35f), 64, 14);
            if (tgt is Vector3 t)
            {
                var col = Gfx.Hex(rd.color); PxFx.Play(fxRoot, "fx_relic", Z(t + new Vector3((k % 3 - 1) * .35f, k / 3 * .3f, 0)), .75f, Color.Lerp(col, Color.white, .35f), 64, 14);   // 이름은 HUD 아이콘 옆에 (칸 위 글씨는 배지와 겹쳐 지저분했다)
            }
            if (k == 0) Sfx("relic_proc", 1, .45f);   // 한 박자에 한 번만
        }
        static Vector3 Z(Vector3 p) => new Vector3(p.x, p.y, Layout.ZPop + .4f);
        // 한 턴 연속 처치: "2연속!" — 처치가 늘수록 크게
        void StreakPop(int n, Vector3 at)
        {
            var p = at + new Vector3(0, 1.35f, 0); PxFx.Play(fxRoot, "fx_streak", Z(at + new Vector3(0, .1f, 0)), .8f + .1f * Mathf.Min(n, 5), Color.white, 49, 14); Popup(p, n + "연속!", n >= 4 ? Pal.Ember : Pal.Gold, Mathf.Min(.42f + .07f * (n - 2), .7f)); Sfx("combo_pair", 1 + .08f * (n - 2), .6f);   // 처치한 적 자리에서 (예전: 판 위 고정점 0,2.6 — 관통 처치 때 엉뚱한 칸에 불꽃, 사용자 2026-12-19)
        }

        // 배치 중: 퍼펙트로 잡힐 적에서 파편이 튈 양옆 적까지 금빛 점선 (흐르는 점)
        SpriteRenderer[] sDots; const int DotsPer = 7;
        void SplashLines()
        {
            if (sDots == null || !sDots[0]) { sDots = new SpriteRenderer[DotsPer * 8]; for (int i = 0; i < sDots.Length; i++) { sDots[i] = Gfx.Spr(fxRoot, Gfx.Disc(), Pal.Gold, 66, Vector3.zero, "sdot"); sDots[i].enabled = false; } }
            int n = 0; bool live = Game.I != null && Game.I.phase == Phase.Input;
            if (live) for (int c = 0; c < cols && n + DotsPer <= sDots.Length; c++)
                {
                    var a = Front(c); if (!a || !a.perfect || !a.kill || a.dying) continue;
                    for (int s2 = -1; s2 <= 1 && n + DotsPer <= sDots.Length; s2 += 2)
                    {
                        var b = Front(c + s2); if (!b || b.splash <= 0 || b.dying) continue;
                        Vector3 p0 = a.Center, p1 = b.Center; float ph = Time.time * 1.6f % 1;
                        for (int k = 0; k < DotsPer; k++)
                        {
                            float t = (k + ph) / DotsPer; var p = Vector3.Lerp(p0, p1, t); p.y += .75f * Mathf.Sin(t * Mathf.PI) + .45f; p.z = Layout.ZPop + .45f;
                            var d = sDots[n++]; d.enabled = true; d.transform.position = p; d.transform.localScale = Vector3.one * .12f; var col = Pal.Gold; col.a = Mathf.Sin(t * Mathf.PI) * .9f; d.color = col;
                        }
                    }
                }
            for (int i = n; i < sDots.Length; i++) if (sDots[i].enabled) sDots[i].enabled = false;
        }

        // ═══ 매 프레임: 슬롯 점선·위험 띠 ═══
        void Update()
        {
            if (L == null) return; float dt = Time.deltaTime;
            SplashLines();
            for (int c = 0; c < cols; c++) UpdateSlot(slots[c], hoverAt == c || selAt == c, dt);
            if (defSlot != null) UpdateSlot(defSlot, hoverAt == Rules.Def || selAt == Rules.Def, dt);
            dangerScroll = (dangerScroll + dt * .3f / .6f) % 1;
            for (int c = 0; c < cols; c++)
            {
                float a = danger[c] + dangerBoost[c]; if (dangerBoost[c] > 0) dangerBoost[c] = Mathf.Max(0, dangerBoost[c] - dt * 2.5f);
                var mr = dangerMr[c]; if (mr.enabled != a > .005f) mr.enabled = a > .005f; if (a <= .005f) continue;
                float ux = Layout.DangerSize.x / .6f, uy = Layout.DangerSize.y / .6f; var uv = dangerUv[c]; // 아래로 흐름: 내용이 -y로 가려면 uv 오프셋 +
                uv[0] = new Vector2(0, dangerScroll); uv[1] = new Vector2(ux, dangerScroll); uv[2] = new Vector2(ux, uy + dangerScroll); uv[3] = new Vector2(0, uy + dangerScroll);
                var col = dangerCol[c]; var rc = new Color(Pal.Red.r, Pal.Red.g, Pal.Red.b, a); col[0] = col[1] = col[2] = col[3] = rc; dangerMesh[c].uv = uv; dangerMesh[c].colors = col;
            }
            for (int i = 0; i < ps.Length; i++)
            {
                if (!ps[i].on) continue; ref var p = ref ps[i]; p.life -= dt; if (p.life <= 0) { p.on = false; psr[i].enabled = false; continue; }
                p.vel.y -= p.grav * dt; p.pos += new Vector3(p.vel.x, p.vel.y, 0) * dt; float k = p.life / p.max; var sr = psr[i];
                sr.transform.position = p.pos; sr.transform.localScale = Vector3.one * p.size * (p.shrink ? k : 1f); var c2 = p.col; c2.a *= p.shrink ? Mathf.Clamp01(k * 2f) : k; sr.color = c2;
            }
        }
        void UpdateSlot(Slot s, bool hov, float dt)
        {
            if (s == null) return; float tgt = hov ? 1 : 0; float old = s.hover; s.hover = Mathf.MoveTowards(s.hover, tgt, dt * 8f);
            if (s.hover > 0) { s.flow += dt * .5f; PlaceDashes(s); }
            if (s.hover != old || hov) { var c = Pal.Gold; c.a = s.hover; foreach (var d in s.dsr) d.color = c; if (s.art) s.art.color = Color.Lerp(Color.white, new Color(1.15f, 1.05f, .8f), s.hover); }
        }

        // ── 불꽃 / 팝업 / 링 ──
        public void Spark(Vector3 pos, Vector2 vel, Color c, float size, float life, float grav = 0, bool shrink = true, bool add = false)
        {
            if (psr == null) return; int i = psNext; psNext = (psNext + 1) % ps.Length;
            ps[i] = new P { on = true, pos = new Vector3(pos.x, pos.y, Layout.ZPop + .5f), vel = vel, life = life, max = life, size = size, grav = grav, shrink = shrink, col = c };
            var sr = psr[i]; sr.enabled = true; sr.sprite = add ? Gfx.Glow() : Gfx.Disc(); sr.sharedMaterial = add ? Gfx.Additive() : defMat; sr.transform.position = ps[i].pos; sr.transform.localScale = Vector3.one * size; sr.color = c;
        }
        void Burst(Vector3 pos, Color c, int n, float speed, float size, float life, float grav = 0, bool add = false)
        {
            for (int i = 0; i < n; i++) { float a = Random.value * 6.283f, s = speed * Random.Range(.4f, 1f); Spark(pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s, c, size * Random.Range(.5f, 1f), life * Random.Range(.6f, 1f), grav, true, add); }
        }
        public void Popup(Vector3 pos, string s, Color c, float size = .34f) { StartCoroutine(PopupCo(pos, s, c, size)); }
        IEnumerator PopupCo(Vector3 pos, string s, Color c, float size)
        {
            var tm = Gfx.TextS(fxRoot, s, size, c, 50); var tr = tm.transform; float x0 = pos.x + Random.Range(-.15f, .15f); tr.position = new Vector3(x0, pos.y, Layout.ZPop);
            yield return Tw.Run(.7f, null, k =>
            {
                float t = k * .7f; float pk = size >= .55f ? 1.55f : 1.3f; float sc = t < .1f ? pk * Ease.OutQuad(t / .1f) : t < .15f ? Mathf.Lerp(pk, 1, (t - .1f) / .05f) : 1; tr.localScale = Vector3.one * sc;
                tr.position = new Vector3(x0, pos.y + .6f * Ease.OutCubic(k), Layout.ZPop); var cc = size >= .55f && t < .12f ? Color.Lerp(Color.white, c, t / .12f) : c; cc.a = t > .45f ? 1 - (t - .45f) / .25f : 1; tm.color = cc;   // 큰 숫자는 흰빛으로 번쩍였다가 제 색
            }, tm);
            if (tm) Destroy(tm.gameObject);
        }
        void Ring(Vector3 pos, Color c, float d0, float d1, float dur, float a0 = .8f, float delay = 0) { StartCoroutine(RingCo(pos, c, d0, d1, dur, a0, delay)); }
        IEnumerator RingCo(Vector3 pos, Color c, float d0, float d1, float dur, float a0, float delay)
        {
            if (delay > 0) yield return Tw.Wait(delay);
            var r = Gfx.Spr(fxRoot, Gfx.Ring(), c, 62, new Vector3(pos.x, pos.y, Layout.ZPop + .4f), "ring"); r.sharedMaterial = Gfx.Additive();
            yield return Tw.Run(dur, Ease.OutCubic, k => { r.transform.localScale = Vector3.one * Mathf.Lerp(d0, d1, k); var cc = c; cc.a = a0 * (1 - k); r.color = cc; }, r);
            if (r) Destroy(r.gameObject);
        }
        void Flare(Vector3 pos, Color c, float size, float dur)
        {
            var g = Gfx.GlowSpr(fxRoot, c, 0, 62, new Vector3(pos.x, pos.y, Layout.ZPop + .4f)); StartCoroutine(Tw.Run(dur, null, k => { g.transform.localScale = Vector3.one * size * Mathf.Sin(Mathf.Min(1, k * 1.2f) * 3.14f * .5f + .0f) * (1 - k * .6f); var cc = c; cc.a = 1 - k; g.color = cc; }, g)); Destroy(g.gameObject, dur + .05f);
        }
        IEnumerator Fly(Vector3 a, Vector3 b, Color c, float dur, float arc, float size = .3f)
        {
            var g = Gfx.GlowSpr(fxRoot, c, size, 62, a); float nextS = 0;
            yield return Tw.Run(dur, Ease.InOutQuad, k => { var p = Vector3.Lerp(a, b, k); p.y += arc * Mathf.Sin(k * 3.14f); p.z = Layout.ZPop + .4f; g.transform.position = p; if (Time.time > nextS) { nextS = Time.time + .03f; Spark(p, Vector2.zero, c, size * .5f, .25f, 0, true, true); } }, g);
            if (g) Destroy(g.gameObject);
        }

        // 화면 전체 번쩍임 (가산): 퍼펙트 금빛 · 큰 피해 붉은빛 · 보스 처치 흰빛
        public void ScreenFlash(Color c, float a, float dur)
        {
            var f = Gfx.Spr(fxRoot, Px(), c, 96, new Vector3(0, 0, Layout.ZOverlay + .5f), "flash"); f.sharedMaterial = Gfx.Additive(); f.transform.localScale = new Vector3(24 / .04f, 14 / .04f, 1);
            StartCoroutine(Tw.Run(dur, Ease.OutQuad, k => { var cc = c; cc.a = a * (1 - k); f.color = cc; }, f)); Destroy(f.gameObject, dur + .05f);
        }
        // 퍼펙트 처치 → 금빛 불씨가 오른쪽 콤보 카운터로 날아가 숫자를 올린다
        IEnumerator PerfectFly(Vector3 from, int n)
        {
            yield return Fly(from + new Vector3(0, .3f, 0), Hud.PfAnchor, Pal.Gold, .38f, 1.1f, .45f);
            if (Game.I && Game.I.hud) Game.I.hud.PfBump(n);
        }
        // 보스·엘리트 처치: 멈칫 → 몸 곳곳에서 연쇄 폭발 (보스는 빛줄기) → 큰 충격파와 함께 쓰러짐. 엘리트는 짧고 덜 화려하게
        // 보스·엘리트 처치 화면 번쩍임 (그래픽 2026-12-22): 금빛 조명이 묻히지 않게 세기 절반, 흰빛 대신 크림·금빛. 되돌리려면 K=1, 색=Color.white
        static readonly Color BossFlashC = Gfx.Hex(0xffe2a8); const float BossFlashK = .5f;
        // 쌍둥이 보스(쌍둥이 별): v 말고 다른 몸이 판에 남아 있는가
        bool TwinLeft(MonsterView v) { for (int i = 0; i < L.Length; i++) foreach (var x in L[i]) if (x && x != v && x.m != null && x.m.Def.twin && x.m.Def.boss) return true; return false; }
        IEnumerator BossDeath(MonsterView v, Vector3 ctr, Color mc, bool elite)
        {
            v.dying = true; Backdrop.Dim(elite ? .6f : .4f, 8); StartCoroutine(TileDim(1, elite ? .75f : .6f, .15f)); ScreenFlash(BossFlashC, (elite ? .3f : .55f) * BossFlashK, elite ? .2f : .3f); Sfx("kill_pop", .6f); Sfx("armor_clank", .5f, .6f);
            if (!elite) { StartCoroutine(GodRays(ctr, mc, 1.5f)); Popup(ctr + new Vector3(0, 1.6f, 0), "격파!", Pal.Gold, .7f); }
            int n = elite ? 3 : 7; float step = elite ? .15f : .17f; var home = v.transform.localPosition; float rx = elite ? .55f : .8f, ry = elite ? .6f : .9f;
            for (int i = 0; i < n; i++)
            {
                yield return Tw.Wait(.05f); if (!v) break;
                var p = ctr + new Vector3(Random.Range(-rx, rx), Random.Range(-ry * .6f, ry), 0); float g = (i + 1f) / n;
                Burst(p, mc, 8, 1.8f, .14f, .4f, 2f); Burst(p, i % 2 == 0 ? Pal.Ember : Pal.Gold, 8, 2.2f, .12f, .35f, 0, true); Flare(p, Pal.Ivory, elite ? 1f : 1.3f, .14f); Ring(p, Pal.Ember, .2f, elite ? 1.1f : 1.5f, .25f);
                v.Flash(1, .06f); Game.I.Shake(.03f + .03f * g * (elite ? .5f : 1), .12f); Sfx("kill_pop", .65f + .06f * i, .7f);
                Lighting.Pulse(p + new Vector3(0, 0, -.3f), i % 2 == 0 ? Pal.Ember : Pal.Gold, elite ? 2.6f : 3.2f, 1.5f, .3f, .1f, false, .3f);   // 폭발마다 옆 몬스터·바닥이 그쪽에서 물든다
                float t0 = 0; while (t0 < step - .05f && v) { t0 += Time.deltaTime; float j = .05f + .06f * g; v.transform.localPosition = home + new Vector3(Random.Range(-j, j), Random.Range(-j, j) * .5f, 0); yield return null; }
            }
            if (v) v.transform.localPosition = home;
            // 마지막 한 방
            ScreenFlash(BossFlashC, (elite ? .35f : .8f) * BossFlashK, elite ? .3f : .55f);
            Ring(ctr, Pal.Gold, .4f, elite ? 4f : 8f, elite ? .4f : .55f); Ring(ctr, Color.white, .2f, elite ? 2.8f : 5f, .35f, .9f, .05f); if (!elite) Ring(ctr, mc, .3f, 6f, .5f, .8f, .12f);
            Burst(ctr, mc, elite ? 18 : 32, elite ? 2.6f : 3.4f, .2f, .8f, 2.5f); Burst(ctr, Pal.Gold, elite ? 14 : 28, elite ? 3f : 4f, .14f, .7f, 0, true); Burst(ctr, Pal.Ivory, 10, 2f, .1f, .5f, 0, true);
            PxFx.Play(fxRoot, "fx_kill", Z(ctr + new Vector3(0, -.15f, 0)), elite ? 1.8f : 2.6f, new Color(1, 1, 1, .9f), 62, 16);
            if (!elite) for (int i = 0; i < 26; i++) { float a = Random.Range(.2f, 2.94f); Spark(ctr, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(2.5f, 5f), i % 3 == 0 ? Pal.Ivory : Pal.Ember, Random.Range(.06f, .12f), Random.Range(.9f, 1.6f), 4.5f, true, true); }   // 하늘로 튀었다 떨어지는 불티
            Game.I.Shake(elite ? .1f : .2f, elite ? .3f : .5f); Sfx("rune_shatter", elite ? .85f : .65f); Sfx("kill_pop", .5f);
            Lighting.Pulse(ctr + new Vector3(0, 0, -.3f), Pal.Gold, elite ? 5f : 7f, elite ? 1.3f : 1.6f, elite ? .7f : 1.1f, .04f, false, .6f);   // 마지막 한 방: 판 전체가 금빛으로 물들었다 가라앉는다
            if (!elite) Backdrop.Gold(1); Backdrop.Sparkle(); StartCoroutine(BackdropBack(elite ? .3f : .9f, elite ? .75f : .6f));
            if (v) v.StartCoroutine(v.Die());
        }
        IEnumerator BackdropBack(float delay, float from) { yield return Tw.Wait(delay); Backdrop.Gold(0); Backdrop.Dim(1, 1.5f); yield return TileDim(from, 1, .6f); }   // 보스 장면 뒤 배경을 원래 값으로
        // 판 돌을 a→b 로 가라앉혔다 올린다 (1 = 원래 색). 보스 장면 대비용, 끝은 늘 원래 색
        IEnumerator TileDim(float a, float b, float dur)
        {
            void Set(float k) { var c = Color.Lerp(Gfx.Hex(0x6a5a80), Color.white, k); if (tiles != null) foreach (var col in tiles) if (col != null) foreach (var t in col) if (t) { c.a = t.color.a; t.color = c; } }
            yield return Tw.Run(dur, Ease.InOutQuad, k => Set(Mathf.Lerp(a, b, k)), this); Set(b);
        }
        // 빛기둥: 발밑에서 위로 솟는 가산 기둥 (보스 등장). 가운데 진하고 바깥 옅은 두 겹, 아래가 진하다
        IEnumerator LightColumn(Vector3 feet, Color c, float dur)
        {
            var g = new SpriteRenderer[2]; float[] w = { 1.7f, .6f }, a = { .3f, .55f };
            for (int i = 0; i < 2; i++) { g[i] = Gfx.Spr(fxRoot, Gfx.Glow(), c, 18 + i, feet, "column"); g[i].sharedMaterial = Gfx.Additive(); }
            yield return Tw.Run(dur, null, k =>
            {
                float h = Mathf.Lerp(.5f, 9f, Ease.OutCubic(Mathf.Min(1, k * 2.2f))), fade = k < .15f ? k / .15f : 1 - Ease.InQuad((k - .15f) / .85f);
                for (int i = 0; i < 2; i++) { if (!g[i]) continue; g[i].transform.position = feet + new Vector3(0, h * .32f, 0); g[i].transform.localScale = new Vector3(w[i], h, 1); var cc = c; cc.a = a[i] * fade; g[i].color = cc; }
            });
            foreach (var s in g) if (s) Destroy(s.gameObject);
        }
        IEnumerator GodRays(Vector3 ctr, Color mc, float dur)
        {
            const int N = 9; var rays = new SpriteRenderer[N]; var ang = new float[N]; var col = Color.Lerp(mc, Color.white, .6f);
            for (int i = 0; i < N; i++) { rays[i] = Gfx.Spr(fxRoot, Px(), col, 61, new Vector3(ctr.x, ctr.y, Layout.ZPop + .45f), "ray"); rays[i].sharedMaterial = Gfx.Additive(); ang[i] = i * 360f / N + Random.Range(-12f, 12f); }
            yield return Tw.Run(dur, null, k =>
            {
                for (int i = 0; i < N; i++)
                {
                    if (!rays[i]) continue; float len = Mathf.Lerp(.5f, 6f, Ease.OutCubic(k)) * (i % 2 == 0 ? 1 : .7f), w = Mathf.Lerp(.06f, .3f, k), a = ang[i] + 25 * k;
                    var tr = rays[i].transform; tr.localEulerAngles = new Vector3(0, 0, a); var d = Quaternion.Euler(0, 0, a) * Vector3.right; tr.position = new Vector3(ctr.x, ctr.y, Layout.ZPop + .45f) + d * len / 2; tr.localScale = new Vector3(len / .04f, w / .04f, 1);
                    var cc = col; cc.a = (k < .8f ? Mathf.Min(1, k * 3) : (1 - k) / .2f) * .4f; rays[i].color = cc;
                }
            });
            foreach (var r in rays) if (r) Destroy(r.gameObject);
        }

        // ═══ 층 도입 B02 ═══
        public IEnumerator FloorIntro(State S)
        {
            st = S; Sync(S); bool boss = S.bossCol >= 0; int total = S.reinf.Count; foreach (var c in S.cols) total += c.Count;
            for (int c = 0; c < cols; c++) { lane[c].localPosition = new Vector3(Layout.LaneX(c, cols), -8, 0); for (int r = 0; r < rows; r++) tiles[c][r].transform.localScale = Vector3.zero; }
            if (defSlot != null) defSlot.root.gameObject.SetActive(true);
            var all = new List<MonsterView>(); var order = new List<MonsterView>();
            for (int c = 0; c < cols; c++) foreach (var v in L[c]) { v.gameObject.SetActive(false); order.Add(v); }
            if (S.stage == 0 && (Qa.Active ? OpenBeatQa : Tutorial.Done)) yield return OpenBeat();   // 빈 탑에 빛이 먼저. 튜토리얼 판 1층엔 없다
            order.Sort((a, b) => { int ra = L[IndexLane(a)].IndexOf(a), rb = L[IndexLane(b)].IndexOf(b); if (boss && a.boss != b.boss) return a.boss ? 1 : -1; return ra != rb ? ra.CompareTo(rb) : IndexLane(a).CompareTo(IndexLane(b)); });
            string name = Hud.FloorName(S.stage);
            StartCoroutine(Banner((S.stage + 1) + "층 · " + name, (S.form != null ? "「" + S.form + "」 · " : "") + cols + "열 · 몬스터 " + total, Pal.Gold, .25f, .6f, .2f));   /* 기믹 배치 이름 (Core/Placement.cs) */ Sfx("floor_banner");
            for (int c = 0; c < cols; c++) StartCoroutine(RiseLane(c, c * .06f));
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) StartCoroutine(PopTile(c, r, .1f + r * .12f + c * .03f, r));
            yield return Tw.Wait(.3f);
            int pend = 0;
            foreach (var v in order)
            {
                if (!v) continue; if (v.boss) { yield return Tw.Wait(.1f); yield return SummonBoss(v); continue; }
                int c = IndexLane(v); StartCoroutine(Counted(IntroDrop(v, c, L[c].IndexOf(v)), () => pend--)); pend++; yield return Tw.Wait(.07f);
            }
            while (pend > 0) yield return null;
            yield return Tw.Wait(.3f);
            Sync(S);
        }
        // 1층 첫 진입 (사용자 2026-12-23 오프닝 연출): 어두운 탑 안에서 양쪽 횃불 자리에 빛이 차례로 켜지고, 밝아지는 동안 층이 깔린다. 클릭·키 = 바로 다음
        public static bool OpenBeatQa;   // QA GFX_open만 켠다 (다른 QA 장면은 예전 그대로)
        IEnumerator OpenBeat()
        {
            Backdrop.Dim(.3f, 10);
            float t = 0; int lit = 0; var fl = new SpriteRenderer[2];
            while (t < .75f && !(t > .05f && Input.anyKeyDown))
            {
                t += Time.deltaTime;
                if (lit < 2 && t >= .15f + lit * .28f)
                {
                    var p = new Vector3(lit == 0 ? -4.9f : 4.9f, 3.2f, 0);
                    fl[lit] = Gfx.GlowSpr(transform, Ember(.55f), 2.4f, -46, p); Lighting.Pulse(p, Pal.Ember, 5.5f, 1.3f, 1f, .1f, false, .6f, false);
                    Sfx("forge_whoosh", 1.2f + .15f * lit, .3f); Burst(p, Pal.Ember, 6, .7f, .3f, .6f, -.3f, false); lit++;
                }
                yield return null;
            }
            Backdrop.Dim(1, 2.2f);
            foreach (var s in fl) if (s) StartCoroutine(FadeOut(s, .55f, .8f));   // 층이 깔리는 동안 불꽃은 벽 횃불 속으로 잦아든다
        }
        static Color Ember(float a) { var c = Pal.Ember; c.a = a; return c; }
        IEnumerator FadeOut(SpriteRenderer s, float a0, float dur) { yield return Tw.Run(dur, null, k => { if (s) s.color = Ember(a0 * (1 - k)); }, s); if (s) Destroy(s.gameObject); }
        int IndexLane(MonsterView v) { for (int c = 0; c < cols; c++) if (L[c].Contains(v)) return c; return 0; }
        IEnumerator Counted(IEnumerator it, System.Action done) { yield return it; done(); }
        IEnumerator RiseLane(int c, float delay) { yield return Tw.Wait(delay); var tr = lane[c]; var a = tr.localPosition; var b = new Vector3(a.x, 0, 0); yield return Tw.Run(.25f, Ease.OutCubic, k => tr.localPosition = Vector3.Lerp(a, b, k), tr); tr.localPosition = b; }
        IEnumerator PopTile(int c, int r, float delay, int rowForPitch)
        {
            yield return Tw.Wait(delay); var tr = tiles[c][r].transform; if (c == 0) Sfx("tile_pop", 1 + .08f * rowForPitch, .5f);
            yield return Tw.Run(.15f, Ease.OutBack, k => tr.localScale = Vector3.one * k, tr); tr.localScale = Vector3.one;
        }
        IEnumerator IntroDrop(MonsterView v, int c, int r)
        {
            if (!v) yield break; v.gameObject.SetActive(true); var home = FeetPos(c, r, v); v.SetUiAlpha(0); v.ui.gameObject.SetActive(false);
            var from = new Vector3(home.x, Layout.DropStartY, home.z);
            yield return Tw.Run(.28f, Ease.InQuad, k => v.transform.localPosition = Vector3.LerpUnclamped(from, home, k), v);
            if (!v) yield break; v.transform.localPosition = home; v.ui.gameObject.SetActive(true); Sfx("drop_thud", 1, .4f); StartCoroutine(v.Land()); Dust(v.transform.position);
        }
        IEnumerator SummonBoss(MonsterView v)
        {
            if (!v) yield break; int c = IndexLane(v); var home = FeetPos(c, 0, v); v.gameObject.SetActive(true); v.ui.gameObject.SetActive(false); v.transform.localPosition = home; v.fx.localScale = new Vector3(1, 0, 1);
            var ctr = new Vector3(home.x, RowCenterY(0), 0); Sfx("summon_rise");
            // 조명 (그래픽 업그레이드 2026-12-22): 배경·횃불이 가라앉고 → 바닥 원에서 보랏빛이 올라와 보스가 아래에서 비친 실루엣으로 솟는다 → 색이 돌아오며 배경 복귀
            Backdrop.Dim(.3f, 5); StartCoroutine(TileDim(1, .2f, .25f)); v.Silhouette(0); var feet = v.transform.position;
            StartCoroutine(Circle(ctr, Pal.Violet, 1.6f, .35f)); StartCoroutine(LightColumn(new Vector3(feet.x, feet.y, Layout.ZPop + .45f), Pal.Violet, 1.4f));
            Lighting.Pulse(feet + new Vector3(0, -.15f, -.3f), Pal.Violet, 3.4f, 2.4f, 1.5f, .25f, false, .25f);
            yield return Tw.Run(.35f, Ease.OutBack, k => v.fx.localScale = new Vector3(1, Mathf.Max(.001f, k), 1), v);
            if (!v) { Backdrop.Dim(1, 2.5f); StartCoroutine(TileDim(.2f, 1, .3f)); yield break; }
            v.ui.gameObject.SetActive(true); v.fx.localScale = Vector3.one; Game.I.Shake(.06f, .16f);
            StartCoroutine(Banner(Rules.MON[v.t].name, null, Pal.Violet, .15f, .6f, .15f, .6f, RowCenterY(1) + .5f));   // 보스 그림 위 빈 타일에
            yield return Tw.Wait(.15f); Backdrop.Dim(1, 2.5f); StartCoroutine(TileDim(.2f, 1, .5f));
            yield return Tw.Run(.5f, Ease.InOutQuad, k => { if (v) v.Silhouette(k); }, v); if (v) v.Silhouette(1);
            yield return Tw.Wait(.3f);
        }
        void Dust(Vector3 pos) { for (int i = 0; i < 6; i++) Spark(pos + new Vector3(Random.Range(-.3f, .3f), .05f, 0), new Vector2(Random.Range(-.5f, .5f), Random.Range(.1f, .4f)), new Color(.65f, .6f, .75f, .6f), .14f, .4f, 0, true); }
        IEnumerator Circle(Vector3 pos, Color c, float d, float dur)
        {
            var r = Gfx.Spr(fxRoot, Gfx.Ring(), c, 40, new Vector3(pos.x, pos.y - .4f, Layout.ZMon + .05f), "circle"); r.sharedMaterial = Gfx.Additive(); var rr = r.transform;
            var r2 = Gfx.Spr(rr, Gfx.Ring(), c, 40, Vector3.zero, "c2"); r2.sharedMaterial = Gfx.Additive(); r2.transform.localScale = Vector3.one * .6f;
            yield return Tw.Run(dur, Ease.OutCubic, k => { rr.localScale = new Vector3(d * k, d * k * .45f, 1); rr.localEulerAngles = new Vector3(0, 0, 0); var cc = c; cc.a = .9f * (1 - k * .5f); r.color = cc; r2.color = cc; }, r);
            yield return Tw.Wait(.15f); if (r) Destroy(r.gameObject);
        }
        IEnumerator Banner(string a, string b, Color col, float inT, float hold, float outT, float size = .9f, float y = 1.0f)
        {
            var tm = Gfx.TextS(fxRoot, a, size, col, 90); var tr = tm.transform; TextMesh sub = null;
            if (b != null) sub = Gfx.TextS(tr, b, Ds.T24, Pal.Mute, 90, new Vector3(0, -.75f * size / .9f * 0 - .75f, 0));
            tr.position = new Vector3(-12, y, Layout.ZOverlay + 1);
            yield return Tw.Run(inT, Ease.OutBack, k => tr.position = new Vector3(Mathf.LerpUnclamped(-12, 0, k), y, Layout.ZOverlay + 1), tm);
            yield return Tw.Wait(hold);
            yield return Tw.Run(outT, Ease.InCubic, k => tr.position = new Vector3(Mathf.Lerp(0, 12, k), y, Layout.ZOverlay + 1), tm);
            if (tm) Destroy(tm.gameObject);
        }

        // ═══ 층 클리어 B17 ═══
        public IEnumerator FloorClear(State S)
        {
            Sync(S);
            for (int c = 0; c < cols; c++) StartCoroutine(TileWave(c, c * .04f));
            yield return Tw.Wait(.2f); Sfx("floor_clear"); ScreenFlash(Pal.Gold, .12f, .4f);
            Color[] cc = { Pal.Gold, Pal.Gold, Pal.Ivory, Pal.Blue, Pal.Green, Pal.Red };
            for (int i = 0; i < 40; i++) { float x = Random.Range(-8f, 8f); var cl = cc[i % cc.Length]; Spark(new Vector3(x, 5.6f + Random.Range(0, 1.5f), 0), new Vector2(Random.Range(-.4f, .4f), -Random.Range(1.5f, 2.6f)), cl, .09f, 2.2f, 0, false); }
            yield return Tw.Wait(.1f);
            string sub = "체력 " + Mathf.Max(0, S.hp) + "/" + S.max;
            var tm = Gfx.TextS(fxRoot, (S.stage + 1) + "층 돌파!", Ds.D72, Pal.Gold, 90); var tr = tm.transform; tr.position = new Vector3(0, 1, Layout.ZOverlay + 1); tr.localScale = Vector3.zero;
            var st2 = Gfx.TextS(tr, sub, Ds.T24, Pal.Mute, 90, new Vector3(0, -.75f, 0));
            yield return Tw.Run(.3f, Ease.OutBack, k => tr.localScale = Vector3.one * k, tm);
            yield return Tw.Wait(.9f);
            yield return Tw.Run(.2f, null, k => { var c1 = tm.color; c1.a = 1 - k; tm.color = c1; var c2 = st2.color; c2.a = 1 - k; st2.color = c2; }, tm);
            if (tm) Destroy(tm.gameObject);
        }
        IEnumerator TileWave(int c, float delay)
        {
            yield return Tw.Wait(delay);
            for (int r = 0; r < rows; r++) { var tr = tiles[c][r].transform; StartCoroutine(Tw.Run(.15f, null, k => tr.localPosition = new Vector3(0, Layout.FrontY + 0 + 0, 0) + new Vector3(0, tr.localPosition.y * 0, 0), tr)); }
            foreach (var v in L[c]) if (v) StartCoroutine(Hop(v.transform, .08f, .15f));
            for (int r = 0; r < rows; r++) StartCoroutine(Hop(tiles[c][r].transform, .08f, .15f));
        }
        IEnumerator Hop(Transform tr, float h, float dur) { var b = tr.localPosition; yield return Tw.Run(dur, null, k => tr.localPosition = b + new Vector3(0, h * Mathf.Sin(k * 3.14f), 0), tr); if (tr) tr.localPosition = b; }

        // ═══ 플레이어 공격 B11 ═══
        public IEnumerator PlayPlayer(State S, List<Ev> ev)
        {
            st = S; if (L == null) yield break; turnKills = 0;
            // 레인별 이벤트 묶기. wave/echo 이후는 꼬리(전체 연출)
            var groups = new Dictionary<int, List<Ev>>(); var tail = new List<Ev>(); int cur = -1; bool inTail = false;
            foreach (var e in ev)
            {
                if (e.k == "ward" || e.k == "revive" || e.k == "delay" || e.k == "blood") continue;   // 보드 연출 없음 (Game이 유물 반짝임)
                if (e.k == "relic" && !inTail) { if (cur >= 0) groups[cur].Add(e); else RelicProc(e.t); continue; }   // 유물 발동은 그 레인 박자에 (레인 전이면 바로)
                if (e.k == "mend") { if (e.v > 0) yield return MendBeat(e.v); continue; }   // 스킬 회복·백팔 염주 (내 턴)
                if (e.k == "wave" || e.k == "echo" || e.k == "fork" || e.k == "burst") inTail = true;
                if (inTail) { tail.Add(e); continue; }
                if (e.k == "charge") { if (cur >= 0) groups[cur].Add(e); continue; }
                if (e.c != cur || !groups.ContainsKey(e.c)) { cur = e.c; if (!groups.ContainsKey(cur)) groups[cur] = new List<Ev>(); }
                groups[cur].Add(e);
            }
            // 방어칸
            int nDef = 0; foreach (var d in S.dice) if (d.at == Rules.Def) nDef++;
            float defT = 0; if (nDef > 0) { defT = .25f; Sfx("block_clang", 1, .5f); Ring(new Vector3(Layout.DefSlot.x, Layout.DefSlot.y, 0), Pal.Blue, .5f, 1.6f, .35f); }
            yield return Tw.Wait(defT);
            // 주사위 비행 + 레인 연출
            pend = 0; int laneIdx = 0;
            for (int c = 0; c < cols; c++)
            {
                var idx = new List<int>(); for (int i = 0; i < S.dice.Count; i++) if (S.dice[i].at == c) idx.Add(i);
                if (idx.Count == 0 && !groups.ContainsKey(c)) continue;
                float delay = laneIdx++ * .22f; bool empty = Front(c) == null;
                Vector3 tgt = empty ? new Vector3(Layout.LaneX(c, cols), 6.8f, Layout.ZDice) : MonsterPos(c);
                if (Game.I && Game.I.dice) for (int k = 0; k < idx.Count; k++) StartCoroutine(Game.I.dice.FlyToTarget(idx[k], tgt, delay + .10f + k * .05f));
                if (!groups.ContainsKey(c)) continue;
                var p = Rules.PowerAt(S, c); float hitT = delay + .1f + .16f + Mathf.Max(0, idx.Count - 1) * .05f;
                pend++; StartCoroutine(Counted(LaneBeat(c, groups[c], hitT, p.tag != "", false, delay), () => pend--));
                if (idx.Count > 0) StartCoroutine(Tw.Run(.1f, null, k => { }, this));
            }
            while (pend > 0) yield return null;
            // 유물·파동 (모든 레인이 끝난 뒤)
            yield return TailBeat(tail);
            yield return Settle();
            Sync(S);
        }
        int pend;

        IEnumerator LaneBeat(int c, List<Ev> evs, float hitT, bool combo, bool enemyPhase, float startDelay = 0)
        {
            yield return Tw.Wait(hitT);
            if (!enemyPhase && contrib.TryGetValue(c, out var cr)) for (int k = 0; k < cr.Count; k++) RelicProc(cr[k], new Vector3(Layout.LaneX(c, cols), Layout.SlotY + .25f, 0), k);
            foreach (var e in evs)
            {
                float w = React(e, c, combo, enemyPhase, e.k == "dmg" && e.b == 1, false);   // 관통 = Rules.Hit 이 넘긴 피해(b=1). 처치 직후 다른 출처의 피해(스플래시 등)는 일반 타격
                if (w > 0) yield return Tw.Wait(w);
            }
        }

        // 한 Ev의 화면 반응. 반환: 다음 이벤트까지 기다릴 시간
        float React(Ev e, int lane, bool combo, bool enemy, bool pierce, bool weak, Color? tint = null)
        {
            int c = lane; var v = Front(c); var S = st;
            if (e.b > 0 && (e.k == "backhit" || e.k == "rune" || e.k == "shield")) v = c >= 0 && c < cols && e.b < L[c].Count ? L[c][e.b] : null;   // 투석기: 뒷줄 적 (b = 줄)
            switch (e.k)
            {
                case "dmg":
                    {
                        if (!v) return 0; float w = 0;
                        if (pierce) { w = .1f; StartCoroutine(Lance(v)); }
                        int dmg = e.v; v.shownHp = Mathf.Max(0, v.shownHp - dmg); v.Refresh(); v.HpDropped();
                        Color col = tint ?? (enemy ? Pal.Green : combo ? Pal.Gold : Pal.Ivory); var ctr = v.Center; float sz = dmg >= 20 ? .9f : dmg >= 10 ? .6f : .34f;
                        if (pierce) sz = Mathf.Min(sz, .6f);   // 관통 연타: 숫자가 겹치지 않게 작게·옆으로
                        Popup(ctr + new Vector3(pierce ? .55f : 0, .45f, 0), dmg.ToString(), col, sz);
                        if (!enemy && v.shownArmor > 0 && !weak) Popup(ctr + new Vector3(.5f, .45f, 0), "-" + v.shownArmor, Pal.Blue, .2f);
                        StartCoroutine(v.Hit(weak ? .5f : 1, dmg >= 10)); v.Flash(1, .08f); PxFx.Play(fxRoot, "fx_hit", Z(ctr), weak || pierce ? .8f : dmg >= 10 ? 1.4f : 1.05f, tint ?? Color.white, 63, 24);
                        Flare(ctr, Pal.Ivory, weak || pierce ? .8f : 1.4f, .12f); Burst(ctr, enemy ? Pal.Green : combo ? Pal.Gold : Pal.Ivory, weak ? 5 : 10, 1.2f, .13f, .35f, 1.5f, true);
                        Sfx("hit", dmg >= 10 ? .8f : 1f); if (enemy) Sfx("thorns");
                        if (dmg >= 20) Game.I.Shake(.06f, .16f); else if (dmg >= 10) Game.I.Shake(.03f, .1f);
                        Lighting.Pulse(ctr + new Vector3(0, .1f, -.3f), Color.Lerp(Pal.Ivory, col, .5f), dmg >= 20 ? 4.2f : dmg >= 10 ? 3.5f : 2.9f, weak || pierce ? .7f : dmg >= 20 ? 1.6f : dmg >= 10 ? 1.25f : .95f, dmg >= 20 ? .38f : .28f);   // 맞은 자리 빛: 옆 몬스터 윤곽·바닥이 물든다
                        return w + (weak ? .04f : 0);
                    }
                case "backhit":   // 투석기: 뒷줄 적 피해 (1은 남긴다)
                    {
                        if (!v) return 0; v.shownHp = Mathf.Max(1, v.shownHp - e.v); v.Refresh(); v.HpDropped();
                        Popup(v.Center + new Vector3(0, .45f, 0), e.v.ToString(), tint ?? Pal.Ivory, .34f); StartCoroutine(v.Hit(.5f, false)); v.Flash(1, .08f);
                        Burst(v.Center, tint ?? Pal.Ivory, 5, 1.2f, .13f, .35f, 1.5f, true); Sfx("hit", 1.1f); return .04f;
                    }
                case "armor":
                    if (!v) return 0; Burst(v.Center, Pal.Blue, 8, 1.2f, .13f, .35f, 1, true); Flare(v.Center, Pal.Blue, 1f, .12f); Popup(v.Center + new Vector3(0, .45f, 0), "막힘", Pal.Blue, .34f); StartCoroutine(v.Wobble(2)); Sfx("armor_clank"); return 0;
                case "miss":   // 그림자 도적 회피 / 망령 통과 / 눈먼 왕 금지된 눈
                    if (!v) return 0; Popup(v.Center + new Vector3(0, .45f, 0), e.t, Pal.Mute, .34f); StartCoroutine(v.Wobble(2)); Sfx("armor_clank", 1.3f); return 0;
                case "grow":
                    if (!v) return 0; Popup(v.Center + new Vector3(0, .45f, 0), "공격 +" + e.v, Pal.Red, .3f); Flare(v.Center, Pal.Red, .9f, .12f); return 0;
                case "pop": PopGim(e); return .05f;   // 기믹 라이브러리 (Core/Gimmicks.cs): 불사·분노 …
                case "chain":
                    Popup(new Vector3(Layout.DefSlot.x, Layout.DefSlot.y + .9f, 0), "방어칸 잠금!", Pal.Violet, .34f); Ring(new Vector3(Layout.DefSlot.x, Layout.DefSlot.y, 0), Pal.Violet, .5f, 1.6f, .35f); Sfx("rune_deny"); return 0;
                case "page":
                    if (!v) return 0; Popup(v.Center + new Vector3(0, .7f, 0), e.v == 0 ? "봉인의 장" : "무딤의 장", Pal.Violet, .36f); StartCoroutine(Circle(v.Center, Pal.Violet, 1.2f, .3f)); return 0;
                case "rune":
                    if (!v) return 0; StartCoroutine(RuneBarrier(v)); Popup(v.Center + new Vector3(0, .45f, 0), "룬 " + v.shownRune + " 필요", Pal.Violet, .34f); v.StartCoroutine(RunePunch(v)); Sfx("rune_deny"); return 0;
                case "runebreak":
                    if (!v) return 0; { var rp = v.Center + new Vector3(.47f, -.35f, 0); v.shownRune = 0; v.Refresh(); Burst(rp, Pal.Violet, 6, 1.5f, .16f, .4f, 2f, true); Ring(rp, Pal.Ivory, 0, 1.6f, .2f); Game.I.Shake(.03f, .1f); Sfx("rune_shatter"); } return .12f;
                case "kill":
                    {
                        if (!v) return 0; L[c].RemoveAt(0); var ctr = v.Center; var mc = Gfx.Hex(MonColor(v.t));
                        bool big = v.boss && v.m != null && (v.m.Def.boss || v.m.Def.elite) && !(v.m.Def.twin && TwinLeft(v)), elite = big && !v.m.Def.boss; float bigW = 0;   /* 쌍둥이 보스: 짝이 남아 있으면 보통 처치 연출, 마지막 몸만 보스 연출 */
                        if (big) bigW = elite ? .6f : 1.45f;   // 보스·엘리트: 연쇄 폭발 뒤 쓰러진다 (BossDeath가 Die를 부른다, 사용자 2026-12-22)
                        Burst(ctr, mc, 12, 1.5f, .16f, .45f, 2f); Burst(ctr, Pal.Ivory, 4, .8f, .1f, .5f, 0, true); if (big) StartCoroutine(BossDeath(v, ctr, mc, elite)); else { v.StartCoroutine(v.Die()); PxFx.Play(fxRoot, "fx_kill", Z(ctr + new Vector3(0, -.15f, 0)), 1.0f, new Color(1, 1, 1, .85f), 62, 16); }
                        if (e.b > 0) PxFx.Play(fxRoot, "fx_perfect", Z(ctr), 2.6f, Color.white, 64, 16);
                        if (!enemy) turnKills++; Sfx("kill_pop", 1 + .07f * Mathf.Min(Mathf.Max(0, turnKills - 1), 6)); Game.I.Shake(e.b > 0 ? .05f : .025f, e.b > 0 ? .18f : .1f);   // 이번 턴 처치가 이어질수록 높게
                        if (!enemy && turnKills >= 2) StreakPop(turnKills, ctr);
                        if (e.b > 0)   // 퍼펙트: 남은 체력과 똑같은 피해 (b = 콤보)
                        {
                            Popup(ctr + new Vector3(0, 1.05f, 0), "퍼펙트!", Pal.Gold, .42f); Ring(ctr, Pal.Gold, .3f, 1.9f, .3f); Ring(ctr, Color.white, .2f, 1.3f, .2f, .9f); Burst(ctr, Pal.Gold, 10, 1.8f, .12f, .45f, 0, true); Sfx("charge_chime", 1.2f + .08f * Mathf.Min(e.b, 6));
                            ScreenFlash(Pal.Gold, .16f, .22f); StartCoroutine(PerfectFly(ctr, e.b)); Lighting.Pulse(ctr, Pal.Gold, 4f, 1.3f, .45f); Backdrop.Sparkle();   // 콤보 숫자는 오른쪽 카운터로 (금빛 불씨가 날아가 쾅)
                        }
                        if (!enemy) { StartCoroutine(Fly(ctr, new Vector3(Layout.FreezeBtn.x - .9f, Layout.FreezeBtn.y, 0), Pal.Ivory, .45f, .8f, .25f)); Sfx("soul_collect", 1, .5f); StartCoroutine(Fly(ctr, new Vector3(Layout.ScrapChip.x, Layout.ScrapChip.y, 0), Pal.Ember, .35f, .3f, .2f)); }
                        if (Rules.Has(S, "fang") && !enemy) { RelicProc("fang"); StartCoroutine(Fly(ctr, new Vector3(Layout.HpBar.x, Layout.HpBar.y, 0), Pal.Red, .3f, .3f, .2f)); Popup(new Vector3(Layout.HpBar.x, Layout.HpBar.y + .4f, 0), "+3", Pal.Green, .34f); }
                        return .1f + bigW;
                    }
                case "split":
                    {
                        // 분열: 앞 레인 상태의 새 조각 2개 (S.cols에서 아직 연결 안 된 Mon을 찾아 연결)
                        var origin = new Vector3(Layout.LaneX(c, cols), RowCenterY(0), 0); Popup(origin + new Vector3(0, .6f, 0), "분열!", Pal.Green, .34f); Sfx("split_squelch");
                        for (int k = 0; k < 2; k++)
                        {
                            var mon = Claim(c, "slimelet"); var nv = MonsterView.Create(monRoot, mon, false); nv.twin = k == 1; nv.SyncFromMon();
                            L[c].Insert(k, nv); nv.SetBlend(k == 0 ? 1 : 0); nv.Refresh(); StartCoroutine(HalfHop(nv, c, k, k == 0 ? -1 : 1));
                        }
                        return .15f;
                    }
                case "shield":   // 천상의 보호막: 이 피해는 무효, 막이 깨진다
                    if (!v) return 0; Ring(v.Center, Pal.Gold, .4f, 1.8f, .3f); Burst(v.Center, Pal.Gold, 10, 1.4f, .12f, .4f, 1, true); Popup(v.Center + new Vector3(0, .45f, 0), "보호막!", Pal.Gold, .34f); Sfx("armor_clank", 1.4f); return .1f;
                case "crack":    // 철갑 기사 갑옷이 깨짐
                    if (!v) return 0; Burst(v.Center, Pal.Blue, 8, 1.5f, .14f, .4f, 2f, true); Popup(v.Center + new Vector3(-.5f, .45f, 0), "갑옷 파괴", Pal.Blue, .28f); Sfx("rune_shatter", 1.2f); return 0;
                case "bind":
                    Popup(new Vector3(Layout.Tray.x, Layout.Tray.y + 1.4f, 0), "다음 턴 가장 큰 주사위가 잠긴다", Pal.Red, .28f); Sfx("rune_deny"); return 0;
                case "bounce":   // 도탄: 남은 피해가 옆 열 앞 적에게 튄다
                    { RelicProc("ricochet"); var a = MonsterPos(c); StartCoroutine(Fly(a, MonsterPos(e.v), Pal.Ivory, .3f, .4f, .18f)); Popup(a + new Vector3(0, .8f, 0), "도탄!", Pal.Ivory, .3f); Sfx("armor_clank", 1.5f); return .18f; }
                case "relic": RelicProc(e.t); return .05f;
                case "ench":   // 대장장이 인첸트가 맞은 적에게 건 상태 (Core/Enchant.cs)
                    { if (!v) return 0; var ec = Gfx.Hex(Rules.EnchColor(e.t)); string et = e.t == "poison" ? "중독!" : e.t == "confuse" ? "기절!" : e.t == "fire" ? "화상!" : e.t == "dark" ? "어둠 −" + (e.v > 0 ? e.v : 30) + "%" : e.t == "blade" ? "칼날!" : Rules.EnchName(e.t); Popup(v.Center + new Vector3(.4f, .75f, 0), et, ec, .32f); Burst(v.Center, ec, 10, 1.3f, .12f, .45f, 0, true); Sfx("hex_cast", 1.4f, .5f); return .08f; }
                case "barb":   // 가시 기사: 때리면 되찌른다 (v = 체력 피해, b = 방어로 막은 양)
                    { var bp = MonsterPos(c); Popup(bp + new Vector3(.45f, .9f, 0), e.v > 0 ? "가시 -" + e.v : "가시 막음", e.v > 0 ? Pal.Red : Pal.Ivory, .34f); Burst(bp, Pal.Green, 8, 1.4f, .1f, .4f, 2f, true); Sfx("armor_clank", 1.3f); return 0; }
                case "coin":   // 황금 고블린이 떨군 쇠조각 (b = 1: 처치 보너스)
                    {
                        var cp = MonsterPos(c) + new Vector3(0, .2f, 0); var chip = new Vector3(Layout.ScrapChip.x, Layout.ScrapChip.y, 0); int n = Mathf.Min(e.v, 6);
                        Popup(cp + new Vector3(-.45f, e.b > 0 ? 1.0f : .7f, 0), "+" + e.v + " 쇠조각", Pal.Gold, e.b > 0 ? .4f : .3f); Burst(cp, Pal.Gold, 6 + 2 * n, 1.6f, .1f, .5f, 2.5f, true);
                        for (int k = 0; k < n; k++) StartCoroutine(Fly(cp + new Vector3(Random.Range(-.25f, .25f), Random.Range(-.1f, .2f), 0), chip, Pal.Gold, .35f + .05f * k, .5f, .16f));
                        Sfx("charge_chime", e.b > 0 ? 1.5f : 1.8f, .55f); return 0;
                    }
                case "loot":
                    RelicProc("loot"); Popup(new Vector3(Layout.Tray.x, Layout.Tray.y + 1.4f, 0), "전리품! 다음 턴 주사위 +1", Pal.Gold, .3f); Sfx("charge_chime", 1.2f); return 0;
                case "charge":
                    Popup(new Vector3(Layout.FreezeBtn.x, Layout.FreezeBtn.y + .8f, 0), Rules.SkillName(Rules.Ch(S).skill) + " 충전!", Pal.Blue, .34f); Ring(new Vector3(Layout.FreezeBtn.x, Layout.FreezeBtn.y, 0), Pal.Blue, .3f, 1.6f, .3f); Sfx("charge_chime"); return 0;
            }
            return 0;
        }
        IEnumerator RunePunch(MonsterView v) { yield return Tw.Run(.3f, Ease.OutBack, k => { if (v) v.PunchRune(Mathf.LerpUnclamped(1.4f, 1, k)); }, v); }
        IEnumerator RuneBarrier(MonsterView v)
        {
            var b = Gfx.Spr(fxRoot, Gfx.Ring(), Pal.Violet, 45, v.Center + new Vector3(0, -.4f, -.3f), "rune"); b.sharedMaterial = Gfx.Additive();
            yield return Tw.Run(.3f, null, k => { b.transform.localScale = new Vector3(1.4f, .5f, 1) * (.8f + .3f * k); var c = Pal.Violet; c.a = k < .4f ? k / .4f * .8f : .8f * (1 - (k - .4f) / .6f); b.color = c; }, b);
            if (b) Destroy(b.gameObject);
        }
        IEnumerator Lance(MonsterView v)
        {
            var o = Gfx.Spr(fxRoot, Px(), Pal.Gold, 46, Vector3.zero, "lance"); o.sharedMaterial = Gfx.Additive(); float x = v.transform.position.x; float y0 = RowCenterY(0), y1 = v.Center.y;
            Sfx("pierce_lance"); Game.I.Shake(.06f, .16f);
            yield return Tw.Run(.1f, null, k => { float yy = Mathf.Lerp(y0, y1, k); o.transform.position = new Vector3(x, (y0 + yy) / 2, Layout.ZPop + .5f); o.transform.localScale = new Vector3(.25f / .04f, Mathf.Max(.02f, yy - y0) / .04f, 1); }, o);
            yield return Tw.Run(.1f, null, k => { var c = Pal.Gold; c.a = 1 - k; if (o) o.color = c; }, o); if (o) Destroy(o.gameObject);
        }
        IEnumerator HalfHop(MonsterView nv, int c, int k, int side)
        {
            var home = FeetPos(c, k, nv); var a = new Vector3(Layout.LaneX(c, cols), FeetPos(c, 0, nv).y, home.z); nv.transform.localPosition = a;
            yield return Tw.Run(.25f, null, t => { var p = Vector3.Lerp(a, home + new Vector3(side * .3f, 0, 0), t); p.y += .3f * Mathf.Sin(t * 3.14f) + (home.y - a.y) * t * 0; nv.transform.localPosition = p; }, nv);
            if (!nv) yield break; yield return Tw.Run(.12f, Ease.OutQuad, t => nv.transform.localPosition = Vector3.Lerp(home + new Vector3(side * .3f, 0, 0), home, t), nv);
            if (nv) { nv.transform.localPosition = home; StartCoroutine(nv.Land()); Dust(nv.transform.position); Sfx("land_thud", 1.2f, .5f); }
        }
        // c열에서 아직 뷰가 연결되지 않은 type t Mon을 찾는다 (이미 죽어 없으면 새로 만든다)
        Mon Claim(int c, string t)
        {
            if (st != null && c < st.cols.Count) foreach (var m in st.cols[c]) { if (m.t != t) continue; bool used = false; foreach (var v in L[c]) if (v && v.m == m) used = true; if (!used) return m; }
            return Rules.Mk(t, st != null ? st.stage : 0, null);
        }

        // 트리플 파동 / 메아리 종 (B11-9)
        IEnumerator TailBeat(List<Ev> tail)
        {
            Color waveCol = Gfx.Hex(0x3fd0c0); Color col = Pal.Blue; int i = 0;
            while (i < tail.Count)
            {
                var e = tail[i];
                if (e.k == "wave" || e.k == "echo" || e.k == "fork" || e.k == "burst")
                {
                    bool wave = e.k == "wave"; col = wave ? waveCol : e.k == "fork" ? Pal.Ember : Pal.Blue; Vector3 org = wave ? StormOrigin() : new Vector3(Layout.RelicIconX, 3.9f, 0);
                    bool perf = e.k == "burst" && e.t == Rules.PerfectId;   // 퍼펙트 파편: 처치한 자리에서 양옆으로 금빛
                    if (e.k == "burst") { if (perf) col = Pal.Gold; else if (e.t != null && e.t.StartsWith("ench_")) col = Gfx.Hex(Rules.EnchColor(e.t.Substring(5))); else { var rd = RelicOf(e.t); if (rd != null) col = Gfx.Hex(rd.color); }   /* 인첸트 번개 연쇄·화상 (Core/Enchant.cs) */ if (e.c >= 0 && e.c < cols) org = perf ? MonsterPos(e.c) : new Vector3(Layout.LaneX(e.c, cols), Layout.SlotY, 0); }
                    if (perf) { Popup(org + new Vector3(0, .9f, 0), "파편 " + e.v, Pal.Gold, .3f); for (int n = e.c - 1; n <= e.c + 1; n += 2) if (n >= 0 && n < cols && Front(n) != null) StartCoroutine(Fly(org, MonsterPos(n), Pal.Gold, .3f, .35f, .2f)); }
                    Sfx(wave ? "storm_zap" : "relic_proc"); if (e.k == "echo") RelicProc("echo"); else if (e.k == "burst" && !perf) RelicProc(e.t);
                    if (wave) { Ring(org, col, .3f, 1.6f, .3f); for (int c = 0; c < cols; c++) if (Front(c) != null) StartCoroutine(Bolt(org, MonsterPos(c), col)); Game.I.Shake(.06f, .16f); }   // 트리플 칸에서 레인마다 번개 (B11 9-2)
                    else if (perf) Ring(org, col, .3f, 3.6f, .3f, .9f); else Ring(org, col, .3f, 9f, .45f, .9f);
                    yield return Tw.Wait(.3f); i++;
                    // 이 파동의 dmg/kill 은 전 레인 동시 약한 반응
                    while (i < tail.Count && tail[i].k != "wave" && tail[i].k != "echo" && tail[i].k != "fork" && tail[i].k != "burst") { float w = React(tail[i], tail[i].c, false, false, false, true, col); i++; if (w > 0) yield return Tw.Wait(w); }
                    yield return Tw.Wait(.1f);
                }
                else { React(e, e.c, false, false, false, false); i++; }
            }
        }

        // 남은 몬스터를 새 상태에 맞게 내려앉힌다 (B12 낙하)
        IEnumerator Settle()
        {
            pend = 0; var S = st; bool any = false;
            for (int c = 0; c < cols; c++)
            {
                // 아직 뷰가 없는 새 Mon(분열 뒤 죽은 조각 제외)은 Sync가 만든다. 여기선 기존 뷰만 정렬.
                for (int r = 0; r < L[c].Count; r++)
                {
                    var v = L[c][r]; if (!v) continue; var home = FeetPos(c, r, v); float dy = home.y - v.transform.localPosition.y; float dx = home.x - v.transform.localPosition.x;
                    if (Mathf.Abs(dy) < .01f && Mathf.Abs(dx) < .01f && Mathf.Abs(v.blend - (r + Up(c) == 0 ? 1 : 0)) < .01f) continue;
                    any = true; pend++; StartCoroutine(Counted(MoveTo(v, c, r, r * .05f), () => pend--));
                }
            }
            if (any) while (pend > 0) yield return null;
        }
        IEnumerator MoveTo(MonsterView v, int c, int r, float delay)
        {
            yield return Tw.Wait(delay); if (!v) yield break;
            var a = v.transform.localPosition; var home = FeetPos(c, r, v); float b0 = v.blend, b1 = r + Up(c) == 0 ? 1 : 0;
            if (home.y > a.y + .01f)
            { // 위로 폴짝 (분열 자리 비켜 주기)
                yield return Tw.Run(.18f, Ease.OutCubic, k => { v.transform.localPosition = Vector3.Lerp(a, home, k); v.SetBlend(Mathf.Lerp(b0, b1, k)); }, v);
            }
            else
            {
                float dist = Mathf.Max(.2f, (a.y - home.y) / Layout.RowStep) * .22f;
                yield return Tw.Run(dist, Ease.InQuad, k => { v.transform.localPosition = Vector3.Lerp(a, home, k); v.SetBlend(Mathf.Lerp(b0, b1, k)); }, v);
                if (!v) yield break; v.transform.localPosition = home; StartCoroutine(v.Land()); Sfx("land_thud", 1.1f - v.Size * .15f, .6f); Dust(v.transform.position); if (r == 0) StartCoroutine(TileBounce(c, 0));
            }
            if (v) { v.transform.localPosition = home; v.SetBlend(b1); }
        }
        IEnumerator TileBounce(int c, int r) { var tr = tiles[c][r].transform; var b = tr.localPosition; yield return Tw.Run(.2f, null, k => tr.localPosition = b + new Vector3(0, -.04f * Mathf.Sin(k * 3.14f), 0), tr); if (tr) tr.localPosition = b; }

        // ═══ 적 턴 B14~B16 ═══
        class EGroup { public int c; public List<Ev> evs = new List<Ev>(); public bool hasHit, hasBoom, hasHeal, hasHex, hasSummon, hasSteal; public Ev hit, steal; }

        const float DeathHold = .55f;   // 적 턴 처치 뒤 뒤 적이 내려앉기 전 기다림 (MonsterView.Die 픽셀 프레임 ≈ .6~.8초)
        public IEnumerator PlayEnemies(State S, List<Ev> ev)
        {
            st = S; if (L == null) yield break;
            var groups = new List<EGroup>(); var tail = new List<Ev>(); var after = new List<Ev>(); EGroup cur = null; bool freeze = false;
            List<Ev> parry = null; bool inParry = false;   // 퍼펙트 패링 (Rules.PerfectParry): pparry ~ pparryend 는 공격 연출 뒤에 따로
            foreach (var e in ev)
            {
                if (e.k == "pparry") { inParry = true; parry = new List<Ev> { e }; continue; }
                if (inParry) { if (e.k == "pparryend") inParry = false; else parry.Add(e); continue; }
                switch (e.k)
                {
                    case "freeze": freeze = true; break;
                    case "drop": tail.Add(e); break;
                    case "rally": Sfx("armor_clank", .8f); yield return Banner("근위대, 앞으로!", "눈먼 왕이 뒤로 물러났다 — 근위대를 모두 쓰러뜨려라", Pal.Gold, .2f, .7f, .2f); break;   // 눈먼 왕 (Rules.Rally): 근위대는 Settle이 세운다
                    case "groggy": Sfx("charge_chime", .9f, .8f); yield return Banner("왕이 비틀거린다!", e.v + "턴 동안 공격 기회", Pal.Red, .2f, .7f, .2f); break;
                    case "phase2": { Sfx("armor_clank", .6f); var pb = Front(e.c); string bid = pb != null && pb.m != null ? pb.m.t : "blindking"; yield return bid == "bellkeeper" ? Banner("종지기의 분노", "2페이즈 — 매 턴 공격, 짧은 시계. 종이 울린 다음 턴이 틈", Pal.Red, .2f, .8f, .2f) : bid == "fate" ? Banner(e.v >= 2 ? "마지막 눈이 열린다" : "운명이 뒤집힌다", e.v >= 2 ? "3페이즈 — 눈이 1에서 6까지 차오른다. 그 눈이 없으면 절반" : "2페이즈 — 눈과 홀짝이 같은 주사위만", Pal.Red, .2f, .8f, .2f) : Banner("눈먼 왕의 분노", "2페이즈 — 폭탄과 룬 보호막", Pal.Red, .2f, .8f, .2f); } break;
                    case "kingrune": { var kv = Front(e.c); if (kv) { Popup(kv.Center + new Vector3(0, .6f, 0), "룬 보호막 " + e.v, Pal.Violet, .32f); Ring(kv.Center, Pal.Violet, .3f, 1.4f, .3f); } } break;
                    case "fall": break;                                  // Settle이 내려앉힌다
                    case "spike": after.Add(e); break;
                    case "mend": yield return MendBeat(e.v); break;
                    case "revive": yield return MendBeat(e.v); Popup(new Vector3(Layout.HpBar.x, Layout.HpBar.y + .9f, 0), "불사조!", Pal.Gold, .5f); break;
                    case "ward": Popup(new Vector3(Layout.PlayerPanel.x, Layout.PlayerPanel.y + .9f, 0), "수호 -" + e.v, Pal.Blue, .34f); Sfx("armor_clank", 1.2f); break;
                    case "delay": { var dv = Front(e.c); if (dv) { Popup(dv.Center + new Vector3(0, .6f, 0), "대기 +1", Pal.Blue, .3f); Ring(dv.Center, Pal.Blue, .3f, 1.2f, .25f); } } break;
                    case "relic": RelicProc(e.t); break;
                    case "tick": case "crush": case "ambush": case "clock": case "gim": case "blast": case "cap": Pop45(e); break;
                    case "pop": PopGim(e); break;   // 기믹 라이브러리: 재생·흡혈·북소리·부화   // 4·5막 기믹
                    case "blood": break;
                    case "confuse": ConfuseFx(e.c); break;
                    case "ice": { var iv = Front(e.c); if (iv) { Popup(iv.Center + new Vector3(0, .6f, 0), "얼어붙음", Pal.Blue, .3f); Ring(iv.Center, Pal.Blue, .3f, 1.4f, .3f); } } break;   // 서리 주사위
                    case "heal": case "hit": case "steal": cur = new EGroup { c = e.c }; groups.Add(cur); Add(cur, e); break;
                    case "summon": { var sg = cur != null && cur.c == e.v ? cur : groups.Find(x => x.c == e.v && !x.hasHit); if (sg == null) { sg = new EGroup { c = e.v }; groups.Add(sg); } Add(sg, e); } break;   // 소환은 시전자(e.v 열) 묶음으로 — 예전엔 앞 열 몬스터 묶음에 붙거나 빈 열이면 건너뛰어 리치가 소환하는 게 안 보였다
                    default:   // 다른 열의 사건(독·구울 성장 등)은 그 열 묶음으로 — 예전엔 앞 열 묶음에 붙어 엉뚱한 몹에 뜨거나, 묶음이 없으면 공격 동작까지 했다
                        if (cur == null || e.c != cur.c && e.c >= 0 && e.c < cols) { var pg = groups.FindLast(x => x.c == e.c); if (pg == null) { pg = new EGroup { c = e.c }; groups.Add(pg); } if (Acts(e.k) || pg == cur || cur == null) cur = pg; Add(pg, e); }
                        else Add(cur, e);
                        break;
                }
            }
            if (freeze) { yield return FreezeBeat(); }
            else if (groups.Count == 0) yield return Tw.Wait(.15f);
            else
            {
                pend = 0; float step = Mathf.Min(.35f, groups.Count > 1 ? 1.4f / (groups.Count - 1) : .35f); int gi = 0;
                foreach (var g in groups) { pend++; StartCoroutine(Counted(EnemyBeat(g, gi++ * step), () => pend--)); }
                while (pend > 0) yield return null;
                if (groups.Exists(g => g.evs.Exists(x => x.k == "kill"))) yield return Tw.Wait(DeathHold);   // 가시·받아치기 처치: 죽음 연출이 끝난 뒤 뒤 적이 내려앉게
                yield return Settle();
            }
            if (parry != null)   // 퍼펙트 패링: 배너 → 공격한 적마다 되받아친 피해
            {
                Sfx("block_clang", 1.2f); Sfx("charge_chime", 1.1f, .8f); yield return Banner("패링!", "막은 " + parry[0].v + " 만큼 되받아친다", Pal.Gold, .2f, .55f, .2f);
                // 공격자마다 차례로: 금빛 반격이 날아가 꽂힌 뒤 피해 숫자(금색) 하나만 → 처치면 죽음 연출 (예전엔 "반격 N"과 피해 숫자가 겹치고 여러 적이 한꺼번에 맞았다)
                var from = new Vector3(Layout.PlayerPanel.x, Layout.PlayerPanel.y + .3f, 0); bool killed = false;
                for (int i = 1; i < parry.Count; i++)
                {
                    var e = parry[i];
                    if (e.k == "relic") { RelicProc(e.t); continue; }
                    if (e.k == "reflect")
                    {
                        if (killed || i > 1) yield return Tw.Wait(.12f);
                        var rv = Front(e.c); if (rv) { Sfx("enemy_lunge", 1.3f, .6f); yield return Fly(from, rv.Center, Pal.Gold, .2f, .6f, .32f); if (rv) Ring(rv.Center, Pal.Gold, .3f, 1.4f, .3f); }
                        continue;
                    }
                    if (e.k == "kill") killed = true;
                    float w = React(e, e.c, false, true, false, false, e.k == "dmg" ? Pal.Gold : (Color?)null); if (w > 0) yield return Tw.Wait(w);
                }
                if (killed) yield return Tw.Wait(DeathHold);   // 죽음 프레임이 끝난 뒤 뒤 적이 그 자리로 내려앉게 (예전엔 바로 덮여 죽는 모습이 안 보였다)
                yield return Settle();
            }
            // 증원 낙하 B13
            if (tail.Count > 0)
            {
                yield return Tw.Wait(.05f); pend = 0; int di = 0;
                foreach (var e in tail) { pend++; StartCoroutine(Counted(DropBeat(e, di++ * .08f), () => pend--)); }
                while (pend > 0) yield return null;
            }
            // 위층에서 쉬던 적 낙하 + 가시 바닥
            yield return Settle();
            foreach (var e in after) { float w = React(new Ev { k = "dmg", c = e.c, v = e.v }, e.c, false, false, false, true, Pal.Ember); if (w > 0) yield return Tw.Wait(w); }
            // 카운트다운 숫자 일괄 갱신 B10
            bool warn = false; int changed = 0;
            for (int c = 0; c < cols; c++) foreach (var v in L[c]) if (v && v.shownCd != v.m.cd) { v.shownCd = v.m.cd; v.Refresh(); v.Punch(); changed++; if (v.m.cd == 1) warn = true; }
            if (warn) Sfx("warn_tick");
            if (changed > 0) yield return Tw.Wait(.15f);
            Sync(S); if (freeze) thawIn = 2;
            if (freeze) for (int c = 0; c < cols; c++) foreach (var v in L[c]) if (v) { v.frozen = true; v.SetTint(Gfx.Hex(0x6cc4ff), .6f); }
        }
        // 혼란: 공격하려던 적이 갈팡질팡 (대기 숫자는 B10 일괄 갱신이 되돌린다)
        void ConfuseFx(int c)
        {
            var v = Front(c); if (!v) return;
            Popup(v.Center + new Vector3(0, .55f, 0), "혼란!", Pal.Violet, .4f); Burst(v.Center, Pal.Violet, 10, 1.2f, .14f, .5f, 0, true); StartCoroutine(v.Wobble(3)); Sfx("hex_cast", 1.3f, .6f);
        }
        IEnumerator MendBeat(int h)
        {
            var hp = new Vector3(Layout.HpBar.x, Layout.HpBar.y, 0); Sfx("charge_chime");
            Ring(hp, Pal.Green, .3f, 2f, .35f); Burst(hp, Pal.Green, 14, 1.4f, .15f, .6f, -1f, true); Popup(hp + new Vector3(0, .45f, 0), "+" + h, Pal.Green, .5f);
            yield return Tw.Wait(.45f);
        }
        // 4·5막 기믹 팝업 (Rules.Acts45): 대기 당김·방어 파쇄·매복·시계·홀짝 뒤집힘·폭발·피해 상한
        void Pop45(Ev e)
        {
            var v = Front(e.c); if (!v) return; string t = e.k == "tick" ? "대기 -1" : e.k == "crush" ? "방어 -" + e.v : e.k == "ambush" ? "기습!" : e.k == "clock" ? "종 " + e.v : e.k == "blast" ? "폭발 " + e.v : e.k == "cap" ? "상한 " + e.v : Rules.Badge45(v.m) ?? "";
            if (t.Length == 0) return; Color col = e.k == "crush" || e.k == "blast" || e.k == "ambush" ? Pal.Red : Pal.Gold;
            Popup(v.Center + new Vector3(0, .6f, 0), t, col, .3f); Ring(v.Center, col, .3f, 1.2f, .25f);
        }
        // 기믹 라이브러리 팝업 (Ev pop: t = 글자, b = 색 0 금 / 1 빨강 / 2 초록 / 3 파랑)
        void PopGim(Ev e)
        {
            var v = Front(e.c); if (!v || string.IsNullOrEmpty(e.t)) return; Color col = e.b == 1 ? Pal.Red : e.b == 2 ? Pal.Green : e.b == 3 ? Pal.Blue : Pal.Gold;
            Popup(v.Center + new Vector3(0, .6f, 0), e.t, col, .3f); Ring(v.Center, col, .3f, 1.2f, .25f);
        }
        // 몬스터가 제 차례에 하는 행동 (이게 있어야 예비·돌진 동작). 나머지(성장·독·재생 등)는 제자리에서 반응만
        static bool Acts(string k) => k == "hit" || k == "boom" || k == "heal" || k == "hex" || k == "summon" || k == "steal" || k == "bind" || k == "chain" || k == "page";
        static void Add(EGroup g, Ev e) { g.evs.Add(e); switch (e.k) { case "hit": g.hasHit = true; g.hit = e; break; case "boom": g.hasBoom = true; break; case "heal": g.hasHeal = true; break; case "hex": g.hasHex = true; break; case "summon": g.hasSummon = true; break; case "steal": g.hasSteal = true; g.steal = e; break; } }

        IEnumerator EnemyBeat(EGroup g, float delay)
        {
            yield return Tw.Wait(delay); int c = g.c; var v = Front(c); if (!v) yield break;
            if (g.hasHit && g.hit.t != null && v.m.t != g.hit.t) { var rv = L[c].Find(x => x && x.m.t == g.hit.t && x.m.Def.ranged); if (rv) v = rv; }   // 뒷줄 궁수의 화살은 궁수가 쏜다 (예전엔 앞 몬스터가 돌진해 궁수가 안 쏘는 것처럼 보였다)
            var home = v.transform.localPosition; bool light = g.hasHex && !g.hasBoom || v.m.Def.ranged; float reach = light ? .5f : 1f;
            if (g.hasSteal) { yield return StealBeat(v, c, g.steal); yield break; }
            if (!g.evs.Exists(x => Acts(x.k)))   // 행동 없는 묶음 (오크 족장·구울 "공격 +2", 독 피해 …): 공격 예비·돌진 없이 반응만 (사용자 2026-12-24 "오크족장 공격모션 공격턴 아닌데도 남는")
            {
                foreach (var e in g.evs) { float w = React(e, c, false, true, false, false); if (w > 0) yield return Tw.Wait(w); }
                yield break;
            }
            v.armed = true; v.hurtJit = 1; Sfx("enemy_windup");
            if (g.hasBoom)
            { // 폭탄: 부풀기 + 깜빡임 → 폭발
                yield return Tw.Run(.18f, null, k => v.bloat = Mathf.Lerp(1, 1.5f, k), v);
                for (int i = 0; i < 3; i++) { v.Flash(1, .06f); yield return Tw.Wait(.06f); }
            }
            else
            {
                StartCoroutine(Tw.Run(.18f, Ease.InOutQuad, k => { v.fx.localScale = new Vector3(Mathf.Lerp(1, .92f, k), Mathf.Lerp(1, 1.1f, k), 1); }, v));
                yield return Tw.Run(.18f, Ease.InOutQuad, k => v.transform.localPosition = home + new Vector3(0, .18f * k, 0), v);
                if (!v) yield break;
            }
            if (g.hasHit || g.hasBoom) dangerBoost[c] = .32f;   // 실제로 때리는 차례만 칸이 번쩍 (소환·회복·저주만이면 없음)
            if (g.hasHeal) { yield return HealBeat(v, g); yield break; }
            if (!g.hasBoom && (g.hasHit || !g.hasSummon))   // 소환만 하는 차례는 돌진하지 않는다
            {
                Sfx("enemy_lunge"); StartCoroutine(Tw.Run(.1f, null, k => v.fx.localScale = new Vector3(Mathf.Lerp(.92f, 1.1f, k), Mathf.Lerp(1.1f, .92f, k), 1), v));
                yield return Tw.Run(.1f, Ease.InCubic, k => v.transform.localPosition = home + new Vector3(0, .18f - (.18f + .55f * reach) * k, 0), v);
                if (!v) yield break;
            }
            Vector3 tgt = new Vector3(Layout.PlayerPanel.x, Layout.PlayerPanel.y + .3f, 0); bool bombImpactLater = g.hasBoom;
            if (g.hasBoom) { yield return BoomBeat(v, c, tgt, g); }
            else if (g.hasHex)
            {
                if (g.hasHit) { yield return Beam(v.Center, tgt); ImpactPlayer(g.hit, tgt); }
                v.StartCoroutine(Tw.Run(.2f, null, k => v.bloat = Mathf.Lerp(1, 1.8f * 0 + 1.4f, k), v)); yield return Tw.Wait(.15f);
                yield return Fly(v.Center, new Vector3(Layout.Tray.x, Layout.Tray.y, 0), Pal.Violet, .4f, 1.5f, .5f); Sfx("hex_cast"); Sfx("hex_land");
                Burst(new Vector3(Layout.Tray.x, Layout.Tray.y, 0), Pal.Violet, 12, 1f, .35f, .8f, -.2f, false); if (v) v.bloat = 1;
            }
            else if (g.hasHit) { yield return Beam(v.Center, tgt); ImpactPlayer(g.hit, tgt); }
            if (bombImpactLater && g.hasHit) { }
            // 가시·소환 등 나머지 이벤트
            foreach (var e in g.evs)
            {
                if (e.k == "hit" || e.k == "hex" || e.k == "boom" || e.k == "heal") continue;
                if (e.k == "summon") { yield return SummonBeat(v, e); continue; }
                float w = React(e, c, false, true, e.k == "dmg" && e.b == 1, false); if (w > 0) yield return Tw.Wait(w);
            }
            if (v && !g.hasBoom && !v.dying)   // 가시·받아치기로 죽은 적은 제자리 복귀 트윈이 죽음 연출을 덮지 않게
            {
                v.hurtJit = 0; var from = v.transform.localPosition; yield return Tw.Run(.22f, Ease.OutBack, k => { v.transform.localPosition = Vector3.LerpUnclamped(from, home, k); v.fx.localScale = Vector3.Lerp(new Vector3(1.1f, .92f, 1), Vector3.one, Mathf.Clamp01(k)); }, v);
                if (v) { v.transform.localPosition = home; v.fx.localScale = Vector3.one; }
            }
        }
        // 폭풍 시작점: 트리플 이상이 선 공격칸, 없으면 방어칸
        Vector3 StormOrigin()
        {
            for (int c = 0; c < cols; c++) if (Rules.Big(Rules.PowerAt(st, c).tag)) return new Vector3(Layout.LaneX(c, cols), Layout.SlotY, 0);
            return new Vector3(Layout.DefSlot.x, Layout.DefSlot.y, 0);
        }
        static Material boltMat;
        // 지그재그 번개 한 줄, 두 번 깜빡이고 사라짐
        IEnumerator Bolt(Vector3 a, Vector3 b, Color col)
        {
            if (!boltMat) boltMat = new Material(Shader.Find("Sprites/Default"));
            var lr = new GameObject("bolt").AddComponent<LineRenderer>(); lr.transform.SetParent(fxRoot, false); lr.sharedMaterial = boltMat; lr.useWorldSpace = true;
            lr.widthMultiplier = .07f; lr.sortingOrder = 47; lr.positionCount = 6; var n = Vector3.Cross(b - a, Vector3.forward).normalized;
            for (int k = 0; k < 6; k++) { var p = Vector3.Lerp(a, b, k / 5f) + n * (k == 0 || k == 5 ? 0 : (k % 2 == 0 ? .18f : -.18f)); p.z = Layout.ZPop + .5f; lr.SetPosition(k, p); }
            for (int blink = 0; blink < 2; blink++) { lr.startColor = lr.endColor = col; yield return Tw.Wait(.06f); lr.startColor = lr.endColor = new Color(col.r, col.g, col.b, .15f); yield return Tw.Wait(.03f); }
            Destroy(lr.gameObject);
        }

        IEnumerator Beam(Vector3 a, Vector3 b)
        {
            var o = Gfx.Spr(fxRoot, Px(), Pal.Red, 46, a, "beam"); o.sharedMaterial = Gfx.Additive(); var d = b - a; float len = d.magnitude; float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            o.transform.localEulerAngles = new Vector3(0, 0, ang);
            yield return Tw.Run(.14f, null, k => { float tail = Mathf.Clamp01(k * 2 - 1) * 0 + 0; float l = len * k; o.transform.position = new Vector3(a.x + d.x / len * l / 2, a.y + d.y / len * l / 2, Layout.ZPop + .6f); o.transform.localScale = new Vector3(Mathf.Max(.05f, Mathf.Min(l, .8f + l * .3f)) / .04f, .14f / .04f, 1); }, o);
            if (o) Destroy(o.gameObject);
        }
        void ImpactPlayer(Ev hit, Vector3 pos)
        {
            int v = hit.v, b = hit.b;
            if (v > 0 || b > 0) Lighting.Pulse(new Vector3(0, Layout.FrontY - 2.6f, pos.z), v > 0 ? Pal.Red : Pal.Blue, v >= 10 ? 6f : 5f, v <= 0 ? 1.6f : v >= 10 ? 1.4f : 1f, .4f, .08f, false, .8f);   // 피격·막음 빛이 판 아래(플레이어 쪽)에서 올라와 앞줄 윤곽을 물들인다. HUD(위 정렬)엔 안 번진다
            if (b > 0) { Ring(pos, Pal.Blue, .3f, 1.8f, .3f); Burst(pos, Pal.Blue, 10, 1.6f, .15f, .4f, 1, true); Popup(pos + new Vector3(0, .3f, 0), "막음 " + b, Pal.Blue, .34f); Sfx("block_clang"); Game.I.Shake(.03f, .1f); }
            if (v > 0)
            {
                Burst(pos, Pal.Red, 14, 1.8f, .16f, .5f, 2f, false); Popup(pos + new Vector3(0, b > 0 ? -.3f : .3f, 0), "-" + v, Pal.Red, v >= 10 ? .6f : .34f); Sfx("hurt");
                if (v >= 10) { Game.I.Shake(.12f, .28f); ScreenFlash(Pal.Red, .28f, .35f); } else { Game.I.Shake(.06f, .16f); ScreenFlash(Pal.Red, .12f, .22f); }
            }
        }
        // 황금 고블린: 쇠조각을 빨아들이고 옆으로 내달려 사라진다 (Ev steal v = 훔친 양, 뒤따르는 flee)
        IEnumerator StealBeat(MonsterView v, int c, Ev e)
        {
            var chip = new Vector3(Layout.ScrapChip.x, Layout.ScrapChip.y, 0); var ctr = v.Center; L[c].Remove(v); v.ui.gameObject.SetActive(false);
            if (e.v > 0) { Popup(chip + new Vector3(0, .45f, 0), "-" + e.v, Pal.Red, .36f); for (int k = 0; k < Mathf.Min(e.v, 8); k++) StartCoroutine(Fly(chip, ctr + new Vector3(Random.Range(-.2f, .2f), 0, 0), Pal.Gold, .3f + .04f * k, .6f, .16f)); Sfx("soul_collect", 1.3f, .6f); }
            Popup(ctr + new Vector3(0, .75f, 0), e.v > 0 ? "쇠조각 " + e.v + "개 훔쳐 달아났다!" : "달아났다!", Pal.Gold, .34f);
            yield return Tw.Wait(.35f); if (!v) yield break;
            var home = v.transform.localPosition; float dir = c < cols / 2f ? -1 : 1; Sfx("enemy_lunge", 1.4f);
            yield return Tw.Run(.45f, Ease.InCubic, k => { if (v) { v.transform.localPosition = home + new Vector3(dir * 7f * k, .25f * Mathf.Sin(k * 18f) * (1 - k), 0); v.fx.localScale = new Vector3(1 + .15f * k, 1 - .1f * k, 1); } }, v);
            if (v) { Dust(v.transform.position); v.Poof(); }
        }
        IEnumerator BoomBeat(MonsterView v, int c, Vector3 tgt, EGroup g)
        {
            var ctr = v.Center; L[c].Remove(v); Sfx("bomb_boom"); Game.I.Shake(.12f, .28f);
            var disc = Gfx.Spr(fxRoot, Gfx.Disc(), Pal.Ember, 47, new Vector3(ctr.x, ctr.y, Layout.ZPop + .5f), "boom"); disc.sharedMaterial = Gfx.Additive();
            v.Poof(); Burst(ctr, Pal.Ember, 24, 3f, .2f, .6f, 1.5f, true); Burst(ctr, Pal.Pip, 8, 2f, .15f, .6f, 2f, false);
            StartCoroutine(Tw.Run(.2f, Ease.OutCubic, k => disc.transform.localScale = Vector3.one * 3f * k, disc));
            StartCoroutine(Beam(ctr, tgt));
            yield return Tw.Wait(.15f); if (g.hasHit) ImpactPlayer(g.hit, tgt);
            yield return Tw.Run(.25f, null, k => { var cc = Pal.Ember; cc.a = 1 - k; disc.color = cc; }, disc); if (disc) Destroy(disc.gameObject);
        }
        IEnumerator HealBeat(MonsterView v, EGroup g)
        {
            var origin = v.Center; Sfx("heal_chime"); v.StartCoroutine(Tw.Run(.2f, Ease.OutCubic, k => v.liftY = .1f * k, v));
            Ring(origin, Pal.Green, 0, 5f, .4f, .7f);
            for (int c = 0; c < cols; c++)
            {
                var f = Front(c); if (!f) continue; if (f.shownHp != f.m.hp)
                {
                    int gain = f.m.hp - f.shownHp; f.shownHp = f.m.hp; f.Refresh(); f.Flash(.7f, .3f); if (gain > 0) Popup(f.Center + new Vector3(0, .45f, 0), "+" + gain, Pal.Green, .34f);
                    for (int i = 0; i < 6; i++) Spark(f.Center + new Vector3(Random.Range(-.3f, .3f), -.2f, -.2f), new Vector2(0, Random.Range(.5f, 1f)), Pal.Green, .11f, .7f, 0, true, true);
                }
            }
            yield return Tw.Wait(.4f); if (v) { v.StartCoroutine(Tw.Run(.2f, null, k => v.liftY = .1f * (1 - k), v)); v.hurtJit = 0; var h = v.transform.localPosition; yield return Tw.Run(.2f, Ease.OutBack, k => v.transform.localPosition = Vector3.LerpUnclamped(h, new Vector3(h.x, FeetPos(g.c, 0, v).y, h.z), k), v); }
        }
        IEnumerator SummonBeat(MonsterView lich, Ev e)
        {
            if (lich) { lich.StartCoroutine(Tw.Run(.2f, null, k => lich.extraRot = -12f * k, lich)); Flare(lich.Center + new Vector3(.45f, .1f, 0), Pal.Violet, .8f, .2f); }
            int c = e.c; int row = L[c].Count; var mon = Claim(c, e.t); var nv = MonsterView.Create(monRoot, mon, false); nv.SyncFromMon(); nv.SetBlend(row == 0 ? 1 : 0); L[c].Add(nv);
            var home = FeetPos(c, row, nv); nv.transform.localPosition = home; nv.fx.localScale = new Vector3(1, 0, 1); nv.ui.gameObject.SetActive(false);
            var ctr = new Vector3(home.x, RowCenterY(row), 0); Sfx("summon_rise"); StartCoroutine(Circle(ctr, Pal.Violet, 1.2f, .3f)); Popup(ctr + new Vector3(0, .6f, 0), "소환", Pal.Violet, .34f);
            yield return Tw.Wait(.2f);
            yield return Tw.Run(.25f, Ease.OutBack, k => { if (nv) nv.fx.localScale = new Vector3(1, Mathf.Max(.001f, k), 1); }, nv);
            if (nv) { nv.fx.localScale = Vector3.one; nv.ui.gameObject.SetActive(true); }
            if (lich) { lich.extraRot = 0; }
        }
        IEnumerator DropBeat(Ev e, float delay)
        {
            yield return Tw.Wait(delay); int c = e.c; int row = L[c].Count; var mon = Claim(c, e.t);
            var nv = MonsterView.Create(monRoot, mon, false); nv.SyncFromMon(); nv.SetBlend(row == 0 ? 1 : 0); nv.gameObject.SetActive(false); L[c].Add(nv);
            var home = FeetPos(c, row, nv); var shadow = Gfx.Spr(fxRoot, Gfx.Disc(), Gfx.Hex(0x0b0814, 0), 6, new Vector3(home.x, home.y + .1f, 0), "shadow");
            StartCoroutine(Tw.Run(.4f, null, k => { shadow.transform.localScale = new Vector3(Mathf.Lerp(.3f, .8f, k), Mathf.Lerp(.3f, .8f, k) * .5f, 1); var cc = shadow.color; cc.a = .4f * k; shadow.color = cc; }, shadow));
            yield return Tw.Wait(.4f); if (shadow) Destroy(shadow.gameObject);
            if (!nv) yield break; nv.gameObject.SetActive(true); nv.ui.gameObject.SetActive(false); var from = new Vector3(home.x, Layout.DropStartY, home.z); nv.fx.localScale = new Vector3(.9f, 1.15f, 1);
            yield return Tw.Run(.28f, Ease.InQuad, k => { if (nv) nv.transform.localPosition = Vector3.LerpUnclamped(from, home, k); }, nv);
            if (!nv) yield break; nv.transform.localPosition = home; nv.fx.localScale = Vector3.one; nv.ui.gameObject.SetActive(true); StartCoroutine(nv.Land()); Dust(nv.transform.position);
            Sfx("drop_thud"); Game.I.Shake(.03f, .1f); if (row == 0) StartCoroutine(TileBounce(c, 0));
            if (e.t == "goldgob") { Popup(nv.Center + new Vector3(0, .8f, 0), "황금 고블린!", Pal.Gold, .44f); Ring(nv.Center, Pal.Gold, .3f, 2.2f, .4f); Burst(nv.Center, Pal.Gold, 16, 1.8f, .12f, .6f, 1.5f, true); Sfx("charge_chime", 1.3f); } else Popup(nv.Center + new Vector3(0, .6f, 0), "증원", Pal.Red, .34f);
            if (nv.m.cd == 1 || e.t == "imp") { Sfx("warn_tick"); }
        }
        IEnumerator FreezeBeat()
        {
            Sfx("freeze_crack"); var band = Gfx.Spr(fxRoot, Px(), Gfx.Hex(0xbfe6ff, .6f), 47, new Vector3(0, -3, Layout.ZPop + .5f), "frost"); band.sharedMaterial = Gfx.Additive(); band.transform.localScale = new Vector3(9f / .04f, 1.2f / .04f, 1);
            StartCoroutine(Popup2("빙결!", Pal.Blue));
            yield return Tw.Run(.35f, null, k => band.transform.position = new Vector3(0, Mathf.Lerp(-3.2f, 4.8f, k), Layout.ZPop + .5f), band); if (band) Destroy(band.gameObject);
            for (int c = 0; c < cols; c++) foreach (var v in L[c]) if (v)
                    {
                        v.frozen = true; v.SetTint(Gfx.Hex(0x6cc4ff), .6f); v.Flash(.4f, .2f);
                        var sh = Gfx.Go("shards", v.transform).transform; v.shards = sh; float hs = v.Size * .5f;
                        for (int i = 0; i < 4; i++) { var s = Gfx.Spr(sh, Px(), Gfx.Hex(0xcfeeff, .85f), 27, new Vector3((i % 2 - .5f) * hs * 2, v.Size / 2 + (i / 2 - .5f) * hs * 2, 0), "ice"); s.transform.localScale = new Vector3(.1f / .04f, .18f / .04f, 1); s.transform.localEulerAngles = new Vector3(0, 0, 45 + i * 20); }
                    }
            for (int i = 0; i < 20; i++) Spark(new Vector3(Random.Range(-4f, 4f), Random.Range(2f, 4.5f), 0), new Vector2(Random.Range(-.1f, .1f), -.4f), Pal.Ivory, .08f, 1.6f, 0, false);
            yield return Tw.Wait(.5f);
        }
        IEnumerator Popup2(string s, Color c) { Popup(new Vector3(0, 1f, 0), s, c, .9f); yield break; }
    }
}
