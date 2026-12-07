Shader "CargoFlow/URP/CozyConveyorBelt"
{
    Properties
    {
        [Header(Belt Surface)]
        _BaseMap ("Belt Chevron Texture (Repeat)", 2D) = "white" {}
        _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)

        [Header(Cozy Matte Satin Shading)]
        _ShadowTint ("Warm Shadow Tint", Color) = (0.56, 0.54, 0.58, 1)
        _Roughness ("Matte Roughness", Range(0.50, 0.98)) = 0.78
        _SpecularStrength ("Satin Specular Strength", Range(0.0, 0.25)) = 0.06
        _AmbientLift ("Cozy Ambient Lift", Range(0.0, 0.60)) = 0.22

        [Header(Subtle Scrolled Rubber Tread)]
        _TreadBands ("Tread Bands Per Tile (Integer)", Float) = 18.0
        _TreadContrast ("Tread Contrast (0 = Flat)", Range(0.0, 0.12)) = 0.045

        [Header(UV Scroll State and Control)]
        [Enum(Stopped, 0, Running, 1, Paused, 2)] _ScrollState ("Scroll State (0=Stop, 1=Run, 2=Pause)", Float) = 0.0
        _ScrollPhase ("Accumulated Scroll Phase (0..1)", Range(0.0, 1.0)) = 0.0
        _ScrollDirection ("Travel Direction (+1 = +X, -1 = -X)", Float) = 1.0

        [Header(Editor Scene Preview Only)]
        [Toggle] _AutoPreviewScroll ("Auto Scroll In Editor (Ignore State)", Float) = 0.0
        _ScrollSpeed ("Editor Auto Preview Speed (Tiles/Sec)", Float) = 0.75
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        LOD 200

        // =====================================================================
        // PASS 1: FORWARD LIT (Mobile-Optimized Cozy Matte-Satin + UV Scroll)
        // =====================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            // Strictly SRP Batcher compatible CBUFFER
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _ShadowTint;
                half   _Roughness;
                half   _SpecularStrength;
                half   _AmbientLift;
                half   _TreadBands;
                half   _TreadContrast;
                half   _ScrollState;
                float  _ScrollPhase;
                half   _ScrollDirection;
                half   _AutoPreviewScroll;
                half   _ScrollSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = normalize(half3(normInputs.normalWS));
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor  = half(ComputeFogFactor(posInputs.positionCS.z));
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                // State-driven phase resolution:
                // - AutoPreviewScroll: continuous Editor preview without Play Mode
                // - State 0 (Stopped): cleanly locked at rest phase 0.0
                // - State 1 (Running) / State 2 (Paused): uses deterministic _ScrollPhase
                //   (advances smoothly on Run/Resume, holds exact offset on Pause with zero snap)
                float phase = 0.0;
                if (_AutoPreviewScroll > 0.5h)
                {
                    phase = frac(_Time.y * (float)_ScrollSpeed);
                }
                else if (_ScrollState > 0.5h)
                {
                    phase = _ScrollPhase;
                }

                // Decreasing U scrolls the repeating 3-chevron pattern smoothly West -> East (+X)
                float2 scrolledUV = float2(IN.uv.x - phase * (float)_ScrollDirection, IN.uv.y);

                // 1) Sample seamless 3-chevron albedo texture
                half4 texSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, scrolledUV);
                half3 albedo = texSample.rgb * _BaseColor.rgb;

                // 2) Subtle periodic matte rubber tread (masked to top carrying surface only)
                half topMask = step(0.04h, half(IN.uv.y)) * step(half(IN.uv.y), 0.96h);
                half treadWave = sin(scrolledUV.x * _TreadBands * 6.2831853h) * _TreadContrast * topMask;
                albedo *= (1.0h + treadWave * 0.35h);
                half effectiveRoughness = saturate(_Roughness + treadWave);

                // 3) Soft Cozy Matte-Satin URP Lighting (warm lifted shadows, zero crushed black)
                half3 normalWS = normalize(IN.normalWS);
                half3 viewDirWS = half3(GetWorldSpaceNormalizeViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half ndl = saturate(dot(normalWS, half3(mainLight.direction)));
                half atten = half(mainLight.distanceAttenuation * mainLight.shadowAttenuation);
                half litFactor = saturate(ndl * atten);

                half3 diffuseLight = lerp(_ShadowTint.rgb, half3(1.0h, 1.0h, 1.0h), litFactor) * half3(mainLight.color);
                half3 ambient = SampleSH(normalWS) * (0.65h + _AmbientLift);

                half3 halfVec = normalize(half3(mainLight.direction) + viewDirWS);
                half ndh = saturate(dot(normalWS, halfVec));
                half shininess = lerp(24.0h, 6.0h, effectiveRoughness);
                half spec = pow(ndh, shininess) * _SpecularStrength * (1.0h - effectiveRoughness * 0.65h) * litFactor;

                half3 color = albedo * (diffuseLight * 0.78h + ambient * 0.42h) + half3(mainLight.color) * spec;

                #ifdef _ADDITIONAL_LIGHTS
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < lightCount; ++li)
                    {
                        Light addLight = GetAdditionalLight(li, IN.positionWS);
                        half addNdl = saturate(dot(normalWS, half3(addLight.direction)));
                        half addAtten = half(addLight.distanceAttenuation * addLight.shadowAttenuation);
                        color += albedo * half3(addLight.color) * (addNdl * addAtten * 0.65h);
                    }
                #endif

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 2: SHADOW CASTER (URP 17 / Unity 6.3 LTS Compatible)
        // =====================================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif

                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                OUT.positionCS = posCS;
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 3: DEPTH ONLY (Clean URP Depth Prepass / SSAO Support)
        // =====================================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthOnlyFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Simple Lit"
}
