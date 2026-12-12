// Scattered elements (ScatterElement: grass, reeds, leaves, pebbles), drawn instanced over a
// world's ground (GroundCoverRenderer) or baked into a patch (ScatterPatch). The shape and colour
// are in the mesh (ScatterMeshData lists what each vertex carries); here they are swayed by the
// wind (WindDriver's globals: a steady lean, gusts as a noise drifting downwind, a shiver),
// pushed aside by anything walking through (ScatterBender), thinned out with distance (whole
// elements dropping out in the order of their rank, between _ThinStart and _ThinEnd metres), and lit from both faces, with light glowing through from
// behind. Lit by URP (main and additional lights, shadows, Forward+) and fogged.
Shader "CGD/Level/Scatter"
{
    Properties
    {
        _Smoothness("Smoothness", Range(0, 1)) = 0.1
        _Translucency("Light Through From Behind", Range(0, 1)) = 0.35
        _WindResponse("Wind Response", Range(0, 2)) = 1
        _ThinStart("Thins Out From (metres)", Float) = 10000
        _ThinEnd("Gone At (metres)", Float) = 20000
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _Smoothness;
            half _Translucency;
            half _WindResponse;
            float _ThinStart;
            float _ThinEnd;
        CBUFFER_END

        // Set by WindDriver. xy the direction across the ground, z the steady lean, w a gust's
        // extra lean (both shares of an element's length).
        float4 _CGDWind;
        // xy how far the gusts have drifted, z metres across a gust, w how hard tips shiver.
        float4 _CGDWindMotion;
        // Set by ScatterBender: where each thing pushing through stands (xyz, its foot) and how
        // far round it it pushes (w). The size matches ScatterBender.MaxBenders.
        float4 _CGDBenders[8];
        float _CGDBenderCount;

        struct ScatterAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            half4  color      : COLOR;     // rgb colour, a how far the wind moves it
            float4 shape      : TEXCOORD0; // x along, y rank, z flutter, w length (metres)
            float4 glow       : TEXCOORD1; // rgb emission, a how much it is lit like the ground
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float ScatterHash(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        // Smooth value noise, 0–1.
        float ScatterNoise(float2 p)
        {
            float2 cell = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = ScatterHash(cell);
            float b = ScatterHash(cell + float2(1, 0));
            float c = ScatterHash(cell + float2(0, 1));
            float d = ScatterHash(cell + float2(1, 1));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        // How far, as shares of an element's reach, the benders round it push it aside: away from
        // each, most right beside it, nothing at its radius or two metres above or below it.
        float2 ScatterBend(float3 positionWS)
        {
            float2 push = 0;
            int count = (int)_CGDBenderCount;
            for (int i = 0; i < 8; i++)
            {
                if (i >= count) break;
                float4 bender = _CGDBenders[i];
                float2 away = positionWS.xz - bender.xz;
                float apart = length(away);
                if (apart >= bender.w || abs(positionWS.y - bender.y) > 2.0) continue;
                float closeness = 1.0 - apart / bender.w;
                push += away / max(apart, 1e-3) * closeness * closeness;
            }
            return push;
        }

        // Where the vertex is once the wind (and anything pushing through) has moved it, in world space. `dropped` when its
        // element has thinned out at this distance: judged from the object's origin (a cluster,
        // or a patch), so a whole element goes at once rather than tearing.
        float3 ScatterPositionWS(ScatterAttributes input, out bool dropped)
        {
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 originWS = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float scale = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
            float bendable = input.shape.w * scale * input.color.a;
            float reach = bendable * _WindResponse;

            float2 direction = _CGDWind.xy;
            float gust = ScatterNoise((positionWS.xz - _CGDWindMotion.xy) / max(_CGDWindMotion.z, 0.1));
            float push = min(_CGDWind.z + _CGDWind.w * gust, 1.2);
            float rank = input.shape.y;
            float shiver = sin(_Time.y * (7.0 + rank * 5.0) + rank * 40.0) * input.shape.z * _CGDWindMotion.w * 0.15;
            float2 across = float2(-direction.y, direction.x);
            float2 lean = (direction * push + across * shiver) * reach;
            float2 bend = ScatterBend(positionWS) * bendable;
            float bendLength = length(bend);
            if (bendLength > bendable) bend *= bendable / bendLength; // laid flat at most
            lean += bend;
            positionWS.xz += lean;
            // Bending over, not stretching: the further it leans, the lower its tip.
            float leanShare = length(lean) / max(input.shape.w * scale, 1e-3);
            positionWS.y -= min(leanShare * leanShare, 1.0) * input.shape.w * scale * input.shape.x * 0.5;

            float cameraDistance = length(GetCameraPositionWS() - originWS);
            float keep = 1.0 - saturate((cameraDistance - _ThinStart) / max(_ThinEnd - _ThinStart, 0.01));
            dropped = rank >= keep;
            return positionWS;
        }

        // Clip space, or a point nothing rasterises when the element has dropped out.
        float4 ScatterClip(float3 positionWS, bool dropped)
        {
            return dropped ? float4(0, 0, 0, 1) : TransformWorldToHClip(positionWS);
        }

        // Faces the viewer, then leans toward up by the element's ground lighting share.
        float3 ScatterNormal(float3 normalWS, half faceSign, half groundLighting)
        {
            float3 normal = normalize(normalWS) * faceSign;
            return normalize(lerp(normal, float3(0, 1, 0), groundLighting));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half3  albedo     : TEXCOORD2;
                half4  glow       : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
            };

            Varyings Vert(ScatterAttributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                bool dropped;
                float3 positionWS = ScatterPositionWS(input, dropped);
                output.positionCS = ScatterClip(positionWS, dropped);
                output.positionWS = positionWS;
                output.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                output.albedo     = input.color.rgb;
                output.glow       = input.glow;
                output.fogFactor  = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 normalWS = ScatterNormal(input.normalWS, IS_FRONT_VFACE(face, 1.0, -1.0), input.glow.a);
                float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirection;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = input.albedo;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1.0;
                surface.emission = input.glow.rgb;
                surface.alpha = 1.0;

                half4 color = UniversalFragmentPBR(inputData, surface);

                // Looking toward the sun through a blade lights it from behind.
                Light sun = GetMainLight(inputData.shadowCoord);
                half through = pow(saturate(dot(viewDirection, -sun.direction)), 4.0) * _Translucency;
                color.rgb += input.albedo * sun.color * (through * sun.shadowAttenuation);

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
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // Set by URP for the light whose shadow map is being drawn.
            float3 _LightDirection;
            float3 _LightPosition;

            float4 Vert(ScatterAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                bool dropped;
                float3 positionWS = ScatterPositionWS(input, dropped);
                if (dropped) return float4(0, 0, 0, 1);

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
            #pragma multi_compile_instancing

            float4 Vert(ScatterAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                bool dropped;
                float3 positionWS = ScatterPositionWS(input, dropped);
                return ScatterClip(positionWS, dropped);
            }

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
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                half   ground     : TEXCOORD1;
            };

            Varyings Vert(ScatterAttributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                bool dropped;
                float3 positionWS = ScatterPositionWS(input, dropped);
                output.positionCS = ScatterClip(positionWS, dropped);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.ground = input.glow.a;
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 normalWS = ScatterNormal(input.normalWS, IS_FRONT_VFACE(face, 1.0, -1.0), input.ground);
                return half4(normalWS, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
