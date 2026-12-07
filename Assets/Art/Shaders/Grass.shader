// Instanced grass for GrassField.cs (URP).
// Blade roots come from a StructuredBuffer filled by GrassField; this shader handles
// wind sway, bending away from interactors, the trampled trail and simple painterly lighting.
Shader "FracturedFrequencies/Grass"
{
    Properties
    {
        _BaseColor ("Root Color", Color) = (0.24, 0.30, 0.16, 1)
        _TipColor ("Tip Color", Color) = (0.62, 0.66, 0.40, 1)
        _TipColorDry ("Tip Color (dry patches)", Color) = (0.74, 0.68, 0.42, 1)
        _DryPatchScale ("Dry Patch Scale", Float) = 0.05
        _DryPatchAmount ("Dry Patch Amount", Range(0, 1)) = 0.45
        _GustHighlight ("Gust Highlight (unused)", Range(0, 1)) = 0
        _SheenColor ("Wind Sheen Color", Color) = (1, 0.97, 0.88, 1)
        _SheenStrength ("Wind Sheen Strength", Range(0, 2)) = 0.6
        _Softness ("Light Softness", Range(0, 1)) = 0.6
        _BladeVariation ("Per-Blade Color Variation", Range(0, 0.5)) = 0.2
        _EdgeDarkening ("Blade Edge Darkening", Range(0, 1)) = 0.4
        _TrampledColor ("Trampled Tint", Color) = (0.55, 0.62, 0.42, 1)
        _RootAO ("Root Darkening", Range(0, 1)) = 0.2
        _Translucency ("Back-light Translucency", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _TipColor;
            half4 _TipColorDry;
            float _DryPatchScale;
            half _DryPatchAmount;
            half _GustHighlight;
            half4 _SheenColor;
            half _SheenStrength;
            half _Softness;
            half _BladeVariation;
            half _EdgeDarkening;
            half4 _TrampledColor;
            half _RootAO;
            half _Translucency;
        CBUFFER_END

        // Set per draw by GrassField
        StructuredBuffer<float4> _GrassInstances;
        float _GrassStartIndex;

        // Globals set by GrassField
        float4 _GrassWind;        // xy = direction, z = strength (rad), w = speed (m/s)
        float4 _GrassWind2;       // x = gust scale, y = flutter, z = push strength, w = trample strength
        float4 _GrassInteractors[8]; // xyz = foot position, w = radius
        float _GrassInteractorCount;
        float4 _GrassTrampleRect; // xy = world min (x, z), zw = 1 / world size
        TEXTURE2D(_GrassTrampleTex);
        SAMPLER(sampler_GrassTrampleTex);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            float2 uv1 : TEXCOORD1;    // x = per-blade random value
            uint instanceID : SV_InstanceID;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float4 data : TEXCOORD1;   // x = height (0..1), y = gust, z = trample, w = dry patch
            float fogFactor : TEXCOORD2;
            float2 blade : TEXCOORD3;  // x = across the blade (0..1), y = per-blade random
        };

        float GrassHash(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float GrassNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            float a = GrassHash(i);
            float b = GrassHash(i + float2(1, 0));
            float c = GrassHash(i + float2(0, 1));
            float d = GrassHash(i + float2(1, 1));
            return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
        }

        Varyings GrassVertex(Attributes input)
        {
            Varyings o;

            float4 inst = _GrassInstances[(uint)_GrassStartIndex + input.instanceID];
            float3 root = inst.xyz;
            float scale = floor(inst.w) * 0.001;
            float rot = frac(inst.w) * 6.2831853;
            float t = input.uv.y;

            // Clump-local position: rotate around Y, then scale
            float s, c;
            sincos(rot, s, c);
            float3 p = input.positionOS.xyz * scale;
            float3 local = float3(p.x * c - p.z * s, p.y, p.x * s + p.z * c);

            // --- Wind: noise patches travelling along the wind direction
            float2 windDir = _GrassWind.xy;
            float time = _Time.y;
            float2 gustUV = (root.xz - windDir * time * _GrassWind.w) * _GrassWind2.x;
            float gust = GrassNoise(gustUV) * 0.7 + GrassNoise(gustUV * 2.3 + 17.0) * 0.3;
            gust = smoothstep(0.2, 0.8, gust); // more contrast between calm and gusty patches
            // Rhythmic wave travelling along the wind direction, so the field visibly ripples
            float along = dot(root.xz, windDir);
            float wave = sin(along * 0.8 - time * _GrassWind.w * 0.8 + GrassHash(root.xz) * 0.6);
            float windAngle = _GrassWind.z * (0.2 + 1.1 * gust + 0.6 * wave * (0.4 + gust));
            windAngle += sin(time * 7.0 + root.x * 3.1 + root.z * 2.3) * _GrassWind2.y * (0.5 + gust);
            float2 bend = windDir * windAngle;

            // --- Push away from interactors (the player)
            int count = (int)_GrassInteractorCount;
            for (int i = 0; i < 8; i++)
            {
                if (i >= count) break;
                float4 it = _GrassInteractors[i];
                float2 d = root.xz - it.xz;
                float dist = length(d);
                float f = saturate(1.0 - dist / it.w);
                f = f * f * (3.0 - 2.0 * f);
                f *= step(abs(root.y - it.y), 1.2);
                bend += (d / max(dist, 0.001)) * f * _GrassWind2.z;
            }

            // --- Trampled trail
            float2 trampleUV = (root.xz - _GrassTrampleRect.xy) * _GrassTrampleRect.zw;
            float inside = step(0.0, trampleUV.x) * step(trampleUV.x, 1.0) * step(0.0, trampleUV.y) * step(trampleUV.y, 1.0);
            float4 trample = SAMPLE_TEXTURE2D_LOD(_GrassTrampleTex, sampler_GrassTrampleTex, saturate(trampleUV), 0) * inside;
            float trampled = saturate(trample.z);
            bend += trample.xy * _GrassWind2.w;

            // --- Bend the blade along an arc: the tip bends most, the root not at all
            float bendLen = length(bend);
            float angle = min(bendLen, 1.45);
            float2 bendDir = bend / max(bendLen, 0.0001);
            float a = angle * t;
            float h = local.y;
            float3 bent = float3(local.x, h * cos(a), local.z);
            bent.xz += bendDir * sin(a) * h;

            float3 positionWS = root + bent;
            o.positionWS = positionWS;
            o.positionCS = TransformWorldToHClip(positionWS);
            o.data = float4(t, gust, trampled, GrassNoise(root.xz * _DryPatchScale));
            o.fogFactor = ComputeFogFactor(o.positionCS.z);
            o.blade = float2(input.uv.x, frac(input.uv1.x + GrassHash(root.xz)));
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex GrassVertex
            #pragma fragment GrassFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Art/Shaders/PlayerGlow.hlsl"

            half4 GrassFragment(Varyings input) : SV_Target
            {
                float t = input.data.x;
                float gust = input.data.y;
                float trampled = input.data.z;
                float dry = smoothstep(0.45, 0.75, input.data.w) * _DryPatchAmount;

                // Soft vertical gradient: roots melt into the ground, tips are a little lighter
                half3 tip = lerp(_TipColor.rgb, _TipColorDry.rgb, dry);
                half3 albedo = lerp(_BaseColor.rgb, tip, pow(saturate(t), 1.4));
                albedo *= lerp(1.0 - _RootAO, 1.0, saturate(t * 2.0));
                albedo = lerp(albedo, albedo * _TrampledColor.rgb, trampled); // flattened grass shows its darker side

                // Separate blades visually: every blade gets its own brightness / hue,
                // and the edges of each blade are darker than its centre line.
                float rnd = input.blade.y;
                albedo *= 1.0 + (rnd - 0.5) * 2.0 * _BladeVariation;
                albedo = lerp(albedo, albedo * half3(1.08, 1.0, 0.85), step(0.7, rnd) * _BladeVariation * 2.0);
                float across = abs(input.blade.x * 2.0 - 1.0);
                albedo *= 1.0 - across * across * _EdgeDarkening;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, half4(1, 1, 1, 1)); // includes cloud shadows (light cookie)
                half shadow = lerp(1.0, mainLight.shadowAttenuation, 0.85);
                half3 up = half3(0, 1, 0);
                // Wrapped, low-contrast diffuse for a soft, velvety look
                half ndl = dot(up, mainLight.direction);
                half diffuse = lerp(saturate(ndl), ndl * 0.5 + 0.5, _Softness);
                half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                half backLight = saturate(dot(-viewDir, mainLight.direction)) * _Translucency * t;

                half3 light = SampleSH(up) + mainLight.color * (diffuse + backLight) * shadow;
                half3 color = albedo * light;

                // Wind sheen: bright, smooth bands that roll over the tips with the gusts
                half sheen = smoothstep(0.35, 0.9, gust) * t * (1.0 - trampled);
                color += _SheenColor.rgb * mainLight.color * sheen * _SheenStrength * lerp(0.35, 1.0, shadow);
                // Warm glow around the player (PlayerGlow.cs), strongest on the blade tips
                color += (albedo + 0.1) * PlayerGlow(input.positionWS) * (0.5 + 0.5 * t);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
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
            #pragma vertex GrassVertex
            #pragma fragment DepthFragment

            half DepthFragment(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex GrassVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                float3 normalWS = float3(0, 1, 0);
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
