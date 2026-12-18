// PSX look for Unity Terrain: same vertex snapping, affine UVs, per-vertex lighting and fog as HexFall/PSX Lit,
// blending up to four terrain layers by the splat map. Unity fills _Control and _Splat0.._Splat3 (plus _SplatN_ST
// tiling) from the Terrain's TerrainLayers at runtime. No instancing: keep "Draw Instanced" OFF on the Terrain.
Shader "HexFall/PSX Terrain"
{
    Properties
    {
        [HideInInspector] [NoScaleOffset] _Control("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] [NoScaleOffset] _Splat0("Layer 0", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _Splat1("Layer 1", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _Splat2("Layer 2", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _Splat3("Layer 3", 2D) = "white" {}
        _SnapResolution("Vertex Snap Resolution", Vector) = (320, 180, 0, 0)
        _AffineStrength("Affine Texture Strength", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-100"
            "TerrainCompatible" = "True" "SplatCount" = "4"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Identical in every pass. The terrain sets the _SplatN_ST values per draw.
        CBUFFER_START(UnityPerMaterial)
            float4 _Control_ST;
            float4 _Splat0_ST;
            float4 _Splat1_ST;
            float4 _Splat2_ST;
            float4 _Splat3_ST;
            float4 _SnapResolution;
            half _AffineStrength;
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

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "PSXFog.hlsl"

            TEXTURE2D(_Control);
            SAMPLER(sampler_Control);
            TEXTURE2D(_Splat0);
            SAMPLER(sampler_Splat0);
            TEXTURE2D(_Splat1);
            TEXTURE2D(_Splat2);
            TEXTURE2D(_Splat3);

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
                output.uv = input.uv;
                output.uvAffine = float3(input.uv * output.positionCS.w, output.positionCS.w);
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
                float2 uvAffine = input.uvAffine.xy / input.uvAffine.z;
                float2 uv = lerp(input.uv, uvAffine, _AffineStrength);

                // Layer weights from the splat map (normalised, so partially painted areas do not darken).
                half4 weights = SAMPLE_TEXTURE2D(_Control, sampler_Control, uv);
                weights /= max(dot(weights, half4(1, 1, 1, 1)), 0.001h);

                half3 albedo = SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, uv * _Splat0_ST.xy + _Splat0_ST.zw).rgb * weights.r;
                albedo += SAMPLE_TEXTURE2D(_Splat1, sampler_Splat0, uv * _Splat1_ST.xy + _Splat1_ST.zw).rgb * weights.g;
                albedo += SAMPLE_TEXTURE2D(_Splat2, sampler_Splat0, uv * _Splat2_ST.xy + _Splat2_ST.zw).rgb * weights.b;
                albedo += SAMPLE_TEXTURE2D(_Splat3, sampler_Splat0, uv * _Splat3_ST.xy + _Splat3_ST.zw).rgb * weights.a;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                half shadow = MainLightRealtimeShadow(shadowCoord);

                half3 lighting = input.ambientAdd + input.mainDiffuse * shadow;
                half3 color = PSXMixFog(albedo * lighting, input.positionWS, input.fogFactor, input.positionCS.xy);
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

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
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

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = PSXSnap(TransformObjectToHClip(input.positionOS.xyz));
                return output;
            }

            half frag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
