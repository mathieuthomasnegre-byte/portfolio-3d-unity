// Matière des briques, du mobilier et des murs : PBR URP + liseré de lumière + pulsation de mise en avant.
// _Surface ajoute une texture calculée (aucune image) : 1 parquet, 2 veinage du bois, 3 tissu, 4 enduit mural, 5 mousse acoustique,
// 6 plastique ABS des briques, 7 tapis.
Shader "Portfolio/BrickPlastic"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (0.8, 0.8, 0.8, 1)
        _BaseMap("Base Map", 2D) = "white" {}
        _MapSaturation("Base Map Saturation", Range(0, 1.5)) = 1
        _Gradient("Vertical Gradient (uv.y)", Range(0, 0.6)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 0.45
        _Metallic("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        _RimColor("Rim Color", Color) = (1, 1, 1, 1)
        _RimPower("Rim Power", Range(0.5, 8)) = 3
        _RimStrength("Rim Strength", Range(0, 1)) = 0.12
        [HDR] _HighlightColor("Highlight Color", Color) = (1, 0.78, 0.45, 1)
        _Highlight("Highlight", Range(0, 1)) = 0
        _Surface("Surface (0 uni, 1 parquet, 2 bois, 3 tissu, 4 mur, 5 mousse acoustique)", Float) = 0
        _SurfaceStrength("Surface Strength", Range(0, 2)) = 1
        // Meubles du paquet : les teintes bois du nuancier (orangés, bruns) reçoivent le veinage et un vernis satiné.
        _WoodFromMap("Wood From Base Map", Range(0, 1)) = 0
        _WoodSmoothness("Wood Smoothness", Range(0, 1)) = 0.42
        // Vernis (parquet, bois laqué) : seconde couche de reflets nets par-dessus la matière.
        [Toggle(_CLEARCOAT)] _ClearCoatOn("Clear Coat", Float) = 0
        _ClearCoatMask("Clear Coat Mask", Range(0, 1)) = 0
        _ClearCoatSmoothness("Clear Coat Smoothness", Range(0, 1)) = 0.9
        // Lumière qui traverse les matières fines (rideaux, abat-jour) quand elles sont à contre-jour.
        _Transmission("Transmission", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _RimColor;
            half4 _HighlightColor;
            half _Smoothness;
            half _Metallic;
            half _RimPower;
            half _RimStrength;
            half _Highlight;
            half _Surface;
            half _SurfaceStrength;
            half _MapSaturation;
            half _Gradient;
            half _ClearCoatMask;
            half _ClearCoatSmoothness;
            half _Transmission;
            half _WoodFromMap;
            half _WoodSmoothness;
        CBUFFER_END

        // Image de couleurs facultative (modèles importés avec leur nuancier) ; blanche par défaut.
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma shader_feature_local_fragment _CLEARCOAT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float3 patternPos : TEXCOORD3;
                half3 normalOS : TEXCOORD4;
                float2 uv : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            // Efface un détail quand il devient plus fin qu'un pixel (évite le scintillement de loin).
            float Fine(float coordinate)
            {
                return saturate(1.0 - fwidth(coordinate) * 1.4);
            }

            // uv en mètres sur la face. Renvoie la teinte, le relief (en mètres), la brillance de la matière
            // et l'occlusion des creux (joints, trame) où la lumière ambiante et les reflets pénètrent mal.
            void SurfacePattern(float2 uv, half kind, out half tint, out float height, out half gloss, out half cavity)
            {
                tint = 1.0;
                height = 0.0;
                cavity = 1.0;
                // Usure : la brillance varie doucement d'un endroit à l'autre, comme sur un objet manipulé.
                gloss = 0.9 + 0.2 * Noise(uv * 2.3 + 17.0);

                if (kind < 0.5) return;

                if (kind < 1.5)
                {
                    // Parquet de chêne : lames de 19 cm sur 1,2 m, décalées d'un rang à l'autre, chants biseautés.
                    const float plankWidth = 0.19, plankLength = 1.2;
                    float row = floor(uv.y / plankWidth);
                    float2 q = float2(uv.x + Hash21(float2(row, 3.1)) * 1.7, uv.y);
                    float plank = floor(q.x / plankLength);
                    float id = Hash21(float2(plank, row)), id2 = Hash21(float2(row, plank + 9.7));
                    float2 f = float2(frac(q.x / plankLength) * plankLength, frac(q.y / plankWidth) * plankWidth);
                    float edge = min(min(f.x, plankLength - f.x), min(f.y, plankWidth - f.y));
                    // Biseau élargi à la taille d'un pixel et adouci d'autant : pas de pointillés de loin.
                    float pixel = max(fwidth(uv.x), fwidth(uv.y));
                    float bevel = max(0.006, pixel * 1.6);
                    float jointDepth = saturate(0.006 / bevel);
                    float joint = lerp(1.0, smoothstep(0.0, bevel, edge), jointDepth);
                    // Dosse : cernes de croissance en arcs, déformés le long de la lame.
                    float across = f.y - plankWidth * 0.5;
                    float warp = Noise(float2(q.x * 0.9 + id * 31.0, id2 * 7.0)) * 0.1
                                 + Noise(float2(q.x * 3.1, across * 8.0 + id * 5.0)) * 0.02;
                    float rings = frac(abs(across + warp * 0.6) * (38.0 + id2 * 20.0) + id * 3.0);
                    float late = smoothstep(0.45, 0.9, rings) * Fine(across * 160.0);
                    float fibre = Noise(float2(q.x * 6.0, q.y * 220.0 + id * 7.0)) * Fine(q.y * 220.0);
                    float cloud = Noise(q * float2(0.8, 4.0) + id * 11.0);
                    tint = (0.82 + 0.3 * id) * (0.93 + 0.1 * cloud) * (1.0 - 0.17 * late) * (0.95 + 0.08 * fibre)
                           * lerp(0.5, 1.0, joint);
                    // Chaque lame à sa hauteur, à peine : la lumière rasante et les reflets accrochent les biseaux.
                    height = joint * (0.003 + id2 * 0.0005) + late * 0.00025 + fibre * 0.0002;
                    gloss *= lerp(0.45, 1.0, joint) * (0.85 + 0.2 * fibre) * (1.0 - 0.15 * late);
                    cavity = lerp(0.38, 1.0, lerp(1.0, joint, jointDepth));
                }
                else if (kind < 2.5)
                {
                    // Bois des meubles : cernes ondulés étirés dans la longueur, fibres et pores fins.
                    float warp = Noise(float2(uv.x * 0.7, uv.y * 2.0)) * 0.35 + Noise(float2(uv.x * 2.2, uv.y * 6.0)) * 0.08;
                    float rings = frac((uv.y + warp * 0.12) * 32.0);
                    float late = smoothstep(0.5, 0.92, rings) * Fine(uv.y * 128.0);
                    float fibre = Noise(float2(uv.x * 10.0, uv.y * 170.0)) * Fine(uv.y * 170.0);
                    tint = (0.92 + 0.1 * Noise(uv * 1.3)) * (1.0 - 0.18 * late) * (0.95 + 0.08 * fibre);
                    height = late * 0.0004 + fibre * 0.0003;
                    gloss *= (0.85 + 0.25 * fibre) * (1.0 - 0.2 * late);
                }
                else if (kind < 3.5)
                {
                    // Tissu : trame croisée et légères variations de teinte.
                    float2 w = uv * 70.0;
                    float weave = sin(w.x * 6.2832) * sin(w.y * 6.2832) * Fine(w.x) * Fine(w.y);
                    float cloud = Noise(uv * 5.0) * 0.65 + Noise(uv * 17.0) * 0.35;
                    tint = 0.94 + 0.1 * cloud + 0.05 * weave;
                    height = weave * 0.0007 + cloud * 0.0006;
                    gloss *= 0.75;
                    cavity = 0.9 + 0.1 * saturate(weave * 0.5 + 0.5);
                }
                else if (kind < 4.5)
                {
                    // Enduit mural : nuances de rouleau, grain de plâtre en relief et quelques coups de taloche.
                    float cloud = Noise(uv * 1.1) * 0.6 + Noise(uv * 3.7) * 0.4;
                    float grain = (Noise(uv * 120.0) - 0.5) * Fine(uv.x * 120.0);
                    float trowel = Noise(float2(uv.x * 6.0 + uv.y * 2.0, uv.y * 9.0));
                    tint = 0.93 + 0.11 * cloud + 0.05 * grain + 0.04 * (trowel - 0.5);
                    height = grain * 0.0012 + trowel * 0.0008;
                    gloss *= 0.8 + 0.3 * cloud;
                }
                else if (kind > 5.5 && kind < 6.5)
                {
                    // Plastique ABS des briques : brillant, avec des traces de doigts qui troublent les reflets
                    // et une teinte à peine inégale d'une pièce à l'autre.
                    float smudge = Noise(uv * 18.0) * 0.6 + Noise(uv * 55.0) * 0.4 * Fine(uv.x * 55.0);
                    tint = 0.985 + 0.03 * Noise(uv * 7.0);
                    gloss *= 0.8 + 0.32 * smudge;
                }
                else if (kind > 6.5)
                {
                    // Tapis : poils serrés en touffes, nuances de laine et léger foulage là où l'on marche.
                    float2 w = uv * 160.0;
                    float tuft = Noise(w) * Fine(w.x) + Noise(w * 2.3 + 5.0) * 0.5 * Fine(w.x * 2.3);
                    float cloud = Noise(uv * 3.0) * 0.6 + Noise(uv * 11.0) * 0.4;
                    tint = 0.88 + 0.14 * cloud + 0.07 * (tuft - 0.6);
                    height = tuft * 0.0012 + cloud * 0.0005;
                    gloss *= 0.5;
                    cavity = 0.78 + 0.22 * saturate(tuft);
                }
                else
                {
                    // Mousse acoustique : pyramides de 12 cm, chaque face éclairée selon son orientation.
                    const float tile = 0.12;
                    float2 f = frac(uv / tile) - 0.5;
                    float pyramid = 1.0 - 2.0 * max(abs(f.x), abs(f.y));
                    // Faces haute et droite plus claires, basse et gauche plus sombres : relief sans géométrie.
                    float facing = abs(f.x) > abs(f.y) ? (f.x > 0.0 ? 1.08 : 0.82) : (f.y > 0.0 ? 1.15 : 0.72);
                    tint = lerp(1.0, facing, Fine(uv.x / tile * 8.0)) * (0.9 + 0.1 * pyramid);
                    height = pyramid * 0.004;
                    gloss *= 0.4;
                    cavity = 0.6 + 0.4 * pyramid;
                }

                tint = lerp(1.0, tint, _SurfaceStrength);
                gloss = lerp(1.0, gloss, _SurfaceStrength);
                cavity = lerp(1.0, cavity, saturate(_SurfaceStrength));
                height *= _SurfaceStrength;
            }

            // Lumière reçue par l'autre face d'une matière fine : diffusée à travers, surtout dans l'axe du regard.
            half3 Transmitted(InputData inputData, Light light)
            {
                half back = saturate(-dot(inputData.normalWS, light.direction));
                half forward = pow(saturate(dot(inputData.viewDirectionWS, -light.direction)), 4.0);
                return light.color * light.distanceAttenuation * light.shadowAttenuation * (back * 0.6 + forward * 0.8);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);

                // Coordonnées de la texture en mètres, attachées à l'objet : elle le suit quand il bouge.
                float3 objectScale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21),
                    length(UNITY_MATRIX_M._m02_m12_m22));
                output.patternPos = input.positionOS.xyz * objectScale;
                output.normalOS = input.normalOS;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalize(input.normalWS);

                // Face dominante de l'objet : on y projette la texture à plat.
                half3 facing = abs(input.normalOS);
                float2 uv = facing.y > max(facing.x, facing.z) ? input.patternPos.xz
                    : (facing.x > facing.z ? input.patternPos.zy : input.patternPos.xy);
                half tint;
                float height;
                half gloss;
                half cavity;
                SurfacePattern(uv, _Surface, tint, height, gloss, cavity);

                // Nuancier du modèle : ses teintes bois (orangé à brun, assez saturées) deviennent du vrai bois veiné.
                half3 rawMap = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half wood = 0;
                if (_WoodFromMap > 0.5)
                {
                    half high = max(rawMap.r, max(rawMap.g, rawMap.b)), low = min(rawMap.r, min(rawMap.g, rawMap.b));
                    half hue = (rawMap.g - rawMap.b) / max(high - low, 1e-4) / 6.0;
                    half saturation = (high - low) / max(high, 1e-4);
                    // Orangés, beiges (bois clair) et bruns sombres (bois foncé) ; les rouges vifs restent peints.
                    half warm = max(smoothstep(0.03, 0.055, hue), 1.0 - smoothstep(0.4, 0.5, high));
                    wood = rawMap.r >= high - 1e-3 ? warm * (1.0 - smoothstep(0.12, 0.14, hue)) : 0;
                    wood *= smoothstep(0.1, 0.22, saturation) * smoothstep(0.1, 0.2, high);
                    if (wood > 0.001)
                    {
                        half woodTint, woodGloss, woodCavity;
                        float woodHeight;
                        SurfacePattern(uv, 2, woodTint, woodHeight, woodGloss, woodCavity);
                        tint = lerp(tint, woodTint, wood);
                        height = lerp(height, woodHeight, wood);
                        gloss = lerp(gloss, woodGloss, wood);
                        cavity = lerp(cavity, woodCavity, wood);
                    }
                }

                // Relief : la normale s'incline selon la pente de la hauteur (dérivées écran).
                float3 dpx = ddx(input.positionWS), dpy = ddy(input.positionWS);
                float3 r1 = cross(dpy, inputData.normalWS), r2 = cross(inputData.normalWS, dpx);
                float det = dot(dpx, r1);
                // Pente bornée : aux arêtes, la projection change de face et la hauteur saute.
                float slopeX = clamp(ddx(height), -0.6 * length(dpx), 0.6 * length(dpx));
                float slopeY = clamp(ddy(height), -0.6 * length(dpy), 0.6 * length(dpy));
                float3 gradient = sign(det) * (slopeX * r1 + slopeY * r2);
                inputData.normalWS = normalize(abs(det) * inputData.normalWS - gradient);

                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                half fresnel = pow(1.0 - saturate(dot(inputData.normalWS, inputData.viewDirectionWS)), _RimPower);
                half pulse = 0.6 + 0.4 * sin(_Time.y * 3.2);

                SurfaceData surface = (SurfaceData)0;
                // Nuancier du modèle, plus ou moins saturé pour s'accorder à l'ambiance de la chambre.
                half3 map = rawMap;
                map = lerp(dot(map, half3(0.299, 0.587, 0.114)).xxx, map, _MapSaturation);
                // Dégradé peint des objets fabriqués par code (uv.y = hauteur relative) : plus sombre en bas,
                // plus clair en haut, comme le nuancier des modèles ithappy.
                half shade = lerp(1.0 - _Gradient, 1.0 + _Gradient * 0.35, saturate(input.uv.y));
                surface.albedo = _BaseColor.rgb * tint * map * shade;
                surface.metallic = _Metallic;
                surface.specular = half3(0, 0, 0);
                surface.smoothness = saturate(lerp(_Smoothness, _WoodSmoothness, wood) * gloss);
                surface.occlusion = cavity;
                surface.alpha = 1;
            #if defined(_CLEARCOAT)
                // Le vernis s'use avec la matière : moins de reflets dans les joints et les zones mates.
                surface.clearCoatMask = _ClearCoatMask * saturate(gloss);
                surface.clearCoatSmoothness = _ClearCoatSmoothness;
            #endif
                // Mise en avant : l'objet présenté s'éclaire franchement, surtout sur ses bords.
                surface.emission = _EmissionColor.rgb
                    + _HighlightColor.rgb * _Highlight * pulse * (0.16 + fresnel * 1.4);

                half4 color = UniversalFragmentPBR(inputData, surface);

                Light mainLight = GetMainLight(inputData.shadowCoord);
                if (_Transmission > 0.001)
                {
                    // Ombres lues derrière l'épaisseur de la matière : sa propre face ne doit pas la masquer.
                    float3 behind = inputData.positionWS - inputData.normalWS * 0.1;
                    half3 through = Transmitted(inputData, GetMainLight(TransformWorldToShadowCoord(behind)));
                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        through += Transmitted(inputData, GetAdditionalLight(lightIndex, behind, inputData.shadowMask));
                    LIGHT_LOOP_END
                #endif
                    color.rgb += through * surface.albedo * _Transmission;
                }

                // Reflet du tissu (velours) : un voile sur les bords, à proportion de la lumière qui touche la face.
                half wrap = saturate(dot(inputData.normalWS, mainLight.direction) * 0.5 + 0.5);
                half3 rimLight = inputData.bakedGI + mainLight.color * mainLight.shadowAttenuation * wrap;
                color.rgb += _RimColor.rgb * lerp(1.0, surface.albedo, 0.5) * rimLight * fresnel * _RimStrength * cavity;

                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
