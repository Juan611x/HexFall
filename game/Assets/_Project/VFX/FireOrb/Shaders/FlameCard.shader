// One flame card of the fire orb: a vertical quad (U across, V up) showing a flame tongue rising and cut by noise.
// The tongue is a tapered body whose width narrows toward the tip; value noise drifts upward through it, bending the
// sides and ragging the top, and the colour runs from a hot base to a red tip. Posterised (_Steps) for the PSX look.
// Additive, ZWrite off, Cull Off (both faces), vertex snap shared with SG_WindShield (WindShieldShared.hlsl).
//
// Hand-written URP HLSL rather than a Shader Graph, like HexFall/WindCurrent: the maths is a few lines, easier to read
// and diff as text than a generated graph. FlameCards drives _Fade and _Seed per card through a MaterialPropertyBlock.
//
// The rise scrolls the noise with a flow-map phase: two copies half a cycle apart cross-fade, and the phase is
// frac(time * speed), so time never grows inside the noise (precise in long WebGL sessions, no visible seam).
Shader "HexFall/FlameCard"
{
    Properties
    {
        [MainColor] _HotColor("Hot (base) Color", Color) = (1, 0.85, 0.3, 1)
        _TipColor("Tip Color", Color) = (0.85, 0.12, 0.03, 1)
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
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor;
                half4 _TipColor;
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

            half4 frag(Varyings input) : SV_Target
            {
                float u = input.uv.x;
                float v = saturate(input.uv.y);
                float cycle = _Time.y * _RiseSpeed + _Seed * 0.173;

                float n = RisingNoise(float2(u * 3.0, v * 2.4), cycle, _Seed);
                float n2 = RisingNoise(float2(u * 6.0 + 9.0, v * 4.0), cycle * 1.6, _Seed + 11.0);

                // Tongue: the sides sway more toward the tip, the body tapers to a point.
                float sway = (n - 0.5) * 0.5 * v;
                float across = abs(u - 0.5 + sway) * 2.0;
                float width = 0.8 * pow(1.0 - v, 0.8) * (0.35 + 0.65 * smoothstep(0.0, 0.25, v));
                float body = 1.0 - smoothstep(width * 0.55, width, across);

                // The noise cuts the top into ragged tongues and bites a few holes into the body.
                float top = 1.0 - smoothstep(0.55, 1.0, v + (n2 - 0.5) * 0.7);
                float holes = smoothstep(0.12, 0.3, n2 + (1.0 - v) * 0.35);
                float flame = body * top * holes;

                // Hot at the base, red at the tip, posterised.
                float heat = 1.0 - v * 0.9 + (n - 0.5) * 0.3;
                if (_Steps >= 2.0)
                {
                    heat = floor(saturate(heat) * _Steps + 0.5) / _Steps;
                    flame = floor(flame * _Steps + 0.5) / _Steps;
                }
                half3 color = lerp(_TipColor.rgb, _HotColor.rgb, saturate(heat));
                return half4(color, saturate(flame) * _HotColor.a * _Fade);
            }
            ENDHLSL
        }
    }
}
