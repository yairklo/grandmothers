// Sprites/Default plus the night's light: for cars, grannies, bushes, flags and the bridge rail.
Shader "Hidden/Granny/NightActor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _Mix ("Ground share, light share, car, up", Vector) = (0,0,0,0)
        _Mul ("Multiply", Vector) = (1,1,1,0)
        _Own ("Own light, share", Vector) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off Lighting Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "NightCommon.cginc"

            sampler2D _MainTex;
            float4 _Color, _RendererColor, _Flip;
            float4 _Mix, _Mul, _Own;
            float4 _NightLift, _NightGlow, _NightRim; // glow: windows, lamps, rim strength

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };

            v2f vert(appdata v)
            {
                v2f o;
                float4 p = float4(v.vertex.xy * _Flip.xy, v.vertex.z, 1.0);
                o.pos = UnityObjectToClipPos(p);
                o.world = mul(unity_ObjectToWorld, p).xy;
                o.color = v.color * _Color * _RendererColor;
                o.uv = v.uv;
                return o;
            }

            float Near(float3 c, float3 key) { return step(NightMax(abs(c - key)), 0.03); }

            float4 frag(v2f i) : SV_Target
            {
                float4 t = tex2D(_MainTex, i.uv);
                float sky;
                float3 light = NightLights(i.world, sky);
                float side = NightSide(i.world);
                float3 base = lerp(lerp(_NightActorW.rgb, _NightActorE.rgb, side), lerp(_NightGroundW.rgb, _NightGroundE.rgb, side), _Mix.x);
                base = lerp(base * _Mul.rgb + _Mul.a, _Own.rgb, _Own.a);
                float3 paint = t.rgb + NightMax(t.rgb) * _NightLift.rgb * _Mix.z;
                float3 c = min(paint * (base + light * _Mix.y), float3(1.0, 1.0, 1.0));

                // Cars: the painted windows and lamps glow by themselves, found by the art's exact colours.
                float car = _Mix.z * step(0.9, t.a);
                float window = car * Near(t.rgb, float3(0.7098, 0.8706, 1.0));
                float shine = car * step(0.97, min(t.r, min(t.g, t.b)));
                float lamp = car * Near(t.rgb, float3(0.9882, 0.9765, 0.1059));
                c = lerp(c, float3(1.0, 0.769, 0.361), window * _NightGlow.x);
                c = lerp(c, float3(1.0, 0.941, 0.745), shine * _NightGlow.x);
                // The windscreen end is the bottom of the texture, whichever way the car drives.
                c = lerp(c, i.uv.y < 0.5 ? float3(1.0, 0.98, 0.839) : float3(1.0, 0.188, 0.157), lamp * _NightGlow.y);
                // Moonlight on the outline: black with nothing up-left of it. Two texels of the 180 px art.
                float beyond = tex2D(_MainTex, i.uv + float2(-0.01111, 0.01111 * _Mix.w)).a;
                float rim = car * step(NightMax(t.rgb), 0.1) * step(beyond, 0.5);
                c = lerp(c, _NightRim.rgb, rim * _NightGlow.z);

                float a = t.a * i.color.a;
                return float4(c * i.color.rgb * a, a);
            }
            ENDCG
        }
    }
}
