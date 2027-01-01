// Small things in the air and on the ground (particles), lit by the headlamp and the nearest lamps:
// 0 vapour (breath, mist, steam)   1 water drop   2 fly / moth   3 cockroach seen from above
Shader "TLC/Air"
{
    Properties { _Kind ("Kind", Float) = 0 _Ambient ("Light without a lamp", Range(0,1)) = 0.02 _Gain ("Gain", Range(0,4)) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TLC_AirLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Kind; float _Ambient; float _Gain;
            CBUFFER_END
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert (A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.uv = i.uv;
                float d = distance(o.w, _WorldSpaceCameraPos);
                o.c = i.c; o.c.rgb *= (_Ambient + TLC_AirLight(o.w)) * _Gain;
                if (_Kind < 0.5) o.c.a *= saturate((d - 0.18) * 1.6);
                o.c.a *= exp2(-(d * unity_FogParams.x) * (d * unity_FogParams.x)); return o;
            }
            float h (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float n (float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h(i), h(i + float2(1,0)), f.x), lerp(h(i + float2(0,1)), h(i + 1), f.x), f.y); }
            float4 frag (V i) : SV_Target
            {
                float2 q = i.uv * 2 - 1; float a;
                if (_Kind < 0.5)
                {
                    float r = saturate(1 - dot(q, q)); float s = n(i.uv * 3.1 + i.w.xz * 0.7 + _Time.y * 0.07) * 0.65 + n(i.uv * 7.3 - _Time.y * 0.11) * 0.35;
                    a = r * r * saturate(s * 1.7 - 0.25);
                }
                else if (_Kind < 1.5) a = pow(saturate(1 - abs(q.x)), 1.5) * saturate(1 - q.y * q.y);
                else if (_Kind < 2.5)
                {   // a dark body between two blurred wings
                    float body = saturate((1 - dot(q / float2(0.34, 0.62), q / float2(0.34, 0.62))) * 3);
                    float2 g = float2(abs(q.x) - 0.50, q.y - 0.16); float wing = saturate((1 - dot(g / float2(0.48, 0.36), g / float2(0.48, 0.36))) * 2) * (0.30 + 0.25 * h(float2(floor(_Time.y * 30), i.w.x * 50)));
                    i.c.rgb *= lerp(2.2, 0.16, body); a = max(body, wing);
                }
                else
                {   // head up: oval body, wing seam, six legs, two feelers
                    float body = 1 - smoothstep(0.85, 1.0, length(q / float2(0.30, 0.60)));
                    float legs = 0;
                    [unroll] for (int k = -1; k <= 1; k++) { float y = k * 0.24 + abs(q.x) * (k * 0.55) + 0.05 * sin(_Time.y * 60 + k * 2 + (q.x > 0 ? 3 : 0)); legs = max(legs, (1 - smoothstep(0.03, 0.06, abs(q.y - y))) * step(abs(q.x), 0.80)); }
                    float feel = (1 - smoothstep(0.02, 0.045, abs(abs(q.x) - (q.y - 0.5) * 0.7))) * step(0.52, q.y);
                    a = saturate(body + legs * 0.85 + feel * 0.7);
                    float shine = body * saturate(1 - length((q - float2(0.07, 0.05)) / float2(0.13, 0.42)));
                    i.c.rgb *= 0.45 + shine * 1.9 - 0.25 * body * (1 - smoothstep(0.0, 0.03, abs(q.x))) * step(q.y, 0.25);
                }
                a *= i.c.a; return float4(max(0, i.c.rgb) * a, a);
            }
            ENDHLSL
        }
    }
}
