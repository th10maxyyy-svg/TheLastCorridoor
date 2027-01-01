// Old cast iron, fire-brick and burning coal. Everything comes from noise, so there are no pictures to load (light for weak PCs).
// Vertex colour: r = gets hot first, g = soot, b = worn edge
Shader "TLC/Iron"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.10,0.10,0.105,1)
        [Enum(Iron,0,Firebrick,1,Coal,2,Brass,3)] _Kind("What it is", Float) = 0
        _Rust("Rust", Range(0,1)) = 0.5
        _Smoothness("Smooth", Range(0,1)) = 0.42
        _Metallic("Metal", Range(0,1)) = 0.75
        _Heat("Heat", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor; half _Kind, _Rust, _Smoothness, _Metallic, _Heat;
        CBUFFER_END
        float H(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float N(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(H(i), H(i + float3(1,0,0)), f.x), lerp(H(i + float3(0,1,0)), H(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(H(i + float3(0,0,1)), H(i + float3(1,0,1)), f.x), lerp(H(i + float3(0,1,1)), H(i + float3(1,1,1)), f.x), f.y), f.z);
        }
        // (turned, so that the grid of the noise never lies along an edge)
        static const float3x3 T = float3x3(0.36, 0.48, -0.80, -0.80, 0.60, 0.0, 0.48, 0.64, 0.60);
        float F(float3 p) { p = mul(T, p); return N(p) * 0.62 + N(p * 2.7 + 7.3) * 0.38; }
        half3 Glow(half h) { return half3(1.0, 0.18, 0.02) * h * h * 1.7 + half3(1.0, 0.62, 0.18) * h * h * h * h * 2.6; }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment P
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 v : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct I { float4 cs : SV_POSITION; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; float3 os : TEXCOORD3; float3 no : TEXCOORD4; half fog : TEXCOORD5; half4 c : COLOR; };

            I V(A a)
            {
                I o; o.ws = TransformObjectToWorld(a.v.xyz); o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(a.n); o.os = a.v.xyz; o.no = a.n; o.fog = ComputeFogFactor(o.cs.z); o.c = a.c;
                return o;
            }

            half4 P(I i) : SV_Target
            {
                float3 p = i.os; float3 bump = 0;
                half3 c = _BaseColor.rgb; half wet = _Smoothness, metal = _Metallic, hot = _Heat * i.c.r, occ = 1;
                float big = F(p * 5.0 + 3.0), mid = F(p * 23.0), fine = N(mul(T, p) * 95.0 + N(p * 60.0) * 1.5);
                if (_Kind < 0.5 || _Kind > 2.5)
                {
                    // iron: cast skin, rust that runs down, bare metal where hands and boots have rubbed it
                    float3 g = mul(T, p) * 70.0; bump = (float3(N(g), N(g + 9.0), N(g + 21.0)) - 0.5) * 0.15;
                    float run = N(float3(p.x * 34.0, p.y * 2.4, p.z * 34.0));
                    half rust = smoothstep(1.05 - _Rust * 0.75, 1.32 - _Rust * 0.62, big + mid * 0.42 + run * 0.28);
                    half edge = i.c.b * smoothstep(0.28, 0.62, mid + fine * 0.25);
                    c *= 0.72 + 0.5 * mid;
                    c = lerp(c, lerp(half3(0.085, 0.030, 0.012), half3(0.20, 0.075, 0.026), fine * mid * 1.6), rust * 0.88);
                    wet = lerp(wet, 0.16, rust); metal = lerp(metal, 0.05, rust);
                    c = lerp(c, half3(0.34, 0.33, 0.32), edge * 0.62); wet = lerp(wet, 0.62, edge); metal = lerp(metal, 0.95, edge);
                }
                else if (_Kind < 1.5)
                {
                    // fire-brick: courses on the plane that faces us
                    float3 a = abs(i.no); float2 q = a.x > a.y && a.x > a.z ? p.zy : a.y > a.z ? p.xz : p.xy;
                    q /= float2(0.21, 0.068); q.x += 0.5 * fmod(abs(floor(q.y)), 2.0);
                    float2 e = abs(frac(q) - 0.5) * 2.0; half gap = smoothstep(0.80, 0.97, e.y) + smoothstep(0.93, 0.99, e.x); gap = saturate(gap);
                    float id = H(float3(floor(q), 3.0));
                    c = lerp(half3(0.115, 0.062, 0.040), half3(0.19, 0.115, 0.075), id) * (0.55 + 0.8 * mid);
                    c = lerp(c, half3(0.018, 0.016, 0.015), gap * 0.9); occ = 1.0 - gap * 0.6; wet = 0.08; metal = 0;
                    hot *= 0.55 + 0.45 * id - gap * 0.35;
                    hot *= 0.8 + 0.35 * N(float3(q * 0.6, _Time.y * 1.3));
                }
                else
                {
                    // coal: black outside, the cracks burn
                    float k = abs(N(p * 38.0) - 0.5) * 2.0;
                    float live = N(float3(p.x * 7.0, _Time.y * 0.45, p.z * 7.0));
                    c = lerp(half3(0.010, 0.010, 0.011), half3(0.05, 0.047, 0.045), mid); wet = 0.3; metal = 0;
                    hot *= saturate(1.25 - k * 1.7) * (0.35 + 0.95 * live) + 0.22 * live;
                    bump = (float3(N(p * 44.0), N(p * 44.0 + 9.0), N(p * 44.0 + 21.0)) - 0.5) * 1.2;
                }
                // soot licks up round every opening
                half soot = saturate(i.c.g * (0.62 + 0.9 * mid));
                c = lerp(c, half3(0.0085, 0.008, 0.0078), soot * 0.92); wet = lerp(wet, 0.10, soot); metal = lerp(metal, 0.0, soot);

                float3 n = normalize(i.n + TransformObjectToWorldDir(bump + 1e-5, false));
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = InitializeInputDataFog(float4(i.ws, 1.0), i.fog);
                d.bakedGI = SampleSH(n); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData f = (SurfaceData)0;
                f.albedo = c; f.smoothness = wet; f.occlusion = occ; f.alpha = 1; f.metallic = metal;
                f.emission = Glow(saturate(hot) * (0.86 + 0.28 * mid));
                half4 o = UniversalFragmentPBR(d, f);
                o.rgb = MixFog(o.rgb, d.fogCoord); o.a = 1;
                return o;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 V(float4 v : POSITION, float3 n : NORMAL) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(v.xyz), wn = TransformObjectToWorldNormal(n);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 l = normalize(_LightPosition - ws);
                #else
                    float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, wn, l)));
            }
            half4 P() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            float4 V(float4 v : POSITION) : SV_POSITION { return TransformObjectToHClip(v.xyz); }
            half4 P(float4 cs : SV_POSITION) : SV_Target { return cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            struct I { float4 cs : SV_POSITION; float3 n : TEXCOORD1; };
            I V(float4 v : POSITION, float3 n : NORMAL) { I o; o.cs = TransformObjectToHClip(v.xyz); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 P(I i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
