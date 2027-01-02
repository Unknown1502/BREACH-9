Shader "Breach/Hologram"
{
    Properties { _Color ("Color", Color) = (0.1, 0.8, 1, 0.55) }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float rim : TEXCOORD1; };
            v2f vert(appdata_base v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float jitter = step(0.97, frac(world.y * 2.0 - _Time.y * 1.7)) * 0.03;
                o.pos = UnityObjectToClipPos(v.vertex + float4(jitter, 0, 0, 0));
                o.world = world;
                float3 view = normalize(_WorldSpaceCameraPos - world);
                o.rim = 1.0 - saturate(dot(UnityObjectToWorldNormal(v.normal), view));
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float scan = 0.55 + 0.45 * step(0.5, frac(i.world.y * 28.0 - _Time.y * 3.0));
                fixed4 c = _Color;
                c.a *= scan * (0.35 + i.rim);
                return c;
            }
            ENDCG
        }
    }
}
