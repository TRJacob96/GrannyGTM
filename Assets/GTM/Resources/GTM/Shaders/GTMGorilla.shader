// A clean, cheap look for the player's gorilla: the texture, a soft fixed light so it never goes black in a dark
// room, and a faint rim. One pass, no fur, no outline.
Shader "GTM/Gorilla"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RimColor ("Rim colour", Color) = (1, 0.95, 0.85, 0.45)
        _RimPower ("Rim power", Range(0.5, 8)) = 3
        _ShadeFloor ("Shade floor", Range(0, 1)) = 0.72
        _LightDir ("Soft light direction", Vector) = (0.35, 0.8, 0.45, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100

        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _RimColor;
            float _RimPower;
            float _ShadeFloor;
            float4 _LightDir;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 nrm : TEXCOORD1;
                float3 viewDir : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.nrm = UnityObjectToWorldNormal(v.normal);
                o.viewDir = normalize(WorldSpaceViewDir(v.vertex));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;
                float3 n = normalize(i.nrm);
                float ndl = dot(n, normalize(_LightDir.xyz)) * 0.5 + 0.5;
                float shade = lerp(_ShadeFloor, 1.0, ndl * ndl);
                float rim = pow(1.0 - saturate(dot(n, normalize(i.viewDir))), _RimPower);
                fixed3 col = tex.rgb * shade + _RimColor.rgb * rim * _RimColor.a;
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }

    Fallback "Mobile/Diffuse"
}
