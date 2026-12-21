Shader "Hidden/GDK/AssetIntelligence/PreviewCopy"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _AlphaTex ("Split alpha", 2D) = "white" {} _UseAlphaTex ("Use split alpha", Float) = 0 }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _AlphaTex;
            float _UseAlphaTex;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
            fixed4 frag(v2f i) : SV_Target {
                fixed4 c = tex2D(_MainTex, i.uv);
                c.a = lerp(c.a, tex2D(_AlphaTex, i.uv).r, _UseAlphaTex);
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
