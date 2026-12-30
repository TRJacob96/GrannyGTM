// plain lit surface for Grandpa: one texture and a tint (the alpha of his textures is a mask, not see-through)
Shader "GTM/Grandpa"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Glow ("Glow", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        sampler2D _MainTex;
        fixed4 _Color;
        half _Glow;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed3 c = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            o.Albedo = c;
            o.Emission = c * _Glow;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Legacy Shaders/Diffuse"
}
