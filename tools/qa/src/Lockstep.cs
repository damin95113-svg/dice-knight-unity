// 한 런을 여러 프로세스로 빠르게 (--par N). Rules에 정적 상태가 있어 스레드는 못 쓴다 → 같은 런을 N개 프로세스가 똑같이 따라 돌리고,
// 비싼 일감 묶음(리롤 보관 후보별 기대값, 2턴 앞보기 표본)만 번호 % N 으로 나눠 잰 뒤 결과를 서로 나눠 갖는다 (부모 프로세스가 중계).
// 봇 난수·게임 난수 소비는 모든 프로세스에서 같다 (나눠 재는 함수 안에서는 봇 난수를 뽑지 않는다) → 모든 프로세스가 같은 결정을 내린다.
// 각 값은 한 프로세스만 재서 모두에게 같은 값이 간다 (캐시 내용은 프로세스마다 달라도 결정은 같다).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace DkQa
{
    public static class Lockstep
    {
        public static int Id, W = 1; static StreamReader In; static StreamWriter Out;
        static bool busy; public static bool Busy => busy;
        public static long Rounds, TWork, TWait; static readonly Stopwatch clk = Stopwatch.StartNew();
        public static void InitWorker(int id, int w)
        {
            Id = id; W = w;
            In = new StreamReader(Console.OpenStandardInput()); Out = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = false };
        }

        public static double[] Gather(int n, Func<int, double> f)
        {
            if (W <= 1 || n <= 2 || busy) { var r = new double[n]; for (int i = 0; i < n; i++) r[i] = f(i); return r; }   // 작은 묶음은 다들 직접 (같은 결과)
            return GatherK(n, i => new[] { f(i) }).Select(x => x[0]).ToArray();
        }
        // 일감 i마다 double 여러 개. 번호 % W == Id 인 것만 재고 나머지는 다른 프로세스에게서 받는다
        public static double[][] GatherK(int n, Func<int, double[]> f)
        {
            var res = new double[n][];
            if (W <= 1 || n <= 2 || busy) { for (int i = 0; i < n; i++) res[i] = f(i); return res; }   // 나눠 받은 일감 안에서 또 부르면 직접 (중첩 금지)
            Rounds++; busy = true; long t0 = clk.ElapsedTicks;
            var sb = new System.Text.StringBuilder();
            for (int i = Id; i < n; i += W)
            {
                try { res[i] = f(i); sb.Append("v ").Append(i); foreach (var d in res[i]) sb.Append(' ').Append(BitConverter.DoubleToInt64Bits(d)); }
                catch (Exception e) { sb.Append("x ").Append(i).Append(' ').Append((e.GetType().Name + ": " + e.Message).Replace('\n', ' ')); }
                sb.Append('\n');
            }
            busy = false;
            Out.Write(sb.ToString()); Out.Write("end\n"); Out.Flush(); long t1 = clk.ElapsedTicks; TWork += t1 - t0;
            string err = null;
            for (; ; )
            {
                var l = In.ReadLine(); if (l == null) throw new IOException("lockstep hub closed");
                if (l == "end") break;
                var p = l.Split(' ');
                if (p[0] == "v") { int i = int.Parse(p[1]); var v = new double[p.Length - 2]; for (int k = 0; k < v.Length; k++) v[k] = BitConverter.Int64BitsToDouble(long.Parse(p[k + 2])); res[i] = v; }
                else if (p[0] == "x") err ??= string.Join(" ", p.Skip(2));
            }
            TWait += clk.ElapsedTicks - t1;
            if (err != null) throw new InvalidOperationException("lockstep task: " + err);   // 모든 프로세스가 같은 곳에서 같은 예외
            return res;
        }

        // 부모: 워커 N개를 띄우고, 라운드마다 각 워커의 결과 줄을 모아 모두에게 돌려준다. 워커가 "done"을 내면 끝.
        public static void Hub(List<ProcessStartInfo> psis)
        {
            var ps = psis.Select(p => { p.UseShellExecute = false; p.RedirectStandardInput = true; p.RedirectStandardOutput = true; return Process.Start(p); }).ToList();
            var ins = ps.Select(p => { p.StandardInput.AutoFlush = false; return p.StandardInput; }).ToList();
            var buf = new List<string>();
            for (; ; )
            {
                buf.Clear(); int done = 0;
                foreach (var p in ps)
                {
                    for (; ; )
                    {
                        var l = p.StandardOutput.ReadLine();
                        if (l == null || l == "done") { done++; break; }
                        if (l == "end") break;
                        buf.Add(l);
                    }
                }
                if (done > 0) { if (done < ps.Count) Console.Error.WriteLine("lockstep: workers diverged (" + done + "/" + ps.Count + " done)"); break; }
                foreach (var w in ins) { foreach (var l in buf) { w.Write(l); w.Write('\n'); } w.Write("end\n"); w.Flush(); }
            }
            foreach (var w in ins) try { w.Close(); } catch { }
            foreach (var p in ps) { if (!p.WaitForExit(5000)) try { p.Kill(); } catch { } }
        }
        public static void Done() { if (W > 1 && Environment.GetEnvironmentVariable("DKQA_PROF") == "1") Console.Error.WriteLine($"lockstep {Id}/{W}: rounds {Rounds} work {TWork * 1000.0 / Stopwatch.Frequency:0}ms wait {TWait * 1000.0 / Stopwatch.Frequency:0}ms total {clk.ElapsedMilliseconds}ms");
            if (W > 1) { Out.Write("done\n"); Out.Flush(); } }
    }
}
