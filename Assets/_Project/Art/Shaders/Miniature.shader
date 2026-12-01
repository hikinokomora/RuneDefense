// "Painted miniature" look for every lit object (models, board, UI tablets): light in three soft bands
// like layered paint, cool tinted shadows, a dry-brush highlight on upward faces, a darker base where the
// figure meets the board and a warm rim. Main light + spherical-harmonics ambient only, no shadows,
// one pass: cheaper than URP Lit on Quest. Property names match URP Lit so existing materials and
// MaterialPropertyBlocks (_BaseColor, _EmissionColor) keep working.
Shader "RuneDefense/Miniature"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _EmissionMapStrength ("Emission follows albedo", Range(0, 1)) = 0
        _ShadeColor ("Shadow tint", Color) = (0.7, 0.72, 0.82, 1)
        _RimColor ("Rim", Color) = (1, 0.86, 0.66, 0.35)
        _Smoothness ("Smoothness (unused, kept for URP Lit compatibility)", Range(0, 1)) = 0.2
        _GroundShade ("Darken near the pivot (figures only)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EmissionColor;
                half _EmissionMapStrength;
                half4 _ShadeColor;
                half4 _RimColor;
                half _Smoothness;
                half _GroundShade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float height : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                // Height above the object's pivot in world units (models stand on their pivot).
                output.height = positions.positionWS.y - UNITY_MATRIX_M._m13;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half3 n = normalize(input.normalWS);
                Light light = GetMainLight();
                half ndl = dot(n, light.direction);

                // Three paint layers with soft edges.
                half band = 0.55 + 0.27 * smoothstep(-0.14, -0.02, ndl) + 0.18 * smoothstep(0.34, 0.5, ndl);
                half3 shade = lerp(albedo * _ShadeColor.rgb, albedo, band);
                half3 color = shade * light.color;

                // Ambient from the sky probe, kept low so the bands read.
                color += SampleSH(n) * albedo * 0.55;

                // Dry-brush: pale highlight on faces turned up, like a light brush over raised edges.
                color += albedo * smoothstep(0.82, 0.97, n.y) * 0.16;

                // Base shading where the figure meets the ground (first ~1.4 cm).
                color *= lerp(1.0 - 0.28 * _GroundShade, 1.0, saturate(input.height / 0.014));

                // Warm rim toward the viewer's silhouette.
                half3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1.0 - saturate(dot(n, view)), 3.0);
                color += _RimColor.rgb * (rim * _RimColor.a);

                color += _EmissionColor.rgb * lerp(1.0, albedo, _EmissionMapStrength);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Same per-material buffer as the lit pass, or the SRP Batcher rejects the shader.
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EmissionColor;
                half _EmissionMapStrength;
                half4 _ShadeColor;
                half4 _RimColor;
                half _Smoothness;
                half _GroundShade;
            CBUFFER_END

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

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
