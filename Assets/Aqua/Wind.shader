Shader "Sturm/Aqua/Wind"
{
HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

void VertWind(float4 position : POSITION, float2 uv : TEXCOORD0,
              out float4 outPosition : SV_Position, out float2 outUV : TEXCOORD0)
{
    outPosition = TransformObjectToHClip(position.xyz);
    outUV = uv;
}

float Gust(float2 uv, float row)
{
    float t = _Time.y * (0.17 + 0.013 * row) + row * 0.618;
    float seed = frac(sin(floor(t) + row * 31.7) * 4375.5);
    // Wrap only once both tapered ends are outside the picture.
    float x = (uv.x - lerp(-0.30, 1.30, frac(t))) / (0.16 + 0.10 * seed);
    float taper = saturate(1 - x * x);
    float center = (row + 0.25 + seed * 0.5) / 4;
    center += 0.016 * sin(8 * uv.x + t * 4) + 0.009 * sin(3.8 * x + row);
    float distance = abs(uv.y - center);
    float stroke = 1 - smoothstep(0, 0.0045 * taper + fwidth(uv.y), distance);
    float echo = abs(uv.y - center - 0.011 * taper);
    stroke += 0.55 * (1 - smoothstep(0, 0.0025 * taper + fwidth(uv.y), echo));
    return stroke * taper;
}

float4 FragWind(float4 position : SV_Position, float2 uv : TEXCOORD0) : SV_Target
{
    float ink = 0;
    [unroll] for (int row = 0; row < 4; row++) ink += Gust(uv, row);
    return float4(0.22, 0.50, 0.55, saturate(ink) * 0.58);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }

        Pass
        {
            Name "Wind"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex VertWind
            #pragma fragment FragWind
            ENDHLSL
        }
    }
}
