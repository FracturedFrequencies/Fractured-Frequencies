// Updates the grass trample map used by Grass.shader (blitted every frame by GrassField.cs).
// Texel layout: rg = bend direction * strength, b = strength (0..1.5, values above 1 keep the
// grass flat for a moment before it starts to recover).
Shader "Hidden/FracturedFrequencies/GrassTrample"
{
    Properties
    {
        _MainTex ("Previous Trample Map", 2D) = "black" {}
    }

    SubShader
    {
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _GrassTrampleRect;   // xy = world min (x, z), zw = 1 / world size
            float4 _GrassTrails[8];     // xy = foot (x, z), z = radius, w = move angle
            float _GrassTrailCount;
            float _GrassTrampleDecay;

            float4 frag(v2f_img i) : SV_Target
            {
                float4 prev = tex2D(_MainTex, i.uv);
                float strength = max(prev.z - _GrassTrampleDecay, 0.0);
                float prevVisible = saturate(prev.z);
                float2 dir = prevVisible > 0.0001 ? prev.xy / prevVisible : float2(0, 0);

                float2 worldXZ = _GrassTrampleRect.xy + i.uv / _GrassTrampleRect.zw;
                int count = (int)_GrassTrailCount;
                for (int k = 0; k < 8; k++)
                {
                    if (k >= count) break;
                    float4 trail = _GrassTrails[k];
                    float2 d = worldXZ - trail.xy;
                    float dist = length(d);
                    float f = 1.0 - smoothstep(trail.z * 0.35, trail.z, dist);
                    float stamped = 1.5 * f;
                    if (stamped > strength)
                    {
                        float2 move = float2(cos(trail.w), sin(trail.w));
                        float2 outward = d / max(dist, 0.001);
                        dir = normalize(move + outward * 0.8 + 0.0001);
                        strength = stamped;
                    }
                }

                float visible = saturate(strength);
                return float4(dir * visible, strength, 0);
            }
            ENDCG
        }
    }
}
