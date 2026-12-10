Shader "Hidden/Sturm/Words/BackgroundParticles"
{
    Properties
    {
        _Tint("Effect Tint", Color) = (1, 1, 1, 1)
        _Matte("Performer Matte", 2D) = "black" {}
    }

HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

float4 _Tint;
TEXTURE2D(_Matte);
SAMPLER(sampler_Matte);
float _ParticleTravel[360]; // WordsController.ParticleCount

void VertParticle(uint vertex : SV_VertexID, uint particle : SV_InstanceID,
                  out float4 position : SV_Position, out float2 disc : TEXCOORD0,
                  out float brightness : TEXCOORD1)
{
    float travel = _ParticleTravel[particle];
    if (travel < 0)
    {
        position = float4(2, 2, 0, 1);
        disc = 0;
        brightness = 0;
        return;
    }
    float phase = frac(travel);
    // Seed the next flight at the far plane while the previous disc is faded out.
    uint2 seed = uint2(particle, (uint)travel);
    float2 origin = float2(GenerateHashedRandomFloat(uint3(seed, 2)),
                           GenerateHashedRandomFloat(uint3(seed, 3))) * 2 - 1;
    float scale = rcp(lerp(1, 0.36, phase));
    float radius = lerp(1.2, 2.1, GenerateHashedRandomFloat(uint3(seed, 4))) * scale;
    disc = float2(vertex == 1 || vertex == 2 || vertex == 4,
                  vertex == 2 || vertex == 4 || vertex == 5) * 2 - 1;
    // Leave half a pixel beyond the rim for antialiasing even on the smallest dots.
    disc *= (radius + 0.5) / radius;
    position = float4(origin * scale + disc * radius * 2 / _ScaledScreenParams.xy, 0, 1);
    brightness = lerp(0.36, 0.85, phase) * smoothstep(0, 0.07, phase)
               * (1 - smoothstep(0.94, 1, phase));
}

float4 FragParticle(float4 position : SV_Position, float2 disc : TEXCOORD0,
                    float brightness : TEXCOORD1) : SV_Target
{
    float distanceToCenter = length(disc);
    float coverage = saturate((1 - distanceToCenter) / max(fwidth(distanceToCenter), 0.001) + 0.5);
    float matte = SAMPLE_TEXTURE2D(_Matte, sampler_Matte, GetNormalizedScreenSpaceUV(position)).a;
    return float4(_Tint.rgb * (brightness * coverage * (1 - matte)), 0);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-1" }
        Pass
        {
            Name "BackgroundParticles"
            Cull Off
            ZTest Always
            ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex VertParticle
            #pragma fragment FragParticle
            ENDHLSL
        }
    }
}
