// Rolling ground (GroundMeshBuilder): four colours mixed by weights the mesh carries in its vertex
// colours (heather in red, rock in green, earth in blue; the rest grass), worked out where the land is
// known (slope, height, paths), so no per-tile materials or splat textures are needed. A grey
// detail texture is projected three ways (triplanar), so cliff faces don't stretch it. Lit by URP
// (main and additional lights, shadows, Forward+), fogged, and cast into shadow maps.
Shader "CGD/Level/Ground Blend"
{
    Properties
    {
        _GrassColor("Grass", Color) = (0.32, 0.46, 0.2, 1)
        _HeatherColor("Heather", Color) = (0.22, 0.33, 0.15, 1)
        _RockColor("Rock", Color) = (0.46, 0.45, 0.42, 1)
        _EarthColor("Earth", Color) = (0.4, 0.34, 0.25, 1)
        _DetailMap("Detail (grey, 0.5 = none)", 2D) = "grey" {}
        _DetailScale("Detail Metres", Float) = 4
        _DetailStrength("Detail Strength", Range(0, 1)) = 0.35
        _Smoothness("Smoothness", Range(0, 1)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _GrassColor;
            half4 _HeatherColor;
            half4 _RockColor;
            half4 _EarthColor;
            float4 _DetailMap_ST;
            float _DetailScale;
            half _DetailStrength;
            half _Smoothness;
        CBUFFER_END

        TEXTURE2D(_DetailMap);
        SAMPLER(sampler_DetailMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  weights    : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                output.weights    = input.color;
                output.fogFactor  = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            // The detail texture projected along each axis, blended by how much the surface faces it.
            half Detail(float3 positionWS, float3 normalWS)
            {
                float3 blend = pow(abs(normalWS), 4.0);
                blend /= max(blend.x + blend.y + blend.z, 1e-4);
                float scale = 1.0 / max(_DetailScale, 0.01);
                half x = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, positionWS.zy * scale).r;
                half y = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, positionWS.xz * scale).r;
                half z = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, positionWS.xy * scale).r;
                return x * blend.x + y * blend.y + z * blend.z;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                half3 w = saturate(input.weights.rgb);
                half grass = saturate(1.0 - w.r - w.g - w.b);
                half total = max(grass + w.r + w.g + w.b, 1e-4);
                half3 albedo = (_GrassColor.rgb * grass + _HeatherColor.rgb * w.r + _RockColor.rgb * w.g + _EarthColor.rgb * w.b) / total;
                albedo *= lerp(1.0, Detail(input.positionWS, normalWS) * 2.0, _DetailStrength);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1.0;
                surface.alpha = 1.0;

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // Set by URP for the light whose shadow map is being drawn.
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }

            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normalWS), 0.0); }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
