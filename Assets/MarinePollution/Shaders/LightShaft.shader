// Additive volumetric sun shafts on open cylinders. Opacity is highest where the surface normal faces the viewer
// so the shaft looks like a soft volume from any angle; depth-softening removes hard intersections with terrain.
Shader "OceanDiscovery/LightShaft"
{
    Properties
    {
        _NoiseTex("Noise", 2D) = "white" {}
        _Color("Tint", Color) = (0.55, 0.9, 1, 1)
        _Intensity("Intensity", Float) = 0.34
        _ScrollA("Scroll A (xy) / B (zw)", Vector) = (0.03, -0.02, -0.017, 0.012)
        _Tiling("Noise Tiling", Vector) = (3, 0.35, 1.7, 0.2)
        _NearFade("Near Fade (start, range)", Vector) = (1.5, 5, 0, 0)
        _SoftDepth("Soft Depth Distance", Float) = 2.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Shaft"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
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

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                half4  _Color;
                half   _Intensity;
                float4 _ScrollA;
                float4 _Tiling;
                float4 _NearFade;
                half   _SoftDepth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                float ndv = abs(dot(normalize(i.normalWS), V));
                float core = pow(saturate(ndv), 1.6);

                float t = _MP_WaveTime;
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.uv * _Tiling.xy + _ScrollA.xy * t).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.uv * _Tiling.zw + _ScrollA.zw * t).r;
                float noise = saturate(n1 * n2 * 2.4);

                // brightest in the upper third, dissolving at both ends so the open cylinder never shows a hard rim
                float vertical = pow(saturate(i.uv.y), 1.2) * smoothstep(0.0, 0.10, i.uv.y) * (1.0 - smoothstep(0.80, 1.0, i.uv.y));
                float dist = distance(_WorldSpaceCameraPos, i.positionWS);
                float nearFade = saturate((dist - _NearFade.x) / _NearFade.y);

                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float fragEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float soft = saturate((sceneEye - fragEye) / max(_SoftDepth, 0.01));

                float a = core * noise * vertical * nearFade * soft * _Intensity * _MP_ShaftIntensity;
                float3 col = _Color.rgb * _MP_SunColor.rgb * a;
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
