Shader "Sturm/Aqua/Leaf"
{
    Properties
    {
        _Shadow ("Shadow", Vector) = (0.018, 0.115, 0.027, 1)
        _Highlight ("Highlight", Vector) = (0.18, 0.40, 0.052, 1)
        _Vein ("Vein (RGB) Strength (A)", Vector) = (0.32, 0.50, 0.10, 1)
    }

HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _Shadow, _Highlight, _Vein;
CBUFFER_END

void VertLeaf(float4 position : POSITION, float3 normal : NORMAL,
              float2 uv : TEXCOORD0, out float4 outPosition : SV_Position,
              out float2 outUV : TEXCOORD0, out float3 outNormal : TEXCOORD1)
{
    outPosition = TransformObjectToHClip(position.xyz);
    outUV = uv;
    outNormal = TransformObjectToWorldNormal(normal);
}

float4 FragLeaf(float4 position : SV_Position, float2 uv : TEXCOORD0,
                float3 normal : TEXCOORD1, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    float side = IS_FRONT_VFACE(face, 1, -1);
    float light = dot(normalize(normal) * side, normalize(float3(-0.4, 0.7, -0.6)));
    float x = uv.x - 0.5;
    float rib = 1 - smoothstep(0.002, 0.014 + fwidth(x), abs(x));
    float vein = abs(frac(uv.y * 7 - abs(x) * 3.5 + 0.5) - 0.5);
    float branches = 1 - smoothstep(0.015, 0.05 + fwidth(uv.y) * 7, vein);
    float shade = saturate(0.42 + light * 0.38 + x * 0.5 + uv.y * 0.12);
    float3 color = lerp(_Shadow.rgb, _Highlight.rgb, shade);
    float veins = (rib * 0.68 + branches * 0.13) * _Vein.a;
    return float4(lerp(color, _Vein.rgb, veins), 1);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }

        Pass
        {
            Name "Leaf"
            Cull Off
            HLSLPROGRAM
            #pragma vertex VertLeaf
            #pragma fragment FragLeaf
            ENDHLSL
        }
    }
}
