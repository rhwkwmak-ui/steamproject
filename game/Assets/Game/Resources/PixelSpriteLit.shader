// Standing pixel sprites in the HD-2D diorama (R03 + R09 visual upgrade, URP):
// camera-facing billboards lit by the sun, ambient SH, and additional warm point lights,
// darkened with cool-indigo bounce tint inside shadows, plus a crisp 4-tap HD-2D sunlit rim highlight
// on silhouette edges so every building, tree, hero, and soldier pops with Octopath-style depth.
Shader "LivingNation/Pixel Sprite Lit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Shadow alpha cutoff", Range(0,1)) = 0.5
        _RimStrength ("HD-2D Rim Strength", Range(0,1)) = 0.28
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        float4 _MainTex_TexelSize;
        CBUFFER_START(UnityPerMaterial)
            float4 _Color; float _Cutoff; float _RimStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "SpriteLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 light : TEXCOORD1;
                float3 footWS : TEXCOORD2;
                float3 sunColor : TEXCOORD3;
                float localHeight : TEXCOORD4;
            };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = v.uv;
                o.localHeight = v.positionOS.y;
                o.color = v.color * _Color;
                float3 toCamera = normalize(GetCameraPositionWS() - positionWS);
                float3 n = normalize(float3(0, 1, 0) * 0.56 + toCamera * 0.44);
                Light sunLight = GetMainLight();
                float ndl = saturate(dot(n, sunLight.direction) * 0.62 + 0.42);
                o.sunColor = sunLight.color;
                o.light = sunLight.color * ndl + SampleSH(n) * 0.78;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                uint count = GetAdditionalLightsCount();
                for (uint l = 0; l < count; l++)
                {
                    Light glow = GetAdditionalLight(l, positionWS);
                    o.light += glow.color * glow.distanceAttenuation * 0.92;
                }
                #endif
                // Shadow is sampled at the sprite's pivot (its feet on the ground), so a whole
                // character darkens smoothly when walking into a building's shadow.
                o.footWS = TransformObjectToWorld(float3(0, 0, 0));
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                clip(c.a - 0.01);

                // Subtle HD-2D sunlit top-rim highlight on sprite silhouettes (buildings & units).
                float2 texel = _MainTex_TexelSize.xy;
                float aUp = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(0, texel.y)).a;
                float aLeft = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(-texel.x, 0)).a;
                float rimTop = saturate(c.a - aUp);
                float rimSide = saturate(c.a - aLeft) * 0.55;
                float rim = saturate(rimTop + rimSide) * _RimStrength;

                // Subtle vertical depth gradient keeps roofs/heads bright and foundations grounded.
                float heightBoost = lerp(0.92, 1.06, saturate(i.localHeight));

                float shadow = GetMainLight(TransformWorldToShadowCoord(i.footWS + float3(0, 0.05, 0))).shadowAttenuation;
                float3 shadeTint = lerp(float3(0.76, 0.82, 1.04), float3(1.0, 1.0, 1.0), shadow);
                c.rgb *= i.light * heightBoost * lerp(0.64, 1.0, shadow) * shadeTint;
                c.rgb += i.sunColor * rim * lerp(0.45, 1.0, shadow) * c.a;
                return c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float alpha : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(float3(0, 0, -1));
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
                o.uv = v.uv;
                o.alpha = v.color.a * _Color.a;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
