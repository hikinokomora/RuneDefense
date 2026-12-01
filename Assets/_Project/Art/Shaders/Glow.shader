// Fake light pool: an additive radial falloff on a flat disc mesh (radius 0.5 in object XZ), used under
// torches, the crystal, portals and spell impacts instead of realtime lights. Colour comes from
// _BaseColor (per-renderer property block). Alpha is left untouched so passthrough shows through.
Shader "RuneDefense/Glow"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 0.6, 0.25, 1)
        _Falloff ("Falloff power", Float) = 2.2
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Blend One One, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Falloff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.local = input.positionOS.xz * 2.0;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half d = saturate(1.0 - length(input.local));
                half k = pow(d, _Falloff);
                return half4(_BaseColor.rgb * k, 0);
            }
            ENDHLSL
        }
    }
}
