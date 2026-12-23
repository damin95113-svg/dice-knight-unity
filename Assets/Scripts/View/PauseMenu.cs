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
            // ov_pause_menu (중심 y .01, 그림 높이가 홀수 칸). 가운데 열 안쪽 면 1.08 ~ -1.60: 버튼 테두리(그림 2~36행) 기준 장식 아래 11 · 아래 11px
            Ui.ArtBox(Ui.MakeBox(root, Ds.PauseMenu, Pal.Panel, Pal.Line, B + 1, new Vector3(0, .01f, 0)), "ov_pause_menu");
            Gfx.TextS(root, "일시 정지", Ds.T24, Pal.Pip, B + 5, new Vector3(0, .01f, 0) + Ds.At(Ds.PauseTitle, Ds.T24));   // 그림 위 크림 판
            var btns = new List<Btn>(); string[] L = { "계속 [Esc]", "다시 시작", "메인화면" };
            for (int i = 0; i < 3; i++)
            {
                int ii = i; var b = new Btn(root, new Vector2(0, .61f - i * (.8f + Ds.S8)), Ds.BtnWoodS, Pal.Btn, Pal.Line, B + 5, "pause" + i);
                Ui.ArtBox(b.box, "shop_carve_btn_s"); b.Label(L[i], Ds.T24, Pal.Ink, Ds.At(Ds.WoodLabel, Ds.T24)); b.click = () => { if (pick < 0) pick = ii; }; btns.Add(b);   // 큰 나무 버튼(1.02) 셋은 판 안쪽 면(2.68)에 안 들어간다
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
