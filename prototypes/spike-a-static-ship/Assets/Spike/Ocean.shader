// THROWAWAY SPIKE. The ship is static and axis-aligned at the world origin, so hiding the sea
// inside the hull is a two-line clip against the hull footprint.
Shader "Spike/Ocean"
{
    Properties
    {
        _Color ("Color", Color) = (0.05, 0.27, 0.45, 1)
        _LineColor ("Line Color", Color) = (0.35, 0.65, 0.85, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+10" "RenderType" = "Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _LineColor;
            float4 _ShipPos;    // xz = ship position in absolute ocean coordinates
            float4 _Clip;       // x = half beam, y = half length, z = deck height
            float _OceanScale;  // local scale of the plane under the ocean root

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 lpos : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.lpos = v.vertex.xyz * _OceanScale;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Inside the hull footprint and below deck level: this is the hull interior. Hide the sea.
                // Above deck level it is drawn, which gives "deck awash" for free when the boat rides low.
                if (abs(i.wpos.x) < _Clip.x && abs(i.wpos.z) < _Clip.y && i.wpos.y < _Clip.z) discard;

                float2 p = i.lpos.xz + _ShipPos.xz;
                float d = distance(_WorldSpaceCameraPos, i.wpos);
                float2 g = abs(frac(p / 4.0) - 0.5);
                float ln = smoothstep(0.46, 0.5, max(g.x, g.y));
                float n = sin(p.x * 0.21 + sin(p.y * 0.13) * 2.0) * sin(p.y * 0.17 + sin(p.x * 0.11) * 2.0);
                float fade = saturate(1.0 - d / 140.0);
                fixed4 c = _Color * (0.85 + 0.15 * n);
                c = lerp(c, _LineColor, ln * fade * 0.6);
                c = lerp(c, fixed4(0.42, 0.62, 0.78, 1), saturate(d / 2600.0) * 0.7);
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
