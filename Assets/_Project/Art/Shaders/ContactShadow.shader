// Soft contact shadow for mixed reality: draws black with alpha. With the passthrough underlay the
// compositor shows (1 - alpha) of the camera image under it, so the real table really darkens around the
// board and under hanging figurines or the dragon. Shape: rounded rectangle in object XZ (quad of size 1)
// with a soft edge; _Inner is the half-size of the solid core (0.5 = edge of the quad).
Shader "RuneDefense/ContactShadow"
{
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 0.5
        _Inner ("Solid core half-size (x, z)", Vector) = (0.3, 0.3, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-10"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
                float4 _Inner;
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
                output.local = input.positionOS.xz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 inner = clamp(_Inner.xy, 0.0, 0.499);
                float2 outside = max(abs(input.local) - inner, 0.0);
                float2 soft = max(0.5 - inner, 0.001);
                float d = length(outside / soft);
                half a = saturate(1.0 - d);
                a = a * a * (3.0 - 2.0 * a) * _Strength;
                return half4(0, 0, 0, a);
            }
            ENDHLSL
        }
    }
}
