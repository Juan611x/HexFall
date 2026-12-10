// The glowing circumference of the directional damage indicator, drawn on a square UI quad (a RawImage with no
// texture, so its UV runs 0..1) whose side is _Size canvas units and whose centre is the arc's centre.
// Radius, thickness and glow width are in canvas units, so changing the radius never stretches or pixelates the
// line. The arc points up (the tip) and fades out toward both ends; the view rotates the quad to aim it.
// The graphic's colour alpha is the strength of the mark. Stencil and clip rect support follow UI/Default.
Shader "HexFall/UI/DamageArc"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _CoreColor ("Core colour", Color) = (1, 0.894, 0.902, 1)
        _GlowColor ("Glow colour", Color) = (0.882, 0.114, 0.282, 1)
        _Size ("Quad side (canvas units)", Float) = 700
        _Radius ("Radius (canvas units)", Float) = 280
        _Thickness ("Line thickness (canvas units)", Float) = 3
        _HalfSpan ("Half span (degrees)", Range(1, 180)) = 48
        _FadeStart ("Full strength within (degrees)", Range(0, 179)) = 14
        _GlowWidth ("Glow width (canvas units)", Float) = 7
        _GlowStrength ("Glow strength", Range(0, 2)) = 1
        _ThornHeight ("Thorn height (canvas units)", Float) = 30
        _ThornHalfWidth ("Thorn half width along the arc (canvas units)", Float) = 28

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
            #pragma target 2.0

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
            fixed4 _CoreColor;
            fixed4 _GlowColor;
            float4 _ClipRect;
            float _Size;
            float _Radius;
            float _Thickness;
            float _HalfSpan;
            float _FadeStart;
            float _GlowWidth;
            float _GlowStrength;
            float _ThornHeight;
            float _ThornHalfWidth;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.uv = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // Position from the arc's centre in canvas units; +y is the tip direction.
                float2 p = (IN.uv - 0.5) * _Size;
                float r = length(p);
                float dist = abs(r - _Radius);
                // The edge softness comes from the circle's own distance: the thorn's distance jumps where it
                // starts (a cut-off, not a surface), and fwidth there would smear a mark across the pixel.
                float aa = max(fwidth(dist), 1e-4);

                // The thorn at the tip: the stroke leaves the circle and rises to a point, r = R + H (1 - |t|)^2.2
                // for t = angle / halfAngle in [-1, 1], so its sides are concave and tangent to the line, which
                // keeps running underneath. Height and half width are in canvas units, so the thorn keeps its
                // shape whatever the radius. The distance to it is the first-order distance to that polar curve.
                float theta = atan2(p.x, p.y);
                float halfAngle = max(_ThornHalfWidth, 1e-3) / max(_Radius, 1.0);
                float u = abs(theta) / halfAngle;
                // (Only near the line: the first-order distance is wrong close to the centre, where the gradient blows up.)
                if (u < 1.0 && _ThornHeight > 0.0 && r > _Radius * 0.7)
                {
                    float shape = pow(1.0 - u, 2.2);
                    float slope = _ThornHeight * 2.2 * pow(1.0 - u, 1.2) / halfAngle / max(r, 1.0);
                    float thornDist = abs(r - (_Radius + _ThornHeight * shape)) * rsqrt(1.0 + slope * slope);
                    dist = min(dist, thornDist);
                }

                float halfWidth = max(_Thickness, 0.0) * 0.5;
                float core = 1.0 - smoothstep(halfWidth - aa, halfWidth + aa, dist);

                // Bloom: a soft falloff outside the core line.
                float glowT = saturate((dist - halfWidth) / max(_GlowWidth, 1e-4));
                float glow = (1.0 - glowT) * (1.0 - glowT) * _GlowStrength;

                // Angle from the tip, 0..180 degrees: full strength up to _FadeStart, smooth to zero at _HalfSpan.
                float angle = degrees(abs(atan2(p.x, p.y)));
                float t = saturate((angle - _FadeStart) / max(_HalfSpan - _FadeStart, 1e-3));
                float fade = 1.0 - t * t * (3.0 - 2.0 * t);

                fixed4 color;
                color.rgb = lerp(_GlowColor.rgb, _CoreColor.rgb, saturate(core));
                color.a = saturate(max(core * _CoreColor.a, glow * _GlowColor.a)) * fade * IN.color.a;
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
