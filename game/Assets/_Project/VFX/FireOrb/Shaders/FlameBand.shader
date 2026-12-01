// One flame band of the fire orb: a continuous strip hugging the sphere (the FlameBandMesh patch of a shell just outside
// the orb). U runs across the arc, V from the bottom (0) to the top (1) of the band. There is no cut-out silhouette:
// the strip is a surface of fire. Value noise flows up through it, the left/right edges and the bottom fade softly, and
// near the top the noise ragged-cuts the strip into tongues. Colours run core -> mid -> edge like M_FireOrb and are
// posterised (_Steps) for the PSX look. Alpha-blended (not additive: the orb under it is additive and already bright,
// so an additive band would vanish on it), ZWrite off, Cull Off, vertex snap shared with SG_WindShield
// (WindShieldShared.hlsl, not duplicated).
//
// Hand-written URP HLSL rather than a Shader Graph, like HexFall/WindCurrent: the maths is a few lines and easier to read
// and diff as text. FlameBands drives _Fade and _Seed per band through a MaterialPropertyBlock.
//
// The rise scrolls the noise with a flow-map phase: two copies half a cycle apart cross-fade, and the phase is
// frac(wrapped time * speed), so time never grows inside the noise. Time is wrapped (fmod 100 s) BEFORE it is multiplied
// by the speed, so the product stays small and precise in long WebGL sessions; speeds that are multiples of 0.01 cycles
// per second make the wrap seamless (the second layer runs 1.6x faster).
Shader "HexFall/FlameBand"
{
    Properties
    {
        [MainColor] _CoreColor("Core Color", Color) = (1, 0.92, 0.45, 1)
        _MidColor("Mid Color", Color) = (1, 0.42, 0.06, 1)
        _EdgeColor("Edge Color", Color) = (0.72, 0.07, 0.02, 1)
        _Fade("Fade", Range(0, 1)) = 1
        _Seed("Noise seed", Float) = 0
        _RiseSpeed("Rise speed (cycles per second)", Float) = 0.9
        _Steps("Colour/alpha steps", Float) = 4
        _SnapResolution("Vertex Snap Resolution", Vector) = (320, 180, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _EdgeColor;
                float _Fade;
                float _Seed;
                float _RiseSpeed;
                float _Steps;
                float4 _SnapResolution;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 snapped;
                WindShield_Snap_float(input.positionOS.xyz, _SnapResolution.xy, snapped);
                output.positionCS = TransformObjectToHClip(snapped);
                output.uv = input.uv;
                return output;
            }

            // Noise scrolling up: two copies half a cycle apart, cross-faded so the wrap of frac() is invisible.
            float RisingNoise(float2 p, float cycle, float seed)
            {
                float phaseA = frac(cycle);
                float phaseB = frac(cycle + 0.5);
                float a = WS_Noise(float3(p.x + seed, p.y - phaseA * 1.6, seed * 0.37));
                float b = WS_Noise(float3(p.x + seed, p.y - phaseB * 1.6, seed * 0.37 + 3.7));
                return lerp(b, a, 1.0 - abs(2.0 * phaseA - 1.0));
            }

            float Posterise(float value, float steps)
            {
                return steps >= 2.0 ? floor(saturate(value) * steps + 0.5) / steps : saturate(value);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float u = saturate(input.uv.x);
                float v = saturate(input.uv.y);
                float wrapped = fmod(_Time.y, 100.0);
                float cycle = wrapped * _RiseSpeed + _Seed * 0.173;
                float cycleFine = wrapped * _RiseSpeed * 1.6 + _Seed * 0.291;

                // Vertically stretched noise: long licking streaks that flow up the strip.
                float broad = RisingNoise(float2(u * 4.0, v * 1.8), cycle, _Seed);
                float fine = RisingNoise(float2(u * 9.0 + 7.0, v * 3.2), cycleFine, _Seed + 11.0);

                // A surface of fire: dense body, with thin spots from the noise (never a cut-out shape).
                float density = smoothstep(0.12, 0.7, broad * 0.6 + fine * 0.4 + (1.0 - v) * 0.3);

                // Soft ragged fade at the left/right edges, soft fade at the bottom.
                float side = smoothstep(0.0, 0.3, min(u, 1.0 - u) + (fine - 0.5) * 0.18);
                float bottom = smoothstep(0.0, 0.22, v + (broad - 0.5) * 0.1);

                // The top dissolves into tongues: each column ends at its own height, set by the finer noise.
                float tongue = smoothstep(0.2, 0.8, fine);
                float tongueTop = 0.5 + 0.5 * tongue;
                float top = 1.0 - smoothstep(tongueTop - 0.14, tongueTop, v);

                float flame = side * bottom * top * density;

                // Hot at the bottom, red toward the tips, posterised.
                float heat = Posterise(broad * 0.9 + (1.0 - v) * 0.4 - 0.3, _Steps);
                half3 ramp = lerp(_EdgeColor.rgb, _MidColor.rgb, saturate(heat * 2.0));
                ramp = lerp(ramp, _CoreColor.rgb, saturate(heat * 2.0 - 1.0));
                return half4(ramp, Posterise(flame, _Steps) * 0.9 * _CoreColor.a * _Fade);
            }
            ENDHLSL
        }
    }
}
