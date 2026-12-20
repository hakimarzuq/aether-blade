Shader "AetherBlade/Aeron/StylizedSmoke"
{
    Properties
    {
        _LitColor ("Lit Cloud Color", Color) = (0.88, 0.83, 0.76, 1)
        _ShadowColor ("Shadow Belly Color", Color) = (0.45, 0.40, 0.36, 1)
        _Opacity ("Opacity", Range(0.0, 1.0)) = 0.90
        _FresnelSoftness ("Edge Softness", Range(0.0, 1.0)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "AeronStylizedSmoke"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LitColor;
                half4 _ShadowColor;
                half  _Opacity;
                half  _FresnelSoftness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3  normalWS   : TEXCOORD0;
                half3  viewDirWS  : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = half3(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = half3(GetWorldSpaceNormalizeViewDir(posWS));
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half3 n = normalize(IN.normalWS);
                half3 v = normalize(IN.viewDirWS);
                Light mainLight = GetMainLight();
                half3 l = normalize(half3(mainLight.direction));

                // Cel-shaded anime smoke ramp: soft warm highlight top + taupe shadow belly
                half ndotl = saturate(dot(n, l) * 0.5h + 0.5h);
                half upBias = saturate(n.y * 0.35h + 0.5h);
                half toon = smoothstep(0.28h, 0.62h, ndotl * 0.72h + upBias * 0.28h);
                half3 col = lerp(_ShadowColor.rgb, _LitColor.rgb, toon);

                // Subtle rim softening so overlapping smoke billows blend organically
                half ndotv = saturate(dot(n, v));
                half edgeFade = lerp(1.0h, smoothstep(0.0h, 0.45h, ndotv), _FresnelSoftness);
                half alpha = saturate(_Opacity * edgeFade);
                clip(alpha - 0.01h);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
