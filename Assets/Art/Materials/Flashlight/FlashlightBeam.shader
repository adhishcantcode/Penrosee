Shader "Penrose/Flashlight Beam"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcColor
            ColorMask RGB

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float _Length, _Softness;
            half3 _Tint;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 screen : TEXCOORD0;
                float3 exitPoint : TEXCOORD1;
                float3 eye : TEXCOORD2;
            };

            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.screen = ComputeScreenPos(o.position);
                o.exitPoint = vertex.xyz * _Length;
                o.eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz * _Length;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // The back face bounds the ray. Stop at the first opaque surface.
                float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                float3 ray = i.exitPoint - i.eye;
                float endZ = max(0, i.eye.z + ray.z * saturate(depth / i.screen.w));
                float2 slope = ray.xy / max(ray.z, 0.0001);
                float2 atLens = i.eye.xy - slope * i.eye.z;

                // Integrate in z/(z+1) to concentrate samples near the lens
                // and bound the brightness even when looking down the full cone.
                float stepSize = endZ / (endZ + 1.0) / 8.0;
                float sum = 0;
                [unroll] for (int j = 0; j < 8; j++)
                {
                    float t = (j + 0.5) * stepSize;
                    float z = t / (1.0 - t);
                    float2 radial = slope + atLens / max(z, 0.0001);
                    float core = saturate((1.0 - dot(radial, radial)) / _Softness);
                    sum += core * core * saturate((endZ - z) * 5.0);
                }
                return half4(_Tint * (sum * stepSize), 0);
            }
            ENDCG
        }
    }
}
