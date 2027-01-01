// Corpses, bones, guts. Everything is made of light and noise (no extra pictures needed):
//   - "wounds" cut an egg-shaped hole into cloth and skin and show wet flesh on the inside (the rest of the body stays as it is)
//   - _Soak lets blood run into cloth and skin, _Vein turns it into guts, _Dirt makes old bone
Shader "TLC/Flesh"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
        [MainColor] _BaseColor("Colour", Color) = (1,1,1,1)
        _Smoothness("Wet", Range(0,1)) = 0.25
        _Soak("Blood in it", Range(0,1)) = 0
        _SoakScale("Size of the stains", Float) = 5
        _Vein("Guts", Range(0,1)) = 0
        _Dirt("Old dirt", Range(0,1)) = 0
        _Char("Burnt", Range(0,1)) = 0
        _Pale("No life in it", Range(0,1)) = 0
        _Wound("Wound: middle (own space), w = on", Vector) = (0,0,0,0)
        _WoundSize("Wound: size", Vector) = (0.1,0.1,0.1,0)
        _Wound2("2nd wound: middle, w = on", Vector) = (0,0,0,0)
        _Wound2Size("2nd wound: size", Vector) = (0.1,0.1,0.1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Smoothness, _Soak, _SoakScale, _Vein, _Dirt, _Char, _Pale;
            float4 _Wound, _WoundSize, _Wound2, _Wound2Size;
        CBUFFER_END

        float H(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float N(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(H(i), H(i + float3(1,0,0)), f.x), lerp(H(i + float3(0,1,0)), H(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(H(i + float3(0,0,1)), H(i + float3(1,0,1)), f.x), lerp(H(i + float3(0,1,1)), H(i + float3(1,1,1)), f.x), f.y), f.z);
        }
        float F(float3 p) { return N(p) * 0.55 + N(p * 2.1 + 7.3) * 0.3 + N(p * 4.7 + 3.1) * 0.15; }

        // 0 = in the middle of the hole, 1 = its torn edge
        float Hole(float3 os)
        {
            float d = 99.0;
            float r = (F(os * 34.0) - 0.5) * 0.55;
            if (_Wound.w > 0.5) d = min(d, length((os - _Wound.xyz) / _WoundSize.xyz) + r);
            if (_Wound2.w > 0.5) d = min(d, length((os - _Wound2.xyz) / _Wound2Size.xyz) + r);
            return d;
        }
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

            struct A { float4 v : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct I { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; float3 os : TEXCOORD3; float3 no : TEXCOORD4; half fog : TEXCOORD5; };

            I V(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                I o; o.ws = TransformObjectToWorld(a.v.xyz); o.cs = TransformWorldToHClip(o.ws); o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                o.n = TransformObjectToWorldNormal(a.n); o.os = a.v.xyz; o.no = a.n; o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 P(I i, bool front : SV_IsFrontFace) : SV_Target
            {
                float hole = Hole(i.os);
                clip(hole - 1.0);
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(t.a - 0.35);
                half3 c = lerp(t.rgb, dot(t.rgb, half3(0.3, 0.55, 0.15)).xxx * 1.12, _Pale) * _BaseColor.rgb;
                half wet = _Smoothness;
                float3 bump = 0;

                // old bone: darker in the hollows, brown spots
                if (_Dirt > 0.0)
                {
                    half d = F(i.os * 26.0), e = F(i.os * 90.0 + 5.0);
                    c *= lerp(1.0, 0.35 + 0.9 * d, _Dirt);
                    c = lerp(c, half3(0.17, 0.10, 0.055), _Dirt * smoothstep(0.52, 0.72, d) * 0.8);
                    c *= 0.82 + 0.36 * e;
                }
                // blood that has run into it
                float s = F(i.os * _SoakScale + 11.0), fine = F(i.os * _SoakScale * 7.0);
                half blood = smoothstep(1.02 - _Soak, 1.12 - _Soak * 0.9, s + fine * 0.22 + 0.12);
                if (_Wound.w > 0.5 || _Wound2.w > 0.5) blood = max(blood, 1.0 - smoothstep(1.15, 1.9 + (fine - 0.5) * 1.3, hole));
                half3 red = lerp(half3(0.062, 0.0022, 0.0022), half3(0.016, 0.001, 0.0014), fine);
                c = lerp(c, red + c * 0.05, blood);
                wet = lerp(wet, 0.30 + 0.34 * fine, blood);

                if (_Vein > 0.0)
                {
                    float a = F(i.os * 60.0), b = abs(N(i.os * 95.0) - 0.5) * 2.0;
                    half3 g = lerp(half3(0.13, 0.024, 0.02), half3(0.24, 0.085, 0.062), a);
                    g = lerp(half3(0.05, 0.003, 0.006), g, smoothstep(0.05, 0.35, b));
                    c = lerp(c, lerp(g, red, smoothstep(0.45, 0.7, s)), _Vein);
                    wet = lerp(wet, 0.86, _Vein);
                    bump += (float3(N(i.os * 70.0), N(i.os * 70.0 + 9.0), N(i.os * 70.0 + 21.0)) - 0.5) * 0.7 * _Vein;
                }
                // the inside: raw flesh
                if (!front && (_Wound.w > 0.5 || _Wound2.w > 0.5))
                {
                    float a = F(i.os * 42.0);
                    c = lerp(half3(0.022, 0.001, 0.0015), half3(0.115, 0.011, 0.009), a * a);
                    wet = 0.8;
                    bump += (float3(N(i.os * 55.0), N(i.os * 55.0 + 9.0), N(i.os * 55.0 + 21.0)) - 0.5) * 0.9;
                }
                if (_Char > 0.0)
                {
                    float a = F(i.os * 18.0), k = abs(N(i.os * 48.0) - 0.5) * 2.0;
                    half3 q = lerp(half3(0.010, 0.009, 0.008), half3(0.055, 0.045, 0.038), a);
                    q = lerp(half3(0.16, 0.022, 0.006), q, smoothstep(0.0, 0.16, k + 0.12 * a));
                    c = lerp(c, q, _Char); wet = lerp(wet, 0.38, _Char);
                    bump += (float3(N(i.os * 44.0), N(i.os * 44.0 + 9.0), N(i.os * 44.0 + 21.0)) - 0.5) * 1.1 * _Char;
                }

                float3 n = normalize(i.n) * (front ? 1.0 : -1.0);
                n = normalize(n + TransformObjectToWorldDir(bump + 1e-5, false));

                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = InitializeInputDataFog(float4(i.ws, 1.0), i.fog);
                d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData f = (SurfaceData)0;
                f.albedo = c; f.smoothness = wet; f.occlusion = 1; f.alpha = 1; f.specular = 0; f.metallic = 0;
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
            struct A { float4 v : POSITION; float3 n : NORMAL; };
            struct I { float4 cs : SV_POSITION; float3 os : TEXCOORD0; };
            I V(A a)
            {
                I o; float3 ws = TransformObjectToWorld(a.v.xyz), n = TransformObjectToWorldNormal(a.n);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 l = normalize(_LightPosition - ws);
                #else
                    float3 l = _LightDirection;
                #endif
                o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l))); o.os = a.v.xyz; return o;
            }
            half4 P(I i) : SV_Target { clip(Hole(i.os) - 1.0); return 0; }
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
            struct A { float4 v : POSITION; };
            struct I { float4 cs : SV_POSITION; float3 os : TEXCOORD0; };
            I V(A a) { I o; o.cs = TransformObjectToHClip(a.v.xyz); o.os = a.v.xyz; return o; }
            half4 P(I i) : SV_Target { clip(Hole(i.os) - 1.0); return i.cs.z; }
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
            struct A { float4 v : POSITION; float3 n : NORMAL; };
            struct I { float4 cs : SV_POSITION; float3 os : TEXCOORD0; float3 n : TEXCOORD1; };
            I V(A a) { I o; o.cs = TransformObjectToHClip(a.v.xyz); o.os = a.v.xyz; o.n = TransformObjectToWorldNormal(a.n); return o; }
            half4 P(I i, bool front : SV_IsFrontFace) : SV_Target { clip(Hole(i.os) - 1.0); return half4(normalize(i.n) * (front ? 1.0 : -1.0), 0); }
            ENDHLSL
        }
    }
}
