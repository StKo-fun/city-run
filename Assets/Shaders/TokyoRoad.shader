Shader "MinatoTag/TokyoRoad"
{
    Properties
    {
        _BaseMap ("Asphalt Albedo", 2D) = "white" {}
        _RoadDataMap ("Road Data Map", 2D) = "black" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.24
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
            TEXTURE2D(_RoadDataMap);
            SAMPLER(sampler_RoadDataMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Smoothness;
            CBUFFER_END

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
                half3 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half texLuma = dot(texCol, half3(0.3, 0.59, 0.11));

                // Vertical curb/bridge fascia and downward bridge underside caps rendered as concrete
                if (nWS.y < 0.5h)
                {
                    half3 wallCol = half3(0.48, 0.50, 0.53) * lerp(0.92h, 1.06h, texLuma) * _BaseColor.rgb;
                    float4 shadowCoordW = TransformWorldToShadowCoord(input.positionWS);
                    Light mainLightW = GetMainLight(shadowCoordW);
                    half ndotlW = saturate(dot(nWS, mainLightW.direction));
                    half shadowW = lerp(0.54h, 1.0h, mainLightW.shadowAttenuation);
                    half3 litWall = wallCol * (SampleSH(nWS) * 0.44h + mainLightW.color * (ndotlW * shadowW * 0.44h));
                    return half4(MixFog(litWall, input.fogFactor), 1.0h);
                }

                float2 dataUV = saturate(float2((input.positionWS.x + 900.0) / 1800.0, (input.positionWS.z + 900.0) / 2000.0));
                float4 rd = SAMPLE_TEXTURE2D(_RoadDataMap, sampler_RoadDataMap, dataUV);

                float distCurb = rd.r * 10.0;
                float halfWidth = max(2.0, rd.g * 12.0);
                float centerLine = rd.b;

                // Bright clean daylight slate-gray Tokyo asphalt (Linear)
                half grain = lerp(0.88h, 1.12h, texLuma);
                half3 asphaltCol = half3(0.14, 0.15, 0.175) * grain;
                half smooth = _Smoothness;

                // Smooth sunlit concrete sidewalk along wide street outer edges (distCurb < 1.35m)
                half sideMask = (halfWidth > 2.7) ? (1.0h - (half)smoothstep(1.22, 1.44, distCurb)) : 0.0h;
                float2 tileF = frac(input.positionWS.xz / 1.5);
                half tileLine = (half)(smoothstep(0.0, 0.05, tileF.x) * smoothstep(0.0, 0.05, tileF.y));
                half3 sidewalkCol = half3(0.43, 0.45, 0.48) * lerp(0.90h, 1.03h, tileLine) * lerp(0.95h, 1.04h, texLuma);

                // Smooth continuous yellow tactile paving strip (Tenji blocks) along sidewalk
                half tenjiMask = (half)(smoothstep(0.50, 0.62, distCurb) * (1.0 - smoothstep(0.84, 0.96, distCurb)));
                sidewalkCol = lerp(sidewalkCol, half3(0.82, 0.55, 0.04), tenjiMask * 0.88h);

                // Raised concrete curb border
                half curbMask = (half)(smoothstep(1.16, 1.24, distCurb) * (1.0 - smoothstep(1.36, 1.45, distCurb)));
                sidewalkCol = lerp(sidewalkCol, half3(0.58, 0.60, 0.63), curbMask);

                half3 roadCol = asphaltCol;

                // Narrow Tokyo side-street green pedestrian strip
                if (halfWidth < 3.4)
                {
                    half greenMask = (half)(smoothstep(0.08, 0.22, distCurb) * (1.0 - smoothstep(0.68, 0.82, distCurb)));
                    roadCol = lerp(roadCol, half3(0.07, 0.36, 0.15), greenMask * 0.85h);
                }

                // Crisp continuous white shoulder line along roadway edge
                float lineStart = (halfWidth < 3.4) ? 0.82 : 1.52;
                half shoulderMask = (half)(smoothstep(lineStart, lineStart + 0.07, distCurb) * (1.0 - smoothstep(lineStart + 0.18, lineStart + 0.26, distCurb)));
                roadCol = lerp(roadCol, half3(0.80, 0.82, 0.85), shoulderMask * 0.90h);

                // Smooth continuous Tokyo orange center line from medial-axis ridge (no crosswalk bars!)
                half centerMask = (half)smoothstep(0.42, 0.74, centerLine);
                roadCol = lerp(roadCol, half3(0.88, 0.42, 0.02), centerMask * 0.94h);

                half3 albedo = lerp(roadCol, sidewalkCol, sideMask) * _BaseColor.rgb;
                smooth = lerp(smooth, 0.14h, sideMask);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndotl = saturate(dot(nWS, mainLight.direction));
                half shadow = lerp(0.56h, 1.0h, mainLight.shadowAttenuation);
                half3 ambient = SampleSH(nWS) * 0.44h;
                half3 direct = mainLight.color * (ndotl * shadow * 0.44h);

                half3 color = albedo * (ambient + direct);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
