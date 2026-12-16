Shader "Hidden/Sturm/Words/AudioSlits"
{
    Properties
    {
        _Tint("Effect Tint", Color) = (1, 1, 1, 1)
        _Matte("Performer Matte", 2D) = "black" {}
    }

HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

float4 _Tint;
TEXTURE2D(_Matte);
SAMPLER(sampler_Matte);
float3 _Bands;
uint _Row;
float2 _Phase;
float _HasMatte;

void VertSlits(uint vertex : SV_VertexID, out float4 position : SV_Position)
{
    position = GetFullScreenTriangleVertexPosition(vertex);
}

float Noise(float2 p)
{
    uint2 cell = asuint((int2)floor(p));
    cell.y += _Row;
    float2 f = smoothstep(0, 1, frac(p));
    float a = lerp(GenerateHashedRandomFloat(cell), GenerateHashedRandomFloat(cell + uint2(1, 0)), f.x);
    float b = lerp(GenerateHashedRandomFloat(cell + uint2(0, 1)), GenerateHashedRandomFloat(cell + 1u), f.x);
    return lerp(a, b, f.y) * 2 - 1;
}

float Slit(float2 p, float level, float pulse)
{
    float n = Noise(p) + 0.5 * Noise(p * float2(4, 1));
    float aa = max(abs(ddx(n)), 0.003);
    float width = level * (0.08 + 0.12 * pulse);
    return level * (1 - smoothstep(width, width + aa, abs(n)));
}

float4 FragSlits(float4 position : SV_Position) : SV_Target
{
    float2 uv = GetNormalizedScreenSpaceUV(position);
    float x = uv.x - 0.5;
    float y = _Phase.x;
    float pulse = pow(1 - _Phase.y, 3);
    float low = Slit(float2(x * 8, y), _Bands.x, pulse);
    float mid = Slit(float2(x * 4, y + 41), _Bands.y, pulse);
    float high = Slit(float2(x * 2, y + 83), _Bands.z, pulse);
    float matte = SAMPLE_TEXTURE2D(_Matte, sampler_Matte, uv).a * _HasMatte;
    float ink = max(low, max(mid, high)) * (1 - matte) * 0.55;
    return float4(_Tint.rgb * ink, 0);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-2" }
        Pass
        {
            Name "AudioSlits"
            Cull Off
            ZTest Always
            ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertSlits
            #pragma fragment FragSlits
            ENDHLSL
        }
    }
}
