// One orbiting rock chunk of the earth orb: the same rock and glowing cracks as the orb sphere, on a low-poly mesh.
// The look is the orb's own surface function (EarthOrbCore.hlsl: facets, posterised rock, Voronoi cracks sampled from the
// object-space direction, slow pulse, subtle rim; nothing is duplicated) fully faceted, plus two per-chunk extras that
// RockChunks drives through a MaterialPropertyBlock:
//   _Fade  1 = solid, 0 = gone. The chunk dissolves into crumbs: a noise of the direction is alpha-clipped against the
//          fade and the pixels about to vanish glow in the hot crack colour. RockChunks also scales the chunk with the
//          fade, so a chunk never pops in or out.
//   _Seed  varies the crack scale and the dissolve pattern from chunk to chunk.
// Opaque with alpha clip (depth write, no sorting), hand-written URP HLSL like HexFall/FlameBand. The vertex snap is the
// wind shield's shared WindShield_Snap_float. Time is wrapped inside EarthOrb_Surface_float (see EarthOrbCore.hlsl).
Shader "HexFall/EarthChunk"
{
    Properties
    {
        _RockDarkColor("Rock Dark", Color) = (0.09, 0.07, 0.06, 1)
        _RockLightColor("Rock Light", Color) = (0.38, 0.32, 0.27, 1)
        _CrackColor("Crack", Color) = (1, 0.45, 0.05, 1)
        _CrackHotColor("Crack Hot", Color) = (1, 0.78, 0.28, 1)
        _RimColor("Rim", Color) = (0.55, 0.4, 0.25, 1)
        _CrackScale("Crack scale", Float) = 1.3
        _CrackWidth("Crack width", Float) = 0.07
        _CrackStrength("Crack strength", Float) = 1
        _PulseSpeed("Pulse speed (cycles per second)", Float) = 0.25
        _PulseDepth("Pulse depth", Float) = 0.45
        _FacetStrength("Facet strength", Float) = 1
        _RimPower("Rim power", Float) = 3
        _RimStrength("Rim strength", Float) = 0.25
        _ColorSteps("Colour steps", Float) = 4
        _Fade("Fade", Range(0, 1)) = 1
        _Seed("Chunk seed", Float) = 0
        _SnapResolution("Vertex Snap Resolution", Vector) = (320, 180, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/VFX/EarthOrb/Shaders/EarthOrbCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RockDarkColor;
                half4 _RockLightColor;
                half4 _CrackColor;
                half4 _CrackHotColor;
                half4 _RimColor;
                float _CrackScale;
                float _CrackWidth;
                float _CrackStrength;
                float _PulseSpeed;
                float _PulseDepth;
                float _FacetStrength;
                float _RimPower;
                float _RimStrength;
                float _ColorSteps;
                float _Fade;
                float _Seed;
                float4 _SnapResolution;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 snapped;
                WindShield_Snap_float(input.positionOS.xyz, _SnapResolution.xy, snapped);
                output.positionCS = TransformObjectToHClip(snapped);
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = EarthOrb_Direction(input.positionOS);

                // Dissolve: the noise is cut against the fade (fade 1 keeps everything, fade 0 removes everything).
                float dissolve = WS_Noise(dir * 4.0 + _Seed * 1.7);
                float threshold = 1.0 - saturate(_Fade * 1.15);
                clip(dissolve - threshold);

                // Per-chunk variation of the crack pattern.
                float crackScale = _CrackScale * (1.0 + 0.3 * frac(_Seed * 0.0731));

                float3 color;
                float alpha;
                EarthOrb_Surface_float(input.positionOS, _RockDarkColor, _RockLightColor, _CrackColor, _CrackHotColor, _RimColor,
                    crackScale, _CrackWidth, _CrackStrength, _PulseSpeed, _PulseDepth, _FacetStrength,
                    _RimPower, _RimStrength, _ColorSteps, color, alpha);

                // Crumbs about to vanish glow hot.
                float ember = 1.0 - smoothstep(0.0, 0.07, dissolve - threshold);
                color = lerp(color, _CrackHotColor.rgb, ember * (1.0 - step(0.999, _Fade)));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
