Shader "Hidden/Sturm/Dashboard/HeartMonitor"
{
    Properties
    {
        _MainTex("Model Color", 2D) = "white" {}
    }

HLSLINCLUDE

#include "UnityCG.cginc"
#include "Dither.hlsl"

sampler2D _MainTex;
float4x4 _Projection;

void VertHeart(float4 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0,
               out float4 outPosition : SV_Position, out float3 outNormal : TEXCOORD0,
               out float2 outUV : TEXCOORD1)
{
    outPosition = mul(_Projection, mul(unity_ObjectToWorld, position));
    outNormal = UnityObjectToWorldNormal(normal);
    outUV = uv;
}

float4 FragHeart(float4 position : SV_Position, float3 normal : TEXCOORD0,
                 float2 uv : TEXCOORD1) : SV_Target
{
    float3 color = tex2D(_MainTex, uv).rgb;
    float diffuse = saturate(dot(normalize(normal), normalize(float3(-0.5, 0.8, 0.7))));
    float luma = dot(color, float3(0.2126, 0.7152, 0.0722));
    float shade = sqrt(luma) * (0.35 + 1.6 * diffuse);

    // The panel supplies ink and paper. Store only the coverage of the ink.
    return float4(1, 1, 1, step(DitherThreshold(position.xy), shade));
}

float4 FragOrbit(float4 position : SV_Position) : SV_Target
{
    // Gaps in the line must leave the heart underneath visible.
    clip(0.44 - DitherThreshold(position.xy));
    return 1;
}

ENDHLSL

    SubShader
    {
        Cull Off
        Pass
        {
            Name "Heart"
            HLSLPROGRAM
            #pragma vertex VertHeart
            #pragma fragment FragHeart
            ENDHLSL
        }
        Pass
        {
            Name "Orbit"
            HLSLPROGRAM
            #pragma vertex VertHeart
            #pragma fragment FragOrbit
            ENDHLSL
        }
    }
}
