Shader "View/Glow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (4, 3, 1, 1)
        _Fade ("Fade", Range(0, 1)) = 1
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _Grain ("Grain", Float) = 9
        _Age ("Age", Float) = 0
        _Gravity ("Gravity", Float) = 0
        _Shrink ("Shrink", Float) = 1
        _Rim ("Rim", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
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

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Fade;
                half _Dissolve;
                float _Grain;
                float _Age;
                float _Gravity;
                float _Shrink;
                half _Rim;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float3 centre : TEXCOORD1;
                float3 velocity : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 grain : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 centre = input.centre + (input.velocity * _Age);
                centre.y -= 0.5 * _Gravity * _Age * _Age;
                float3 positionOS = centre + ((input.positionOS.xyz - input.centre) * _Shrink);
                float3 positionWS = TransformObjectToWorld(positionOS);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.grain = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            float Hash(float3 cell)
            {
                return frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float grain = Hash(floor(input.grain * _Grain));
                clip(grain - _Dissolve);

                float3 normal = normalize(input.normalWS);
                float3 view = normalize(input.viewWS);
                half facing = saturate(abs(dot(normal, view)));
                half rim = lerp(1.0, 1.0 - facing, _Rim);
                half edge = saturate(1.0 - ((grain - _Dissolve) * 6.0));
                half3 colour = _Color.rgb * (1.0 + (edge * 1.5 * step(0.001, _Dissolve)));
                half alpha = saturate(_Color.a * _Fade * (0.35 + (0.65 * rim)));
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
