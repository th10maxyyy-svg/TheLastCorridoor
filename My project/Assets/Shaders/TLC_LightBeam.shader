// The light of the projector in the dusty air (soft slices, added on top of the picture).
Shader "TLC/Light Beam"
{
    Properties { _Color ("Colour", Color) = (0.75, 0.82, 1, 1) _Strength ("Strength", Range(0,1)) = 0.06 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Blend One One ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float _Strength;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 uv : TEXCOORD0; };   // z = 0 at the lens, 1 at the screen
            struct V { float4 p : SV_POSITION; float3 uv : TEXCOORD0; };
            V vert (A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; return o; }
            float h2 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise (float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h2(i), h2(i + float2(1,0)), f.x), lerp(h2(i + float2(0,1)), h2(i + 1), f.x), f.y); }
            float4 frag (V i) : SV_Target
            {
                float2 e = abs(i.uv.xy - 0.5) * 2;
                float soft = saturate((1 - max(e.x, e.y)) * 3);
                float size = lerp(0.6, 5, i.uv.z);
                float2 q = i.uv.xy * size;
                float smoke = noise(q * 1.6 + float2(_Time.y * 0.10, -_Time.y * 0.06) + i.uv.z * 17) * 0.7 + noise(q * 4.3 - _Time.y * 0.12 + i.uv.z * 31) * 0.3;
                float specks = smoothstep(0.985, 1.0, noise(q * 34 + float2(_Time.y * 0.5, i.uv.z * 91 + _Time.y * 0.2))) * 3;
                float rays = 0.7 + 0.6 * noise(float2(i.uv.x * 7 + _Time.y * 0.7, floor(_Time.y * 16) * 0.13));
                float s = soft * (smoke * rays + specks) * lerp(1.0, 0.25, i.uv.z);
                return float4(_Color.rgb * (_Strength * s), 0);
            }
            ENDHLSL
        }
    }
}
