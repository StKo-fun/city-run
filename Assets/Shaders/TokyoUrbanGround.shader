Shader "MinatoTag/TokyoUrbanGround"
{
    Properties
    {
        _BaseMap ("Detail Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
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
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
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
                half texLuma = dot(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb, half3(0.3, 0.59, 0.11));

                float n1 = ValueNoise(input.positionWS.xz * 0.04);
                float n2 = ValueNoise(input.positionWS.xz * 0.25);
                float turf = ValueNoise(input.positionWS.xz * 2.2);
                float grassBlend = smoothstep(0.30, 0.56, n1 * 0.72 + n2 * 0.28);

                // Crisp sunny emerald Shiba Park turf + warm sunlit natural earth/stone (no grid lines on hills!)
                half3 parkGrass = lerp(half3(0.07, 0.30, 0.06), half3(0.16, 0.44, 0.10), (half)(n2 * 0.55 + turf * 0.45));
                half3 urbanPaving = half3(0.44, 0.43, 0.39) * lerp(0.88h, 1.06h, (half)turf) * lerp(0.92h, 1.06h, texLuma);

                half slopeStone = 1.0h - (half)smoothstep(0.75, 0.92, nWS.y);
                half3 albedo = lerp(urbanPaving, parkGrass, saturate((half)grassBlend * (1.0h - slopeStone * 0.60h)));
                albedo *= _BaseColor.rgb;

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
