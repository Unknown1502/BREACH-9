// Every shadowless lamp in one pass. Unity's deferred path draws the lit area once per lamp and reads
// the whole G-buffer again each time; this reads it once. Same lighting model, same falloff.
Shader "Hidden/Breach/Lamps"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One One
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityGBuffer.cginc"
            #include "UnityPBSLighting.cginc"

            #define MOST_LAMPS 32
            Texture2D _CameraGBufferTexture0;
            Texture2D _CameraGBufferTexture1;
            Texture2D _CameraGBufferTexture2;
            Texture2D<float> _CameraDepthTexture;
            float4 _LampPosition[MOST_LAMPS]; // w: 1 / range squared
            float4 _LampColour[MOST_LAMPS];
            float4x4 _LampClipToWorld;
            int _LampCount;

            float4 vert(uint id : SV_VertexID) : SV_POSITION
            {
                return float4(id == 1 ? 3.0 : -1.0, id == 2 ? 3.0 : -1.0, 0.5, 1.0);
            }

            float3 frag(float4 position : SV_POSITION) : SV_Target
            {
                int3 pixel = int3(position.xy, 0);
                float depth = _CameraDepthTexture.Load(pixel);
                float2 uv = position.xy / _ScreenParams.xy;
                float4 world = mul(_LampClipToWorld, float4(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, depth, 1.0));
                world.xyz /= world.w;

                UnityStandardData surface = UnityStandardDataFromGbuffer(_CameraGBufferTexture0.Load(pixel),
                    _CameraGBufferTexture1.Load(pixel), _CameraGBufferTexture2.Load(pixel));
                float3 view = normalize(_WorldSpaceCameraPos - world.xyz);
                half matte = 1.0 - SpecularStrength(surface.specularColor);
                UnityIndirect none;
                UNITY_INITIALIZE_OUTPUT(UnityIndirect, none);
                float3 sum = 0.0;
                for (int i = 0; i < _LampCount; i++)
                {
                    float3 away = _LampPosition[i].xyz - world.xyz;
                    float distance = dot(away, away) * _LampPosition[i].w;
                    UNITY_BRANCH
                    if (distance < 1.0)
                    {
                        // Unity's own point light falloff, read back from the 1024 texel table it keeps it in:
                        // inverse square, fading out over the last fifth of the range.
                        float step = max(0.0, distance - 0.5 / 1024.0);
                        float falloff = saturate((1.0 - step) / 0.36) / (1.0 + 25.0 * step);
                        UnityLight lamp;
                        UNITY_INITIALIZE_OUTPUT(UnityLight, lamp);
                        lamp.dir = normalize(away);
                        lamp.color = _LampColour[i].rgb * falloff;
                        sum += UNITY_BRDF_PBS(surface.diffuseColor, surface.specularColor, matte, surface.smoothness,
                            surface.normalWorld, view, lamp, none).rgb;
                    }
                }

                return sum;
            }
            ENDCG
        }
    }
}
