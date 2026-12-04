Shader "Hidden/Sturm/Dashboard/MonitorImage"
{
    Properties
    {
        _MainTex("Source", 2D) = "black" {}
    }

HLSLINCLUDE

#include "UnityCG.cginc"
#include "Dither.hlsl"

sampler2D _MainTex;

float4 FragVideo(v2f_img input) : SV_Target
{
    float3 color = tex2D(_MainTex, input.uv).rgb;
    float luma = dot(color, float3(0.2126, 0.7152, 0.0722));
    return float4(1, 1, 1, step(DitherThreshold(input.pos.xy), luma));
}

float4 FragMask(v2f_img input) : SV_Target
{
    float value = tex2D(_MainTex, input.uv).a;
    return float4(value.xxx, 1);
}

ENDHLSL

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Video"
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragVideo
            ENDHLSL
        }
        Pass
        {
            Name "Mask"
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragMask
            ENDHLSL
        }
    }
}
