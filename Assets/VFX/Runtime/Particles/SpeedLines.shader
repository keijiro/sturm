Shader "Hidden/Sturm/VFX/SpeedLines"
{
HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "ParticleCommon.hlsl"

float4 _Flight; // elapsed flights, flights since stop, length, width at 1080p
float _Rush;
float3 _Origin;
float3 _Direction;
float3 _Tint;

void VertLine(uint vertexID : SV_VertexID,
              out float4 outPosition : SV_Position,
              out float3 outCoord : TEXCOORD0,
              out float outLight : TEXCOORD1)
{
    uint seed = PcgHash(vertexID / 6);
    float rate = lerp(1, 1.6, NextRandom(seed));
    float phase = _Flight.x * rate + NextRandom(seed);
    float age = frac(phase);
    outPosition = float4(-2, -2, 0, 1);
    outCoord = 0;
    outLight = 0;
    if (age < _Flight.y * rate) return;

    // A new lane on every pass keeps the field from pulsing in place.
    seed = PcgHash(seed ^ PcgHash((uint)phase));
    float angle = NextRandom(seed) * TWO_PI;
    float2 axis = float2(cos(angle), sin(angle));
    // Keep a clear cylinder around the world Z axis as the camera orbits.
    float2 spread = lerp(float2(0.7, 0.7), float2(2.9, 2.25), NextRandom(seed));

    // Keep the tip's path independent of the changing tail length.
    // A fixed exposure gives faster lanes proportionally longer trails.
    float span = _Flight.z * _Rush * (rate / 1.6);

    // Cross the emitter plane along the same world-space acceleration
    // as the sparks. Start behind the silhouette and carry the tail
    // beyond the camera even at the far end of its orbit.
    const float startDepth = 3;
    const float travel = startDepth + 2.35;
    float3 spawn = float3(axis * spread, _Origin.z + startDepth);
    float4 start = TransformWorldToHClip(spawn);
    float4 path = mul(UNITY_MATRIX_VP, float4(_Direction * travel, 0));

    float progress = age * (1 + _Flight.z);
    float4 a = start + path * max(0, progress - span);
    float4 b = start + path * progress;

    // Form the projected tangent without dividing by either endpoint's
    // w. The GPU can then clip a line crossing the eye without flipping
    // its width or projecting the tip back across the frame.
    float2 tangent = (b.xy * a.w - a.xy * b.w) * _ScaledScreenParams.xy;
    float2 normal = float2(-tangent.y, tangent.x) / max(length(tangent), 1e-5);
    uint i = vertexID % 6;
    float head = (i == 1 || i == 2 || i == 4) ? 1 : 0;
    float side = (i == 2 || i == 4 || i == 5) ? 1 : -1;
    float width = _Flight.w * lerp(0.45, 1, NextRandom(seed)) * _ScaledScreenParams.y / 1080;
    float offset = side * (0.5 * width + 0.75);
    outPosition = lerp(a, b, head);
    outPosition.xy += normal * offset * 2 * outPosition.w / _ScaledScreenParams.xy;
    outCoord = float3(head, offset, width);
    outLight = smoothstep(0, 0.2, age) * lerp(0.25, 1.8, pow(NextRandom(seed), 3));
}

float4 FragLine(float4 position : SV_Position,
                float3 coord : TEXCOORD0,
                float light : TEXCOORD1) : SV_Target
{
    float taper = coord.x * smoothstep(0, 0.07, 1 - coord.x);
    // Integrate the stroke across one pixel so subpixel lines dim
    // smoothly instead of blinking as they cross the pixel grid.
    float coverage = min(coord.z, saturate(0.5 * (1 + coord.z) - abs(coord.y)));
    return float4(_Tint * (light * taper * coverage), 0);
}

ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "SpeedLines"
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex VertLine
            #pragma fragment FragLine
            ENDHLSL
        }
    }
}
