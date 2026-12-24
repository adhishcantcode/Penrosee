Shader "Hidden/Penrose/TurnBlur"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        [HideInInspector] _Axis ("Blur axis", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float2 _Axis;

            half4 frag(v2f_img i) : SV_Target
            {
                half4 color = tex2D(_MainTex, i.uv) * 0.4h;
                color += (tex2D(_MainTex, i.uv + _Axis * 0.5)
                        + tex2D(_MainTex, i.uv - _Axis * 0.5)) * 0.2h;
                color += (tex2D(_MainTex, i.uv + _Axis)
                        + tex2D(_MainTex, i.uv - _Axis)) * 0.1h;
                return color;
            }
            ENDCG
        }
    }
}
