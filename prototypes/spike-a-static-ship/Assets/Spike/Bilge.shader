// THROWAWAY SPIKE. Water inside the hull: one tilted plane, clipped to the hull interior.
Shader "Spike/Bilge"
{
    Properties
    {
        _Color ("Color", Color) = (0.1, 0.45, 0.55, 0.62)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float4 _In;    // x = interior half beam, y = interior half length, z = deck underside height
            float4 _Open;  // hold opening: xmin, xmax, zmin, zmax

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 w = i.wpos;
                if (abs(w.x) > _In.x || abs(w.z) > _In.y) discard;
                bool inOpen = w.x > _Open.x && w.x < _Open.y && w.z > _Open.z && w.z < _Open.w;
                if (w.y > _In.z && !inOpen) discard;
                return _Color;
            }
            ENDCG
        }
    }
}
