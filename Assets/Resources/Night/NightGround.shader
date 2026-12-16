// A quad over the board, above the ground and below everything that moves.
// _Air 0: multiplies the ground by sky + lights (2x multiply, half is neutral). _Air 1: adds haze and light in the air.
Shader "Hidden/Granny/NightGround"
{
    Properties
    {
        _Air ("Air", Float) = 0
        _Src ("Src", Float) = 2
        _Dst ("Dst", Float) = 3
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Blend [_Src] [_Dst]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "NightCommon.cginc"
            float _Air;
            float4 _NightShadowTint, _NightHaze;
            struct v2f { float4 pos : SV_POSITION; float2 world : TEXCOORD0; };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.world = mul(unity_ObjectToWorld, vertex).xy;
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float sky;
                float3 light = NightLights(i.world, sky);
                float3 ground = lerp(_NightGroundW.rgb, _NightGroundE.rgb, NightSide(i.world));
                ground = ground * lerp(_NightShadowTint.rgb, float3(1.0, 1.0, 1.0), sky) + light;
                float3 air = light * 0.2 + _NightHaze.rgb;
                return float4(lerp(ground * 0.5, air, _Air), 1.0);
            }
            ENDCG
        }
    }
}
