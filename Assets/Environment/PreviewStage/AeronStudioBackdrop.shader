Shader "AetherBlade/Aeron/StudioBackdrop"
{
    Properties
    {
        _MistColor ("Center Horizon Mist Color", Color) = (0.21, 0.225, 0.255, 1)
        _EdgeColor ("Outer Vignette Void Color", Color) = (0.015, 0.017, 0.022, 1)
        _FloorColor ("Lower Horizon Fade Color", Color) = (0.025, 0.027, 0.034, 1)
        _MistHeight ("Mist Band Height", Range(-0.3, 0.5)) = 0.04
        _MistSpread ("Mist Band Spread", Range(0.05, 1.0)) = 0.34
        _MistStrength ("Mist Intensity", Range(0.0, 2.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _MistColor;
                half4 _EdgeColor;
                half4 _FloorColor;
                half _MistHeight;
                half _MistSpread;
                half _MistStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS      : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = IN.positionOS.xyz;
                return OUT;
            }

            half Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return half(frac(p.x * p.y));
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirOS);
                // Seamless 360-degree studio cyclorama mist band separating Aeron's pitch-black silhouette
                float dy = (d.y - _MistHeight) / max(0.05, _MistSpread);
                half band = half(exp(-dy * dy * 1.45));
                half zenithFade = saturate(half(d.y * 1.8));
                half floorFade = saturate(half(-d.y * 3.5));

                half3 col = lerp(_MistColor.rgb * _MistStrength, _EdgeColor.rgb, zenithFade);
                col = lerp(_EdgeColor.rgb, col, band);
                col = lerp(col, _FloorColor.rgb, floorFade);

                // Tiny anti-banding dither for silky monochrome gradient
                half grain = (Hash21(IN.positionCS.xy) - 0.5h) * (1.0h / 255.0h);
                return half4(max(half3(0.0h, 0.0h, 0.0h), col + grain), 1.0h);
            }
            ENDHLSL
        }
    }
}
