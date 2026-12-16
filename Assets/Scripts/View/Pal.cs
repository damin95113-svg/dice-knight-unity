// 고정 팔레트 14색: design/art-bible.md §2. 이 밖의 색은 몬스터 스프라이트 내부와 파생 규칙(혼합)으로만.
using UnityEngine;

namespace DiceKnight
{
    public static class Pal
    {
        public static readonly Color Void = Gfx.Hex(0x15111f);   // = Abyss, 카메라 배경
        public static readonly Color Bg = Gfx.Hex(0x15111f), Abyss = Gfx.Hex(0x15111f); // 화면 배경
        public static readonly Color Lane = Gfx.Hex(0x1e1830);   // 레인·타일
        public static readonly Color Panel = Gfx.Hex(0x262038);  // 패널
        public static readonly Color Line = Gfx.Hex(0x4a3f66);   // 테두리·구분선
        public static readonly Color Ink = Gfx.Hex(0xefe8ff);    // 본문 글자
        public static readonly Color Mute = Gfx.Hex(0xa79cc4);   // 보조 글자
        public static readonly Color Gold = Gfx.Hex(0xffc94a);   // 콤보·보상·강조
        public static readonly Color Red = Gfx.Hex(0xff5a4f);    // 위협·피해·공격 예고
        public static readonly Color Blue = Gfx.Hex(0x6cc4ff);   // 방어·빙결
        public static readonly Color Green = Gfx.Hex(0x6fdc8c);  // 회복·처치
        public static readonly Color Ivory = Gfx.Hex(0xf6ecd6);  // 주사위 면
        public static readonly Color Pip = Gfx.Hex(0x2a1d14);    // 주사위 눈
        public static readonly Color Violet = Gfx.Hex(0xb06bff); // 룬·저주·마법
        public static readonly Color Shadow = new Color(11 / 255f, 8 / 255f, 20 / 255f, .6f); // 하드 섀도 (0.05,-0.07) 오프셋
        public static readonly Color Btn = Gfx.Hex(0x3a2f55);    // 기본 버튼 면
        public static Color Light(Color c) => Color.Lerp(c, Ink, .25f);   // 밝은 면
        public static Color Dark(Color c) => Color.Lerp(c, Abyss, .35f);  // 어두운 면
        public static readonly Color Ember = Gfx.Hex(0xff9f43);  // 대장간 불꽃·화로
    }
}
