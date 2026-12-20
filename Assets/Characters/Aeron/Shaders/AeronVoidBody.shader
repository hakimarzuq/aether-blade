Shader "AetherBlade/Aeron/VoidBody"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Albedo Map (sRGB)", 2D) = "black" {}
        _AlbedoBoost ("Albedo Brightness Multiplier", Range(0.5, 4.0)) = 1.0
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        [Normal] _BumpMap ("Normal Map (OpenGL +Y)", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0.0, 2.0)) = 0.85
        _OcclusionMap ("Ambient Occlusion Map", 2D) = "white" {}
        _OcclusionStrength ("AO Strength", Range(0.0, 1.0)) = 0.85
        _UsePBRMaps ("Use Clean-UV PBR Maps", Range(0.0, 1.0)) = 1.0

        _EyeMaskTex ("Eye Mask Texture", 2D) = "black" {}
        _EyeMin ("Eye Mask Threshold Min", Range(0.05, 0.85)) = 0.25
        _EyeMax ("Eye Mask Threshold Max", Range(0.10, 0.95)) = 0.70

        _BaseColor ("Void Core Color Fallback", Color) = (0.002, 0.0022, 0.003, 1)
        _RimColor ("Obsidian Rim Color", Color) = (0.38, 0.42, 0.50, 1)
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 4.2
        _RimStrength ("Rim Strength", Range(0.0, 3.0)) = 1.65
        _RimBackMask ("Silhouette Back Rim Floor", Range(0.0, 1.0)) = 0.55
        _SpecStrength ("Subtle Specular Strength", Range(0.0, 1.5)) = 0.24
        _SpecPower ("Specular Shininess Fallback", Range(4.0, 96.0)) = 28.0
        [HDR] _EyeColor ("HDR Eye Glow Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _EyeIntensity ("HDR Eye Intensity", Range(1.0, 40.0)) = 26.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_MetallicGlossMap);
        SAMPLER(sampler_MetallicGlossMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_OcclusionMap);
        SAMPLER(sampler_OcclusionMap);
        TEXTURE2D(_EyeMaskTex);
        SAMPLER(sampler_EyeMaskTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _EyeMaskTex_ST;
            half _AlbedoBoost;
            half _BumpScale;
            half _OcclusionStrength;
            half _UsePBRMaps;
            half _EyeMin;
            half _EyeMax;
            half4 _BaseColor;
            half4 _RimColor;
            half _RimPower;
            half _RimStrength;
            half _RimBackMask;
            half _SpecStrength;
            half _SpecPower;
            half4 _EyeColor;
            half _EyeIntensity;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float2 uvEye      : TEXCOORD4;
                half   fogFactor  : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = half3(normInputs.normalWS);
                OUT.tangentWS = half4(half3(normInputs.tangentWS), half(IN.tangentOS.w * GetOddNegativeScale()));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.uvEye = TRANSFORM_TEX(IN.uv, _EyeMaskTex);
                OUT.fogFactor = half(ComputeFogFactor(posInputs.positionCS.z));
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half3 Ng = SafeNormalize(IN.normalWS);
                half3 T = SafeNormalize(IN.tangentWS.xyz);
                half3 B = SafeNormalize(cross(Ng, T) * IN.tangentWS.w);

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                half3 Npbr = SafeNormalize(normalTS.x * T + normalTS.y * B + normalTS.z * Ng);
                half3 N = SafeNormalize(lerp(Ng, Npbr, _UsePBRMaps));
                half3 V = half3(GetWorldSpaceNormalizeViewDir(IN.positionWS));

                // Sample clean-UV 2K PBR maps
                half3 albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _AlbedoBoost;
                half3 baseCol = lerp(_BaseColor.rgb, albedoSample, _UsePBRMaps);

                half4 msSample = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half smoothness = lerp(0.18h, msSample.a, _UsePBRMaps);

                half aoRaw = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, IN.uv).r;
                half ao = lerp(1.0h, lerp(1.0h, aoRaw, _OcclusionStrength), _UsePBRMaps);

                // Smooth anti-aliased almond-blade eye mask (0 non-eye bleed)
                half3 srcCol = SAMPLE_TEXTURE2D(_EyeMaskTex, sampler_EyeMaskTex, IN.uvEye).rgb;
                half luma = dot(srcCol, half3(0.2126h, 0.7152h, 0.0722h));
                half eyeMask = smoothstep(_EyeMin, _EyeMax, luma);

                Light mainLight = GetMainLight();
                half3 L = half3(mainLight.direction);
                half NdotL = saturate(dot(N, L));
                half3 H = SafeNormalize(L + V);

                // Matte obsidian specular scaled by per-pixel smoothness (matches Blender Specular IOR 0.22)
                half specExp = lerp(max(8.0h, _SpecPower * 0.4h), 64.0h, smoothness);
                half specScale = _SpecStrength * lerp(0.35h, 1.35h, smoothness);
                half spec = pow(saturate(dot(N, H)), specExp) * specScale * NdotL * ao;

                half fresnel = pow(saturate(1.0h - saturate(dot(N, V))), _RimPower) * _RimStrength;
                half3 ambientSH = max(half3(0.0h, 0.0h, 0.0h), half3(SampleSH(N)));

                // Deep ink-obsidian core + razor-thin moonlight silver silhouette rim matching concept sheet
                half rimLightFactor = lerp(_RimBackMask, 1.0h, NdotL);
                half3 bodyCol = baseCol * (ambientSH * 0.42h + mainLight.color * (0.22h + 0.78h * NdotL)) * ao
                              + _RimColor.rgb * fresnel * rimLightFactor * (0.50h + 0.50h * ao)
                              + mainLight.color * spec;

                half3 finalCol = lerp(bodyCol, _EyeColor.rgb * _EyeIntensity, eyeMask);
                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif

                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthFrag(Varyings IN) : SV_Target
            {
                return half(IN.positionCS.z);
            }
            ENDHLSL
        }
    }
}
