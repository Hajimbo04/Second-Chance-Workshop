Shader "Custom/URP_Outline"
{
    Properties
    {
        [HDR] _OutlineColor ("Outline Color", Color) = (0.25, 0.85, 1.0, 1.0)
        _OutlineWidth ("Outline Width (Pixels)", Range(0.5, 12.0)) = 3.0
        [HDR] _InnerGlowColor ("Inner Glow Color", Color) = (0.15, 0.7, 1.0, 0.4)
        _InnerGlowPower ("Inner Glow Falloff", Range(1.0, 8.0)) = 3.0
        _PulseSpeed ("Pulse Speed", Range(0.0, 5.0)) = 1.5
    }

    SubShader
    {
        Tags 
        { 
            "RenderType" = "Transparent" 
            "Queue" = "Transparent+100" 
            "RenderPipeline" = "UniversalPipeline"
        }

        // -------------------------------------------------------------
        // PASS 1: Constant Screen-Pixel Silhouette Outline
        // Uses smoothed vertex normals (from Tangents) to prevent hard-edge gaps
        // -------------------------------------------------------------
        Pass
        {
            Name "OutlineSilhouette"
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT; // Smoothed normal is passed here
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            UNITY_INSTANCING_BUFFER_START(UnityPerMaterial)
                UNITY_DEFINE_INSTANCED_PROP(float4, _OutlineColor)
                UNITY_DEFINE_INSTANCED_PROP(float, _OutlineWidth)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InnerGlowColor)
                UNITY_DEFINE_INSTANCED_PROP(float, _InnerGlowPower)
                UNITY_DEFINE_INSTANCED_PROP(float, _PulseSpeed)
            UNITY_INSTANCING_BUFFER_END(UnityPerMaterial)

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float width = UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _OutlineWidth);
                float pulseSpeed = UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _PulseSpeed);

                if (pulseSpeed > 0.001)
                {
                    float pulse = 0.88 + 0.12 * sin(_Time.y * pulseSpeed * 3.14159);
                    width *= pulse;
                }

                // If smoothed normal exists in tangents (from MeshNormalSmoother), use it!
                // Otherwise fall back to standard normal.
                float3 chosenNormal = (dot(input.tangentOS.xyz, input.tangentOS.xyz) > 0.1) 
                                      ? input.tangentOS.xyz 
                                      : input.normalOS;

                // Base clip position
                float4 clipPos = TransformObjectToHClip(input.positionOS.xyz);

                // Transform normal into view space, then onto the 2D clip plane
                float3 normalWS = TransformObjectToWorldNormal(chosenNormal);
                float3 normalVS = TransformWorldToViewDir(normalWS, true);
                
                float2 offset = normalize(normalVS.xy + 0.00001);

                // Aspect-ratio and pixel scale compensation
                float2 screenSize = _ScreenParams.xy;
                float2 pixelFactor = float2(1.0 / screenSize.x, 1.0 / screenSize.y) * 2.0;

                // Expand by width in uniform screen pixels
                clipPos.xy += offset * width * pixelFactor * clipPos.w;

                // Subtle depth bias towards camera to ensure outline stays visible around complex shapes
                clipPos.z -= 0.0008 * clipPos.w;

                output.positionCS = clipPos;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 col = UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _OutlineColor);
                return col;
            }
            ENDHLSL
        }

        // -------------------------------------------------------------
        // PASS 2: Multi-Angle Surface Rim & Fill
        // Ensures the outline is clearly visible from ALL viewing angles
        // -------------------------------------------------------------
        Pass
        {
            Name "InnerGlow"
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One // Additive shine

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 normalWS     : TEXCOORD0;
                float3 viewDirWS    : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            UNITY_INSTANCING_BUFFER_START(UnityPerMaterial)
                UNITY_DEFINE_INSTANCED_PROP(float4, _OutlineColor)
                UNITY_DEFINE_INSTANCED_PROP(float, _OutlineWidth)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InnerGlowColor)
                UNITY_DEFINE_INSTANCED_PROP(float, _InnerGlowPower)
                UNITY_DEFINE_INSTANCED_PROP(float, _PulseSpeed)
            UNITY_INSTANCING_BUFFER_END(UnityPerMaterial)

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(TransformObjectToWorld(input.positionOS.xyz));

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 N = normalize(input.normalWS);
                float3 V = normalize(input.viewDirWS);

                float NdotV = saturate(dot(N, V));
                float fresnel = 1.0 - NdotV;

                float power = UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _InnerGlowPower);
                
                // Base rim highlight plus a minimal ambient fill so it is NEVER invisible at direct head-on angles
                float glowIntensity = pow(fresnel, power) + 0.12;

                float pulseSpeed = UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _PulseSpeed);
                if (pulseSpeed > 0.001)
                {
                    glowIntensity *= (0.85 + 0.15 * sin(_Time.y * pulseSpeed * 3.14159));
                }

                half4 glowCol = UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _InnerGlowColor);
                return half4(glowCol.rgb * glowIntensity * glowCol.a, glowIntensity * glowCol.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}