Shader "View/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.30, 0.74, 0.72, 1)
        _Deep ("Deep", Color) = (0.06, 0.30, 0.46, 1)
        _Horizon ("Horizon", Color) = (0.72, 0.79, 0.86, 1)
        _Foam ("Foam", Color) = (0.95, 0.98, 1, 1)
        _DepthRange ("Depth range", Float) = 3
        _ShallowAlpha ("Shallow alpha", Range(0, 1)) = 0.5
        _FoamWidth ("Foam width", Float) = 0.5
        _WaveHeight ("Wave height", Float) = 0.12
        _WaveLength ("Wave length", Float) = 6
        _WaveSpeed ("Wave speed", Float) = 0.7
        _Sparkle ("Sparkle", Float) = 1.6
        _FresnelPower ("Fresnel power", Float) = 4
        _FresnelShare ("Fresnel share", Range(0, 1)) = 0.75
        _ShadowShare ("Shadow share", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Deep;
                half4 _Horizon;
                half4 _Foam;
                float _DepthRange;
                half _ShallowAlpha;
                float _FoamWidth;
                float _WaveHeight;
                float _WaveLength;
                float _WaveSpeed;
                half _Sparkle;
                half _FresnelPower;
                half _FresnelShare;
                half _ShadowShare;
            CBUFFER_END

            float _AmbientTime;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float eyeDepth : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            float Swell(float2 at, float time)
            {
                float k = 6.2831853 / _WaveLength;
                float a = sin(dot(normalize(float2(1.0, 0.35)), at) * k + time);
                float b = sin(dot(normalize(float2(-0.45, 1.0)), at) * k * 1.37 + time * 1.31);
                float c = sin(dot(normalize(float2(0.8, -0.7)), at) * k * 2.11 + time * 1.73);
                return _WaveHeight * (a + (0.6 * b) + (0.3 * c));
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS.y += Swell(positionWS.xz, _AmbientTime * _WaveSpeed);

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 normal = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                normal *= sign(normal.y + 1e-5);
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));

                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                float scene = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams);
                float depth = max(0.0, scene - input.eyeDepth);

                float deepness = saturate(depth / _DepthRange);
                half3 water = lerp(_Shallow.rgb, _Deep.rgb, sqrt(deepness));

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half shadow = lerp(1.0, sun.shadowAttenuation, _ShadowShare);
                half diffuse = 0.6 + (0.4 * saturate(dot(normal, sun.direction)));
                half3 ambient = SampleSH(normal);
                half3 lit = water * ((sun.color * diffuse * shadow * 0.75) + (ambient * 0.5));

                half fresnel = pow(1.0 - saturate(dot(normal, view)), _FresnelPower) * _FresnelShare;
                lit = lerp(lit, _Horizon.rgb * lerp(0.75, 1.0, shadow), fresnel);

                float3 halfway = normalize(sun.direction + view);
                half glint = pow(saturate(dot(normal, halfway)), 180.0);
                lit += sun.color * glint * _Sparkle * shadow;

                float wobble = 0.5 + (0.5 * sin((input.positionWS.x * 1.7) + (input.positionWS.z * 2.3) + (_AmbientTime * 1.8)));
                float edge = depth / max(_FoamWidth, 1e-3);
                half foam = 1.0 - smoothstep(0.55 + (0.25 * wobble), 0.75 + (0.25 * wobble), edge);
                half ring = (1.0 - smoothstep(0.03, 0.16, abs(edge - (1.5 + (0.3 * wobble))))) * 0.3;
                foam = saturate(foam + ring);
                lit = lerp(lit, _Foam.rgb * lerp(0.7, 1.0, shadow), foam);

                half alpha = saturate(lerp(_ShallowAlpha, 1.0, deepness) + foam);
                half clear = ComputeFogIntensity(input.fogFactor);
                lit = MixFog(lit, input.fogFactor);
                alpha = lerp(1.0, alpha, clear);
                return half4(lit, alpha);
            }
            ENDHLSL
        }
    }
}
