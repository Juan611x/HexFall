// The ink vignette of the local player's damage feedback: dark red ink creeping in from the screen edges with an
// irregular, noisy border and a faint red glow along it. Drawn on a full-screen UI quad (a RawImage with no
// texture, so its UV runs 0..1 over the screen). The ink is laid out on the screen's own ellipse and the noise is
// aspect-corrected, so the blobs are round whatever the screen shape. _Intensity is how far the ink reaches
// (0 draws nothing at all), _DirAngle (degrees clockwise from screen-up, like DamageDirection.ScreenAngle) and
// _DirWeight add ink on the edge facing the hit. Stencil and clip rect support follow UI/Default.
Shader "HexFall/UI/DamageVignette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Ink colour", Color) = (0.231, 0.039, 0.071, 1)
        _GlowColor ("Glow colour", Color) = (0.882, 0.114, 0.282, 1)
        _Intensity ("Intensity (how far the ink reaches)", Range(0, 1)) = 0
        _DirAngle ("Hit direction (degrees clockwise from screen-up)", Float) = 0
        _DirWeight ("Extra ink on the edge facing the hit", Range(0, 1)) = 0.6
        _NoiseScale ("Noise scale (blobs across the screen height)", Float) = 3.5
        _EdgeSoftness ("Edge softness", Range(0.005, 0.5)) = 0.08
        _Aspect ("Screen width / height", Float) = 1.7778
        _Seed ("Noise seed", Float) = 0
        _Opacity ("Opacity (final alpha multiplier)", Range(0, 1)) = 0.45

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            fixed4 _GlowColor;
            float4 _ClipRect;
            float _Intensity;
            float _DirAngle;
            float _DirWeight;
            float _NoiseScale;
            float _EdgeSoftness;
            float _Aspect;
            float _Seed;
            float _Opacity;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.uv = v.texcoord;
                OUT.color = v.color;
                return OUT;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash(i);
                float b = hash(i + float2(1, 0));
                float c = hash(i + float2(0, 1));
                float d = hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Three octaves of value noise, 0..1.
            float fbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    sum += amp * valueNoise(p);
                    p = p * 2.03 + 17.1;
                    amp *= 0.5;
                }
                return sum / 0.875;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // Screen position in -1..1, y up. The ink border lives on the screen's own ellipse.
                float2 p = IN.uv * 2.0 - 1.0;
                float e = length(p);

                // Noise in aspect-corrected space, so the blobs are round on any screen.
                float n = fbm(float2(IN.uv.x * _Aspect, IN.uv.y) * _NoiseScale + _Seed * 7.31);

                // Extra ink on the edge facing the hit.
                float angle = radians(_DirAngle);
                float2 dir = float2(sin(angle), cos(angle));
                float facing = saturate(dot(p / max(e, 1e-4), dir));
                float boost = _DirWeight * facing * facing * 0.35 * _Intensity;

                // The ink reaches from the edge in to a threshold radius that moves inward with the intensity.
                // The directional boost never pulls the threshold below a floor, so a strong hit cannot reach the middle.
                float threshold = max(1.3 - 0.8 * _Intensity - boost, 0.35);
                float field = e + (n - 0.5) * 0.7;
                float x = field - threshold;
                float soft = max(_EdgeSoftness, 1e-3);

                float ink = smoothstep(-soft, soft, x);
                // A faint glow hugging the inner border of the ink.
                float rim = exp(-pow((x - soft * 0.6) / (soft * 2.2), 2.0)) * smoothstep(-soft * 1.5, soft * 0.5, x);

                float body = lerp(0.72, 0.97, _Intensity);
                float alpha = max(ink * body, rim * 0.22);
                // Nothing at all while idle, and a quick rise so a tiny intensity is not a faint haze.
                alpha *= saturate(_Intensity * 12.0);
                // The overall see-through level: the ink is noticeable, not the protagonist.
                alpha *= _Opacity;
                // Whatever the noise does, the middle of the screen stays clear: the ink fades out inside ~45% of the radius.
                alpha *= smoothstep(0.25, 0.45, e);

                fixed4 color;
                color.rgb = lerp(_Color.rgb, _GlowColor.rgb, saturate(rim * (1.0 - ink * 0.6)));
                color.a = saturate(alpha) * IN.color.a;
                color.rgb *= IN.color.rgb;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
