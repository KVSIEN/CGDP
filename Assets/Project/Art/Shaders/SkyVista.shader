// The sky dome over an open-air room with a vista beyond it (VistaProfile, set by VistaMaterials):
// the dome's own sky (its gradient or broken rim, from _BaseMap), and in front of it what lies
// beyond the room, worked out per pixel from the view ray rather than drawn as geometry. The vista
// is projected with the sky, so where the sky's alpha is 0 (the ship showing through its broken
// rim: hull plating, seams of light) the ship shows through the vista too.
//   - a sea: the ray meets a flat plane at the sea's height; the water deepens looking down and
//     shines with the sky looking across, rippled by a drifting tileable texture;
//   - up to three layers, each a ring of silhouettes round the level's middle at its distance: the
//     ray meets the ring (camera inside it), and the silhouette's strip is read where it lands;
//   - haze over each by its true distance, toward the haze colour (the sky's horizon by default),
//     so the sea's far edge and the farthest layers fade into the sky without a line.
// Since each layer sits at its real distance, walking or strafing moves it as much as something
// that far would. Everything is in world space round one origin per level and deck, so every dome
// sharing a material shows one continuous view. Unlit; the scene's fog is mixed in as on the
// level's geometry, so the atmosphere's blends (AtmosphereDirector) carry the vista with them.
Shader "CGD/Level/Sky Vista"
{
    Properties
    {
        _BaseMap("Sky", 2D) = "white" {}
        _BaseColor("Sky Tint", Color) = (1, 1, 1, 1)
        _VistaOrigin("Origin (level middle, sea height)", Vector) = (0, 0, 0, 0)
        _HazeColor("Haze", Color) = (0.78, 0.86, 0.92, 1)
        _HazeDensity("Haze Density (per metre)", Float) = 0.0008
        _SeaOn("Sea", Float) = 1
        _SeaColor("Sea Deep", Color) = (0.11, 0.24, 0.3, 1)
        _SeaShine("Sea Shine", Color) = (0.62, 0.74, 0.82, 1)
        _WaveMap("Ripples (grey, tileable)", 2D) = "grey" {}
        _WaveShape("Ripples (1/scale, drift, strength)", Vector) = (0.04, 0.05, 0.25, 0)
        _Layer0Map("Layer 0 (nearest)", 2D) = "white" {}
        _Layer0Color("Layer 0 Colour (alpha 0 = unused)", Color) = (0, 0, 0, 0)
        _Layer0Shape("Layer 0 (distance, base, height, repeats)", Vector) = (300, 0, 60, 1)
        _Layer1Map("Layer 1", 2D) = "white" {}
        _Layer1Color("Layer 1 Colour (alpha 0 = unused)", Color) = (0, 0, 0, 0)
        _Layer1Shape("Layer 1 (distance, base, height, repeats)", Vector) = (900, 0, 150, 1)
        _Layer2Map("Layer 2 (farthest)", 2D) = "white" {}
        _Layer2Color("Layer 2 Colour (alpha 0 = unused)", Color) = (0, 0, 0, 0)
        _Layer2Shape("Layer 2 (distance, base, height, repeats)", Vector) = (2500, 0, 400, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            float4 _VistaOrigin;
            half4  _HazeColor;
            float  _HazeDensity;
            float  _SeaOn;
            half4  _SeaColor;
            half4  _SeaShine;
            float4 _WaveMap_ST;
            float4 _WaveShape;
            float4 _Layer0Map_ST;
            half4  _Layer0Color;
            float4 _Layer0Shape;
            float4 _Layer1Map_ST;
            half4  _Layer1Color;
            float4 _Layer1Shape;
            float4 _Layer2Map_ST;
            half4  _Layer2Color;
            float4 _Layer2Shape;
        CBUFFER_END

        TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
        TEXTURE2D(_WaveMap);   SAMPLER(sampler_WaveMap);
        TEXTURE2D(_Layer0Map); SAMPLER(sampler_Layer0Map);
        TEXTURE2D(_Layer1Map); SAMPLER(sampler_Layer1Map);
        TEXTURE2D(_Layer2Map); SAMPLER(sampler_Layer2Map);
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.uv         = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor  = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            // `colour` seen through `metres` of haze.
            half3 Hazed(half3 colour, float metres)
            {
                half haze = 1.0 - exp(-_HazeDensity * metres);
                return lerp(colour, _HazeColor.rgb, haze);
            }

            // The sea where the ray meets it, over `behind`; the ray must point down from above it.
            half3 Sea(half3 behind, float3 camera, float3 ray)
            {
                float seaY = _VistaOrigin.y;
                if (_SeaOn < 0.5 || ray.y > -1e-4 || camera.y <= seaY) return behind;

                float metres = (seaY - camera.y) / ray.y;
                float2 spot = camera.xz + ray.xz * metres;
                float drift = _Time.y * _WaveShape.y;
                // Two samples drifting across each other, so the ripples never slide as one sheet.
                half a = SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, spot * _WaveShape.x + float2(drift, drift * 0.37)).r;
                half b = SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, spot * _WaveShape.x * 1.7 - float2(drift * 0.61, drift)).r;
                half ripple = (a + b - 1.0) * _WaveShape.z;
                // Looking straight down: the deep water; skimming the surface: the sky's shine.
                half glance = pow(1.0 - saturate(-ray.y), 5.0);
                half3 water = lerp(_SeaColor.rgb, _SeaShine.rgb, glance) * (1.0 + ripple);
                return Hazed(water, metres);
            }

            // One layer over `behind`: where the ray leaves the ring of radius shape.x round the
            // origin, the strip read at that spot (its base shape.y and height shape.z above the
            // sea, repeated shape.w times round); solid below the strip, nothing above it or under the sea.
            half3 Layer(half3 behind, float3 camera, float3 ray, TEXTURE2D_PARAM(map, samplerMap), half4 tint, float4 shape)
            {
                if (tint.a <= 0.0) return behind;

                float2 fromMiddle = camera.xz - _VistaOrigin.xz;
                float a = dot(ray.xz, ray.xz);
                float b = dot(fromMiddle, ray.xz);
                float c = dot(fromMiddle, fromMiddle) - shape.x * shape.x;
                // Straight up or down, or the camera outside the ring: the ring isn't before it.
                if (a < 1e-6 || c >= 0.0) return behind;

                float metres = (-b + sqrt(b * b - a * c)) / a;
                float3 spot = camera + ray * metres;
                float above = spot.y - _VistaOrigin.y;
                float v = (above - shape.y) / max(shape.z, 1e-3);
                if (above < 0.0 || v > 1.0) return behind;

                float2 bearing = spot.xz - _VistaOrigin.xz;
                float u = atan2(bearing.y, bearing.x) * (0.5 * INV_PI) * shape.w;
                // Level 0: the angle wraps from -0.5 to 0.5 behind the camera, and a mip chosen
                // across that jump would draw a seam.
                half4 strip = SAMPLE_TEXTURE2D_LOD(map, samplerMap, float2(u, saturate(v)), 0);
                half3 colour = Hazed(strip.rgb * tint.rgb, metres);
                return lerp(behind, colour, strip.a * tint.a);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 camera = _WorldSpaceCameraPos;
                float3 ray = normalize(input.positionWS - camera);

                half4 sky = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 colour = sky.rgb * _BaseColor.rgb;
                // Kept where the ship shows through (alpha 0): the vista is only projected with the sky.
                half3 dome = colour;
                colour = Sea(colour, camera, ray);
                // Far to near, each over what lies behind it.
                colour = Layer(colour, camera, ray, TEXTURE2D_ARGS(_Layer2Map, sampler_Layer2Map), _Layer2Color, _Layer2Shape);
                colour = Layer(colour, camera, ray, TEXTURE2D_ARGS(_Layer1Map, sampler_Layer1Map), _Layer1Color, _Layer1Shape);
                colour = Layer(colour, camera, ray, TEXTURE2D_ARGS(_Layer0Map, sampler_Layer0Map), _Layer0Color, _Layer0Shape);
                colour = lerp(dome, colour, sky.a);

                colour = MixFog(colour, input.fogFactor);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }

            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
