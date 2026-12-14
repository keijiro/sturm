Shader "Hidden/Sturm/Dashboard/HeartMonitor"
{
    Properties
    {
        _MainTex("Model Color", 2D) = "white" {}
    }

HLSLINCLUDE

#include "UnityCG.cginc"

sampler2D _MainTex;
float4x4 _Projection;
float _ShowColor;
float _FlatShading;

void VertHeart(float4 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0,
               out float4 outPosition : SV_Position, out float3 outNormal : TEXCOORD0,
               out float2 outUV : TEXCOORD1, out float3 worldPosition : TEXCOORD2)
{
    worldPosition = mul(unity_ObjectToWorld, position).xyz;
    outPosition = mul(_Projection, float4(worldPosition, 1));
    outNormal = UnityObjectToWorldNormal(normal);
    outUV = uv;
}

float4 FragHeart(float3 normal : TEXCOORD0, float2 uv : TEXCOORD1,
                 float3 worldPosition : TEXCOORD2) : SV_Target
{
    float3 color = tex2D(_MainTex, uv).rgb;
    if (_FlatShading)
    {
        // Match the mesh's outward direction on both sides of a triangle.
        float3 face = cross(ddx(worldPosition), ddy(worldPosition));
        normal = dot(face, normal) < 0 ? -face : face;
    }
    float diffuse = saturate(dot(normalize(normal), normalize(float3(-0.5, 0.8, 0.7))));
    float luma = dot(color, float3(0.2126, 0.7152, 0.0722));
    float3 albedo = _ShowColor ? color : sqrt(luma).xxx;
    return float4(albedo * (0.35 + 1.6 * diffuse), 1);
}

float4 FragOrbit() : SV_Target
{
    return float4(0.44, 0.44, 0.44, 1);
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
            // Keep the brighter shade so gaps in the dither reveal the heart.
            Blend One One
            BlendOp Max
            HLSLPROGRAM
            #pragma vertex VertHeart
            #pragma fragment FragOrbit
            ENDHLSL
        }
    }
}
