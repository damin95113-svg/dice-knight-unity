// 화면 배치 상수 (유닛, 화면 19.2 x 10.8, 원점 중앙, 1유닛=100px). 값의 출처: design/ui-structure.md §2. coordinator 소유.
using UnityEngine;

namespace DiceKnight
{
    public static class Layout
    {
        // §2.1 상단 바
        public static readonly Vector2 TopBarSize = new Vector2(19.2f, .8f);
        // 2026-12-22 통짜 아틀라스(Art/ui/atlas/atlas.json) 그림 자리에 맞춤: 그림 상자 중심. 글자는 그림의 안쪽 면(content) 안에 들어가게
        public static readonly Vector2 FloorChip = new Vector2(-7.65f, 4.97f), TurnChip = new Vector2(-5.18f, 4.97f), ScrapChip = new Vector2(-3.6f, 4.97f);
        public static readonly Vector2 FloorChipSize = new Vector2(3.3f, .7f), TurnChipSize = new Vector2(1.32f, .7f), ScrapChipSize = new Vector2(1.52f, .7f);
        public static readonly Vector2 ReinfQueue = new Vector2(0, 5.03f), ReinfQueueSize = new Vector2(4.4f, .42f);   // 제목판 안쪽 면
        public static readonly Vector2 PhaseRibbon = new Vector2(4.58f, 5.03f), PhaseRibbonSize = new Vector2(2.72f, .3f), BagBtn = new Vector2(7.06f, 4.97f), SpeedBtn = new Vector2(6.42f, 4.97f);   // 리본 안쪽 면
        public static readonly Vector2 SoundBtn = new Vector2(7.72f, 4.97f), HelpBtn = new Vector2(8.36f, 4.97f), CodexBtn = new Vector2(9.0f, 4.97f);
        public const float ChipH = .56f;

        // §2.2 보드: 레인 pitch 1.62, 앞줄(행 0)이 아래, 행 r 중심 y = -0.55 + 1.38r
        public const float LanePitch = 1.62f, Tile = 1.3f, RowStep = 1.38f;
        // 타일 줄을 공격칸에서 띄운다 (사용자 2026-12-19, 예전 -.55 고정). 3줄 층은 크게, 4줄 층은 맨 뒷줄이 위 바(아래끝 4.6)에 안 닿을 만큼. BoardView.Build가 정한다
        public static float FrontY = -.35f;
        public static float FrontYFor(int rows) => rows <= 3 ? .05f : -.27f;
        public static float LaneX(int c, int cols) => (c - (cols - 1) / 2f) * LanePitch;
        public static Vector3 TilePos(int c, int row, int cols) => new Vector3(LaneX(c, cols), FrontY + row * RowStep, 0);
        public const float MonSize = 1.0f, BossSize = 1.25f, MonBackScale = .62f;
        public const float SlotY = -1.87f; public static readonly Vector2 SlotSize = new Vector2(1.42f, 1.3f);   // 아래 줄 그림 탭에 안 닿게 .08 올림
        public const float SlotGridY = -1.87f, SlotGridStep = .45f, SlotDie = .42f;   // 칸 안 2x2 주사위 격자 (좌상→우상→좌하→우하)
        public const float ProjChipY = -1.02f;   // 칸 그림 위 (틀 밖에 따로 뜨는 칩)                                        // 예상 피해 칩 (레인 x - 0.2)
        public const float DangerY = -1.52f; public static readonly Vector2 DangerSize = new Vector2(1.5f, 2.1f);
        public const float BadgeDX = .545f, BadgeTopY = 0f, BadgeBotY = -.85f, BadgeD = .32f, HpBarY = -1.10f;
        public const float DropStartY = 6.0f;
        // 칸 안 k번째 주사위 자리 (k 0..3)
        // shortcut: 5번째 주사위는 2x2 가운데 위에 겹쳐 놓는다 (주사위 눈 5 모양), 칸이 더 커지면 3+2 배치로
        public static Vector2 GridPos(Vector2 center, float gridY, int k) => k >= 4 ? new Vector2(center.x, gridY) : new Vector2(center.x + (k % 2 == 0 ? -1 : 1) * SlotGridStep / 2, gridY - (k / 2 == 0 ? -1 : 1) * SlotGridStep / 2);

        // 호버 카드(왼쪽, 호버 중에만) · 유물 아이콘 줄(오른쪽 세로 6칸). 보드 영역 중심(0,.95) 11.4 x 7.1. design/ui-declutter-1217.md §1
        public static readonly Vector2 InfoCard = new Vector2(-7.65f, 1.9f), InfoCardSize = new Vector2(3.7f, 4.6f);
        public static readonly Vector2 RelicPlate = new Vector2(8.95f, 2.37f), RelicPlateSize = new Vector2(1.1f, 4.26f);
        public const float RelicRowH = .574f, RelicRow0Y = 3.81f, RelicIconX = 8.95f;   // 유물 판 그림(relic_plate.png 55x213)의 6칸 홈 중심 (홈 y 25-43, 56-70, 83-101, 113-128, 140-157, 168-187 px). 예전 4.06/.568은 칸 사이 테두리 위였음

        // §2.5 플레이어 패널(좌하) + 방어칸
        public static readonly Vector2 PlayerPanel = new Vector2(-6.55f, -3.96f), PlayerPanelSize = new Vector2(5.86f, 2.88f);
        public static readonly Vector2 Portrait = new Vector2(-8.54f, -3.83f); public const float PortraitSize = .9f;   // 초상 홈 안쪽 면
        public static readonly Vector2 NameHp = new Vector2(-6.61f, -2.75f);   // 패널 위 크림 이름판 가운데
        public static readonly Vector2 HpBar = new Vector2(-6.38f, -3.59f), HpBarSize = new Vector2(1.92f, .22f);   // 하트 오른쪽 바 안쪽 면 (+.08: 채움 폭 = 크기 - .08)
        public static readonly Vector2 HpFrame = new Vector2(-6.56f, -3.57f);
        public static readonly Vector2 BlockChip = new Vector2(-7.21f, -4.17f), IncomingChip = new Vector2(-5.9f, -4.17f), CurseChip = new Vector2(-6.55f, -2.2f);   // 저주: 패널 위에 뜬다
        public static readonly Vector2 DefSlot = new Vector2(-4.58f, -3.79f), DefSlotSize = new Vector2(1.4f, 1.5f);
        public const float DefGridY = -3.86f;

        // §2.6 주사위 트레이
        public static readonly Vector2 Tray = new Vector2(0, -4.09f), TraySize = new Vector2(6.24f, 1.58f);   // 주사위 상자 안쪽 면
        public static readonly Vector2 TrayFrame = new Vector2(.01f, -4.01f);
        public const float DieSize = .85f;

        // §2.7 행동 버튼
        // 사용자 2026-12-23 "글씨 겹침": 다시 굴리기 글자는 버튼 그림 안에 안 들어가(홈 위 20px) 버튼 위 바깥 줄(RerollCap)로. 그 줄 32px을 내느라 게이지 +10px, 버튼 둘 -16px
        public static readonly Vector2 RerollBtn = new Vector2(5.14f, -3.8f), FreezeBtn = new Vector2(5.14f, -4.79f), BtnSize = new Vector2(2.8f, 1.0f), FreezeBtnSize = new Vector2(2.8f, .9f);
        public static readonly Vector2 Gauge = new Vector2(5.15f, -2.71f), GaugeSize = new Vector2(2.86f, .54f), LuckChip = new Vector2(5.15f, -2.2f);   // 던지기 게이지(버튼 위) · 행운
        public static readonly Vector2 RerollCap = new Vector2(5.14f, -3.14f);   // 게이지 아래 끝(-2.98)과 버튼 위 끝(-3.30) 사이 가운데: 글자 22px 위아래 5px
        public static readonly Vector2 EndBtn = new Vector2(8.02f, -3.99f), EndBtnSize = new Vector2(2.76f, 2.5f);

        // §2.8 오버레이
        public static readonly Color Dim = new Color(11 / 255f, 8 / 255f, 20 / 255f, .85f);
        public static readonly Vector2 RewardCardSize = new Vector2(2.8f, 4.3f); public const float RewardPitch = 2.8f + Ds.S52, RewardTitleY = 3.2f;   // 카드 사이 52px
        public static readonly Vector2 BigPanelSize = new Vector2(12f, 9f);

        // §2.9 허브(대장간)
        public static readonly Vector2 HubBlacksmith = new Vector2(-6.6f, -.6f), HubBubble = new Vector2(-6.4f, 2.9f), HubAnvil = new Vector2(-4.3f, -2.2f), HubForgeLight = new Vector2(-8.4f, .5f);
        public static readonly float[] HubShelfX = { -1.6f, 0, 1.6f }; public const float HubShelfY = 3.4f;
        public static readonly Vector2 HubSummary = new Vector2(0, -2.5f), HubActBtn = new Vector2(0, -3.4f), HubActBtnSize = new Vector2(3.4f, .95f);
        public static readonly Vector2 HubEngraveList = new Vector2(6.6f, 1.6f), HubComboTable = new Vector2(6.43f, -1.59f);
        public static readonly float[] HubCharX = { -8.545f, -7.745f, -6.945f, -6.145f, -5.345f, -4.545f };  public const float HubCharY = -3.8f;   // 돌 틀 안쪽(.09u)에 들어가게
        // 면 전개도 (십자): 면 번호(1~6) → 위치
        public static Vector2 NetFace(int face) => face switch { 1 => new Vector2(-2.1f, .2f), 2 => new Vector2(-.7f, .2f), 6 => new Vector2(.7f, .2f), 5 => new Vector2(2.1f, .2f), 3 => new Vector2(-.7f, 1.6f), _ => new Vector2(-.7f, -1.2f) };
        public const float NetFaceSize = 1.3f;

        // z (작을수록 카메라 쪽). 3D 주사위 앞에 보여야 하는 건 z < -1.6
        public const float ZBack = 10, ZBoard = 0, ZMon = -.1f, ZDice = -1.2f, ZDrag = -3, ZPop = -4, ZOverlay = -6, ZTut = -8;
    }
}
