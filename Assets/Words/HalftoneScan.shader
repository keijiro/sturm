Shader "Hidden/Sturm/Words/HalftoneScan"
{
    Properties
    {
        _Tint("Effect Tint", Color) = (1, 1, 1, 1)
        _Matte("Performer RGBA", 2D) = "black" {}
        _Progress("Scan Progress", Float) = 0
    }

HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4 _Tint;
TEXTURE2D(_Matte);
SAMPLER(sampler_Matte);
float _Progress;

void VertScan(uint vertex : SV_VertexID, out float4 position : SV_Position,
              out float height : TEXCOORD0)
{
    position = GetFullScreenTriangleVertexPosition(vertex);
    height = 0.5 + 0.5 * position.y * _ProjectionParams.x;
}

float4 FragScan(float4 position : SV_Position, float height : TEXCOORD0) : SV_Target
{
    float offset = lerp(-0.05, 1.35, _Progress) - height;
    float band = smoothstep(-0.05, 0, offset) * (1 - smoothstep(0.12, 0.35, offset));
    float4 portrait = SAMPLE_TEXTURE2D(_Matte, sampler_Matte, GetNormalizedScreenSpaceUV(position));

    // A fixed, angled screen keeps the dots still as the performer moves.
    float2 cell = mul(float2x2(0.866, -0.5, 0.5, 0.866), position.xy / 9);
    float threshold = 0.5 + 0.25 * (cos(TWO_PI * cell.x) + cos(TWO_PI * cell.y));
    float tone = dot(portrait.rgb, float3(0.2126, 0.7152, 0.0722));
    float aa = max(0.5 * fwidth(threshold), 0.001);
    float paper = smoothstep(threshold - aa, threshold + aa, tone);
    return float4(_Tint.rgb * paper, portrait.a * band);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" }
        Pass
        {
            Name "HalftoneScan"
            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertScan
            #pragma fragment FragScan
            ENDHLSL
        }
    }
}
