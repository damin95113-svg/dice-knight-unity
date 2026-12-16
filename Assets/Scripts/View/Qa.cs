// -autoshot <abs dir> : 연출 비트마다 연속 프레임을 PNG로 남기고 종료 (사용자가 스크린샷으로 검수). coordinator 소유.
// 파일 이름 = <비트ID>_<번호>.png (presentation-bible의 B04 등). 캡처는 1280x720 RenderTexture (픽셀 아트 텍셀 = 2px 정수 배율).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DiceKnight
{
    [DefaultExecutionOrder(1000)] // 다른 LateUpdate(그림자 글자 동기화 등)가 끝난 뒤 찍는다
    public class Qa : MonoBehaviour
    {
        public static bool Active;
        public static int ClickFrame = -1; public static bool Clicked => Active && Time.frameCount == ClickFrame; // QA용 "아무 데나 클릭"
        public static string Dir, Only;   // -qaonly FLOW,HUB → 그 단계만
        static Qa I;
        string burst; int burstI, burstN, burstEvery, nextFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Parse()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) { if (a[i] == "-autoshot") Dir = a[i + 1]; if (a[i] == "-qaonly") Only = a[i + 1]; }
            Active = Dir != null;
            if (Active) { Directory.CreateDirectory(Dir); Meta.QaKey = true; Tutorial.QaKeyPrefix = "qa_"; PlayerPrefs.DeleteKey("dk_meta_qa");
                foreach (var k in new[] { "tut_done", "tut_hub", "tip_armor", "tip_back", "tip_blank", "tip_bomb", "tip_freeze", "tip_imp", "tip_return", "tip_rune", "tip_straight", "tip_hand_페어", "tip_hand_투페어", "tip_hand_스트레이트", "tip_hand_트리플", "tip_hand_롱 스트레이트", "tip_hand_풀하우스", "tip_hand_포카드", "tip_hand_파이브카드" }) PlayerPrefs.DeleteKey("qa_" + k); }
        }

        public static void Begin(Game g)
        {
            I = new GameObject("Qa").AddComponent<Qa>();
            Time.captureFramerate = 60; // 프레임 간격 고정 → 연속 프레임이 실제 시간 간격과 같음
            I.StartCoroutine(I.Run(g));
        }

        // n장, every 프레임 간격으로 연속 캡처 (다른 연출과 동시에 진행)
        public static void Burst(string id, int n = 8, int every = 4) { I.burst = id; I.burstI = 0; I.burstN = n; I.burstEvery = every; I.nextFrame = Time.frameCount; }
        public static IEnumerator BurstWait(string id, int n = 8, int every = 4) { Burst(id, n, every); while (I.burst != null) yield return null; }
        public static void Shot(string name) => I.pending.Add(name);
        public static IEnumerator ShotWait(string name) { I.pending.Add(name); yield return null; } // 이 프레임 끝에 찍힌 뒤 진행
        readonly List<string> pending = new List<string>();

        // 보이는 렌더러 목록 (경로, 크기, 색, 정렬) → <name>.txt. 정체 모를 그림 추적용
        public static void Dump(string name)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds; string col = r is SpriteRenderer sr ? ColorUtility.ToHtmlStringRGBA(sr.color) : "-";
                string path = r.name; for (var t = r.transform.parent; t; t = t.parent) path = t.name + "/" + path;
                sb.AppendLine($"{b.size.x:0.00}x{b.size.y:0.00} @({b.center.x:0.0},{b.center.y:0.0},{b.center.z:0.0}) ord={r.sortingOrder} col={col} {r.GetType().Name} {path}");
            }
            File.WriteAllText(Path.Combine(Dir, name + ".txt"), sb.ToString());
        }

        void LateUpdate()
        {
            foreach (var n in pending) Capture(n); pending.Clear();
            if (burst == null || Time.frameCount < nextFrame) return;
            Capture($"{burst}_{burstI:00}"); nextFrame = Time.frameCount + burstEvery;
            if (++burstI >= burstN) burst = null;
        }

        void Capture(string name)
        {
            var cam = Boot.Cam; var prev = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            var img = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                img.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); img.Apply();
                File.WriteAllBytes(Path.Combine(Dir, name + ".png"), img.EncodeToPNG());
            }
            finally { cam.targetTexture = null; RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); Destroy(img); }
        }

        // 안쪽 코루틴 예외가 바깥을 영원히 멈추지 않게, 실제 시간 10분이 넘으면 종료
        void Update() { if (Time.realtimeSinceStartup > 900) { Debug.LogError("QA watchdog: timeout"); Application.Quit(); } }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        // 시나리오: 비트 순서대로 보여 주기. 각 단계는 실패해도 다음으로 (로그만)
        IEnumerator Run(Game g)
        {
            var steps = QaScript.Steps(g);
            foreach (var (id, step) in steps)
            {
                if (Only != null && Array.IndexOf(Only.Split(','), id) < 0) continue;
                Debug.Log("QA step " + id);
                // 중첩 코루틴을 직접 펼쳐 돌린다 → 어느 깊이에서 예외가 나도 여기서 잡힌다
                var stack = new Stack<IEnumerator>(); stack.Push(step); bool ok = true;
                while (stack.Count > 0)
                {
                    object cur; var it = stack.Peek();
                    try { if (!it.MoveNext()) { stack.Pop(); continue; } cur = it.Current; }
                    catch (Exception e) { Debug.LogError("QA step " + id + " failed: " + e); ok = false; break; }
                    if (cur is IEnumerator sub) { stack.Push(sub); continue; }
                    yield return cur;
                }
                if (!ok) Shot(id + "_FAIL");
            }
            yield return Frames(10);
            Debug.Log("QA done");
            Application.Quit();
        }
    }
}
