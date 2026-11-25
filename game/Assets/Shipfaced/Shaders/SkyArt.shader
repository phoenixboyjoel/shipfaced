// The sky of the art look, on the inward-facing dome under the ocean root: a gradient from the horizon up to the
// zenith, a sun disc and a soft glow round it. The dome turns with the sea, so the horizon band stays on the horizon.
Shader "Shipfaced/SkyArt"
{
    Properties
    {
        _BaseColor ("Zenith", Color) = (0.22, 0.50, 0.90, 1)
        _HorizonColor ("Horizon", Color) = (0.74, 0.87, 0.96, 1)
        _SunColor ("Sun", Color) = (1, 0.95, 0.80, 1)
        _SunDir ("Toward the sun, ocean space", Vector) = (0.3, 0.77, 0.56, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _HorizonColor;
                half4 _SunColor;
                float4 _SunDir;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dirOS = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dirOS);
                float up = saturate(dir.y);
                half3 col = lerp(_HorizonColor.rgb, _BaseColor.rgb, pow(up, 0.5));
                float toSun = saturate(dot(dir, normalize(_SunDir.xyz)));
                col += _SunColor.rgb * (pow(toSun, 900.0) * 3.0 + pow(toSun, 10.0) * 0.16);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
