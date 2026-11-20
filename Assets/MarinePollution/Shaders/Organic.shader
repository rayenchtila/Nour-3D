// Opaque lit shader for living things and litter: coral, kelp, seagrass, fish and fouled debris.
// Adds GPU vertex animation (sway / swim / flutter), a health-driven bleaching tint, biofouling and fake translucency.
Shader "OceanDiscovery/Organic"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.35
        _Metallic("Metallic", Range(0, 1)) = 0
        [Toggle(_MASKMAP)] _UseMask("Use Mask Map (R metal, G AO, A smooth)", Float) = 0
        _MaskMap("Mask Map", 2D) = "white" {}
        [Toggle(_NORMALMAP)] _UseNormal("Use Normal Map", Float) = 0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0
        _Cutoff("Cutoff", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2

        [Header(Vitality)]
        _Health("Health", Range(0, 1)) = 1
        _DeadColor("Dead / Bleached Tint", Color) = (0.93, 0.9, 0.85, 1)
        _DeadKeep("Keep Albedo Detail When Dead", Range(0, 1)) = 0.45
        _Fouling("Biofouling", Range(0, 1)) = 0

        [Header(Light Transmission)]
        _TranslucencyColor("Translucency Tint", Color) = (0.3, 0.7, 0.5, 1)
        _Translucency("Translucency", Range(0, 2)) = 0

        [Header(Animation)]
        [KeywordEnum(None, Sway, Swim, Flutter)] _Anim("Animation", Float) = 0
        _AnimAmplitude("Amplitude", Float) = 0.12
        _AnimSpeed("Speed", Float) = 1.2
        _AnimLength("Body Length / Height", Float) = 1
        _AnimFrequency("Spatial Frequency", Float) = 3
        _Phase("Phase", Float) = 0

        _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        _RimColor("Rim", Color) = (0, 0, 0, 0)
        _FresnelPower("Fresnel Power", Float) = 3
        _EdgeAlpha("Edge Alpha", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MPForwardVertex
            #pragma fragment MPForwardFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _MASKMAP
            #pragma shader_feature_local_vertex _ANIM_NONE _ANIM_SWAY _ANIM_SWIM _ANIM_FLUTTER

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #define MP_DOUBLE_SIDED
            #define MP_TRANSLUCENCY
            #include "MP_ForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MPShadowVertex
            #pragma fragment MPShadowFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_vertex _ANIM_NONE _ANIM_SWAY _ANIM_SWIM _ANIM_FLUTTER
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "MP_CasterPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MPDepthVertex
            #pragma fragment MPDepthFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_vertex _ANIM_NONE _ANIM_SWAY _ANIM_SWIM _ANIM_FLUTTER
            #pragma multi_compile_instancing
            #include "MP_CasterPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MPDepthNormalsVertex
            #pragma fragment MPDepthNormalsFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_vertex _ANIM_NONE _ANIM_SWAY _ANIM_SWIM _ANIM_FLUTTER
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "MP_CasterPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
