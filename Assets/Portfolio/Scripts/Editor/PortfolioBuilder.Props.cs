using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Portfolio.EditorTools
{
    // Éléments réutilisés d'une chambre à l'autre : murs, fenêtre, meubles du paquet ithappy, écrans, vaisseau en briques...
    public static partial class PortfolioBuilder
    {
        // Couleurs du paquet de meubles, reprises pour les objets fabriqués par code : tout reste dans la même famille.
        const string CuteWood = "#EFA35F", CuteWoodLight = "#F8CB8C", CuteWoodDark = "#7A4E44", CuteMetal = "#9DB2C1",
            CuteCream = "#FFF4DC", CuteRed = "#E9504F", CuteTeal = "#52BDBB", CuteBlue = "#4F8FE8", CuteYellow = "#FFC95C",
            CuteGreen = "#4DBE6E", CuteOrange = "#FF8A3D", CutePurple = "#8E63E6", CutePink = "#F27BB0";

        static readonly Dictionary<string, string> cuteModels = new Dictionary<string, string>();
        // Matériau des meubles ithappy pour la chambre en cours de construction.
        static Material cute;

        static RoomController NewRoom(int index, string name)
        {
            GameObject go = Group(null, name, new Vector3(index * RoomSpacing, 0f, 0f));
            RoomController room = go.AddComponent<RoomController>();
            // Le visiteur est dans la chambre : debout au coin avant droit, à hauteur d'yeux, tourné vers le coin
            // du fond à gauche. Il voit le mur gauche, la fenêtre du fond et presque tout le sol.
            room.cameraAnchor = Group(go.transform, "Ancre caméra", new Vector3(3.55f, 1.72f, -3.95f)).transform;
            room.lookTarget = Group(go.transform, "Cible caméra", new Vector3(-0.95f, 1.05f, 1.25f)).transform;
            return room;
        }

        /// <summary>
        /// Chambre en maquette : un socle, le sol et deux murs (gauche, fond percé d'une fenêtre xMin..xMax, yMin..yMax).
        /// Le mur de droite et le plafond n'existent pas : la caméra regarde la pièce de l'extérieur.
        /// </summary>
        static void Shell(Transform room, Material wall, Material floor, Material trim,
            float xMin, float xMax, float yMin, float yMax)
        {
            Transform shell = Group(room, "Murs et sol", Vector3.zero).transform;
            const float height = 4.4f, zWall = 3.3f, FrontZ = -4.4f;
            float depth = zWall + 0.1f - FrontZ, middle = (zWall + 0.1f + FrontZ) * 0.5f;

            Box(shell, "Sol", new Vector3(0f, -0.15f, middle), new Vector3(8.4f, 0.3f, depth), floor, 0.03f);
            // Socle sombre sous le plancher : la maquette repose sur une dalle, comme une pièce de collection.
            Box(shell, "Socle", new Vector3(0.05f, -0.55f, middle - 0.05f), new Vector3(8.6f, 0.5f, depth + 0.1f),
                Mat("socle", "#24262D", 0.25f), 0.04f);
            // Murs d'un seul tenant, sans arrondi : aucun joint visible entre les panneaux.
            Mesh side = CachedMesh("wall_side", () => MeshLib.WallWithWindow(-depth * 0.5f, depth * 0.5f, height, 0.2f, 0f, 0f, 0f, 0f));
            Shape(shell, "Mur gauche", side, wall, new Vector3(-4.1f, 0f, middle), new Vector3(0f, -90f, 0f));
            Mesh back = CachedMesh($"wall_back_{xMin:0.##}_{xMax:0.##}_{yMin:0.##}_{yMax:0.##}",
                () => MeshLib.WallWithWindow(-4.15f, 4.15f, height, 0.2f, xMin, xMax, yMin, yMax));
            Shape(shell, "Mur du fond", back, wall, new Vector3(0f, 0f, zWall));
            // Chants clairs sur la tranche des murs coupés, comme sur une maquette.
            Box(shell, "Chant gauche", new Vector3(-4.1f, height + 0.02f, middle), new Vector3(0.24f, 0.04f, depth + 0.04f), trim, 0.01f);
            Box(shell, "Chant du fond", new Vector3(0.02f, height + 0.02f, zWall), new Vector3(8.44f, 0.04f, 0.24f), trim, 0.01f);

            // Pièce fermée : la caméra se tient dedans, au coin avant droit. Le mur de droite et le plafond ne portent
            // pas d'ombre : le soleil entre toujours par la fenêtre et les lampes gardent leur portée.
            GameObject rightWall = Shape(shell, "Mur droit", side, wall, new Vector3(4.1f, 0f, middle), new Vector3(0f, 90f, 0f));
            rightWall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            GameObject ceiling = Box(shell, "Plafond", new Vector3(0f, height + 0.1f, middle), new Vector3(8.4f, 0.2f, depth), trim, 0.01f);
            ceiling.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Plinthes d'un angle à l'autre, jointes dans les coins, jusqu'au bout de chaque mur.
            const float inner = 4f, plinth = 0.04f;
            Box(shell, "Plinthe fond", new Vector3(0f, 0.06f, zWall - 0.1f - plinth * 0.5f), new Vector3(inner * 2f, 0.12f, plinth), trim, 0.008f);
            float plinthLength = zWall - 0.1f - FrontZ;
            float plinthMiddle = (zWall - 0.1f + FrontZ) * 0.5f;
            Box(shell, "Plinthe gauche", new Vector3(-inner + plinth * 0.5f, 0.06f, plinthMiddle), new Vector3(plinth, 0.12f, plinthLength), trim, 0.008f);
            Box(shell, "Plinthe droite", new Vector3(inner - plinth * 0.5f, 0.06f, plinthMiddle), new Vector3(plinth, 0.12f, plinthLength), trim, 0.008f);
            // Corniche au raccord des murs et du plafond, comme dans un appartement ancien.
            Box(shell, "Corniche fond", new Vector3(0f, height - 0.05f, zWall - 0.1f - 0.04f), new Vector3(inner * 2f, 0.1f, 0.08f), trim, 0.02f);
            Box(shell, "Corniche gauche", new Vector3(-inner + 0.04f, height - 0.05f, plinthMiddle), new Vector3(0.08f, 0.1f, plinthLength), trim, 0.02f);
            Box(shell, "Corniche droite", new Vector3(inner - 0.04f, height - 0.05f, plinthMiddle), new Vector3(0.08f, 0.1f, plinthLength), trim, 0.02f);

            float cx = (xMin + xMax) * 0.5f, cy = (yMin + yMax) * 0.5f, w = xMax - xMin, h = yMax - yMin;
            Box(shell, "Cadre haut", new Vector3(cx, yMax, zWall), new Vector3(w + 0.14f, 0.07f, 0.26f), trim, 0.01f);
            Box(shell, "Cadre bas", new Vector3(cx, yMin, zWall - 0.03f), new Vector3(w + 0.26f, 0.07f, 0.34f), trim, 0.01f);
            Box(shell, "Cadre gauche", new Vector3(xMin, cy, zWall), new Vector3(0.07f, h, 0.26f), trim, 0.01f);
            Box(shell, "Cadre droit", new Vector3(xMax, cy, zWall), new Vector3(0.07f, h, 0.26f), trim, 0.01f);
            Box(shell, "Montant", new Vector3(cx, cy, zWall), new Vector3(0.04f, h, 0.05f), trim, 0.01f);
            Box(shell, "Traverse", new Vector3(cx, cy + h * 0.12f, zWall), new Vector3(w, 0.04f, 0.05f), trim, 0.01f);

            // Carreau du bas côté centre de la pièce : le vaisseau passe par là pour changer de chambre.
            RoomController controller = room.GetComponent<RoomController>();
            float rail = cy + h * 0.12f, paneX = cx > 0f ? (xMin + cx) * 0.5f : (cx + xMax) * 0.5f;
            controller.windowPane = Group(room, "Carreau de passage", new Vector3(paneX, (yMin + rail) * 0.5f, zWall - 0.1f)).transform;
            controller.windowPaneSize = new Vector2(w * 0.5f - 0.06f, rail - yMin - 0.06f);
        }

        /// <summary>
        /// Rubans LED en haut des deux murs, et deux lumières de la même couleur qui teintent la pièce
        /// (l'ambiance néon des chambres de joueur).
        /// </summary>
        static void Neon(Transform room, string name, string hex, float glow, float lightIntensity)
        {
            Transform strip = Group(room, "Rubans LED", Vector3.zero).transform;
            // Vue depuis l'intérieur, les rubans sont tout près de l'œil : lueur tenue sous le seuil d'éblouissement.
            Material led = Mat("led_" + name, hex, 0.4f, 0f, hex, glow * 0.45f);
            Box(strip, "Ruban gauche", new Vector3(-3.985f, 4.28f, -0.5f), new Vector3(0.03f, 0.04f, 7.6f), led, 0.01f);
            Box(strip, "Ruban du fond", new Vector3(-0.1f, 4.28f, 3.185f), new Vector3(7.8f, 0.04f, 0.03f), led, 0.01f);
            Box(strip, "Ruban bas gauche", new Vector3(-3.97f, 0.16f, -0.5f), new Vector3(0.03f, 0.025f, 7.4f), led, 0.01f);
            PointLight(strip, "Néon gauche", new Vector3(-3.4f, 3.9f, -0.4f), hex, lightIntensity, 6.5f);
            PointLight(strip, "Néon du fond", new Vector3(-0.6f, 3.9f, 2.6f), hex, lightIntensity, 6.5f);
        }

        /// <summary>
        /// Rangée de cadres rétroéclairés au mur du fond, comme les cadres violets du Fnatic Gameroom :
        /// un liseré lumineux autour d'un fond sombre.
        /// </summary>
        static void GlowFrames(Transform room, string name, Vector3 first, float spacing, int count, Vector2 size, string glowHex,
            float glow, Material inner)
        {
            Transform row = Group(room, name, first).transform;
            Material edge = Mat("frame_glow_" + glowHex, glowHex, 0.4f, 0f, glowHex, glow);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = new Vector3(i * spacing, 0f, 0f);
                Box(row, "Liseré", p, new Vector3(size.x + 0.06f, size.y + 0.06f, 0.02f), edge, 0.008f);
                Box(row, "Cadre", p + new Vector3(0f, 0f, -0.012f), new Vector3(size.x, size.y, 0.02f), inner, 0.006f);
            }
        }

        /// <summary>Applique murale lumineuse (lanterne néon) et sa lumière colorée, posée sur le mur gauche.</summary>
        static void Lantern(Transform room, Vector3 position, string hex, float glow, float intensity)
        {
            Transform lantern = Group(room, "Applique néon", position).transform;
            Box(lantern, "Socle", new Vector3(0.03f, 0f, 0f), new Vector3(0.06f, 0.42f, 0.2f), Mat("lantern_base", "#2A2B33", 0.4f), 0.01f);
            Box(lantern, "Verre", new Vector3(0.1f, 0f, 0f), new Vector3(0.12f, 0.34f, 0.16f), Mat("lantern_" + hex, hex, 0.5f, 0f, hex, glow), 0.02f);
            PointLight(lantern, "Lueur", new Vector3(0.5f, 0f, 0f), hex, intensity, 4.5f);
        }

        static void Sky(Transform room, string name, float xMin, float xMax, float yMin, float yMax,
            string top, string bottom, string disc, float discBoost, Vector2 discPosition, float discSize, float stars, float intensity,
            SkyScene scene = default)
        {
            var material = new Material(skyShader) { name = name };
            material.SetColor("_Top", Hex(top));
            material.SetColor("_Bottom", Hex(bottom));
            material.SetColor("_DiscColor", Hex(disc) * discBoost);
            material.SetVector("_DiscPos", new Vector4(discPosition.x, discPosition.y, 0f, 0f));
            material.SetFloat("_DiscSize", discSize);
            material.SetFloat("_Stars", stars);
            material.SetFloat("_Intensity", intensity);

            // Le ciel déborde un peu de la fenêtre mais reste caché derrière le mur du fond.
            float x0 = Mathf.Max(xMin - 0.7f, -3.95f), x1 = Mathf.Min(xMax + 0.7f, 3.95f);
            float y0 = Mathf.Max(yMin - 0.7f, 0.1f), y1 = Mathf.Min(yMax + 0.7f, 3.9f);

            // Paysage derrière la vitre : l'horizon passe au premier quart de la fenêtre.
            material.SetFloat("_Scene", scene.kind);
            material.SetVector("_Size", new Vector4(x1 - x0, y1 - y0, 0f, 0f));
            material.SetFloat("_Horizon", yMin + 0.22f * (yMax - yMin) - y0);
            if (scene.kind > 0)
            {
                material.SetColor("_FarColor", Hex(scene.far));
                material.SetColor("_NearColor", Hex(scene.near));
                material.SetColor("_LightColor", Hex(scene.lights ?? "#000000") * scene.lightBoost);
                material.SetFloat("_Clouds", scene.clouds);
                material.SetColor("_CloudColor", Hex(scene.cloudColor ?? "#FFFFFF"));
            }
            Register(name, material);

            ScreenQuad(room, "Ciel", new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 3.8f), x1 - x0, y1 - y0, material);
        }

        /// <summary>
        /// Paysage peint sur le ciel : 1 collines et arbres, 2 ville de nuit, 3 ville au couchant.
        /// Couleurs du plan lointain, du plan proche, des fenêtres allumées et des nuages.
        /// </summary>
        struct SkyScene
        {
            public int kind;
            public string far, near, lights, cloudColor;
            public float lightBoost, clouds;
        }

        /// <summary>Image du dossier Images (photos LinkedIn, captures des projets) ; null si elle manque.</summary>
        static Texture2D Picture(string file)
        {
            string path = Root + "/Images/" + file;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer && (importer.maxTextureSize != 1024 || importer.wrapMode != TextureWrapMode.Clamp))
            {
                importer.maxTextureSize = 1024;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture) Debug.LogWarning("[Portfolio] Image introuvable : " + path);
            return texture;
        }

        /// <summary>Tirage photo : la matière plastique des objets, sans dégradé, avec l'image en couleur de base.</summary>
        static Material PhotoMat(string name, Texture2D image)
        {
            if (materials.TryGetValue(name, out Material existing)) return existing;
            var material = new Material(plasticShader) { name = name };
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", image);
            material.SetFloat("_Smoothness", 0.35f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_RimStrength", 0f);
            material.SetFloat("_Gradient", 0f);
            // Tirage sous verre : la photo reste lisible, la vitre renvoie un léger reflet de la pièce.
            ClearCoat(material, 0.35f, 0.95f);
            // Photo nette : pas de micro-grain sur le tirage.
            material.SetFloat("_MicroDetail", 0f);
            return Register(name, material);
        }

        /// <summary>
        /// Photo encadrée, face à -z du groupe (yaw 0 : mur du fond ; yaw -90 : mur gauche).
        /// « width » est la largeur de l'image ; sa hauteur suit les proportions de la photo.
        /// </summary>
        static GameObject PhotoFrame(Transform parent, string name, Vector3 position, float yaw, float width, Texture2D image,
            Material frame, float border = 0.035f, Vector3? tilt = null)
        {
            GameObject group = Group(parent, name, position, new Vector3(0f, yaw, 0f) + (tilt ?? Vector3.zero));
            if (!image) return group;
            float height = width * image.height / image.width;
            float outerX = width + border * 2f, outerY = height + border * 2f;
            Material photo = PhotoMat("photo_" + image.name, image);
            if (border < 0.034f)
            {
                // Tirage simple (photo punaisée, bord étroit) : un support plein, comme avant.
                Box(group.transform, "Cadre", new Vector3(0f, 0f, 0.012f), new Vector3(outerX, outerY, 0.03f), frame,
                    Mathf.Min(border * 0.5f, 0.012f));
                ScreenQuad(group.transform, "Photo", new Vector3(0f, 0f, -0.0045f), width, height, photo);
                return group;
            }
            // Cadre encadré : baguette moulurée, passe-partout crème en retrait, puis le tirage ; même encombrement.
            float moulding = border * 0.62f;
            Mesh rail = CachedMesh($"photo_frame_{outerX:0.###}_{outerY:0.###}_{moulding:0.###}",
                () => MeshLib.Frame(outerX, outerY, moulding, 0.03f, 0.008f));
            Shape(group.transform, "Cadre", rail, frame, new Vector3(0f, 0f, 0.012f));
            Box(group.transform, "Passe-partout", new Vector3(0f, 0f, 0.016f),
                new Vector3(outerX - moulding * 2f + 0.004f, outerY - moulding * 2f + 0.004f, 0.022f), Mat("passe_partout", "#F3EEE3", 0.2f), 0.002f);
            ScreenQuad(group.transform, "Photo", new Vector3(0f, 0f, 0.0045f), width, height, photo);
            return group;
        }

        static void Shafts(Transform room, string name, float xMin, float xMax, float yMin, float yMax,
            Vector3 sunDirection, string hex, float intensity)
        {
            var material = new Material(shaftShader) { name = name + "_shaft" };
            material.SetColor("_Color", Hex(hex));
            material.SetFloat("_Intensity", intensity);
            material.SetFloat("_SoftDistance", 0.6f);
            Register(material.name, material);

            Mesh mesh = CachedMesh(name + "_shafts",
                () => MeshLib.LightShafts(xMin + 0.05f, xMax - 0.05f, yMin + 0.1f, yMax - 0.1f, 3.2f, sunDirection, 6));
            Shape(room, "Rayons de lumière", mesh, material, Vector3.zero, null, false);
        }

        /// <summary>
        /// Deux rideaux à plis ronds encadrant la fenêtre du fond (xMin..xMax, yMin..yMax), retenus par des embrasses,
        /// sur une tringle à pommeaux. « outside » : débord de chaque rideau au-delà du tableau de la fenêtre ;
        /// « drop » : longueur sous l'appui.
        /// </summary>
        static void Curtains(Transform room, float xMin, float xMax, float yMin, float yMax, float width, float outside,
            float drop, Material fabric, Material rod, Material tie)
        {
            Transform t = Group(room, "Rideaux", Vector3.zero).transform;
            const float z = 3.1f, tieHeight = 0.38f, gather = 0.42f;
            float rodY = yMax + 0.22f, bottom = yMin - drop, height = rodY - 0.03f - bottom;
            Mesh Panel(int side) => CachedMesh($"curtain_{width:0.##}_{height:0.##}_{side}",
                () => MeshLib.Curtain(width, height, 5, 0.032f, 0.022f, tieHeight, gather, side));

            float leftCenter = xMin - outside + width * 0.5f;
            float rightCenter = Mathf.Min(xMax + outside, 3.95f) - width * 0.5f;
            Shape(t, "Rideau gauche", Panel(-1), fabric, new Vector3(leftCenter, bottom, z));
            Shape(t, "Rideau droit", Panel(1), fabric, new Vector3(rightCenter, bottom, z));

            // Embrasses : un anneau de tissu aplati autour de l'étoffe resserrée, côté mur.
            float tieY = bottom + tieHeight * height, gathered = width * gather;
            foreach (int side in new[] { -1, 1 })
            {
                float x = (side < 0 ? leftCenter : rightCenter) + side * (width - gathered) * 0.5f;
                GameObject band = Ring(t, "Embrasse", new Vector3(x, tieY, z), gathered * 0.5f + 0.02f, 0.02f, tie);
                band.transform.localScale = new Vector3(1f, 1.6f, 0.5f);
            }

            float x0 = Mathf.Max(xMin - outside - 0.12f, -3.85f), x1 = Mathf.Min(xMax + outside + 0.12f, 3.85f);
            Cyl(t, "Tringle", new Vector3(x1, rodY, z), 0.02f, x1 - x0, rod, new Vector3(0f, 0f, 90f), 16);
            // Anneaux de tringle qui retiennent le haut de chaque rideau.
            foreach (float c in new[] { leftCenter, rightCenter })
                for (int i = 0; i < 7; i++)
                    Ring(t, "Anneau", new Vector3(c + (i / 6f - 0.5f) * (width - 0.06f), rodY - 0.006f, z), 0.028f, 0.0055f, rod,
                        new Vector3(0f, 0f, 90f));
            foreach (float x in new[] { x0, x1 })
            {
                Ball(t, "Pommeau", new Vector3(x + (x < 0.5f * (x0 + x1) ? -0.04f : 0.04f), rodY, z), Vector3.one * 0.075f, rod);
                Cyl(t, "Support", new Vector3(x, rodY, z), 0.012f, 3.2f - z, rod, new Vector3(90f, 0f, 0f), 10);
            }
        }

        static void Dust(Transform room, string name, Vector3 center, Vector3 size, string hex)
        {
            var material = new Material(dustShader) { name = name + "_dust" };
            material.SetColor("_Color", Hex(hex) * 1.4f);
            Register(material.name, material);

            GameObject go = Group(room, "Poussière", center);
            ParticleSystem particles = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = 0.02f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 13f;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;

            ParticleSystem.NoiseModule noise = particles.noise;
            noise.enabled = true;
            noise.strength = 0.05f;
            noise.frequency = 0.4f;

            ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static Light SpotAt(Transform parent, string name, Vector3 position, Vector3 target, string hex,
            float intensity, float range, float angle, bool shadows = false)
        {
            Light light = SpotLight(parent, name, position, Vector3.zero, hex, intensity, range, angle, shadows);
            light.transform.localRotation = Quaternion.LookRotation(target - position);
            return light;
        }

        // ------------------------------------------------------------------ Meubles du paquet ithappy

        /// <summary>
        /// Matériau des meubles « Cute Furniture » d'ithappy (Unity Asset Store) : leur nuancier de couleurs,
        /// teinté et plus ou moins saturé pour s'accorder à l'ambiance de la chambre.
        /// </summary>
        static Material CuteMat(string name, string tintHex, float saturation)
        {
            if (materials.TryGetValue(name, out Material existing)) return existing;
            string texturePath = CuteFolder + "/Textures/Textures_4.png";
            Texture2D swatch = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (!swatch) throw new System.InvalidOperationException("Texture introuvable : " + texturePath);

            var material = new Material(plasticShader) { name = name };
            material.SetColor("_BaseColor", Hex(tintHex));
            material.SetTexture("_BaseMap", swatch);
            material.SetFloat("_MapSaturation", saturation);
            material.SetFloat("_Smoothness", 0.16f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_RimStrength", 0f);
            // Fini peint à la main, mat et légèrement granuleux : les meubles perdent leur aspect de plastique laqué.
            material.SetFloat("_Surface", 4f);
            material.SetFloat("_SurfaceStrength", 0.7f);
            // Les pièces en bois du nuancier (plateaux, pieds, cadres) prennent un vrai veinage sous un vernis satiné.
            material.SetFloat("_WoodFromMap", 1f);
            material.SetFloat("_WoodSmoothness", 0.4f);
            // Parties peintes en satiné (pas plus : le nuancier ne distingue pas les housses en tissu de la laque).
            material.SetFloat("_PaintGloss", 0.55f);
            return Register(name, material);
        }

        /// <summary>
        /// Pose un modèle du paquet ithappy (dossier « Assets/ithappy »). Le modèle garde son pivot d'origine
        /// (au sol ; au dos pour les meubles à adosser) et regarde vers +z quand yaw vaut 0.
        /// </summary>
        static GameObject Cute(Transform parent, string name, string file, Vector3 position, float yaw = 0f,
            Vector3? scale = null)
        {
            if (cuteModels.Count == 0)
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { CuteFolder + "/Meshes" }))
                {
                    string found = AssetDatabase.GUIDToAssetPath(guid);
                    cuteModels[Path.GetFileNameWithoutExtension(found)] = found;
                }
            if (!cuteModels.TryGetValue(file, out string path))
                throw new System.InvalidOperationException("Modèle ithappy introuvable : " + file);

            GameObject holder = Group(parent, name, position, new Vector3(0f, yaw, 0f));
            // L'échelle est portée par un parent aligné sur le meuble : le modèle garde la rotation de son import.
            GameObject fit = Group(holder.transform, "Échelle", Vector3.zero);
            fit.transform.localScale = scale ?? Vector3.one;
            GameObject model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            model.name = file;
            model.transform.SetParent(fit.transform, false);
            model.transform.localPosition = Vector3.zero;

            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                Material[] slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = cute;
                r.sharedMaterials = slots;
            }
            return holder;
        }

        static GameObject Cute(Transform parent, string name, string file, Vector3 position, float yaw, float scale)
        {
            return Cute(parent, name, file, position, yaw, Vector3.one * scale);
        }

        /// <summary>Lit simple contre le mur gauche, tête au mur du fond.</summary>
        static void SingleBed(Transform room)
        {
            Cute(room, "Lit", "Bed_07", new Vector3(-3.26f, 0f, 2.23f), 180f);
        }

        /// <summary>Chevet adossé au mur du fond, avec son tiroir et une lampe ronde.</summary>
        static void Bedside(Transform room, float x, string shadeHex, string lightHex, float lightIntensity)
        {
            // Le groupe est retourné : à l'intérieur, +z pointe vers la pièce.
            Transform table = Group(room, "Table de chevet", new Vector3(x, 0f, 3.19f), new Vector3(0f, 180f, 0f)).transform;
            Cute(table, "Meuble", "Nightstand_02", Vector3.zero);
            Cute(table, "Tiroir", "Nightstand_02_Door", new Vector3(0f, 0.355f, 0.34f));
            TableLamp(table, new Vector3(0.02f, 0.57f, 0.2f), shadeHex);
            // Lumière placée devant la lampe, loin du mur : elle éclaire le chevet sans brûler le mur.
            PointLight(table, "Lumière de chevet", new Vector3(0f, 1.15f, 0.8f), lightHex, lightIntensity, 3.6f, true);
        }

        /// <summary>Lampe de table ronde, dans le style du paquet de meubles. L'abat-jour luit doucement.</summary>
        static void TableLamp(Transform parent, Vector3 position, string shadeHex)
        {
            Transform lamp = Group(parent, "Lampe", position).transform;
            Material foot = Mat("cute_wood_dark", CuteWoodDark, 0.3f), metal = Mat("cute_metal", CuteMetal, 0.5f, 0.3f);
            // Pied tourné : talon, panse galbée, col étroit qui porte la douille.
            Vector2[] body =
            {
                new Vector2(0.07f, 0f), new Vector2(0.075f, 0.006f), new Vector2(0.074f, 0.014f), new Vector2(0.066f, 0.02f),
                new Vector2(0.058f, 0.03f), new Vector2(0.066f, 0.06f), new Vector2(0.068f, 0.08f), new Vector2(0.06f, 0.1f),
                new Vector2(0.04f, 0.118f), new Vector2(0.022f, 0.128f), new Vector2(0.017f, 0.134f), new Vector2(0.017f, 0.14f),
                new Vector2(0f, 0.14f)
            };
            Turned(lamp, "Pied", "lamp_base", body, foot, Vector3.zero);
            Cyl(lamp, "Tige", new Vector3(0f, 0.138f, 0f), 0.008f, 0.034f, metal, null, 12);
            Cyl(lamp, "Douille", new Vector3(0f, 0.17f, 0f), 0.017f, 0.035f, metal, null, 16);
            Ball(lamp, "Ampoule", new Vector3(0f, 0.226f, 0f), Vector3.one * 0.055f, Mat("bulb", "#FFF1D6", 0.2f, 0f, "#FFE0B0", 1f));
            // Abat-jour ouvert en haut et en bas, avec l'épaisseur de sa toile : l'ampoule se devine par l'ouverture.
            Vector2[] shade =
            {
                new Vector2(0.123f, 0f), new Vector2(0.125f, 0.006f), new Vector2(0.092f, 0.158f), new Vector2(0.088f, 0.165f),
                new Vector2(0.084f, 0.163f), new Vector2(0.086f, 0.157f), new Vector2(0.119f, 0.006f), new Vector2(0.117f, 0.002f),
                new Vector2(0.123f, 0f)
            };
            Mesh shadeMesh = CachedMesh("turned_lamp_shade_open", () => MeshLib.Lathe(shade, 32, false));
            Shape(lamp, "Abat-jour", shadeMesh, Mat("shade_" + shadeHex, CuteCream, 0.2f, 0f, shadeHex, 0.35f), new Vector3(0f, 0.17f, 0f));
        }

        /// <summary>Rangée de livres du paquet (70 cm de large à l'échelle 1), posée sur une tablette.</summary>
        static GameObject BookRow(Transform parent, Vector3 position, float yaw, float scale = 1f)
        {
            return Cute(parent, "Livres", "Book_03", position, yaw, scale);
        }

        /// <summary>
        /// Écran de bureau : coque fine aux angles doux avec un léger menton, bord de dalle sombre, dos galbé plus étroit
        /// avec sa fixation ronde, col incliné et socle plat. Renvoie le rendu de la dalle pour l'allumer à son étape.
        /// </summary>
        static GameObject Monitor(Transform parent, string name, Vector3 screenCenter, float yaw, float width, float height,
            float deskTop, Material screen, Material shell, out Renderer screenRenderer)
        {
            GameObject monitor = Group(parent, name, screenCenter, new Vector3(0f, yaw, 0f));
            Transform m = monitor.transform;
            Box(m, "Coque", new Vector3(0f, -0.008f, 0f), new Vector3(width + 0.05f, height + 0.066f, 0.04f), shell, 0.016f);
            Box(m, "Bord de dalle", new Vector3(0f, 0f, -0.021f), new Vector3(width + 0.022f, height + 0.022f, 0.004f),
                Mat("monitor_bezel", "#16181D", 0.55f), 0.002f);
            screenRenderer = ScreenQuad(m, "Dalle", new Vector3(0f, 0f, -0.0235f), width, height, screen).GetComponent<Renderer>();
            Box(m, "Dos galbé", new Vector3(0f, -0.02f, 0.035f), new Vector3(width * 0.72f, height * 0.66f, 0.05f), shell, 0.022f);
            Puck(m, "Fixation", new Vector3(0f, -0.02f, 0.055f), 0.055f, 0.022f, 0.008f, shell, new Vector3(90f, 0f, 0f), 28);

            // Col plat incliné vers l'avant, de la fixation au socle posé sur le bureau.
            float baseY = deskTop - screenCenter.y;
            var neckTop = new Vector3(0f, -0.04f, 0.07f);
            var neckFoot = new Vector3(0f, baseY + 0.014f, 0.115f);
            Vector3 neck = neckTop - neckFoot;
            Box(m, "Col", (neckTop + neckFoot) * 0.5f, new Vector3(0.075f, neck.magnitude + 0.02f, 0.022f), shell, 0.009f,
                new Vector3(Mathf.Atan2(neck.z, neck.y) * Mathf.Rad2Deg, 0f, 0f));
            Box(m, "Socle", new Vector3(0f, baseY + 0.008f, 0.06f), new Vector3(Mathf.Min(0.34f, width * 0.45f), 0.016f, 0.2f),
                shell, 0.007f);
            return monitor;
        }

        static void Chair(Transform room, Vector3 position, float yaw)
        {
            Cute(room, "Chaise", "Chair_PC_04", position, yaw);
        }

        /// <summary>Enceinte de jouet : caisson très arrondi, haut-parleurs cerclés de couleur, face vers -z.</summary>
        static void Speaker(Transform parent, string name, Vector3 position, float width, float height, Material body,
            Material cone, Material trim)
        {
            Transform speaker = Group(parent, name, position).transform;
            float depth = width * 0.9f;
            // Caisson aux arêtes adoucies (moins bombé qu'un jouet) : la façade reste plane autour des haut-parleurs.
            Box(speaker, "Caisson", new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), body, width * 0.12f);
            float face = -depth * 0.5f;
            SpeakerDriver(speaker, "Grave", new Vector3(0f, height * 0.33f, face), width * 0.3f, cone, trim, true);
            SpeakerDriver(speaker, "Aigu", new Vector3(0f, height * 0.74f, face), width * 0.15f, cone, trim, false);
        }

        /// <summary>
        /// Haut-parleur posé sur la façade (center : point de la façade), tourné vers -z : suspension roulée,
        /// membrane conique et cache-noyau, cerclage coloré ; grille de fines barres croisées devant le grave.
        /// </summary>
        static void SpeakerDriver(Transform parent, string name, Vector3 center, float radius, Material cone, Material trim, bool grille)
        {
            var front = new Vector3(-90f, 0f, 0f);
            float r = radius;
            Vector2[] profile =
            {
                new Vector2(r * 1.02f, 0f), new Vector2(r * 1.02f, r * 0.05f), new Vector2(r * 0.96f, r * 0.1f),
                new Vector2(r * 0.88f, r * 0.07f), new Vector2(r * 0.82f, r * 0.05f), new Vector2(r * 0.38f, r * 0.014f),
                new Vector2(r * 0.3f, r * 0.022f), new Vector2(r * 0.22f, r * 0.07f), new Vector2(r * 0.1f, r * 0.1f),
                new Vector2(0f, r * 0.105f)
            };
            Mesh membrane = CachedMesh($"speaker_cone_{r:0.####}", () => MeshLib.Lathe(profile, 32));
            Shape(parent, name, membrane, cone, center + new Vector3(0f, 0f, -0.001f), front);
            Ring(parent, "Cerclage " + name.ToLowerInvariant(), center + new Vector3(0f, 0f, -0.002f), r * 1.1f, r * 0.08f, trim, front);
            if (!grille) return;
            float bar = r * 0.025f;
            Mesh grid = CachedMesh($"speaker_grille_{r:0.####}", () => MeshLib.BarGrid(r, r, r * 0.12f, bar, true));
            Shape(parent, "Grille " + name.ToLowerInvariant(), grid, Mat("speaker_grille", "#2B2E36", 0.45f, 0.5f),
                center + new Vector3(0f, 0f, -0.002f - r * 0.12f - bar));
        }

        /// <summary>Corbeille ronde à bord roulé, ouverte : on voit son fond et deux boules de papier.</summary>
        static void PaperBin(Transform room, Vector3 position, Material material)
        {
            Transform bin = Group(room, "Corbeille", position).transform;
            // Profil aller-retour : talon, paroi extérieure, lèvre, paroi intérieure, fond.
            Vector2[] profile =
            {
                new Vector2(0.11f, 0f), new Vector2(0.124f, 0.004f), new Vector2(0.13f, 0.016f), new Vector2(0.128f, 0.024f),
                new Vector2(0.155f, 0.33f), new Vector2(0.15f, 0.336f), new Vector2(0.145f, 0.33f), new Vector2(0.122f, 0.035f),
                new Vector2(0.11f, 0.028f), new Vector2(0f, 0.028f)
            };
            Mesh bucket = CachedMesh("turned_paper_bin_open", () => MeshLib.Lathe(profile, 36));
            Shape(bin, "Seau", bucket, material, Vector3.zero);
            Ring(bin, "Bord", new Vector3(0f, 0.335f, 0f), 0.155f, 0.018f, material);
            Material paper = Mat("paper_ball", "#F2EEE4", 0.1f);
            Ball(bin, "Papier froissé", new Vector3(0.03f, 0.062f, 0.02f), new Vector3(0.075f, 0.065f, 0.07f), paper);
            Ball(bin, "Papier froissé", new Vector3(-0.04f, 0.058f, -0.035f), new Vector3(0.065f, 0.06f, 0.07f), paper);
        }

        /// <summary>Coupe de trophée tournée : socle à gradin et plaque, pied à nœud, coupe ouverte à lèvre, deux anses.</summary>
        static GameObject Trophy(Transform parent, Vector3 position, float scale, Material metal, Material plinth)
        {
            GameObject trophy = Group(parent, "Trophée", position);
            trophy.transform.localScale = Vector3.one * scale;
            Transform t = trophy.transform;
            Box(t, "Socle", new Vector3(0f, 0.03f, 0f), new Vector3(0.16f, 0.06f, 0.16f), plinth, 0.012f);
            Box(t, "Gradin", new Vector3(0f, 0.07f, 0f), new Vector3(0.12f, 0.02f, 0.12f), plinth, 0.006f);
            Box(t, "Plaque", new Vector3(0f, 0.03f, -0.0805f), new Vector3(0.1f, 0.03f, 0.004f), metal, 0.0015f);
            Vector2[] cup =
            {
                new Vector2(0.05f, 0f), new Vector2(0.052f, 0.008f), new Vector2(0.03f, 0.014f), new Vector2(0.017f, 0.03f),
                new Vector2(0.016f, 0.05f), new Vector2(0.026f, 0.06f), new Vector2(0.016f, 0.07f), new Vector2(0.015f, 0.09f),
                new Vector2(0.03f, 0.11f), new Vector2(0.055f, 0.125f), new Vector2(0.08f, 0.15f), new Vector2(0.092f, 0.19f),
                new Vector2(0.095f, 0.235f), new Vector2(0.098f, 0.243f), new Vector2(0.094f, 0.247f), new Vector2(0.087f, 0.243f),
                new Vector2(0.08f, 0.2f), new Vector2(0.06f, 0.165f), new Vector2(0.03f, 0.148f), new Vector2(0f, 0.145f)
            };
            Turned(t, "Coupe", "trophy_cup_open", cup, metal, new Vector3(0f, 0.08f, 0f));
            foreach (float side in new[] { -1f, 1f })
            {
                GameObject handle = Ring(t, side < 0f ? "Anse gauche" : "Anse droite", new Vector3(side * 0.09f, 0.25f, 0f), 0.04f, 0.009f,
                    metal, new Vector3(90f, 0f, 0f));
                // Anse en oreille : plus haute que large.
                handle.transform.localScale = new Vector3(0.85f, 1f, 1.25f);
            }
            return trophy;
        }

        /// <summary>Cube de jeu en bois aux coins doux, avec un motif en relief sur chaque face visible.</summary>
        static GameObject LetterBlock(Transform parent, Vector3 position, float yaw, float size, Material body, Material motif)
        {
            GameObject block = Group(parent, "Cube de jeu", position, new Vector3(0f, yaw, 0f));
            Transform t = block.transform;
            float half = size * 0.5f;
            // Bois tourné aux arêtes simplement poncées ; chaque face visible porte un rebord en relief et un motif central,
            // comme les cubes d'éveil sculptés.
            Box(t, "Cube", new Vector3(0f, half, 0f), Vector3.one * size, body, size * 0.07f);
            Mesh rim = CachedMesh($"block_rim_{size:0.###}",
                () => MeshLib.Frame(size * 0.82f, size * 0.82f, size * 0.07f, size * 0.06f, size * 0.015f));
            var plate = new Vector3(size * 0.4f, size * 0.4f, size * 0.06f);
            (string label, Vector3 center, Vector3 euler)[] faces =
            {
                ("avant", new Vector3(0f, half, -half), Vector3.zero),
                ("côté", new Vector3(-half, half, 0f), new Vector3(0f, 90f, 0f)),
                ("dessus", new Vector3(0f, size, 0f), new Vector3(90f, 0f, 0f))
            };
            foreach (var face in faces)
            {
                Shape(t, "Rebord " + face.label, rim, motif, face.center, face.euler);
                Box(t, "Motif " + face.label, face.center, plate, motif, size * 0.025f, face.euler);
            }
            return block;
        }

        /// <summary>Pyramide d'anneaux à empiler : socle, tige, cinq anneaux de couleur et une boule au sommet.</summary>
        static GameObject StackingToy(Transform parent, Vector3 position, float scale)
        {
            GameObject toy = Group(parent, "Anneaux à empiler", position);
            toy.transform.localScale = Vector3.one * scale;
            Transform t = toy.transform;
            Material wood = Mat("cute_wood", CuteWood, 0.3f);
            // Socle tourné en dôme bas, tige ronde au bout arrondi.
            Vector2[] socle =
            {
                new Vector2(0.12f, 0f), new Vector2(0.123f, 0.008f), new Vector2(0.119f, 0.022f), new Vector2(0.105f, 0.033f),
                new Vector2(0.075f, 0.039f), new Vector2(0.03f, 0.04f), new Vector2(0f, 0.04f)
            };
            Turned(t, "Socle", "toy_base", socle, wood, Vector3.zero);
            Cyl(t, "Tige", new Vector3(0f, 0.035f, 0f), 0.018f, 0.27f, wood, null, 16);
            string[] colors = { CuteRed, CuteOrange, CuteYellow, CuteGreen, CuteBlue };
            for (int i = 0; i < colors.Length; i++)
            {
                float radius = 0.085f - i * 0.011f, thick = 0.026f - i * 0.002f;
                // Anneaux un peu aplatis, comme de vrais anneaux tournés : ils reposent l'un sur l'autre.
                GameObject ring = Ring(t, "Anneau", new Vector3(0f, 0.063f + i * 0.047f, 0f), radius, thick,
                    Mat("toy_" + colors[i], colors[i], 0.45f));
                ring.transform.localScale = new Vector3(1f, 0.88f, 1f);
            }
            Ball(t, "Boule", new Vector3(0f, 0.33f, 0f), Vector3.one * 0.06f, Mat("toy_" + CutePurple, CutePurple, 0.45f));
            return toy;
        }

        /// <summary>Ours en peluche assis, tout en rondeurs.</summary>
        static GameObject Teddy(Transform parent, Vector3 position, float yaw, float scale)
        {
            GameObject teddy = Group(parent, "Ours en peluche", position, new Vector3(0f, yaw, 0f));
            teddy.transform.localScale = Vector3.one * scale;
            Transform t = teddy.transform;
            Material fur = Mat("teddy_fur", "#C98A55", 0.12f), light = Mat("teddy_light", "#F2CFA2", 0.12f),
                dark = Mat("teddy_dark", "#3A2A24", 0.5f);
            Ball(t, "Corps", new Vector3(0f, 0.13f, 0f), new Vector3(0.22f, 0.25f, 0.2f), fur);
            Ball(t, "Ventre", new Vector3(0f, 0.12f, -0.07f), new Vector3(0.14f, 0.16f, 0.08f), light);
            // Tête un peu plus large que haute, joues pleines : les proportions d'une vraie peluche.
            Ball(t, "Tête", new Vector3(0f, 0.31f, -0.01f), new Vector3(0.19f, 0.175f, 0.18f), fur);
            // Le visage dépasse franchement de la tête (rayon 9 cm) pour rester lisible de loin.
            Ball(t, "Museau", new Vector3(0f, 0.285f, -0.09f), new Vector3(0.095f, 0.07f, 0.065f), light);
            Ball(t, "Truffe", new Vector3(0f, 0.3f, -0.125f), new Vector3(0.032f, 0.024f, 0.024f), dark);
            Ball(t, "Oeil gauche", new Vector3(-0.036f, 0.335f, -0.093f), Vector3.one * 0.026f, dark);
            Ball(t, "Oeil droit", new Vector3(0.036f, 0.335f, -0.093f), Vector3.one * 0.026f, dark);
            foreach (float side in new[] { -1f, 1f })
            {
                string suffix = side < 0f ? " gauche" : " droite";
                Ball(t, "Oreille" + suffix, new Vector3(side * 0.07f, 0.39f, 0f), new Vector3(0.065f, 0.065f, 0.035f), fur);
                Ball(t, "Creux d'oreille" + suffix, new Vector3(side * 0.07f, 0.387f, -0.012f), new Vector3(0.038f, 0.038f, 0.014f), light);
                // Bras tendus vers l'avant, patte en bas : l'ours « tend les bras ».
                GameObject arm = Ball(t, (side < 0f ? "Bras gauche" : "Bras droit"), new Vector3(side * 0.115f, 0.15f, -0.05f),
                    new Vector3(0.07f, 0.13f, 0.07f), fur);
                arm.transform.localEulerAngles = new Vector3(25f, 0f, -side * 10f);
                Ball(t, "Patte" + suffix, new Vector3(side * 0.06f, 0.04f, -0.09f), new Vector3(0.08f, 0.07f, 0.12f), fur);
                // Coussinet clair sous la patte, tourné vers le visiteur.
                Ball(t, "Coussinet" + suffix, new Vector3(side * 0.06f, 0.042f, -0.144f), new Vector3(0.055f, 0.05f, 0.016f), light);
            }
            return teddy;
        }

        /// <summary>
        /// Tapis de jeu en dalles de mousse colorées, posées en damier : les dalles s'emboîtent par des dents ;
        /// sur le pourtour du tapis, les bords restent droits (même encombrement qu'avant).
        /// </summary>
        static GameObject PuzzleMat(Transform parent, Vector3 center, int columns, int rows, float tile, string[] colors)
        {
            GameObject mat = Group(parent, "Tapis de mousse", center);
            for (int x = 0; x < columns; x++)
            {
                for (int z = 0; z < rows; z++)
                {
                    string hex = colors[(x + z * 2) % colors.Length];
                    var position = new Vector3((x - (columns - 1) * 0.5f) * tile, 0f, (z - (rows - 1) * 0.5f) * tile);
                    int straight = (x == 0 ? 1 : 0) | (x == columns - 1 ? 2 : 0) | (z == 0 ? 4 : 0) | (z == rows - 1 ? 8 : 0);
                    Mesh mesh = CachedMesh($"puzzle_tile_{tile:0.###}_{straight}",
                        () => MeshLib.PuzzleTile(tile, 0.04f, 4, tile * 0.035f, 0.004f, straight));
                    Shape(mat.transform, "Dalle", mesh, Mat("mat_" + hex, hex, 0.15f), position);
                }
            }
            return mat;
        }

        /// <summary>Horloge murale ronde et bombée, face tournée vers -z.</summary>
        static void WallClock(Transform parent, Vector3 position, float radius, Material frame, Material face, Material hands)
        {
            Transform clock = Group(parent, "Horloge", position).transform;
            var toRoom = new Vector3(-90f, 0f, 0f);
            Puck(clock, "Fond", new Vector3(0f, 0f, 0.02f), radius * 0.95f, 0.03f, 0.01f, face, toRoom, 40);
            Ring(clock, "Cerclage", Vector3.zero, radius, radius * 0.13f, frame, toRoom);
            // Douze repères, plus marqués à 12, 3, 6 et 9 heures.
            for (int i = 0; i < 12; i++)
            {
                bool major = i % 3 == 0;
                float angle = i * 30f, length = radius * (major ? 0.16f : 0.09f);
                var direction = new Vector3(-Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0f);
                Box(clock, major ? "Repère" : "Graduation", direction * (radius * 0.74f - length * 0.5f) + new Vector3(0f, 0f, -0.012f),
                    new Vector3(major ? 0.014f : 0.008f, length, 0.004f), hands, 0.0018f, new Vector3(0f, 0f, angle));
            }
            // Aiguilles effilées à 10 h 10, avec un court talon derrière l'axe, et une trotteuse rouge.
            void Hand(string name, float length, float width, float angle, float z, Material material)
            {
                var direction = new Vector3(-Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0f);
                Box(clock, name, direction * (length * 0.5f - radius * 0.08f) + new Vector3(0f, 0f, z), new Vector3(width, length, 0.005f),
                    material, Mathf.Min(width * 0.45f, 0.0024f), new Vector3(0f, 0f, angle));
            }
            Hand("Petite aiguille", radius * 0.52f, 0.02f, 55f, -0.019f, hands);
            Hand("Grande aiguille", radius * 0.76f, 0.013f, -60f, -0.025f, hands);
            Hand("Trotteuse", radius * 0.82f, 0.004f, 168f, -0.03f, Mat("clock_second", CuteRed, 0.4f));
            Ball(clock, "Axe", new Vector3(0f, 0f, -0.033f), Vector3.one * 0.022f, hands);
        }

        /// <summary>Tasse tournée, ouverte, avec son café et son anse en oreille.</summary>
        static void Mug(Transform parent, Vector3 position, Material material)
        {
            Transform mug = Group(parent, "Tasse", position).transform;
            // Profil aller-retour : pied, paroi, lèvre arrondie, paroi intérieure, fond.
            Vector2[] body =
            {
                new Vector2(0.04f, 0f), new Vector2(0.046f, 0.004f), new Vector2(0.048f, 0.012f), new Vector2(0.05f, 0.09f),
                new Vector2(0.0495f, 0.097f), new Vector2(0.047f, 0.1f), new Vector2(0.0445f, 0.097f), new Vector2(0.0445f, 0.02f),
                new Vector2(0.036f, 0.012f), new Vector2(0f, 0.012f)
            };
            Turned(mug, "Corps", "mug_open", body, material, Vector3.zero);
            Cyl(mug, "Café", new Vector3(0f, 0.077f, 0f), 0.0443f, 0.002f, Mat("coffee", "#3A2419", 0.85f), null, 32);
            GameObject handle = Ring(mug, "Anse", new Vector3(0.056f, 0.052f, 0f), 0.026f, 0.0075f, material, new Vector3(90f, 0f, 0f));
            handle.transform.localScale = new Vector3(0.85f, 1f, 1.2f);
        }

        /// <summary>Vaisseau spatial en briques, original (aucun set existant copié), monté en cinq groupes.</summary>
        static GameObject BuildShip(Transform parent, Vector3 position, float yaw, float scale,
            out GameObject[] stages, out GameObject glow)
        {
            GameObject ship = Group(parent, "Vaisseau en briques", position, new Vector3(0f, yaw, 0f));
            ship.transform.localScale = Vector3.one * scale;

            Material grey = Mat("brick_grey", "#9A9FA5", 0.5f), white = Mat("brick_white", "#E4E0D6", 0.5f),
                red = Mat("brick_red", "#B5574F", 0.5f), blue = Mat("brick_blue", "#5F7F9E", 0.5f),
                dark = Mat("brick_dark", "#444A52", 0.5f), canopy = Mat("brick_canopy", "#86A9BC", 0.92f);

            stages = new GameObject[5];

            Transform hull = (stages[0] = Group(ship.transform, "1 Coque", Vector3.zero)).transform;
            Brick(hull, -2, 0, -4, 2, 4, grey);
            Brick(hull, 0, 0, -4, 2, 4, grey);
            Brick(hull, -2, 0, 0, 2, 4, grey);
            Brick(hull, 0, 0, 0, 2, 4, grey);
            Brick(hull, -1, 0, 4, 2, 4, grey);

            Transform wings = (stages[1] = Group(ship.transform, "2 Ailes", Vector3.zero)).transform;
            Brick(wings, -6, 0, -3, 4, 4, white);
            Brick(wings, 2, 0, -3, 4, 4, white);
            Brick(wings, -4, 0, 1, 2, 2, white);
            Brick(wings, 2, 0, 1, 2, 2, white);
            Brick(wings, -8, 0, -3, 2, 2, red);
            Brick(wings, 6, 0, -3, 2, 2, red);

            Transform body = (stages[2] = Group(ship.transform, "3 Fuselage", Vector3.zero)).transform;
            Brick(body, -2, 1, -4, 2, 4, white);
            Brick(body, 0, 1, -4, 2, 4, white);
            Brick(body, -1, 1, 0, 2, 4, white);
            Brick(body, -1, 1, 4, 2, 2, red);
            Brick(body, -5, 1, -2, 2, 2, blue);
            Brick(body, 3, 1, -2, 2, 2, blue);

            Transform engines = (stages[3] = Group(ship.transform, "4 Réacteurs", Vector3.zero)).transform;
            Brick(engines, -2, 0, -6, 2, 2, dark);
            Brick(engines, 0, 0, -6, 2, 2, dark);
            Brick(engines, -2, 1, -6, 2, 2, dark);
            Brick(engines, 0, 1, -6, 2, 2, dark);
            Brick(engines, -8, 1, -3, 1, 4, dark);
            Brick(engines, 7, 1, -3, 1, 4, dark);

            Transform cockpit = (stages[4] = Group(ship.transform, "5 Cockpit", Vector3.zero)).transform;
            Brick(cockpit, -1, 2, -4, 2, 4, white);
            Brick(cockpit, -1, 2, 0, 2, 2, canopy);
            Brick(cockpit, -0.5f, 3, -4, 1, 2, red);
            Brick(cockpit, -1, 2, -6, 2, 2, red);

            glow = Group(ship.transform, "Lueur des réacteurs", Vector3.zero);
            Material flame = Mat("engine_glow", "#F2D9A8", 0.3f, 0f, "#F0C27A", 1.8f);
            Cyl(glow.transform, "Tuyère gauche", new Vector3(-1f * Stud, BrickHeight, -6f * Stud), 0.055f, 0.03f, flame, new Vector3(-90f, 0f, 0f), 16);
            Cyl(glow.transform, "Tuyère droite", new Vector3(1f * Stud, BrickHeight, -6f * Stud), 0.055f, 0.03f, flame, new Vector3(-90f, 0f, 0f), 16);
            return ship;
        }

        /// <summary>
        /// Briques éparpillées dans un rectangle (demi-côtés halfX, halfZ autour de center) : chacune tient entière dans
        /// le rectangle, aucune ne traverse sa voisine ni ce que « blocked » signale (point local du parent).
        /// Une brique inclinée est soulevée d'autant : elle ne s'enfonce pas dans son support.
        /// </summary>
        static void ScatterBricks(Transform parent, Vector3 center, float halfX, float halfZ, int count, float tumble,
            System.Func<Vector3, bool> blocked = null)
        {
            Material[] colors =
            {
                Mat("brick_grey", "#9A9FA5", 0.5f), Mat("brick_white", "#E4E0D6", 0.5f), Mat("brick_red", "#B5574F", 0.5f),
                Mat("brick_blue", "#5F7F9E", 0.5f), Mat("brick_dark", "#444A52", 0.5f), Mat("brick_yellow", "#D6B75E", 0.5f)
            };
            var placed = new List<(Vector2 center, Vector2 half, float yaw)>();
            for (int i = 0; i < count; i++)
            {
                int width = random.Next(1, 3), depth = random.Next(1, 3) * 2;
                // Empreinte au sol, avec 6 mm de jeu : deux briques ne se touchent jamais tout à fait.
                var half = new Vector2(width * Stud * 0.5f + 0.006f, depth * Stud * 0.5f + 0.006f);
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    float yaw = Rand(0f, 360f);
                    var spot = new Vector2(center.x + Rand(-halfX, halfX), center.z + Rand(-halfZ, halfZ));
                    if (!Inside(spot, half, yaw, center, halfX, halfZ)) continue;
                    if (blocked != null && Corners(spot, half, yaw).Exists(c => blocked(new Vector3(c.x, center.y, c.y)))) continue;
                    if (placed.Exists(p => Overlap(spot, half, yaw, p.center, p.half, p.yaw))) continue;
                    placed.Add((spot, half, yaw));

                    float tiltX = Rand(-tumble, tumble), tiltZ = Rand(-tumble, tumble);
                    float lift = Mathf.Sin(Mathf.Max(Mathf.Abs(tiltX), Mathf.Abs(tiltZ)) * Mathf.Deg2Rad) * Mathf.Max(half.x, half.y);
                    GameObject brick = Brick(parent, 0, 0, 0, width, depth, colors[random.Next(colors.Length)]);
                    brick.transform.localPosition = new Vector3(spot.x, center.y + lift, spot.y);
                    brick.transform.localEulerAngles = new Vector3(tiltX, yaw, tiltZ);
                    break;
                }
            }
        }

        /// <summary>Coins d'un rectangle tourné (yaw en degrés, sens de Unity) dans le plan xz.</summary>
        static List<Vector2> Corners(Vector2 center, Vector2 half, float yaw)
        {
            float r = yaw * Mathf.Deg2Rad, cos = Mathf.Cos(r), sin = Mathf.Sin(r);
            var ax = new Vector2(cos, -sin) * half.x;
            var az = new Vector2(sin, cos) * half.y;
            return new List<Vector2> { center + ax + az, center + ax - az, center - ax - az, center - ax + az };
        }

        static bool Inside(Vector2 spot, Vector2 half, float yaw, Vector3 center, float halfX, float halfZ)
        {
            foreach (Vector2 c in Corners(spot, half, yaw))
                if (Mathf.Abs(c.x - center.x) > halfX || Mathf.Abs(c.y - center.z) > halfZ) return false;
            return true;
        }

        /// <summary>Deux rectangles tournés se chevauchent-ils ? (axes séparateurs)</summary>
        static bool Overlap(Vector2 a, Vector2 halfA, float yawA, Vector2 b, Vector2 halfB, float yawB)
        {
            List<Vector2> ca = Corners(a, halfA, yawA), cb = Corners(b, halfB, yawB);
            var axes = new[] { ca[0] - ca[1], ca[1] - ca[2], cb[0] - cb[1], cb[1] - cb[2] };
            foreach (Vector2 axis in axes)
            {
                float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
                foreach (Vector2 c in ca) { float d = Vector2.Dot(c, axis); minA = Mathf.Min(minA, d); maxA = Mathf.Max(maxA, d); }
                foreach (Vector2 c in cb) { float d = Vector2.Dot(c, axis); minB = Mathf.Min(minB, d); maxB = Mathf.Max(maxB, d); }
                if (maxA < minB || maxB < minA) return false;
            }
            return true;
        }

        /// <summary>Cadre en pixels : avatar abstrait et symétrique, façon identicon (aucune collection existante copiée).</summary>
        static GameObject PixelFrame(Transform parent, Vector3 position, float yaw)
        {
            GameObject frame = Group(parent, "Cadre NFT", position, new Vector3(0f, yaw, 0f));
            Box(frame.transform, "Cadre", Vector3.zero, new Vector3(1.04f, 1.04f, 0.06f), Mat("cute_wood_dark", CuteWoodDark, 0.3f), 0.028f);
            Box(frame.transform, "Fond", new Vector3(0f, 0f, -0.025f), new Vector3(0.88f, 0.88f, 0.02f), Mat("px_bg", "#1B1E24", 0.3f), 0.005f);

            Material[] palette =
            {
                Mat("px_teal", "#6FA8A0", 0.3f, 0f, "#6FA8A0", 0.3f),
                Mat("px_violet", "#8F84BC", 0.3f, 0f, "#8F84BC", 0.3f),
                Mat("px_amber", "#D2A862", 0.3f, 0f, "#D2A862", 0.3f),
                Mat("px_white", "#DAD6CC", 0.3f, 0f, "#DAD6CC", 0.2f)
            };
            const int grid = 8;
            const float cell = 0.1f;
            for (int y = 0; y < grid; y++)
            {
                for (int x = 0; x < grid / 2; x++)
                {
                    bool filled = random.NextDouble() < (y > 0 && y < 7 ? 0.62 : 0.3);
                    if (!filled) continue;
                    Material material = palette[random.Next(palette.Length)];
                    float py = (y - grid * 0.5f + 0.5f) * cell;
                    float px = (x + 0.5f) * cell;
                    var size = new Vector3(cell - 0.008f, cell - 0.008f, 0.02f);
                    Box(frame.transform, "Pixel", new Vector3(-px, py, -0.04f), size, material, 0.008f);
                    Box(frame.transform, "Pixel", new Vector3(px, py, -0.04f), size, material, 0.008f);
                }
            }
            return frame;
        }

        static GameObject Racket(Transform parent, Vector3 position, Vector3 euler)
        {
            GameObject racket = Group(parent, "Raquette de tennis", position, euler);
            Transform t = racket.transform;
            Material grip = Mat("grip_dark", "#33373E", 0.2f), frame = Mat("racket_frame", CuteYellow, 0.4f);
            // Manche octogonal : capuchon, grip enroulé et sa bague, puis le col.
            Puck(t, "Capuchon", new Vector3(0f, 0.022f, 0f), 0.022f, 0.02f, 0.006f, grip, null, 8);
            Cyl(t, "Grip", new Vector3(0f, 0.04f, 0f), 0.0195f, 0.26f, grip, null, 8);
            Cyl(t, "Bague", new Vector3(0f, 0.295f, 0f), 0.021f, 0.012f, grip, null, 8);
            Cyl(t, "Manche", new Vector3(0f, 0.3f, 0f), 0.016f, 0.235f, frame, null, 8);
            // Cœur ouvert : deux branches qui s'écartent du manche jusqu'au tamis.
            var throat = new Vector3(0f, 0.52f, 0f);
            foreach (float side in new[] { -1f, 1f })
            {
                var end = new Vector3(0f, 0.6625f, side * 0.09f);
                Vector3 arm = end - throat;
                Box(t, "Branche", (throat + end) * 0.5f, new Vector3(0.024f, arm.magnitude + 0.02f, 0.016f), frame, 0.006f,
                    new Vector3(Mathf.Atan2(arm.z, arm.y) * Mathf.Rad2Deg, 0f, 0f));
            }
            // Tamis ovale (anneau étiré), cordage croisé en fines barres tendues jusqu'au cadre.
            GameObject head = Ring(t, "Tamis", new Vector3(0f, 0.8f, 0f), 0.16f, 0.02f, frame, new Vector3(0f, 0f, 90f));
            head.transform.localScale = new Vector3(1.1f, 1.2f, 0.9f);
            Mesh bed = CachedMesh("racket_string_bed", () => MeshLib.BarGrid(0.126f, 0.156f, 0.0145f, 0.0022f, true));
            Shape(t, "Cordage", bed, Mat("racket_strings", "#F3EFE4", 0.15f), new Vector3(0f, 0.8f, 0f), new Vector3(0f, 90f, 0f));
            return racket;
        }

        static GameObject Dumbbell(Transform parent, Vector3 position, float yaw)
        {
            GameObject dumbbell = Group(parent, "Haltère", position, new Vector3(0f, yaw, 0f));
            Transform t = dumbbell.transform;
            Material steel = Mat("cute_metal", CuteMetal, 0.5f, 0.3f), plate = Mat("plate_dark", "#3B414B", 0.35f),
                grip = Mat("grip_dark", "#33373E", 0.2f);
            var sideways = new Vector3(0f, 0f, -90f);
            const float y = 0.08f;
            // Base d'une pièce posée le long de x, de « from » à « from + width » (côté +1) ou en miroir (côté -1).
            Vector3 At(float side, float from, float width) => new Vector3(side > 0f ? from : -(from + width), y, 0f);
            Cyl(t, "Barre", new Vector3(-0.17f, y, 0f), 0.014f, 0.34f, steel, sideways, 14);
            Cyl(t, "Poignée", new Vector3(-0.075f, y, 0f), 0.019f, 0.15f, grip, sideways, 16);
            foreach (float side in new[] { -1f, 1f })
            {
                // Du centre vers l'extérieur : bague, grand disque, petit disque, écrou de serrage.
                Cyl(t, "Bague", At(side, 0.078f, 0.012f), 0.026f, 0.012f, steel, sideways, 20);
                Puck(t, "Grand disque", At(side, 0.09f, 0.032f), 0.08f, 0.032f, 0.008f, plate, sideways, 32);
                Puck(t, "Petit disque", At(side, 0.123f, 0.026f), 0.066f, 0.026f, 0.007f, plate, sideways, 32);
                Puck(t, "Écrou", At(side, 0.149f, 0.019f), 0.03f, 0.019f, 0.006f, steel, sideways, 20);
            }
            return dumbbell;
        }

        static GameObject Watch(Transform parent, Vector3 position, float yaw)
        {
            GameObject watch = Group(parent, "Montre", position, new Vector3(0f, yaw, 0f));
            Transform t = watch.transform;
            Material steel = Mat("cute_metal", CuteMetal, 0.5f, 0.3f), hands = Mat("watch_hands", "#ECE6D8", 0.6f, 0.4f);
            var toRoom = new Vector3(-90f, 0f, 0f);
            Box(t, "Présentoir", new Vector3(0f, 0.06f, 0.02f), new Vector3(0.12f, 0.12f, 0.09f), Mat("cute_wood_dark", CuteWoodDark, 0.3f), 0.03f);
            Box(t, "Bracelet", new Vector3(0f, 0.1f, -0.03f), new Vector3(0.036f, 0.17f, 0.012f), Mat("strap", "#5A4A40", 0.3f), 0.005f);
            Box(t, "Boucle", new Vector3(0f, 0.032f, -0.037f), new Vector3(0.042f, 0.012f, 0.005f), steel, 0.002f);
            // Boîtier, cornes qui tiennent le bracelet, couronne de remontoir, lunette et cadran.
            Puck(t, "Boîtier", new Vector3(0f, 0.11f, -0.035f), 0.038f, 0.014f, 0.006f, steel, toRoom, 32);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sy in new[] { -1f, 1f })
                    Box(t, "Corne", new Vector3(sx * 0.013f, 0.11f + sy * 0.039f, -0.041f), new Vector3(0.008f, 0.016f, 0.01f), steel, 0.003f);
            Cyl(t, "Couronne", new Vector3(0.036f, 0.11f, -0.042f), 0.0045f, 0.007f, steel, new Vector3(0f, 0f, -90f), 12);
            Ring(t, "Lunette", new Vector3(0f, 0.11f, -0.049f), 0.034f, 0.0045f, steel, new Vector3(90f, 0f, 0f));
            Cyl(t, "Cadran", new Vector3(0f, 0.11f, -0.048f), 0.031f, 0.003f, Mat("dial", "#2F3B4C", 0.8f), toRoom, 32);
            void Hand(string name, float length, float width, float angle)
            {
                var direction = new Vector3(-Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0f);
                Box(t, name, new Vector3(0f, 0.11f, -0.0518f) + direction * (length * 0.5f), new Vector3(width, length, 0.0012f), hands, 0.0005f,
                    new Vector3(0f, 0f, angle));
            }
            Hand("Aiguille des heures", 0.016f, 0.0035f, 60f);
            Hand("Aiguille des minutes", 0.024f, 0.0025f, -60f);
            return watch;
        }
    }
}
