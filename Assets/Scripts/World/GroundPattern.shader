Shader "Custom/GroundPattern"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.0, 0.0, 0.0, 1.0)
        _N ("n", Float) = 3
        _M ("m", Float) = 2
        _A ("A", Float) = 1
        _B ("B", Float) = 1
        _Density ("Density", Range(0, 1)) = 0.5
        _InvertedDensity ("Inverted Density", Float) = 0
        _EdgeFadeWidth ("Edge Fade Width", Range(0.001, 0.5)) = 0.1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "GroundPattern"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _N;
                float _M;
                float _A;
                float _B;
                float _Density;
                float _InvertedDensity;
                float _EdgeFadeWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionOS = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float Chladni(float2 coordinates)
            {
                const float pi = 3.14159265359;

                return _A * cos(_N * pi * coordinates.x)
                    * cos(_M * pi * coordinates.y)
                    + _B * cos(_M * pi * coordinates.x)
                    * cos(_N * pi * coordinates.y);
            }

            bool IsInDensity(float value, float density, bool inverted)
            {
                if (density <= 0.0)
                {
                    return false;
                }

                if (density >= 1.0)
                {
                    return true;
                }

                float threshold = inverted ? density : 1.0 - density;
                if (inverted)
                {
                    return value >= -threshold && value <= threshold;
                }

                return value <= -threshold || value >= threshold;
            }

            half4 PatternColor(float edgeFade)
            {
                return half4(_BaseColor.rgb, _BaseColor.a * edgeFade);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(input.normalWS.y - 0.5);

                float2 coordinates = saturate(input.positionOS.xz / 10.0 + 0.5);
                float functionValue = Chladni(coordinates);
                float edgeDistance = min(
                    min(coordinates.x, 1.0 - coordinates.x),
                    min(coordinates.y, 1.0 - coordinates.y));
                float edgeFade = smoothstep(
                    0.0,
                    _EdgeFadeWidth,
                    edgeDistance);
                bool isActiveArea = IsInDensity(
                    functionValue,
                    saturate(_Density),
                    _InvertedDensity > 0.5);

                clip(isActiveArea ? 1.0 : -1.0);
                return PatternColor(edgeFade);
            }
            ENDHLSL
        }
    }
}
