// Surface oil film. Thickness comes straight from the pollution simulation texture (G channel), so the visible
// slick spreads with the current and shrinks as it is skimmed. Thin parts show interference colours, thick parts are
// near black. Visible from above and from below (where it blocks the light): the water's underside pass writes depth,
// so the film is drawn as two layers – one just above the surface (back faces culled, seen from the air) and one just
// below it (front faces culled, seen from underwater). Both use this shader with different _Cull / _YOffset.
Shader "OceanDiscovery/OilSlick"
{
    Properties
    {
        _NoiseTex("Noise", 2D) = "gray" {}
        _FilmStrength("Film Strength", Range(0, 2)) = 1
        _Opacity("Opacity", Range(0, 1)) = 0.94
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        _YOffset("Height Offset", Float) = 0.012
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+5" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Oil"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "MP_Common.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                half _FilmStrength;
                half _Opacity;
                float _YOffset;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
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
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                p.y = _MP_WaterLevel + MP_WaveHeight(p.xz) + _YOffset;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 fuv = MP_FieldUV(i.positionWS);
                if (fuv.x < 0 || fuv.y < 0 || fuv.x > 1 || fuv.y > 1) discard;
                float oil = SAMPLE_TEXTURE2D(_MP_FieldTex, sampler_MP_FieldTex, fuv).g;

                float2 nuv = i.positionWS.xz * 0.045;
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv + _MP_WaveTime * float2(0.004, 0.002)).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv * 3.1 - _MP_WaveTime * float2(0.006, -0.003)).r;
                float thickness = saturate(oil * (0.75 + 0.5 * n1) + (n2 - 0.5) * 0.25 * oil);

                float3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                float ndv = abs(V.y);
                float fres = pow(1.0 - ndv, 4.0);

                // Thin-film interference: only a couple of colour cycles across the thin range and strongly desaturated,
                // because real oil sheen is a subtle iridescence on a dark film, not a rainbow.
                float phase = thickness * 2.4 + (1.0 - ndv) * 0.9 + n2 * 0.8;
                float3 film = 0.5 + 0.5 * cos(6.2831853 * (phase + float3(0.0, 0.33, 0.67)));
                float lum = dot(film, float3(0.30, 0.59, 0.11));
                film = lerp(lum.xxx, film, 0.38);
                float thinMask = 1.0 - smoothstep(0.25, 0.75, thickness);
                float3 sheen = film * 0.22 * _FilmStrength * (0.35 + thinMask);

                // Thick oil is almost black with a cool, glossy reflection that grows towards grazing angles.
                float3 dark = float3(0.012, 0.011, 0.010);
                float3 gloss = float3(0.10, 0.14, 0.18) * fres * 1.4;
                float t = smoothstep(0.30, 0.85, thickness);
                float3 col = lerp(sheen + gloss * 0.5, dark + gloss, t);

                // From below the film is dark; sunlight filtering through the thin parts gives a faint amber glow.
                float below = step(_WorldSpaceCameraPos.y, i.positionWS.y);
                col = lerp(col, dark + float3(0.18, 0.09, 0.03) * (1.0 - t) * 0.5 + film * 0.03, below);

                // thin film stays translucent, thick film is nearly opaque
                float a = smoothstep(0.02, 0.5, thickness) * _Opacity;
                col = MixFog(col, i.fogFactor);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
