Shader "AetherBlade/Aeron/SlashArc"
{
    Properties
    {
        _MainTex ("Brush Mask (R=Alpha G=ColorRamp B=Edge)", 2D) = "white" {}
        _NoiseTex ("Erosion Streak Noise", 2D) = "white" {}
        _InkColor ("Ink Core Color", Color) = (0.012, 0.004, 0.008, 1)
        _CrimsonColor ("Crimson Slash Color", Color) = (0.86, 0.025, 0.035, 1)
        _HotColor ("HDR Razor Core Color", Color) = (1.0, 0.92, 0.78, 1)
        _EmissionStrength ("Emission Strength", Range(0.2, 25.0)) = 2.2
        _WipeProgress ("Wipe Progress", Range(-0.1, 1.4)) = 1.2
        _Dissolve ("Erosion Dissolve", Range(0.0, 1.2)) = 0.0
        _Opacity ("Opacity", Range(0.0, 1.5)) = 1.0
        _Mode ("Mode (0=Main 1=Echo 2=Core 3=Spike)", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "AeronSlashArc"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4  _InkColor;
                half4  _CrimsonColor;
                half4  _HotColor;
                half   _EmissionStrength;
                half   _WipeProgress;
                half   _Dissolve;
                half   _Opacity;
                half   _Mode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                half noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * _NoiseTex_ST.xy + _NoiseTex_ST.zw).r;

                // Wipe along V for vertical impact spikes (_Mode >= 2.5), along U for crescent slashes
                half axisCoord = (_Mode >= 2.5h) ? half(IN.uv.y) : half(IN.uv.x);
                half wipeMask = smoothstep(-0.02h, 0.14h, _WipeProgress - axisCoord);
                half erodeMask = smoothstep(0.0h, 0.18h, noise - _Dissolve);

                half alpha = saturate(mask.r * wipeMask * erodeMask * _Opacity * IN.color.a);
                clip(alpha - 0.008h);

                half3 rgb;
                if (_Mode >= 2.5h)
                {
                    // Mode 3: Vertical Jagged Impact Spikes (Ink rim -> Crimson -> White-hot center core)
                    half cFac = smoothstep(0.05h, 0.45h, mask.g);
                    half hFac = smoothstep(0.65h, 0.95h, mask.g);
                    rgb = lerp(_InkColor.rgb, _CrimsonColor.rgb, cFac);
                    rgb = lerp(rgb, _HotColor.rgb, hFac);
                }
                else if (_Mode >= 1.5h)
                {
                    // Mode 2: Blazing White-Hot HDR Razor Core (Fiery orange-red outer -> white-hot filament)
                    rgb = lerp(half3(1.0h, 0.22h, 0.05h), _HotColor.rgb, mask.g);
                }
                else if (_Mode >= 0.5h)
                {
                    // Mode 1: Heavy Dark Ink-Crimson Outer Echo
                    rgb = lerp(_InkColor.rgb, _CrimsonColor.rgb * 0.35h, mask.g);
                }
                else
                {
                    // Mode 0: Primary Calligraphic Brush Crescent (Ink Black -> Blood Crimson -> Fiery Crest)
                    rgb = lerp(_InkColor.rgb, _CrimsonColor.rgb, mask.g);
                    rgb = lerp(rgb, half3(1.0h, 0.14h, 0.04h), mask.b);
                }

                // Slight fiery burn along the erosion edge as the slash dissolves
                half burnEdge = smoothstep(0.22h, 0.0h, abs((noise - _Dissolve) - 0.07h)) * step(0.05h, _Dissolve);
                rgb += _CrimsonColor.rgb * (burnEdge * 0.55h);

                return half4(rgb * _EmissionStrength, alpha);
            }
            ENDHLSL
        }
    }
}
