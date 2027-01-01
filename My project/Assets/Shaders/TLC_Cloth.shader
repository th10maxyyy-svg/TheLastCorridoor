// Old curtains that move in the draught: the top hangs still on its rod, the lower the more it swings.
// _TlcWind (set by AsylumLife): 0 = calm, 1 = a gust of the storm presses through the window.
Shader "TLC/Cloth"
{
    Properties
    {
        _BaseMap ("Cloth", 2D) = "white" {} _BumpMap ("Normal", 2D) = "bump" {} _BaseColor ("Colour", Color) = (1,1,1,1) _Smoothness ("Smoothness", Range(0,1)) = 0.12
        _Top ("Top of the cloth (object y)", Float) = 1 _Length ("Length", Float) = 1.6 _Idle ("Draught (metres)", Float) = 0.016 _Gust ("Gust (metres)", Float) = 0.12
        _Into ("Into the room (object direction)", Vector) = (0,0,-1,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Smoothness; float _Top, _Length, _Idle, _Gust; float4 _Into;
        CBUFFER_END
        float _TlcWind;
        // moves a point of the cloth; n is bent with it
        float3 Move(float3 p, inout float3 n)
        {
            float w = saturate((_Top - p.y) / _Length); w = w * sqrt(w);
            float3 home = TransformObjectToWorld(float3(0, 0, 0));
            float t = _Time.y, a = dot(home, float3(1.7, 0.9, 2.3)), side = p.x < 0 ? 0 : 1.9;
            float slow = 0.5 + 0.5 * sin(t * 0.83 + a + side) * sin(t * 0.37 + a * 0.5);
            float ripple = sin(p.x * 13.0 + t * (1.6 + _TlcWind * 5.0) - p.y * 2.6 + a);
            float amount = _Idle * (0.35 + slow) + _Gust * _TlcWind * (0.55 + 0.45 * sin(t * 3.1 + a + side + (_Top - p.y) * 1.6));
            float rip = (_Idle * 0.35 + _Gust * 0.22 * _TlcWind) * ripple;
            float side2 = (_Idle * 0.5 + _Gust * 0.12 * _TlcWind) * sin(t * 1.13 + a - p.y * 1.4 + side);
            float3 s = 1.0 / max(1e-3, float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22)));
            p += (_Into.xyz * (amount + rip) + float3(side2, 0, 0)) * w * s;
            n = normalize(n + float3(cos(p.x * 13.0 + t * (1.6 + _TlcWind * 5.0) - p.y * 2.6 + a) * (0.10 + 0.35 * _TlcWind) * w, 0, 0));
            return p;
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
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
            struct A { float4 v : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct I { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; float4 t : TEXCOORD3; half fog : TEXCOORD4; };
            I V(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                I o; float3 n = a.n; float3 p = Move(a.v.xyz, n);
                o.ws = TransformObjectToWorld(p); o.cs = TransformWorldToHClip(o.ws); o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                o.n = TransformObjectToWorldNormal(n); o.t = float4(TransformObjectToWorldDir(a.t.xyz), a.t.w * GetOddNegativeScale()); o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 P(I i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 b = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                float3 n = normalize(i.n), bi = cross(n, i.t.xyz) * i.t.w;
                n = normalize(b.x * i.t.xyz + b.y * bi + b.z * n) * (front ? 1.0 : -1.0);
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = InitializeInputDataFog(float4(i.ws, 1.0), i.fog);
                d.bakedGI = SampleSH(n); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData f = (SurfaceData)0;
                f.albedo = t.rgb * _BaseColor.rgb; f.smoothness = _Smoothness; f.occlusion = 1; f.alpha = 1;
                half4 o = UniversalFragmentPBR(d, f);
                o.rgb = MixFog(o.rgb, d.fogCoord); o.a = 1; return o;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct A { float4 v : POSITION; float3 n : NORMAL; };
            float4 V(A a) : SV_POSITION
            {
                float3 q = a.n, ws = TransformObjectToWorld(Move(a.v.xyz, q)), n = TransformObjectToWorldNormal(q);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 l = normalize(_LightPosition - ws);
                #else
                    float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l)));
            }
            half4 P() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            struct A { float4 v : POSITION; float3 n : NORMAL; };
            float4 V(A a) : SV_POSITION { float3 q = a.n; return TransformObjectToHClip(Move(a.v.xyz, q)); }
            half4 P(float4 cs : SV_POSITION) : SV_Target { return cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            struct A { float4 v : POSITION; float3 n : NORMAL; };
            struct I { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            I V(A a) { I o; float3 q = a.n; o.cs = TransformObjectToHClip(Move(a.v.xyz, q)); o.n = TransformObjectToWorldNormal(q); return o; }
            half4 P(I i, bool front : SV_IsFrontFace) : SV_Target { return half4(normalize(i.n) * (front ? 1.0 : -1.0), 0); }
            ENDHLSL
        }
    }
}
