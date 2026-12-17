// 녹슨 탑 테마 (불씨 단계, design/gdd/ember-ascension.md). 전투 배경·층 이름표가 읽는다. 대장간의 흑화는 Hub가 직접 칠한다.
using UnityEngine;

namespace DiceKnight
{
    public static class Theme
    {
        public static bool Rusted { get; private set; }
        public static readonly Color Rust = Gfx.Hex(0xb5562e);      // 녹슨 면
        public static readonly Color Patina = Gfx.Hex(0x5fc4a0);    // 푸른 녹: 흑화한 화덕 불·강조
        public static readonly Color Soot = Gfx.Hex(0x3a3340);      // 그을린 각인 면
        public static readonly Color DarkSmith = new Color(.6f, .42f, .72f);   // 흑화한 대장장이 (도트 그림이 생기면 교체)
        public static readonly Color HubDark = Gfx.Hex(0x1b0f12);   // 흑화한 대장간 바닥
        public static void SetRusted(bool on) { Rusted = on; Backdrop.Retint(on); }
    }
}
