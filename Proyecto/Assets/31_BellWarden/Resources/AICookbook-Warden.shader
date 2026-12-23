// Vertex colours lit by a moon (with shadows), a two-tone ambient, the braziers as point lights, a rim and fog.
// uv.x is how much like metal a vertex is and uv.y how much it shines by itself. Built-in pipeline, WebGL included.
Shader "AICookbook/Warden"
{
    Properties
    {
        _Flash ("Flash", Color) = (0, 0, 0, 0)
        _Glow ("Glow", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            float4 _Flash;
            float _Glow;
            float4 _FireAt[6];
            float4 _FireColour[6];
            float4 _SkyLight, _FloorLight, _Mist;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR0;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
                float2 uv : TEXCOORD2;
                SHADOW_COORDS(3)
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.uv = v.uv;
                TRANSFER_SHADOW(o);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                // Cloth and open shapes are seen from both sides
                if (dot(n, view) < -0.15) n = -n;
                float3 sun = _WorldSpaceLightPos0.xyz;
                float shadow = SHADOW_ATTENUATION(i);
                float metal = i.uv.x;
                float3 light = lerp(_FloorLight.rgb, _SkyLight.rgb, n.y * 0.5 + 0.5);
                light += _LightColor0.rgb * saturate(dot(n, sun)) * shadow;
                float3 shine = 0;
                [branch] if (metal > 0.02) shine = _LightColor0.rgb * pow(saturate(dot(n, normalize(sun + view))), 40) * shadow * metal;
                for (int k = 0; k < 6; k++)
                {
                    float3 to = _FireAt[k].xyz - i.world;
                    float d = length(to);
                    float fall = saturate(1 - d / _FireAt[k].w);
                    fall *= fall;
                    to /= max(d, 0.001);
                    light += _FireColour[k].rgb * saturate(dot(n, to) * 0.75 + 0.25) * fall;
                    // Stone is most of the screen and does not shine: skip the costly part there
                    [branch] if (metal > 0.02) shine += _FireColour[k].rgb * pow(saturate(dot(n, normalize(to + view))), 24) * fall * metal;
                }
                float rim = pow(1 - saturate(dot(n, view)), 3);
                float3 colour = i.color.rgb * light + shine * (0.25 + i.color.rgb * 2.5) + rim * _SkyLight.rgb * (0.25 + metal * 0.9);
                colour = lerp(colour, i.color.rgb * 2.2, i.uv.y * _Glow);
                colour += _Flash.rgb * _Flash.a;
                float far = saturate((length(i.world.xz) - 14) / 26);
                colour = lerp(colour, _Mist.rgb, far * 0.92 * (1 - i.uv.y));
                return float4(colour, 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert (appdata_base v) { v2f o; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o; }
            float4 frag (v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
