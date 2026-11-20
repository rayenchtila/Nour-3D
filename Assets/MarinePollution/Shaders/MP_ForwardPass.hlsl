#ifndef MP_FORWARD_PASS_INCLUDED
#define MP_FORWARD_PASS_INCLUDED

#include "MP_Input.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 texcoord   : TEXCOORD0;
    half4  color      : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3  normalWS   : TEXCOORD2;
#if defined(_NORMALMAP)
    half4  tangentWS  : TEXCOORD3;
#endif
    half   fogFactor  : TEXCOORD4;
    half4  color      : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings MPForwardVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float3 posOS = MP_AnimateOS(input.positionOS.xyz, input.normalOS, input.texcoord, input.color);
    float3 positionWS = TransformObjectToWorld(posOS);
    positionWS = MP_AnimateWS(positionWS, input.color);
    VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    output.positionWS = positionWS;
    output.positionCS = TransformWorldToHClip(positionWS);
    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
    output.normalWS = nrm.normalWS;
#if defined(_NORMALMAP)
    output.tangentWS = half4(nrm.tangentWS, input.tangentOS.w * GetOddNegativeScale());
#endif
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    output.color = input.color;
    return output;
}

void MPForwardFragment(
    Varyings input,
    FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC,
    out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    half3 albedo = tex.rgb * _BaseColor.rgb;
    half alpha = tex.a * _BaseColor.a;
#if defined(_ALPHATEST_ON)
    clip(alpha - _Cutoff);
#endif

    // Vitality: healthy colour -> bleached / dead tint while preserving some albedo detail.
    half lum = dot(albedo, half3(0.299, 0.587, 0.114));
    half3 deadAlbedo = _DeadColor.rgb * lerp(1.0, saturate(lum * 1.6 + 0.35), _DeadKeep);
    albedo = lerp(deadAlbedo, albedo, _Health);
    // Biofouling slime tints litter towards olive-brown as it ages.
    albedo = lerp(albedo, albedo * half3(0.55, 0.62, 0.30) + half3(0.02, 0.03, 0.0), saturate(_Fouling) * 0.7);

    float3 nWS = normalize(input.normalWS);
#if defined(MP_DOUBLE_SIDED)
    nWS = IS_FRONT_VFACE(facing, nWS, -nWS);
#endif
#if defined(_NORMALMAP)
    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
    float sgn = input.tangentWS.w;
    float3 bitangent = sgn * cross(nWS, input.tangentWS.xyz);
    half3x3 tbn = half3x3(input.tangentWS.xyz, bitangent, nWS);
    nWS = TransformTangentToWorld(nTS, tbn);
#endif

    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
#if defined(MP_FRESNEL_ALPHA)
    half ndv = saturate(dot(normalize(nWS), viewDirWS));
    alpha = saturate(lerp(alpha, 1.0, pow(1.0 - ndv, _FresnelPower) * _EdgeAlpha));
#endif

    half metallic = _Metallic;
    half smoothness = _Smoothness;
    half occlusion = 1.0;
#if defined(_MASKMAP)
    half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv);
    metallic = mask.r * _Metallic;
    occlusion = mask.g;
    smoothness = mask.a * _Smoothness;
#endif
    smoothness = lerp(smoothness, smoothness * 0.45, saturate(_Fouling));

    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo;
    s.metallic = metallic;
    s.specular = half3(0, 0, 0);
    s.smoothness = smoothness;
    s.occlusion = occlusion;
    s.normalTS = half3(0, 0, 1);
    s.emission = _EmissionColor.rgb;
    s.alpha = alpha;

    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.viewDirectionWS = viewDirWS;
    inputData.normalWS = NormalizeNormalPerPixel(nWS);
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#else
    inputData.shadowCoord = float4(0, 0, 0, 0);
#endif
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
    inputData.vertexLighting = half3(0, 0, 0);
    inputData.bakedGI = SampleSH(inputData.normalWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);

    half4 color = UniversalFragmentPBR(inputData, s);

#if defined(MP_TRANSLUCENCY)
    Light mainLight = GetMainLight(inputData.shadowCoord, input.positionWS, half4(1, 1, 1, 1));
    half back = pow(saturate(dot(viewDirWS, -mainLight.direction)), 3.0);
    half3 trans = _TranslucencyColor.rgb * albedo * mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation) * back * _Translucency;
    color.rgb += trans;
#endif

    color.rgb = MixFog(color.rgb, inputData.fogCoord);
#if defined(MP_TRANSPARENT)
    color.a = OutputAlpha(color.a, 1.0);
#else
    color.a = 1.0;
#endif
    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
