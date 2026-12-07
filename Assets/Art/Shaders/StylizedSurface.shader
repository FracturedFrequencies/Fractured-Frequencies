// Stylized textured surface for the village props (URP).
// The village meshes have no UVs, so each material's own albedo + normal map (generated per
// material by gen_village_textures.py) is projected triplanar in world space. On top of that:
//  - large-scale colour variation so repeated props do not look identical
//  - soft light ramp with cool, tinted shadows, a rim light and a gentle highlight
//  - darkening towards the bottom of each object (fake contact AO)
// Receives shadows and screen-space AO, casts shadows, and works with the SRP Batcher.
Shader "FracturedFrequencies/StylizedSurface"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("Albedo (triplanar)", 2D) = "white" {}
        [Normal] _NormalMap ("Normal Map (triplanar)", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 3)) = 1
        _Tiling ("Texture Size (m per tile)", Float) = 1.5
        _DetailContrast ("Texture Contrast", Range(0, 3)) = 1.8
        _AntiTiling ("Hide Texture Repetition", Range(0, 1)) = 1
        _ColorVariation ("Large-Scale Color Variation", Range(0, 0.3)) = 0.12

        [Header(Colour Variation)]
        _VariantAmount ("Colour Variation Amount", Range(0, 1)) = 0
        _VariantColor1 ("Object Colour 1", Color) = (0.42, 0.60, 0.28, 1)
        _VariantColor2 ("Object Colour 2", Color) = (0.82, 0.74, 0.30, 1)
        _VariantColor3 ("Object Colour 3", Color) = (0.86, 0.50, 0.24, 1)
        _VariantColor4 ("Object Colour 4", Color) = (0.86, 0.52, 0.58, 1)
        [Toggle] _VariantByObject ("One Colour Per Object", Float) = 0
        _VariantScale ("Colour Patch Frequency (1/m)", Range(0.02, 0.5)) = 0.14
        _VariantWorldMix ("Colour Mixing", Range(0, 2)) = 0.6

        [Header(Light)]
        _ShadowColor ("Shadow Tint", Color) = (0.55, 0.58, 0.78, 1)
        _RampSoftness ("Light Ramp Softness", Range(0.01, 1)) = 0.3
        _LightWrap ("Light Wrap", Range(0, 0.5)) = 0.1
        _RimColor ("Rim Color", Color) = (1, 0.95, 0.85, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.25
        _Specular ("Highlight", Range(0, 1)) = 0.1

        [Header(Contact Shading)]
        _BottomDarkening ("Bottom Darkening", Range(0, 1)) = 0.3
        _BottomHeight ("Bottom Darkening Height", Float) = 1.5

        // Original flat colour, restored when switching back to URP Lit
        [HideInInspector] _SourceColor ("Source Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness (URP Lit)", Range(0, 1)) = 0.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _NormalMap_ST;
            half _NormalStrength;
            float _Tiling;
            half _DetailContrast;
            half _AntiTiling;
            half _ColorVariation;
            half _VariantAmount;
            half4 _VariantColor1;
            half4 _VariantColor2;
            half4 _VariantColor3;
            half4 _VariantColor4;
            half _VariantWorldMix;
            float _VariantScale;
            half _VariantByObject;
            half4 _ShadowColor;
            half _RampSoftness;
            half _LightWrap;
            half4 _RimColor;
            half _RimStrength;
            half _Specular;
            half _BottomDarkening;
            float _BottomHeight;
            half4 _SourceColor;
            half _Smoothness;
        CBUFFER_END

        TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap);  SAMPLER(sampler_NormalMap);
        ENDHLSL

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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Art/Shaders/PlayerGlow.hlsl"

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
                // Object position, for per-object colour and contact shading. nointerpolation: interpolating
                // the same value across a triangle can change its last bits, which made the per-object hash
                // jump between colours from pixel to pixel (flickering).
                nointerpolation float3 pivot : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            // ---------------------------------------------------------------- noise helpers

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }

            float Noise3(float3 p)
            {
                // Cheap 3D value noise from two 2D lookups
                return (Noise2(p.xz + p.y * 0.73) + Noise2(p.zy * 1.1 - p.x * 0.61 + 11.0)) * 0.5;
            }

            half3 VariantColor(int i)
            {
                i = i % 4;
                if (i == 0) return _VariantColor1.rgb;
                if (i == 1) return _VariantColor2.rgb;
                if (i == 2) return _VariantColor3.rgb;
                return _VariantColor4.rgb;
            }

            // ---------------------------------------------------------------- triplanar textures

            // One planar sample, blended with a second, rotated and rescaled sample of the same texture.
            // The blend follows a non-repeating world noise, which hides the texture repetition.
            half4 SampleAntiTile(TEXTURE2D_PARAM(tex, samp), float2 uv, float mixAmount)
            {
                float2 uv2 = float2(uv.x * 0.6 - uv.y * 0.8, uv.x * 0.8 + uv.y * 0.6) * 0.71 + 0.37;
                return lerp(SAMPLE_TEXTURE2D(tex, samp, uv), SAMPLE_TEXTURE2D(tex, samp, uv2), mixAmount);
            }

            // Projects albedo and normal map from the three world axes and blends by the normal.
            // Normals use the "whiteout" blend, so no mesh tangents are needed.
            void SampleTriplanar(float3 p, float3 n, out half3 albedo, out float3 normalWS)
            {
                float3 w = pow(abs(n), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);

                float3 q = p / max(_Tiling, 0.01);
                float2 uvX = q.zy, uvY = q.xz, uvZ = q.xy;
                float3 axisSign = step(0.0, n) * 2.0 - 1.0;
                uvX.x *= axisSign.x;
                uvY.x *= axisSign.y;
                uvZ.x *= -axisSign.z;

                float mixAmount = smoothstep(0.3, 0.7, Noise3(p / max(_Tiling, 0.01) * 0.35)) * _AntiTiling;

                albedo = SampleAntiTile(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), uvX, mixAmount).rgb * w.x
                       + SampleAntiTile(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), uvY, mixAmount).rgb * w.y
                       + SampleAntiTile(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), uvZ, mixAmount).rgb * w.z;

                half3 tnX = UnpackNormalScale(SampleAntiTile(TEXTURE2D_ARGS(_NormalMap, sampler_NormalMap), uvX, mixAmount), _NormalStrength);
                half3 tnY = UnpackNormalScale(SampleAntiTile(TEXTURE2D_ARGS(_NormalMap, sampler_NormalMap), uvY, mixAmount), _NormalStrength);
                half3 tnZ = UnpackNormalScale(SampleAntiTile(TEXTURE2D_ARGS(_NormalMap, sampler_NormalMap), uvZ, mixAmount), _NormalStrength);
                tnX.x *= axisSign.x;
                tnY.x *= axisSign.y;
                tnZ.x *= -axisSign.z;
                tnX = half3(tnX.xy + n.zy, abs(tnX.z) * n.x);
                tnY = half3(tnY.xy + n.xz, abs(tnY.z) * n.y);
                tnZ = half3(tnZ.xy + n.xy, abs(tnZ.z) * n.z);
                normalWS = normalize(tnX.zyx * w.x + tnY.xzy * w.y + tnZ.xyz * w.z);
            }

            // ---------------------------------------------------------------- vertex / fragment

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.pivot = TransformObjectToWorld(float3(0, 0, 0));
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 geomNormal = normalize(input.normalWS);
                half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(p));

                // --- Albedo + normal from this material's own textures (triplanar)
                half3 albedo;
                float3 n;
                SampleTriplanar(p, geomNormal, albedo, n);
                // Push the texture away from the material's average colour so it survives the painterly post-process
                albedo = _SourceColor.rgb + (albedo - _SourceColor.rgb) * _DetailContrast;
                albedo *= _BaseColor.rgb;

                // --- Colour variation from a 4-colour palette:
                //  * by object (houses): every object gets one of the 4 colours, no blending
                //  * by position (trees): colour patches across the world, roughly one per tree. Based on the
                //    surface position, so overlapping crown parts of the same tree always get the same colour
                //    (by-object colours would flicker where those parts overlap).
                if (_VariantAmount > 0.001)
                {
                    half3 variant;
                    if (_VariantByObject > 0.5)
                    {
                        float3 key = round(input.pivot * 10.0) * 0.1; // snap to 10 cm so tiny differences never matter
                        float h = Hash21(key.xz * 0.371 + key.y * 1.7 + 3.1);
                        variant = VariantColor((int)floor(h * 3.999));
                    }
                    else
                    {
                        float2 cp = p.xz * _VariantScale;
                        float t = frac(Noise2(cp) * 1.7 + Noise2(cp * 0.37 + 5.3) * _VariantWorldMix) * 4.0;
                        int i0 = (int)floor(t);
                        variant = lerp(VariantColor(i0), VariantColor(i0 + 1), smoothstep(0.3, 0.7, frac(t)));
                    }
                    // keep any texture / brightness detail of the original
                    half3 ratio = albedo / max(_SourceColor.rgb * _BaseColor.rgb, 0.01);
                    albedo = lerp(albedo, variant * _BaseColor.rgb * ratio, _VariantAmount);
                }

                // Large, non-repeating light/dark and warm/cool patches across the world
                float macro = Noise3(p * 0.06);
                float macroHue = Noise3(p * 0.035 + 17.0);
                albedo *= 1.0 + (macro - 0.5) * 2.0 * _ColorVariation;
                albedo = lerp(albedo, albedo * half3(1.08, 1.0, 0.86), saturate(macroHue * 2.0 - 1.0) * _ColorVariation * 4.0);
                albedo = lerp(albedo, albedo * half3(0.9, 0.98, 1.08), saturate(1.0 - macroHue * 2.0) * _ColorVariation * 3.0);

                float height = p.y - input.pivot.y;
                albedo *= lerp(1.0 - _BottomDarkening, 1.0, saturate(height / max(_BottomHeight, 0.01)));
                albedo = max(albedo, 0.0);

                // --- Light: soft ramp, cool shadows
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(p), p, half4(1, 1, 1, 1)); // includes cloud shadows (light cookie)
                half ndl = dot(n, mainLight.direction);
                half ramp = smoothstep(-_RampSoftness, _RampSoftness, ndl + _LightWrap);
                half lit = ramp * mainLight.shadowAttenuation;

                half3 ambient = SampleSH(n);
                half directOcclusion = 1.0;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                    ambient *= ao.indirectAmbientOcclusion;
                    directOcclusion = ao.directAmbientOcclusion;
                #endif

                half3 shadowTint = lerp(_ShadowColor.rgb, half3(1, 1, 1), lit);
                half3 color = albedo * (ambient * shadowTint + mainLight.color * lit * directOcclusion);

                // Gentle highlight
                half3 halfDir = SafeNormalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(n, halfDir)), 24.0) * _Specular * lit;
                color += mainLight.color * spec;

                // Rim light separates objects from the background
                half rim = pow(1.0 - saturate(dot(n, viewDir)), 3.0) * _RimStrength;
                color += _RimColor.rgb * mainLight.color * rim * (0.35 + 0.65 * lit);

                // Warm glow around the player (PlayerGlow.cs)
                color += (albedo + 0.08) * PlayerGlow(p);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 frag() : SV_Target { return 0; }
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

            float4 vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormal = PackNormalOctQuadEncode(normalWS);
                    float2 remapped = saturate(octNormal * 0.5 + 0.5);
                    return half4(PackFloat2To888(remapped), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
}
