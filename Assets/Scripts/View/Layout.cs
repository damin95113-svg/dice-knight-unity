// 화면 배치 상수 (유닛, 화면 19.2 x 10.8, 원점 중앙, 1유닛=100px). 값의 출처: design/ui-structure.md §2. coordinator 소유.
using UnityEngine;

namespace DiceKnight
{
    public static class Layout
    {
        // §2.1 상단 바
        public static readonly Vector2 TopBarSize = new Vector2(19.2f, .8f);
        public static readonly Vector2 FloorChip = new Vector2(-7.7f, 5.0f), TurnChip = new Vector2(-5.3f, 5.0f), ScrapChip = new Vector2(-3.6f, 5.0f);
        public static readonly Vector2 ReinfQueue = new Vector2(0, 5.0f), ReinfQueueSize = new Vector2(5.0f, .64f);
        public static readonly Vector2 PhaseRibbon = new Vector2(4.4f, 5.0f), PhaseRibbonSize = new Vector2(3.6f, .56f), BagBtn = new Vector2(6.9f, 5.0f);
        public static readonly Vector2 SoundBtn = new Vector2(7.6f, 5.0f), HelpBtn = new Vector2(8.3f, 5.0f), CodexBtn = new Vector2(9.0f, 5.0f);
        public const float ChipH = .56f;

        // §2.2 보드: 레인 pitch 1.62, 앞줄(행 0)이 아래, 행 r 중심 y = -0.55 + 1.38r
        public const float LanePitch = 1.62f, Tile = 1.3f, RowStep = 1.38f;
        // 타일 줄을 공격칸에서 띄운다 (사용자 2026-12-19, 예전 -.55 고정). 3줄 층은 크게, 4줄 층은 맨 뒷줄이 위 바(아래끝 4.6)에 안 닿을 만큼. BoardView.Build가 정한다
        public static float FrontY = -.35f;
        public static float FrontYFor(int rows) => rows <= 3 ? .05f : -.27f;
        public static float LaneX(int c, int cols) => (c - (cols - 1) / 2f) * LanePitch;
        public static Vector3 TilePos(int c, int row, int cols) => new Vector3(LaneX(c, cols), FrontY + row * RowStep, 0);
        public const float MonSize = 1.0f, BossSize = 1.25f, MonBackScale = .62f;
        public const float SlotY = -1.95f; public static readonly Vector2 SlotSize = new Vector2(1.4f, 1.25f);
        public const float SlotGridY = -2.12f, SlotGridStep = .45f, SlotDie = .42f;   // 칸 안 2x2 주사위 격자 (좌상→우상→좌하→우하)
        public const float ProjChipY = -1.52f;                                        // 예상 피해 칩 (레인 x - 0.2)
        public const float DangerY = -1.6f; public static readonly Vector2 DangerSize = new Vector2(1.5f, 2.1f);
        public const float BadgeDX = .545f, BadgeTopY = 0f, BadgeBotY = -.85f, BadgeD = .32f, HpBarY = -1.10f;
        public const float DropStartY = 6.0f;
        // 칸 안 k번째 주사위 자리 (k 0..3)
        // shortcut: 5번째 주사위는 2x2 가운데 위에 겹쳐 놓는다 (주사위 눈 5 모양), 칸이 더 커지면 3+2 배치로
        public static Vector2 GridPos(Vector2 center, float gridY, int k) => k >= 4 ? new Vector2(center.x, gridY) : new Vector2(center.x + (k % 2 == 0 ? -1 : 1) * SlotGridStep / 2, gridY - (k / 2 == 0 ? -1 : 1) * SlotGridStep / 2);

        // 호버 카드(왼쪽, 호버 중에만) · 유물 아이콘 줄(오른쪽 세로 6칸). 보드 영역 중심(0,.95) 11.4 x 7.1. design/ui-declutter-1217.md §1
        public static readonly Vector2 InfoCard = new Vector2(-7.65f, 1.9f), InfoCardSize = new Vector2(3.7f, 4.6f);
        public static readonly Vector2 RelicPlate = new Vector2(9.0f, 2.45f), RelicPlateSize = new Vector2(.8f, 3.7f);
        public const float RelicRowH = .58f, RelicRow0Y = 3.9f, RelicIconX = 9.0f;

        // §2.5 플레이어 패널(좌하) + 방어칸
        public static readonly Vector2 PlayerPanel = new Vector2(-6.55f, -4.05f), PlayerPanelSize = new Vector2(5.7f, 2.5f);
        public static readonly Vector2 Portrait = new Vector2(-8.6f, -3.85f); public const float PortraitSize = 1.3f;
        public static readonly Vector2 NameHp = new Vector2(-7.7f, -3.15f);
        public static readonly Vector2 HpBar = new Vector2(-6.55f, -3.55f), HpBarSize = new Vector2(2.3f, .3f);
        public static readonly Vector2 BlockChip = new Vector2(-7.25f, -4.15f), IncomingChip = new Vector2(-6.0f, -4.15f), CurseChip = new Vector2(-6.6f, -4.8f);
        public static readonly Vector2 DefSlot = new Vector2(-4.55f, -3.75f), DefSlotSize = new Vector2(1.5f, 1.5f);
        public const float DefGridY = -3.75f;

        // §2.6 주사위 트레이
        public static readonly Vector2 Tray = new Vector2(0, -4.05f), TraySize = new Vector2(6.6f, 2.4f);
        public const float DieSize = .85f;

        // §2.7 행동 버튼
        public static readonly Vector2 RerollBtn = new Vector2(5.2f, -3.5f), FreezeBtn = new Vector2(5.2f, -4.6f), BtnSize = new Vector2(2.6f, .95f);
        public static readonly Vector2 Gauge = new Vector2(5.2f, -2.8f), GaugeSize = new Vector2(2.6f, .36f), LuckChip = new Vector2(7.0f, -2.8f);   // 던지기 게이지(버튼 위) · 행운
        public static readonly Vector2 EndBtn = new Vector2(8.0f, -4.05f), EndBtnSize = new Vector2(2.4f, 2.05f);

        // §2.8 오버레이
        public static readonly Color Dim = new Color(11 / 255f, 8 / 255f, 20 / 255f, .85f);
        public static readonly Vector2 RewardCardSize = new Vector2(2.8f, 4.3f); public const float RewardPitch = 3.2f, RewardTitleY = 3.2f;
        public static readonly Vector2 BigPanelSize = new Vector2(12f, 9f);

        // §2.9 허브(대장간)
        public static readonly Vector2 HubBlacksmith = new Vector2(-6.6f, -.6f), HubBubble = new Vector2(-6.4f, 2.9f), HubAnvil = new Vector2(-4.3f, -2.2f), HubForgeLight = new Vector2(-8.4f, .5f);
        public static readonly float[] HubShelfX = { -1.6f, 0, 1.6f }; public const float HubShelfY = 3.4f;
        public static readonly Vector2 HubSummary = new Vector2(0, -2.5f), HubActBtn = new Vector2(0, -3.4f), HubActBtnSize = new Vector2(3.4f, .95f);
        public static readonly Vector2 HubEngraveList = new Vector2(6.6f, 1.6f), HubComboTable = new Vector2(6.6f, -1.5f);
        public static readonly float[] HubCharX = { -8.82f, -7.91f, -7.0f, -6.09f, -5.18f, -4.27f }; public const float HubCharY = -3.8f;   // 돌 틀 안쪽(.09u)에 들어가게
        // 면 전개도 (십자): 면 번호(1~6) → 위치
        public static Vector2 NetFace(int face) => face switch { 1 => new Vector2(-2.1f, .2f), 2 => new Vector2(-.7f, .2f), 6 => new Vector2(.7f, .2f), 5 => new Vector2(2.1f, .2f), 3 => new Vector2(-.7f, 1.6f), _ => new Vector2(-.7f, -1.2f) };
        public const float NetFaceSize = 1.3f;

        // z (작을수록 카메라 쪽). 3D 주사위 앞에 보여야 하는 건 z < -1.6
        public const float ZBack = 10, ZBoard = 0, ZMon = -.1f, ZDice = -1.2f, ZDrag = -3, ZPop = -4, ZOverlay = -6, ZTut = -8;
    }
}
