// The light that reaches something small in the air: the headlamp (a cone) and the four nearest lamps. Set by AsylumLife.
#ifndef TLC_AIRLIGHT
#define TLC_AIRLIGHT
float4 _TlcTorchPos;      // xyz, w = strength
float4 _TlcTorchDir;      // xyz, w = cosine of the half angle
float4 _TlcLampPos[4];    // xyz, w = range
float4 _TlcLampCol[4];
float3 TLC_AirLight (float3 w)
{
    float3 to = w - _TlcTorchPos.xyz; float d = max(length(to), 0.05);
    float c = dot(to / d, _TlcTorchDir.xyz);
    float cone = smoothstep(_TlcTorchDir.w, lerp(_TlcTorchDir.w, 1, 0.55), c);
    float3 s = float3(1, 0.95, 0.86) * cone * _TlcTorchPos.w / (0.6 + d * d * 0.22);
    [unroll] for (int k = 0; k < 4; k++)
    {
        float3 v = w - _TlcLampPos[k].xyz; float q = saturate(1 - dot(v, v) / max(0.01, _TlcLampPos[k].w * _TlcLampPos[k].w));
        s += _TlcLampCol[k].rgb * (q * q * 2.1 / (1 + dot(v, v) * 0.55));      // bright under the lamp, weak in the corners of the room
    }
    return s;
}
#endif
