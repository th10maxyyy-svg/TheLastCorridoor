// Blood on floors and walls, made of noise: a pool, a smear where somebody was dragged, drops, or a picture (hand prints).
// A flat square (uv 0..1) a few millimetres in front of the surface. Fresh blood is thick and wet, old blood is brown and dry.
Shader "TLC/Blood"
{
    Properties
    {
        [Enum(Pool,0,Smear,1,Drops,2,Picture,3,Trail,4,Hand,5,Runs,6)] _Kind("Kind", Float) = 0
        _BaseMap("Picture (alpha)", 2D) = "white" {}
        _Seed("Which one", Float) = 0
        _Old("Old", Range(0,1)) = 0
        _Run("Runs down (walls)", Range(0,1)) = 0
        _Amount("Amount", Range(0,1)) = 1
        _Paint("Painted with a finger: bright and dull", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-60" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment P
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half _Kind, _Seed, _Old, _Run, _Amount, _Paint;
            CBUFFER_END
            struct A { float4 v : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; };
            struct I { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; float3 t : TEXCOORD3; float3 b : TEXCOORD4; half fog : TEXCOORD5; float2 size : TEXCOORD6; };
            float H(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float N(float2 x) { float2 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1,0)), f.x), lerp(H(i + float2(0,1)), H(i + float2(1,1)), f.x), f.y); }
            float F(float2 p) { return N(p) * 0.55 + N(p * 2.1 + 7.3) * 0.3 + N(p * 4.6 + 3.1) * 0.15; }

            I V(A a)
            {
                I o; o.ws = TransformObjectToWorld(a.v.xyz); o.cs = TransformWorldToHClip(o.ws); o.uv = a.uv;
                o.n = TransformObjectToWorldNormal(a.n); o.t = TransformObjectToWorldDir(a.t.xyz); o.b = cross(o.n, o.t) * a.t.w;
                o.size = float2(length(TransformObjectToWorldDir(float3(1,0,0), false)), length(TransformObjectToWorldDir(float3(0,1,0), false)));
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            // how thick the blood is here (0 none ... 1)
            float Thick(float2 uv, float2 size)
            {
                float2 s = float2(_Seed * 3.17, _Seed * 7.31), m = uv * size;                      // m = metres
                float2 c = uv * 2.0 - 1.0;
                float edge = saturate((1.0 - max(abs(c.x), abs(c.y))) * 6.0);
                float r = 0.0, far = saturate(fwidth(m.x) * 40.0 - 0.35);
                if (_Kind > 5.5)
                {
                    // it runs down from the upper edge; "amount" = how far it has come
                    float y0 = (1.0 - uv.y) * size.y;
                    for (int k6 = 0; k6 < 2; k6++)
                    {
                        float n6 = k6 == 0 ? 46.0 : 83.0, wob = 0.0035 * (N(float2(y0 * 34.0, k6 * 5.0) + s) - 0.5) + 0.006 * (N(float2(y0 * 9.0, k6 * 9.0) + s) - 0.5);
                        float x = m.x + wob, col = floor(x * n6), h = H(float2(col, k6) + s), h2 = H(float2(col, k6 + 4.0) + s), y = y0 - size.y * 0.42 * H(float2(col, k6 + 8.0) + s) * h2;
                        float mid = 1.0 - abs(((col + 0.5) / n6) / size.x * 2.0 - 1.0);
                        float len = size.y * saturate((0.25 + 0.95 * h2) * saturate(mid * 1.6)) * smoothstep(h * 0.35, 1.0, _Amount) * step(0.22, h);
                        float w = (k6 == 0 ? 0.0042 : 0.0024) * (0.7 + 0.6 * h), dx = abs(frac(x * n6) - 0.5) / n6;
                        float bulb = length(float2(dx, (y - len) * 0.7));
                        r = max(r, max(smoothstep(w, w * 0.45, dx) * step(y, len) * smoothstep(0.0, 0.012, y) * 0.8, smoothstep(w * 1.7, w * 0.6, bulb)) * step(0.004, len));
                    }
                    return r * smoothstep(0.0, 0.2, _Amount) * smoothstep(0.0, 0.03, uv.y);
                }
                if (_Kind > 4.5)
                {
                    // a hand that was pressed against the wall and slid down (the square is 1 : 1.6)
                    float2 q = (uv - float2(0.5, 0.66)) * float2(0.30, 0.48);
                    q += (float2(N(m * 60.0 + s), N(m * 60.0 + s + 9.0)) - 0.5) * 0.006;
                    float d = length(q * float2(1.0, 0.9)) - 0.044;
                    float2 tip[5] = { float2(-0.082, 0.030), float2(-0.040, 0.108), float2(-0.008, 0.124), float2(0.024, 0.114), float2(0.054, 0.084) };
                    float2 root[5] = { float2(-0.040, -0.012), float2(-0.030, 0.040), float2(-0.008, 0.046), float2(0.014, 0.042), float2(0.034, 0.030) };
                    for (int k5 = 0; k5 < 5; k5++)
                    {
                        float2 t5 = tip[k5] + (float2(H(s + k5), H(s + k5 + 5.0)) - 0.5) * 0.02, pa = q - root[k5], ba = t5 - root[k5];
                        d = min(d, length(pa - ba * saturate(dot(pa, ba) / dot(ba, ba))) - 0.0095);
                    }
                    float press = F(m * 38.0 + s), hollow = smoothstep(-0.045, -0.012, d);
                    r = smoothstep(0.003, -0.004, d) * smoothstep(0.20, 0.55, press + 0.30 * hollow);
                    float slide = smoothstep(0.062, 0.03, abs(q.x + 0.018 * (N(float2(uv.y * 5.0, 2.0) + s) - 0.5))) * step(q.y, 0.02) * smoothstep(0.02, 0.34, uv.y);
                    r = max(r, slide * smoothstep(0.50, 0.78, F(float2(m.x * 90.0, m.y * 2.0) + s)) * 0.8);
                    return r * _Amount;
                }
                if (_Kind > 3.5)
                {
                    // a trail: uv.y counts metres and never ends
                    m = float2(uv.x * 0.48, uv.y); c = float2(uv.x * 2.0 - 1.0, 0.0); edge = saturate((1.0 - abs(c.x)) * 6.0);
                    float side = abs(c.x + 0.45 * (N(float2(uv.y * 1.7, 1.0) + s) - 0.5)), streak = F(float2(m.x * 46.0, m.y * 1.5) + s), thin = F(float2(m.x * 14.0, m.y * 0.9) + s);
                    r = smoothstep(0.24, 0.62, (1.0 - side * 1.1) * (0.5 + streak) * (0.5 + thin * 0.9));
                }
                else if (_Kind < 0.5)
                {
                    float a = atan2(c.y, c.x);
                    float w = 0.62 + 0.30 * (N(float2(cos(a), sin(a)) * 1.7 + s) - 0.5) + 0.10 * (F(m * 7.0 + s) - 0.5);
                    r = smoothstep(0.0, 0.16, w - length(c));
                    float2 g = m * 9.0 + s, id = floor(g); float2 o = float2(H(id), H(id + 7.7)) * 0.6 + 0.2;          // drops round it
                    float dr = 0.07 + 0.26 * H(id + 3.3) * step(0.62, H(id + 1.9));
                    r = max(r, smoothstep(0.0, 0.09, dr - length(frac(g) - o)) * step(0.62, H(id + 1.9)) * step(length(c), 0.98));
                }
                else if (_Kind < 1.5)
                {
                    // dragged: wet where he lay, then thinner and thinner, torn into streaks
                    float side = abs(c.x + 0.42 * (N(float2(uv.y * 2.3, 1.0) + s) - 0.5));
                    float streak = lerp(F(float2(m.x * 52.0, m.y * 1.3) + s), 0.5, far), thin = F(float2(m.x * 15.0, m.y * 0.8) + s * 2.0), gap = F(m * float2(8.0, 4.5) + s * 3.0);
                    float dry = smoothstep(0.05, 1.0, uv.y + (thin - 0.5) * 0.5);
                    r = smoothstep(0.36 + 0.26 * dry, 0.80 + 0.12 * dry, (1.0 - smoothstep(0.15, 0.98, side)) * 0.66 + (streak - 0.5) * 0.85 + (thin - 0.5) * 0.65 + (gap - 0.5) * 0.45);
                    r *= smoothstep(0.0, 0.10, uv.y + (streak - 0.5) * 0.12) * smoothstep(1.0, 0.80, uv.y + (streak - 0.5) * 0.4);
                }
                else if (_Kind < 2.5)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        float2 g = m * (7.0 + 9.0 * k) + s * (k + 1), id = floor(g); float2 o = float2(H(id), H(id + 7.7)) * 0.5 + 0.25;
                        float on = step(0.55 + 0.35 * dot(c, c), H(id + 1.9));
                        float2 q = frac(g) - o; q.y *= lerp(1.0, 0.55, _Run);
                        r = max(r, on * smoothstep(0.0, 0.08, 0.05 + 0.24 * H(id + 3.3) - length(q)));
                    }
                }
                else r = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw).a * saturate(0.35 + 1.2 * F(m * 26.0 + s));
                // it runs down the wall
                if (_Run > 0.0)
                {
                    float col = floor(m.x * 30.0), h = H(float2(col, _Seed)), h2 = H(float2(col, _Seed + 4.0));
                    float top = 0.62 + 0.18 * (N(float2(m.x * 6.0, _Seed)) - 0.5), len = 0.15 + 0.5 * h2;
                    float x = abs(frac(m.x * 30.0) - 0.5 + 0.25 * (N(float2(m.y * 5.0, col)) - 0.5));
                    float line1 = step(0.62, h) * smoothstep(0.30, 0.12, x) * smoothstep(top - len, top - len + 0.02, uv.y) * step(uv.y, top) * step(abs(c.x), 0.62);
                    r = max(r, line1 * _Run * 0.85);
                }
                return r * edge * _Amount;
            }

            half4 P(I i) : SV_Target
            {
                if (_Kind > 3.5 && _Kind < 4.5) i.size = float2(0.48, 1.0);
                float2 e = 0.004 / max(0.05, i.size);
                float h = Thick(i.uv, i.size);
                clip(h - 0.02);
                float hx = Thick(i.uv + float2(e.x, 0), i.size), hy = Thick(i.uv + float2(0, e.y), i.size);
                float3 n = normalize(i.n - (normalize(i.t) * (hx - h) + normalize(i.b) * (hy - h)) * 0.55 * (1.0 - 0.7 * _Old));
                float v = F(i.uv * i.size * 17.0 + _Seed);
                half3 fresh = lerp(half3(0.155, 0.004, 0.004), half3(0.045, 0.001, 0.002), saturate(h * 0.9 + (v - 0.5)));
                half3 old = lerp(half3(0.085, 0.022, 0.012), half3(0.028, 0.009, 0.007), saturate(h + (v - 0.5) * 1.4));
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = InitializeInputDataFog(float4(i.ws, 1.0), i.fog);
                d.bakedGI = SampleSH(n); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = half4(1,1,1,1);
                SurfaceData f = (SurfaceData)0;
                f.albedo = lerp(lerp(fresh, old, _Old), half3(0.34, 0.016, 0.012) * (0.55 + 0.75 * v), _Paint); f.smoothness = lerp(lerp(0.62 + 0.32 * h, 0.22 + 0.2 * v, _Old), 0.18, _Paint); f.occlusion = 1; f.alpha = 1;
                half4 o = UniversalFragmentPBR(d, f);
                o.rgb = MixFog(o.rgb, d.fogCoord);
                o.a = saturate(smoothstep(0.02, 0.3, h) * lerp(0.97, 0.78 + 0.2 * v, _Old));
                return o;
            }
            ENDHLSL
        }
    }
}
