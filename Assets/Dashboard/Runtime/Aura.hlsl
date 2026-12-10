#ifndef STURM_DASHBOARD_AURA_INCLUDED
#define STURM_DASHBOARD_AURA_INCLUDED

void Aura_float(float2 Pixel, out float Coverage)
{
    // Keep the screen fixed to the stage. Sampling the field once per dot
    // lets the ink spread and recede without shifting the printed pattern.
    const float pitch = 10;
    const float2x2 screen = float2x2(0.96, -0.28, 0.28, 0.96);
    float2 grid = mul(screen, Pixel) / pitch;
    float2 p = mul(transpose(screen), floor(grid) + 0.5) * pitch / _ScreenParams.y;
    float t = _Time.y * 0.90;
    float2 a = float2(0.48 + 0.32 * sin(t), 0.44 + 0.29 * cos(t * 0.73));
    float2 b = float2(1.25 + 0.36 * cos(t * 0.87), 0.57 + 0.31 * sin(t * 0.64));
    p.y += 0.13 * sin(4 * p.x + t);
    float field = saturate(exp2(-7 * dot(p - a, p - a)) + exp2(-10 * dot(p - b, p - b)));
    float radius = 0.47 * field;
    float dist = length(frac(grid) - 0.5);
    Coverage = saturate((radius - dist) * pitch + 0.5) * saturate(radius * pitch);
}

#endif
