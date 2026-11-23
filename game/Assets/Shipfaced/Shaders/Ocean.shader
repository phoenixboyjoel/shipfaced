// The sea: one flat plane under the ocean root, unlit, with a faint grid and swirl so motion reads, fading to a
// haze colour toward the horizon. The boat is static and axis-aligned at the world origin, so hiding the sea inside
// it is a clip against the hull footprint in world space. Above the gunwale the sea is drawn, which is what makes
// the boat look awash when it rides low.
Shader "Shipfaced/Ocean"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.05, 0.27, 0.45, 1)
        _LineColor ("Line Color", Color) = (0.35, 0.65, 0.85, 1)
        _HazeColor ("Haze Color", Color) = (0.42, 0.62, 0.78, 1)
        _Clip ("Hull clip (half beam, half length, gunwale)", Vector) = (1.5, 3, 0.8, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _LineColor;
                half4 _HazeColor;
                float4 _Clip;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 oceanXZ : TEXCOORD1;   // position on the sea, in ocean space
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.oceanXZ = v.positionOS.xz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 w = i.positionWS;
                // Inside the hull footprint and below the gunwale is the hull interior: no sea there.
                clip(abs(w.x) < _Clip.x && abs(w.z) < _Clip.y && w.y < _Clip.z ? -1 : 1);

                float2 p = i.oceanXZ;
                float d = distance(_WorldSpaceCameraPos, w);
                float2 g = abs(frac(p / 4.0) - 0.5);
                float ln = smoothstep(0.46, 0.5, max(g.x, g.y));
                float n = sin(p.x * 0.21 + sin(p.y * 0.13) * 2.0) * sin(p.y * 0.17 + sin(p.x * 0.11) * 2.0);
                half4 c = _BaseColor * (0.85 + 0.15 * n);
                c = lerp(c, _LineColor, ln * saturate(1.0 - d / 140.0) * 0.6);
                c = lerp(c, _HazeColor, saturate(d / 2600.0) * 0.7);
                c.a = 1;
                return c;
            }
            ENDHLSL
        }
    }
}
