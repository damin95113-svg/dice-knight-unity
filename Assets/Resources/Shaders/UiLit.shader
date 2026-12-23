// UI 틀 아틀라스용 조명 (사용자 2026-12-22, 시안 B): 텍스처 밝기를 도트 단위 계단 높이로 읽어 노말을 만들고,
// UI는 기본 62% 밝기, 마우스 주변 따뜻한 점광원이 비춘 곳의 베벨이 살아난다. 반짝임·일렁임 없음. Built-in·WebGL2 공용
Shader "DK/UiLit"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float4 _DkMouse;   // xy 마우스 월드 좌표, z 켜짐 0..1
            float4 _DkLight;   // x 반경(u), y 세기, z 기본 밝기, w 광원 높이(u)
            float4 _DkGem, _DkGemCol;   // 카드 보석 광원 (렌더러별 MaterialPropertyBlock, Btn.gemLit): xy 월드 좌표, z 세기(0 = 끔), w 반경 / rgb 빛 색
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 wp : TEXCOORD1; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = v.uv; o.wp = mul(unity_ObjectToWorld, v.vertex).xy; return o; }
            float H (float2 uv) { fixed4 t = tex2Dlod(_MainTex, float4(uv, 0, 0)); return floor(dot(t.rgb, float3(.299, .587, .114)) * 5 + .5) * .2 * t.a; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float2 d = _DkMouse.xy - i.wp;
                float att = saturate(1 - length(d) / _DkLight.x); att *= att * _DkMouse.z;
                float base = lerp(.85, _DkLight.z, _DkMouse.z);   // 마우스가 없으면(터치·화면 밖) 조금 밝게
                float dif = 0, gdif = 0;
                float2 gd = _DkGem.xy - i.wp; float gatt = _DkGem.z > 0 ? saturate(1 - length(gd) / _DkGem.w) : 0; gatt *= gatt * _DkGem.z;
                [branch] if (att > 0 || gatt > 0)   // 노말(텍스처 8번 읽기)은 빛이 닿는 픽셀만. 반경 밖·터치 화면은 1번 읽고 끝 (결과는 같다: att = 0 이면 원래도 base 만 곱했다)
                {
                    float2 ts = _MainTex_TexelSize.xy; float2 uv = (floor(i.uv / ts) + .5) * ts;   // 도트 한 칸에 노말 하나 (블러 없음)
                    float tl = H(uv + ts * float2(-1, 1)), t = H(uv + ts * float2(0, 1)), tr = H(uv + ts * float2(1, 1));
                    float l = H(uv + ts * float2(-1, 0)), r = H(uv + ts * float2(1, 0));
                    float bl = H(uv + ts * float2(-1, -1)), b = H(uv + ts * float2(0, -1)), br = H(uv + ts * float2(1, -1));
                    float gx = ((tr + 2 * r + br) - (tl + 2 * l + bl)) / 8, gy = ((tl + 2 * t + tr) - (bl + 2 * b + br)) / 8;
                    float3 n = normalize(float3(-gx * 3, -gy * 3, 1));
                    float3 L = float3(d, _DkLight.w);
                    dif = saturate(dot(n, L) / length(L));
                    float3 G = float3(gd, .45); gdif = saturate(dot(n, G) / length(G));   // 보석은 틀 바로 위 낮은 높이: 요철 옆면이 살아난다
                }
                c.rgb *= base + dif * att * _DkLight.y * 1.6 * float3(1, .72, .5) + gdif * gatt * _DkGemCol.rgb;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
