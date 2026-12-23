using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    // 효과음: Resources/Sfx 의 jsfxr 레트로 WAV 우선, 없으면 절차 합성. 음악 두 곡은 절차 합성. 큐 이름은 design/presentation-bible.md 의 SFX 목록.
    // 렌더는 시작 후 프레임당 ~4ms 예산으로 나눠 하고, 아직 안 된 큐는 Play 때 즉시 렌더한다.
    public class Sfx : MonoBehaviour
    {
        const int SR = 32000, MSR = 22050, NV = 16;
        const float Master = 0.7f;

        static int muted = -1;
        public static bool Muted
        {
            get { if (muted < 0) muted = PlayerPrefs.GetInt("dk_mute", 0); return muted == 1; }
        }
        // 음소거 상태는 여기 한 곳에서만 정한다 (dk_mute + AudioListener.volume + 지금 나는 소리 끊기). Hud 소리 버튼은 이것만 부른다.
        public void SetMuted(bool m)
        {
            muted = m ? 1 : 0; PlayerPrefs.SetInt("dk_mute", muted); PlayerPrefs.Save();
            AudioListener.volume = m ? 0 : 1;
#if DK_FMOD
            FmodSfx.SetMuted(m);
#endif
            if (!m) return;
            for (int i = 0; i < NV; i++) if (voices != null && voices[i] != null) voices[i].Stop();
            for (int i = 0; i < 2; i++) if (mus[i] != null) mus[i].volume = 0;   // 다음 Update까지 기다리지 않고 음악도 바로
        }

        // 웹: 첫 클릭/키 입력 전에는 브라우저가 소리를 막아 두었다가, 첫 클릭 순간 그동안 쌓인 효과음을 한꺼번에 튼다
        // (타이틀 연출 소리 20개가 갑자기 터짐, 2026-12-19 측정). 첫 입력 전 효과음은 버린다. 음악은 첫 입력 때 시작하면 되니 그대로.
        static bool heard;
        static bool Heard
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                if (!heard && (Input.anyKey || Input.anyKeyDown)) heard = true;
                return heard;
#else
                return true;
#endif
            }
        }

        static readonly string[] Names = {
            "ui_click","ui_hover","ui_deny","title_stamp","wipe","floor_banner","tile_pop","turn_tick","dice_rattle","dice_land",
            "dice_clack","die_bounce","combo_hint","die_pick","die_place","die_return","lock_on","lock_off","reroll_whoosh",
            "combo_pair","combo_straight","combo_triple","combo_cancel","strike_whoosh","hit","armor_clank","rune_deny",
            "rune_shatter","pierce_lance","kill_pop","soul_collect","charge_chime","land_thud","split_squelch","drop_thud",
            "warn_tick","enemy_windup","enemy_lunge","block_clang","hurt","thorns","heal_chime","hex_cast","hex_land",
            "bomb_tick","bomb_boom","summon_rise","freeze_arm","freeze_crack","freeze_thaw","relic_proc","floor_clear",
            "card_deal","relic_get","rest","defeat","victory","die_tip","mark_glint","storm_zap","scrap_get","scrap_tally",
            "forge_ambient","anvil_strike","quench","face_unlock","hub_select","char_select","char_unlock","depart",
            "forge_whoosh","sparks","special_ready"
        };
        static readonly HashSet<string> Known = new HashSet<string>(Names);

        // Game.cs 등이 쓰는 별칭 (바이블 이름으로 연결)
        static string Alias(string c)
        {
            switch (c)
            {
                case "lock": return "lock_on";
                case "unlock": return "lock_off";
                case "deny": return "ui_deny";
                case "freeze_off": return "freeze_thaw";
                case "click": return "ui_click";
                case "hover": return "ui_hover";
                case "rattle": return "dice_rattle";
                case "land": return "dice_land";
                case "clack": return "dice_clack";
                case "forge": return "forge_whoosh";
                case "anvil": return "anvil_strike";
                default: return c;
            }
        }
        static int Variants(string c)
        {
            switch (c)
            {
                case "ui_click": case "ui_hover": case "tile_pop": case "turn_tick": case "dice_rattle": case "dice_land": case "dice_clack":
                case "die_bounce": case "die_pick": case "die_place": case "hit": case "hurt": case "block_clang": case "kill_pop":
                case "strike_whoosh": case "scrap_get": case "scrap_tally": case "armor_clank": case "enemy_lunge": case "thorns": return 4;
                default: return 1;
            }
        }
        static float Gap(string c)
        {
            switch (c)
            {
                case "dice_land": return 0.04f; case "dice_clack": return 0.045f; case "die_bounce": return 0.04f;
                case "dice_rattle": return 0.15f; case "hit": return 0.05f; case "ui_hover": return 0.05f;
                case "tile_pop": return 0.02f; case "scrap_get": return 0.03f; case "scrap_tally": return 0.02f;
                default: return 0.03f;
            }
        }

        readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, float> lastT = new Dictionary<string, float>();
        readonly HashSet<string> warned = new HashSet<string>();
        AudioSource[] voices; float[] startT; int nextPre;

        // music
        AudioSource[] mus = new AudioSource[2]; AudioClip[] musClip = new AudioClip[2];
        float[] musTarget = new float[2], musVol = new float[2];
        static readonly float[] MusLevel = { 0.2f, 0.24f };
        string wantMusic = "";

        void Awake()
        {
            voices = new AudioSource[NV]; startT = new float[NV];
            for (int i = 0; i < NV; i++)
            {
                var g = new GameObject("sfx" + i); g.transform.SetParent(transform, false);
                voices[i] = g.AddComponent<AudioSource>(); voices[i].playOnAwake = false; voices[i].spatialBlend = 0;
            }
            for (int i = 0; i < 2; i++)
            {
                var g = new GameObject("music" + i); g.transform.SetParent(transform, false);
                mus[i] = g.AddComponent<AudioSource>(); mus[i].playOnAwake = false; mus[i].loop = true; mus[i].spatialBlend = 0; mus[i].volume = 0;
            }
        }
        void Start()
        {
            AudioListener.volume = Muted ? 0 : 1;
#if DK_FMOD
            FmodSfx.Init(Muted);
#endif
            StartCoroutine(Prerender());
        }   // 에디터는 지난 플레이의 AudioListener.volume이 남을 수 있어 저장값으로 맞춘다

        IEnumerator Prerender()
        {
            var sw = new System.Diagnostics.Stopwatch();
            while (nextPre < Names.Length)
            {
                sw.Restart();
                while (nextPre < Names.Length && sw.ElapsedMilliseconds < 4) { Get(Names[nextPre]); nextPre++; }
                yield return null;
            }
            for (int m = 0; m < 2; m++) { yield return null; EnsureMusic(m); }
        }

        AudioClip[] Get(string c)
        {
            AudioClip[] a;
            if (clips.TryGetValue(c, out a)) return a;
            int nv = Variants(c); a = new AudioClip[nv];
            for (int v = 0; v < nv; v++)
            {
                // jsfxr 레트로 WAV(Resources/Sfx/<cue><v>.wav)가 있으면 그걸 쓰고, 없으면 기존 절차 합성으로
                var rc = Resources.Load<AudioClip>("Sfx/" + c + v);
                if (rc != null) { a[v] = rc; continue; }
                rg = new System.Random(c.GetHashCode() * 31 + v + 7);
                var d = Build(c, v);
                float pk = 0; for (int i = 0; i < d.Length; i++) { float x = Mathf.Abs(d[i]); if (x > pk) pk = x; }
                if (pk > 0.9f) { float s = 0.9f / pk; for (int i = 0; i < d.Length; i++) d[i] *= s; }
                a[v] = AudioClip.Create(c + v, d.Length, 1, SR, false); a[v].SetData(d, 0);
            }
            clips[c] = a; return a;
        }

        public void Play(string cue, float pitch = 1, float vol = 1)
        {
            if (Muted || !Heard || string.IsNullOrEmpty(cue)) return;
            cue = Alias(cue);
            if (!Known.Contains(cue))
            {
                if (warned.Add(cue)) Debug.LogWarning("[Sfx] unknown cue: " + cue);
                return;
            }
            float now = Time.unscaledTime, lt;
            if (lastT.TryGetValue(cue, out lt) && now - lt < Gap(cue)) return;
            lastT[cue] = now;
#if DK_FMOD
            // FMOD 이벤트가 있으면 그쪽으로 (같은 ±5% 피치, 볼륨 × Master). 동시 발음 감쇠는 FMOD 믹서에 맡긴다.
            if (FmodSfx.Play(cue, Mathf.Max(0.1f, pitch * Random.Range(0.95f, 1.05f)), Mathf.Clamp01(vol * Master))) return;
#endif
            var arr = Get(cue); var clip = arr[Random.Range(0, arr.Length)];
            int pick = -1, active = 0; float oldest = float.MaxValue; int oi = 0;
            for (int i = 0; i < NV; i++)
            {
                if (voices[i].isPlaying) { active++; if (startT[i] < oldest) { oldest = startT[i]; oi = i; } }
                else if (pick < 0) pick = i;
            }
            if (pick < 0) pick = oi;
            var s = voices[pick]; s.clip = clip; s.pitch = Mathf.Max(0.1f, pitch * Random.Range(0.95f, 1.05f));
            s.volume = Mathf.Clamp01(vol * Master / (1f + 0.07f * active)); startT[pick] = now; s.Play();
        }

        // ---------------- music ----------------
        public void PlayMusic(string name)
        {
            wantMusic = name ?? "";
            int idx = wantMusic == "battle" ? 0 : wantMusic == "hub" ? 1 : -1;
            if (idx < 0 && wantMusic != "" && wantMusic != "none" && warned.Add("music:" + wantMusic))
                Debug.LogWarning("[Sfx] unknown music: " + wantMusic);
            for (int i = 0; i < 2; i++) musTarget[i] = i == idx ? 1f : 0f;
            if (idx >= 0) EnsureMusic(idx);
        }

        void EnsureMusic(int i)
        {
            if (musClip[i] != null) return;
            float[] d = i == 0 ? RenderBattle() : RenderHub();
            musClip[i] = AudioClip.Create(i == 0 ? "battle" : "hub", d.Length, 1, MSR, false); musClip[i].SetData(d, 0);
            mus[i].clip = musClip[i];
        }

        void Update()
        {
            for (int i = 0; i < 2; i++)
            {
                musVol[i] = Mathf.MoveTowards(musVol[i], musTarget[i], Time.unscaledDeltaTime / 1.5f);
                if (musClip[i] == null) continue;
                mus[i].volume = Muted ? 0 : musVol[i] * MusLevel[i];
                if (musVol[i] > 0 && !mus[i].isPlaying) mus[i].Play();
                else if (musVol[i] <= 0 && musTarget[i] <= 0 && mus[i].isPlaying) mus[i].Pause();
            }
        }

        static float[] RenderBattle()
        {
            rg = new System.Random(11);
            float L = 16f * 60f / 64f; int n = (int)(L * MSR); var b = new float[n];
            float f1 = Snap(55f, L), f2 = Snap(82.5f, L), f3 = Snap(110f, L), trem = 1f / L * 2f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)MSR;
                float a = 0.5f + 0.5f * Mathf.Sin(6.2832f * trem * t);
                b[i] = 0.30f * Mathf.Sin(6.2832f * f1 * t) + 0.12f * Mathf.Sin(6.2832f * f2 * t) + 0.07f * a * Mathf.Sin(6.2832f * f3 * t);
            }
            float beat = 60f / 64f;
            float[] pos = { 0, 3, 6.5f, 9, 12, 14.5f }; int[] semi = { 0, 3, 7, 5, 3, 0 };
            for (int k = 0; k < pos.Length; k++) Pluck(b, pos[k] * beat, 220f * Mathf.Pow(2, semi[k] / 12f), 0.16f, 3.2f);
            return b;
        }
        static float[] RenderHub()
        {
            rg = new System.Random(23);
            float L = 16f; int n = (int)(L * MSR); var b = new float[n];
            float f1 = Snap(73.4f, L), f2 = Snap(110f, L);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)MSR;
                b[i] = 0.18f * Mathf.Sin(6.2832f * f1 * t) + 0.05f * Mathf.Sin(12.566f * f1 * t) + 0.05f * Mathf.Sin(6.2832f * f2 * t);
            }
            // 화덕 장작 소리: 짧은 노이즈 팝
            for (int k = 0; k < 70; k++)
            {
                int p = rg.Next(n), len = (int)(MSR * (0.004f + (float)rg.NextDouble() * 0.012f)); float amp = 0.04f + (float)rg.NextDouble() * 0.12f, y = 0;
                for (int j = 0; j < len; j++)
                {
                    y += 0.5f * (((float)rg.NextDouble() * 2 - 1) - y);
                    b[(p + j) % n] += amp * y * (1 - j / (float)len);
                }
            }
            float[] pos = { 0, 2.5f, 4, 7, 8.5f, 11, 12, 14 }; int[] semi = { 0, 3, 7, 5, 3, 2, 0, -5 };
            for (int k = 0; k < pos.Length; k++) Pluck(b, pos[k], 293.66f * Mathf.Pow(2, semi[k] / 12f), 0.14f, 2.4f);
            return b;
        }
        static float Snap(float f, float L) { return Mathf.Round(f * L) / L; }
        // 루프 끝을 넘으면 앞으로 감아 이음새를 없앤다
        static void Pluck(float[] b, float t0, float f, float amp, float k)
        {
            int n = b.Length, i0 = (int)(t0 * MSR), len = (int)(3f * MSR);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)MSR, e = Mathf.Min(1, t / 0.004f);
                float s = Mathf.Sin(6.2832f * f * t) * Mathf.Exp(-k * t) + 0.35f * Mathf.Sin(12.566f * f * t) * Mathf.Exp(-k * 2 * t) + 0.12f * Mathf.Sin(18.85f * f * t) * Mathf.Exp(-k * 3 * t);
                b[(i0 + i) % n] += amp * e * s;
            }
        }

        // ---------------- synth primitives ----------------
        static System.Random rg;
        static float R() { return (float)rg.NextDouble(); }
        static float R2() { return R() * 2 - 1; }
        static float[] B(float dur) { return new float[(int)(dur * SR)]; }
        static float Note(float semisFromA4) { return 440f * Mathf.Pow(2, semisFromA4 / 12f); }

        // shape 0 sin, 1 triangle, 2 soft square, 3 bell (sin+harmonics)
        static void Tone(float[] b, float t0, float f0, float f1, float dur, float amp, int shape, float k, float att = 0.003f)
        {
            int n = (int)(dur * SR), i0 = (int)(t0 * SR); float ph = 0, f = f0, mul = Mathf.Pow(f1 / f0, 1f / Mathf.Max(1, n));
            for (int i = 0; i < n; i++)
            {
                int idx = i0 + i; if (idx >= b.Length) break;
                float t = i / (float)SR; ph += f / SR; f *= mul; float fr = ph - Mathf.Floor(ph), w;
                switch (shape)
                {
                    case 1: w = 4 * Mathf.Abs(fr - 0.5f) - 1; break;
                    case 2: w = Mathf.Clamp(3 * Mathf.Sin(6.2832f * ph), -1, 1); break;
                    case 3: { float a = 6.2832f * ph; w = Mathf.Sin(a) + 0.4f * Mathf.Sin(2 * a) * Mathf.Exp(-t * 6) + 0.2f * Mathf.Sin(3 * a) * Mathf.Exp(-t * 12); w *= 0.8f; break; }
                    default: w = Mathf.Sin(6.2832f * ph); break;
                }
                float env = Mathf.Min(1, t / att) * Mathf.Exp(-k * t) * Mathf.Min(1, (dur - t) / 0.005f);
                b[idx] += amp * w * env;
            }
        }
        // lp: 저역통과 계수(0~1), hp: 고역통과 계수(0=없음, 클수록 저음 제거)
        static void Noise(float[] b, float t0, float dur, float amp, float lp, float hp, float k, float att = 0.002f)
        {
            int n = (int)(dur * SR), i0 = (int)(t0 * SR); float y = 0, z = 0;
            for (int i = 0; i < n; i++)
            {
                int idx = i0 + i; if (idx >= b.Length) break;
                float t = i / (float)SR; y += lp * (R2() - y); float o = y;
                if (hp > 0) { z += hp * (y - z); o = y - z; }
                b[idx] += amp * o * Mathf.Min(1, t / att) * Mathf.Exp(-k * t) * Mathf.Min(1, (dur - t) / 0.004f);
            }
        }
        static void Whoosh(float[] b, float t0, float dur, float amp, float lp0, float lp1)
        {
            int n = (int)(dur * SR), i0 = (int)(t0 * SR); float y = 0;
            for (int i = 0; i < n; i++)
            {
                int idx = i0 + i; if (idx >= b.Length) break;
                float u = i / (float)n, s = Mathf.Sin(3.1416f * u); y += (lp0 + (lp1 - lp0) * u) * (R2() - y);
                b[idx] += amp * y * s * Mathf.Sqrt(s);
            }
        }
        static readonly float[] Wood = { 1f, 2.76f, 5.4f };
        static readonly float[] Metal = { 1f, 2.32f, 4.17f, 6.43f };
        static readonly float[] Anvil = { 1f, 2.76f, 5.4f, 8.93f, 11.3f };
        static void Modal(float[] b, float t0, float f, float amp, float k, float[] ratios, float dur)
        {
            int n = (int)(dur * SR), i0 = (int)(t0 * SR);
            for (int p = 0; p < ratios.Length; p++)
            {
                float fr = f * ratios[p], a = amp / (1 + 0.6f * p), kk = k * (1 + 0.35f * p);
                for (int i = 0; i < n; i++)
                {
                    int idx = i0 + i; if (idx >= b.Length) break;
                    float t = i / (float)SR;
                    b[idx] += a * Mathf.Sin(6.2832f * fr * t) * Mathf.Exp(-kk * t) * Mathf.Min(1, t / 0.0015f);
                }
            }
        }
        static void Bell(float[] b, float t0, float f, float amp, float dur, float k) { Tone(b, t0, f, f, dur, amp, 3, k); }
        static void Wd(float[] b, float t0, float f, float amp) // 나무/뼈 딸깍
        {
            Modal(b, t0, f, amp, 110, Wood, 0.12f);
            Noise(b, t0, 0.012f, amp * 0.6f, 0.7f, 0.1f, 300);
            Tone(b, t0, 220, 120, 0.05f, amp * 0.5f, 0, 60);
        }

        // ---------------- cue definitions ----------------
        static float[] Build(string c, int v)
        {
            float[] b;
            switch (c)
            {
                case "ui_click": b = B(0.1f); Tone(b, 0, 1300, 800, 0.06f, 0.5f, 0, 55); Noise(b, 0, 0.01f, 0.2f, 0.6f, 0.1f, 300); return b;
                case "ui_hover": b = B(0.06f); Tone(b, 0, 1900, 1900, 0.05f, 0.22f, 0, 70); return b;
                case "ui_deny": b = B(0.28f); Tone(b, 0, 170, 120, 0.22f, 0.5f, 2, 10); Tone(b, 0.07f, 160, 110, 0.18f, 0.4f, 2, 12); return b;
                case "title_stamp": b = B(0.4f); Tone(b, 0, 120, 45, 0.3f, 0.9f, 0, 12); Noise(b, 0, 0.08f, 0.5f, 0.3f, 0, 50); Wd(b, 0, 700, 0.3f); return b;
                case "wipe": b = B(0.5f); Whoosh(b, 0, 0.45f, 0.5f, 0.05f, 0.4f); Wd(b, 0.1f, 1100, 0.2f); Wd(b, 0.18f, 1300, 0.2f); return b;
                case "floor_banner": b = B(1.0f); Tone(b, 0, 110, 110, 0.9f, 0.35f, 1, 3, 0.15f); Tone(b, 0, 165, 165, 0.9f, 0.2f, 1, 3, 0.15f); Whoosh(b, 0, 0.5f, 0.2f, 0.04f, 0.2f); Bell(b, 0.35f, 440, 0.2f, 0.6f, 5); return b;
                case "tile_pop": b = B(0.1f); Tone(b, 0, 500, 950, 0.07f, 0.5f, 0, 45); Wd(b, 0, 1500, 0.2f); return b;
                case "turn_tick": b = B(0.1f); Wd(b, 0, 1700, 0.5f); return b;
                case "dice_rattle": { b = B(0.5f); float t = 0, amp = 0.5f; for (int i = 0; i < 12 + v * 2; i++) { Modal(b, t, 1500 + R() * 1800, amp * (0.5f + R() * 0.5f), 150, Wood, 0.04f); Noise(b, t, 0.008f, amp * 0.4f, 0.7f, 0.1f, 300); t += 0.012f + R() * 0.03f + i * 0.003f; amp *= 0.94f; } return b; }
                case "dice_land": b = B(0.3f); Tone(b, 0, 210 - v * 25, 85, 0.16f, 0.95f, 0, 26); Noise(b, 0, 0.035f, 0.5f, 0.25f, 0, 100); Modal(b, 0, 800 + v * 160, 0.3f, 120, Wood, 0.1f); return b;
                case "dice_clack": { b = B(0.2f); float[] bs = { 1500, 1850, 2300, 1250 }; Wd(b, 0, bs[v], 0.8f); return b; }
                case "die_bounce": b = B(0.16f); Wd(b, 0, 1000 + v * 230, 0.7f); Tone(b, 0, 160, 90, 0.06f, 0.4f, 0, 40); return b;
                case "combo_hint": b = B(0.4f); Bell(b, 0, 880, 0.3f, 0.35f, 12); return b;
                case "die_pick": b = B(0.12f); Tone(b, 0, 300, 520, 0.07f, 0.4f, 0, 40); Noise(b, 0, 0.03f, 0.25f, 0.3f, 0.05f, 80); return b;
                case "die_place": b = B(0.2f); Tone(b, 0, 260, 130, 0.1f, 0.8f, 0, 32); Wd(b, 0, 1500, 0.4f); return b;
                case "die_return": b = B(0.3f); Tone(b, 0, 520, 240, 0.14f, 0.4f, 0, 22); Wd(b, 0.17f, 1200, 0.35f); return b;
                case "lock_on": b = B(0.3f); Wd(b, 0, 2200, 0.6f); Tone(b, 0.045f, 150, 65, 0.14f, 0.8f, 0, 22); Modal(b, 0.045f, 1200, 0.2f, 40, Metal, 0.2f); return b;
                case "lock_off": b = B(0.25f); Tone(b, 0, 130, 80, 0.07f, 0.5f, 0, 30); Wd(b, 0.045f, 1800, 0.5f); return b;
                case "reroll_whoosh": b = B(0.4f); Whoosh(b, 0, 0.32f, 0.7f, 0.05f, 0.5f); Tone(b, 0, 300, 700, 0.25f, 0.1f, 1, 8); return b;
                case "combo_pair": b = B(0.5f); Bell(b, 0, Note(3), 0.4f, 0.4f, 9); Bell(b, 0.09f, Note(10), 0.4f, 0.4f, 9); return b;
                case "combo_straight": b = B(0.6f); Bell(b, 0, Note(3), 0.35f, 0.4f, 9); Bell(b, 0.08f, Note(7), 0.35f, 0.4f, 9); Bell(b, 0.16f, Note(10), 0.4f, 0.45f, 8); return b;
                case "combo_triple": { b = B(0.9f); float[] n4 = { 3, 7, 10, 15 }; for (int i = 0; i < 4; i++) Bell(b, i * 0.055f, Note(n4[i]), 0.32f, 0.7f, 5); Wd(b, 0, 1200, 0.3f); return b; }
                case "combo_cancel": b = B(0.25f); Tone(b, 0, 520, 230, 0.16f, 0.4f, 1, 18); return b;
                case "strike_whoosh": b = B(0.25f); Whoosh(b, 0, 0.18f, 0.7f, 0.1f, 0.6f); return b;
                case "hit": b = B(0.3f); Tone(b, 0, 160 - v * 12, 55, 0.22f, 1f, 0, 18); Noise(b, 0, 0.06f, 0.6f, 0.3f, 0, 55); Wd(b, 0, 900 + v * 150, 0.3f); return b;
                case "armor_clank": b = B(0.5f); Modal(b, 0, 700, 0.6f, 22, Metal, 0.45f); Noise(b, 0, 0.02f, 0.5f, 0.7f, 0.2f, 200); Tone(b, 0, 150, 90, 0.08f, 0.4f, 0, 30); return b;
                case "rune_deny": b = B(0.5f); Tone(b, 0, 230, 175, 0.3f, 0.4f, 2, 8); Modal(b, 0, 1500, 0.25f, 14, new float[] { 1, 1.5f, 2.01f }, 0.4f); return b;
                case "rune_shatter": { b = B(0.7f); Noise(b, 0, 0.4f, 0.5f, 0.6f, 0.3f, 8); Tone(b, 0, 90, 40, 0.3f, 0.7f, 0, 12); for (int i = 0; i < 7; i++) Bell(b, 0.02f * i + R() * 0.04f, 1200 + R() * 2800, 0.18f, 0.3f, 14); return b; }
                case "pierce_lance": b = B(0.4f); Whoosh(b, 0, 0.22f, 0.5f, 0.08f, 0.9f); Tone(b, 0, 400, 1700, 0.2f, 0.25f, 1, 10); Bell(b, 0.2f, 1400, 0.25f, 0.2f, 15); return b;
                case "kill_pop": b = B(0.25f); Tone(b, 0, 750, 200, 0.12f, 0.6f, 0, 35); Noise(b, 0, 0.06f, 0.4f, 0.5f, 0, 80); return b;
                case "soul_collect": b = B(0.6f); Tone(b, 0, 600, 1500, 0.35f, 0.2f, 0, 5, 0.05f); Bell(b, 0.3f, 1760, 0.3f, 0.3f, 9); return b;
                case "charge_chime": b = B(0.7f); Bell(b, 0, Note(15), 0.3f, 0.5f, 7); Bell(b, 0.07f, Note(19), 0.3f, 0.5f, 7); Bell(b, 0.14f, Note(24), 0.35f, 0.55f, 6); return b;
                case "land_thud": b = B(0.35f); Tone(b, 0, 125, 48, 0.26f, 0.95f, 0, 16); Noise(b, 0, 0.08f, 0.4f, 0.15f, 0, 40); return b;
                case "split_squelch": b = B(0.35f); Tone(b, 0, 180, 420, 0.25f, 0.4f, 2, 8); Noise(b, 0, 0.25f, 0.4f, 0.12f, 0, 10); return b;
                case "drop_thud": b = B(0.45f); Whoosh(b, 0, 0.12f, 0.3f, 0.05f, 0.25f); Tone(b, 0.1f, 95, 38, 0.32f, 1f, 0, 11); Noise(b, 0.1f, 0.1f, 0.5f, 0.15f, 0, 35); return b;
                case "warn_tick": b = B(0.2f); Tone(b, 0, 1000, 1000, 0.07f, 0.4f, 2, 35); Tone(b, 0.1f, 1000, 1000, 0.07f, 0.4f, 2, 35); return b;
                case "enemy_windup": b = B(0.5f); Tone(b, 0, 60, 140, 0.45f, 0.5f, 2, 0, 0.3f); Noise(b, 0, 0.4f, 0.25f, 0.03f, 0, 0, 0.3f); return b;
                case "enemy_lunge": b = B(0.3f); Whoosh(b, 0, 0.15f, 0.7f, 0.1f, 0.7f); Tone(b, 0.1f, 120, 60, 0.1f, 0.5f, 0, 25); return b;
                case "block_clang": b = B(0.5f); Modal(b, 0, 950, 0.55f, 26, Metal, 0.4f); Tone(b, 0, 170, 80, 0.1f, 0.6f, 0, 30); return b;
                case "hurt": b = B(0.4f); Tone(b, 0, 230, 85, 0.28f, 0.6f, 2, 11); Tone(b, 0, 243, 90, 0.25f, 0.3f, 2, 12); Noise(b, 0, 0.1f, 0.45f, 0.3f, 0, 30); return b;
                case "thorns": b = B(0.3f); for (int i = 0; i < 4; i++) { Noise(b, i * 0.03f, 0.025f, 0.35f, 0.6f, 0.4f, 90); Tone(b, i * 0.03f, 2200 + i * 300, 2200 + i * 300, 0.02f, 0.2f, 0, 80); } return b;
                case "heal_chime": b = B(0.8f); Bell(b, 0, Note(3), 0.25f, 0.6f, 6); Bell(b, 0.1f, Note(7), 0.25f, 0.6f, 6); Bell(b, 0.2f, Note(10), 0.28f, 0.6f, 5); return b;
                case "hex_cast": b = B(0.7f); Tone(b, 0, 150, 105, 0.6f, 0.3f, 2, 4); Tone(b, 0, 157, 111, 0.6f, 0.25f, 2, 4); Whoosh(b, 0, 0.5f, 0.25f, 0.04f, 0.3f); return b;
                case "hex_land": b = B(0.5f); Tone(b, 0, 95, 55, 0.35f, 0.7f, 1, 9); Modal(b, 0, 380, 0.25f, 12, Metal, 0.4f); Noise(b, 0, 0.2f, 0.2f, 0.1f, 0, 10); return b;
                case "bomb_tick": b = B(0.08f); Tone(b, 0, 1400, 1400, 0.03f, 0.4f, 0, 110); Wd(b, 0, 1900, 0.3f); return b;
                case "bomb_boom": b = B(1.2f); Noise(b, 0, 0.9f, 0.9f, 0.18f, 0, 5); Tone(b, 0, 75, 28, 0.8f, 0.9f, 0, 5); Noise(b, 0, 0.1f, 0.6f, 0.6f, 0, 40); return b;
                case "summon_rise": b = B(0.7f); Whoosh(b, 0, 0.55f, 0.3f, 0.03f, 0.3f); Tone(b, 0, 100, 320, 0.55f, 0.3f, 1, 0, 0.3f); Bell(b, 0.4f, 660, 0.2f, 0.3f, 8); return b;
                case "freeze_arm": b = B(0.5f); Bell(b, 0, 2093, 0.2f, 0.4f, 9); Bell(b, 0.05f, 2637, 0.2f, 0.4f, 9); Bell(b, 0.1f, 3136, 0.2f, 0.4f, 9); Noise(b, 0, 0.3f, 0.12f, 0.8f, 0.5f, 8); return b;
                case "freeze_crack": { b = B(0.6f); for (int i = 0; i < 7; i++) Noise(b, R() * 0.28f, 0.012f, 0.6f, 0.8f, 0.3f, 200); Bell(b, 0, 2400, 0.2f, 0.4f, 12); Noise(b, 0, 0.3f, 0.2f, 0.7f, 0.5f, 10); return b; }
                case "freeze_thaw": { b = B(0.6f); for (int i = 0; i < 3; i++) { Tone(b, 0.12f * i, 1300, 650, 0.07f, 0.3f, 0, 40); Noise(b, 0.12f * i, 0.02f, 0.15f, 0.5f, 0.3f, 100); } return b; }
                case "relic_proc": b = B(0.5f); Bell(b, 0, 1320, 0.3f, 0.4f, 10); Bell(b, 0.06f, 1980, 0.2f, 0.4f, 10); return b;
                case "floor_clear": { b = B(1.2f); float[] n4 = { 3, 7, 10, 15 }; for (int i = 0; i < 4; i++) Bell(b, i * 0.11f, Note(n4[i]), 0.32f, 0.8f, 4.5f); Bell(b, 0.44f, Note(-9), 0.2f, 0.7f, 3); return b; }
                case "card_deal": b = B(0.15f); Noise(b, 0, 0.09f, 0.4f, 0.5f, 0.15f, 30); Wd(b, 0.07f, 1100, 0.3f); return b;
                case "relic_get": b = B(1.2f); Bell(b, 0, Note(3), 0.3f, 1.0f, 3); Bell(b, 0.02f, Note(10), 0.3f, 1.0f, 3); Bell(b, 0.04f, Note(15), 0.3f, 1.0f, 3); Bell(b, 0.12f, Note(27), 0.15f, 0.7f, 6); return b;
                case "rest": b = B(1.4f); Tone(b, 0, 330, 330, 1.2f, 0.25f, 0, 2.5f, 0.2f); Tone(b, 0.25f, 440, 440, 1.1f, 0.25f, 0, 2.5f, 0.2f); Tone(b, 0.5f, 554, 554, 0.9f, 0.18f, 0, 3, 0.2f); return b;
                case "defeat": { b = B(1.6f); float[] nn = { -2, -5, -9 }; for (int i = 0; i < 3; i++) Tone(b, i * 0.28f, Note(nn[i]), Note(nn[i]) * 0.98f, 0.6f, 0.35f, 1, 4); Tone(b, 0.7f, 70, 45, 0.8f, 0.4f, 0, 3); return b; }
                case "victory": { b = B(2.4f); float[] nn = { 3, 7, 10, 15, 10, 15 }; float[] tt = { 0, 0.14f, 0.28f, 0.42f, 0.7f, 0.98f }; for (int i = 0; i < 6; i++) Bell(b, tt[i], Note(nn[i]), 0.3f, 1.2f, 3); Bell(b, 0.98f, Note(19), 0.25f, 1.3f, 2.5f); Bell(b, 0.98f, Note(22), 0.2f, 1.3f, 2.5f); Tone(b, 0.98f, 110, 110, 1.2f, 0.2f, 1, 2.5f); return b; }
                case "die_tip": b = B(0.3f); Noise(b, 0, 0.1f, 0.4f, 0.6f, 0.15f, 25); Modal(b, 0, 2800, 0.2f, 55, Metal, 0.2f); Wd(b, 0.1f, 1100, 0.4f); return b;
                case "special_ready": b = B(0.32f); Tone(b, 0, 560, 840, 0.09f, 0.3f, 1, 30, 0.004f); Tone(b, 0.12f, 760, 1260, 0.12f, 0.3f, 1, 26, 0.004f); return b;   // 뽈롱뽈롱: 위로 튀는 두 번 블립 (특수 행동 예고)
                case "mark_glint": b = B(0.4f); Bell(b, 0, 3000, 0.22f, 0.3f, 16); Bell(b, 0.05f, 4000, 0.15f, 0.25f, 18); return b;
                case "storm_zap": { b = B(0.5f); Noise(b, 0, 0.25f, 0.45f, 0.7f, 0.4f, 14); Tone(b, 0, 2400, 200, 0.18f, 0.3f, 2, 14); for (int i = 0; i < 3; i++) Noise(b, 0.08f * i, 0.015f, 0.5f, 0.9f, 0.5f, 200); return b; }
                case "scrap_get": b = B(0.08f); Modal(b, 0, 3000, 0.25f, 150, Metal, 0.06f); return b;
                case "scrap_tally": b = B(0.05f); Modal(b, 0, 1800, 0.3f, 220, Wood, 0.04f); return b;
                case "forge_ambient": { b = B(1.5f); Noise(b, 0, 1.5f, 0.1f, 0.02f, 0, 0, 0.1f); for (int i = 0; i < 18; i++) Noise(b, R() * 1.4f, 0.006f + R() * 0.01f, 0.12f + R() * 0.2f, 0.5f, 0.1f, 200); return b; }
                case "anvil_strike": b = B(1.1f); Modal(b, 0, 880, 0.7f, 4.5f, Anvil, 1.0f); Noise(b, 0, 0.012f, 0.6f, 0.8f, 0.3f, 250); Tone(b, 0, 160, 80, 0.1f, 0.6f, 0, 30); return b;
                case "quench": b = B(1.0f); Noise(b, 0, 0.9f, 0.3f, 0.7f, 0.4f, 3.5f, 0.03f); Tone(b, 0.05f, 400, 900, 0.1f, 0.15f, 0, 25); return b;
                case "face_unlock": b = B(0.8f); Bell(b, 0, Note(18), 0.3f, 0.6f, 6); Bell(b, 0.08f, Note(25), 0.25f, 0.6f, 6); Bell(b, 0.12f, Note(30), 0.12f, 0.5f, 9); return b;
                case "hub_select": b = B(0.3f); Wd(b, 0, 1300, 0.3f); Bell(b, 0.02f, 880, 0.2f, 0.25f, 12); return b;
                case "char_select": b = B(0.4f); Bell(b, 0, 660, 0.3f, 0.3f, 10); Bell(b, 0.07f, 990, 0.25f, 0.3f, 10); return b;
                case "char_unlock": b = B(1.4f); Tone(b, 0, 200, 800, 0.35f, 0.25f, 1, 4, 0.1f); Bell(b, 0.35f, Note(3), 0.3f, 1f, 3.5f); Bell(b, 0.35f, Note(10), 0.28f, 1f, 3.5f); Bell(b, 0.35f, Note(15), 0.28f, 1f, 3.5f); Bell(b, 0.5f, Note(27), 0.15f, 0.6f, 7); return b;
                case "depart": b = B(0.7f); Tone(b, 0, 115, 52, 0.35f, 0.9f, 0, 9); Noise(b, 0, 0.05f, 0.4f, 0.2f, 0, 60); Tone(b, 0.22f, 105, 48, 0.4f, 0.9f, 0, 8); Noise(b, 0.22f, 0.05f, 0.4f, 0.2f, 0, 60); return b;
                case "forge_whoosh": b = B(0.7f); Whoosh(b, 0, 0.6f, 0.5f, 0.03f, 0.35f); Tone(b, 0, 70, 90, 0.6f, 0.2f, 2, 3, 0.2f); return b;
                case "sparks": { b = B(0.5f); for (int i = 0; i < 12; i++) { float t = R() * 0.4f; Noise(b, t, 0.008f, 0.3f, 0.8f, 0.5f, 250); Tone(b, t, 3000 + R() * 2500, 3000 + R() * 2500, 0.03f, 0.1f, 0, 90); } return b; }
            }
            return new float[SR / 100];
        }
    }
}
