#ifndef MP_COMMON_INCLUDED
#define MP_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// ---- Globals published by OceanWaves / UnderwaterAtmosphere / PollutionField (see C#) ----
float4 _MP_WaveA[3];      // dir.xy, k, amplitude
float4 _MP_WaveB[3];      // omega, phase
float  _MP_WaveTime;
float4 _MP_FogColor;      // linear
float4 _MP_DeepColor;     // linear
float4 _MP_SunDir;        // direction TOWARDS the sun
float4 _MP_SunColor;      // linear * intensity
float  _MP_Murk;
float  _MP_OilCover;
float  _MP_ShaftIntensity;
float  _MP_WaterLevel;
float  _MP_CameraUnder;
float4 _MP_FieldRect;     // xy = world min (x,z), z = size, w = 1/size
TEXTURE2D(_MP_FieldTex);
SAMPLER(sampler_MP_FieldTex);

float MP_WaveHeight(float2 xz)
{
    float h = 0.0;
    [unroll]
    for (int i = 0; i < 3; i++)
    {
        float4 a = _MP_WaveA[i];
        float4 b = _MP_WaveB[i];
        h += a.w * sin(a.z * dot(a.xy, xz) - b.x * _MP_WaveTime + b.y);
    }
    return h;
}

float2 MP_WaveSlope(float2 xz)
{
    float2 s = 0.0;
    [unroll]
    for (int i = 0; i < 3; i++)
    {
        float4 a = _MP_WaveA[i];
        float4 b = _MP_WaveB[i];
        s += a.xy * (a.w * a.z * cos(a.z * dot(a.xy, xz) - b.x * _MP_WaveTime + b.y));
    }
    return s;
}

float2 MP_FieldUV(float3 positionWS)
{
    return (positionWS.xz - _MP_FieldRect.xy) * _MP_FieldRect.w;
}

float MP_Hash12(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float MP_ObjectHash()
{
    float3 o = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
    return MP_Hash12(o.xz + o.y * 0.37);
}

float3 MP_SkyColor(float3 dir)
{
    float h = saturate(dir.y);
    float3 horizon = float3(0.62, 0.80, 0.93);
    float3 zenith = float3(0.20, 0.46, 0.80);
    float3 c = lerp(horizon, zenith, pow(h, 0.5));
    float s = saturate(dot(dir, normalize(_MP_SunDir.xyz + float3(0.0, 1e-4, 0.0))));
    c += float3(1.0, 0.93, 0.80) * (pow(s, 600.0) * 60.0 + pow(s, 28.0) * 0.55);
    return c;
}

#endif
