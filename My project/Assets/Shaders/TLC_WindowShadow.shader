// Somebody stands outside the window: only seen in the moment of the lightning.
Shader "TLC/Window Shadow"
{
    Properties { _Shape ("Shape (black on white)", 2D) = "white" {} _On ("On", Range(0,1)) = 0 _Figure ("Somebody", Range(0,1)) = 0 _Sky ("Sky", Color) = (0.62, 0.76, 1, 1) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Shape); SAMPLER(sampler_Shape);
            CBUFFER_START(UnityPerMaterial)
                float4 _Shape_ST; float _On, _Figure; float4 _Sky;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; return o; }
            float4 frag (V i) : SV_Target
            {
                float2 c = i.uv * 2 - 1; float edge = saturate((1 - pow(abs(c.x), 6)) * 3) * saturate((1 - pow(abs(c.y), 8)) * 3);
                float s = lerp(1, SAMPLE_TEXTURE2D(_Shape, sampler_Shape, float2(i.uv.x, i.uv.y * 0.98)).r, _Figure);     // 0 = the figure
                float a = _On * edge;
                return float4(_Sky.rgb * s * a * 1.1, a * 0.96);
            }
            ENDHLSL
        }
    }
}
