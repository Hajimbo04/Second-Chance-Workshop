Shader "FYP/Procedural Dirt"
{
    Properties
    {
        [MainTexture] _BaseMap("Clean Base Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Clean Tint", Color) = (1,1,1,1)
        _DirtMap("Dirt Texture", 2D) = "white" {}
        _DirtColor("Dirt Color", Color) = (0.22,0.14,0.07,1)
        _DirtAmount("Dirt Amount", Range(0,1)) = 0.7
        [HideInInspector] _LocalPainting("Local Painting", Float) = 0
        [HideInInspector] _LocalCleaning("Local Cleaning", Float) = 0
        _NoiseScale("Object-space Noise Scale", Float) = 12
        _NoiseSeed("Noise Seed", Float) = 0
        _EdgeSoftness("Patch Edge Softness", Range(0.005,0.2)) = 0.04
        [Toggle] _ShowOutline("Show Rim Outline", Float) = 0
        _OutlineColor("Outline Color", Color) = (0.2,0.8,1,1)
        _OutlineWidth("Rim Width", Range(0.01,1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DirtMap); SAMPLER(sampler_DirtMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _DirtMap_ST, _BaseColor, _DirtColor, _OutlineColor;
            float _DirtAmount, _NoiseScale, _NoiseSeed, _EdgeSoftness;
            float _ShowOutline, _OutlineWidth, _LocalCleaning, _LocalPainting;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; float4 paint : TEXCOORD2; };
        struct Varyings {
            float4 positionCS : SV_POSITION;
            float3 positionOS : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            float3 normalWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
            float fog : TEXCOORD4;
            float cleaned : TEXCOORD5;
            float4 paint : TEXCOORD6;
        };
        Varyings Vert(Attributes v) {
            Varyings o;
            VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
            o.positionCS=p.positionCS; o.positionOS=v.positionOS.xyz; o.positionWS=p.positionWS;
            o.normalWS=TransformObjectToWorldNormal(v.normalOS); o.uv=v.uv; o.cleaned=v.color.a; o.paint=v.paint;
            o.fog=ComputeFogFactor(p.positionCS.z); return o;
        }
        float Hash(float3 p) {
            p=frac(p*0.1031); p+=dot(p,p.yzx+33.33); return frac((p.x+p.y)*p.z);
        }
        // Smooth 3D value noise, layered below. Object-space coordinates prevent swimming.
        float Noise(float3 p) {
            float3 i=floor(p), f=frac(p); f=f*f*(3-2*f);
            return lerp(lerp(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),
                             lerp(Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)),f.x),f.y),
                        lerp(lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x),
                             lerp(Hash(i+float3(0,1,1)),Hash(i+float3(1,1,1)),f.x),f.y),f.z);
        }
        half4 Frag(Varyings i) : SV_Target {
            float3 p=i.positionOS*max(_NoiseScale,0.001)+_NoiseSeed;
            float n=Noise(p)*0.5714286+Noise(p*2.03)*0.2857143+Noise(p*4.07)*0.1428571;
            float soft=max(_EdgeSoftness,0.001);
            float threshold=lerp(-soft,1+soft,saturate(_DirtAmount));
            float mask=1-smoothstep(threshold-soft,threshold+soft,n);
            if(_DirtAmount<=0) mask=0;
            if(_DirtAmount>=1) mask=1;
            mask *= 1-saturate(i.cleaned)*saturate(_LocalCleaning);
            half3 clean=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*_BaseMap_ST.xy+_BaseMap_ST.zw).rgb*_BaseColor.rgb;
            // Paint RGB is supplied in working color space; W stores local coverage.
            clean=lerp(clean,i.paint.rgb/max(i.paint.w,0.00001),saturate(i.paint.w)*saturate(_LocalPainting));
            half3 dirt=SAMPLE_TEXTURE2D(_DirtMap,sampler_DirtMap,i.uv*_DirtMap_ST.xy+_DirtMap_ST.zw).rgb*_DirtColor.rgb;
            half3 normal=normalize(i.normalWS);
            float4 shadowCoord=TransformWorldToShadowCoord(i.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
            shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.positionWS));
            #endif
            Light light=GetMainLight(shadowCoord);
            half3 illumination=SampleSH(normal)+light.color*saturate(dot(normal,light.direction))*light.distanceAttenuation*light.shadowAttenuation;
            half3 color=lerp(clean,dirt,mask)*illumination;
            float facing=abs(dot(normal,GetWorldSpaceNormalizeViewDir(i.positionWS)));
            float rim=1-smoothstep(0,max(_OutlineWidth,0.001),facing);
            color=lerp(color,_OutlineColor.rgb,rim*saturate(_ShowOutline));
            return half4(MixFog(color,i.fog),1);
        }
        half4 DepthFrag(Varyings i) : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment DepthFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            Varyings ShadowVert(Attributes v) {
                Varyings o=Vert(v);
                float3 direction=_LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                direction=normalize(_LightPosition-o.positionWS);
                #endif
                o.positionCS=TransformWorldToHClip(ApplyShadowBias(o.positionWS,normalize(o.normalWS),direction));
                #if UNITY_REVERSED_Z
                o.positionCS.z=min(o.positionCS.z,UNITY_NEAR_CLIP_VALUE*o.positionCS.w);
                #else
                o.positionCS.z=max(o.positionCS.z,UNITY_NEAR_CLIP_VALUE*o.positionCS.w);
                #endif
                return o;
            }
            ENDHLSL
        }
    }
}
