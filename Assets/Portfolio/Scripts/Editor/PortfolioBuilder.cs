using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Portfolio.EditorTools
{
    /// <summary>
    /// Construit toute la scène du portfolio par code : trois chambres meublées avec le paquet
    /// « Cute Furniture » d'ithappy, objets complémentaires, matériaux, lumières, post-traitement, interface.
    /// Menu « Portfolio > Reconstruire la scène ».
    /// Attention : la reconstruction remplace la scène et le dossier Generated.
    /// </summary>
    public static partial class PortfolioBuilder
    {
        public const string Root = "Assets/Portfolio";
        public const string Generated = Root + "/Generated";
        public const string ScenePath = Root + "/Scenes/Portfolio.unity";
        public const string CuteFolder = "Assets/ithappy/Cute_Furniture_Free";

        const float Stud = 0.08f;
        const float BrickHeight = 0.096f;
        // Chambres très espacées : depuis l'une, on ne voit jamais le bord de la voisine.
        const float RoomSpacing = 40f;

        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static Shader plasticShader, screenShader, shaftShader, skyShader, dustShader;

        // Texture calculée par le shader selon le matériau : 1 parquet, 2 veinage du bois, 3 tissu, 4 peinture murale,
        // 5 mousse acoustique, 6 plastique des briques, 7 tapis.
        static readonly Dictionary<string, int> Surfaces = new Dictionary<string, int>
        {
            { "r1_floor", 1 }, { "r2_floor", 1 }, { "r3_floor", 1 },
            { "r1_wood", 2 }, { "r1_wood_light", 2 }, { "r2_desk", 2 }, { "r3_oak", 2 }, { "kit_wood", 2 },
            { "kit_wood_dark", 2 }, { "trunk", 2 }, { "cute_wood", 2 }, { "cute_wood_light", 2 }, { "cute_wood_dark", 2 },
            { "r2_shelf", 2 },
            { "r1_rug", 7 }, { "r1_rug_light", 7 }, { "r1_blanket", 3 }, { "r1_cushion", 3 },
            { "mattress", 3 }, { "pillow", 3 }, { "r2_rug", 7 }, { "r2_rug_light", 7 }, { "r2_blanket", 3 },
            { "r2_mattress", 3 }, { "r2_pillow", 3 }, { "r2_beanbag", 3 }, { "r2_chair", 3 }, { "r3_rug", 7 },
            { "r3_rug_stripe", 7 }, { "r3_sage", 3 }, { "r3_chair", 3 }, { "gym_bag", 3 }, { "cork", 3 },
            { "kit_fabric", 3 }, { "kit_fabric_dark", 3 }, { "kit_fabric_blue", 3 },
            { "r1_wall", 4 }, { "r2_wall", 4 }, { "r3_wall", 4 }, { "socle", 4 },
            { "r2_foam", 5 }, { "r3_foam", 5 },
            { "brick_grey", 6 }, { "brick_white", 6 }, { "brick_red", 6 }, { "brick_blue", 6 }, { "brick_dark", 6 },
            { "brick_yellow", 6 }
        };
        static System.Random random;

        [MenuItem("Portfolio/Reconstruire la scène")]
        public static void BuildAll()
        {
            meshes.Clear();
            materials.Clear();
            random = new System.Random(7);

            plasticShader = FindShader("Portfolio/BrickPlastic");
            screenShader = FindShader("Portfolio/Screen");
            shaftShader = FindShader("Portfolio/LightShaft");
            skyShader = FindShader("Portfolio/Sky");
            dustShader = FindShader("Portfolio/Dust");

            AssetDatabase.DeleteAsset(Generated);
            Directory.CreateDirectory(Generated + "/Materials");
            Directory.CreateDirectory(Generated + "/Profiles");
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();

            SetupPipeline();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Les reflets viennent des sondes posées dans chaque chambre (BakeReflections).
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            // Brouillard lointain : la maquette reste nette, seul le vide autour se fond dans le fond.
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 80f;

            var sunObject = new GameObject("Soleil");
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            // Ombre pleine : c'est la lumière ambiante et les rebonds qui l'éclaircissent, comme dans une vraie pièce.
            sun.shadowStrength = 1f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.3f;

            var cameraObject = new GameObject("Caméra");
            cameraObject.tag = "MainCamera";
            Camera cam = cameraObject.AddComponent<Camera>();
            // Champ d'un regard humain un peu large : depuis le coin de la pièce, on embrasse toute la chambre.
            cam.fieldOfView = 56f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = true;
            var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            // Le MSAA du pipeline lisse déjà les arêtes ; le FXAA en plus floutait toutes les textures.
            cameraData.antialiasing = AntialiasingMode.None;
            cameraObject.AddComponent<AudioListener>();
            CameraRig rig = cameraObject.AddComponent<CameraRig>();
            rig.cam = cam;
            rig.fieldOfView = cam.fieldOfView;
            // Dans la pièce : le pointeur fait tourner un peu la tête, et l'on fait quelques pas vers l'objet présenté.
            rig.parallax = 0.22f;
            rig.focusPull = 0.62f;
            rig.focusZoom = 0.38f;
            rig.focusShift = 0.12f;
            rig.transitionPullBack = 0.04f;
            rig.transitionRise = 0.25f;

            cuteModels.Clear();
            RoomController[] rooms =
            {
                BuildChildRoom(0),
                BuildTeenRoom(1),
                BuildAdultRoom(2)
            };

            // Halo (bloom) volontairement discret : les lampes et les fenêtres ne doivent pas éblouir.
            Volume[] volumes =
            {
                // Une ambiance marquée par âge : matin pastel, nuit néon, coucher de soleil doré.
                // Expositions relevées pour la courbe ACES, plus sombre que la courbe neutre dans les tons moyens.
                // Ombres teintées à peine (plus de gris-bleu délavé), contraste un peu plus franc, vignette légère.
                MakeVolume(0, "Enfant", 0.25f, 12f, 8f, 12f, 0.18f, 0.14f, "#8A8478", "#A08C6C"),
                MakeVolume(1, "Ado", 0.9f, -4f, -10f, 14f, 0.4f, 0.22f, "#5E5482", "#8FA0A6"),
                MakeVolume(2, "Jeune adulte", 0.15f, 8f, 18f, 14f, 0.2f, 0.18f, "#8A7A72", "#B08A5E")
            };

            var directorObject = new GameObject("Directeur");
            PortfolioDirector director = directorObject.AddComponent<PortfolioDirector>();
            director.rooms = rooms;
            director.rig = rig;
            director.sun = sun;
            director.cam = cam;
            director.volumes = volumes;
            director.ui = BuildInterface();
            var outline = new Material(FindShader("Portfolio/Outline")) { name = "outline" };
            director.outline = Register("outline", outline);
            // Son de la construction en briques (chambre d'enfant) : c'est le seul son du portfolio.
            director.sfx = directorObject.AddComponent<AudioSource>();
            director.sfx.playOnAwake = false;
            director.sfx.spatialBlend = 0f;
            director.brickClicks = BrickAudio.Clicks();
            director.brickFinish = BrickAudio.Finish();

            SaveMeshes();
            BakeReflections(director);
            director.PreviewRoom(0);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[Portfolio] Scène construite : {meshes.Count} maillages, {materials.Count} matériaux.");
        }

        static Shader FindShader(string name)
        {
            Shader shader = Shader.Find(name);
            if (!shader) throw new System.InvalidOperationException("Shader introuvable : " + name);
            return shader;
        }

        // ------------------------------------------------------------------ Rendu

        static void SetupPipeline()
        {
            Directory.CreateDirectory(Root + "/Settings");
            string rendererPath = Root + "/Settings/Portfolio_Renderer.asset";
            string pipelinePath = Root + "/Settings/Portfolio_RP.asset";
            AssetDatabase.DeleteAsset(rendererPath);
            AssetDatabase.DeleteAsset(pipelinePath);
            AssetDatabase.CopyAsset("Assets/Settings/PC_Renderer.asset", rendererPath);
            AssetDatabase.CopyAsset("Assets/Settings/PC_RPAsset.asset", pipelinePath);

            var rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
            var renderer = new SerializedObject(rendererData);
            // Forward classique : même rendu dans l'éditeur et dans le navigateur (WebGL 2).
            renderer.FindProperty("m_RenderingMode").intValue = 0;
            renderer.ApplyModifiedPropertiesWithoutUndo();

            // Occlusion ambiante : ombres de contact sous les meubles et dans les angles.
            foreach (ScriptableRendererFeature feature in rendererData.rendererFeatures)
            {
                if (!feature || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                var occlusion = new SerializedObject(feature);
                SerializedProperty settings = occlusion.FindProperty("m_Settings");
                if (settings == null) continue;
                // Réglée pour une caméra dans la pièce : de près, une occlusion plus forte tache les murs de halos.
                // Rayon court et intensité modérée : ombres de contact nettes, sans halo gris autour des objets
                // ni voile sur les murs (le « grisonnement » d'une occlusion trop large).
                SetFloat(settings, "Intensity", 0.45f);
                SetFloat(settings, "Radius", 0.16f);
                SetFloat(settings, "DirectLightingStrength", 0.12f);
                SetFloat(settings, "Falloff", 60f);
                // Échantillonnage élevé : occlusion sans grain sur les grands murs unis.
                SetInt(settings, "Samples", 0);
                SetInt(settings, "BlurQuality", 0);
                occlusion.ApplyModifiedPropertiesWithoutUndo();
                feature.SetActive(true);
                EditorUtility.SetDirty(feature);
            }

            var pipelineAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            var pipeline = new SerializedObject(pipelineAsset);
            pipeline.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
            pipeline.FindProperty("m_SupportsHDR").boolValue = true;
            pipeline.FindProperty("m_MSAA").intValue = 4;
            pipeline.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 8;
            pipeline.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
            // La caméra regarde la maquette de 16 m : toute la chambre tient sous 30 m, ombres comprises.
            pipeline.FindProperty("m_ShadowDistance").floatValue = 32f;
            pipeline.FindProperty("m_ShadowCascadeCount").intValue = 2;
            pipeline.FindProperty("m_Cascade2Split").floatValue = 0.55f;
            pipeline.FindProperty("m_ReflectionProbeBlending").boolValue = true;
            pipeline.FindProperty("m_ReflectionProbeBoxProjection").boolValue = true;
            pipeline.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            pipeline.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 2048;
            pipeline.FindProperty("m_SoftShadowsSupported").boolValue = true;
            pipeline.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            GraphicsSettings.defaultRenderPipeline = pipelineAsset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipelineAsset;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        static void SetFloat(SerializedProperty parent, string name, float value)
        {
            SerializedProperty property = parent.FindPropertyRelative(name);
            if (property != null) property.floatValue = value;
        }

        static void SetInt(SerializedProperty parent, string name, int value)
        {
            SerializedProperty property = parent.FindPropertyRelative(name);
            if (property != null) property.intValue = value;
        }

        static Volume MakeVolume(int index, string label, float exposure, float saturation, float temperature,
            float contrast, float bloom, float vignette, string shadowTint, string highlightTint)
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, $"{Generated}/Profiles/Ambiance_{index + 1}.asset");

            var tonemapping = AddOverride<Tonemapping>(profile);
            // Courbe filmique : hautes lumières qui se fondent doucement vers le blanc, comme sur une photo.
            tonemapping.mode.value = TonemappingMode.ACES;

            var bloomOverride = AddOverride<Bloom>(profile);
            bloomOverride.threshold.value = 1.1f;
            bloomOverride.intensity.value = bloom;
            // Halo resserré : un halo large voilait toute l'image d'un gris laiteux.
            bloomOverride.scatter.value = 0.5f;

            var color = AddOverride<ColorAdjustments>(profile);
            color.postExposure.value = exposure;
            color.saturation.value = saturation;
            color.contrast.value = contrast;

            var balance = AddOverride<WhiteBalance>(profile);
            balance.temperature.value = temperature;

            // Ombres et hautes lumières teintées différemment : l'image gagne en profondeur sans saturer.
            var toning = AddOverride<SplitToning>(profile);
            toning.shadows.value = Hex(shadowTint);
            toning.highlights.value = Hex(highlightTint);
            toning.balance.value = -10f;

            var vignetteOverride = AddOverride<Vignette>(profile);
            vignetteOverride.intensity.value = vignette;
            vignetteOverride.smoothness.value = 0.45f;

            EditorUtility.SetDirty(profile);

            var volumeObject = new GameObject("Ambiance " + label);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = index;
            volume.weight = index == 0 ? 1f : 0f;
            volume.sharedProfile = profile;
            return volume;
        }

        /// <summary>
        /// Une sonde de réflexion par chambre, calculée avec l'éclairage de cette chambre : reflets de la fenêtre
        /// sur le parquet, de la pièce dans les écrans, les métaux et les vernis. La projection en boîte cale
        /// les reflets sur les murs réels.
        /// </summary>
        static void BakeReflections(PortfolioDirector director)
        {
            // Sans cela, les shaders encore en compilation seraient capturés en cyan.
            ShaderUtil.allowAsyncCompilation = false;
            for (int i = 0; i < director.rooms.Length; i++)
            {
                RoomController room = director.rooms[i];
                GameObject go = Group(room.transform, "Reflets", new Vector3(0f, 1.4f, 0.3f));
                ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Custom;
                // Boîte du sol (y = 0) au haut des murs, du mur gauche au mur du fond.
                probe.center = new Vector3(-0.05f, 0.6f, -0.25f);
                probe.size = new Vector3(8.2f, 4f, 6.6f);
                probe.boxProjection = true;
                probe.blendDistance = 0.4f;
                probe.resolution = 256;
                probe.hdr = true;
                probe.nearClipPlane = 0.05f;
                probe.farClipPlane = 25f;
                // Fond de la sonde : ce qu'on verrait par la fenêtre ou hors de la pièce, teinté par l'ambiance.
                probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
                probe.backgroundColor = Color.Lerp(room.ambientSky, room.ambientEquator, 0.5f) * 0.8f;

                // Chambre terminée et seule allumée : tout ce qui apparaîtra pendant la visite s'y reflète déjà.
                director.PreviewRoom(i);
                string path = $"{Generated}/Reflets_{i + 1}.exr";
                if (!UnityEditor.Lightmapping.BakeReflectionProbe(probe, path))
                    throw new System.InvalidOperationException("Échec du calcul de la sonde de réflexion : " + path);
                AssetDatabase.ImportAsset(path);
                probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            }
        }

        static T AddOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(true);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // ------------------------------------------------------------------ Interface

        static PortfolioUI BuildInterface()
        {
            string panelPath = Generated + "/PortfolioPanel.asset";
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "/UI/PortfolioTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            AssetDatabase.CreateAsset(panel, panelPath);

            var uiObject = new GameObject("Interface");
            UIDocument document = uiObject.AddComponent<UIDocument>();
            document.panelSettings = panel;
            PortfolioUI ui = uiObject.AddComponent<PortfolioUI>();
            ui.styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "/UI/Portfolio.uss");
            ui.ownerName = "Mathieu Negre";
            ui.tagline = "Étudiant data et IA · futur data analyst crypto et fintech";
            ui.introText = "Étudiant en data et IA, je cherche un stage de data analyst dans la crypto ou la fintech. "
                           + "Trois chambres, trois âges : de l'enfant qui assemble ses premières briques au vainqueur du "
                           + "hackathon Brauman & K. Entre, et assemble mon parcours pièce par pièce.";
            ui.contactText = "Étudiant en **e:Bachelor IA appliquée au business et à la finance** à l'Eugenia School, je cherche "
                             + "un **e:stage de data analyst** dans la **c:crypto** ou la **c:fintech**, sur les deux derniers mois "
                             + "de l'année scolaire : le dernier mois de cours et le premier mois de l'été. **c:SQL**, **c:Python**, "
                             + "collecte de données et suivi des marchés depuis l'âge de 13 ans : si mon parcours vous parle, "
                             + "écrivons la prochaine pièce ensemble.";
            // Niveaux sur 5, d'après les projets réels (dépôts GitHub, LinkedIn) : en apprentissage, utilisés en projet.
            ui.skills = new[]
            {
                new SkillLevel { group = "Data", name = "SQL et PostgreSQL (Supabase, PostGIS)", level = 3 },
                new SkillLevel { group = "Data", name = "Collecte et nettoyage de données", level = 3 },
                new SkillLevel { group = "Data", name = "Google Sheets", level = 3 },
                new SkillLevel { group = "Data", name = "Python (bots de scraping, collecte)", level = 2 },
                new SkillLevel { group = "Marchés", name = "Crypto et Web3 (marchés, analyse de projets)", level = 4 },
                new SkillLevel { group = "Marchés", name = "Trading algorithmique (bot, backtesting)", level = 2 },
                new SkillLevel { group = "IA et développement", name = "IA générative et développement assisté par IA (Claude Code)", level = 4 },
                new SkillLevel { group = "Langues", name = "Anglais", level = 4, note = "B2 - C1" }
            };
            // Uniquement ce que raconte le portfolio : rien d'inventé.
            ui.sheet = new[]
            {
                new SheetSection { title = "FORMATION", logo = Picture("eugenia_logo.png"), lines = new[]
                {
                    "**e:Bachelor IA appliquée au business et à la finance**, Eugenia School (depuis août 2026) : data et IA au service de l'entreprise",
                    "**e:Formation Immersion IA, Finance & Business**, Albert School (juillet 2025)",
                    "Bac général, lycée Hoche (Versailles), spécialités mathématiques et SVT"
                } },
                // D'après le programme officiel du Bachelor (eugeniaschool.com, consulté en décembre 2026) :
                // ce qui est en cours, puis ce qui est au programme. Rien n'est présenté comme acquis.
                new SheetSection { title = "CE QUE J'APPRENDS À EUGENIA", lines = new[]
                {
                    "**e:En cours, 1re année** : **c:Python** (fondamentaux, scripts), **c:SQL** (requêtes, agrégations), "
                    + "**c:statistiques appliquées**, structuration et visualisation de données",
                    "IA et automatisation : **c:LLM et prompting** (Cursor, Claude, ChatGPT), premier **c:workflow automatisé** "
                    + "et premier **c:agent IA** en no-code",
                    "Business : prise de parole, pitch, personal branding, marketing digital ; un **p:projet en entreprise** dès le 1er semestre",
                    "**e:Au programme** : SQL avancé et Tableau, **c:data storytelling** et KPIs, **c:analyse financière** "
                    + "(bilan, P&L, cash flow), automatisation et **c:scraping en Python**, API et connexions aux LLM",
                    "**e:En 2e année** : **c:Power BI**, IA analytique, Python avancé, **c:agents IA**, **c:RAG**, déploiement "
                    + "de systèmes IA, business plan et finance entrepreneuriale",
                    "Pédagogie : bootcamps en sprint sur des cas réels d'entreprise, **n:3 à 5 hackathons** par an, "
                    + "**n:6 semaines** de stage en fin de 1re année"
                } },
                new SheetSection { title = "COMPÉTENCES TECHNIQUES", lines = new[]
                {
                    "Data : **c:SQL**, **c:Python**, **c:Google Sheets** ; bases **c:Supabase** et **c:PostGIS**",
                    "Collecte et nettoyage : **c:bots de scraping en Python** (sites de promoteurs, extranets, bases de données), **c:dédoublonnage**",
                    "IA : analyser, explorer et construire avec des outils d'IA (**c:Claude Code**, agents, **c:Perplexity**)",
                    "Marchés : suivi des **c:cryptomonnaies** depuis l'âge de 13 ans, analyse de projets Web3 et NFT",
                    "Trading algorithmique : conception d'un **p:bot de trading** (projet personnel en pause), **c:backtesting** et paper trading",
                    "Développement : **p:Ahla**, une appli d'apprentissage du libanais"
                } },
                new SheetSection { title = "EXPÉRIENCES", lines = new[]
                {
                    "**n:Vainqueurs** du **e:hackathon Brauman & K** (novembre 2026), responsable data du projet **p:Passerelle** : "
                    + "bots de scraping en Python, **n:2 000 euros**, outil déployé dans l'entreprise, contrat de développement, "
                    + "place prioritaire en stage et alternance",
                    "**e:Vice-président de l'antenne AES, Kryptosphere** (depuis novembre 2026) : équipe, administratif, événements, partenariats",
                    "**n:5e place**, **e:Hack the Feed** : data analyst et builder, analyse de vidéos des réseaux sociaux "
                    + "avec Python, des agents d'IA et Perplexity",
                    "**e:Staff, hackathon Secure Horizons** : **n:36 heures**, **n:130 participants**, projets IA, cybersécurité et blockchain",
                    "**e:BIG de Bpifrance** : rencontres avec des entrepreneurs et des acteurs de l'innovation"
                } },
                new SheetSection { title = "QUALITÉS", lines = new[]
                {
                    "**q:Rigueur** et **q:patience** : suivre un plan jusqu'au bout",
                    "**q:Discipline** et **q:endurance** : natation à très bon niveau, musculation",
                    "**q:Esprit d'initiative** : créer les opportunités plutôt que les attendre"
                } },
                new SheetSection { title = "CENTRES D'INTÉRÊT", lines = new[]
                {
                    "Crypto et Web3, jeux vidéo, informatique",
                    "Tennis, natation, musculation, montres"
                } }
            };
            ui.email = "mathieu.negre78@gmail.com";
            ui.linkedinUrl = "https://www.linkedin.com/in/mathieu-negre-671025374/";
            ui.githubUrl = "https://github.com/mathieuthomasnegre-byte";
            ui.photo = Picture("photo_profil.png");
            ui.highlights = new[]
            {
                new Highlight { value = "1re", label = "place au hackathon Brauman & K, novembre 2026" },
                new Highlight { value = "2 000 €", label = "gagnés avec Passerelle, outil déployé dans l'entreprise" },
                new Highlight { value = "58 651", label = "lots dans la base de données de Passerelle" },
                new Highlight { value = "5e", label = "place à Hack the Feed" }
            };
            ui.projects = new[]
            {
                new ProjectEntry
                {
                    title = "Passerelle",
                    context = "HACKATHON BRAUMAN & K · NOVEMBRE 2026 · 1RE PLACE · RESPONSABLE DATA",
                    body = "**n:Vainqueurs du hackathon** : l'outil est **e:déployé chez Brauman & K** avec un **e:contrat de développement "
                           + "et d'amélioration**, **n:2 000 euros** et une place prioritaire en stage et alternance. Passerelle est un "
                           + "copilote pour les commerciaux : il transforme les notes d'un premier rendez-vous en fiche besoin et propose "
                           + "les biens neufs qui y répondent, sans rien inventer. Mon rôle de **e:responsable data** : des **c:bots de "
                           + "scraping en Python** sur les sites et extranets de promoteurs et sur d'autres bases, pour remplir la "
                           + "**e:base de données** (**c:Supabase**, **c:PostGIS**), puis le **c:dédoublonnage** des biens. En équipe de "
                           + "**n:4** : **n:58 651 lots** dans **n:6 159 résidences**.",
                    tags = new[] { "Python", "Scraping", "SQL", "Supabase", "PostGIS", "IA" },
                    image = Picture("passerelle.png")
                },
                new ProjectEntry
                {
                    title = "Hack the Feed",
                    context = "HACKATHON · CINQUIÈME PLACE · DATA ANALYST ET BUILDER",
                    body = "**n:5e place**. Notre équipe fait ressortir les vrais sujets qui préoccupent les Français, au-delà des débats "
                           + "de plateau, en **c:analysant des vidéos** publiées sur les réseaux sociaux. Mon rôle : construire vite avec "
                           + "les outils du moment (**c:Python**, des **c:agents d'IA**, **c:Perplexity** et la recherche web), en "
                           + "m'adaptant à chacun pour livrer un résultat propre et professionnel.",
                    tags = new[] { "Data", "Python", "Agents IA", "Réseaux sociaux" },
                    image = Picture("hack_the_feed.png"),
                    linkLabels = new[] { "Voir le projet" },
                    linkUrls = new[] { "https://data-to-delightful-discovery.lovable.app" }
                },
                new ProjectEntry
                {
                    title = "Ahla, apprendre le libanais",
                    context = "PROJET PERSONNEL · EN COURS",
                    body = "Une appli web d'**p:apprentissage du libanais**, une langue qui compte pour moi : prototype en ligne, code public.",
                    tags = new[] { "JavaScript", "Appli web", "Langues" },
                    image = Picture("ahla.png"),
                    linkLabels = new[] { "Essayer l'appli", "Code sur GitHub" },
                    linkUrls = new[] { BuildTools.LebaneseAppUrl, "https://github.com/mathieuthomasnegre-byte/ahla-apprendre-libanais" }
                },
                new ProjectEntry
                {
                    title = "Bot de trading",
                    context = "PROJET PERSONNEL · EN PAUSE",
                    body = "Un projet secondaire, en pause pour l'instant : un bot qui relie données financières et automatisation, "
                           + "testé en **c:backtesting** et en **c:paper trading**. Pas d'argent réel tant que la stratégie n'a pas fait "
                           + "ses preuves sur les données.",
                    tags = new[] { "Python", "Marchés", "Backtesting" }
                },
                new ProjectEntry
                {
                    title = "Ce portfolio",
                    context = "PROJET PERSONNEL · UNITY ET WEBGL",
                    body = "Trois chambres en 3D construites par script en **c:C#**, exportées pour le web : mon parcours à assembler pièce par pièce.",
                    tags = new[] { "Unity", "C#", "WebGL" },
                    linkLabels = new[] { "Code sur GitHub" },
                    linkUrls = new[] { "https://github.com/mathieuthomasnegre-byte/portfolio-3d-unity" }
                }
            };
            ui.cvUrl = "";

            var eventObject = new GameObject("EventSystem");
            eventObject.AddComponent<EventSystem>();
            eventObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            return ui;
        }

        // ------------------------------------------------------------------ Matériaux

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color color);
            return color;
        }

        static Material Mat(string name, string hex, float smoothness = 0.35f, float metallic = 0f,
            string emissionHex = null, float emission = 0f)
        {
            if (materials.TryGetValue(name, out Material existing)) return existing;
            var material = new Material(plasticShader) { name = name };
            material.SetColor("_BaseColor", Hex(hex));
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            // Métaux : micro-rayures et brillance inégale plus marquées, comme un objet manipulé.
            if (metallic > 0f) material.SetFloat("_MicroDetail", 0.8f);
            // Pas de liseré sur les matières dures : leurs bords brillent par les reflets de la pièce (sondes).
            material.SetFloat("_RimStrength", 0f);
            if (emissionHex != null) material.SetColor("_EmissionColor", Hex(emissionHex) * emission);
            // Dégradé vertical peint, comme le nuancier des modèles ithappy ; à peine marqué sur les murs.
            material.SetFloat("_Gradient", 0.24f);
            if (Surfaces.TryGetValue(name, out int surface))
            {
                material.SetFloat("_Surface", surface);
                // Le tissu accroche la lumière rasante : reflet velouté sur les bords.
                if (surface == 3) material.SetFloat("_RimStrength", 0.22f);
                if (surface == 1) material.SetFloat("_Gradient", 0f);
                if (surface == 4) material.SetFloat("_Gradient", 0.1f);
                // Matières franches : veinage du bois, trame du tissu et grain d'enduit bien visibles, pour des objets
                // qui ont du caractère plutôt qu'un plastique lisse.
                if (surface == 2) material.SetFloat("_SurfaceStrength", 1f);
                if (surface == 3) material.SetFloat("_SurfaceStrength", 0.95f);
                if (surface == 4) material.SetFloat("_SurfaceStrength", 1f);
                if (surface == 5) material.SetFloat("_SurfaceStrength", 1f);
                // Parquet vitrifié et bois des meubles vernis : une couche de reflets nets par-dessus.
                // Vernis satiné : plus net, il scintillerait sur les joints des lames sous le soleil.
                if (surface == 1) ClearCoat(material, 0.45f, 0.76f);
                if (surface == 2) ClearCoat(material, 0.3f, 0.8f);
                // Briques : plastique injecté, reflets nets et francs comme sur de vraies pièces neuves.
                if (surface == 6)
                {
                    material.SetFloat("_Smoothness", 0.62f);
                    material.SetFloat("_Gradient", 0.08f);
                    ClearCoat(material, 0.55f, 0.9f);
                }
                // Tapis : laine mate, reflet velouté sur les bords, aucun dégradé peint.
                if (surface == 7)
                {
                    material.SetFloat("_RimStrength", 0.28f);
                    material.SetFloat("_Gradient", 0f);
                    material.SetFloat("_SurfaceStrength", 1f);
                }
            }
            // Rideaux et abat-jour laissent passer la lumière qui les éclaire par derrière.
            // Rideaux unis et doux comme la literie du paquet : dégradé peint et reflet velouté sur les plis.
            if (name.EndsWith("_curtain"))
            {
                material.SetFloat("_Transmission", 0.55f);
                material.SetFloat("_RimStrength", 0.2f);
            }
            if (name.StartsWith("shade_")) material.SetFloat("_Transmission", 0.7f);
            return Register(name, material);
        }

        static void ClearCoat(Material material, float mask, float smoothness)
        {
            material.SetFloat("_ClearCoatOn", 1f);
            material.EnableKeyword("_CLEARCOAT");
            material.SetFloat("_ClearCoatMask", mask);
            material.SetFloat("_ClearCoatSmoothness", smoothness);
        }

        static Material ScreenMat(string name, int mode, string background, string colorA, string colorB, float intensity)
        {
            if (materials.TryGetValue(name, out Material existing)) return existing;
            var material = new Material(screenShader) { name = name };
            material.SetFloat("_Mode", mode);
            material.SetFloat("_Power", 1f);
            material.SetColor("_BgColor", Hex(background));
            material.SetColor("_ColorA", Hex(colorA));
            material.SetColor("_ColorB", Hex(colorB));
            material.SetFloat("_Intensity", intensity);
            return Register(name, material);
        }

        static Material Register(string name, Material material)
        {
            AssetDatabase.CreateAsset(material, $"{Generated}/Materials/{name.Replace("#", "")}.mat");
            materials[name] = material;
            return material;
        }

        // ------------------------------------------------------------------ Formes

        static Mesh CachedMesh(string key, System.Func<Mesh> create)
        {
            if (meshes.TryGetValue(key, out Mesh mesh)) return mesh;
            mesh = create();
            mesh.name = key;
            meshes[key] = mesh;
            return mesh;
        }

        static void SaveMeshes()
        {
            string path = Generated + "/Meshes.asset";
            bool first = true;
            foreach (Mesh mesh in meshes.Values)
            {
                if (first) AssetDatabase.CreateAsset(mesh, path);
                else AssetDatabase.AddObjectToAsset(mesh, path);
                first = false;
            }
        }

        static GameObject Shape(Transform parent, string name, Mesh mesh, Material material, Vector3 position,
            Vector3? euler = null, bool shadows = true)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!shadows)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return go;
        }

        static GameObject Group(Transform parent, string name, Vector3 position, Vector3? euler = null)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            return go;
        }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material,
            float bevel = 0.015f, Vector3? euler = null)
        {
            string key = $"box_{size.x:0.###}_{size.y:0.###}_{size.z:0.###}_{bevel:0.###}";
            Mesh mesh = CachedMesh(key, () => MeshLib.RoundedBox(size, bevel));
            return Shape(parent, name, mesh, material, center, euler);
        }

        static GameObject Cyl(Transform parent, string name, Vector3 baseCenter, float radius, float height,
            Material material, Vector3? euler = null, int segments = 28)
        {
            string key = $"cyl_{radius:0.###}_{height:0.###}_{segments}";
            Mesh mesh = CachedMesh(key, () => MeshLib.Cylinder(radius, height, segments));
            return Shape(parent, name, mesh, material, baseCenter, euler);
        }

        /// <summary>Cylindre aux bords arrondis, posé sur sa base.</summary>
        static GameObject Puck(Transform parent, string name, Vector3 baseCenter, float radius, float height, float round,
            Material material, Vector3? euler = null, int segments = 40)
        {
            string key = $"puck_{radius:0.###}_{height:0.###}_{round:0.###}_{segments}";
            Mesh mesh = CachedMesh(key, () => MeshLib.Puck(radius, height, round, segments));
            return Shape(parent, name, mesh, material, baseCenter, euler);
        }

        /// <summary>Forme tournée (abat-jour, corbeille...) : profil en (rayon, hauteur) du bas vers le haut.</summary>
        static GameObject Turned(Transform parent, string name, string key, Vector2[] profile, Material material,
            Vector3 baseCenter, Vector3? euler = null)
        {
            Mesh mesh = CachedMesh("turned_" + key, () => MeshLib.Lathe(profile, 32));
            return Shape(parent, name, mesh, material, baseCenter, euler);
        }

        /// <summary>Anneau couché, centré sur position (anneaux d'empilement, bouées, cerclages).</summary>
        static GameObject Ring(Transform parent, string name, Vector3 center, float radius, float thickness, Material material,
            Vector3? euler = null)
        {
            string key = $"ring_{radius:0.###}_{thickness:0.###}";
            Mesh mesh = CachedMesh(key, () => MeshLib.Torus(radius, thickness));
            return Shape(parent, name, mesh, material, center, euler);
        }

        /// <summary>Plaque aux coins arrondis posée au sol (tapis).</summary>
        static GameObject Slab(Transform parent, string name, Vector3 baseCenter, float width, float depth, float height,
            float radius, Material material)
        {
            string key = $"slab_{width:0.###}_{depth:0.###}_{height:0.###}_{radius:0.###}";
            Mesh mesh = CachedMesh(key, () => MeshLib.RoundedSlab(width, depth, height, radius));
            return Shape(parent, name, mesh, material, baseCenter);
        }

        static GameObject Ball(Transform parent, string name, Vector3 center, Vector3 scale, Material material)
        {
            Mesh mesh = CachedMesh("sphere", () => MeshLib.Sphere());
            GameObject go = Shape(parent, name, mesh, material, center);
            go.transform.localScale = scale;
            return go;
        }

        /// <summary>Brique : position en tenons (x, z) et en étages (y), coin minimal.</summary>
        static GameObject Brick(Transform parent, float x, float layer, float z, int width, int depth, Material material,
            float heightUnits = 1f)
        {
            float height = BrickHeight * heightUnits;
            string key = $"brick_{width}x{depth}_{heightUnits:0.##}";
            Mesh mesh = CachedMesh(key, () => MeshLib.Brick(width, depth, height, Stud));
            var position = new Vector3((x + width * 0.5f) * Stud, layer * BrickHeight, (z + depth * 0.5f) * Stud);
            return Shape(parent, $"Brique {width}x{depth}", mesh, material, position);
        }

        static GameObject ScreenQuad(Transform parent, string name, Vector3 center, float width, float height,
            Material material, Vector3? euler = null)
        {
            string key = $"quad_{width:0.###}_{height:0.###}";
            Mesh mesh = CachedMesh(key, () => MeshLib.Quad(width, height));
            return Shape(parent, name, mesh, material, center, euler, false);
        }

        static Light PointLight(Transform parent, string name, Vector3 position, string hex, float intensity, float range,
            bool shadows = false)
        {
            GameObject go = Group(parent, name, position);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Hex(hex);
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = 0.7f;
            return light;
        }

        static Light SpotLight(Transform parent, string name, Vector3 position, Vector3 euler, string hex, float intensity,
            float range, float angle, bool shadows = false)
        {
            GameObject go = Group(parent, name, position, euler);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = Hex(hex);
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.55f;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = 0.7f;
            return light;
        }

        static float Rand(float min, float max) => min + (float)random.NextDouble() * (max - min);

        static string Pick(params string[] options) => options[random.Next(options.Length)];

        // ------------------------------------------------------------------ Étapes

        static RoomStep Step(string title, string body, string action, GameObject focus,
            GameObject[] reveal = null, bool revealChildren = false, Transform origin = null,
            Renderer[] screens = null, Light[] lights = null, string linkLabel = null, string linkUrl = null, Texture2D image = null)
        {
            var step = new RoomStep
            {
                title = title,
                body = body,
                actionLabel = action,
                linkLabel = linkLabel,
                linkUrl = linkUrl,
                image = image,
                focus = focus ? focus.transform : null,
                revealChildren = revealChildren,
                revealOrigin = origin,
                screens = screens,
                lights = lights
            };
            if (reveal != null)
            {
                step.reveal = new Transform[reveal.Length];
                for (int i = 0; i < reveal.Length; i++) step.reveal[i] = reveal[i].transform;
            }
            return step;
        }

        /// <summary>
        /// Objets d'une chambre qui « se montent » à l'arrivée de la caméra, de la gauche vers la droite.
        /// Les murs, le ciel et les lumières restent en place ; le vaisseau arrive par ses propres moyens.
        /// </summary>
        static Transform[] Assemble(Transform room, GameObject keepsake)
        {
            var list = new List<Transform>();
            foreach (Transform child in room)
            {
                if (child.gameObject == keepsake) continue;
                if (child.name == "Murs et sol" || child.name == "Ciel" || child.name == "Rayons de lumière") continue;
                if (child.GetComponent<ParticleSystem>()) continue;
                if (child.GetComponentsInChildren<MeshRenderer>(true).Length == 0) continue;
                list.Add(child);
            }
            list.Sort((a, b) => AssembleOrder(a).CompareTo(AssembleOrder(b)));
            return list.ToArray();
        }

        static float AssembleOrder(Transform item)
        {
            Renderer[] renderers = item.GetComponentsInChildren<Renderer>(true);
            Vector3 center = renderers.Length > 0 ? renderers[0].bounds.center : item.position;
            return center.x - center.z * 0.4f;
        }

        /// <summary>Rend un objet cliquable : boîte de collision alignée sur le monde, englobant ses formes.</summary>
        static void MakeInteractable(GameObject target, int room, int step)
        {
            Interactable interactable = target.AddComponent<Interactable>();
            interactable.room = room;
            interactable.step = step;

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);

            var hit = new GameObject("Zone de clic");
            hit.transform.SetParent(target.transform, true);
            hit.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
            Vector3 lossy = target.transform.lossyScale;
            hit.transform.localScale = Vector3.one;
            var collider = hit.AddComponent<BoxCollider>();
            collider.size = new Vector3(bounds.size.x / Mathf.Max(lossy.x, 0.001f) + 0.06f,
                bounds.size.y / Mathf.Max(lossy.y, 0.001f) + 0.06f, bounds.size.z / Mathf.Max(lossy.z, 0.001f) + 0.06f);
        }
    }
}
