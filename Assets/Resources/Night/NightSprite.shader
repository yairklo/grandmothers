// Small night art from one generated atlas: lamps, moon, glitter, halos, insects. uv.z 1 = adds light, 0 = covers.
Shader "Hidden/Granny/NightSprite"
{
    Properties { _MainTex ("Atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float4 uv : TEXCOORD0; float4 tint : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float4 tint : TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(float4(v.vertex.xyz, 1.0));
                o.uv = v.uv;
                o.tint = v.tint;
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float4 t = tex2D(_MainTex, i.uv.xy) * i.tint;
                return float4(t.rgb * t.a, t.a * (1.0 - i.uv.z));
            }
            ENDCG
        }
    }
}
