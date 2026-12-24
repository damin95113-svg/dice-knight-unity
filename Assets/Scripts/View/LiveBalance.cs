// 밸런스 랩 수신기 (Core/Live.cs): 웹 페이지가 SendMessage("DKLive", "Apply", "키=값\n…") 로 표 값을 바꾼다.
// 게임은 준비되면 DKLiveReady, 1초마다 바뀐 상태(층·캐릭터·체력·턴)를 DKLiveState 로 페이지에 알린다. 일반 웹판·PC판에서는 아무도 부르지 않는다.
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace DiceKnight
{
    public class LiveBalance : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void DKLiveReady();
        [DllImport("__Internal")] static extern void DKLiveState(string s);
        [DllImport("__Internal")] static extern void DKLiveResult(string s);
#else
        static void DKLiveReady() { }
        static void DKLiveState(string s) { }
        static void DKLiveResult(string s) { }
#endif
        string last; float next;
        readonly List<string> bad = new List<string>();

        void Start() { Rules.LiveKeep = true; DKLiveReady(); }

        // 페이지가 부른다 (SendMessage). 결과 "n개|모르는키,…"
        public void Apply(string text)
        {
            bad.Clear();
            int n = Rules.LiveApply(text, bad);
            var g = Game.I;
            if (g != null && g.hud != null && n > 0) g.hud.Log("[밸런스 랩] 값 " + n + "개 반영");
            DKLiveResult(n + "|" + string.Join(",", bad));
        }

        // 페이지가 부른다: 지금 층을 고친 값으로 처음부터 ("now" = 지금 체력·충전·유물 그대로, 그 밖 = 층에 들어올 때 상태). 결과 "R|ok" 또는 "R|못 한 이유"
        public void Restart(string mode)
        {
            var g = Game.I;
            string why = g == null || g.S == null ? "게임 중이 아니에요" : g.LiveRestart(mode == "now");
            DKLiveResult("R|" + (why ?? "ok"));
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1;
            var S = Game.I != null ? Game.I.S : null;
            string s = S == null ? "hub" : (S.stage + 1) + "|" + S.ch + "|" + S.hp + "/" + S.max + "|" + S.turn;
            if (s != last) { last = s; DKLiveState(s); }
        }
    }
}
