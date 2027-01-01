// The inside of a vein (studio intro): wet red flesh that pulls together at every heart beat, and the blood cells that rush through it.
Shader "TLC/Vein"
{
    Properties
    {
        _Noise("Noise (RG normal, B height, A thin ridges)", 2D) = "gray" {}
        _Cells("0 wall, 1 blood cells", Float) = 0
        _Flow("Flow", Float) = 0
        _Beat("Beat", Range(0,1)) = 0
        _Wave("Where the beat is (z)", Float) = 0
        _Light("Light", Float) = 1
        _Far("Cells come from", Float) = 44
        [Enum(UnityEngine.Rendering.CompareFunction)] _Comp("Stencil", Float) = 8
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            Stencil { Ref 1 Comp [_Comp] }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
            float4 _Noise_ST; float _Cells, _Flow, _Beat, _Wave, _Light, _Far, _Comp, _Cull;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 t : TEXCOORD2; float2 uv : TEXCOORD3; float z : TEXCOORD4; };

            float2 Bend(float z) { float k = smoothstep(1.0, 10.0, z); return float2(1.5 * sin(z * 0.23), 1.1 * sin(z * 0.17 + 1.3) - 1.0) * k; }
            float Squeeze(float z) { float d = (z - _Wave) * 0.42; return exp(-d * d) * smoothstep(0.7, 4.0, z); }
            float3 Turn(float3 p, float3 ax, float a) { float s, c; sincos(a, s, c); return p * c + cross(ax, p) * s + ax * dot(ax, p) * (1 - c); }

            V vert(A i)
            {
                V o; float3 p = i.p.xyz, n = i.n, t = float3(-n.y, n.x, 0);
                if (_Cells > 0.5)
                {
                    float z = _Far * frac(i.c.x - _Flow * (0.75 + 0.5 * frac(i.c.y * 7.1))) + 1.5;
                    float3 ax = normalize(float3(sin(i.c.y * 40.0), cos(i.c.y * 57.0), sin(i.c.y * 91.0) + 0.2)); float a = i.c.y * 30.0 + _Flow * 22.0 * (0.4 + frac(i.c.y * 3.3));
                    float s = (0.10 + 0.07 * frac(i.c.y * 13.7)) * smoothstep(2.5, 7.0, z) * smoothstep(0.0, 4.0, _Far + 1.5 - z);
                    p = Turn(p, ax, a) * s; n = Turn(n, ax, a); t = Turn(t, ax, a);
                    float an = i.c.w + _Flow * 1.3; p += float3(float2(cos(an), sin(an)) * i.c.z * (1.0 - 0.10 * Squeeze(z)), z);
                }
                else
                {
                    float k = smoothstep(1.0, 6.0, p.z), a = i.uv.x * 6.2832;
                    float lump = sin(a * 2.0 + p.z * 0.6) * 0.05 + sin(a * 3.0 - p.z * 0.9 + 2.0) * 0.04 + sin(p.z * 1.9 + sin(a) * 1.4) * 0.035;
                    p.xy *= 1.0 + k * lump - 0.17 * Squeeze(p.z);
                }
                p.xy += Bend(p.z);
                o.w = TransformObjectToWorld(p); o.n = TransformObjectToWorldNormal(n); o.t = TransformObjectToWorldDir(t); o.uv = i.uv; o.z = p.z; o.p = TransformWorldToHClip(o.w); return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 v = _WorldSpaceCameraPos - i.w; float d = length(v); v /= max(d, 1e-4);
                float3 n = normalize(i.n); half squeeze = Squeeze(i.z);
                float3 l = _WorldSpaceCameraPos + float3(0.22, 0.34, 0.1) - i.w; float ld = length(l); l /= max(ld, 1e-4); half att = _Light / (1.0 + 0.16 * ld * ld);
                half3 deep = half3(0.16, 0.004, 0.006), c;
                if (_Cells > 0.5)
                {
                    half rim = pow(1.0 - saturate(dot(n, v)), 2.0), dif = saturate(dot(n, l) * 0.7 + 0.3), sp = pow(saturate(dot(n, normalize(l + v))), 40.0);
                    c = half3(0.40, 0.006, 0.005) * dif * dif * att * 0.75 + half3(0.55, 0.020, 0.010) * rim * att * 0.40 + sp * att * half3(1.0, 0.45, 0.35) * 0.35;
                }
                else
                {
                    float2 uv = float2(i.uv.x * 3.0, i.z * 0.32);
                    half4 a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv), b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * float2(3.0, 2.6) + 0.37);
                    float3 t = normalize(i.t), bt = float3(0, 0, 1); half2 g = (a.rg - 0.5) * 1.5 + (b.rg - 0.5) * 0.8; g.y += 0.30 * sin(i.z * 5.0 + a.b * 9.0);         // folds round the tube
                    n = normalize(n + t * g.x + bt * g.y);
                    half dif = saturate(dot(n, l) * 0.8 + 0.2), fr = pow(1.0 - saturate(dot(n, v)), 3.0); half3 hv = normalize(l + v); half nh = saturate(dot(n, hv));
                    half vess = saturate(a.a * 1.6) * 0.75 + b.a * 0.25;                                                                                                 // fine vessels in the wall
                    half3 flesh = lerp(half3(0.34, 0.022, 0.014), half3(0.085, 0.003, 0.005), saturate(a.b * 1.9 - 0.45)); flesh = lerp(flesh, half3(0.10, 0.002, 0.006), vess);
                    c = flesh * dif * dif * att * 0.95 + (pow(nh, 110.0) * 0.75 + pow(nh, 16.0) * 0.035) * att * att * half3(1.0, 0.60, 0.50);
                    c += half3(0.55, 0.018, 0.006) * (squeeze * 0.42 * (0.15 + a.b * b.b * 1.6) + fr * 0.05 * att);                                                                    // the light of the blood behind the wall
                    c += half3(0.9, 0.06, 0.02) * vess * squeeze * 0.35;
                }
                half fog = exp(-d * 0.13); c = lerp(deep * 0.05 * _Light, c, fog);
                return half4(c * smoothstep(0.02, 0.35, d) , 1);
            }
            ENDHLSL
        }
    }
}
