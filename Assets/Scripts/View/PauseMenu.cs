// 런 중 Esc 메뉴: 계속 · 다시 시작 · 메인화면. Esc를 한 번 더 누르면 닫힌다. Game.Update가 연다.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays
    {
        public static bool Paused;   // 런 타이머가 멈춘다
        // done(0) 계속, done(1) 다시 시작, done(2) 메인화면
        public IEnumerator Pause(Action<int> done)
        {
            active++; Paused = true; var root = NewRoot("pause"); const int B = 150; int pick = -1;
            Ui.Rect(root, new Vector2(20, 12), Layout.Dim, B);
            Ui.ArtBox(Ui.MakeBox(root, new Vector2(4.6f, 4.4f), Pal.Panel, Pal.Line, B + 1), "ov_pause_menu");
            Gfx.TextS(root, "일시 정지", .34f, Pal.Pip, B + 5, new Vector3(0, 1.72f, 0));   // 그림 위 크림 판
            var btns = new List<Btn>(); string[] L = { "계속 [Esc]", "다시 시작", "메인화면" };
            for (int i = 0; i < 3; i++)
            {
                int ii = i; var b = new Btn(root, new Vector2(0, .6f - i * 1.05f), new Vector2(3.4f, .85f), Pal.Btn, Pal.Line, B + 5, "pause" + i);
                Ui.ArtBox(b.box, "shop_carve_btn"); b.Label(L[i], .3f, Pal.Ink, default); b.click = () => { if (pick < 0) pick = ii; }; btns.Add(b);
            }
            yield return null;
            while (pick < 0)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) { Ui.Snd("ui_click"); pick = 0; break; }
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); foreach (var b in btns) b.Tick(m, true, dt); yield return null;
            }
            Destroy(root.gameObject); active--; Paused = false; done(pick);
        }
    }
}
