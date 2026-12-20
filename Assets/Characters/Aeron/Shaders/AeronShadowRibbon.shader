Shader "AetherBlade/Aeron/ShadowRibbon"
{
    Properties
    {
        _TintColor ("Ink Ribbon Color", Color) = (0.015, 0.017, 0.022, 1)
        _AlphaScale ("Ribbon Opacity", Range(0.0, 1.5)) = 0.78
        _NoiseScale ("Smoke Edge Scale", Range(1.0, 20.0)) = 6.5
        _ScrollSpeed ("Flow Speed", Range(0.0, 4.0)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ShadowRibbon"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor;
                half _AlphaScale;
                half _NoiseScale;
                half _ScrollSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return half(frac(p.x * p.y));
            }

            half ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = Hash21(i);
                half b = Hash21(i + float2(1.0, 0.0));
                half c = Hash21(i + float2(0.0, 1.0));
                half d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, half(f.x)), lerp(c, d, half(f.x)), half(f.y));
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                // Feather smoothly along BOTH ends (u) AND ribbon edges (v)
                half uFade = smoothstep(0.0h, 0.22h, half(IN.uv.x)) * smoothstep(1.0h, 0.15h, half(IN.uv.x));
                half vFade = 1.0h - abs(half(IN.uv.y) * 2.0h - 1.0h);
                vFade = smoothstep(0.0h, 0.72h, vFade);

                float2 np = float2(IN.uv.x * _NoiseScale - _Time.y * _ScrollSpeed, IN.uv.y * (_NoiseScale * 0.65));
                half n = ValueNoise(np) * 0.65h + ValueNoise(np * 2.13 + 7.3) * 0.35h;
                half wisp = smoothstep(0.24h, 0.78h, n + vFade * 0.28h);

                half alpha = saturate(uFade * vFade * wisp * _AlphaScale * IN.color.a);
                return half4(_TintColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
