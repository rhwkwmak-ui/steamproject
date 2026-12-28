// HD-2D diorama ground (R03, URP). Real 3D height field lit by the main light with soft shadows
// and additional point lights (torches, glows). Surface detail is quantised to 32 texels per cell
// to match the 32-px pixel art. uv = map coordinates; skirt faces carry uv.y < -40
// (uv.y + 50 = depth below the rim). Albedo is designed in sRGB and converted once.
Shader "LivingNation/Highland Field"
{
    Properties { _Biomes("Terrain",2D)="black"{} _Ground("Ground tiles (optional)",2D)="black"{} _UseGround("Use tiles",Float)=0 _Extent("Map size",Vector)=(1,1,0,0) }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque"}
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Biomes); SAMPLER(sampler_Biomes);
        TEXTURE2D(_Ground); SAMPLER(sampler_Ground);
        CBUFFER_START(UnityPerMaterial)
            float4 _Extent; float _UseGround;
        CBUFFER_END
        ENDHLSL

        Pass {
            Name "ForwardLit"
            Tags {"LightMode"="UniversalForward"}
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
            struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float3 normalWS:TEXCOORD1;float3 positionWS:TEXCOORD2;};
            Varyings vert(Attributes v){Varyings o;o.positionWS=TransformObjectToWorld(v.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);o.uv=v.uv;o.normalWS=TransformObjectToWorldNormal(v.normalOS);return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){
                float2 i=floor(p),f=frac(p);f=f*f*(3.-2.*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            // Two tile repeats per cell = 32 texels per cell, the sprites' pixel density; each repeat
            // is mirrored by a cell hash so the 16-px tile grid does not read as a checkerboard.
            float3 tile(float index,float2 p){float2 cell=floor(p*2.);float2 q=frac(p*2.);
                float r=hash(cell+index*7.);q=r>.5?float2(1.-q.x,q.y):q;q=frac(r*4.)>.5?float2(q.x,1.-q.y):q;
                return LinearToSRGB(SAMPLE_TEXTURE2D(_Ground,sampler_Ground,float2((index+q.x)/8.,q.y)).rgb);}
            float4 frag(Varyings i):SV_Target {
                float3 n=normalize(i.normalWS);
                float3 c;
                if (i.uv.y < -40.) {
                    // Earthen skirt: warm soil strata, darker towards the base.
                    float depth=i.uv.y+50.;
                    float2 q=floor(float2(i.uv.x*8.,depth*16.))/float2(8.,16.);
                    float band=floor(depth*5.+noise(float2(q.x*1.7,0.))*0.6);
                    c=lerp(float3(.62,.46,.30),float3(.46,.32,.22),frac(band*.37));
                    c=lerp(c,float3(.40,.42,.30),step(depth,.07));
                    c*=.93+.12*hash(q);
                    c*=1.-saturate(depth/1.6)*.35;
                } else {
                    float2 p=floor(i.uv*32.)/32.;
                    float2 iso=float2(p.x-p.y,(p.x+p.y)*.5);
                    float4 m=SAMPLE_TEXTURE2D(_Biomes,sampler_Biomes,p/_Extent.xy);
                    // Pixel-crisp, ragged biome edges instead of a soft blend.
                    float rag=(noise(p*2.6)-.5)*.34+(hash(floor(p*16.)+5.)-.5)*.16;
                    m.g=saturate(m.g+rag*step(.02,m.g)*step(m.g,.98));m.b=saturate(m.b+rag*step(.02,m.b)*step(m.b,.98));
                    float patch=noise(p*.29)*.63+noise(p*1.23)*.37;
                    float tuft=noise(float2(iso.x*13.,iso.y*18.));
                    float sun=smoothstep(.31,.72,patch);
                    float3 meadow=lerp(float3(.40,.60,.29),float3(.53,.70,.32),sun);
                    meadow*=.94+.10*hash(floor(p*16.));
                    meadow+=step(.78,tuft)*float3(.08,.08,.02)-step(tuft,.2)*float3(.05,.06,.03);
                    float dune=sin(iso.y*8.+3.*noise(p*.37)+iso.x*1.5);
                    float3 sand=lerp(float3(.80,.66,.44),float3(.90,.80,.58),patch+.13*dune);
                    if (_UseGround>.5) {
                        float flowers=step(.93,hash(floor(p)+17.));
                        meadow=lerp(lerp(tile(0.,p),tile(1.,p),step(.5,patch*.7+hash(floor(p*2.))*.3)),tile(2.,p),flowers);
                        meadow*=lerp(float3(.90,.95,.88),float3(1.06,1.04,.94),sun);
                        sand=lerp(sand,tile(4.+step(.5,patch),p),.57);
                    }
                    // R30 Elden Ring Limgrave x Octopath HD-2D rich mossy meadow, weathered cliff strata & sparkling river
                    float glade = sun;
                    meadow = lerp(meadow, float3(.19,.30,.17), .48 - .28 * glade);
                    meadow *= float3(.96, .95, .90);
                    // Subtle warm-ochre dirt speckles & mossy shadows break up flat grass plains
                    float wildDirt = smoothstep(.66, .84, noise(p * .45 + 13.7));
                    meadow = lerp(meadow, float3(.38,.31,.21), wildDirt * .26);
                    sand = lerp(sand, float3(.70,.56,.38), .40);
                    c = lerp(meadow, sand, smoothstep(.40, .54, m.g));
                    float steep = 1. - saturate(n.y);
                    float3 stone = lerp(float3(.36,.33,.30), float3(.56,.52,.45), noise(p * 3.));
                    stone = lerp(stone, float3(.24,.22,.23), smoothstep(.22, .58, steep));
                    stone += floor(4. * noise(p * 6.)) * .022;
                    if (_UseGround > .5) stone = lerp(tile(7., p * 1.5), tile(6., p * 1.5), smoothstep(.22, .58, steep)) * .86;
                    // Subtle weathered mossy crown on flat cliff tops
                    stone = lerp(stone, float3(.28,.38,.22), (1. - smoothstep(.05, .32, steep)) * smoothstep(.52, .78, patch) * .35);
                    c = lerp(c, stone, smoothstep(.36, .50, m.b));
                    // R30 weathered cobblestone keep courtyard & royal crossroad paving (purely visual, respects water & rock)
                    float2 wCell = floor(i.positionWS.xz * 1.41421356 * 16.) / 16.;
                    float2 fromKeep = wCell - float2(15.5, 15.5);
                    float plazaDist = max(abs(fromKeep.x), abs(fromKeep.y));
                    float plazaMask = 1. - smoothstep(2.45, 3.10, plazaDist + (noise(wCell * 2.2) - .5) * .35);
                    float roadS = (1. - smoothstep(.55, .95, abs(fromKeep.x) + (noise(wCell * 1.9) - .5) * .25)) * smoothstep(2.0, 2.8, -fromKeep.y) * (1. - smoothstep(8.5, 11.5, -fromKeep.y));
                    float roadW = (1. - smoothstep(.55, .95, abs(fromKeep.y) + (noise(wCell * 1.9 + 5.) - .5) * .25)) * smoothstep(2.0, 2.8, -fromKeep.x) * (1. - smoothstep(7.5, 10.5, -fromKeep.x));
                    float cobbleMask = saturate(max(plazaMask, max(roadS, roadW))) * (1. - smoothstep(.18, .42, m.b)) * (1. - smoothstep(.08, .30, m.r));
                    if (cobbleMask > .01) {
                        float2 cb = wCell * 4.0;
                        float row = floor(cb.y);
                        float2 st = float2(cb.x + (fmod(row, 2.0) * 0.5), cb.y);
                        float2 f = frac(st);
                        float mortar = step(0.10, f.x) * step(f.x, 0.90) * step(0.12, f.y) * step(f.y, 0.88);
                        float sid = hash(floor(st) + 31.0);
                        float3 cobbleCol = lerp(float3(.22, .20, .21), lerp(float3(.46, .43, .38), float3(.62, .58, .50), sid), mortar);
                        cobbleCol *= .92 + .14 * hash(floor(wCell * 16.0));
                        c = lerp(c, cobbleCol, cobbleMask * .86);
                    }
                    float shore = smoothstep(.12, .48, m.r);
                    float3 water = lerp(float3(.26,.58,.64), float3(.11,.31,.46), smoothstep(.36, .92, m.r));
                    float crest = sin(iso.y * 35. + noise(p * 1.4) * 7. + _Time.y * 1.35);
                    water += smoothstep(.84, .99, crest) * smoothstep(.50, .84, noise(float2(iso.x * 2., iso.y * 10.))) * .24;
                    water += float3(.24,.23,.15) * (1. - smoothstep(.18, .44, m.r));
                    float foam = (1. - smoothstep(.0, .08, abs(m.r - .44 + .023 * crest))) * smoothstep(.28, .72, patch);
                    water += float3(.30,.34,.32) * foam;
                    // Slow light caustics and star-like glints on open water.
                    float ripple = noise(float2(iso.x * 3. + _Time.y * .22, iso.y * 9. - _Time.y * .15));
                    water += float3(.12,.16,.24) * smoothstep(.60, .78, ripple);
                    water += float3(.48,.46,.54) * step(.984, hash(floor(p * 16.) + floor(_Time.y * 1.5))) * step(.48, m.r);
                    c = lerp(c, water, shore);
                    float boundary = smoothstep(.24, .68, m.a) * step(.34, frac((p.x + p.y) * 1.42)) * (1. - shore);
                    c = lerp(c, float3(.92,.76,.42), boundary * .68);
                    c *= .93 + .09 * noise(p * .19);
                }
                c = SRGBToLinear(c);
                // Soft wrap lighting keeps shade readable; shadowed ground tints cool twilight-slate, not flat black.
                Light sunLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = sunLight.shadowAttenuation;
                float ndl = saturate(dot(n, sunLight.direction) * .68 + .32);
                float3 direct = sunLight.color * ndl * lerp(.26, 1.04, shadow);
                float3 ambient = SampleSH(n);
                float3 lit = c * (direct + ambient * .66);
                lit = lerp(lit, lit * float3(.75,.81,1.12), (1. - shadow) * .58);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint l = 0; l < count; l++) { Light glow = GetAdditionalLight(l, i.positionWS); lit += c * glow.color * glow.distanceAttenuation * saturate(dot(n, glow.direction) * .55 + .45) * 1.35; }
                #endif
                return float4(lit, 1);
            }
            ENDHLSL
        }

        Pass {
            Name "ShadowCaster"
            Tags {"LightMode"="ShadowCaster"}
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;};
            float4 vert(Attributes v):SV_POSITION{
                float3 p=TransformObjectToWorld(v.positionOS.xyz);float3 n=TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir=normalize(_LightPosition-p);
                #else
                float3 dir=_LightDirection;
                #endif
                float4 cs=TransformWorldToHClip(ApplyShadowBias(p,n,dir));
                #if UNITY_REVERSED_Z
                cs.z=min(cs.z,UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z=max(cs.z,UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;}
            half4 frag():SV_Target{return 0;}
            ENDHLSL
        }

        Pass {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes {float4 positionOS:POSITION;};
            float4 vert(Attributes v):SV_POSITION{return TransformObjectToHClip(v.positionOS.xyz);}
            half frag():SV_Target{return 0;}
            ENDHLSL
        }
    }
}
