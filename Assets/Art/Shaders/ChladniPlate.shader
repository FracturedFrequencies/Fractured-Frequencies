// Draws a Chladni figure on a flat plate (Plane / Quad, UV 0..1) without any particles.
// Same formula as the Desmos graph with phi = rho = pi/2 and the same as PatternCloud.vfx:
//     f(u, v) = A * sin(N*pi*u) * sin(M*pi*v) + B * sin(M*pi*u) * sin(N*pi*v)
// The nodal lines (f = 0) are drawn with a constant width using the distance estimate |f| / |grad f|,
// so lines stay crisp everywhere and nothing jitters. Driven at runtime by ChladniPlate.cs.
Shader "FracturedFrequencies/ChladniPlate"
{
    Properties
    {
        [Header(Pattern)]
        _N ("N", Float) = 5
        _M ("M", Float) = 7
        _A ("A", Float) = 0.6
        _B ("B", Float) = 1
        _Agitation ("Agitation (set by script)", Range(0, 1)) = 0

        [Header(Lines)]
        _LineWidth ("Line Width (UV)", Range(0.0005, 0.03)) = 0.006
        _Feather ("Edge Softness", Range(0.5, 3)) = 1
        _LineColor ("Line Color", Color) = (1, 0.97, 0.93, 1)
        _GrainDensity ("Sand Grain Density", Range(50, 2000)) = 700
        _GrainAmount ("Sand Grain Amount", Range(0, 1)) = 0.5

        [Header(Glow)]
        [HDR] _GlowColor ("Glow Color", Color) = (1, 0.56, 0.81, 1)
        _GlowWidth ("Glow Width (UV)", Range(0, 0.08)) = 0.02
        _GlowStrength ("Glow Strength", Range(0, 1)) = 0.35

        [Header(Plate)]
        _PlateColor ("Plate Color (alpha 0 = only lines over the floor)", Color) = (0.106, 0.078, 0.286, 0)
        _BorderFade ("Border Fade (UV)", Range(0, 0.1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ChladniUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _N, _M, _A, _B, _Agitation;
                float _LineWidth, _Feather, _GrainDensity, _GrainAmount;
                float4 _LineColor, _GlowColor, _PlateColor;
                float _GlowWidth, _GlowStrength, _BorderFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float nu = _N * PI * uv.x, mu = _M * PI * uv.x;
                float nv = _N * PI * uv.y, mv = _M * PI * uv.y;
                float snu = sin(nu), cnu = cos(nu), smu = sin(mu), cmu = cos(mu);
                float snv = sin(nv), cnv = cos(nv), smv = sin(mv), cmv = cos(mv);

                // Field value and its analytic gradient.
                float f = _A * snu * smv + _B * smu * snv;
                float dfu = PI * (_A * _N * cnu * smv + _B * _M * cmu * snv);
                float dfv = PI * (_A * _M * snu * cmv + _B * _N * smu * cnv);

                // Approximate distance (in UV units) to the nearest nodal line.
                float dist = abs(f) / max(length(float2(dfu, dfv)), 1e-3);

                // While the pattern is changing the "sand" is loose: lines get wider and fainter.
                float width = _LineWidth * (1.0 + 0.6 * _Agitation);
                float aa = max(fwidth(dist) * _Feather, 1e-5);
                float core = 1.0 - smoothstep(width - aa, width + aa, dist);

                // Static sand grains: denser close to the line, none far away. Static noise = no flicker.
                float n = Hash21(floor(uv * _GrainDensity));
                float halo = 1.0 - smoothstep(width, width * (3.0 + 0.8 * _Agitation), dist);
                float grains = step(1.0 - halo * halo, n);
                float sand = max(core * lerp(1.0, 0.65 + 0.35 * n, _GrainAmount), grains * _GrainAmount);
                sand *= 1.0 - 0.25 * _Agitation;

                float glow = _GlowWidth > 0 ? exp(-pow(dist / _GlowWidth, 2.0)) * _GlowStrength : 0;

                // Optional fade towards the plate border (the border itself is a nodal line for whole-number N, M).
                float edge = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                float fade = _BorderFade > 0 ? smoothstep(0.0, _BorderFade, edge) : 1.0;
                sand *= fade;
                glow *= fade;

                float3 rgb = lerp(_PlateColor.rgb, _GlowColor.rgb, saturate(glow / max(glow + _PlateColor.a, 1e-4)));
                rgb = lerp(rgb, _LineColor.rgb, sand);
                float alpha = saturate(max(max(_PlateColor.a, glow), sand * _LineColor.a));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
