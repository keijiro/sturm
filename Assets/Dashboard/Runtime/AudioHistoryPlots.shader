Shader "Hidden/Sturm/Dashboard/AudioHistoryPlots"
{
HLSLINCLUDE

StructuredBuffer<float> _Spectrum, _Wave;
StructuredBuffer<uint> _RowLags;
uint _BinCount, _RowCount, _NewestRow;
uint _WaveCount, _WaveWriteIndex, _WaveLength;
float _WaveGain, _Paper;
float4x4 _PlotProjection;
float2 _PixelSize;

static const uint2 Corners[6] =
    { uint2(0,0), uint2(1,0), uint2(1,1), uint2(0,0), uint2(1,1), uint2(0,1) };

void VertSpectrogram(uint id : SV_VertexID, out float4 position : SV_Position,
                     out float2 grid : TEXCOORD0, out float level : TEXCOORD1)
{
    uint quad = id / 6;
    uint2 cell = uint2(quad % (_BinCount - 1), quad / (_BinCount - 1)) + Corners[id % 6];
    // Hold the last available spectrum across any skipped ticks.
    uint slot = (_NewestRow + _RowCount - cell.y) % _RowCount;
    uint lag = _RowLags[slot];
    uint row = (slot + _RowCount - lag) % _RowCount;
    level = cell.y + lag < _RowCount ? _Spectrum[row * _BinCount + cell.x] : 0;
    float2 uv = (float2)cell / float2(_BinCount - 1, _RowCount - 1);
    float3 plotPos = float3(lerp(-1.21, 1.21, uv.x), (level - 0.5) * 1.08, lerp(-2.7, 2.7, uv.y));
    position = mul(_PlotProjection, float4(plotPos, 1));
    grid = float2(cell.x / 8.0, cell.y);
}

float4 FragSpectrogram(float2 grid : TEXCOORD0, float level : TEXCOORD1) : SV_Target
{
    float2 guides = float2(grid.x, grid.y * 0.25);
    float2 dist = abs(frac(guides + 0.5) - 0.5) / max(fwidth(guides), 0.0001);
    float2 lines = 1 - smoothstep(0.35, 1.35, dist);
    // Fade the whole surface into the distance, including the grid, so a
    // quiet bin keeps its place on the surface without masking a loud one.
    float recency = 1 - grid.y / (_RowCount - 1);
    float surface = lerp(0.05, 0.85, smoothstep(0, 1, level));
    float shade = lerp(surface, 1, max(lines.x * 0.17, lines.y * 0.42));
    shade *= lerp(0.38, 1, recency);
    return float4(1, 1, 1, shade);
}

float4 SpiralPoint(uint age, out float shade)
{
    float t = (float)age / (_WaveCount - 1);
    float angle = t * (40 * 6.2831853);
    uint index = (_WaveWriteIndex + _WaveCount - 1 - age) % _WaveCount;
    float level = age < _WaveLength ? clamp(_Wave[index] * _WaveGain, -1, 1) : 0;
    float strength = smoothstep(0, 0.75, abs(level));
    float envelope = 1 - smoothstep(0, 1, t);
    float height = level * 0.39 * lerp(0.12, 1, envelope);
    float brightness = lerp(0.035, lerp(0.52, 1, strength), envelope);
    // Paper uses dark ink, so the outer turns need more coverage to darken.
    shade = _Paper ? 1 - 0.65 * brightness : brightness;
    float3 plotPos = float3(cos(angle) * t * 1.19, height, sin(angle) * t * 1.19);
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
    float2 delta = (b.xy - a.xy) / _PixelSize;
    float2 dir = delta / max(length(delta), 0.0001);
    // Extend each end slightly to keep sharp waveform peaks connected.
    position = lerp(a, b, corner.x);
    position.xy += _PixelSize * (dir * (corner.x - 0.5) +
                                 float2(-dir.y, dir.x) * (2.0 * corner.y - 1.0) * 0.85);
    shade = lerp(shadeA, shadeB, corner.x);
}

float4 FragSpiral(float shade : TEXCOORD0) : SV_Target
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
            #pragma fragment FragSpectrogram
            ENDHLSL
        }
        Pass
        {
            Name "Spiral"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertSpiral
            #pragma fragment FragSpiral
            ENDHLSL
        }
    }
}
