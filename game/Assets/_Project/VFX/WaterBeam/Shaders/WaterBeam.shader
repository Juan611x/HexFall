// The Water spell's channelled beam: a unit cylinder stretched from the staff to the first surface (SpellBeam scales
// the pivot, the mesh Y axis runs along the beam, UV v along it, u around). Two low-res streak layers slide along the
// surface at different speeds so it reads as flowing water; a fresnel rim brightens the silhouette and leaves the
// centre see-through. The texture tiles by world length (derived from the object-to-world matrix), so it never
// stretches as the beam grows. The skin ripples radially with a travelling wave that is pinned at the staff, and the
// whole mesh gets the PSX vertex snap shared with the wind shield (WindShieldShared.hlsl).
//
// Hand-written URP HLSL like WindCurrent: a handful of arithmetic lines, easier to diff than a graph. Blend mode is a
// material choice (alpha or additive). No depth/opaque texture reads, so it is safe on the WebGL Mobile level.
// SpellBeam tints it through _BaseColor.
Shader "HexFall/Water Beam"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (0.18, 0.5, 1, 1)
        [MainTexture] _StreakTex("Streaks (alpha = water)", 2D) = "white" {}
        _TileLength("World metres per texture repeat along the beam", Float) = 1.2
        _AroundTiles("Whole repeats around the circumference", Float) = 2
        _FlowSpeed("Flow (tiles per second along the beam)", Float) = 2.5
        _SecondLayerSpeed("Second layer speed multiplier", Float) = 0.55
        _SecondLayerOffset("Second layer offset (u, v)", Vector) = (0.37, 0.5, 0, 0)
        _RimPower("Fresnel exponent", Float) = 2
        _RimBoost("Rim brightness", Float) = 1.2
        _CoreAlpha("Alpha at the centre facing the camera", Range(0, 1)) = 0.35
        // Water between the streaks: 0 = only the streaks show (fully see-through elsewhere), 1 = a solid body.
        _BodyOpacity("Body opacity between streaks", Range(0, 1)) = 0
        _Wobble("Radial wobble (object units)", Float) = 0.06
        _WobbleFrequency("Wobble waves per metre", Float) = 3
        _SnapResolution("Vertex Snap Resolution", Vector) = (320, 180, 0, 0)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Dst Blend", Float) = 1
        [Enum(Off, 0, On, 1)] _ZWrite("Z Write", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/VFX/WindShield/Shaders/WindShieldShared.hlsl"

            TEXTURE2D(_StreakTex);
            SAMPLER(sampler_StreakTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _StreakTex_ST;
                half4 _BaseColor;
                float _TileLength;
                float _AroundTiles;
                float _FlowSpeed;
                float _SecondLayerSpeed;
                float4 _SecondLayerOffset;
                float _RimPower;
                float _RimBoost;
                float _CoreAlpha;
                float _BodyOpacity;
                float _Wobble;
                float _WobbleFrequency;
                float4 _SnapResolution;
                float _SrcBlend;
                float _DstBlend;
                float _ZWrite;
            CBUFFER_END

            // Unity's built-in cylinder is 2 units tall along its Y axis.
            static const float MeshHeight = 2.0;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float worldLength : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float4x4 toWorld = GetObjectToWorldMatrix();
                // World length of the beam: the mesh Y axis basis (column 1) times the mesh height.
                float worldLength = length(float3(toWorld._m01, toWorld._m11, toWorld._m21)) * MeshHeight;
                float along01 = saturate(input.positionOS.y / MeshHeight + 0.5);
                float worldAlong = along01 * worldLength;

                // Radial ripple, pinned at the staff over the first tenth of the beam.
                float3 radial = float3(input.positionOS.x, 0.0, input.positionOS.z);
                radial *= rsqrt(max(dot(radial, radial), 1e-6));
                float anchor = smoothstep(0.0, 0.1, along01);
                float wave = sin(worldAlong * 6.2831853 * _WobbleFrequency - _Time.y * 6.0);
                float3 displaced = input.positionOS.xyz + radial * (wave * _Wobble * anchor);

                float3 snapped;
                WindShield_Snap_float(displaced, _SnapResolution.xy, snapped);
                output.positionCS = TransformObjectToHClip(snapped);
                float3 positionWS = TransformObjectToWorld(snapped);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                output.uv = input.uv;
                output.worldLength = worldLength;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // frac keeps the scroll small for long sessions; the texture wraps so the jump is invisible.
                float scroll = frac(_Time.y * _FlowSpeed);
                float alongTiles = input.uv.y * input.worldLength / max(_TileLength, 1e-3);
                float around = input.uv.x * _AroundTiles;

                float2 uv1 = float2(around, alongTiles - scroll);
                float2 uv2 = float2(around + _SecondLayerOffset.x, alongTiles + _SecondLayerOffset.y
                    - frac(_Time.y * _FlowSpeed * _SecondLayerSpeed));
                float streaks = max(
                    SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, uv1 * _StreakTex_ST.xy + _StreakTex_ST.zw).a,
                    SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, uv2 * _StreakTex_ST.xy + _StreakTex_ST.zw).a);

                float3 normal = normalize(input.normalWS);
                float3 viewDir = normalize(input.viewDirWS);
                float rim = pow(saturate(1.0 - abs(dot(normal, viewDir))), max(_RimPower, 1e-3));

                // The body fills the water between the streaks; the streaks and the rim stay brighter on top of it.
                float water = lerp(_BodyOpacity, 1.0, streaks);
                float alpha = lerp(_CoreAlpha, 1.0, rim) * water * _BaseColor.a;
                float3 colour = _BaseColor.rgb * (water * 0.6 + streaks + rim * _RimBoost);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
