Shader "Hidden/Sturm/Words/WordFlight"
{
    Properties
    {
        _Tint("Effect Tint", Color) = (1, 1, 1, 1)
        _Atlas("Word Atlas", 2D) = "black" {}
        _Matte("Performer Matte", 2D) = "black" {}
        _Segments("Strip Segments", Integer) = 32
    }

HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_Atlas);
SAMPLER(sampler_Atlas);
float4 _Tint;
TEXTURE2D(_Matte);
SAMPLER(sampler_Matte);
uint _Segments;
float4 _WordData[170]; // One entry per flight slot in WordsController.

float Random01(uint word, uint salt)
{
    uint h = word * 747796405u + salt * 2891336453u;
    h = ((h >> ((h >> 28u) + 4u)) ^ h) * 277803737u;
    return (h ^ (h >> 22u)) * (1.0 / 4294967296.0);
}

float2 Rotate(float2 p, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2(c * p.x - s * p.y, s * p.x + c * p.y);
}

static const float2 DriftRate = float2(0.17, 0.23);
static const float2 DriftRadius = float2(1.52, 0.92);
static const float CurlRadius = 0.18;
static const float CurlRate = -2.3;

// In a tight turn the drift and curl can almost cancel the orbital
// velocity. Lay the type along a wider arc so its normal turns gradually.
// Remove the added radius at the word's center to keep its flight path.
static const float StripTurnMargin = 0.32;

void StripPath(float a, float radius, float phase, float2 driftPhase,
                out float2 position, out float2 tangent)
{
    // Let the pivot wander across the stage. A smaller counter-rotation
    // tightens and releases the bend as the word swings around it.
    float2 ds, dc;
    sincos(a * DriftRate + driftPhase, ds, dc);
    float s, c, s2, c2;
    sincos(a, s, c);
    sincos(CurlRate * a + phase, s2, c2);
    position = DriftRadius * ds + (radius + StripTurnMargin) * float2(c, s)
             + radius * CurlRadius * float2(c2, s2);
    tangent = DriftRadius * DriftRate * dc + (radius + StripTurnMargin) * float2(-s, c)
            + radius * CurlRadius * CurlRate * float2(-s2, c2);
}

float FlightAngle(float t, float phase, float rate, float radius)
{
    // The path is measured in half-heights of the stage. Bound its
    // tangent even when the pivot and both rotations all pull together.
    const float MaxSpeed = 1.65; // 891 pixels per second at 1080p
    float maxTangent = length(DriftRadius * DriftRate) + radius * (1 + abs(CurlRadius * CurlRate));
    float low = rate * (1 - 0.68 * 0.92);
    float high = min(rate * (1 + 0.68 * 0.92), MaxSpeed / maxTangent);

    // Integrate the bounded cosine velocity. A word keeps its original
    // slowest pace while the top of its surge comes down smoothly.
    float pulseRate = rate * 0.92;
    float pulse = (rate * t + phase) * 0.92 + phase;
    return phase + 0.5 * ((high + low) * t + (high - low) / pulseRate * sin(pulse));
}

void VertWord(uint vertex : SV_VertexID, uint word : SV_InstanceID,
              out float4 outPosition : SV_Position,
              out float2 outUV : TEXCOORD0, out float outInk : TEXCOORD1)
{
    float2 flight = _WordData[word].xy;
    if (flight.y < 0)
    {
        outPosition = float4(0, 0, 0, 1);
        outUV = 0;
        outInk = 0;
        return;
    }
    uint corner = vertex % 6;
    float u = (vertex / 6 + (corner == 1 || corner == 2 || corner == 4)) / (float)_Segments;
    float v = (corner == 2 || corner == 4 || corner == 5) ? 1 : 0;

    // Recycle depth independently of the turns in the picture plane.
    float t = _Time.y;
    float travel = flight.x;
    float depth = lerp(20, 5.6, travel);
    float fade = smoothstep(0, 0.05, travel) * (1 - smoothstep(0.92, 1, travel));
    float phase = TWO_PI * Random01(word, 3);
    float beat = t * lerp(0.43, 0.95, Random01(word, 4)) + phase;

    float halfHeight = depth / abs(UNITY_MATRIX_P._m11);
    float spin = Random01(word, 5) < 0.5 ? -1 : 1;
    float radius = lerp(0.65, 1.08, Random01(word, 6));
    float rate = lerp(0.42, 0.95, Random01(word, 9));
    float course = spin * FlightAngle(t, phase, rate, radius);
    float2 driftPhase = TWO_PI * float2(Random01(word, 10), Random01(word, 11));

    // Curl the baseline along an arc in depth. Twist the cross-section
    // separately so a tail can turn edge-on while its leading letters
    // still face the audience.
    float x = (u - 0.5) * 4;
    float curl = Random01(word, 7);
    float bend = lerp(0.16, 0.92, curl * curl);
    float yaw = lerp(0.30, 1.12, curl) * sin(beat * 0.61);
    float arc = x * bend;
    float2 baseline = Rotate(float2(sin(arc), 1 - cos(arc)) / bend, yaw);
    float wave = 1.3 * x - beat;
    float twist = lerp(0.40, 1.48, curl) * sin(wave * 0.76 + phase);

    // A hard floor on tangent length changes the velocity of the outer
    // letters at the threshold. Ease the spacing through the whole turn.
    float scale = lerp(0.88, 1.72, Random01(word, 8));
    float2 path, tangent;
    StripPath(course, radius, phase, driftPhase, path, tangent);
    float inverseSpeed = rsqrt(dot(tangent, tangent) + 0.35 * 0.35);
    float offset = baseline.x * scale * inverseSpeed / halfHeight;
    StripPath(course + spin * offset, radius, phase, driftPhase, path, tangent);
    float2 normal = spin * normalize(float2(-tangent.y, tangent.x));
    float2 pos = (path - StripTurnMargin * float2(cos(course), sin(course))) * halfHeight;
    pos += normal * scale * (0.26 * sin(wave) + (v - 0.5) * cos(twist));
    float z = -depth + scale * (baseline.y + (v - 0.5) * sin(twist));
    outPosition = TransformWViewToHClip(float3(pos, z));

    uint cell = (uint)flight.y;
    outUV = (float2(cell % 4, 31 - cell / 4) + float2(u, v)) / float2(4, 32);
    float facing = abs(cos(arc + yaw) * cos(twist));
    outInk = fade * exp2(-depth * 0.076) * lerp(0.09, 1.5, facing * facing);
}

float4 FragWord(float4 position : SV_Position,
                float2 uv : TEXCOORD0, float ink : TEXCOORD1) : SV_Target
{
    float coverage = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, uv).r;
    float matte = SAMPLE_TEXTURE2D(_Matte, sampler_Matte, GetNormalizedScreenSpaceUV(position)).a;
    return float4(_Tint.rgb * (coverage * ink * matte), 0);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "Words"
            Cull Off
            ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertWord
            #pragma fragment FragWord
            ENDHLSL
        }
    }
}
