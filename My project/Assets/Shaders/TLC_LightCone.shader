// The light of a lamp in dusty air: a cone that is thick in the middle and has no visible edge.
Shader "TLC/Light Cone"
{
    Properties { _Color ("Colour", Color) = (1, 0.85, 0.62, 1) _Strength ("Strength", Range(0,1)) = 0.12 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Blend One One ZWrite Off Cull Front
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
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };   // uv.y: 0 at the lamp, 1 at the floor
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; };
            V vert (A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; return o; }
            float h3 (float3 p) { p = frac(p * float3(123.34, 456.21, 345.17)); p += dot(p, p + 45.32); return frac(p.x * p.y * p.z * 7.7); }
            float noise (float3 p) { float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(h3(i), h3(i + float3(1,0,0)), f.x), lerp(h3(i + float3(0,1,0)), h3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h3(i + float3(0,0,1)), h3(i + float3(1,0,1)), f.x), lerp(h3(i + float3(0,1,1)), h3(i + 1), f.x), f.y), f.z); }
            float4 frag (V i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.w);
                float facing = saturate(abs(dot(view, normalize(i.n + float3(0, 1e-4, 0)))));
                float body = facing * facing * (3 - 2 * facing);
                float along = saturate(i.uv.y / 0.06) * pow(saturate(1 - i.uv.y) + 1e-4, 1.6);
                float smoke = 0.55 + 0.9 * noise(i.w * 2.2 + float3(_Time.y * 0.11, -_Time.y * 0.17, _Time.y * 0.07)) * noise(i.w * 5.1 - _Time.y * 0.12);
                float grain = (h3(float3(i.p.xy, frac(_Time.y) * 91)) ) / 255.0;
                float s = _Strength * body * along * smoke;
                return float4(max(0, _Color.rgb * s + grain * saturate(s * 90)), 0);
            }
            ENDHLSL
        }
    }
}
