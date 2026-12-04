Shader "Hidden/Sturm/Dashboard/AudioHistoryPlots"
{
HLSLINCLUDE

StructuredBuffer<float> _Spectrum;
StructuredBuffer<float2> _Wave;
StructuredBuffer<uint> _RowLags;
uint _BinCount, _RowCount, _NewestRow;
uint _WaveCount, _WaveWriteIndex, _WaveLength;
float _NominalTurnsPerSample, _Paper;
float4x4 _PlotProjection;
float2 _PixelSize;

static const uint2 Corners[6] =
    { uint2(0,0), uint2(1,0), uint2(1,1), uint2(0,0), uint2(1,1), uint2(0,1) };

float4 LineVertex(float4 a, float4 b, uint2 corner, float halfWidth)
{
    float2 delta = (b.xy - a.xy) / _PixelSize;
    float2 dir = delta / max(length(delta), 0.0001);
    // Extend each end slightly to keep sharp peaks connected.
    float4 position = lerp(a, b, corner.x);
    position.xy += _PixelSize * (dir * (corner.x - 0.5) +
                                 float2(-dir.y, dir.x) * (2.0 * corner.y - 1.0) * halfWidth);
    return position;
}

float HistoryShade(float recency)
{
    float fade = recency * recency;
    // In the dark palette, linear blending needs about 0.8% alpha for
    // 6% display contrast. The gamma-2.2 ramp accounts for that before
    // the trace fades out over the last quarter of its time in the ring.
    float shade = _Paper ? lerp(0.06, 1, fade) : pow(lerp(0.11, 1, fade), 2.2);
    return shade * smoothstep(0, 0.25, recency);
}

float4 SpectrumPoint(uint bin, uint row, float z)
{
    float x = lerp(-1.21, 1.21, (float)bin / (_BinCount - 1));
    float level = _Spectrum[row * _BinCount + bin];
    float3 plotPos = float3(x, (level - 0.5) * 1.08, z);
    return mul(_PlotProjection, float4(plotPos, 1));
}

void VertSpectrogram(uint id : SV_VertexID, out float4 position : SV_Position,
                     out float shade : TEXCOORD0)
{
    uint segment = id / 6;
    uint age = segment / (_BinCount - 1);
    uint bin = segment % (_BinCount - 1);
    uint slot = (_NewestRow + _RowCount - age) % _RowCount;
    uint lag = _RowLags[slot];
    if (age + lag >= _RowCount)
    {
        position = float4(2, 2, 0, 1);
        shade = 0;
        return;
    }
    // Hold the last available spectrum across any skipped ticks.
    uint row = (slot + _RowCount - lag) % _RowCount;
    // Use the pitch of the 48-trace, 2.7-unit view at every history length.
    const float rowSpacing = 2.7 / 47;
    float z = (age - 0.5 * (_RowCount - 1)) * rowSpacing;
    float4 a = SpectrumPoint(bin, row, z);
    float4 b = SpectrumPoint(bin + 1, row, z);
    position = LineVertex(a, b, Corners[id % 6], 0.75);
    shade = HistoryShade(1 - (float)age / (_RowCount - 1));
}

float4 SpiralPoint(uint age, out float shade)
{
    float t = (float)age / (_WaveCount - 1);
    float radius = t * 2.38;
    uint index = (_WaveWriteIndex + _WaveCount - 1 - age) % _WaveCount;
    // Continue the flat spiral beyond the first captured frames.
    float2 wave = age < _WaveLength ? _Wave[index] : float2(0, (age - _WaveLength) * _NominalTurnsPerSample);
    float angle = wave.y * 6.2831853;
    float level = wave.x;
    float strength = smoothstep(0, 0.75, abs(level));
    float height = level * level;
    shade = HistoryShade(1 - t) * lerp(0.52, 1, strength);
    float3 plotPos = float3(cos(angle) * radius, height, sin(angle) * radius);
    return mul(_PlotProjection, float4(plotPos, 1));
}

void VertSpiral(uint id : SV_VertexID, out float4 position : SV_Position,
                out float shade : TEXCOORD0)
{
    uint age = id / 6;
    uint2 corner = Corners[id % 6];
    float shadeA, shadeB;
    float4 a = SpiralPoint(age, shadeA);
    float4 b = SpiralPoint(age + 1, shadeB);
    position = LineVertex(a, b, corner, 0.85);
    shade = lerp(shadeA, shadeB, corner.x);
}

float4 FragLine(float shade : TEXCOORD0) : SV_Target
{
    return float4(1, 1, 1, shade);
}

ENDHLSL

    SubShader
    {
        Cull Off
        Pass
        {
            Name "Spectrogram"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertSpectrogram
            #pragma fragment FragLine
            ENDHLSL
        }
        Pass
        {
            Name "Spiral"
            // A nearly transparent outer turn can cross in front of a fresh
            // peak. Keep the stronger coverage where the two lines meet.
            ZWrite Off
            ZTest Always
            Blend One One
            BlendOp Max
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertSpiral
            #pragma fragment FragLine
            ENDHLSL
        }
    }
}
