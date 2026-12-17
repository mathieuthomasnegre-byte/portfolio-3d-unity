// Ciel visible par la fenêtre : dégradé, astre (soleil ou lune), étoiles et nuages optionnels,
// puis un paysage en silhouettes (collines et arbres, ou ville aux fenêtres allumées).
// Les silhouettes glissent légèrement selon le point de vue (parallaxe) : le décor paraît loin derrière la vitre.
Shader "Portfolio/Sky"
{
    Properties
    {
        _Top("Top", Color) = (0.55, 0.7, 0.85, 1)
        _Bottom("Bottom", Color) = (0.95, 0.88, 0.75, 1)
        [HDR] _DiscColor("Disc Color", Color) = (1, 0.95, 0.8, 1)
        _DiscPos("Disc Position (uv)", Vector) = (0.6, 0.7, 0, 0)
        _DiscSize("Disc Size", Range(0, 0.3)) = 0.06
        _Stars("Stars", Range(0, 1)) = 0
        _Intensity("Intensity", Range(0, 4)) = 1.2

        [Header(Paysage)]
        [IntRange] _Scene("Scene (0 aucun, 1 collines, 2 ville de nuit, 3 ville au couchant)", Range(0, 3)) = 0
        _Size("Taille du ciel (m)", Vector) = (4, 3, 0, 0)
        _Horizon("Horizon (m depuis le bas)", Float) = 1
        _Depth("Profondeur des plans (m) : lointain, proche", Vector) = (1.2, 0.5, 0, 0)
        _FarColor("Plan lointain", Color) = (0.6, 0.7, 0.8, 1)
        _NearColor("Plan proche", Color) = (0.3, 0.45, 0.3, 1)
        [HDR] _LightColor("Fenêtres allumées", Color) = (1.6, 1.2, 0.6, 1)
        _Clouds("Nuages", Range(0, 1)) = 0
        _CloudColor("Couleur des nuages", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Bottom;
                half4 _DiscColor;
                float4 _DiscPos;
                half _DiscSize;
                half _Stars;
                half _Intensity;
                float _Scene;
                float4 _Size;
                float _Horizon;
                float4 _Depth;
                half4 _FarColor;
                half4 _NearColor;
                half4 _LightColor;
                half _Clouds;
                half4 _CloudColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 viewOS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.viewOS = TransformWorldToObject(_WorldSpaceCameraPos) - input.positionOS.xyz;
                return output;
            }

            float hash11(float x) { return frac(sin(x * 127.1) * 43758.5453); }
            float hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float noise1(float x)
            {
                float i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(hash11(i), hash11(i + 1.0), f);
            }

            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + 1.0);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float ridge(float x) { return noise1(x) * 0.62 + noise1(x * 2.3 + 7.0) * 0.28 + noise1(x * 5.1 + 3.0) * 0.1; }

            // Bord adouci d'une silhouette : 1 sous la ligne de crête, 0 au-dessus.
            float below(float y, float crest) { return smoothstep(crest + 0.008, crest - 0.008, y); }

            // Colline : crête ondulée autour de « base » (mètres).
            float hill(float2 p, float base, float amplitude, float frequency, float seed)
            {
                return below(p.y, base + amplitude * ridge(p.x * frequency + seed));
            }

            // Arbres ronds plantés sur une colline : un tronc court et un houppier, un arbre sur deux environ.
            float trees(float2 p, float base, float amplitude, float frequency, float seed)
            {
                float cell = 0.32, i = floor(p.x / cell);
                float coverage = 0.0;
                for (int k = -1; k <= 1; k++)
                {
                    float c = i + k;
                    if (hash11(c + seed) < 0.45) continue;
                    float x = (c + 0.3 + 0.4 * hash11(c * 1.7 + seed)) * cell;
                    float ground = base + amplitude * ridge(x * frequency + seed);
                    float radius = 0.09 + 0.07 * hash11(c * 3.1 + seed);
                    float2 crown = float2(x, ground + radius * 1.5);
                    coverage = max(coverage, smoothstep(radius + 0.008, radius - 0.008, length(p - crown)));
                    coverage = max(coverage, step(abs(p.x - x), 0.012) * step(p.y, crown.y) * step(ground - 0.05, p.y));
                }
                return coverage;
            }

            // Immeubles : une colonne par cellule, hauteur au hasard, parfois un vide ; « lit » reçoit les fenêtres allumées.
            float city(float2 p, float cell, float low, float high, float gaps, float seed, float density, out float lit)
            {
                float i = floor(p.x / cell), local = frac(p.x / cell);
                lit = 0.0;
                if (hash11(i + seed) < gaps) return 0.0;
                float top = lerp(low, high, pow(hash11(i * 2.3 + seed), 1.6));
                float inset = 0.04 + 0.08 * hash11(i * 5.7 + seed);
                float body = step(inset, local) * step(local, 1.0 - inset) * below(p.y, top);
                // Petit toit en retrait sur certains immeubles.
                if (hash11(i * 9.1 + seed) > 0.7)
                    body = max(body, step(0.3, local) * step(local, 0.7) * below(p.y, top + 0.06));

                float2 grid = float2((local - inset) / max(1.0 - 2.0 * inset, 0.01) * 4.0, (top - p.y) / 0.075);
                float2 window = frac(grid);
                float shape = step(0.28, window.x) * step(window.x, 0.72) * step(0.3, window.y) * step(window.y, 0.75);
                float on = step(1.0 - density, hash21(floor(grid) + i * 13.0 + seed));
                lit = body * shape * on * step(0.06, top - p.y) * step(0.0, grid.x) * step(grid.x, 4.0);
                return body;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half3 col = lerp(_Bottom.rgb, _Top.rgb, smoothstep(0.0, 1.0, uv.y));

                float d = length(uv - _DiscPos.xy);
                col += _DiscColor.rgb * smoothstep(_DiscSize, _DiscSize * 0.85, d);
                col += _DiscColor.rgb * 0.25 * smoothstep(_DiscSize * 4.0, 0.0, d);

                float2 cell = floor(uv * 70.0);
                float star = step(0.985, hash21(cell)) * smoothstep(0.35, 0.0, length(frac(uv * 70.0) - 0.5));
                float twinkle = 0.7 + 0.3 * sin(_Time.y * 1.5 + hash21(cell + 3.0) * 6.28);
                col += star * twinkle * _Stars;

                // Position en mètres sur le ciel, puis décalée par plan selon l'angle de vue.
                float2 meters = uv * _Size.xy;
                float3 v = input.viewOS;
                float2 slope = clamp(-v.xy / max(abs(v.z), 0.05), -1.5, 1.5);
                float2 far = meters + slope * _Depth.x, near = meters + slope * _Depth.y;
                float h = _Horizon;

                if (_Clouds > 0.0)
                {
                    float2 q = (meters + slope * 3.0) * float2(0.9, 2.2) + float2(_Time.y * 0.02, 0.0);
                    float n = noise2(q) * 0.6 + noise2(q * 2.1 + 5.0) * 0.3 + noise2(q * 4.3 + 9.0) * 0.1;
                    float cloud = smoothstep(0.55, 0.78, n) * smoothstep(h + 0.2, h + 0.9, meters.y);
                    col = lerp(col, _CloudColor.rgb, cloud * _Clouds);
                }

                int scene = (int)round(_Scene);
                float lit = 0.0, litFar = 0.0;
                if (scene == 1)
                {
                    // Matin : collines bleutées au loin, colline verte et arbres devant.
                    col = lerp(col, _FarColor.rgb, hill(far, h + 0.18, 0.45, 0.7, 3.0));
                    float front = max(hill(near, h - 0.12, 0.28, 1.1, 11.0), trees(near, h - 0.12, 0.28, 1.1, 11.0));
                    col = lerp(col, _NearColor.rgb, front);
                }
                else if (scene == 2 || scene == 3)
                {
                    // Ville : une ligne d'immeubles au loin, une autre plus proche, fenêtres allumées.
                    float farBody = city(far, 0.2, h + 0.15, h + 0.85, 0.15, 21.0, scene == 2 ? 0.25 : 0.1, litFar);
                    col = lerp(col, _FarColor.rgb, farBody);
                    col += _LightColor.rgb * litFar * 0.45;
                    float nearBody = city(near, 0.38, h - 0.05, h + 0.55, 0.25, 47.0, scene == 2 ? 0.4 : 0.18, lit);
                    if (scene == 3) nearBody = max(nearBody, trees(near, h - 0.2, 0.1, 1.3, 5.0));
                    col = lerp(col, _NearColor.rgb, nearBody);
                    col += _LightColor.rgb * lit;
                }

                return half4(col * _Intensity, 1);
            }
            ENDHLSL
        }
    }
}
