// Water surface seen from both sides.
//  - Underside (opaque): Snell's window + total internal reflection, driven by the same wave set as the physics.
//  - Topside (blended):  deep-water body colour, sky fresnel reflection and sun glints.
Shader "OceanDiscovery/WaterSurface"
{
    Properties
    {
        _DetailNormal("Detail Normal (tileable)", 2D) = "bump" {}
        _DetailScale("Detail Scale (1/m)", Float) = 0.35
        _DetailStrength("Detail Strength", Range(0, 1)) = 0.35
        _WindowTint("Window Tint", Color) = (0.55, 0.85, 0.95, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "MP_Common.hlsl"
        #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

        TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
        CBUFFER_START(UnityPerMaterial)
            float4 _DetailNormal_ST;
            half   _DetailScale;
            half   _DetailStrength;
            half4  _WindowTint;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half   fogFactor  : TEXCOORD1;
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
            p.y += MP_WaveHeight(p.xz);
            o.positionWS = p;
            o.positionCS = TransformWorldToHClip(p);
            o.fogFactor = ComputeFogFactor(o.positionCS.z);
            return o;
        }

        float3 SurfaceNormal(float3 positionWS)
        {
            float2 slope = MP_WaveSlope(positionWS.xz);
            float2 uv1 = positionWS.xz * _DetailScale + float2(_MP_WaveTime * 0.020, _MP_WaveTime * 0.013);
            float2 uv2 = positionWS.xz * (_DetailScale * 2.3) + float2(-_MP_WaveTime * 0.027, _MP_WaveTime * 0.019);
            float3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailNormal, uv1));
            float3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailNormal, uv2));
            float2 d = (n1.xy + n2.xy * 0.6) * _DetailStrength;
            return normalize(float3(-slope.x + d.x, 1.0, -slope.y + d.y));
        }
        ENDHLSL

        // ------------------------------------------------------------ underside
        Pass
        {
            Name "Underside"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite On
            Blend Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 toCam = _WorldSpaceCameraPos - i.positionWS;
                float dist = max(length(toCam), 1e-3);
                float3 V = toCam / dist;                    // surface -> camera (downwards)
                float3 Nup = SurfaceNormal(i.positionWS);
                float3 n = -Nup;                            // faces the viewer below
                float3 I = -V;                              // incident ray (upwards)

                float3 T = refract(I, n, 1.333);            // zero vector under total internal reflection
                bool tir = dot(T, T) < 1e-4;
                float cosAir = tir ? 0.0 : saturate(dot(T, Nup));
                float F = tir ? 1.0 : (0.02 + 0.98 * pow(1.0 - cosAir, 5.0));

                float3 sky = MP_SkyColor(tir ? float3(0, 1, 0) : normalize(T)) * _WindowTint.rgb;
                float3 R = reflect(I, n);
                float3 below = lerp(_MP_FogColor.rgb * 1.05, _MP_DeepColor.rgb * 1.2, saturate(-R.y * 0.9));
                // the mirror shows a faint, rippling copy of the sunlit sea floor
                below *= 0.9 + 0.2 * sin(i.positionWS.x * 0.7 + _MP_WaveTime * 0.4) * sin(i.positionWS.z * 0.6 - _MP_WaveTime * 0.3);

                float3 col = lerp(sky, below, F);
                col *= lerp(1.0, 0.35, saturate(_MP_OilCover * 1.3));   // oil film blocks the light

                half fogCoord = i.fogFactor;
                col = MixFog(col, fogCoord);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------ topside
        Pass
        {
            Name "Topside"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                float3 N = SurfaceNormal(i.positionWS);
                float cosV = saturate(dot(N, V));
                float F = 0.02 + 0.98 * pow(1.0 - cosV, 5.0);
                float3 R = reflect(-V, N);
                float3 sky = MP_SkyColor(R);
                float3 body = lerp(_MP_DeepColor.rgb * 2.5, _MP_FogColor.rgb * 1.6, cosV);
                float glint = pow(saturate(dot(R, normalize(_MP_SunDir.xyz))), 900.0) * 40.0;
                float3 col = lerp(body, sky, F) + glint * float3(1.0, 0.95, 0.85);
                float alpha = lerp(0.62, 1.0, F);
                col = MixFog(col, i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
