// Dust in the air, made entirely on the graphics card: a few hundred specks in a box that travels with the camera.
// A speck that leaves the box on one side comes back on the other. It only shines where the headlamp or a lamp reaches it.
Shader "TLC/Air Dust"
{
    Properties { _Tint ("Tint", Color) = (1, 0.93, 0.82, 1) _Strength ("Strength", Range(0,3)) = 1 _Box ("Box (metres)", Float) = 6 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "IgnoreProjector"="True" }
        Blend One One ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TLC_AirLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Strength; float _Box;
            CBUFFER_END
            struct A { float3 seed : POSITION; float2 uv : TEXCOORD0; float4 r : TEXCOORD1; };   // seed 0..1, uv = corner, r = random
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 c : TEXCOORD1; };
            V vert (A i)
            {
                V o; float t = _Time.y;
                float3 drift = (i.r.xyz - 0.5) * float3(0.10, 0.05, 0.10) * t
                             + 0.10 * float3(sin(t * 0.31 + i.r.w * 40), sin(t * 0.23 + i.r.x * 40), sin(t * 0.27 + i.r.y * 40));
                float3 cam = _WorldSpaceCameraPos;
                float3 w = cam + (frac(i.seed + (drift - cam) / _Box) - 0.5) * _Box;
                float3 to = w - cam; float d = length(to);
                float edge = saturate((_Box * 0.5 - d) * 1.4) * saturate((d - 0.28) * 3.5);
                float size = lerp(0.0018, 0.0062, i.r.w * i.r.w * i.r.w) * (1 + d * 0.2);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                w += (right * (i.uv.x - 0.5) + up * (i.uv.y - 0.5)) * size * 2;
                o.p = TransformWorldToHClip(w);
                float glint = 0.45 + 0.55 * sin(t * (0.6 + i.r.y * 1.7) + i.r.z * 30);
                o.c = _Tint.rgb * TLC_AirLight(w) * edge * glint * _Strength;
                if (dot(o.c, 1) < 0.002) o.p = float4(2, 2, 2, 1);      // dark speck: nothing to draw
                o.uv = i.uv * 2 - 1; return o;
            }
            float4 frag (V i) : SV_Target { float a = saturate(1 - dot(i.uv, i.uv)); return float4(i.c * a * a, 0); }
            ENDHLSL
        }
    }
}
