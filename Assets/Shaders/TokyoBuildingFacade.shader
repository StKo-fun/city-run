Shader "MinatoTag/TokyoBuildingFacade"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Smoothness;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 nWS = normalize(input.normalWS);
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;

                // Bright Tokyo architectural block palette
                float2 blockId = floor(input.positionWS.xz / 16.0);
                float h = Hash21(blockId);
                half3 wallCol;
                half glassType = 0.0h;

                if (h < 0.18) {
                    wallCol = half3(0.78, 0.75, 0.69); // Warm ivory limestone
                } else if (h < 0.36) {
                    wallCol = half3(0.48, 0.58, 0.68); // Cool steel-blue glass
                    glassType = 0.7h;
                } else if (h < 0.54) {
                    wallCol = half3(0.73, 0.70, 0.65); // Light warm travertine
                } else if (h < 0.72) {
                    wallCol = half3(0.78, 0.80, 0.83); // Crisp silver-white curtain wall
                } else if (h < 0.86) {
                    wallCol = half3(0.56, 0.62, 0.68); // Pale cool-gray modern glass
                    glassType = 0.5h;
                } else {
                    wallCol = half3(0.68, 0.70, 0.72); // Clean architectural concrete
                }

                half3 albedo = wallCol * lerp(half3(1,1,1), baseTex + half3(0.15, 0.15, 0.15), 0.30h) * _BaseColor.rgb;
                half smooth = _Smoothness;

                if (abs(nWS.y) < 0.65h)
                {
                    // Multi-story Tokyo facade windows (3.4m floor height, 2.3m bay)
                    float horizCoord = (abs(nWS.x) > abs(nWS.z)) ? input.positionWS.z : input.positionWS.x;
                    float2 cell = float2(horizCoord / 2.3, input.positionWS.y / 3.4);
                    float2 f = frac(cell);
                    float2 cid = floor(cell);

                    float wx = smoothstep(0.14, 0.18, f.x) * (1.0 - smoothstep(0.82, 0.86, f.x));
                    float wy = smoothstep(0.24, 0.28, f.y) * (1.0 - smoothstep(0.80, 0.84, f.y));
                    half winMask = (half)(wx * wy);

                    // Horizontal floor spandrel bands
                    half slab = (half)smoothstep(0.0, 0.10, f.y);
                    albedo *= lerp(0.85h, 1.0h, slab);

                    float cellSeed = Hash21(cid + blockId * 7.0);
                    half fresnel = pow(saturate(1.0h - saturate(dot(nWS, viewDir))), 2.5h);
                    half3 glassBase = lerp(half3(0.16, 0.28, 0.42), half3(0.44, 0.58, 0.72), 0.35h + 0.55h * fresnel);
                    glassBase += half3(0.04, 0.04, 0.02) * (half)cellSeed;

                    half finalWin = winMask * (0.68h + 0.18h * glassType);
                    albedo = lerp(albedo, glassBase, finalWin);
                    smooth = lerp(smooth, 0.82h, finalWin);
                }
                else if (nWS.y >= 0.65h)
                {
                    // Sunlit rooftop deck (Linear)
                    float2 ruv = frac(input.positionWS.xz / 6.0);
                    half rline = (half)(smoothstep(0.0, 0.03, ruv.x) * smoothstep(0.0, 0.03, ruv.y));
                    albedo = lerp(half3(0.40, 0.42, 0.46), half3(0.52, 0.55, 0.58), rline);
                    smooth = 0.20h;
                }

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndotl = saturate(dot(nWS, mainLight.direction));
                half shadow = lerp(0.45h, 1.0h, mainLight.shadowAttenuation);
                half3 ambient = SampleSH(nWS) * 0.42h;
                half3 direct = mainLight.color * (ndotl * shadow * 0.42h);

                half3 halfVec = normalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(nWS, halfVec)), lerp(12.0h, 64.0h, smooth)) * smooth * 0.35h;

                half3 color = albedo * (ambient + direct) + mainLight.color * (spec * shadow);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
