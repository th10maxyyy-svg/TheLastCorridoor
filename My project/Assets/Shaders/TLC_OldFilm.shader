// The picture on the projector screen: clean and in its own colours, thrown by a warm lamp on a cloth.
// Between two films the picture melts into the light of the empty lamp and out of it again; at the end of the last one as well.
Shader "TLC/Old Film"
{
    Properties
    {
        _MainTex ("Picture (video or film camera)", 2D) = "black" {}
        _Brightness ("Lamp", Range(0,3)) = 1
        _Leader ("Only the light of the lamp (between two films)", Range(0,1)) = 0
        _Burn ("The picture melts into light (end of the last film)", Range(0,1)) = 0
        _Warm ("Warm light of the lamp", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float _Brightness, _Leader, _Burn, _Warm;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = TRANSFORM_TEX(i.uv, _MainTex); return o; }

            float h2 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise (float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(h2(i), h2(i + float2(1,0)), f.x), lerp(h2(i + float2(0,1)), h2(i + 1), f.x), f.y);
            }

            float4 frag (V i) : SV_Target
            {
                float2 q = i.uv - 0.5;
                float3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                // the lamp behind the picture
                c *= lerp(float3(1,1,1), float3(1.08, 1.0, 0.88), _Warm);
                // the empty lamp: a soft, uneven, living spot of light
                float drift = noise(i.uv * 2.6 + _Time.y * 0.16);
                float spot = exp(-dot(q, q) * 5.5);
                float3 light = float3(1.0, 0.86, 0.66) * (0.012 + 0.075 * spot) * (0.86 + 0.28 * drift);      // the end of the last film
                c = lerp(c, light * 0.035, smoothstep(0, 1, _Leader));                                      // between two films it is dark
                // the end of the last film: the light grows out of the middle, slowly, with a soft edge
                if (_Burn > 0.001)
                {
                    float n = noise(i.uv * 2.2 + 3) * 0.55 + noise(i.uv * 5) * 0.2;
                    float b = smoothstep(0, 1, saturate((_Burn * 2.1 - n - length(q) * 0.9) * 1.35));
                    c = lerp(c, light * 2.4, b);
                }
                // the cloth hangs in folds, its edge is darker
                c *= 0.93 + 0.07 * sin(i.uv.x * 34 + 2.5 * noise(i.uv * float2(3, 1.5)));
                float2 e = abs(q) * 2;
                c *= 1 - smoothstep(0.62, 1.30, length(e * e));
                return float4(max(c, 0) * _Brightness, 1);
            }
            ENDHLSL
        }
    }
}
