// Inverted-hull outline used to highlight the object under the diver's reticle.
// Rendered from a merged single-submesh proxy so every sub-part of an item is outlined.
Shader "OceanDiscovery/Outline"
{
    Properties
    {
        _OutlineColor("Color", Color) = (0.35, 1, 0.9, 1)
        _Thickness("Thickness (m)", Float) = 0.004
        _ThicknessPerMeter("Thickness per metre of distance", Float) = 0.0022
        _Pulse("Pulse", Float) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                half _Thickness;
                half _ThicknessPerMeter;
                half _Pulse;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 pWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float dist = distance(_WorldSpaceCameraPos, pWS);
                float thick = _Thickness + _ThicknessPerMeter * dist;
                o.positionCS = TransformWorldToHClip(pWS + nWS * thick);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half pulse = 1.0 - _Pulse + _Pulse * sin(_Time.y * 6.0) * 0.5 + _Pulse * 0.5;
                return half4(_OutlineColor.rgb, _OutlineColor.a * pulse);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
