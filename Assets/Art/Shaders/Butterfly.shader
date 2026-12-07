// Butterfly for GrassCritters.cs (URP). Wings flap in the vertex shader; colour and flap
// parameters come from a MaterialPropertyBlock per butterfly.
Shader "FracturedFrequencies/Butterfly"
{
    Properties
    {
        _Color ("Wing Color", Color) = (1, 0.95, 0.85, 1)
        _EdgeColor ("Wing Edge Tint", Color) = (0.25, 0.2, 0.25, 1)
        _Phase ("Phase", Float) = 0
        _FlapSpeed ("Flap Speed", Float) = 16
        _FlapAmp ("Flap Amplitude (rad)", Float) = 1
        _FlapBase ("Flap Base Angle (rad)", Float) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EdgeColor;
                float _Phase;
                float _FlapSpeed;
                float _FlapAmp;
                float _FlapBase;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 p = input.positionOS.xyz;
                float span = abs(p.x);
                float side = p.x >= 0 ? 1.0 : -1.0;
                float angle = _FlapBase + sin(_Time.y * _FlapSpeed + _Phase) * _FlapAmp;
                float s, c;
                sincos(angle, s, c);
                p = float3(side * span * c, p.y + span * s, p.z);

                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Darker wing tips and body, light centre
                half edge = smoothstep(0.65, 1.0, input.uv.x);
                half3 albedo = lerp(_Color.rgb, _Color.rgb * _EdgeColor.rgb, edge);
                albedo = lerp(albedo * 0.3, albedo, smoothstep(0.02, 0.08, input.uv.x));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half3 light = SampleSH(half3(0, 1, 0)) + mainLight.color * (0.55 + 0.45 * mainLight.shadowAttenuation);
                half3 color = MixFog(albedo * light, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
