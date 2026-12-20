Shader "AetherBlade/Aeron/SparkAdditive"
{
    Properties
    {
        [HDR] _BaseColor ("Spark Core Color", Color) = (1.0, 0.62, 0.18, 1.0)
        _HdrIntensity ("HDR Bloom Intensity", Range(1.0, 12.0)) = 4.2
        _StreakSharpness ("Capsule Core Sharpness", Range(1.5, 10.0)) = 4.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SparkAdditiveForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _HdrIntensity;
                half _StreakSharpness;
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
                half2 p = half2(IN.uv) * 2.0h - 1.0h;
                half2 shaped = p * half2(2.2h, 1.15h);
                half core = exp(-dot(shaped, shaped) * _StreakSharpness);
                half edgeFade = saturate(1.0h - dot(p, p));
                half glow = core * edgeFade * _HdrIntensity;
                half3 finalRgb = IN.color.rgb * _BaseColor.rgb * (glow * IN.color.a);
                return half4(finalRgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
