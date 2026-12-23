// 몬스터 몸·컷신 인물의 사건 림 라이트 (그래픽 업그레이드 2026-12-22, design/gfx-upgrade-plan.md P2).
// 광원 0개면 Sprites/Default와 같은 색 (더하기만, 기본 밝기 항 없음). 노말은 UiLit처럼 도트 한 칸에 하나:
// 높이 = 알파 실루엣(주) + 5단 밝기(약하게). 광원 4개는 Lighting.cs가 _DkLPos/_DkLCol 전역 배열로 넣는다. Built-in·WebGL2 공용.
Shader "DK/SpriteLit"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} _Flat ("Flat rim", Float) = .2 }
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
            sampler2D _MainTex; float4 _MainTex_TexelSize; float _Flat;
            float4 _DkLPos[4];   // xy 월드, z 광원 높이(u), w 반경(u)
            float4 _DkLCol[4];   // rgb 색 × 세기 (0이면 꺼짐)
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 wp : TEXCOORD1; float2 sx : TEXCOORD2; };
            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = v.uv; o.wp = mul(unity_ObjectToWorld, v.vertex).xy;
                o.sx = sign(float2(unity_ObjectToWorld._m00, unity_ObjectToWorld._m11));   // 좌우 뒤집힌 스프라이트도 노말 방향이 맞게
                return o;
            }
            float H (float2 uv) { fixed4 t = tex2Dlod(_MainTex, float4(uv, 0, 0)); return t.a * (.7 + .3 * floor(dot(t.rgb, float3(.299, .587, .114)) * 5 + .5) * .2); }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv); fixed4 c = tex * i.color;
                float3 sum = 0;
                [unroll] for (int k = 0; k < 4; k++) sum += _DkLCol[k].rgb;
                [branch] if (dot(sum, 1) > .001)   // 광원이 없으면 여기서 끝 (1번 읽기). 안에 tex2D 가 있으면 컴파일러가 분기를 펴 버릴 수 있어 H 는 tex2Dlod + [branch] (밉 없는 텍스처라 같은 값)
                {
                    float2 ts = _MainTex_TexelSize.xy; float2 uv = (floor(i.uv / ts) + .5) * ts;
                    float gx = H(uv + float2(ts.x, 0)) - H(uv - float2(ts.x, 0)), gy = H(uv + float2(0, ts.y)) - H(uv - float2(0, ts.y));
                    float3 n = normalize(float3(-gx * 1.5 * i.sx.x, -gy * 1.5 * i.sx.y, 1));
                    float rim = .25 + 3.2 * (1 - n.z);   // 안쪽은 옅은 채움, 윤곽은 또렷하게
                    float3 lit = 0;
                    [unroll] for (int j = 0; j < 4; j++)
                    {
                        float2 d = _DkLPos[j].xy - i.wp; float3 L = float3(d, _DkLPos[j].z);
                        float dif = saturate(dot(n, L) / max(length(L), 1e-4));
                        float att = saturate(1 - length(d) / _DkLPos[j].w);   // 선형: 옆 레인까지 닿게
                        lit += _DkLCol[j].rgb * dif * att;
                    }
                    c.rgb += tex.rgb * lit * rim * 1.4 * i.color.a + lit * rim * _Flat * i.color.a;   // 알베도 곱 + 아주 약한 색 얹기 (어두운 그림도 빛을 받게)
                }
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
