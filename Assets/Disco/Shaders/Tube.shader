Shader "Disco/Tube"
{
    Properties
    {
        _Picture("Picture", 2D) = "black" {}
        _Interference("Interference", Range(0, 1)) = 0
    }

HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_Picture);
SAMPLER(sampler_Picture);

CBUFFER_START(UnityPerMaterial)
float _Interference;
CBUFFER_END

void Vert(float4 position : POSITION,
          float2 uv : TEXCOORD0,
          out float4 clip : SV_Position,
          out float2 coord : TEXCOORD0)
{
    clip = TransformObjectToHClip(position.xyz);
    coord = uv;
}

float3 SampleSignal(float2 uv)
{
    return SAMPLE_TEXTURE2D(_Picture, sampler_Picture, uv).rgb;
}

// A composite signal carries less horizontal detail in chroma than in luma.
// Keep the sharp luminance edges and let the color trail to their right.
float3 DecodeSignal(float2 uv)
{
    float2 stepUV = float2(0.006, 0);
    float3 center = SampleSignal(uv);
    float3 blurred = 0.34 * center
                   + 0.20 * SampleSignal(uv + stepUV)
                   + 0.25 * SampleSignal(uv - stepUV)
                   + 0.14 * SampleSignal(uv - 2 * stepUV)
                   + 0.07 * SampleSignal(uv - 4 * stepUV);
    float luma = dot(center - blurred, float3(0.2126, 0.7152, 0.0722));
    return max(0, blurred + luma);
}

float SignalNoise(float2 cell)
{
    float3 p = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z) - 0.5;
}

float4 Frag(float4 clip : SV_Position, float2 uv : TEXCOORD0) : SV_Target
{
    float raster = uv.y * 96;
    float field = fmod(floor(_Time.y * 30), 1024);
    float row = floor(raster);
    float jitter = SignalNoise(float2(row, field));

    // A drifting hum bar disturbs horizontal sync. Only the received
    // picture moves, leaving the glass reflection and raster stationary.
    float phase = frac(uv.y + _Time.y * 0.13) - 0.5;
    float bar = exp2(-phase * phase * 260);
    float2 signalUV = uv;
    signalUV.x += 0.002 * jitter + bar * (0.004 + 0.005 * jitter);

    // Adjacent lines lose sync together. Reserve the large horizontal
    // tears for peaks so quieter passages retain a readable picture.
    float slip = SignalNoise(float2(floor(row / 6), field + 17));
    float burst = _Interference * _Interference;
    signalUV.x += burst * (0.08 * slip + 0.018 * jitter + 0.04 * bar);
    float3 rgb = DecodeSignal(signalUV);

    // A delayed echo leaves a faint second outline to the right.
    float3 echo = SampleSignal(signalUV - float2(0.019, 0));
    rgb = lerp(rgb, echo, 0.085);
    float2 grain = floor(uv * float2(640, 384));
    float snow = SignalNoise(grain + field * float2(13, 37));
    rgb *= 1 - 0.13 * bar + 0.05 * jitter;
    rgb = max(0, rgb + snow * (0.022 + 0.03 * bar + 0.09 * burst));

    float2 p = uv * 2 - 1;
    float edge = saturate(dot(p, p) * 0.62);
    // Fade out the raster before individual lines alias in the preview.
    float frequency = length(float2(ddx(raster), ddy(raster)));
    float scan = cos(TWO_PI * raster) * (1 - smoothstep(0.32, 0.5, frequency));
    rgb *= (1.15 + 0.36 * scan) * (1 - 0.48 * edge * edge);

    float2 glint = abs(p - float2(-0.69, 0.64));
    float reflection = 1 - smoothstep(0.095, 0.12, max(glint.x, glint.y * 0.67));
    rgb += float3(0.66, 0.82, 0.94) * (0.013 + 0.022 * uv.y + 0.17 * reflection);
    return float4(rgb, 1);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Tube"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
