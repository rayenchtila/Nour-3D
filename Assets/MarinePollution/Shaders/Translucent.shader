// Double-sided premultiplied-alpha lit shader for thin plastics, glass, nets and jellyfish.
// Alpha rises towards grazing angles (fresnel) so films and bells read as glassy volumes underwater.
Shader "OceanDiscovery/Translucent"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo (A = opacity)", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (0.8, 0.9, 1, 0.35)
        _Smoothness("Smoothness", Range(0, 1)) = 0.92
        _Metallic("Metallic", Range(0, 1)) = 0
        [Toggle(_NORMALMAP)] _UseNormal("Use Normal Map", Float) = 0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
        _FresnelPower("Fresnel Power", Float) = 3
        _EdgeAlpha("Edge Alpha", Float) = 0.8

        [Header(Vitality)]
        _Health("Health", Range(0, 1)) = 1
        _DeadColor("Dead Tint", Color) = (0.7, 0.7, 0.7, 1)
        _DeadKeep("Keep Albedo Detail When Dead", Range(0, 1)) = 0.5
        _Fouling("Biofouling", Range(0, 1)) = 0

        [Header(Light Transmission)]
        _TranslucencyColor("Translucency Tint", Color) = (0.5, 0.8, 1, 1)
        _Translucency("Translucency", Range(0, 2)) = 0.6

        [Header(Animation)]
        [KeywordEnum(None, Sway, Swim, Flutter)] _Anim("Animation", Float) = 0
        _AnimAmplitude("Amplitude", Float) = 0.02
        _AnimSpeed("Speed", Float) = 1.4
        _AnimLength("Body Length / Height", Float) = 1
        _AnimFrequency("Spatial Frequency", Float) = 6
        _Phase("Phase", Float) = 0

        _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        _RimColor("Rim", Color) = (0, 0, 0, 0)
        _Cutoff("Unused", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MPForwardVertex
            #pragma fragment MPForwardFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_vertex _ANIM_NONE _ANIM_SWAY _ANIM_SWIM _ANIM_FLUTTER

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #define _ALPHAPREMULTIPLY_ON 1
            #define MP_DOUBLE_SIDED
            #define MP_TRANSLUCENCY
            #define MP_TRANSPARENT
            #define MP_FRESNEL_ALPHA
            #include "MP_ForwardPass.hlsl"
            ENDHLSL
        }

    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
