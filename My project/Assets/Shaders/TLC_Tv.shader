// The picture tube of an old television: it opens as a bright line, then snow - and now and then a face behind the snow.
Shader "TLC/Tv"
{
    Properties { _Face ("Face", 2D) = "black" {} _Power ("On", Range(0,1)) = 0 _Show ("Face shows", Range(0,1)) = 0 _Glow ("Glow", Range(0,6)) = 1.6 _Tint ("Tube", Color) = (0.74, 0.92, 0.86, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Back
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Face); SAMPLER(sampler_Face);
            CBUFFER_START(UnityPerMaterial)
                float4 _Face_ST; float _Power, _Show, _Glow; float4 _Tint;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert (A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.uv = i.uv; return o; }
            float h (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float4 frag (V i) : SV_Target
            {
                float t = _Time.y, step1 = floor(t * 24); float2 c = i.uv * 2 - 1;
                c *= 1 + 0.06 * dot(c, c);                                        // the glass bulges
                float round1 = saturate((1 - pow(abs(c.x), 7) - pow(abs(c.y), 7)) * 6);
                float open = _Power < 0.5 ? smoothstep(0, 1, 1 - abs(c.y) / max(0.012, _Power * 0.5)) * 2.2 : 1;   // the bright line that opens
                float line1 = h(float2(floor(c.y * 90), step1)) - 0.5;
                float roll = frac(c.y * 0.5 + t * 0.21); float bar = smoothstep(0.0, 0.05, roll) * smoothstep(0.30, 0.10, roll);
                float2 u = c; u.x += line1 * (0.02 + 0.16 * bar);
                float snow = h(floor(u * float2(150, 112)) + step1 * 7.1); snow = snow * snow * 0.75 + 0.05;
                float2 f = u * 0.5 + 0.5; f = (f - 0.5) * (0.94 - 0.03 * sin(t * 7)) + 0.5; f.y += (h(float2(step1, 3)) > 0.86 ? 0.07 : 0);
                float face = SAMPLE_TEXTURE2D(_Face, sampler_Face, f).r;
                float v = lerp(snow, face * 1.25 + snow * 0.22, _Show);
                v *= 0.80 + 0.20 * sin(c.y * 330); v *= 1 + bar * 0.5; v *= 1 - 0.35 * dot(c, c) * 0.5; v *= 0.9 + 0.1 * h(float2(step1, 9));
                float d = distance(i.w, _WorldSpaceCameraPos) * unity_FogParams.x;
                float a = round1 * saturate(_Power * 3) * (_Power < 0.5 ? saturate(open) : 1);
                return float4(_Tint.rgb * v * open * _Glow * a * exp2(-d * d), a);
            }
            ENDHLSL
        }
    }
}
