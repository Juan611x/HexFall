// One water band of the water orb: a continuous strip hugging the sphere (the FlameBandMesh patch of a shell just outside
// the orb, the same mesh and FlameBands adapter as the fire bands). U runs across the arc, V from the bottom (0) to the
// top (1) of the band. The water flows HORIZONTALLY along U, around the orb, not up the strip: value noise stretched
// along U (low frequency in U, high in V) makes long streaks, and a finer, faster layer carries foam streaks (bright
// white-blue where the noise peaks). The left/right edges, the bottom and the top fade softly, with the noise
// roughening the fade so the strip has no hard outline. Colours run deep -> shallow like M_WaterOrb, posterised
// (_Steps) for the PSX look. Alpha-blended, ZWrite off, Cull Off, vertex snap shared with SG_WindShield
// (WindShieldShared.hlsl, not duplicated).
//
// Hand-written URP HLSL rather than a Shader Graph, like HexFall/FlameBand: the maths is a few lines and easier to read
// and diff as text. FlameBands drives _Fade and _Seed per band through a MaterialPropertyBlock.
//
// The flow scrolls the noise along U with a flow-map phase: two copies half a cycle apart cross-fade, and the phase is
// frac(wrapped time * speed), so time never grows inside the noise. Time is wrapped (fmod 100 s) BEFORE it is multiplied
// by the speed, so the product stays small and precise in long WebGL sessions; a speed that is a multiple of 0.01 cycles
// per second makes the wrap seamless (the finer layer runs at twice that speed, still a whole number of cycles).
Shader "HexFall/WaterBand"
{
    Properties
    {
        [MainColor] _DeepColor("Deep Color", Color) = (0.01, 0.07, 0.38, 1)
        _ShallowColor("Shallow Color", Color) = (0.05, 0.32, 0.75, 1)
        _FoamColor("Foam Color", Color) = (0.85, 0.97, 1, 1)
        _Fade("Fade", Range(0, 1)) = 1
        _Seed("Noise seed", Float) = 0
        _FlowSpeed("Flow speed (cycles per second)", Float) = 0.4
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
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _FoamColor;
                float _Fade;
                float _Seed;
                float _FlowSpeed;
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

            // Noise sliding along x (U): two copies half a cycle apart, cross-faded so the wrap of frac() is invisible.
            float FlowingNoise(float2 p, float cycle, float seed)
            {
                float phaseA = frac(cycle);
                float phaseB = frac(cycle + 0.5);
                float a = WS_Noise(float3(p.x - phaseA * 1.6 + seed, p.y, seed * 0.37));
                float b = WS_Noise(float3(p.x - phaseB * 1.6 + seed, p.y, seed * 0.37 + 3.7));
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
                float cycle = wrapped * _FlowSpeed + _Seed * 0.173;
                float cycleFine = wrapped * _FlowSpeed * 2.0 + _Seed * 0.291;

                // Streaks stretched along U: slow in U, fast in V, so the water forms long horizontal ribbons.
                float broad = FlowingNoise(float2(u * 2.2, v * 6.0), cycle, _Seed);
                float fine = FlowingNoise(float2(u * 4.5 + 7.0, v * 11.0), cycleFine, _Seed + 11.0);
                float tone = broad * 0.6 + fine * 0.4;

                // Foam: bright streaks where the finer layer peaks.
                float foam = smoothstep(0.55, 0.72, fine * 0.65 + broad * 0.35);

                // A body of water with thin spots, never a cut-out shape.
                float density = smoothstep(0.1, 0.55, tone + 0.2);

                // Soft ragged fades at the sides, bottom and top.
                float side = smoothstep(0.0, 0.28, min(u, 1.0 - u) + (fine - 0.5) * 0.16);
                float bottom = smoothstep(0.0, 0.2, v + (broad - 0.5) * 0.12);
                float top = 1.0 - smoothstep(0.78, 1.0, v + (fine - 0.5) * 0.14);

                float body = side * bottom * top * density;

                half3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, Posterise(tone * 1.2 - 0.1, _Steps));
                half3 color = lerp(water, _FoamColor.rgb, Posterise(foam, _Steps));
                float alpha = Posterise(body * (0.8 + foam * 0.2), _Steps) * _DeepColor.a * _Fade;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
