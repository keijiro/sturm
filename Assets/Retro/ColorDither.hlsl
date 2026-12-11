#ifndef STURM_RETRO_COLOR_DITHER_INCLUDED
#define STURM_RETRO_COLOR_DITHER_INCLUDED

#include "../Dashboard/Runtime/Dither.hlsl"

void ColorDither_float(float4 Source, float2 Pixel, out float3 Result)
{
    // The Macintosh II color table is in display RGB. Fit the mixture there
    // so neutral ramps retain the intermediate grays of the original table.
    static const float3 palette[16] = {
        float3(255, 255, 255), float3(251, 243,   5), float3(255, 100,   3),
        float3(221,   9,   7), float3(242,   8, 132), float3( 71,   0, 165),
        float3(  0,   0, 211), float3(  2, 171, 234), float3( 31, 183,  20),
        float3(  0, 100,  18), float3( 86,  44,   5), float3(144, 113,  58),
        float3(192, 192, 192), float3(128, 128, 128), float3( 64,  64,  64),
        float3(  0,   0,   0)
    };
    float3 rgb = LinearToSRGB(saturate(Source.rgb)) * 255;
    float nearest = 1e6;
    float3 first = 0;
    [unroll] for (int i = 0; i < 16; i++)
    {
        float3 delta = rgb - palette[i];
        float error = dot(delta, delta);
        if (error < nearest) { nearest = error; first = palette[i]; }
    }

    float3 second = first;
    float coverage = 0;
    float best = nearest;
    [unroll] for (int j = 0; j < 16; j++)
    {
        float3 span = palette[j] - first;
        float lengthSq = dot(span, span);
        float t = saturate(dot(rgb - first, span) / max(1, lengthSq));
        float3 delta = rgb - (first + span * t);
        // Prefer a nearby endpoint when two pairs reproduce the same tone.
        float error = dot(delta, delta) + 0.05 * t * (1 - t) * lengthSq;
        if (error < best) { best = error; second = palette[j]; coverage = t; }
    }

    float2 uv;
    float threshold;
    MonitorGrid_float(0, Pixel, 1, uv, threshold);
    Result = SRGBToLinear((coverage > threshold ? second : first) / 255);
}

#endif
