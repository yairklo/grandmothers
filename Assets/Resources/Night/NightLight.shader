// Draws the light map: pass 0 shadows (alpha), pass 1 lights (colour). Vertices are world positions.
Shader "Hidden/Granny/NightLight"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"
        struct appdata { float4 vertex : POSITION; float4 local : TEXCOORD0; float4 tint : TEXCOORD1; };
        struct v2f { float4 pos : SV_POSITION; float4 local : TEXCOORD0; float4 tint : TEXCOORD1; };

        v2f vert(appdata v)
        {
            v2f o;
            o.pos = float4(v.vertex.x / 48.0, v.vertex.y / 27.0, 0.5, 1.0);
            #if UNITY_UV_STARTS_AT_TOP
            o.pos.y = -o.pos.y;
            #endif
            o.local = v.local;
            o.tint = v.tint;
            return o;
        }
        ENDCG

        Pass
        {
            Blend Zero One, Zero SrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // local: distance along and across. tint: x = length (0 = box), y = radius or half width, z = half height, w = strength
            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.local.xy;
                float k;
                if (i.tint.x > 0.0)
                {
                    float d = length(float2(p.x - clamp(p.x, 0.0, i.tint.x), p.y));
                    k = 1.0 - smoothstep(i.tint.y - 0.35, i.tint.y + 0.35, d);
                }
                else
                {
                    float2 a = abs(p);
                    k = (1.0 - smoothstep(i.tint.y - 0.5, i.tint.y + 0.5, a.x)) * (1.0 - smoothstep(i.tint.z - 0.5, i.tint.z + 0.5, a.y));
                }
                return float4(0.0, 0.0, 0.0, 1.0 - k * i.tint.w);
            }
            ENDCG
        }

        Pass
        {
            Blend One One, Zero One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // local.z = shape. 0: ellipse, xy in -1..1. 1: headlights, x across in units, y along 0..1. 2: river, x across in units.
            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.local.xy;
                float3 c = i.tint.rgb;
                if (i.local.z < 0.5)
                {
                    float f = saturate(1.0 - dot(p, p));
                    c *= f * f;
                }
                else if (i.local.z < 1.5)
                {
                    float u = saturate(p.y + 0.018 * p.x * p.x * p.y); // a rounded far end
                    float off = 1.35 * (1.0 - 0.75 * u);
                    float wide = 0.5 + 2.3 * pow(u + 0.0001, 0.8);
                    float a = (p.x - off) / wide, b = (p.x + off) / wide;
                    float f = min(saturate(1.0 - a * a) + saturate(1.0 - b * b), 1.25);
                    f *= pow(1.0001 - u, 1.35) * smoothstep(0.0, 0.03, u);
                    // Hot first metres: they show which way the car drives.
                    float hot = pow(saturate(1.0 - u * 3.43) + 0.0001, 1.5);
                    c = (c + float3(1.1, 0.78, 0.22) * hot * i.tint.w) * f;
                }
                else c *= 1.0 - smoothstep(3.2, 4.2, abs(p.x));
                return float4(c * 0.5, 0.0);
            }
            ENDCG
        }
    }
}
