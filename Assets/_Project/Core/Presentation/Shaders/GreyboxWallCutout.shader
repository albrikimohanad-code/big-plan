Shader "Core/GreyboxWallCutout"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.62, 0.63, 0.66, 1.0)
        _CutoutRadius ("Cutout Radius", Range(0.25, 4.0)) = 1.45
        _CutoutSoftness ("Cutout Softness", Range(0.05, 2.0)) = 0.65
        _MinDither ("Min Dither Opacity", Range(0.0, 0.5)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _CutoutRadius;
            float _CutoutSoftness;
            float _MinDither;
        CBUFFER_END

        // Global uniforms written by WallCutoutController via Shader.SetGlobalVector (SRP-Batcher safe, 0 GC).
        // _CutoutPlayerPos.w > 0.5 enables cutout; _CutoutCamPos.w stores optional global radius override (<= 0 uses material).
        float4 _CutoutPlayerPos;
        float4 _CutoutCamPos;

        float Bayer4x4(float2 screenPosPx)
        {
            int x = ((int)floor(screenPosPx.x)) & 3;
            int y = ((int)floor(screenPosPx.y)) & 3;
            int index = (y << 2) + x;

            // Ordered 4x4 Bayer thresholds in [0, 1)
            const float bayer[16] =
            {
                 0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
                12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
                 3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
                15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0
            };

            return bayer[index];
        }

        void ApplyWallCutout(float3 positionWS, float2 screenPosPx)
        {
            if (_CutoutPlayerPos.w < 0.5)
            {
                return;
            }

            float3 camPos = _CutoutCamPos.xyz;
            float3 playerPos = _CutoutPlayerPos.xyz;
            float3 seg = playerPos - camPos;
            float segLenSq = dot(seg, seg);
            if (segLenSq < 0.0001)
            {
                return;
            }

            // Project fragment onto the camera -> player segment; exclude fragments behind the player.
            float t = dot(positionWS - camPos, seg) / segLenSq;
            if (t <= 0.0 || t >= 0.96)
            {
                return;
            }

            float3 closest = camPos + seg * t;
            float dist = distance(positionWS, closest);

            float radius = (_CutoutCamPos.w > 0.05) ? _CutoutCamPos.w : _CutoutRadius;
            float outer = radius + max(0.05, _CutoutSoftness);
            if (dist >= outer)
            {
                return;
            }

            float opacity = smoothstep(radius, outer, dist);
            opacity = max(_MinDither, opacity);
            float threshold = Bayer4x4(screenPosPx);
            clip(opacity - threshold - 0.001);
        }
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                ApplyWallCutout(input.positionWS, input.positionCS.xy);

                float3 n = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                half ndl = saturate(dot(n, mainLight.direction));
                half3 ambient = SampleSH(n) * 0.45h + half3(0.18h, 0.19h, 0.21h);
                half3 lighting = ambient + mainLight.color * ndl;
                half3 color = _BaseColor.rgb * lighting;
                return half4(color, 1.0h);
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
            #pragma vertex VertDepth
            #pragma fragment FragDepth

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings VertDepth(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                return output;
            }

            half FragDepth(Varyings input) : SV_Target
            {
                ApplyWallCutout(input.positionWS, input.positionCS.xy);
                return 0.0h;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
