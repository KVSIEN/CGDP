// The particles that hang in a reality's air (AmbientEffectsProfile): pollen, spores, dust, ash,
// snow, steam, sparks and VOID's low icy mist. Each is a soft round spot drawn from its UVs, so no
// texture is needed. Premultiplied: the particle colour arrives with its rgb already scaled by its
// opacity (AmbientParticles), so a particle whose alpha is lower than its rgb adds light instead of
// covering what is behind it, which is how spores and sparks glow in the same material as dust.
// Where a particle meets the floor or a wall it fades out over Soft Fade metres (the camera depth
// texture), so ground mist lying on the floor shows no hard line. The scene's fog is mixed in, so
// the atmosphere's blends (AtmosphereDirector) carry the particles with them.
Shader "CGD/Level/Ambient Mote"
{
    Properties
    {
        _Softness("Edge Softness (higher = a smaller bright middle)", Range(0.5, 4)) = 1.5
        _SoftFade("Soft Fade (metres, 0 = off)", Float) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half  _Softness;
                float _SoftFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  eyeDepth   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.color      = input.color;
                output.uv         = input.uv;
                output.screenPos  = ComputeScreenPos(position.positionCS);
                output.eyeDepth   = -position.positionVS.z;
                output.fogFactor  = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float fromMiddle = length(input.uv * 2.0 - 1.0);
                half mask = pow(saturate(1.0 - fromMiddle), _Softness);

                if (_SoftFade > 0.0)
                {
                    float2 screenUV = input.screenPos.xy / input.screenPos.w;
                    float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    mask *= saturate((sceneDepth - input.eyeDepth) / _SoftFade);
                }

                half4 colour = input.color * mask;
                // Fog covers the particle as it covers what is behind it: toward the fog colour by
                // as much of it as the particle covers.
                colour.rgb = MixFogColor(colour.rgb, unity_FogColor.rgb * colour.a, input.fogFactor);
                return colour;
            }
            ENDHLSL
        }
    }
}
