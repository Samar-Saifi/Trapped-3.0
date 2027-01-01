Shader "Viewfinder/BrutalistTriplanarURP"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0.0, 2.0)) = 1.0
        _MaskMap("Mask (R:Metallic G:AO B:Detail A:Smoothness)", 2D) = "white" {}
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.35
        _OcclusionStrength("AO Strength", Range(0.0, 1.0)) = 0.85

        [Header(World Triplanar and Architectural Detail)]
        _WorldScale("World Tile Scale (m)", Float) = 3.2
        _TriplanarSharpness("Triplanar Blend Sharpness", Range(1.0, 16.0)) = 6.0
        _PanelSize("Panel Size (XZ, Y)", Vector) = (3.2, 3.5, 0, 0)
        _SeamWidth("Panel Seam Width", Range(0.005, 0.08)) = 0.025
        _SeamDarkness("Panel Seam Darkness", Range(0.0, 0.8)) = 0.32
        _BaseDirtHeight("Base Weathering Height (m)", Range(0.05, 3.0)) = 0.95
        _BaseDirtStrength("Base Weathering Strength", Range(0.0, 0.8)) = 0.28
        _MacroVariation("Macro Tonal Variation", Range(0.0, 0.3)) = 0.09
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MaskMap);  SAMPLER(sampler_MaskMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Metallic;
                half _Smoothness;
                half _OcclusionStrength;
                float _WorldScale;
                half _TriplanarSharpness;
                float4 _PanelSize;
                half _SeamWidth;
                half _SeamDarkness;
                half _BaseDirtHeight;
                half _BaseDirtStrength;
                half _MacroVariation;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 staticLightmapUV  : TEXCOORD1;
                float2 dynamicLightmapUV : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                half3  vertexSH    : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i + float3(0,0,0));
                float n100 = Hash31(i + float3(1,0,0));
                float n010 = Hash31(i + float3(0,1,0));
                float n110 = Hash31(i + float3(1,1,0));
                float n001 = Hash31(i + float3(0,0,1));
                float n101 = Hash31(i + float3(1,0,1));
                float n011 = Hash31(i + float3(0,1,1));
                float n111 = Hash31(i + float3(1,1,1));
                return lerp(
                    lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                    lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y),
                    f.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;

                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                output.vertexSH = SampleProbeSHVertex(posInputs.positionWS, normInputs.normalWS, viewDirWS);
                output.shadowCoord = GetShadowCoord(posInputs);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 posWS = input.positionWS;
                float3 nWS = normalize(input.normalWS);
                half3 absN = abs(nWS);
                half3 weights = pow(max(absN, 1e-4h), _TriplanarSharpness);
                weights /= (weights.x + weights.y + weights.z);

                float invScale = 1.0 / max(_WorldScale, 0.01);
                float2 uvX = posWS.zy * invScale;
                float2 uvY = posWS.xz * invScale;
                float2 uvZ = posWS.xy * invScale;

                // Albedo triplanar
                half4 colX = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX);
                half4 colY = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY);
                half4 colZ = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ);
                half3 albedo = colX.rgb * weights.x + colY.rgb * weights.y + colZ.rgb * weights.z;

                // Mask triplanar (R: Metallic, G: AO, B: Detail, A: Smoothness)
                half4 mX = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uvX);
                half4 mY = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uvY);
                half4 mZ = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uvZ);
                half4 mask = mX * weights.x + mY * weights.y + mZ * weights.z;

                // Normal triplanar (UDN style in world space)
                half3 tnormalX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                half3 tnormalY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                half3 tnormalZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);

                half3 worldNormX = half3(0.0h, tnormalX.y, tnormalX.x);
                half3 worldNormY = half3(tnormalY.x, 0.0h, tnormalY.y);
                half3 worldNormZ = half3(tnormalZ.x, tnormalZ.y, 0.0h);
                half3 perturbedN = normalize(nWS + worldNormX * weights.x + worldNormY * weights.y + worldNormZ * weights.z);

                // Architectural world-space panel seams (crisp brutalist joints)
                float px = max(_PanelSize.x, 0.1);
                float py = max(_PanelSize.y, 0.1);
                float3 gridPos = posWS + float3(1.6, 0.0, 1.6);
                float seamX = abs(frac(gridPos.x / px) - 0.5) * px;
                float seamZ = abs(frac(gridPos.z / px) - 0.5) * px;
                float seamY = abs(frac(posWS.y / py) - 0.5) * py;

                half wallSideFactor = saturate(1.0h - absN.y);
                half floorFactor = saturate(absN.y);

                half edgeH = smoothstep(_SeamWidth, _SeamWidth * 0.25h, min(seamX, seamZ));
                half edgeV = smoothstep(_SeamWidth, _SeamWidth * 0.25h, seamY) * wallSideFactor;
                half seamMask = saturate(max(edgeH * (weights.x + weights.z + floorFactor), edgeV));

                // Subtle floor-contact weathering near y = 0.._BaseDirtHeight
                half dirtNoise = Noise3D(posWS * 1.45);
                half heightFactor = 1.0h - saturate((posWS.y - 0.45h) / max(_BaseDirtHeight, 0.05h));
                half baseDirt = saturate(heightFactor * (0.65h + 0.35h * dirtNoise)) * _BaseDirtStrength * wallSideFactor;

                // Subtle low-frequency tonal variation so long walls look natural
                half macro = (Noise3D(posWS * 0.18) - 0.5h) * 2.0h * _MacroVariation;

                albedo *= _BaseColor.rgb;
                albedo *= (1.0h + macro);
                albedo *= (1.0h - seamMask * _SeamDarkness);
                albedo = lerp(albedo, albedo * half3(0.55h, 0.53h, 0.48h), baseDirt);

                half ao = lerp(1.0h, mask.g, _OcclusionStrength) * (1.0h - seamMask * 0.35h) * (1.0h - baseDirt * 0.3h);
                half smoothness = saturate(_Smoothness * (0.65h + 0.70h * mask.a) * (1.0h - baseDirt * 0.4h));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = _Metallic * mask.r;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.occlusion = ao;
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = perturbedN;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(posWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(posWS);
                inputData.fogCoord = 0;
                inputData.vertexLighting = half3(0, 0, 0);
                inputData.bakedGI = SAMPLE_GI(0, input.vertexSH, perturbedN);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                inputData.preExposureMultiplier = GetPreExposureMultiplier();

                URP_LIGHT_ACCUM4 color = UniversalFragmentPBR(
                    inputData, surfaceData,
                    false, true, false, false, true, false, true);
                return half4(color.rgb * inputData.preExposureMultiplier, 1.0h);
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
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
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
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
