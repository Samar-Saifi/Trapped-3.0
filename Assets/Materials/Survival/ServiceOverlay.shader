Shader "Survival/ServiceOverlay"
{
    Properties
    {
        _MainTex ("Glyph atlas", 2D) = "white" {}
        _Vapor ("Steam", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Vapor;
            CBUFFER_END
            struct Input
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
            };
            Output Vert(Input input)
            {
                Output output;
                output.world = TransformObjectToWorld(input.position);
                output.position = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            half4 Frag(Output input) : SV_Target
            {
                if (_Vapor < .5)
                    return half4(input.color.rgb, input.color.a * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a);
                float facing = saturate(dot(normalize(input.normal), GetWorldSpaceNormalizeViewDir(input.world)));
                float3 p = input.world * 9 + _Time.y * float3(1, 5, 2);
                float turbulence = .7 + .16 * sin(p.x + sin(p.y)) + .14 * cos(p.z + p.y);
                return half4(.78, .88, .94, facing * facing * turbulence * .52);
            }
            ENDHLSL
        }
    }
}
