Shader "WorldFoundation/CharacterWardrobeMaskURP"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.25
        _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.35
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _UpperMaskTex ("Upper Layer Coverage Mask", 2D) = "black" {}
        _UseUpperMask ("Use Upper Layer Mask", Float) = 0
        _HatRimTex ("Hat Rim Height Mask", 2D) = "white" {}
        _UseHatRimMask ("Use Hat Rim Height Mask", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="AlphaTest" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uvCov : TEXCOORD1;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float2 uvCov : TEXCOORD2;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_UpperMaskTex);
            SAMPLER(sampler_UpperMaskTex);
            TEXTURE2D(_HatRimTex);
            SAMPLER(sampler_HatRimTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Smoothness;
                float _AlphaClip;
                float _Cutoff;
                float _UseUpperMask;
                float _UseHatRimMask;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.uvCov = IN.uvCov;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                if (_UseHatRimMask > 0.5)
                {
                    float hx = IN.color.r * 0.60 - 0.30;
                    float hy = IN.color.g * 0.60 - 0.30;
                    float u = 0.5 + atan2(hx, -hy) / 6.2831853;
                    half rimZ = SAMPLE_TEXTURE2D(_HatRimTex, sampler_HatRimTex, float2(u, 0.5)).r;
                    clip(rimZ - IN.color.b);
                }
                else if (_UseUpperMask > 0.5)
                {
                    half cov = SAMPLE_TEXTURE2D(_UpperMaskTex, sampler_UpperMaskTex, IN.uvCov).r;
                    clip(0.45 - cov);
                }

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                if (_AlphaClip > 0.5)
                {
                    clip(tex.a - _Cutoff);
                }

                Light mainLight = GetMainLight();
                half ndotl = saturate(dot(normalize(IN.normalWS), mainLight.direction));
                half3 ambient = half3(0.36, 0.36, 0.40);
                half3 lit = tex.rgb * (mainLight.color * ndotl + ambient);
                return half4(lit, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 uvCov : TEXCOORD1;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uvCov : TEXCOORD1;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_UpperMaskTex);
            SAMPLER(sampler_UpperMaskTex);
            TEXTURE2D(_HatRimTex);
            SAMPLER(sampler_HatRimTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Smoothness;
                float _AlphaClip;
                float _Cutoff;
                float _UseUpperMask;
                float _UseHatRimMask;
            CBUFFER_END

            Varyings vertShadow(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.uvCov = IN.uvCov;
                OUT.color = IN.color;
                return OUT;
            }

            half4 fragShadow(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                if (_UseHatRimMask > 0.5)
                {
                    float hx = IN.color.r * 0.60 - 0.30;
                    float hy = IN.color.g * 0.60 - 0.30;
                    float u = 0.5 + atan2(hx, -hy) / 6.2831853;
                    half rimZ = SAMPLE_TEXTURE2D(_HatRimTex, sampler_HatRimTex, float2(u, 0.5)).r;
                    clip(rimZ - IN.color.b);
                }
                else if (_UseUpperMask > 0.5)
                {
                    half cov = SAMPLE_TEXTURE2D(_UpperMaskTex, sampler_UpperMaskTex, IN.uvCov).r;
                    clip(0.45 - cov);
                }
                if (_AlphaClip > 0.5)
                {
                    half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                    clip(a - _Cutoff);
                }
                return 0;
            }
            ENDHLSL
        }
    }
}
