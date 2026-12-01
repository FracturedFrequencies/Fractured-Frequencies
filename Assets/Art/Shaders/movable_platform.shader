Shader "Custom/movable_platform"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
	m("m", Float) = 1.0
	n("n", Float) = 2.0
	L("L", Float) = 2.0
	threshhold("threshhold", Float) = 0.95
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
		float m, n, L, threshhold;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
		    float2 tex_coord = 2.0 * IN.uv - 1.0;
		    float chladni = 1.0 - abs(cos(n * PI * tex_coord.x / L) * cos(m * PI * tex_coord.y / L) - cos(m * PI * tex_coord.x / L) * cos(n * PI * tex_coord.y / L)) / 2;
		    chladni = chladni > threshhold ? (chladni - threshhold) / (1 - threshhold) : 0.0;
		    half4 color = { chladni, 0, 0, 1};
		    return color;
            }
            ENDHLSL
        }
    }
}
