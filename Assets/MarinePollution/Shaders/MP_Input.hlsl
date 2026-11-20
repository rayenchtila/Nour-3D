#ifndef MP_INPUT_INCLUDED
#define MP_INPUT_INCLUDED

#include "MP_Common.hlsl"

TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);
TEXTURE2D(_MaskMap);  SAMPLER(sampler_MaskMap);   // R metallic, G occlusion, A smoothness

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4  _BaseColor;
    half4  _DeadColor;
    half4  _TranslucencyColor;
    half4  _EmissionColor;
    half4  _RimColor;
    half   _Smoothness;
    half   _Metallic;
    half   _BumpScale;
    half   _Cutoff;
    half   _Health;
    half   _DeadKeep;
    half   _Translucency;
    half   _AnimAmplitude;
    half   _AnimSpeed;
    half   _AnimLength;
    half   _AnimFrequency;
    half   _Phase;
    half   _FresnelPower;
    half   _EdgeAlpha;
    half   _Fouling;
CBUFFER_END

// Object-space vertex animation. Meshes follow these conventions:
//   Sway    : vertex colour alpha = height weight (0 at the anchor, 1 at the free tip)
//   Swim    : body axis is +Z (head) -> -Z (tail), roughly centred at the origin, length _AnimLength
//   Flutter : displacement along the normal, stronger towards uv.y = 1 (open end of a bag, bell rim)
float3 MP_AnimateOS(float3 positionOS, float3 normalOS, float2 uv, half4 color)
{
#if defined(_ANIM_SWIM)
    float len = max(_AnimLength, 0.001);
    float zN = positionOS.z / len;
    float tail = saturate(0.5 - zN);
    float t = _MP_WaveTime * _AnimSpeed * 6.2831853 + zN * _AnimFrequency * 6.2831853 + _Phase + MP_ObjectHash() * 6.2831853;
    positionOS.x += sin(t) * _AnimAmplitude * tail * tail * len;
    positionOS.x += sin(t * 0.5 + 1.3) * _AnimAmplitude * 0.12 * len * saturate(zN + 0.5);
#elif defined(_ANIM_FLUTTER)
    float t = _MP_WaveTime * _AnimSpeed + _Phase + MP_ObjectHash() * 6.2831853;
    float f = sin(t + dot(positionOS, float3(9.1, 6.7, 7.9)) * _AnimFrequency) * sin(t * 0.63 + dot(positionOS, float3(5.3, 8.1, 4.7)) * _AnimFrequency);
    positionOS += normalOS * f * _AnimAmplitude * (0.35 + 0.65 * uv.y);
#endif
    return positionOS;
}

// World-space sway for anchored vegetation / coral tips.
float3 MP_AnimateWS(float3 positionWS, half4 color)
{
#if defined(_ANIM_SWAY)
    float w = color.a;
    w = w * w;
    float t = _MP_WaveTime * _AnimSpeed + _Phase + MP_ObjectHash() * 6.2831853;
    float s1 = sin(t + dot(positionWS.xz, float2(0.35, 0.27)) * _AnimFrequency + color.a * 1.3);
    float s2 = sin(t * 1.7 + dot(positionWS.xz, float2(-0.21, 0.40)) * _AnimFrequency * 1.3);
    float3 d = float3(s1 + 0.4 * s2, 0.0, 0.6 * s2 - 0.3 * s1);
    d.xz += _MP_WaveA[0].xy * 0.55;
    positionWS += d * (_AnimAmplitude * w);
#endif
    return positionWS;
}

#endif
