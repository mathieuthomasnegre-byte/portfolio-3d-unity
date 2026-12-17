// Écrans entièrement procéduraux (aucune texture) : cours de marché, jeu, code, tableau de bord, appli mobile.
// _Power anime l'allumage de l'écran de 0 à 1.
Shader "Portfolio/Screen"
{
    Properties
    {
        [Enum(Chart,0,Game,1,Code,2,Dashboard,3,App,4)] _Mode("Mode", Float) = 0
        _Power("Power", Range(0, 1)) = 1
        _BgColor("Background", Color) = (0.05, 0.06, 0.08, 1)
        _ColorA("Color A", Color) = (0.5, 0.8, 0.75, 1)
        _ColorB("Color B", Color) = (0.85, 0.7, 0.45, 1)
        _Intensity("Intensity", Range(0, 4)) = 1.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Screen"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BgColor;
                half4 _ColorA;
                half4 _ColorB;
                half _Mode;
                half _Power;
                half _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Proportions de la dalle (largeur / hauteur) et taille d'un pixel écran en hauteur de dalle.
            // Fixées une fois en tête du fragment : les tracés en dépendent pour rester nets sans scintiller.
            static float gAspect;
            static float gAA;

            // Indentation des 22 lignes de code visibles (-1 : ligne vide, 10+ : commentaire).
            static const float kIndent[22] = { 0, 1, 1, 2, 3, 3, 2, 1, -1, 10, 0, 1, 1, 2, 2, 3, 2, 1, 1, -1, 0, 1 };
            // Arborescence de l'explorateur de fichiers.
            static const float kTree[12] = { 0, 1, 1, 2, 2, 2, 1, 1, 1, 0, 1, 1 };

            float hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            float vnoise(float x)
            {
                float i = floor(x);
                float f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(hash11(i), hash11(i + 1.0), f);
            }

            float sdBox(float2 p, float2 b, float r)
            {
                r = min(r, min(b.x, b.y));
                float2 q = abs(p) - b + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            float sdSegment(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h);
            }

            // Cœur (pointe en bas à l'origine, hauteur ~1).
            float sdHeart(float2 p)
            {
                p.x = abs(p.x);
                if (p.y + p.x > 1.0) return length(p - float2(0.25, 0.75)) - 0.3535534;
                float2 a = p - float2(0.0, 1.0);
                float2 b = p - 0.5 * max(p.x + p.y, 0.0);
                return sqrt(min(dot(a, a), dot(b, b))) * sign(p.x - p.y);
            }

            // Couverture anti-crénelée d'une distance signée (en hauteur de dalle).
            float cover(float d) { return saturate(0.5 - d / gAA); }

            // Rectangle arrondi : centre et demi-taille en uv, rayon en hauteur de dalle.
            float rect(float2 uv, float2 c, float2 hs, float r)
            {
                float2 k = float2(gAspect, 1.0);
                return cover(sdBox((uv - c) * k, hs * k, r));
            }

            float disc(float2 uv, float2 c, float radius)
            {
                return cover(length((uv - c) * float2(gAspect, 1.0)) - radius);
            }

            // Trait fin : élargi à un pixel minimum et atténué d'autant, plutôt que de scintiller.
            float stroke(float d, float hw)
            {
                float w = max(hw, gAA * 0.5);
                return saturate((w - abs(d)) / gAA + 0.5) * (hw / w);
            }

            // Pointillés le long de x (n tirets par uv) ; tendent vers un gris moyen au loin.
            float dashes(float x, float n)
            {
                float d = (0.25 - abs(frac(x * n) - 0.5)) * gAspect / n;
                return saturate(0.5 + d / gAA);
            }

            // Afficheur 7 segments : chiffres codés en bits (a b c d e f g).
            float segBit(float bits, float s) { return fmod(floor(bits / exp2(s)), 2.0); }

            float digitCode(float d)
            {
                return d < 0.5 ? 63.0 : (d < 1.5 ? 6.0 : (d < 2.5 ? 91.0 : (d < 3.5 ? 79.0 : (d < 4.5 ? 102.0 :
                      (d < 5.5 ? 109.0 : (d < 6.5 ? 125.0 : (d < 7.5 ? 7.0 : (d < 8.5 ? 127.0 : 111.0))))))));
            }

            // Distance au chiffre dans un repère de hauteur 1 centré.
            float segDist(float2 q, float bits)
            {
                float2 h = float2(0.17, 0.045);
                float2 v = float2(0.045, 0.17);
                float d = 10.0;
                d = min(d, sdBox(q - float2(0.0, 0.42), h, 0.04) + (1.0 - segBit(bits, 0.0)) * 10.0);
                d = min(d, sdBox(q - float2(0.21, 0.21), v, 0.04) + (1.0 - segBit(bits, 1.0)) * 10.0);
                d = min(d, sdBox(q - float2(0.21, -0.21), v, 0.04) + (1.0 - segBit(bits, 2.0)) * 10.0);
                d = min(d, sdBox(q - float2(0.0, -0.42), h, 0.04) + (1.0 - segBit(bits, 3.0)) * 10.0);
                d = min(d, sdBox(q - float2(-0.21, -0.21), v, 0.04) + (1.0 - segBit(bits, 4.0)) * 10.0);
                d = min(d, sdBox(q - float2(-0.21, 0.21), v, 0.04) + (1.0 - segBit(bits, 5.0)) * 10.0);
                d = min(d, sdBox(q, h, 0.04) + (1.0 - segBit(bits, 6.0)) * 10.0);
                return d;
            }

            // Nombre à n chiffres façon compteur : pos = coin bas-gauche (uv), h = hauteur des chiffres.
            // Quand la partie entière change, le chiffre roule vers le haut au lieu de sauter.
            float number(float2 uv, float2 pos, float h, float n, float value)
            {
                float2 p = float2((uv.x - pos.x) * gAspect, uv.y - pos.y) / h;
                float pitch = 0.68;
                float slot = floor(p.x / pitch);
                if (slot < 0.0 || slot > n - 1.0 || p.y < -0.05 || p.y > 1.05) return 0.0;

                float pk = floor(pow(10.0, n - 1.0 - slot) + 0.5);
                float digit = fmod(floor(value / pk), 10.0);
                float roll = smoothstep(0.7, 1.0, frac(value)) * step(pk - 1.5, fmod(floor(value), pk));
                float2 q = float2(p.x - (slot + 0.5) * pitch, p.y - 0.5);
                q.x -= q.y * 0.1;
                float d = segDist(q - float2(0.0, roll), digitCode(digit));
                if (roll > 0.0) d = min(d, segDist(q - float2(0.0, roll - 1.0), digitCode(fmod(digit + 1.0, 10.0))));
                d = max(d, abs(q.y) - 0.5);
                return cover(d * h);
            }

            // Rangée de « mots » arrondis entre x0 et x1 (uv), centrée en yc, demi-hauteur h.
            // density = mots par unité d'uv ; id = indice du mot touché (pour la coloration).
            float words(float2 uv, float x0, float x1, float yc, float h, float density, float seed, out float id)
            {
                float wp = (uv.x - x0) * density;
                id = floor(wp);
                float len = 0.4 + 0.45 * hash11(id * 1.37 + seed * 7.13);
                float cellW = gAspect / density;
                float2 p = float2((frac(wp) - len * 0.5) * cellW, uv.y - yc);
                float d = sdBox(p, float2(len * 0.5 * cellW, h), h);
                return cover(d) * step(0.0, id) * step(x0 + (id + len) / density, x1);
            }

            // ---------- 0 : graphique de marché en chandeliers ----------

            // Cours fictif normalisé (0..1) de la bougie g.
            float series(float g)
            {
                return 0.5 + 0.62 * (vnoise(g * 0.085) - 0.5) + 0.3 * (vnoise(g * 0.27 + 7.0) - 0.5) + 0.1 * (hash11(g * 1.3) - 0.5);
            }

            // Moyenne mobile : même tendance, lissée et en retard de quelques bougies.
            float average(float g)
            {
                return 0.5 + 0.62 * (vnoise((g - 4.0) * 0.085) - 0.5) + 0.12 * (vnoise((g - 4.0) * 0.27 + 7.0) - 0.5);
            }

            // Cours normalisé -> hauteur dans la zone de tracé (0.27 à 0.85).
            float mapY(float v) { return 0.27 + (0.08 + 0.84 * v) * 0.58; }

            half3 chart(float2 uv, float t)
            {
                half3 ink = half3(0.7, 0.72, 0.76);
                half3 up = _ColorA.rgb;
                half3 down = half3(0.62, 0.17, 0.14);
                half3 col = _BgColor.rgb;

                float px0 = 0.03, px1 = 0.87, py0 = 0.27, py1 = 0.85, vy0 = 0.075, vy1 = 0.21;
                float ph = py1 - py0;
                float inX = step(px0, uv.x) * step(uv.x, px1);
                float inPlot = inX * step(py0, uv.y) * step(uv.y, py1);
                float inVol = inX * step(vy0, uv.y) * step(uv.y, vy1);

                // Bougies : 48 visibles, une nouvelle toutes les 6 s ; la dernière se forme en direct.
                float cw = (px1 - px0) / 48.0;
                float fx = (uv.x - px0) / cw;
                float i = clamp(floor(fx), 0.0, 47.0);
                float period = 6.0;
                float shift = floor(t / period);
                float live = frac(t / period);
                float wiggle = 0.025 * sin(t * 2.3) * sin(live * 3.14159);
                float g = i + shift;
                float o = series(g - 1.0);
                float c = series(g);
                c = lerp(c, lerp(o, c, live) + wiggle, step(46.5, i));
                float hi = max(o, c) + 0.035 * hash11(g * 3.7 + 1.0);
                float lo = min(o, c) - 0.035 * hash11(g * 5.3 + 2.0);

                float lastOpen = series(shift + 46.0);
                float lastClose = lerp(lastOpen, series(shift + 47.0), live) + wiggle;
                float yLast = mapY(lastClose);
                half3 lastCol = lastClose >= lastOpen ? up : down;
                float priceValue = 64000.0 + lastClose * 900.0;

                // En-tête : symbole, prix qui défile, variation, unités de temps
                col += half3(0.012, 0.014, 0.017) * step(0.9, uv.y);
                col += ink * 0.12 * stroke(uv.y - 0.9, 0.0007);
                col = lerp(col, _ColorB.rgb * 0.9, rect(uv, float2(0.06, 0.95), float2(0.034, 0.019), 0.012));
                col = lerp(col, _BgColor.rgb, rect(uv, float2(0.06, 0.95), float2(0.02, 0.0045), 0.0045));
                col = lerp(col, ink * 0.95, number(uv, float2(0.11, 0.93), 0.04, 5.0, priceValue));
                col = lerp(col, lerp(_BgColor.rgb, lastCol, 0.3), rect(uv, float2(0.235, 0.95), float2(0.03, 0.016), 0.016));
                col = lerp(col, lastCol, rect(uv, float2(0.235, 0.95), float2(0.016, 0.0045), 0.0045));
                float tk = clamp(floor((uv.x - 0.595) / 0.05), 0.0, 4.0);
                float tx = 0.62 + tk * 0.05;
                float tabOn = step(abs(tk - 2.0), 0.1);
                col = lerp(col, _BgColor.rgb + ink * 0.05, rect(uv, float2(tx, 0.95), float2(0.019, 0.013), 0.006) * tabOn);
                col = lerp(col, ink * (0.3 + 0.5 * tabOn), rect(uv, float2(tx, 0.95), float2(0.009, 0.0035), 0.0035));
                col = lerp(col, _ColorA.rgb * (0.6 + 0.4 * sin(t * 3.0)), disc(uv, float2(0.97, 0.95), 0.007));

                // Grille fine du tracé et des volumes
                float gy = (frac((uv.y - py0) / ph * 6.0 + 0.5) - 0.5) * ph / 6.0;
                float gx = (frac((uv.x - px0) / (cw * 8.0) + 0.5) - 0.5) * cw * 8.0 * gAspect;
                col += ink * 0.06 * stroke(gy, 0.0005) * inPlot;
                col += ink * 0.06 * stroke(gx, 0.0005) * inX * step(vy0, uv.y) * step(uv.y, py1);
                col += ink * 0.1 * stroke(uv.y - 0.24, 0.0005) * inX;

                // Chandeliers : corps arrondi et mèche
                float yo = mapY(o);
                float yc = mapY(c);
                float yh = mapY(hi);
                float yl = mapY(lo);
                float cx = (frac(fx) - 0.5) * cw * gAspect;
                float bodyW = cw * gAspect * 0.3;
                float body = cover(sdBox(float2(cx, uv.y - (yo + yc) * 0.5), float2(bodyW, max(abs(yc - yo) * 0.5, 0.0012)), 0.0008));
                float wick = stroke(cx, 0.0007) * cover(abs(uv.y - (yh + yl) * 0.5) - (yh - yl) * 0.5);
                half3 candleCol = c >= o ? up : down;
                col = lerp(col, candleCol * 0.9, max(body, wick) * inPlot);

                // Volumes, de la couleur de leur bougie
                float vh = max(saturate((0.2 + 0.5 * hash11(g * 2.1 + 5.0)) * (0.5 + 8.0 * abs(c - o))) * (vy1 - vy0) * 0.5, 0.001);
                float vBar = cover(sdBox(float2(cx, uv.y - (vy0 + vh)), float2(bodyW, vh), 0.0005));
                col = lerp(col, candleCol * 0.5, vBar * inVol * 0.8);

                // Moyenne mobile (trait d'épaisseur constante grâce à la pente)
                float xg = fx - 0.5 + shift;
                float ma = mapY(average(xg));
                float slope = (mapY(average(xg + 0.5)) - mapY(average(xg - 0.5))) / (cw * gAspect);
                col = lerp(col, _ColorB.rgb, stroke((uv.y - ma) / sqrt(1.0 + slope * slope), 0.0016) * inPlot * 0.9);

                // Dernier prix : ligne pointillée et étiquette sur l'axe
                col = lerp(col, lastCol, stroke(uv.y - yLast, 0.0006) * dashes(uv.x, 110.0) * inPlot * 0.7);
                float k = floor((uv.y - py0) / ph * 6.0 + 0.5);
                float yk = py0 + k / 6.0 * ph;
                float label = rect(uv, float2(0.925, yk), float2(0.026, 0.0065), 0.0065) * step(-0.5, k) * step(k, 6.5);
                col = lerp(col, ink * 0.4, label * 0.7);
                col = lerp(col, lastCol * 0.85, rect(uv, float2(0.917, yLast), float2(0.034, 0.017), 0.004));
                col = lerp(col, _BgColor.rgb, number(uv, float2(0.896, yLast - 0.0105), 0.021, 5.0, priceValue));

                // Axe des temps
                float m = floor((uv.x - px0) / (cw * 8.0) + 0.5);
                float xm = px0 + m * cw * 8.0;
                col = lerp(col, ink * 0.4, rect(uv, float2(xm, 0.038), float2(0.018, 0.006), 0.006) * step(0.5, m) * step(m, 5.5) * 0.7);
                return col;
            }

            // ---------- 1 : jeu de plateforme ----------

            half3 game(float2 uv, float t)
            {
                float2 p = float2(uv.x * gAspect, uv.y);
                float s = t * 0.18;
                half3 dark = _BgColor.rgb;
                half3 grass = lerp(_ColorA.rgb, half3(0.16, 0.42, 0.14), 0.6);

                // Ciel de fin de journée et soleil
                half3 col = lerp(_ColorB.rgb * 0.5, _ColorA.rgb * 0.22 + dark, smoothstep(0.3, 0.95, uv.y));
                float sd = length(p - float2(1.3, 0.58));
                col += _ColorB.rgb * 0.18 * saturate(1.0 - sd * 3.0);
                col = lerp(col, _ColorB.rgb * 0.95 + 0.04, cover(sd - 0.085));

                // Nuages
                float cxw = p.x + s * 0.3;
                float ci = floor(cxw / 1.1);
                float2 cq = float2(frac(cxw / 1.1) * 1.1 - 0.55, uv.y - (0.76 + 0.1 * hash11(ci)));
                float cloud = min(sdBox(cq, float2(0.12, 0.022), 0.022), length(cq - float2(-0.03, 0.022)) - 0.038);
                col = lerp(col, _ColorA.rgb * 0.55 + 0.1, cover(cloud) * 0.85);

                // Collines en parallaxe
                float xf = p.x + s * 0.25;
                float hf = 0.42 + 0.05 * sin(xf * 3.1) + 0.025 * sin(xf * 7.7 + 1.3);
                col = lerp(col, lerp(dark, _ColorA.rgb, 0.42), cover(uv.y - hf));
                float xn = p.x + s * 0.5;
                float hn = 0.31 + 0.045 * sin(xn * 4.3 + 2.0) + 0.02 * sin(xn * 11.0);
                col = lerp(col, lerp(dark, _ColorA.rgb, 0.2), cover(uv.y - hn));

                // Plateformes et pièces qui tournent
                float gy = 0.17;
                float xw = p.x + s;
                float pi = floor(xw / 1.05);
                float lx = frac(xw / 1.05) * 1.05 - 0.6;
                float py = 0.34 + 0.12 * hash11(pi * 3.3);
                float plat = cover(sdBox(float2(lx, uv.y - py), float2(0.13, 0.018), 0.008));
                col = lerp(col, _ColorB.rgb * 0.42, plat);
                col = lerp(col, grass, plat * cover(py + 0.004 - uv.y));
                float spin = max(abs(cos(t * 2.6 + pi)), 0.2);
                float2 coin = float2(lx / spin, uv.y - (py + 0.075 + 0.012 * sin(t * 3.0 + pi)));
                col = lerp(col, _ColorB.rgb * 1.05 + 0.03, cover((length(coin) - 0.022) * spin));

                // Sol en briques, herbe sur le dessus
                float row = floor((gy - uv.y) / 0.045);
                float2 bq = float2((frac(xw / 0.09 + row * 0.5) - 0.5) * 0.09, (frac((gy - uv.y) / 0.045) - 0.5) * 0.045);
                float brick = cover(sdBox(bq, float2(0.041, 0.0185), 0.006));
                half3 ground = lerp(dark * 1.5, _ColorB.rgb * (0.3 + 0.08 * hash11(floor(xw / 0.09 + row * 0.5) + row * 7.0)), brick);
                col = lerp(col, ground, cover(uv.y - gy));
                col = lerp(col, grass, cover(abs(uv.y - (gy - 0.002)) - 0.008));

                // Ombre puis héros qui saute (écrasé à l'atterrissage)
                float phase = frac(t * 0.5);
                float jump = 0.96 * phase * (1.0 - phase);
                float squash = 1.0 + 0.18 * smoothstep(0.06, 0.0, min(phase, 1.0 - phase));
                float shadow = saturate(1.0 - length((p - float2(0.55, gy + 0.002)) / float2(0.05 * (1.0 - jump * 2.0), 0.008)));
                col *= 1.0 - 0.4 * shadow;

                // Petit ennemi gélatineux qui avance
                float ex = gAspect * (1.15 - frac(t * 0.06) * 1.4);
                float2 eq = p - float2(ex, gy);
                eq.y *= 1.0 + 0.1 * sin(t * 8.0);
                float slime = max(length(eq * float2(1.0, 1.25)) - 0.04, -eq.y);
                col = lerp(col, lerp(_ColorB.rgb, half3(0.6, 0.12, 0.15), 0.5), cover(slime));
                col = lerp(col, dark, cover(length(float2(abs(eq.x + 0.008) - 0.01, eq.y - 0.025)) - 0.005));

                float2 hs = float2(0.034 * squash, 0.034 / squash);
                float2 hq = p - float2(0.55, gy + hs.y + jump);
                float hero = cover(sdBox(hq, hs, 0.014));
                col = lerp(col, lerp(_ColorA.rgb, half3(0.9, 0.9, 0.95), 0.35), hero);
                col = lerp(col, _ColorB.rgb, hero * cover(abs(hq.y + 0.01) - 0.005));
                col = lerp(col, dark, cover(length(float2(abs(hq.x - 0.01) - 0.011, hq.y - 0.008)) - 0.0055));

                // Interface : vies, progression du niveau, compteur de pièces
                float hk = clamp(floor((p.x - 0.035) / 0.065), 0.0, 2.0);
                float heart = sdHeart((p - float2(0.065 + hk * 0.065, 0.895)) / 0.042) * 0.042;
                half3 red = half3(0.7, 0.13, 0.16);
                col = lerp(col, red, hk < 1.5 ? cover(heart) : stroke(heart, 0.002));
                float prog = frac(t / 45.0);
                col = lerp(col, dark, 0.7 * rect(uv, float2(0.5, 0.94), float2(0.14, 0.005), 0.005));
                col = lerp(col, _ColorA.rgb, rect(uv, float2(0.36 + 0.14 * prog, 0.94), float2(0.14 * prog + 0.001, 0.005), 0.005));
                col = lerp(col, _ColorB.rgb, disc(uv, float2(0.36 + 0.28 * prog, 0.94), 0.011));
                col = lerp(col, _ColorB.rgb, disc(uv, float2(0.875, 0.925), 0.016));
                col = lerp(col, half3(0.85, 0.85, 0.88), number(uv, float2(0.895, 0.905), 0.04, 3.0, 120.0 + t * 0.4));
                return col;
            }

            // ---------- 2 : éditeur de code ----------

            half3 code(float2 uv, float t)
            {
                half3 ink = half3(0.62, 0.64, 0.68);
                half3 bg = _BgColor.rgb;
                half3 col = bg;
                float id;

                // Barre d'activité et explorateur de fichiers
                if (uv.x < 0.19 && uv.y < 0.93)
                {
                    col = bg * 0.7;
                    if (uv.x < 0.028)
                    {
                        col = bg * 0.45;
                        float ak = clamp(floor((0.91 - uv.y) / 0.06), 0.0, 3.0);
                        col = lerp(col, ink * (ak < 0.5 ? 0.7 : 0.3), rect(uv, float2(0.014, 0.88 - ak * 0.06), float2(0.008, 0.0138), 0.004));
                    }
                    else
                    {
                        col = lerp(col, ink * 0.35, rect(uv, float2(0.07, 0.905), float2(0.035, 0.0045), 0.0045));
                        float er = floor((0.875 - uv.y) / 0.036);
                        if (er >= 0.0 && er < 12.0)
                        {
                            float ey = 0.875 - (er + 0.5) * 0.036;
                            float sel = step(abs(er - 4.0), 0.1);
                            col = lerp(col, bg + half3(0.012, 0.016, 0.022), sel * rect(uv, float2(0.109, ey), float2(0.079, 0.016), 0.003));
                            float ix = 0.045 + kTree[(int)er] * 0.014;
                            float folder = max(max(step(abs(er), 0.1), step(abs(er - 2.0), 0.1)), step(abs(er - 9.0), 0.1));
                            half3 icon = folder > 0.5 ? _ColorA.rgb * 0.8 : (hash11(er * 4.7) < 0.5 ? _ColorB.rgb : half3(0.33, 0.52, 0.22));
                            col = lerp(col, icon, rect(uv, float2(ix, ey), float2(0.0045, 0.0075), 0.002));
                            col = lerp(col, ink * (0.45 + 0.35 * sel), words(uv, ix + 0.01, min(ix + 0.11, 0.18), ey, 0.005, 22.0, er + 40.0, id));
                        }
                    }
                }

                // Barre d'onglets : onglet actif de la couleur de l'éditeur, liseré d'accent
                if (uv.y >= 0.93)
                {
                    col = bg * 0.55;
                    float ti = floor((uv.x - 0.19) / 0.12);
                    float tx = 0.19 + ti * 0.12;
                    float isTab = step(0.0, ti) * step(ti, 2.0) * step(uv.x, tx + 0.117);
                    float active = step(ti, 0.5);
                    col = lerp(col, active > 0.5 ? bg : bg * 0.8 + half3(0.004, 0.004, 0.005), isTab);
                    col = lerp(col, _ColorA.rgb, isTab * active * cover(0.994 - uv.y));
                    half3 tabDot = ti < 0.5 ? _ColorB.rgb : (ti < 1.5 ? _ColorA.rgb : half3(0.33, 0.52, 0.22));
                    col = lerp(col, tabDot, isTab * disc(uv, float2(tx + 0.015, 0.963), 0.0055));
                    col = lerp(col, ink * (0.4 + 0.35 * active), isTab * words(uv, tx + 0.026, tx + 0.1, 0.963, 0.0055, 22.0, ti + 70.0, id));
                    float2 xq = (uv - float2(tx + 0.106, 0.963)) * float2(gAspect, 1.0);
                    float tabClose = stroke(min(abs(xq.x - xq.y), abs(xq.x + xq.y)) * 0.7071, 0.0008) * cover(max(abs(xq.x), abs(xq.y)) - 0.0055);
                    col = lerp(col, ink * 0.5, tabClose * isTab * active);
                }

                // Zone d'édition
                if (uv.x >= 0.19 && uv.y > 0.045 && uv.y < 0.93)
                {
                    float rowH = 0.04;
                    float r = clamp(floor((0.925 - uv.y) / rowH), 0.0, 21.0);
                    float yc = 0.925 - (r + 0.5) * rowH;
                    float ind = kIndent[(int)r];
                    float comment = step(9.5, ind);
                    ind -= comment * 10.0;
                    float blank = step(ind, -0.5);
                    float isCur = step(abs(r - 15.0), 0.1);
                    float inCode = step(uv.x, 0.925);

                    // Ligne courante légèrement surlignée
                    col += half3(0.010, 0.011, 0.013) * isCur * inCode;

                    if (uv.x < 0.25)
                    {
                        // Numéros de ligne
                        col = lerp(col, ink * (isCur > 0.5 ? 0.8 : 0.3), number(uv, float2(0.226, yc - 0.008), 0.016, 2.0, 41.0 + r));
                    }
                    else if (uv.x < 0.93)
                    {
                        float codeX = 0.26;
                        float indentW = 0.022;
                        float x0 = codeX + max(ind, 0.0) * indentW;
                        float x1 = min(x0 + 0.12 + 0.36 * hash11(r * 7.7 + 3.0), 0.9);

                        // Repères d'indentation
                        float gl = (uv.x - codeX) / indentW;
                        float gk = floor(gl);
                        float guide = stroke((gl - gk - 0.15) * indentW * gAspect, 0.0006) * step(0.0, gk) * step(gk + 0.5, ind);
                        col += ink * 0.08 * guide;

                        // Mots colorés : mot-clé en tête, fonctions, chaînes, nombres, identifiants
                        float w = words(uv, x0, x1, yc, 0.0062, 15.0, r + 11.0, id);
                        float kind = hash11(id * 3.1 + r * 17.0);
                        half3 tok = kind < 0.25 ? _ColorB.rgb : (kind < 0.38 ? half3(0.33, 0.52, 0.22) : (kind < 0.46 ? half3(0.65, 0.33, 0.4) : ink));
                        tok = id < 0.5 ? _ColorA.rgb : tok;
                        tok = comment > 0.5 ? half3(0.2, 0.25, 0.21) : tok;

                        // Ligne en cours de frappe : le texte s'arrête au curseur, qui clignote une fois la ligne finie
                        float typing = saturate(frac(t / 8.0) * 1.5);
                        float xCursor = x0 + typing * (x1 - x0);
                        w *= lerp(1.0, cover((uv.x - xCursor) * gAspect), isCur) * (1.0 - blank);
                        col = lerp(col, tok * 0.95, w);
                        float blink = max(step(frac(t * 1.1), 0.55), step(typing, 0.99));
                        col = lerp(col, half3(0.82, 0.83, 0.86), rect(uv, float2(xCursor + 0.003, yc), float2(0.0014, 0.011), 0.0006) * blink * isCur);
                    }
                    else
                    {
                        // Mini-carte du fichier et zone visible
                        float mm = step(0.935, uv.x) * step(uv.x, 0.985) * step(0.06, uv.y) * step(uv.y, 0.92);
                        float mf = (0.92 - uv.y) / 0.011;
                        float mr = floor(mf);
                        float mInd = 0.004 * floor(hash11(mr * 9.3) * 3.0);
                        float mEnd = 0.94 + mInd + 0.04 * hash11(mr * 5.1) * step(0.15, hash11(mr * 2.7));
                        float mline = stroke((frac(mf) - 0.5) * 0.011, 0.002) * cover((0.94 + mInd - uv.x) * gAspect) * cover((uv.x - mEnd) * gAspect);
                        col += half3(0.012, 0.013, 0.016) * mm * step(0.68, uv.y);
                        col = lerp(col, lerp(ink, _ColorA.rgb, step(0.6, hash11(mr * 3.9))) * 0.3, mline * mm);
                    }
                }

                // Barre d'état
                float status = cover(uv.y - 0.045);
                col = lerp(col, _ColorB.rgb * 0.32, status);
                float sw = words(uv, 0.035, 0.32, 0.0225, 0.0045, 22.0, 90.0, id) + words(uv, 0.72, 0.97, 0.0225, 0.0045, 22.0, 91.0, id);
                col = lerp(col, half3(0.7, 0.72, 0.75), saturate(sw) * status);
                return col;
            }

            // ---------- 3 : tableau de bord data ----------

            float curveA(float x, float t) { return 0.11 + 0.42 * (0.25 + 0.45 * x + 0.22 * (vnoise(x * 7.0 + t * 0.12) - 0.5)); }
            float curveB(float x, float t) { return 0.11 + 0.42 * (0.2 + 0.25 * x + 0.15 * (vnoise(x * 5.0 + 13.0 + t * 0.1) - 0.5)); }

            half3 dashboard(float2 uv, float t)
            {
                half3 ink = half3(0.62, 0.64, 0.68);
                half3 bg = _BgColor.rgb;
                half3 card = bg + half3(0.012, 0.014, 0.016);
                half3 down = half3(0.62, 0.17, 0.14);
                float2 k = float2(gAspect, 1.0);
                half3 col = bg;
                float id;

                // Navigation latérale
                float side = cover((uv.x - 0.12) * gAspect);
                col = lerp(col, bg * 0.6, side);
                col = lerp(col, _ColorA.rgb, disc(uv, float2(0.035, 0.93), 0.016));
                col = lerp(col, ink * 0.7, words(uv, 0.06, 0.115, 0.93, 0.006, 25.0, 5.0, id));
                float nk = clamp(floor((0.84 - uv.y) / 0.07), 0.0, 4.0);
                float ny = 0.805 - nk * 0.07;
                float sel = step(abs(nk - 1.0), 0.1);
                float navZone = step(0.49, uv.y) * step(uv.y, 0.84) * step(uv.x, 0.12);
                col = lerp(col, _ColorA.rgb * 0.18 + bg, rect(uv, float2(0.06, ny), float2(0.05, 0.024), 0.01) * sel * navZone);
                col = lerp(col, ink * (0.35 + 0.45 * sel), rect(uv, float2(0.03, ny), float2(0.0078, 0.012), 0.004) * navZone);
                col = lerp(col, ink * (0.3 + 0.4 * sel), words(uv, 0.045, 0.105, ny, 0.005, 28.0, nk + 20.0, id) * navZone);

                // En-tête : titre, date, recherche, avatar
                col = lerp(col, ink * 0.85, words(uv, 0.15, 0.37, 0.935, 0.011, 9.0, 31.0, id));
                col = lerp(col, ink * 0.35, words(uv, 0.15, 0.3, 0.893, 0.005, 20.0, 32.0, id));
                col = lerp(col, ink * 0.3, stroke(sdBox((uv - float2(0.74, 0.93)) * k, float2(0.1, 0.022) * k, 0.022), 0.0008));
                col = lerp(col, ink * 0.4, disc(uv, float2(0.885, 0.93), 0.008));
                col = lerp(col, _ColorB.rgb, disc(uv, float2(0.94, 0.93), 0.022));

                // Cartes KPI : libellé, valeur qui défile, variation, mini-courbe
                if (uv.y > 0.64 && uv.x > 0.14)
                {
                    float ci = clamp(floor((uv.x - 0.145) / 0.28), 0.0, 2.0);
                    float cx = 0.285 + ci * 0.28;
                    float2 cq = (uv - float2(cx, 0.75)) * k;
                    float2 chs = float2(0.125, 0.095) * k;
                    col = lerp(col, card, cover(sdBox(cq, chs, 0.018)));
                    col += ink * 0.05 * stroke(sdBox(cq, chs, 0.018), 0.0007);
                    col = lerp(col, ink * 0.4, words(uv, cx - 0.105, cx + 0.02, 0.815, 0.005, 24.0, ci + 50.0, id));
                    float val = ci < 0.5 ? (8421.0 + t * 0.3) : (ci < 1.5 ? (3907.0 + t * 0.12) : (1264.0 + t * 0.5));
                    col = lerp(col, ink * 0.95, number(uv, float2(cx - 0.105, 0.69), 0.07, 4.0, val));
                    half3 trend = ci > 0.5 && ci < 1.5 ? down : _ColorA.rgb;
                    col = lerp(col, lerp(card, trend, 0.3), rect(uv, float2(cx + 0.08, 0.815), float2(0.03, 0.014), 0.014));
                    col = lerp(col, trend, rect(uv, float2(cx + 0.08, 0.815), float2(0.016, 0.004), 0.004));
                    float sx = (uv.x - cx) * 60.0 + ci * 10.0 + t * 0.3;
                    float sy = 0.695 + 0.04 * vnoise(sx);
                    float inSpark = step(cx + 0.04, uv.x) * step(uv.x, cx + 0.11);
                    col = lerp(col, trend, stroke(uv.y - sy, 0.0014) * inSpark * 0.9);
                }

                if (uv.y < 0.64 && uv.x > 0.14)
                {
                    if (uv.x < 0.56)
                    {
                        // Histogramme d'une distribution, barre mise en avant et courbe ajustée
                        col = lerp(col, card, rect(uv, float2(0.355, 0.34), float2(0.195, 0.28), 0.018));
                        col = lerp(col, ink * 0.6, words(uv, 0.18, 0.35, 0.585, 0.006, 18.0, 60.0, id));
                        float inA = step(0.185, uv.x) * step(uv.x, 0.53) * step(0.11, uv.y) * step(uv.y, 0.53);
                        float gy = (frac((uv.y - 0.11) / 0.42 * 4.0 + 0.5) - 0.5) * 0.105;
                        col += ink * 0.06 * stroke(gy, 0.0005) * inA;
                        float bw = 0.345 / 14.0;
                        float bf = (uv.x - 0.185) / bw;
                        float bi = clamp(floor(bf), 0.0, 13.0);
                        float hgt = 0.92 * exp(-(bi - 6.0) * (bi - 6.0) / 12.96) + 0.1 * hash11(bi * 1.7 + 2.0);
                        hgt *= 0.94 + 0.06 * sin(t * 0.9 + bi * 0.8);
                        float bh = max(hgt * 0.2, 0.002);
                        float bar = cover(sdBox(float2((frac(bf) - 0.5) * bw * gAspect, uv.y - (0.11 + bh)), float2(bw * gAspect * 0.36, bh), 0.003));
                        float hot = step(abs(bi - fmod(floor(t * 0.7), 14.0)), 0.1);
                        col = lerp(col, lerp(_ColorA.rgb * 0.85, _ColorB.rgb, hot), bar * inA);
                        float xb = bf - 0.5;
                        float fit = 0.11 + 0.4 * 0.92 * exp(-(xb - 6.0) * (xb - 6.0) / 12.96);
                        col = lerp(col, _ColorB.rgb, stroke(uv.y - fit, 0.0011) * dashes(uv.x, 160.0) * inA * 0.8);
                        col += ink * 0.15 * stroke(uv.y - 0.11, 0.0008) * step(0.185, uv.x) * step(uv.x, 0.53);
                        float lk = floor((uv.x - 0.185) / (bw * 2.0));
                        col = lerp(col, ink * 0.3, rect(uv, float2(0.185 + (lk + 0.5) * bw * 2.0, 0.085), float2(0.008, 0.004), 0.004) * step(0.0, lk) * step(lk, 6.5));
                    }
                    else
                    {
                        // Courbe d'évolution avec aire dégradée, série comparée en pointillés
                        col = lerp(col, card, rect(uv, float2(0.77, 0.34), float2(0.2, 0.28), 0.018));
                        col = lerp(col, ink * 0.6, words(uv, 0.595, 0.75, 0.585, 0.006, 18.0, 61.0, id));
                        col = lerp(col, _ColorA.rgb, disc(uv, float2(0.85, 0.585), 0.006));
                        col = lerp(col, _ColorB.rgb, disc(uv, float2(0.91, 0.585), 0.006));
                        float inA = step(0.595, uv.x) * step(uv.x, 0.945) * step(0.11, uv.y) * step(uv.y, 0.53);
                        float gy = (frac((uv.y - 0.11) / 0.42 * 4.0 + 0.5) - 0.5) * 0.105;
                        col += ink * 0.06 * stroke(gy, 0.0005) * inA;
                        float lx = (uv.x - 0.595) / 0.35;
                        float c1 = curveA(lx, t);
                        float slope = (curveA(lx + 0.01, t) - curveA(lx - 0.01, t)) / (0.02 * 0.35 * gAspect);
                        float under = cover(uv.y - c1) * inA;
                        col = lerp(col, _ColorA.rgb * 0.5, under * (0.05 + 0.18 * saturate((uv.y - 0.11) / max(c1 - 0.11, 0.001))));
                        float c2 = curveB(lx, t);
                        col = lerp(col, _ColorB.rgb, stroke(uv.y - c2, 0.0012) * dashes(uv.x, 120.0) * inA * 0.9);
                        col = lerp(col, _ColorA.rgb, stroke((uv.y - c1) / sqrt(1.0 + slope * slope), 0.0018) * inA);
                        float2 endP = float2(0.945, curveA(1.0, t));
                        float endD = length((uv - endP) * k);
                        col += _ColorA.rgb * 0.15 * saturate(1.0 - endD / 0.03);
                        col = lerp(col, _ColorA.rgb, cover(endD - 0.007 - 0.002 * sin(t * 3.0)));
                        col += ink * 0.15 * stroke(uv.y - 0.11, 0.0008) * step(0.595, uv.x) * step(uv.x, 0.945);
                        float lk = floor((uv.x - 0.595) / 0.07);
                        col = lerp(col, ink * 0.3, rect(uv, float2(0.595 + (lk + 0.5) * 0.07, 0.085), float2(0.012, 0.004), 0.004) * step(0.0, lk) * step(lk, 4.5));
                    }
                }
                return col;
            }

            // ---------- 4 : appli mobile d'apprentissage du libanais ----------

            half3 app(float2 uv, float t)
            {
                half3 ink = half3(0.66, 0.68, 0.72);
                half3 bg = _BgColor.rgb;
                half3 card = bg + half3(0.014, 0.016, 0.019);
                float2 k = float2(gAspect, 1.0);
                half3 col = bg;
                float id;

                // Barre d'état : heure, réseau, batterie
                col = lerp(col, ink * 0.6, rect(uv, float2(0.14, 0.976), float2(0.06, 0.006), 0.006));
                col = lerp(col, ink * 0.5, disc(uv, float2(0.72, 0.976), 0.004));
                col = lerp(col, ink * 0.5, stroke(sdBox((uv - float2(0.86, 0.976)) * k, float2(0.045, 0.0065) * k, 0.002), 0.0007));
                col = lerp(col, ink * 0.6, rect(uv, float2(0.845, 0.976), float2(0.025, 0.004), 0.001));

                // En-tête : titre, série de jours (flamme) et drapeau libanais
                col = lerp(col, ink * 0.9, words(uv, 0.08, 0.56, 0.915, 0.011, 3.5, 7.0, id));
                col = lerp(col, ink * 0.35, words(uv, 0.08, 0.5, 0.878, 0.005, 4.0, 8.0, id));
                col = lerp(col, lerp(bg, _ColorB.rgb, 0.25), rect(uv, float2(0.655, 0.905), float2(0.085, 0.016), 0.016));
                col = lerp(col, _ColorB.rgb, disc(uv, float2(0.61, 0.905), 0.007));
                col = lerp(col, ink, number(uv, float2(0.64, 0.896), 0.018, 2.0, 12.0));
                float flag = rect(uv, float2(0.87, 0.905), float2(0.055, 0.017), 0.003);
                half3 flagCol = abs(uv.y - 0.905) > 0.0085 ? half3(0.58, 0.02, 0.03) : half3(0.75, 0.75, 0.73);
                col = lerp(col, flagCol, flag);
                col = lerp(col, half3(0.02, 0.3, 0.08), disc(uv, float2(0.87, 0.905), 0.0055));

                // Objectif du jour : barre de progression qui se remplit, pourcentage qui défile
                col = lerp(col, lerp(card, _ColorA.rgb, 0.22), rect(uv, float2(0.5, 0.775), float2(0.42, 0.06), 0.02));
                col = lerp(col, ink * 0.8, words(uv, 0.14, 0.6, 0.808, 0.0055, 4.0, 9.0, id));
                float prog = 0.3 + 0.62 * saturate(frac(t / 16.0) * 1.25);
                col = lerp(col, bg * 0.7, rect(uv, float2(0.44, 0.758), float2(0.3, 0.0055), 0.0055));
                col = lerp(col, _ColorB.rgb, rect(uv, float2(0.14 + 0.3 * prog, 0.758), float2(0.3 * prog, 0.0055), 0.0055));
                col = lerp(col, ink, number(uv, float2(0.78, 0.749), 0.018, 2.0, prog * 100.0));

                // Leçons : terminées (coche), en cours (contour qui pulse, onde de prononciation), verrouillée
                col = lerp(col, ink * 0.45, words(uv, 0.08, 0.5, 0.68, 0.005, 4.0, 10.0, id));
                float li = clamp(floor((0.645 - uv.y) / 0.12), 0.0, 3.0);
                float cy = 0.59 - li * 0.12;
                float isActive = step(abs(li - 2.0), 0.1);
                float done = step(li, 1.5);
                float locked = step(2.5, li);
                float2 lq = (uv - float2(0.5, cy)) * k;
                float2 lhs = float2(0.42, 0.05) * k;
                col = lerp(col, card, cover(sdBox(lq, lhs, 0.018)));
                col = lerp(col, _ColorB.rgb, stroke(sdBox(lq, lhs, 0.018), 0.0012) * isActive * (0.6 + 0.4 * sin(t * 2.5)));

                half3 iconCol = done > 0.5 ? _ColorA.rgb : (isActive > 0.5 ? _ColorB.rgb : ink * 0.2);
                float2 iq = (uv - float2(0.2, cy)) * k;
                col = lerp(col, iconCol, cover(length(iq) - 0.022));
                float tick = min(sdSegment(iq, float2(-0.009, 0.0), float2(-0.002, -0.007)), sdSegment(iq, float2(-0.002, -0.007), float2(0.01, 0.007)));
                col = lerp(col, bg, stroke(tick, 0.0018) * done);
                col = lerp(col, bg, cover(length(iq) - 0.007) * isActive);
                col = lerp(col, bg, cover(sdBox(iq - float2(0.0, -0.003), float2(0.007, 0.006), 0.002)) * locked);
                col = lerp(col, bg, stroke(length(iq - float2(0.0, 0.004)) - 0.005, 0.0013) * step(0.004, iq.y) * locked);

                col = lerp(col, ink * (locked > 0.5 ? 0.35 : 0.8), words(uv, 0.32, 0.75, cy + 0.014, 0.0055, 4.5, li * 3.0 + 20.0, id));
                col = lerp(col, ink * 0.35, words(uv, 0.32, 0.7, cy - 0.014, 0.0042, 5.0, li * 3.0 + 21.0, id));
                float wi = floor((uv.x - 0.78) / 0.02);
                float amp = 0.006 + 0.012 * abs(sin(t * 5.0 + wi * 1.3));
                float wave = rect(uv, float2(0.78 + (wi + 0.5) * 0.02, cy), float2(0.0045, amp), 0.004) * step(0.0, wi) * step(wi, 4.0);
                col = lerp(col, _ColorB.rgb, wave * isActive);
                float2 vq = (uv - float2(0.86, cy)) * k;
                float chevron = min(sdSegment(vq, float2(-0.004, 0.008), float2(0.004, 0.0)), sdSegment(vq, float2(0.004, 0.0), float2(-0.004, -0.008)));
                col = lerp(col, ink * 0.3, stroke(chevron, 0.0012) * (1.0 - isActive));

                // Barre de navigation et indicateur d'accueil
                float nav = cover(uv.y - 0.085);
                col = lerp(col, bg + half3(0.008, 0.009, 0.011), nav);
                col += ink * 0.08 * stroke(uv.y - 0.085, 0.0006);
                float ni = clamp(floor(uv.x * 4.0), 0.0, 3.0);
                float nx = (ni + 0.5) / 4.0;
                col = lerp(col, ni < 0.5 ? _ColorA.rgb : ink * 0.3, rect(uv, float2(nx, 0.052), float2(0.032, 0.015), 0.006));
                col = lerp(col, ink * 0.5, rect(uv, float2(0.5, 0.015), float2(0.17, 0.0025), 0.0025));
                return col;
            }

            half4 frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float2 uv = input.uv;
                float t = _Time.y;

                // Proportions de chaque dalle et taille d'un pixel écran : base de tout l'anti-crénelage.
                gAspect = _Mode < 0.5 ? 1.72 : (_Mode < 1.5 ? 1.77 : (_Mode < 2.5 ? 1.72 : (_Mode < 3.5 ? 1.53 : 0.477)));
                float2 fw = fwidth(uv);
                gAA = max(max(fw.x * gAspect, fw.y), 1e-5);

                half3 content;
                if (_Mode < 0.5) content = chart(uv, t);
                else if (_Mode < 1.5) content = game(uv, t);
                else if (_Mode < 2.5) content = code(uv, t);
                else if (_Mode < 3.5) content = dashboard(uv, t);
                else content = app(uv, t);

                // Dalle : bords un peu assombris, rétroéclairage légèrement plus fort au centre.
                float2 edge = min(uv, 1.0 - uv) * float2(gAspect, 1.0);
                float rim = smoothstep(0.0, 0.03, min(edge.x, edge.y));
                float2 fromCenter = (uv - 0.5) * float2(gAspect, 1.0);
                float panel = (0.8 + 0.2 * rim) * (1.0 - 0.1 * dot(fromCenter, fromCenter));

                // Sous-pixels RVB visibles seulement de près ; effacés sous ~3 pixels écran (ni moiré ni scintillement).
                float2 cell = float2(uv.x * gAspect, uv.y) * 240.0;
                float closeUp = saturate((1.0 / (gAA * 240.0) - 3.0) * 0.25);
                float3 stripe = 0.5 + 0.5 * cos(6.2831853 * (frac(cell.x) - float3(0.1666667, 0.5, 0.8333333)));
                float fy = frac(cell.y);
                float rowGap = smoothstep(0.0, 0.12, fy) * smoothstep(1.0, 0.88, fy);
                float3 sub = lerp(float3(1.0, 1.0, 1.0), stripe * 2.2 * rowGap, closeUp * 0.25);

                // Pics plafonnés : même avec _Intensity, l'image reste sous le seuil du bloom (1.1).
                half3 lit = content * _Intensity * panel * sub;
                float peak = max(lit.r, max(lit.g, lit.b));
                lit *= min(1.0, 1.0 / max(peak, 1e-4));

                // Allumage façon tube cathodique : une ligne s'ouvre puis l'image apparaît.
                float open = saturate(_Power * 1.6);
                float mask = smoothstep(0.0, 0.03, 0.5 * open - abs(uv.y - 0.5));
                float flash = (1.0 - saturate(_Power * 2.5)) * step(0.001, _Power) * smoothstep(0.03, 0.0, abs(uv.y - 0.5));
                float on = mask * saturate(_Power * 1.4);
                float backlight = saturate(_Power * 4.0);

                // Noir de dalle allumée jamais tout à fait noir : léger voile du rétroéclairage.
                half3 off = half3(0.012, 0.014, 0.018);
                half3 col = off + half3(0.007, 0.008, 0.010) * backlight * panel + lit * on;
                col += _ColorA.rgb * flash * 0.9;

                // Vitre de l'écran : elle reflète la pièce (sonde de réflexion), surtout vue de biais.
                half3 normal = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 refl = reflect(-view, normal);
                half fresnel = 0.04 + 0.96 * pow(1.0 - saturate(dot(normal, view)), 5.0);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                col += GlossyEnvironmentReflection(refl, input.positionWS, 0.16, 1.0, screenUV) * fresnel;

                // Reflet spéculaire discret : large bande diagonale qui glisse avec le point de vue.
                float slide = uv.x * 0.55 + uv.y * 0.45 + refl.x * 0.3 + refl.y * 0.45;
                float sheen = smoothstep(0.32, 0.0, abs(slide - 0.8)) * 0.6 + saturate(uv.y - 0.4) * saturate(refl.y + 0.5) * 0.5;
                col += half3(1.0, 0.96, 0.9) * sheen * (0.012 + 0.05 * fresnel);

                col = MixFog(col, input.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
