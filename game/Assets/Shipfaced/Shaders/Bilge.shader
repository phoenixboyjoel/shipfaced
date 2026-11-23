// Water inside the hull: one translucent plane, tilted by the sea pose so it stays parallel to the sea and pools on
// the low side, clipped to the hull interior (inside the walls) in world space. Water cannot stand above the rim, so
// the vertex shader caps the plane's height at the gunwale: where the tilted plane would rise past it, the surface
// folds flat at the brim (the mesh is a grid so the fold is fine-grained) instead of leaving the floor looking dry.
Shader "Shipfaced/Bilge"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.10, 0.45, 0.55, 0.62)
        _Interior ("Interior (half beam, half length, gunwale)", Vector) = (1.4, 2.9, 0.8, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Interior;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionWS.y = min(o.positionWS.y, _Interior.z);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 w = i.positionWS;
                clip(abs(w.x) < _Interior.x && abs(w.z) < _Interior.y ? 1 : -1);
                return _BaseColor;
            }
            ENDHLSL
        }
    }
}
