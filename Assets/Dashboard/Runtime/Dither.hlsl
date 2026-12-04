#ifndef STURM_DASHBOARD_DITHER_INCLUDED
#define STURM_DASHBOARD_DITHER_INCLUDED

float DitherThreshold(float2 pixel)
{
    static const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6,
                                     3, 11, 1, 9, 15, 7, 13, 5 };
    uint2 cell = (uint2)pixel & 3u;
    return (bayer[cell.y * 4 + cell.x] + 0.5) / 16;
}

#endif
