// Marked ground, dust, sparks, trails and mist: vertex colour over the scene without writing depth.
// uv is the place inside a soft round spot; (0, 0) gives a flat colour.
Shader "AICookbook/WardenFx"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destination", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha [_Dst]
            ZWrite Off
            Cull Off
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR0; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float soft = saturate(1 - dot(i.uv, i.uv));
                return float4(i.color.rgb, i.color.a * soft);
            }
            ENDCG
        }
    }
}
