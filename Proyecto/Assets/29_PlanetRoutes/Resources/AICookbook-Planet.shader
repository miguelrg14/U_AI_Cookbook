// The planet, its air, the stars and the lines on it. Lives in Resources so it is always in player builds.
Shader "Hidden/AICookbook/Planet"
{
    Properties { _Kind ("0 ground and sea, 1 air, 2 stars, 3 lines", Float) = 0  _Src ("", Float) = 1  _Dst ("", Float) = 0  _Side ("", Float) = 2  _Write ("", Float) = 1 }
    SubShader
    {
        Pass
        {
            Cull [_Side] ZWrite [_Write] Blend [_Src] [_Dst]
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Kind, _Reveal, _Clock;
            float4 _SunWay;

            struct In { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Mid { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; fixed4 color : COLOR; float4 uv : TEXCOORD2; };

            Mid vert (In i) { Mid o; o.world = mul(unity_ObjectToWorld, i.vertex).xyz; o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1)); o.normal = i.normal; o.color = i.color; o.uv = i.uv; return o; }

            float hash (float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float noise (float3 p)
            {
                float3 c = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(c), hash(c + float3(1,0,0)), f.x), lerp(hash(c + float3(0,1,0)), hash(c + float3(1,1,0)), f.x), f.y), lerp(lerp(hash(c + float3(0,0,1)), hash(c + float3(1,0,1)), f.x), lerp(hash(c + float3(0,1,1)), hash(c + 1), f.x), f.y), f.z);
            }

            fixed4 frag (Mid i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.world), sun = _SunWay.xyz; float3 up = normalize(i.world);
                if (_Kind > 2.5)
                {
                    // uv: how far along, across, whether it moves
                    float edge = smoothstep(1, 0.72, abs(i.uv.y)), dash = i.uv.z > 0.5 ? 0.5 + 0.5 * smoothstep(-0.25, 0.25, sin(i.uv.x * 190 - _Clock * 7)) : 1; return fixed4(i.color.rgb * dash, i.color.a * edge);
                }
                if (_Kind > 1.5) { float3 d = -view, c = floor(d * 170), f = frac(d * 170) - 0.5; float h = hash(c + 5); return fixed4(float3(0.012, 0.016, 0.035) + step(0.988, h) * smoothstep(0.35, 0.05, length(f)) * (0.3 + 0.7 * frac(h * 713)), 1); }
                float day = smoothstep(-0.35, 0.45, dot(up, sun));
                if (_Kind > 0.5) { float3 e = _WorldSpaceCameraPos; float b = dot(e, view), near = sqrt(max(0, dot(e, e) - b * b)); float a = near < 1 ? 0 : pow(saturate((1.13 - near) / 0.13), 2.6); return fixed4(float3(0.32, 0.58, 1) * a * (0.12 + 0.95 * day), 1); }

                float3 n = normalize(i.normal), c = i.color.rgb * i.color.rgb;
                float rim = pow(1 - saturate(dot(up, view)), 3); float3 col;
                if (i.color.a < 0.5)
                {
                    float3 p = i.world * 60; float t = _Clock * 0.5; float3 slope = float3(noise(p + t), noise(p.yzx * 1.1 - t), noise(p.zxy * 0.9 + t * 0.7)) - 0.5; n = normalize(up + slope * 0.09);
                    float shine = pow(saturate(dot(n, normalize(view + sun))), 160); float mirror = 0.03 + 0.6 * pow(1 - saturate(dot(n, view)), 4);
                    col = c * (0.2 + 0.85 * day) + mirror * float3(0.35, 0.52, 0.8) * (0.15 + 0.85 * day) + shine * float3(1, 0.93, 0.8) * 0.9 * day;
                }
                else { float lit = saturate(dot(n, sun)); col = c * (float3(0.17, 0.2, 0.3) + float3(0.1, 0.12, 0.15) * saturate(dot(n, view)) + float3(1.12, 1.02, 0.88) * lit * day); col *= 0.96 + 0.08 * noise(i.world * 140); }
                if (i.uv.x >= 0 && i.uv.x <= _Reveal) { float3 tint = lerp(float3(0.1, 0.75, 0.62), float3(0.85, 0.2, 0.72), i.uv.x); col = lerp(col, tint * (0.45 + 0.4 * day), 0.42 + 0.5 * smoothstep(0.05, 0, _Reveal - i.uv.x) * step(_Reveal, 1)); }
                col = lerp(col, float3(0.4, 0.62, 1) * (0.1 + 0.9 * day), rim * 0.55);
                return fixed4(col * 1.25 / (1 + col * 0.25), 1);
            }
            ENDCG
        }
    }
}
