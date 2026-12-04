#ifndef STURM_DASHBOARD_DITHER_INCLUDED
#define STURM_DASHBOARD_DITHER_INCLUDED

void MonitorGrid_float(float2 UV, float2 Pixel, out float2 SampleUV, out float Threshold)
{
    // Sample the center of each screen tile, following the Image's cropped
    // UVs. The pixel derivatives account for the render target's Y direction.
    const float tileSize = 2;
    float2 cell = floor(Pixel / tileSize);
    float2 offset = (cell + 0.5) * tileSize - Pixel;
    SampleUV = saturate(UV + ddx(UV) * (offset.x * ddx(Pixel.x))
                           + ddy(UV) * (offset.y * ddy(Pixel.y)));

    static const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6,
                                     3, 11, 1, 9, 15, 7, 13, 5 };
    uint2 index = (uint2)cell & 3u;
    Threshold = (bayer[index.y * 4 + index.x] + 0.5) / 16;
}

#endif
