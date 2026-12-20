Shader "AetherBlade/Aeron/ShadowSmokeFlipbook"
{
    Properties
    {
        _MainTex ("8x8 Mantaflow Smoke Atlas (RGBA)", 2D) = "black" {}
        _TintColor ("Ink Smoke Tint", Color) = (0.04, 0.045, 0.06, 1)
        _AlphaScale ("Opacity Multiplier", Range(0.0, 2.0)) = 0.92
        [Toggle(_SOFTPARTICLES_ON)] _UseSoftParticles ("Soft Particles (Needs Depth Tex)", Float) = 1.0
        _InvFade ("Soft Particle Fade", Range(0.05, 8.0)) = 2.4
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

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ShadowSmokeParticle"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _SOFTPARTICLES_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(_SOFTPARTICLES_ON)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _TintColor;
                half _AlphaScale;
                half _UseSoftParticles;
                half _InvFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float4 uv01       : TEXCOORD0; // xy = current flipbook cell, zw = next flipbook cell
                float  animBlend  : TEXCOORD1; // x  = blend factor [0..1]
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float4 uv01       : TEXCOORD0;
                half   animBlend  : TEXCOORD1;
                #if defined(_SOFTPARTICLES_ON)
                    float4 projPos : TEXCOORD2;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.color = IN.color;
                OUT.uv01 = IN.uv01;
                OUT.animBlend = half(IN.animBlend);
                #if defined(_SOFTPARTICLES_ON)
                    OUT.projPos = ComputeScreenPos(posInputs.positionCS);
                    OUT.projPos.z = -posInputs.positionVS.z;
                #endif
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 texA = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv01.xy);
                half4 texB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv01.zw);
                half4 sampleSmoke = lerp(texA, texB, IN.animBlend);

                half softFade = 1.0h;
                #if defined(_SOFTPARTICLES_ON)
                    float2 screenUV = IN.projPos.xy / max(IN.projPos.w, 1e-5);
                    float rawDepth = SampleSceneDepth(screenUV);
                    float sceneZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float partZ = IN.projPos.z;
                    softFade = saturate(half(sceneZ - partZ) * _InvFade);
                #endif

                half3 outRgb = sampleSmoke.rgb * _TintColor.rgb * IN.color.rgb;
                half outAlpha = saturate(sampleSmoke.a * IN.color.a * _AlphaScale * softFade);
                return half4(outRgb, outAlpha);
            }
            ENDHLSL
        }
    }
}
