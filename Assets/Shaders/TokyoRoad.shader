Shader "MinatoTag/TokyoRoad"
{
    Properties
    {
        _BaseMap ("Asphalt Albedo", 2D) = "white" {}
        _RoadDataMap ("Road Data Map", 2D) = "black" {}
        _RoadDirMap ("Road Dir Map", 2D) = "black" {}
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
            TEXTURE2D(_RoadDirMap);
            SAMPLER(sampler_RoadDirMap);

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

                float2 dataUV = saturate(float2((input.positionWS.x + 900.0) / 1800.0, (input.positionWS.z + 900.0) / 2000.0));
                float4 rd = SAMPLE_TEXTURE2D(_RoadDataMap, sampler_RoadDataMap, dataUV);
                float4 rdir = SAMPLE_TEXTURE2D(_RoadDirMap, sampler_RoadDirMap, dataUV);

                float distCurb = rd.r * 16.0;
                float halfWidth = max(2.2, rd.g * 16.0);
                float crosswalkW = rd.b;

                float c2 = rdir.r * 2.0 - 1.0;
                float s2 = rdir.g * 2.0 - 1.0;
                float ang = 0.5 * atan2(s2, c2);

                float2 dir = float2(cos(ang), sin(ang));
                float2 perp = float2(-dir.y, dir.x);
                float along = dot(input.positionWS.xz, dir);
                float across = dot(input.positionWS.xz, perp);

                // Clean daylight sunlit Tokyo asphalt (Linear)
                half texLuma = dot(texCol, half3(0.3, 0.59, 0.11));
                half grain = lerp(0.84h, 1.16h, texLuma);
                half3 asphaltCol = half3(0.11, 0.12, 0.145) * grain;
                half smooth = _Smoothness;

                // Smooth sunlit Tokyo tiled sidewalk along real outer curb edges (distCurb < 1.50m)
                half sideMask = (halfWidth > 2.6) ? (1.0h - (half)smoothstep(1.30, 1.58, distCurb)) : 0.0h;
                float2 tileF = frac(input.positionWS.xz / 1.4);
                half tileLine = (half)(smoothstep(0.0, 0.05, tileF.x) * smoothstep(0.0, 0.05, tileF.y));
                half3 sidewalkCol = half3(0.42, 0.44, 0.47) * lerp(0.88h, 1.03h, tileLine) * lerp(0.95h, 1.05h, texLuma);

                // Yellow tactile paving strip (Tenji blocks) along sidewalk
                half tenjiMask = (half)(smoothstep(0.56, 0.72, distCurb) * (1.0 - smoothstep(0.96, 1.12, distCurb)));
                sidewalkCol = lerp(sidewalkCol, half3(0.82, 0.54, 0.04), tenjiMask * 0.90h);

                // Raised concrete curb border
                half curbMask = (half)(smoothstep(1.22, 1.32, distCurb) * (1.0 - smoothstep(1.48, 1.60, distCurb)));
                sidewalkCol = lerp(sidewalkCol, half3(0.60, 0.62, 0.65), curbMask);

                half3 roadCol = asphaltCol;

                // Narrow Tokyo side-street green pedestrian strip
                if (halfWidth < 3.4)
                {
                    half greenMask = (half)(smoothstep(0.08, 0.20, distCurb) * (1.0 - smoothstep(0.75, 0.90, distCurb)));
                    roadCol = lerp(roadCol, half3(0.06, 0.36, 0.14), greenMask * 0.90h);
                }

                // White shoulder edge line
                float lineStart = (halfWidth < 3.4) ? 0.90 : 1.65;
                half shoulderMask = (half)(smoothstep(lineStart, lineStart + 0.08, distCurb) * (1.0 - smoothstep(lineStart + 0.24, lineStart + 0.32, distCurb)));
                roadCol = lerp(roadCol, half3(0.82, 0.84, 0.87), shoulderMask * 0.92h);

                // Snap street angle to 22.5deg locally for razor-sharp straight zebra stripes & dashes
                float snapAng = round(ang / 0.392699) * 0.392699;
                float2 snapDir = float2(cos(snapAng), sin(snapAng));
                float2 snapPerp = float2(-snapDir.y, snapDir.x);
                float snapAlong = dot(input.positionWS.xz, snapDir);
                float snapAcross = dot(input.positionWS.xz, snapPerp);

                // Intersection zebra crosswalk stripes (tight corner band)
                if (crosswalkW > 0.72 && distCurb > 2.05)
                {
                    float zebraPhase = frac(snapAcross / 1.05);
                    half bar = (half)(smoothstep(0.08, 0.14, zebraPhase) * (1.0 - smoothstep(0.48, 0.54, zebraPhase)));
                    half cwFade = (half)smoothstep(0.72, 0.92, crosswalkW);
                    roadCol = lerp(roadCol, half3(0.84, 0.86, 0.89), bar * cwFade * 0.92h);
                }
                else
                {
                    // Tokyo amber-orange center line on wider streets & avenues
                    if (halfWidth > 3.8)
                    {
                        float centerDist = abs(distCurb - halfWidth);
                        half centerMask = 1.0h - (half)smoothstep(0.14, 0.28, centerDist);
                        roadCol = lerp(roadCol, half3(0.90, 0.40, 0.01), centerMask * 0.96h);
                    }
                    // Dashed white lane dividers on wide avenues
                    if (halfWidth > 6.2)
                    {
                        float laneDist = abs(abs(distCurb - halfWidth) - 3.3);
                        half laneLine = 1.0h - (half)smoothstep(0.10, 0.20, laneDist);
                        float dashPhase = frac(snapAlong / 8.0);
                        half dash = (half)(smoothstep(0.0, 0.05, dashPhase) * (1.0 - smoothstep(0.45, 0.50, dashPhase)));
                        roadCol = lerp(roadCol, half3(0.82, 0.84, 0.87), laneLine * dash * 0.92h);
                    }
                }

                half3 albedo = lerp(roadCol, sidewalkCol, sideMask) * _BaseColor.rgb;
                smooth = lerp(smooth, 0.14h, sideMask);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndotl = saturate(dot(nWS, mainLight.direction));
                half shadow = lerp(0.54h, 1.0h, mainLight.shadowAttenuation);
                half3 ambient = SampleSH(nWS) * 0.42h;
                half3 direct = mainLight.color * (ndotl * shadow * 0.42h);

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
