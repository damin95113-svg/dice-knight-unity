// 바닥 바위 타일 굽기용 (StoneTiles.cs, Claude 2026-12-19). Built-in 파이프라인, 로드 때 한 번 몇 장만 그린다: 성능 예산 무관, 변형 없음.
// _DkMode 0: 툰 색 + 깊이(a), 1: 뷰 공간 법선 + 깊이(a). 띠 4단(.42/.62/.8)이 툰 밝기 계단.
Shader "Hidden/DiceKnight/StoneBake"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            ZWrite On ZTest LEqual Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _DkLight, _DkAmb; float _DkMode, _DkNear, _DkFar;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 vn : TEXCOORD1; float z : TEXCOORD2; float4 col : COLOR; };
            v2f vert(appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.wn = UnityObjectToWorldNormal(v.normal);
                o.vn = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal); o.z = -UnityObjectToViewPos(v.vertex).z; o.col = v.color; return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float dep = saturate(1 - (i.z - _DkNear) / (_DkFar - _DkNear));
                if (_DkMode > .5) return float4(normalize(i.vn) * .5 + .5, dep);
                float nl = dot(normalize(i.wn), normalize(_DkLight.xyz)) * .5 + .5;
                float band = nl < .42 ? .18 : nl < .62 ? .37 : nl < .8 ? .7 : 1.0;
                return float4(i.col.rgb * (band * _DkLight.w + _DkAmb.rgb), dep);
            }
            ENDCG
        }
    }
}
