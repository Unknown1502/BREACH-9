Shader "Hidden/Breach/Grade"
{
    Properties { _MainTex ("Source", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    float _Threshold;
    float _Intensity;

    float3 Blur(float2 uv, float spread)
    {
        float2 d = _MainTex_TexelSize.xy * spread;
        return (tex2D(_MainTex, uv + float2(d.x, d.y)).rgb + tex2D(_MainTex, uv + float2(-d.x, d.y)).rgb +
                tex2D(_MainTex, uv + float2(d.x, -d.y)).rgb + tex2D(_MainTex, uv + float2(-d.x, -d.y)).rgb) * 0.25;
    }

    float4 Prefilter(v2f_img i) : SV_Target
    {
        float3 c = Blur(i.uv, 1.0);
        float brightness = max(c.r, max(c.g, c.b));
        return float4(c * saturate((brightness - _Threshold) / max(brightness, 0.001)), 1);
    }

    float4 Down(v2f_img i) : SV_Target { return float4(Blur(i.uv, 1.0), 1); }

    float4 Composite(v2f_img i) : SV_Target
    {
        float3 c = tex2D(_MainTex, i.uv).rgb + tex2D(_BloomTex, i.uv).rgb * _Intensity;
        c = c * (1.0 + c / 6.0) / (1.0 + c * 0.55) * 1.3;
        c *= float3(1.05, 1.0, 0.93);
        float2 p = i.uv - 0.5;
        c *= 1.0 - dot(p, p) * 0.75;
        float grain = frac(sin(dot(i.uv * (_Time.y % 10.0 + 1.0), float2(12.9898, 78.233))) * 43758.5453);
        c += (grain - 0.5) * 0.007;
        return float4(c, 1);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Prefilter
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Down
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Composite
               ENDCG }
    }
}
