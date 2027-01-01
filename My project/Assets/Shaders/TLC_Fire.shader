// Flames on a few flat cards that turn to the eye. uv: x across, y up. _Amount 0...1 = how high the fire burns.
Shader "TLC/Fire"
{
    Properties { _Amount("Fire", Range(0,1.6)) = 1  _Seed("Seed", Float) = 0  _Speed("Speed", Float) = 1  _Bright("Bright", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half _Amount, _Seed, _Speed, _Bright; CBUFFER_END
            float H(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float N(float2 x) { float2 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(lerp(H(i), H(i + float2(1,0)), f.x), lerp(H(i + float2(0,1)), H(i + float2(1,1)), f.x), f.y); }
            struct I { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            I V(float4 v : POSITION, float2 uv : TEXCOORD0) { I o; o.cs = TransformObjectToHClip(v.xyz); o.uv = uv; return o; }
            half4 P(I i) : SV_Target
            {
                float t = _Time.y * _Speed; float2 u = i.uv; float2 q = float2(u.x * 3.2 + _Seed * 7.0, u.y * 1.7 - t * 1.55);
                float a = N(q + N(q * 1.7 + 3.0) * 0.8), b = N(q * 2.6 + float2(0, -t * 1.1)), c = N(q * 5.7 + float2(0, -t * 1.7));
                float n = a * 0.55 + b * 0.30 + c * 0.15;
                float side = 1.0 - pow(abs(u.x - 0.5) * 2.0, 2.6), up = u.y / max(0.05, _Amount);
                float f = saturate((n * 1.55 + 0.30 - up * 1.18) * side * 1.9) * smoothstep(0.0, 0.07, u.y) * step(0.01, _Amount);
                f = smoothstep(0.08, 0.95, f);
                half3 col = lerp(half3(0.75, 0.055, 0.004), half3(1.9, 0.52, 0.06), smoothstep(0.15, 0.6, f));
                col = lerp(col, half3(2.7, 1.65, 0.62), smoothstep(0.62, 1.0, f));
                return half4(col * f * _Bright, f * 0.55);
            }
            ENDHLSL
        }
    }
}
