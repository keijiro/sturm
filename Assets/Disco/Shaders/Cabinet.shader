Shader "Disco/Cabinet"
{
HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// The set and floor carry baked vertex lighting, independent of the club lights.
void Vert(float4 position : POSITION,
          float4 color : COLOR,
          out float4 clip : SV_Position,
          out float4 tint : COLOR)
{
    clip = TransformObjectToHClip(position.xyz);
    tint = color;
}

float4 Frag(float4 clip : SV_Position, float4 tint : COLOR) : SV_Target
{
    return tint;
}

ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Cabinet"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
