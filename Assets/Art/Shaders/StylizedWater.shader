// Stylized flowing water for the village river (URP).
// Everything is computed in world space, so it works on any mesh without special UVs:
// moving ripple lines (animated Voronoi), soft wave normals with sun glints, depth-based colour
// and foam where the water meets banks, rocks and bridge piers (uses the camera depth texture).
Shader "FracturedFrequencies/StylizedWater"
{
    Properties
    {
        [Header(Colour)]
        _ShallowColor ("Shallow Color", Color) = (0.45, 0.68, 0.70, 1)
        _DeepColor ("Deep Color", Color) = (0.20, 0.38, 0.45, 1)
        _DepthDistance ("Depth Fade Distance", Float) = 1.5
        _HorizonColor ("Fresnel Color", Color) = (0.80, 0.92, 0.95, 1)

        [Header(Ripples)]
        _RippleColor ("Ripple Line Color", Color) = (0.85, 0.96, 0.98, 1)
        _RippleStrength ("Ripple Line Strength", Range(0, 1)) = 0.55
        _RippleScale ("Ripple Scale", Float) = 0.9
        _RippleWidth ("Ripple Line Width", Range(0.01, 0.5)) = 0.12
        _RippleWarp ("Ripple Wobble", Range(0, 3)) = 1.2

        [Header(Flow)]
        _FlowDir ("Flow Direction (xz)", Vector) = (0, 0, 1, 0)
        _FlowSpeed ("Flow Speed", Float) = 0.6
        _WaveHeight ("Vertex Wave Height", Float) = 0.04

        [Header(Light)]
        _NormalStrength ("Wave Normal Strength", Range(0, 2)) = 0.6
        _Glint ("Sun Glint", Range(0, 3)) = 1.2

        [Header(Foam)]
        _FoamColor ("Foam Color", Color) = (0.95, 0.98, 1, 1)
        _FoamDistance ("Foam Distance", Float) = 0.4
    }

    SubShader
    {
        // Drawn after opaques so it can read the depth texture; still writes depth and looks opaque.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        ZWrite On
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/Art/Shaders/PlayerGlow.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _DepthDistance;
                half4 _HorizonColor;
                half4 _RippleColor;
                half _RippleStrength;
                float _RippleScale;
                float _RippleWidth;
                float _RippleWarp;
                float4 _FlowDir;
                float _FlowSpeed;
                float _WaveHeight;
                half _NormalStrength;
                half _Glint;
                half4 _FoamColor;
                float _FoamDistance;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash22(i).x;
                float b = Hash22(i + float2(1, 0)).x;
                float c = Hash22(i + float2(0, 1)).x;
                float d = Hash22(i + float2(1, 1)).x;
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Distance to the border between Voronoi cells (0 on the border), with drifting cell centres
            float VoronoiEdge(float2 p, float time)
            {
                float2 g = floor(p);
                float2 f = frac(p);
                float f1 = 8.0, f2 = 8.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 o = float2(x, y);
                        float2 h = Hash22(g + o);
                        h = 0.5 + 0.5 * sin(time + 6.2831 * h);
                        float d = length(o + h - f);
                        if (d < f1) { f2 = f1; f1 = d; }
                        else if (d < f2) { f2 = d; }
                    }
                }
                return f2 - f1;
            }

            float WaveHeight(float2 p, float2 flow)
            {
                return Noise(p * 0.8 - flow) * 0.6 + Noise(p * 1.9 - flow * 1.4 + 7.3) * 0.4;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float2 dir = normalize(_FlowDir.xz + 1e-5);
                float t = _Time.y;
                // Gentle swell rolling downstream (visible when the mesh has enough vertices)
                positionWS.y += (sin(dot(positionWS.xz, dir) * 0.7 - t * _FlowSpeed * 2.0)
                               + sin(dot(positionWS.xz, float2(-dir.y, dir.x)) * 1.3 + t * 1.1) * 0.5) * _WaveHeight;
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 positionWS = input.positionWS;
                float2 p = positionWS.xz;
                float t = _Time.y;
                float2 dir = normalize(_FlowDir.xz + 1e-5);
                float2 flow = dir * t * _FlowSpeed;

                // --- Depth below the surface (for colour and foam)
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEye;
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                        rawDepth = 1.0 - rawDepth;
                    #endif
                    sceneEye = lerp(_ProjectionParams.y, _ProjectionParams.z, rawDepth);
                }
                else
                {
                    sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                }
                float surfaceEye = -TransformWorldToView(positionWS).z;
                float thickness = max(sceneEye - surfaceEye, 0.0);
                float depth01 = saturate(thickness / max(_DepthDistance, 0.01));

                // --- Ripple lines: two drifting, wobbling Voronoi layers
                float2 q = p * _RippleScale;
                float2 warp = float2(Noise(q * 0.35 + t * 0.15), Noise(q * 0.35 - t * 0.12 + 5.1)) - 0.5;
                float2 q1 = q - flow * _RippleScale + warp * _RippleWarp;
                float2 q2 = q * 1.7 - flow * _RippleScale * 1.35 - warp * _RippleWarp + 3.7;
                float e1 = VoronoiEdge(q1, t * 0.9);
                float e2 = VoronoiEdge(q2, t * 1.3 + 2.0);
                float lines = max(1.0 - smoothstep(0.0, _RippleWidth, e1),
                                  (1.0 - smoothstep(0.0, _RippleWidth * 0.8, e2)) * 0.6);

                // --- Wave normal from a height field (finite differences)
                const float eps = 0.08;
                float h0 = WaveHeight(p, flow);
                float hx = WaveHeight(p + float2(eps, 0), flow);
                float hz = WaveHeight(p + float2(0, eps), flow);
                float3 normalWS = normalize(float3(-(hx - h0) / eps * _NormalStrength, 1.0, -(hz - h0) / eps * _NormalStrength));

                // --- Colour
                half3 color = lerp(_ShallowColor.rgb, _DeepColor.rgb, depth01);
                color = lerp(color, _RippleColor.rgb, lines * _RippleStrength * (0.5 + 0.5 * depth01));

                // Foam hugging banks and objects in the water, broken up by noise
                float foamMask = 1.0 - saturate(thickness / max(_FoamDistance, 0.01));
                float foamNoise = Noise(p * 3.0 - flow * 2.0 + t * 0.3);
                float foam = smoothstep(foamNoise * 0.7 + 0.15, foamNoise * 0.7 + 0.25, foamMask);
                color = lerp(color, _FoamColor.rgb, foam);

                // --- Light
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, half4(1, 1, 1, 1));
                half shadow = lerp(1.0, mainLight.shadowAttenuation, 0.8);
                half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(positionWS));
                half ndl = saturate(dot(normalWS, mainLight.direction)) * 0.5 + 0.5;
                half3 lit = color * (SampleSH(normalWS) + mainLight.color * ndl * shadow);

                half fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), 4.0);
                lit = lerp(lit, _HorizonColor.rgb * (SampleSH(half3(0, 1, 0)) + mainLight.color * 0.5), fresnel * 0.5);

                half3 halfDir = SafeNormalize(mainLight.direction + viewDir);
                half glint = smoothstep(0.985, 0.995, saturate(dot(normalWS, halfDir)));
                lit += mainLight.color * glint * _Glint * shadow * (1.0 - foam);

                // Warm glow around the player (PlayerGlow.cs)
                lit += (color + 0.1) * PlayerGlow(positionWS) * 0.8;
                lit = MixFog(lit, input.fogFactor);
                return half4(lit, 1.0);
            }
            ENDHLSL
        }
    }
}
