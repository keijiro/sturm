Shader "Hidden/Sturm/Dashboard/MonitorImage"
{
    Properties
    {
        _MainTex("Source", 2D) = "black" {}
    }

HLSLINCLUDE

#include "UnityCG.cginc"

sampler2D _MainTex;
float _Mask;

float4 FragMonitor(v2f_img input) : SV_Target
{
    float4 source = tex2D(_MainTex, input.uv);
    float value = lerp(dot(source.rgb, float3(0.2126, 0.7152, 0.0722)), source.a, _Mask);
    return float4(value.xxx, 1);
}

ENDHLSL

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Monitor"
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragMonitor
            ENDHLSL
        }
    }
}
