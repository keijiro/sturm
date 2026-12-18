Shader "Disco/Cabinet"
{
HLSLINCLUDE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// The cabinet and cyclorama share an origin at the feet of the set.
// Keep the studio lights in that space, independent of the club lights.
void Vert(float4 position : POSITION,
          float3 normal : NORMAL,
          float4 color : COLOR,
          out float4 clip : SV_Position,
          out float3 pos : TEXCOORD0,
          out float3 norm : TEXCOORD1,
          out float4 tint : COLOR)
{
    clip = TransformObjectToHClip(position.xyz);
    pos = position.xyz;
    norm = normal;
    tint = color;
}

float4 Frag(float4 clip : SV_Position, float3 pos : TEXCOORD0,
            float3 norm : TEXCOORD1, float4 tint : COLOR) : SV_Target
{
    float3 n = normalize(norm);
    float3 v = normalize(TransformWorldToObject(GetCameraPositionWS()) - pos);

    // Feather the outside of the spot but keep a bright core on the
    // upper left of the bezel. The baked floor shadow survives in tint.
    float3 lamp = float3(-3, 7, -3.5);
    float3 axis = normalize(lamp - float3(-0.85, 3.3, -0.9));
    float3 delta = lamp - pos;
    float3 l = normalize(delta);
    float spot = smoothstep(0.925, 0.995, dot(l, axis));
    float3 key = float3(1, 0.78, 0.54) * spot * (100 / dot(delta, delta));
    float gloss = pow(saturate(dot(n, normalize(l + v))), 48);

    float3 rim = normalize(float3(1, 0.45, 0.3));
    float edge = pow(1 - saturate(dot(n, v)), 3);
    float blue = saturate(dot(n, rim)) * smoothstep(0, 1.5, pos.y);

    float3 light = float3(0.06, 0.09, 0.19);
    light += key * saturate(dot(n, l));
    float3 rgb = tint.rgb * light + key * gloss * 0.12;
    rgb += float3(0.18, 0.46, 1) * blue * (0.24 + edge);
    return float4(rgb, 1);
}

ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Cabinet"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
