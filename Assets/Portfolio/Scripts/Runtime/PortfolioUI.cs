using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Portfolio
{
    /// <summary>Une rubrique de la fiche « Compétences & parcours » : un titre et ses lignes (mots colorés avec **…**).</summary>
    [Serializable]
    public class SheetSection
    {
        public string title;
        [Tooltip("Logo facultatif sous le titre (école).")]
        public Texture2D logo;
        [TextArea(1, 3)] public string[] lines;
    }

    /// <summary>Une compétence et son niveau sur 5, affichés en jauge ; « note » remplace le libellé du niveau (« B2-C1 »).</summary>
    [Serializable]
    public class SkillLevel
    {
        public string group;
        public string name;
        [Range(1, 5)] public int level = 3;
        public string note;
    }

    /// <summary>Un chiffre clé de la page de contact : « 1er » et « hackathon Brauman & K ».</summary>
    [Serializable]
    public class Highlight
    {
        public string value;
        public string label;
    }

    /// <summary>Un projet de l'onglet « Projets » : contexte, description, mots-clés, image et liens.</summary>
    [Serializable]
    public class ProjectEntry
    {
        public string title;
        [Tooltip("Ligne au-dessus du titre : cadre, date, rôle.")]
        public string context;
        [TextArea(2, 6)] public string body;
        public string[] tags;
        [Tooltip("Facultative : capture ou visuel du projet.")]
        public Texture2D image;
        public string[] linkLabels;
        public string[] linkUrls;
    }

    /// <summary>Interface (UI Toolkit) : accueil, titre du chapitre, fiche de l'étape, sommaire, pages de fin.</summary>
    [RequireComponent(typeof(UIDocument))]
    public class PortfolioUI : MonoBehaviour
    {
        public enum Page { Contact, Skills, Projects }

        public StyleSheet styleSheet;

        [Header("Identité")]
        public string ownerName = "Mathieu Negre";
        public string tagline = "Data, crypto et goût de construire";
        [TextArea(2, 5)] public string introText;
        [TextArea(2, 5)] public string contactText;
        [Tooltip("Photo de profil, recadrée en rond. Vide : les initiales.")]
        public Texture2D photo;

        [Header("Contact")]
        public string email;
        public string linkedinUrl;
        public string githubUrl;
        [Tooltip("Lien public vers le CV en PDF. Vide : le bouton CV n'apparaît pas.")]
        public string cvUrl;

        [Header("Chambres")]
        public string[] chapterNames = { "Enfant", "Ado", "Jeune adulte" };
        [Tooltip("Titres des chambres pour le sommaire ; le directeur les remplit au démarrage.")]
        public string[] roomTitles;

        [Header("Compétences et parcours")]
        public SkillLevel[] skills;
        public SheetSection[] sheet;

        [Header("Projets")]
        public ProjectEntry[] projects;
        [Tooltip("Chiffres clés en tête de la page de contact.")]
        public Highlight[] highlights;

        public Action Advance;
        public Action Back;
        public Action Begin;
        public Action Restart;
        /// <summary>Aller directement à une chambre (sommaire, fil des chambres).</summary>
        public Action<int> JumpTo;

        VisualElement root, hud, heading, card, cardImage, cardLegend, intro, pages, menu, dots, interlude, veil, snapshot;
        VisualElement[] pageViews;
        Button[] pageTabs, pips, menuRooms;
        Label chapter, title, subtitle, cardStep, cardTitle, cardBody, interludeKicker, interludeTitle;
        Label hint;
        Button action, back, cardLink;
        string cardUrl;
        int currentRoom;
        bool built;

        const string DefaultHint = "Clique sur un objet déjà découvert pour relire sa fiche   ·   Flèches  naviguer   ·   Échap  sommaire";

        /// <summary>
        /// Une couleur par type d'information. Dans les textes, « **c:Python** » colore le mot en compétence ;
        /// sans lettre, « **mot** » prend l'ambre de l'interface.
        /// </summary>
        static readonly (char key, string hex, string label)[] Categories =
        {
            // Tons doux, tous au-dessus de 7:1 de contraste sur le verre sombre des fiches (Portfolio.uss).
            ('c', "#8EC9FF", "Compétence"),
            ('e', "#F2C879", "Expérience"),
            ('p', "#C6AEFF", "Projet"),
            ('n', "#84DDB4", "Chiffre clé"),
            ('q', "#FFA693", "Qualité")
        };
        const string Accent = "#F2C879";

        /// <summary>Met en gras et en couleur les passages entourés de ** ; « used » reçoit les catégories rencontrées.</summary>
        public static string Emphasize(string text, HashSet<char> used = null)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var parts = text.Split(new[] { "**" }, StringSplitOptions.None);
            for (int i = 1; i < parts.Length; i += 2)
            {
                string word = parts[i], hex = Accent;
                if (word.Length > 2 && word[1] == ':')
                    foreach (var category in Categories)
                        if (category.key == word[0])
                        {
                            hex = category.hex;
                            word = word.Substring(2);
                            used?.Add(category.key);
                            break;
                        }
                parts[i] = $"<color={hex}><b>{word}</b></color>";
            }
            return Typography(string.Concat(parts));
        }

        /// <summary>
        /// Espaces insécables de la typographie française : pas de retour à la ligne avant « : ; ! ? », ni au milieu
        /// d'un nombre (« 58 651 ») ou entre un nombre et son unité (« 2 000 euros », « 36 heures »).
        /// </summary>
        public static string Typography(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = System.Text.RegularExpressions.Regex.Replace(text, @" ([:;!?»])", " $1");
            text = text.Replace("« ", "« ");
            return System.Text.RegularExpressions.Regex.Replace(text, @"(\d) (?=\d{3}\b|euros|heures|participants|lots|résidences|jours|ans|mois|€)", "$1 ");
        }

        public void EnsureBuilt()
        {
            if (built) return;
            built = true;

            root = GetComponent<UIDocument>().rootVisualElement;
            if (styleSheet) root.styleSheets.Add(styleSheet);
            root.AddToClassList("root");
            root.pickingMode = PickingMode.Ignore;

            hud = Box("hud", root);
            hud.AddToClassList("hidden");

            heading = Box("heading", hud);
            chapter = Text("chapter", heading);
            title = Text("title", heading);
            subtitle = Text("subtitle", heading);

            // Fil des chambres : chaque pastille mène à sa chambre ; le sommaire ouvre tout le reste.
            VisualElement chapters = Box("chapters", hud, true);
            pips = new Button[chapterNames.Length];
            for (int i = 0; i < pips.Length; i++)
            {
                int index = i;
                pips[i] = new Button(() => JumpTo?.Invoke(index)) { text = $"{i + 1:00}  {chapterNames[i]}" };
                pips[i].AddToClassList("chapter-pip");
                chapters.Add(pips[i]);
            }
            Button projectsButton = new Button(() => ShowPages(Page.Projects)) { text = "Projets" };
            projectsButton.AddToClassList("menu-button");
            chapters.Add(projectsButton);
            Button menuButton = new Button(OpenMenu) { text = "Sommaire" };
            menuButton.AddToClassList("menu-button");
            chapters.Add(menuButton);

            Label signature = Text("signature", hud);
            signature.text = ownerName.ToUpperInvariant();

            card = Box("card", hud, true);
            cardImage = Box("card-image", card);
            cardStep = Text("card-step", card);
            cardTitle = Text("card-title", card);
            cardBody = Text("card-body", card);
            cardLegend = Box("legend", card);
            cardLegend.AddToClassList("legend--card");
            cardLink = new Button(() => { if (!string.IsNullOrEmpty(cardUrl)) Application.OpenURL(cardUrl); });
            cardLink.AddToClassList("card-link");
            cardLink.AddToClassList("hidden");
            card.Add(cardLink);

            VisualElement footer = Box("footer", hud);
            dots = Box("dots", footer);
            VisualElement buttons = Box("buttons", footer);
            back = new Button(() => Back?.Invoke()) { text = "Précédent" };
            back.AddToClassList("back");
            buttons.Add(back);
            action = new Button(() => Advance?.Invoke());
            action.AddToClassList("action");
            buttons.Add(action);
            SetBack(false);
            hint = Text("hint", footer);
            hint.text = DefaultHint;

            // Voile plein écran pendant le passage d'une chambre à l'autre : on ne voit ni le décor ni le trajet.
            veil = Box("veil", hud);
            veil.style.opacity = 0f;
            interlude = Box("interlude", hud);
            interludeKicker = Text("interlude-kicker", interlude);
            interludeTitle = Text("interlude-title", interlude);

            BuildIntro();
            BuildPages();
            BuildMenu();

            // Pages ou sommaire ouverts : l'interface de la chambre s'efface, rien ne transparaît sous le verre.
            hud.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
            hud.style.transitionDuration = new List<TimeValue> { new TimeValue(0.3f, TimeUnit.Second) };
            root.schedule.Execute(() => hud.style.opacity = IsOpen(pages) || IsOpen(menu) ? 0f : 1f).Every(100);
        }

        void BuildIntro()
        {
            intro = Box("overlay", root, true);
            VisualElement panel = Box("panel", intro, true);
            Text("kicker", panel).text = "PORTFOLIO INTERACTIF";
            Text("hero", panel).text = ownerName;
            Text("tagline", panel).text = tagline;
            Text("paragraph", panel).text = introText;
            Text("legend-title", panel).text = "REPÈRES DE COULEUR";
            Legend(Box("legend", panel), null);
            Button start = new Button(() => Begin?.Invoke()) { text = "Commencer" };
            start.AddToClassList("action");
            start.AddToClassList("intro-start");
            panel.Add(start);
            // Recruteur pressé : le profil complet (contact, compétences, projets) en un clic, sans la visite.
            Button profile = new Button(() =>
            {
                Begin?.Invoke();
                ShowPages(Page.Contact);
            }) { text = "Voir directement mon profil" };
            profile.AddToClassList("back");
            profile.AddToClassList("intro-profile");
            panel.Add(profile);
        }

        // ------------------------------------------------------------------ Pages de fin : plein écran, profil à gauche

        void BuildPages()
        {
            pages = Overlay();
            pages.AddToClassList("overlay--full");
            VisualElement layout = Box("full", pages, true);

            // Colonne de gauche : qui je suis, les onglets et les moyens de me joindre, toujours visibles.
            VisualElement side = Box("full-side", layout, true);
            Avatar(side, "avatar avatar--large");
            Text("full-name", side).text = ownerName;
            Text("full-tagline", side).text = tagline;

            VisualElement nav = Box("full-nav", side);
            string[] names = { "Contact", "Compétences & parcours", "Projets" };
            pageTabs = new Button[names.Length];
            pageViews = new VisualElement[names.Length];
            VisualElement main = Box("full-main", layout, true);
            for (int i = 0; i < names.Length; i++)
            {
                Page page = (Page)i;
                pageTabs[i] = new Button(() => ShowTab(page)) { text = names[i] };
                pageTabs[i].AddToClassList("side-tab");
                nav.Add(pageTabs[i]);
                pageViews[i] = Box("full-page", main);
            }

            VisualElement contacts = Box("side-links", side);
            if (!string.IsNullOrEmpty(email)) SideLink(contacts, "M'écrire", "mailto:" + email);
            if (!string.IsNullOrEmpty(linkedinUrl)) SideLink(contacts, "LinkedIn", linkedinUrl);
            if (!string.IsNullOrEmpty(githubUrl)) SideLink(contacts, "GitHub", githubUrl);
            if (!string.IsNullOrEmpty(cvUrl)) SideLink(contacts, "Mon CV", cvUrl);

            Box("side-spacer", side);
            VisualElement bottom = Box("side-bottom", side);
            Button close = new Button(() => FadeOut(pages)) { text = "Retourner dans la chambre" };
            close.AddToClassList("ghost");
            bottom.Add(close);
            Button again = new Button(() => Restart?.Invoke()) { text = "Revoir depuis le début" };
            again.AddToClassList("ghost");
            bottom.Add(again);

            BuildContactPage(pageViews[(int)Page.Contact]);
            BuildSkillsPage(pageViews[(int)Page.Skills]);
            BuildProjectsPage(pageViews[(int)Page.Projects]);
            ShowTab(Page.Contact);
        }

        static void SideLink(VisualElement parent, string label, string url)
        {
            Button button = new Button(() => Application.OpenURL(url)) { text = label };
            button.AddToClassList("side-link");
            parent.Add(button);
        }

        void BuildContactPage(VisualElement page)
        {
            ScrollView scroll = Scroll(page);
            VisualElement content = scroll.contentContainer;
            Text("kicker", content).text = "LA SUITE";
            Text("full-hero", content).text = "Construisons la suite";
            Text("full-lead", content).text = Emphasize(contactText);

            if (highlights != null && highlights.Length > 0)
            {
                VisualElement tiles = Box("tiles", content);
                foreach (Highlight highlight in highlights)
                {
                    VisualElement tile = Box("tile", tiles);
                    Text("tile-value", tile).text = highlight.value;
                    Text("tile-label", tile).text = highlight.label;
                }
            }

            VisualElement links = Box("links", content);
            if (!string.IsNullOrEmpty(email)) Link(links, "M'écrire", "mailto:" + email, true);
            if (!string.IsNullOrEmpty(linkedinUrl)) Link(links, "LinkedIn", linkedinUrl, false);
            if (!string.IsNullOrEmpty(email)) Text("mail", content).text = email;
        }

        void BuildSkillsPage(VisualElement page)
        {
            ScrollView scroll = Scroll(page);
            VisualElement content = scroll.contentContainer;
            Text("kicker", content).text = "EN BREF";
            Text("full-hero", content).text = "Compétences & parcours";
            Legend(Box("legend", content), null);

            // Deux colonnes : les niveaux à gauche, le parcours à droite.
            VisualElement columns = Box("columns", content);
            VisualElement left = Box("column", columns), right = Box("column", columns);
            // Les rubriques de gauche (formation, école) passent avant les niveaux : un recruteur lit d'abord le parcours.
            VisualElement leftSheet = Box("column-group", left);
            if (skills != null && skills.Length > 0)
            {
                VisualElement block = Box("sheet-section", left);
                Text("sheet-title", block).text = "NIVEAUX";
                Text("skill-scale", block).text = "Sur 5 : 1 notions · 2 bases · 3 à l'aise en projet · 4 avancé · 5 expert";
                string group = null;
                foreach (SkillLevel skill in skills)
                {
                    if (skill.group != group)
                    {
                        group = skill.group;
                        if (!string.IsNullOrEmpty(group)) Text("skill-group", block).text = group.ToUpperInvariant();
                    }
                    Gauge(block, skill);
                }
            }
            if (sheet != null)
                for (int s = 0; s < sheet.Length; s++)
                {
                    SheetSection section = sheet[s];
                    // Formation et compétences avec les niveaux ; expériences, qualités et centres d'intérêt à droite.
                    VisualElement block = Box("sheet-section", s < 2 ? leftSheet : right);
                    Text("sheet-title", block).text = section.title;
                    if (section.logo)
                    {
                        // Logo de l'école sur une pastille claire : ses couleurs restent lisibles sur le verre sombre.
                        VisualElement chip = Box("sheet-logo", block);
                        VisualElement mark = Box("sheet-logo-image", chip);
                        mark.style.backgroundImage = section.logo;
                        mark.style.width = 30f * section.logo.width / Mathf.Max(section.logo.height, 1);
                    }
                    if (section.lines == null) continue;
                    foreach (string line in section.lines)
                    {
                        // Puce à gauche, texte qui revient à la ligne sous lui-même.
                        VisualElement item = Box("sheet-item", block);
                        Box("sheet-bullet", item);
                        Text("sheet-line", item).text = Emphasize(line);
                    }
                }
        }

        void BuildProjectsPage(VisualElement page)
        {
            ScrollView scroll = Scroll(page);
            VisualElement content = scroll.contentContainer;
            Text("kicker", content).text = "CE QUE JE CONSTRUIS";
            Text("full-hero", content).text = "Projets";
            if (projects == null) return;
            VisualElement grid = Box("project-grid", content);
            foreach (ProjectEntry project in projects)
            {
                VisualElement item = Box("project", grid, true);
                if (project.image)
                {
                    VisualElement image = Box("project-image", item);
                    image.style.backgroundImage = new StyleBackground(project.image);
                }
                VisualElement text = Box("project-text", item);
                if (!string.IsNullOrEmpty(project.context)) Text("project-context", text).text = project.context;
                Text("project-title", text).text = project.title;
                Text("project-body", text).text = Emphasize(project.body);
                if (project.tags != null && project.tags.Length > 0)
                {
                    VisualElement tags = Box("tags", text);
                    foreach (string tag in project.tags) Text("tag", tags).text = tag;
                }
                if (project.linkUrls == null) continue;
                VisualElement links = Box("project-links", text);
                for (int i = 0; i < project.linkUrls.Length; i++)
                {
                    string url = project.linkUrls[i];
                    if (string.IsNullOrEmpty(url)) continue;
                    string label = project.linkLabels != null && i < project.linkLabels.Length ? project.linkLabels[i] : "Voir";
                    Button button = new Button(() => Application.OpenURL(url)) { text = label };
                    button.AddToClassList("project-link");
                    links.Add(button);
                }
            }
        }

        // ------------------------------------------------------------------ Sommaire

        void BuildMenu()
        {
            menu = Overlay();
            VisualElement panel = Box("panel", menu, true);
            panel.AddToClassList("panel--menu");
            Text("kicker", panel).text = "SOMMAIRE";
            Text("menu-hero", panel).text = "Aller directement à";

            Text("menu-section", panel).text = "LES CHAMBRES";
            menuRooms = new Button[chapterNames.Length];
            for (int i = 0; i < chapterNames.Length; i++)
            {
                int index = i;
                string roomTitle = roomTitles != null && i < roomTitles.Length ? roomTitles[i] : null;
                menuRooms[i] = MenuItem(panel, $"{i + 1:00}   {chapterNames[i]}", roomTitle, () =>
                {
                    FadeOut(menu);
                    JumpTo?.Invoke(index);
                });
            }

            Text("menu-section", panel).text = "EN BREF";
            MenuItem(panel, "Compétences & parcours", "Niveaux, formation, expériences", () => ShowPages(Page.Skills));
            MenuItem(panel, "Projets", "Ce que j'ai construit, avec les liens", () => ShowPages(Page.Projects));
            MenuItem(panel, "Contact", "Email, LinkedIn, GitHub", () => ShowPages(Page.Contact));

            Button resume = new Button(() => FadeOut(menu)) { text = "Reprendre la visite   (Échap)" };
            resume.AddToClassList("ghost");
            panel.Add(resume);
        }

        static Button MenuItem(VisualElement parent, string label, string detail, Action onClick)
        {
            Button button = new Button(onClick);
            button.AddToClassList("menu-item");
            Text("menu-item-label", button).text = label;
            if (!string.IsNullOrEmpty(detail)) Text("menu-item-detail", button).text = detail;
            parent.Add(button);
            return button;
        }

        public void OpenMenu()
        {
            for (int i = 0; i < menuRooms.Length; i++) menuRooms[i].EnableInClassList("menu-item--current", i == currentRoom);
            FadeOut(pages);
            FadeIn(menu);
        }

        /// <summary>Échap : ferme le panneau ouvert, sinon ouvre le sommaire (une fois la visite commencée).</summary>
        public void ToggleMenu()
        {
            if (IsOpen(intro)) return;
            if (IsOpen(pages)) FadeOut(pages);
            else if (IsOpen(menu)) FadeOut(menu);
            else OpenMenu();
        }

        /// <summary>Un panneau plein écran (accueil, sommaire, pages) couvre la chambre : le clavier ne la pilote plus.</summary>
        public bool OverlayOpen => IsOpen(intro) || IsOpen(pages) || IsOpen(menu);

        static bool IsOpen(VisualElement overlay) =>
            overlay != null && !overlay.ClassListContains("hidden") && !overlay.ClassListContains("overlay--out");

        // ------------------------------------------------------------------ Briques d'interface

        VisualElement Overlay()
        {
            VisualElement overlay = Box("overlay", root, true);
            overlay.AddToClassList("hidden");
            overlay.AddToClassList("overlay--out");
            return overlay;
        }

        static ScrollView Scroll(VisualElement page)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("sheet");
            page.Add(scroll);
            return scroll;
        }

        /// <summary>Photo ronde, ou initiales à défaut.</summary>
        void Avatar(VisualElement parent, string classes)
        {
            VisualElement avatar = Box("avatar", parent);
            foreach (string c in classes.Split(' ')) avatar.AddToClassList(c);
            if (photo)
            {
                avatar.style.backgroundImage = new StyleBackground(photo);
                return;
            }
            string initials = "";
            foreach (string part in ownerName.Split(' '))
                if (part.Length > 0) initials += char.ToUpperInvariant(part[0]);
            Text("avatar-initials", avatar).text = initials;
        }

        static void Gauge(VisualElement parent, SkillLevel skill)
        {
            string[] levels = { "Notions", "Bases", "À l'aise en projet", "Avancé", "Expert" };
            int level = Mathf.Clamp(skill.level, 1, 5);
            // Intitulé et niveau sur une ligne, jauge de 5 segments pleine largeur dessous.
            VisualElement row = Box("skill", parent);
            VisualElement head = Box("skill-head", row);
            Text("skill-name", head).text = skill.name;
            Text("skill-note", head).text = string.IsNullOrEmpty(skill.note) ? levels[level - 1] : skill.note;
            VisualElement bar = Box("skill-bar", row);
            for (int i = 0; i < 5; i++) Box("skill-seg", bar).EnableInClassList("skill-seg--on", i < level);
        }

        /// <summary>Pastilles de couleur et leur sens ; « keys » limite aux catégories présentes (null : toutes).</summary>
        static void Legend(VisualElement row, ICollection<char> keys)
        {
            row.Clear();
            foreach (var category in Categories)
            {
                if (keys != null && !keys.Contains(category.key)) continue;
                VisualElement item = Box("legend-item", row);
                VisualElement dot = Box("legend-dot", item);
                dot.style.backgroundColor = Hex(category.hex);
                Text("legend-label", item).text = category.label;
            }
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;

        static void Link(VisualElement parent, string label, string url, bool primary)
        {
            Button button = new Button(() => Application.OpenURL(url)) { text = label };
            button.AddToClassList(primary ? "action" : "secondary");
            parent.Add(button);
        }

        static VisualElement Box(string className, VisualElement parent, bool pickable = false)
        {
            VisualElement element = new VisualElement();
            element.AddToClassList(className);
            element.pickingMode = pickable ? PickingMode.Position : PickingMode.Ignore;
            parent.Add(element);
            return element;
        }

        static Label Text(string className, VisualElement parent)
        {
            Label label = new Label();
            label.AddToClassList(className);
            label.pickingMode = PickingMode.Ignore;
            parent.Add(label);
            return label;
        }

        public void ShowIntro() => intro.RemoveFromClassList("hidden");

        public void HideIntro()
        {
            FadeOut(intro);
            hud.RemoveFromClassList("hidden");
        }

        /// <summary>Ouvre les pages de fin sur l'onglet demandé.</summary>
        public void ShowPages(Page page = Page.Contact)
        {
            ShowTab(page);
            FadeOut(menu);
            FadeIn(pages);
        }

        void ShowTab(Page page)
        {
            for (int i = 0; i < pageViews.Length; i++)
            {
                pageViews[i].EnableInClassList("hidden", i != (int)page);
                pageTabs[i].EnableInClassList("tab--current", i == (int)page);
            }
        }

        static void FadeIn(VisualElement overlay)
        {
            overlay.RemoveFromClassList("hidden");
            // Une image plus tard : la transition part de l'état masqué.
            overlay.schedule.Execute(() => overlay.RemoveFromClassList("overlay--out")).StartingIn(30);
        }

        /// <summary>Fondu de sortie d'un panneau plein écran, puis retrait pour libérer les clics.</summary>
        static void FadeOut(VisualElement overlay)
        {
            overlay.AddToClassList("overlay--out");
            overlay.schedule.Execute(() =>
            {
                if (overlay.ClassListContains("overlay--out")) overlay.AddToClassList("hidden");
            }).StartingIn(650);
        }

        /// <summary>Met en avant la chambre en cours dans le fil des chambres.</summary>
        public void SetChapterIndex(int index)
        {
            currentRoom = index;
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].EnableInClassList("chapter-pip--current", i == index);
                pips[i].EnableInClassList("chapter-pip--done", i < index);
            }
        }

        /// <summary>Texte d'aide sous le bouton ; null rétablit la consigne par défaut.</summary>
        public void SetHint(string text)
        {
            bool active = !string.IsNullOrEmpty(text);
            hint.text = active ? text : DefaultHint;
            hint.EnableInClassList("hint--active", active);
        }

        public void SetChapter(string chapterText, string titleText, string subtitleText)
        {
            bool show = !string.IsNullOrEmpty(titleText);
            heading.EnableInClassList("heading--show", show);
            if (!show) return;
            chapter.text = chapterText;
            title.text = titleText;
            subtitle.text = subtitleText;
        }

        /// <summary>Affiche la fiche de l'étape ; avec une adresse, ajoute un bouton qui l'ouvre dans un nouvel onglet.</summary>
        public void ShowCard(string titleText, string body, int index, int count, string linkLabel = null, string linkUrl = null,
            Texture2D image = null)
        {
            var used = new HashSet<char>();
            cardImage.EnableInClassList("hidden", !image);
            if (image)
            {
                cardImage.style.backgroundImage = new StyleBackground(image);
                // Paysage : pleine largeur à sa hauteur naturelle ; portrait : image entière sur fond sombre, jamais rognée.
                float ratio = (float)image.height / image.width;
                cardImage.style.height = Mathf.Clamp(500f * ratio, 180f, 300f);
                cardImage.EnableInClassList("card-image--fit", ratio > 0.62f);
            }
            cardStep.text = $"{index + 1} / {count}";
            cardTitle.text = titleText;
            cardBody.text = Emphasize(body, used);
            Legend(cardLegend, used);
            cardLegend.EnableInClassList("hidden", used.Count == 0);
            SetCardLink(linkLabel, linkUrl);
            card.AddToClassList("card--show");
        }

        void SetCardLink(string label, string url)
        {
            cardUrl = url;
            bool show = !string.IsNullOrEmpty(url);
            cardLink.EnableInClassList("hidden", !show);
            if (show) cardLink.text = string.IsNullOrEmpty(label) ? "Voir le projet" : label;
        }

        /// <summary>Affiche ou masque le bouton de retour, avec son libellé (fiche ou chambre précédente).</summary>
        public void SetBack(bool available, string label = null)
        {
            back.EnableInClassList("back--hidden", !available);
            back.SetEnabled(available);
            if (!string.IsNullOrEmpty(label)) back.text = label;
        }

        /// <summary>Opacité du voile plein écran (0 : invisible, 1 : couvre tout).</summary>
        /// <summary>
        /// Image figée de la chambre quittée, sous l'interface et par-dessus la 3D : en baissant son opacité,
        /// la chambre suivante apparaît en fondu enchaîné. null la retire.
        /// </summary>
        public void SetSnapshot(RenderTexture still, float alpha)
        {
            if (snapshot == null)
            {
                snapshot = new VisualElement { pickingMode = PickingMode.Ignore };
                snapshot.style.position = Position.Absolute;
                snapshot.style.left = 0f;
                snapshot.style.top = 0f;
                snapshot.style.right = 0f;
                snapshot.style.bottom = 0f;
                root.Insert(0, snapshot);
            }
            bool show = still && alpha > 0.001f;
            snapshot.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show)
            {
                snapshot.style.backgroundImage = StyleKeyword.None;
                return;
            }
            snapshot.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(still));
            snapshot.style.opacity = alpha;
        }

        public void SetVeil(float alpha)
        {
            veil.style.opacity = alpha;
            veil.pickingMode = alpha > 0.01f ? PickingMode.Position : PickingMode.Ignore;
        }

        /// <summary>Grand titre centré pendant le passage d'une chambre à l'autre ; null l'efface.</summary>
        public void SetInterlude(string kicker, string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            interlude.EnableInClassList("interlude--show", show);
            if (!show) return;
            interludeKicker.text = kicker;
            interludeTitle.text = text;
        }

        public void HideCard()
        {
            card.RemoveFromClassList("card--show");
            // La fiche masquée reste à l'écran (transparente) : on retire le lien pour qu'il ne capte pas de clic.
            SetCardLink(null, null);
        }

        /// <summary>Libellé du bouton d'action ; null le masque pendant une animation.</summary>
        public void SetAction(string label)
        {
            bool show = !string.IsNullOrEmpty(label);
            action.EnableInClassList("action--busy", !show);
            action.SetEnabled(show);
            if (show) action.text = label;
        }

        public void SetProgress(int index, int count)
        {
            dots.Clear();
            for (int i = 0; i < count; i++)
            {
                VisualElement dot = Box("dot", dots);
                dot.EnableInClassList("dot--done", i <= index);
            }
        }

        public bool IsPointerOverUI(Vector2 screenPosition)
        {
            if (root == null || root.panel == null) return false;
            Vector2 flipped = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            Vector2 panelPosition = RuntimePanelUtils.ScreenToPanel(root.panel, flipped);
            return root.panel.Pick(panelPosition) != null;
        }
    }
}
