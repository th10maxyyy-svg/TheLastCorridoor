// The letters HOLLOWVEIN of the studio intro: worn iron and bone, over which the veins grow out of the O. No lights of the scene are needed.
// vertex colour: r = the red word, g = bevel, b = has veins
Shader "TLC/Studio Logo"
{
    Properties
    {
        _Kind("0 letters, 1 mist behind, 2 mask of the O, 3 picture in the O", Float) = 0
        _Noise("Noise", 2D) = "gray" {}
        _Veins("Veins (R how strong, G how far from the O)", 2D) = "black" {}
        _Pic("Picture", 2D) = "black" {}
        _Lit("Light", Range(0,1)) = 1
        _Grow("Veins grown", Range(0,1.2)) = 1
        _Pulse("Beat running through the veins", Float) = -1
        _Beat("Beat", Range(0,1)) = 0
        _Sweep("Light that passes (x)", Float) = -30
        _Mouth("The O (x)", Float) = -1.22
        _Glow("Glow out of the O", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _Comp("Stencil", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _Op("Stencil write", Float) = 0
        _Src("Src", Float) = 1
        _Dst("Dst", Float) = 0
        _ZW("ZWrite", Float) = 1
        _Mask("Colour mask", Float) = 15
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst] ZWrite [_ZW] ColorMask [_Mask] Cull Back
            Stencil { Ref 1 Comp [_Comp] Pass [_Op] }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise); TEXTURE2D(_Veins); SAMPLER(sampler_Veins); TEXTURE2D(_Pic); SAMPLER(sampler_Pic);
            CBUFFER_START(UnityPerMaterial)
            float4 _Veins_TexelSize; float _Kind, _Lit, _Grow, _Pulse, _Beat, _Sweep, _Mouth, _Glow, _Comp, _Op, _Src, _Dst, _ZW, _Mask;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; half4 c : COLOR; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.c = i.c; o.p = TransformWorldToHClip(o.w); return o; }

            half4 frag(V i) : SV_Target
            {
                if (_Kind > 2.5) { half3 q = SAMPLE_TEXTURE2D(_Pic, sampler_Pic, i.uv).rgb; return half4(q * _Lit, 1); }
                if (_Kind > 1.5) return 0;
                if (_Kind > 0.5)
                {
                    float2 q = i.w.xy * 0.030; half m = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, q + float2(_Time.x * 0.10, _Time.x * 0.05)).b * SAMPLE_TEXTURE2D(_Noise, sampler_Noise, q * 0.6 - float2(_Time.x * 0.07, 0.3)).b;
                    float2 e = (i.w.xy - float2(_Mouth * 0.4, 0.2)) / float2(17.0, 7.5); half r = saturate(1.0 - dot(e, e)); r *= r;
                    return half4((half3(0.050, 0.052, 0.060) * _Lit + half3(0.20, 0.012, 0.006) * (0.25 + _Beat) * _Glow * exp(-abs(i.w.x - _Mouth) * 0.16)) * m * m * r * 0.42, 1);
                }
                float3 n = normalize(i.n), v = normalize(_WorldSpaceCameraPos - i.w); half red = i.c.r, front = saturate(-n.z);
                float2 uv = front > 0.4 ? i.w.xy : float2(i.w.x + i.w.y * 0.3, i.w.z + i.w.y);
                half4 a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * 0.23), b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * 0.95 + 0.4);
                n = normalize(n + float3((a.rg - 0.5) * 0.35 + (b.rg - 0.5) * 0.45, 0));
                // veins on the face of the letters
                float2 q = float2((i.w.x + 10.2) / 20.4, (i.w.y + 1.7) / 3.4); half2 vt = SAMPLE_TEXTURE2D(_Veins, sampler_Veins, q).rg; half on = i.c.b * smoothstep(0.55, 0.95, front);
                float far = vt.g / max(vt.r, 0.04); half m = smoothstep(0.10, 0.45, vt.r) * on * smoothstep(far - 0.01, far + 0.03, _Grow * 1.05);
                half2 gr = half2(SAMPLE_TEXTURE2D(_Veins, sampler_Veins, q + float2(0.0011, 0)).r - SAMPLE_TEXTURE2D(_Veins, sampler_Veins, q - float2(0.0011, 0)).r, SAMPLE_TEXTURE2D(_Veins, sampler_Veins, q + float2(0, 0.0044)).r - SAMPLE_TEXTURE2D(_Veins, sampler_Veins, q - float2(0, 0.0044)).r);
                n = normalize(n - float3(gr * 1.3 * m, 0));
                half worn = saturate(a.b * 1.5 - 0.25), edge = i.c.g;
                half full = red * smoothstep(0.0, 0.25, _Grow - 0.35 - 0.02 * abs(i.w.x - _Mouth));                                   // VEIN fills with blood
                half3 alb = lerp(half3(0.27, 0.25, 0.225), half3(0.055, 0.048, 0.044), worn) * (0.65 + 0.6 * b.b); alb = lerp(alb, half3(0.36, 0.006, 0.005) * (0.35 + 1.0 * a.b), full); alb = lerp(alb, half3(0.22, 0.004, 0.005), m);
                half gl = lerp(lerp(24.0, 60.0, full), 70.0, m), ks = lerp(lerp(0.30, 0.55, full), 0.9, m) * (0.5 + b.b);
                half3 c = alb * 0.016;
                float3 l1 = normalize(float3(-0.45, 0.75, -0.62)); half d1 = saturate(dot(n, l1)); half s1 = pow(saturate(dot(n, normalize(l1 + v))), gl);
                half fall = saturate(0.55 + 0.18 * i.w.y);                                                                           // the light comes from above
                c += (alb * d1 * 0.95 + s1 * ks * 0.55) * half3(0.92, 0.96, 1.0) * fall * fall; c += edge * pow(saturate(dot(n, normalize(float3(0.75, 0.35, -0.35)))), 3.0) * half3(0.30, 0.34, 0.42) * 0.6;
                float3 l2 = float3(_Mouth, 0.1, -0.9) - i.w; float r2 = length(l2); l2 /= r2; half at = _Glow * (0.30 + 0.9 * _Beat) / (0.35 + 0.42 * r2 * r2);
                c += (alb * saturate(dot(n, l2)) * 1.6 + pow(saturate(dot(n, normalize(l2 + v))), 22.0) * 0.6) * half3(1.0, 0.13, 0.05) * at;
                half sw = exp(-pow((i.w.x + i.w.y * 0.5 - _Sweep) * 0.62, 2.0)); c += sw * (alb * 0.55 + (0.12 + edge) * ks * 0.55) * half3(1.0, 0.95, 0.9);
                half run = exp(-pow((far - _Pulse) * 7.0, 2.0)); c += m * half3(1.0, 0.10, 0.04) * (0.035 + 0.12 * _Beat + 1.5 * run) * saturate(vt.r * 1.3); c += full * half3(0.55, 0.018, 0.006) * (0.03 + 0.26 * _Beat + 0.3 * run * i.c.b);
                return half4(c * _Lit, 1);
            }
            ENDHLSL
        }
    }
}
