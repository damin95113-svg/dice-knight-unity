// 성능 측정 (디버그 전용): `-perf <out.tsv>` 인자가 있을 때만 생긴다. 평소 실행엔 오브젝트도 Update도 없다.
// -autoshot 시나리오와 같이 쓴다: "QA step <id>" 로그로 구간을 나눠 단계별 프레임 시간·GC·드로우콜·오버드로를 TSV로 남긴다.
// -perf 일 때 Qa 캡처는 꺼지고(Qa.Capture), vsync·프레임 상한이 풀린다. 프레임 수는 captureFramerate=60 으로 양쪽이 같다.
// 오버드로 = 보이는 렌더러의 화면 안 바운즈 넓이 합 ÷ 화면 넓이 (셰이더별). GPU가 빨라 프레임 시간에 안 보이는 픽셀 비용의 기계 무관 지표.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace DiceKnight
{
    public class PerfProbe : MonoBehaviour
    {
        public static readonly string Out = Arg("-perf");
        public static bool On => Out != null;
        static readonly string[] off = Arg("-perfoff")?.Split(',');
        public static bool Has(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;
        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i < a.Length - 1 ? a[i + 1] : null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init() { if (On) DontDestroyOnLoad(new GameObject("PerfProbe").AddComponent<PerfProbe>()); }

        ProfilerRecorder gc, draws, batches, setpass, tris;
        readonly Stopwatch sw = new Stopwatch(); readonly List<float> ms = new List<float>(8192);
        string step = "boot"; string pendingStep; int frames, gcFrames, skip; long gcSum, gcMax; double drawSum, batchSum, passSum, triSum; int drawMax;
        readonly Dictionary<string, double> ovd = new Dictionary<string, double>(); int ovdN; int rendSum;
        long gcPrev; int over8, over16, fontRebuilds; readonly StringBuilder spikes = new StringBuilder();
        readonly FrameTiming[] ft = new FrameTiming[1]; double gpuSum, cpuSum; int ftN;
        readonly StringBuilder sb = new StringBuilder();

        void Awake()
        {
            gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"); batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"); tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            sb.AppendLine($"# valid gc={gc.Valid} draws={draws.Valid} batches={batches.Valid} setpass={setpass.Valid} tris={tris.Valid} screen={Screen.width}x{Screen.height} aa={QualitySettings.antiAliasing} gpu={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType}");
            sb.AppendLine("step\tframes\tms_avg\tms_p99\tms_max\tgc_B_avg\tgc_B_max\tgc_frames%\tdraws_avg\tdraws_max\tbatches_avg\tsetpass_avg\ttris_avg\trenderers_avg\tGO\tMat\tMesh\tTex\tgpu_ms_avg\tcpu_ms_avg\tover8ms\tover16ms\tfont_rebuilds\tspikes(frame:ms)\toverdraw_total\toverdraw_by_shader");
            Font.textureRebuilt += _ => fontRebuilds++; gcPrev = GC.GetAllocatedBytesForCurrentThread();
            Application.logMessageReceived += OnLog; Application.quitting += Flush;
        }
        void OnLog(string s, string st, LogType t) { if (s.StartsWith("QA step ")) pendingStep = s.Substring(8); else if (s == "QA done") pendingStep = "end"; }

        void Update()
        {
            if (QualitySettings.vSyncCount != 0) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }
            float dt = (float)sw.Elapsed.TotalMilliseconds; sw.Restart();
            long gcNow = GC.GetAllocatedBytesForCurrentThread(), g = gc.Valid ? gc.LastValue : gcNow - gcPrev; gcPrev = gcNow;   // 릴리스 빌드엔 프로파일러 카운터가 없어 스레드 할당량 차이로 잰다 (직전 프레임 분)
            if (pendingStep != null) { Flush(); step = pendingStep; pendingStep = null; skip = 2; return; }
            if (off != null && frames == 30) foreach (var b in FindObjectsByType<MonoBehaviour>()) if (b != this && Array.IndexOf(off, b.GetType().Name) >= 0) b.enabled = false;   // -perfoff A,B: 할당 범인 좁히기
            if (skip > 0) { skip--; return; }   // 단계 첫 프레임·표본 뜬 프레임은 뺀다 (표본 자체가 할당한다)
            frames++; ms.Add(dt);
            FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) { gpuSum += ft[0].gpuFrameTime; cpuSum += ft[0].cpuFrameTime; ftN++; }   // 개발 빌드에서만 값이 나온다
            if (dt > 8) { over8++; if (dt > 16.7f) over16++; spikes.Append($"{frames}:{dt:0.0} "); }
            gcSum += g; if (g > gcMax) gcMax = g; if (g > 0) gcFrames++;
            int d = (int)draws.LastValue; drawSum += d; if (d > drawMax) drawMax = d; batchSum += batches.LastValue; passSum += setpass.LastValue; triSum += tris.LastValue;
            if (frames % 20 == 10) { Sample(); skip = 2; }
        }

        // 보이는 렌더러의 화면 안 넓이를 셰이더별로 더한다
        void Sample()
        {
            var cam = Boot.Cam; if (!cam) return; float hh = cam.orthographicSize, hw = hh * cam.aspect, area = 4 * hw * hh; var cp = cam.transform.position; int n = 0;
            foreach (var r in FindObjectsByType<Renderer>())
            {
                if (!r.enabled || !r.isVisible) continue; var m = r.sharedMaterial; if (!m) continue; n++;
                if (r is SpriteRenderer sr && sr.color.a <= 0) continue;
                var b = r.bounds; float w = Mathf.Min(b.max.x, cp.x + hw) - Mathf.Max(b.min.x, cp.x - hw), h = Mathf.Min(b.max.y, cp.y + hh) - Mathf.Max(b.min.y, cp.y - hh); if (w <= 0 || h <= 0) continue;
                string k = m.shader.name; ovd.TryGetValue(k, out var v); ovd[k] = v + w * h / area;
            }
            ovdN++; rendSum += n;
        }

        void Flush()
        {
            if (frames > 0)
            {
                ms.Sort(); double sum = 0; foreach (var v in ms) sum += v; float p99 = ms[Mathf.Min(ms.Count - 1, (int)(ms.Count * .99f))];
                double tot = 0; var by = new StringBuilder(); foreach (var kv in ovd) { double v = kv.Value / Math.Max(1, ovdN); tot += v; by.Append($"{kv.Key}={v:0.00}; "); }
                sb.AppendLine($"{step}\t{frames}\t{sum / frames:0.000}\t{p99:0.000}\t{ms[ms.Count - 1]:0.000}\t{gcSum / (double)frames:0}\t{gcMax}\t{100.0 * gcFrames / frames:0}\t{drawSum / frames:0.0}\t{drawMax}\t{batchSum / frames:0.0}\t{passSum / frames:0.0}\t{triSum / frames:0}\t{rendSum / (double)Math.Max(1, ovdN):0}\t{Count<GameObject>()}\t{Count<Material>()}\t{Count<Mesh>()}\t{Count<Texture2D>()}\t{gpuSum / Math.Max(1, ftN):0.000}\t{cpuSum / Math.Max(1, ftN):0.000}\t{over8}\t{over16}\t{fontRebuilds}\t{spikes}\t{tot:0.00}\t{by}");
                File.WriteAllText(Out, sb.ToString());
            }
            ms.Clear(); frames = gcFrames = drawMax = ovdN = rendSum = 0; gcSum = gcMax = 0; over8 = over16 = fontRebuilds = ftN = 0; gpuSum = cpuSum = 0; spikes.Clear(); drawSum = batchSum = passSum = triSum = 0; ovd.Clear();
        }
        static int Count<T>() where T : UnityEngine.Object => Resources.FindObjectsOfTypeAll<T>().Length;   // 단계가 끝날 때마다: 계속 늘면 누수
    }
}
