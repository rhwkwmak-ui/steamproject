// HD-2D 3D diorama meshes (R30, URP): renders low-poly pixel-textured architecture, trees,
// mountains, bridges, and Elden Ring-inspired ruins using DioramaKit's 8x4 128px tiled atlas.
// UV0.xy = tiling coordinates, UV0.z = material tile index (0..31). Supports alpha cutout windows/doors,
// HDR warm emissive lanterns/braziers/Site of Grace flames, soft sun shadows, cool-violet shadow
// bounce, URP additional warm point lights, and dithered occlusion fade when units pass behind.
Shader "LivingNation/Diorama Solid"
{
    Properties
    {
        _MainTex ("Material Atlas", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        _Fade ("Occlusion Fade", Range(0,1)) = 1.0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Cutoff;
            float _Fade;
        CBUFFER_END

        float2 DioramaAtlasUV(float3 uv0)
        {
            float tileIdx = clamp(round(uv0.z), 0.0, 31.0);
            float col = fmod(tileIdx, 8.0);
            float row = floor(tileIdx / 8.0);
            float2 localUv = frac(uv0.xy);
            // Half-texel inset inside each 128x128 tile prevents neighbor bleed under Point sampling.
            localUv = clamp(localUv, 0.004, 0.996);
            return float2((col + localUv.x) * 0.125, 1.0 - (row + localUv.y) * 0.25);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float3 uv0 : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 uv0 : TEXCOORD2;
                float4 color : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv0 = v.uv0;
                // diorama-kit encodes tint * shade * 128 in vertex colors (allowing >1.0 HDR values up to 2.0)
                o.color = float4(v.color.rgb * 1.9921875, v.color.a) * _Color;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                // Screen-door Bayer dither when a hero or selected squad passes behind a tall building
                if (_Fade < 0.98)
                {
                    int2 px = int2(i.positionCS.xy) & 3;
                    static const float bayer[16] = {
                        0.0625, 0.5625, 0.1875, 0.6875,
                        0.8125, 0.3125, 0.9375, 0.4375,
                        0.2500, 0.7500, 0.1250, 0.6250,
                        1.0000, 0.5000, 0.8750, 0.3750
                    };
                    clip(_Fade - bayer[px.y * 4 + px.x]);
                }

                float2 atlasUv = DioramaAtlasUV(i.uv0);
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, atlasUv);
                clip(tex.a - _Cutoff);

                float tileIdx = round(i.uv0.z);
                float3 albedo = tex.rgb * i.color.rgb;
                float3 n = normalize(i.normalWS);

                Light sunLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = sunLight.shadowAttenuation;
                // Crisp directional contrast with soft wrap so shaded roofs & masonry stay rich, never muddy
                float ndl = saturate(dot(n, sunLight.direction) * 0.72 + 0.28);
                float3 direct = sunLight.color * ndl * lerp(0.32, 1.05, shadow);
                float3 ambient = SampleSH(n) * 0.72;
                float3 lit = albedo * (direct + ambient);
                // Elden Ring x Octopath cool twilight-slate shadow bounce
                lit = lerp(lit, lit * float3(0.76, 0.81, 1.08), (1.0 - shadow) * 0.52);

                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint l = 0; l < count; l++)
                {
                    Light glow = GetAdditionalLight(l, i.positionWS);
                    float gNdl = saturate(dot(n, glow.direction) * 0.6 + 0.4);
                    lit += albedo * glow.color * glow.distanceAttenuation * gNdl * 1.15;
                }
                #endif

                // HDR warm emission for lanterns/braziers/Site of Grace flames (tile 26), arcane crystals (18),
                // and cozy candle-lit leaded glass windows (tile 16 warm gold panes)
                if (abs(tileIdx - 26.0) < 0.4)
                {
                    lit += albedo * 1.65;
                }
                else if (abs(tileIdx - 18.0) < 0.4)
                {
                    lit += albedo * 0.38;
                }
                else if (abs(tileIdx - 16.0) < 0.4 && tex.r > 0.55 && tex.g > 0.45 && tex.b < 0.42)
                {
                    lit += float3(1.0, 0.78, 0.34) * 0.65;
                }

                return float4(lit, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Back ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float3 uv0 : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv0 : TEXCOORD0;
            };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - p);
                #else
                float3 dir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(p, n, dir));
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                o.uv0 = v.uv0;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, DioramaAtlasUV(i.uv0));
                clip(tex.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull Back ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 uv0 : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv0 : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv0 = v.uv0;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, DioramaAtlasUV(i.uv0));
                clip(tex.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
