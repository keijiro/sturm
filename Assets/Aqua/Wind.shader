Shader "Sturm/Aqua/Wind"
{
    Properties
    {
        [Toggle] _Foreground("Foreground", Float) = 0
    }

HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

CBUFFER_START(UnityPerMaterial)
float _Foreground;
CBUFFER_END

void VertWind(float4 position : POSITION, float2 uv : TEXCOORD0,
              out float4 outPosition : SV_Position, out float2 outUV : TEXCOORD0)
{
    outPosition = TransformObjectToHClip(position.xyz);
    outUV = uv;
}

float Stroke(float distance, float behindHead, float trail, float pixel)
{
    float x = 2 * behindHead / trail - 1;
    float taper = saturate(1 - x * x);
    float ink = 1 - smoothstep(0, 0.0045 * taper + pixel, abs(distance));
    float echo = abs(distance - 0.011 * taper);
    ink += 0.55 * (1 - smoothstep(0, 0.0025 * taper + pixel, echo));
    return ink * taper;
}

float GustRandom(float cycle, float row)
{
    return frac(sin(cycle + row * 31.7) * 4375.5);
}

float Gust(float2 uv, float row)
{
    const float aspect = 16.0 / 9.0;
    const float sweep = 1.45 * TWO_PI;
    float t = _Time.y * (0.17 + 0.013 * row) + row * 0.618;
    float cycle = floor(t);
    // Jitter shared boundaries so each gust gets its own speed without
    // leaving a gap or cutting off its predecessor's tail.
    float start = cycle + 0.72 * GustRandom(cycle, row);
    if (t < start)
    {
        cycle -= 1;
        start = cycle + 0.72 * GustRandom(cycle, row);
    }
    float next = cycle + 1 + 0.72 * GustRandom(cycle + 1, row);
    float phase = (t - start) / (next - start);
    float seed = GustRandom(cycle, row + 8);
    bool curls = seed < 0.30;
    float wavelength = lerp(0.60, 1.22, GustRandom(cycle, row + 16));
    float radius = 0.075 + seed * 0.12;
    float trail = 0.60 + 0.20 * seed;
    float joinX = aspect * (0.30 + 1.85 * seed);
    float baseY = lerp(0.05, curls ? 0.76 : 0.89, (row + seed) / 8);
    float end = curls ? joinX + radius * sweep * 0.55 : aspect;
    float head = lerp(-0.01, end + trail, phase);
    float x = uv.x * aspect;
    float dx = x - joinX;
    float pixel = fwidth(uv.y);

    // Only the visible interval advances. A trough at the join gives the
    // wave and the first turn the same horizontal tangent.
    float ink = 0;
    if (!curls || dx <= 0)
    {
        float wave = baseY + (0.032 + 0.018 * seed)
                   * (1 - cos(dx * TWO_PI / wavelength));
        ink = Stroke(uv.y - wave, head - x, trail, pixel);
    }

    float2 delta = float2(dx, uv.y - baseY - radius);
    float r = length(delta);
    if (curls && r < radius + 0.016)
    {
        float angle = atan2(delta.x, -delta.y);
        if (angle < 0) angle += TWO_PI;
        // Each turn crosses the same ray. Integrating the shrinking radius
        // gives the scan a continuous travel coordinate across both turns.
        [unroll] for (int turn = 0; turn < 2; turn++)
        {
            float u = (angle + turn * TWO_PI) / sweep;
            if (u > 1) break;
            float target = radius * (1 - 0.9 * smoothstep(0, 1, u));
            float travel = radius * sweep * (u - 0.9 * u*u*u * (1 - 0.5*u));
            ink = max(ink, Stroke(target - r, head - joinX - travel, trail, pixel));
        }
    }
    return ink;
}

float4 FragWind(float4 position : SV_Position, float2 uv : TEXCOORD0) : SV_Target
{
    float ink = 0;
    [unroll] for (int row = 0; row < 4; row++)
        ink += Gust(uv, row * 2 + _Foreground);
    return float4(0.11, 0.36, 0.42, saturate(ink) * 0.76);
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
