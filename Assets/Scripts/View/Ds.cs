// UI 디자인 스케일 (사용자 2026-12-23): 픽셀 격자 · 글자 단계 · 여백 단계 · 역할별 상자 크기. 1유닛 = 1080p 100px.
// 새 UI 값은 여기 것만 쓴다. 통짜 아틀라스 그림은 PPU 50 (그림 1칸 = .02u = 2px)이라 모든 자리·크기는 .02 (되도록 .04) 배수.
using UnityEngine;

namespace DiceKnight
{
    public static class Ds
    {
        // ── 픽셀 격자 ──
        public const float Px = .02f;   // 그림 1칸 = 화면 2px
        public static float Snap(float v) => Mathf.Round(v / Px) * Px;
        public static Vector2 Snap(Vector2 v) => new Vector2(Snap(v.x), Snap(v.y));
        // 가운데 기준 그림의 중심: 그림 칸 수가 홀수인 축은 .01 홀수 자리에 둬야 가장자리가 2px 격자에 선다 (예: start_btn 140x45 → y는 .x1/.x3…)
        public static float Mid(float v, int artPx) => artPx % 2 == 0 ? Snap(v) : Mathf.Floor(v / Px) * Px + Px / 2;
        public static Vector2 Mid(Vector2 c, Vector2 size) => new Vector2(Mid(c.x, Mathf.RoundToInt(size.x * 50)), Mid(c.y, Mathf.RoundToInt(size.y * 50)));

        // ── 글자 단계 (물마루 12px 격자, 값 = 1080p 에서 찍히는 글자 높이 유닛 → Ui.TextW/Wrap 너비가 실제와 같다). 1 : 1.5 : 2 ──
        public const float T12 = .12f;   // 키 표시([R]·[E])처럼 24가 안 들어가는 자리만
        public const float T24 = .24f;   // 작은 글자·본문
        public const float T36 = .36f;   // 중간·제목
        public const float T48 = .48f;   // 큰 글자 (물마루로 찍히는 가장 큰 값, .5부터는 검은고딕)
        // 검은고딕 표제 (Gfx.DisplayMin 이상): 48 · 72 · 96px
        public const float D48 = .5f, D72 = .75f, D96 = 1f;
        // 핵심 버튼 글자(출정·턴 종료·모험 시작)는 T36 + Gfx.Display → 검은고딕 36px

        // ── 여백 단계 (황금비 근사 4·8·12·20·32·52·84px). 묶음 안 < 묶음 사이, 판 안쪽 여백은 좌우·상하 같게 ──
        public const float S4 = .04f, S8 = .08f, S12 = .12f, S20 = .2f, S32 = .32f, S52 = .52f, S84 = .84f;
        public const float Line24 = .32f, Line36 = .48f;   // 줄 간격 = 글자 + 8 / + 12

        // ── 역할별 상자 = 아틀라스 그림 크기 (그림 칸 / 50). 판정·글자 자리가 그림과 같다 ──
        public static readonly Vector2 BtnGold = new Vector2(2.8f, .9f);      // start_btn: 확인·진행 (모험 시작·떠나기·돌아가기)
        public static readonly Vector3 GoldLabel = new Vector3(0, .06f, 0), WoodLabel = new Vector3(0, .02f, 0);   // 글자 자리 = 그림의 평평한 면 가운데 (금 면은 그림 중심보다 3칸 위, 나무 면은 1칸 위)
        public static readonly Vector2 BtnWood = new Vector2(3.1f, 1.02f);    // shop_carve_btn: 보조 (리롤·새기기·일시정지 메뉴)
        public static readonly Vector2 BtnWoodS = new Vector2(2.44f, .8f);    // shop_carve_btn_s
        public static readonly Vector2 BtnClose = new Vector2(1.84f, .66f);   // shop_close_btn
        public static readonly Vector2 ChipL = new Vector2(3.3f, .7f), ChipS = new Vector2(1.52f, .7f);   // chip_l · chip_s2
        // 큰 창(ov_big_panel) 안쪽 면, 창 중심 기준: 좌우 ±5.38, 위 3.8 (제목판 아래는 3.28), 아래 -3.86 (가운데 장식 위는 -3.72). 제목판 글자 +4.26, 닫기 버튼은 오른쪽 위 틀 위
        public const float BigTitleY = 4.26f, BigL = -5.38f, BigR = 5.38f, BigTop = 3.8f, BigBot = -3.86f;
        // 큰 창 내용 영역: 안쪽 면에서 20px 들여서, 위는 제목판 장식 아래 8px, 아래는 가운데 장식 위. 스크롤 막대는 오른쪽 안쪽 면에서 8px
        public const float WinL = BigL + S20, WinR = BigR - S20, WinTop = 3.2f, WinBot = -3.66f, WinBarX = BigR - S12;
        public static readonly Vector2 BigClose = new Vector2(4.08f, 4.27f);   // 닫기: 제목판과 오른쪽 모서리 사이 틀 위, 제목 글자와 같은 높이
        public static readonly Vector2 BigPanel = new Vector2(11.88f, 9.28f), Dialog = new Vector2(6.98f, 4.8f), PauseMenu = new Vector2(5.24f, 4.14f);
    }
}
