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
        public static readonly Vector2 BtnWood = new Vector2(3.1f, 1.02f);    // shop_carve_btn: 보조 (리롤·새기기·일시정지 메뉴)
        public static readonly Vector2 BtnWoodS = new Vector2(2.44f, .8f);    // shop_carve_btn_s
        public static readonly Vector2 BtnClose = new Vector2(1.84f, .66f);   // shop_close_btn
        public static readonly Vector2 ChipL = new Vector2(3.3f, .7f), ChipS = new Vector2(1.52f, .7f);   // chip_l · chip_s2
        // 큰 창(ov_big_panel) 안쪽 면, 창 중심 기준: 좌우 ±5.38, 위 3.8 (제목판 아래는 3.28), 아래 -3.86 (가운데 장식 위는 -3.72). 제목판 글자는 BigTitle, 닫기 버튼은 오른쪽 위 틀 위
        public const float BigL = -5.38f, BigR = 5.38f, BigTop = 3.8f, BigBot = -3.86f;
        // 큰 창 내용 영역: 안쪽 면에서 20px 들여서, 위는 제목판 장식 아래 8px, 아래는 가운데 장식 위. 스크롤 막대는 오른쪽 안쪽 면에서 8px
        public const float WinL = BigL + S20, WinR = BigR - S20, WinTop = 3.2f, WinBot = -3.66f, WinBarX = BigR - S12;
        public static readonly Vector2 BigClose = new Vector2(4.08f, 4.27f);   // 닫기: 제목판과 오른쪽 모서리 사이 틀 위, 제목 글자와 같은 높이
        public static readonly Vector2 BigPanel = new Vector2(11.88f, 9.28f), Dialog = new Vector2(6.98f, 4.8f), PauseMenu = new Vector2(5.24f, 4.14f);

        // ── 글자 자리 = 그림의 평평한 면 가운데 (사용자 2026-12-23 "가운데 정렬"). 값 = 그림 중심 → 면 중심 (유닛), 글자는 여기에 Ink 보정을 더해 놓는다 ──
        // Face(그림 폭, 높이, 면 x0, y0, x1, y1): PNG에서 잰 면 사각형 (그림 칸, 왼쪽 위 원점, 양끝 포함). 면 = 가운데 열·가운데 줄을 지나는 같은 색 띠 (위 하이라이트 줄·아래 그늘 줄·양옆 장식은 뺀다)
        static Vector3 Face(int w, int h, int x0, int y0, int x1, int y1) => new Vector3((x0 + x1 + 1 - w) * Px / 2, (h - y0 - y1 - 1) * Px / 2, 0);
        // 크림 제목판
        public static readonly Vector3 PauseTitle = Face(262, 207, 74, 8, 186, 22), DialogTitle = Face(349, 240, 115, 9, 228, 22), BigTitle = Face(594, 464, 169, 12, 426, 30);   // ov_pause_menu · ov_dialog · ov_big_panel
        public static readonly Vector3 ForgeTitle = Face(940, 379, 59, 10, 215, 29), HubCharTab = Face(294, 164, 93, 8, 205, 20), HubName = Face(168, 52, 13, 9, 152, 24);   // shop_forge_panel · hub_char_panel · hub_name_plate
        public static readonly Vector3 NameTab = Face(293, 144, 96, 7, 196, 19), TrayTab = Face(357, 147, 125, 6, 230, 18), StageTitle = Face(271, 41, 20, 9, 251, 28);   // player_panel 이름판 · dice_tray 탭 · title_plate
        // 버튼·칩 면
        public static readonly Vector3 GoldLabel = Face(140, 45, 7, 7, 132, 32), EndFace = Face(138, 125, 21, 44, 115, 78), FreezeFace = Face(140, 45, 8, 7, 131, 33);   // start_btn 금 면 252x52px · end_turn_btn 금 면 190x70px · freeze_btn
        public static readonly Vector3 WoodLabel = Face(122, 40, 9, 8, 111, 29), CloseLabel = Face(92, 33, 11, 4, 81, 26);   // shop_carve_btn_s · shop_close_btn
        public static readonly Vector3 ChipLFace = Face(165, 35, 7, 7, 157, 26), ChipS1Face = Face(66, 35, 7, 7, 58, 26), ChipS2Face = Face(76, 35, 7, 7, 68, 27), ChipSafeFace = Face(66, 35, 6, 8, 59, 27), ChipBlockFace = Face(67, 35, 7, 8, 59, 27);
        // 글자 잉크 보정 (1080p 캡처로 잼): 가운데 기준 TextMesh의 잉크 중심은 기준점보다 물마루가 글자 반 칸(24 → 1px, 36 → 1.5px) 왼쪽 위, 검은고딕 36은 3px 위
        public static Vector3 Ink(float size) { float p = Mathf.Floor(size / T24 + .51f) * .01f; return new Vector3(p, -p, 0); }
        public static readonly Vector3 InkD36 = new Vector3(0, -.03f, 0);
        public static Vector3 At(Vector3 face, float size) => face + Ink(size);   // 물마루 글자를 면 가운데에
        // 턴 종료·출정 (end_turn_btn 금 면): 한 줄이면 면 가운데, 두 줄(36 · 8 · 24)이면 묶음이 가운데 오게 위·아래로. [E]는 12px로 면 오른쪽 위 구석 (면 가장자리에서 8px, MiddleLeft)
        public static readonly Vector3 EndOne = EndFace + InkD36, EndTwoTitle = EndOne + new Vector3(0, .15f, 0), EndTwoHint = EndFace + new Vector3(.01f, -.18f, 0), EndKey = new Vector3(.69f, .23f, 0);
    }
}
