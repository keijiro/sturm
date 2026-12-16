Shader "Hidden/Sturm/VFX/SpeedLines"
{
    Properties
    {
        [HideInInspector] _ZWrite("Depth Write", Float) = 0
    }

HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "ParticleCommon.hlsl"

uint _FlightBlock;
float4 _Flight; // flights within block, flights since stop, length, width at 1080p
float _Rush;
float _Horizontal;
float _Height;
float3 _Origin;
float3 _Direction;
float3 _Tint;
float4x4 _WorldToEmitter;
float _MatteAspect;
TEXTURE2D(_Matte);
SAMPLER(sampler_Matte);

void VertLine(uint vertexID : SV_VertexID,
              out float4 outPosition : SV_Position,
              out float3 outCoord : TEXCOORD0,
              out float outLight : TEXCOORD1,
              out float3 outLocal : TEXCOORD2)
{
    uint seed = PcgHash(vertexID / 6);
    // Each lane completes a whole number of flights in 256 base flights.
    // Keep the block out of the fractional age, but carry it into the lane
    // seed so crossing the boundary never restarts a flight.
    uint flights = (uint)round(lerp(256, 409.6, NextRandom(seed)));
    float rate = flights / 256.0;
    float phase = _Flight.x * rate + NextRandom(seed);
    float age = frac(phase);
    outPosition = float4(-2, -2, 0, 1);
    outCoord = 0;
    outLight = 0;
    outLocal = 0;
    if (age < _Flight.y * rate) return;

    // A new lane on every pass keeps the field from pulsing in place.
    seed = PcgHash(seed ^ PcgHash(_FlightBlock * flights + (uint)phase));
    float3 spawn;
    float travel;
    if (_Horizontal)
    {
        // Keep each lane at a fixed depth on either side of the performer.
        float y = lerp(-0.75, 0.75, NextRandom(seed));
        float z = lerp(-0.4, 0.8, NextRandom(seed));
        spawn = _Origin + float3(-2, y, z);
        travel = 4;
    }
    else
    {
        float angle = NextRandom(seed) * TWO_PI;
        float2 axis = float2(cos(angle), sin(angle));
        float2 spread = float2(5.8, 2.25) * NextRandom(seed);

        // Carry the tail beyond the camera even at the far end of its orbit.
        const float startDepth = 6;
        spawn = float3(axis * spread, _Origin.z + startDepth);
        travel = startDepth + 2.35;
    }

    // Keep the tip's path independent of the changing tail length.
    // A fixed exposure gives faster lanes proportionally longer trails.
    float span = _Flight.z * _Rush * (rate / 1.6);

    float4 start = TransformWorldToHClip(spawn);
    float4 path = mul(UNITY_MATRIX_VP, float4(_Direction * travel, 0));

    float progress = age * (1 + _Flight.z);
    // Horizontal strokes can be longer than the entire crossing. Let
    // their tails start offscreen so they enter at full length.
    float tail = progress - span;
    float4 a = start + path * (_Horizontal ? tail : max(0, tail));
    float4 b = start + path * progress;

    uint i = vertexID % 6;
    float head = (i == 1 || i == 2 || i == 4) ? 1 : 0;
    float side = (i == 2 || i == 4 || i == 5) ? 1 : -1;
    float width = _Flight.w * lerp(0.45, 1, NextRandom(seed)) * _ScaledScreenParams.y / 1080;
    outLight = smoothstep(0, 0.2, age) * lerp(0.25, 1.8, pow(NextRandom(seed), 3));
    outPosition = lerp(a, b, head);
    if (_Horizontal)
    {
        // A full turn lets the skew lean either way on screen.
        float angle = TWO_PI * NextRandom(seed);
        float3 rise = float3(6.4, cos(angle), sin(angle)) * (side * 0.5 * _Height);
        outPosition += mul(UNITY_MATRIX_VP, float4(rise, 0));
        outCoord = float3(head, side * 0.5 + 0.5, width);
    }
    else
    {
        // Form the projected tangent without dividing by either endpoint's
        // w. The GPU can then clip a line crossing the eye without flipping
        // its width or projecting the tip back across the frame.
        float2 tangent = (b.xy * a.w - a.xy * b.w) * _ScaledScreenParams.xy;
        float2 normal = float2(-tangent.y, tangent.x) / max(length(tangent), 1e-5);
        float offset = side * (0.5 * width + 0.75);
        outPosition.xy += normal * offset * 2 * outPosition.w / _ScaledScreenParams.xy;
        outCoord = float3(head, offset, width);
    }
    outLocal = mul(_WorldToEmitter, mul(UNITY_MATRIX_I_VP, outPosition)).xyz;
}

// The silhouette adds light without writing depth. Test against its plane
// here so the other particles can still shine through the performer.
float Visibility(float3 local)
{
    float3 eye = mul(_WorldToEmitter, float4(GetCameraPositionWS(), 1)).xyz;
    if (_MatteAspect <= 0 || eye.z * local.z >= 0) return 1;

    float2 hit = lerp(eye.xy, local.xy, eye.z / (eye.z - local.z));
    float2 uv = hit / float2(_MatteAspect, 1) + 0.5;
    if (any(uv < 0) || any(uv > 1)) return 1;
    return 1 - saturate(SAMPLE_TEXTURE2D_LOD(_Matte, sampler_Matte, uv, 0).a);
}

float4 FragLine(float4 position : SV_Position,
                float3 coord : TEXCOORD0,
                float light : TEXCOORD1,
                float3 local : TEXCOORD2) : SV_Target
{
    if (_Horizontal)
    {
        // Measure each edge in pixels so foreshortening only narrows the fill.
        float2 uv = coord.xy;
        float2 dx = ddx(uv), dy = ddy(uv);
        float2 edges = min(uv, 1 - uv) / max(sqrt(dx * dx + dy * dy), 1e-6);
        float stroke = saturate(coord.z + 0.5 - min(edges.x, edges.y));
        // Alpha one replaces farther quads, including in the black interior.
        return float4(_Tint * (light * stroke * Visibility(local)), 1);
    }

    float taper = coord.x * smoothstep(0, 0.07, 1 - coord.x);
    // Integrate the stroke across one pixel so subpixel lines dim
    // smoothly instead of blinking as they cross the pixel grid.
    float coverage = min(coord.z, saturate(0.5 * (1 + coord.z) - abs(coord.y)));
    return float4(_Tint * (light * taper * coverage * Visibility(local)), 0);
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
            Blend One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex VertLine
            #pragma fragment FragLine
            ENDHLSL
        }
    }
}
