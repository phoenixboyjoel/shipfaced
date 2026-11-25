// The sea of the art look. Still one flat plane under the ocean root (the plane is the truth the rules use:
// Sim/SeaMath.cs), so nothing here moves geometry. The low-poly look is shading only: the plane is cut into a grid of
// triangles in the fragment shader, each corner gets a small moving height, and every triangle is lit flat by the sun
// from the normal of its three corners. Foam is a second, finer grid of triangles: small flecks lapping round the hull,
// churned water right behind the stern, and a V-shaped wake whose two edges are the brightest part.
// The pattern slides aft by _Scroll metres (OceanRig adds the boat's speed while under way), so sailing shows and the
// foam drifts astern. Inside the hull footprint below the gunwale nothing is drawn, as in Shipfaced/Ocean.
Shader "Shipfaced/OceanArt"
{
    Properties
    {
        _BaseColor ("Deep", Color) = (0.02, 0.27, 0.54, 1)
        _LitColor ("Sunlit facet", Color) = (0.07, 0.50, 0.76, 1)
        _FoamColor ("Foam", Color) = (0.95, 0.98, 1, 1)
        _HazeColor ("Horizon haze", Color) = (0.74, 0.87, 0.96, 1)
        _Clip ("Hull clip (half beam, half length, gunwale)", Vector) = (1.5, 3, 0.8, 0)
        _SunDir ("Toward the sun, ocean space", Vector) = (0.3, 0.77, 0.56, 0)
        _Cell ("Facet size m", Float) = 0.9
        _Fleck ("Foam fleck size m", Float) = 0.3
        _Scroll ("Metres sailed", Float) = 0
        _Wake ("Wake 0..1", Float) = 0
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
                half4 _LitColor;
                half4 _FoamColor;
                half4 _HazeColor;
                float4 _Clip;
                float4 _SunDir;
                float _Cell;
                float _Fleck;
                float _Scroll;
                float _Wake;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;   // ocean space
                float3 cameraOS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = v.positionOS.xyz;
                o.cameraOS = TransformWorldToObject(_WorldSpaceCameraPos);
                return o;
            }

            // A number from 0 to 1 for a grid point. The point is wrapped every 512 cells first, so the arithmetic
            // stays exact however far the boat has sailed (the pattern repeats every 512 cells, far beyond one view).
            float hash21(float2 p)
            {
                p -= 512.0 * floor(p / 512.0);
                float3 p3 = frac(p.xyx * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Which triangle of a square grid holds the point u (in cells): each cell is cut along one diagonal or
            // the other, picked per cell. Gives the triangle's three corners as grid points.
            void facet(float2 u, out float2 a, out float2 b, out float2 c)
            {
                float2 g = floor(u);
                float2 f = u - g;
                if (hash21(g + 17.0) < 0.5)
                {
                    if (f.x + f.y < 1.0) { a = g; b = g + float2(1, 0); c = g + float2(0, 1); }
                    else { a = g + float2(1, 1); b = g + float2(0, 1); c = g + float2(1, 0); }
                }
                else
                {
                    if (f.x > f.y) { a = g; b = g + float2(1, 0); c = g + float2(1, 1); }
                    else { a = g; b = g + float2(1, 1); c = g + float2(0, 1); }
                }
            }

            // A corner of the facet grid, in pattern space: where it is and how high it stands just now.
            float3 corner(float2 g, float t)
            {
                float r = hash21(g);
                float2 at = (g + (float2(r, hash21(g + 7.3)) - 0.5) * 0.5) * _Cell;
                float h = sin(at.x * 0.31 + t * 1.1) * 0.5 + sin(at.y * 0.47 - t * 1.5 + at.x * 0.19) * 0.4
                        + sin(t * 1.9 + r * 6.283) * 0.45;
                return float3(at.x, h * 0.17, at.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 w = i.positionWS;
                clip(abs(w.x) < _Clip.x && abs(w.z) < _Clip.y && w.y < _Clip.z ? -1 : 1);

                // The grid is turned 28 degrees, so no line of it runs along the boat.
                const float2x2 turn = float2x2(0.8829, -0.4695, 0.4695, 0.8829);
                float2 q = mul(turn, i.positionOS.xz + float2(0.0, _Scroll));
                float d = distance(_WorldSpaceCameraPos, w);
                float t = _Time.y;

                float2 a, b, c;
                facet(q / _Cell, a, b, c);
                float3 pa = corner(a, t), pb = corner(b, t), pc = corner(c, t);
                float3 n = normalize(cross(pb - pa, pc - pa));
                n = n.y < 0.0 ? -n : n;
                n.xz = mul(n.xz, turn);   // back from the turned grid to ocean space
                // Far away the facets are smaller than a pixel: let them settle to a calm surface.
                float calm = saturate(d / 260.0);
                n = normalize(lerp(n, float3(0, 1, 0), calm * calm));

                float3 L = normalize(_SunDir.xyz);
                float3 V = normalize(i.cameraOS - i.positionOS);
                float lit = saturate(dot(n, L));
                half3 col = lerp(_BaseColor.rgb, _LitColor.rgb, smoothstep(0.55, 0.95, lit));
                float glint = pow(saturate(dot(n, normalize(L + V))), 90.0);
                col += glint * 0.5 * (1.0 - calm);
                float graze = pow(1.0 - saturate(dot(n, V)), 4.0);
                col = lerp(col, _HazeColor.rgb, graze * 0.3);

                // Foam: whole flecks of the finer grid, each judged where its middle is in the world.
                float2 fa, fb, fc;
                facet(q / _Fleck, fa, fb, fc);
                float2 fleckOS = mul((fa + fb + fc) / 3.0 * _Fleck, turn);
                float3 mw = TransformObjectToWorld(float3(fleckOS.x, 0.0, fleckOS.y - _Scroll));
                float id = hash21(fa + fb * 1.7 + fc * 2.3);
                // Lapping round the hull: solid at the planks, thinning out over half a metre, breathing a little.
                float fromHull = length(max(abs(mw.xz) - _Clip.xy, 0.0));
                float lap = saturate(1.0 - fromHull / 0.55) * (0.75 + 0.25 * sin(t * 2.2 + id * 40.0));
                // Under way: churn right behind the stern, then a V whose two edges carry most of the foam.
                float aft = -mw.z - _Clip.y;
                float half_ = _Clip.x * 0.75 + aft * 0.32;
                float inside = step(abs(mw.x), half_);
                float edge = saturate(1.0 - abs(abs(mw.x) - half_) / 0.4);
                float churn = saturate(1.0 - aft / 2.5) * inside;
                float wake = step(0.0, aft) * saturate(1.0 - aft / 38.0) * _Wake * max(max(edge * 0.8, inside * 0.2), churn * 0.7);
                float foam = step(1.0 - max(lap, wake), id) * (1.0 - calm);
                col = lerp(col, _FoamColor.rgb, foam * 0.94);

                col = lerp(col, _HazeColor.rgb, saturate(d / 2600.0) * 0.9);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
