// Soft, fog-aware particle shader used for bubbles, marine snow, toxic plumes, sediment puffs and absorb effects.
// _Mode: 0 = alpha blended, 1 = additive.
Shader "OceanDiscovery/Particle"
{
    Properties
    {
        _BaseMap("Sprite", 2D) = "white" {}
        _Tint("Tint", Color) = (1, 1, 1, 1)
        [Enum(Alpha, 0, Additive, 1)] _Mode("Blend Mode", Float) = 0
        [HideInInspector] _SrcBlend("Src", Float) = 5
        [HideInInspector] _DstBlend("Dst", Float) = 10
        _SoftDistance("Soft Distance", Float) = 0.8
        _LightInfluence("Scene Light Influence", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Particle"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "MP_Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Tint;
                half _Mode;
                half _SoftDistance;
                half _LightInfluence;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 c = tex * i.color * _Tint;

                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float fragEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                half soft = saturate((sceneEye - fragEye) / max(_SoftDistance, 0.01));

                if (_Mode > 0.5)
                {
                    half3 col = c.rgb * c.a * soft;
                    col = MixFogColor(col, half3(0, 0, 0), i.fogFactor);
                    return half4(col, c.a);
                }
                // alpha blended: take on the ambient water colour so puffs sit in the scene
                half3 lit = lerp(c.rgb, c.rgb * saturate(_MP_FogColor.rgb * 4.0 + 0.25), _LightInfluence);
                half3 col = MixFog(lit, i.fogFactor);
                return half4(col, c.a * soft);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
