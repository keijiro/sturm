Shader "Disco/LightCone"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (1, 1, 1, 1)
        _Intensity("Intensity", Float) = 1
        _LengthFalloff("Length Falloff", Float) = 1.5
        _EdgeSharpness("Edge Sharpness", Float) = 2
        _ApexFade("Apex Fade", Range(0.001, 1)) = 0.05
        _DepthFade("Depth Fade Distance", Float) = 0.5
    }

HLSLINCLUDE

#pragma multi_compile_fog

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _Color;
float _Intensity;
float _LengthFalloff;
float _EdgeSharpness;
float _ApexFade;
float _DepthFade;
CBUFFER_END

void Vert(float4 position : POSITION,
          float3 normal : NORMAL,
          float2 texCoord : TEXCOORD0,
          out float4 outPosition : SV_Position,
          out float3 outNormal : TEXCOORD0,
          out float3 outWorldPos : TEXCOORD1,
          out float2 outTexCoord : TEXCOORD2,
          out float outFog : TEXCOORD3)
{
    float3 wpos = TransformObjectToWorld(position.xyz);
    outPosition = TransformWorldToHClip(wpos);
    outNormal = TransformObjectToWorldNormal(normal);
    outWorldPos = wpos;
    outTexCoord = texCoord;
    outFog = ComputeFogFactor(outPosition.z);
}

float4 Frag(float4 position : SV_Position,
            float3 normal : TEXCOORD0,
            float3 worldPos : TEXCOORD1,
            float2 texCoord : TEXCOORD2,
            float fog : TEXCOORD3) : SV_Target
{
    // Silhouette falloff: faces seen edge-on fade out.
    float3 n = normalize(normal);
    float3 v = GetWorldSpaceNormalizeViewDir(worldPos);
    float edge = pow(saturate(abs(dot(n, v))), _EdgeSharpness);

    // Length falloff (texCoord.y = 0 at the apex, 1 at the far end)
    float t = texCoord.y;
    float len = pow(saturate(1 - t), _LengthFalloff) * saturate(t / _ApexFade);

    // Soft intersection with opaque geometry
    float2 suv = GetNormalizedScreenSpaceUV(position);
    float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
    float frag = LinearEyeDepth(position.z, _ZBufferParams);
    float soft = saturate((scene - frag) / _DepthFade);

    // Additive output, fogged toward black
    float3 c = _Color.rgb * (_Intensity * edge * len * soft);
    c = MixFogColor(c, 0, fog);
    return float4(c, 1);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Transparent"
               "Queue" = "Transparent"
               "RenderPipeline" = "UniversalPipeline"
               "IgnoreProjector" = "True" }

        Pass
        {
            Name "LightConePass"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
