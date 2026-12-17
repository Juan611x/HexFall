Shader "HexFall/PSX Lit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        // Tints the emission per texel (white = flat emission, the previous behaviour). Shares the base map UVs.
        [NoScaleOffset] _EmissionMap("Emission Map", 2D) = "white" {}
        // Optional suit recolor: where the mask is white the base map is retinted to _SuitColor, keeping its shading.
        // The default black mask leaves every material that does not set one unchanged.
        [NoScaleOffset] _SuitMask("Suit Mask", 2D) = "black" {}
        _SuitColor("Suit Color", Color) = (0.125, 0.169, 0.298, 1)
        _SnapResolution("Vertex Snap Resolution", Vector) = (320, 180, 0, 0)
        _AffineStrength("Affine Texture Strength", Range(0, 1)) = 0.6
        // Dissolve: everything above this world height is hidden (a clip in every pass, so it casts no shadow either)
        // and a white band glows just under it. The default is far above any body, so nothing changes unless a
        // script lowers it per renderer (the respawn rise).
        _DissolveY("Dissolve Cut Height (world)", Float) = 10000
        _DissolveEdge("Dissolve Edge Width", Float) = 0.08
        [HDR] _DissolveColor("Dissolve Edge Color", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        // Alpha clip (foliage cards): texels with base alpha below _Cutoff are discarded in every pass, shadows included.
        // Off by default, so materials that do not enable it render exactly as before.
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Identical in every pass to keep the shader SRP Batcher compatible.
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _SuitColor;
            float4 _SnapResolution;
            half _AffineStrength;
            float _DissolveY;
            float _DissolveEdge;
            half4 _DissolveColor;
            half _Cutoff;
        CBUFFER_END

        // Snaps the post-divide xy position to a virtual low-resolution grid.
        float4 PSXSnap(float4 positionCS)
        {
            float2 grid = max(_SnapResolution.xy, 1.0) * 0.5;
            float2 ndc = positionCS.xy / positionCS.w;
            ndc = round(ndc * grid) / grid;
            positionCS.xy = ndc * positionCS.w;
            return positionCS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _ALPHATEST_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "PSXFog.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            TEXTURE2D(_SuitMask);

            // Linear luminance of the original suit color (32, 43, 76): _SuitColor is the average tint. Same as SuitTint.ReferenceLuminance.
            #define SUIT_REFERENCE_LUMINANCE 0.0254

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
                float3 uvAffine : TEXCOORD1;      // uv * w, w
                half3 ambientAdd : TEXCOORD2;     // ambient + additional lights
                half3 mainDiffuse : TEXCOORD3;    // main light, shadowed per pixel
                float3 positionWS : TEXCOORD4;
                half fogFactor : TEXCOORD5;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(input.normalOS);

                output.positionCS = PSXSnap(vp.positionCS);
                output.positionWS = vp.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.uvAffine = float3(output.uv * output.positionCS.w, output.positionCS.w);
                output.fogFactor = ComputeFogFactor(vp.positionCS.z);

                half3 normalWS = half3(vn.normalWS);
                half3 ambientAdd = SampleSH(normalWS);

                Light mainLight = GetMainLight();
                output.mainDiffuse = mainLight.color * saturate(dot(normalWS, mainLight.direction));

            #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX) || USE_CLUSTER_LIGHT_LOOP
                InputData inputData = (InputData)0;
                inputData.positionWS = vp.positionWS;
                // The Forward+ cluster is looked up by screen position. GetNormalizedScreenSpaceUV expects SV_Position
                // pixel coordinates (fragment stage); here in the vertex stage use the vertex's own NDC instead.
                inputData.normalizedScreenSpaceUV = vp.positionNDC.xy / vp.positionNDC.w;

                uint lightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint i = 0; i < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); i++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light l = GetAdditionalLight(i, vp.positionWS);
                    ambientAdd += l.color * (l.distanceAttenuation * saturate(dot(normalWS, l.direction)));
                }
                #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, vp.positionWS);
                    ambientAdd += l.color * (l.distanceAttenuation * saturate(dot(normalWS, l.direction)));
                LIGHT_LOOP_END
            #endif

                output.ambientAdd = ambientAdd;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Hidden above the dissolve cut line.
                clip(_DissolveY - input.positionWS.y);

                float2 uvAffine = input.uvAffine.xy / input.uvAffine.z;
                float2 uv = lerp(input.uv, uvAffine, _AffineStrength);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
            #if defined(_ALPHATEST_ON)
                clip(albedo.a - _Cutoff);
            #endif

                half suitMask = SAMPLE_TEXTURE2D(_SuitMask, sampler_BaseMap, uv).r;
                half luminance = dot(albedo.rgb, half3(0.2126, 0.7152, 0.0722));
                // Mirrors SuitTint.Recolor (Scripts/Player/Domain/SuitTint.cs): scale the color by the texel's brightness and,
                // when that overshoots 1, normalise by the largest channel so highlights keep their hue instead of clipping to white.
                half3 recolor = _SuitColor.rgb * (luminance / SUIT_REFERENCE_LUMINANCE);
                recolor /= max(1.0h, max(recolor.r, max(recolor.g, recolor.b)));
                albedo.rgb = lerp(albedo.rgb, recolor, suitMask);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                half shadow = MainLightRealtimeShadow(shadowCoord);

                half3 lighting = input.ambientAdd + input.mainDiffuse * shadow;
                half3 emission = _EmissionColor.rgb * SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, uv).rgb;
                half3 color = albedo.rgb * lighting + emission;
                // A bright band right under the cut line.
                half dissolveGlow = step(_DissolveY - _DissolveEdge, input.positionWS.y);
                color = lerp(color, _DissolveColor.rgb, dissolveGlow);
                color = PSXMixFog(color, input.positionWS, input.fogFactor, input.positionCS.xy);
                return half4(color, 1);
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma shader_feature_local_fragment _ALPHATEST_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float positionY : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionY = positionWS.y;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                positionCS = ApplyShadowClamping(positionCS);
                output.positionCS = positionCS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                clip(_DissolveY - input.positionY);
            #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
            #endif
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float positionY : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = PSXSnap(TransformObjectToHClip(input.positionOS.xyz));
                output.positionY = TransformObjectToWorld(input.positionOS.xyz).y;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half frag(Varyings input) : SV_Target
            {
                clip(_DissolveY - input.positionY);
            #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
            #endif
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
