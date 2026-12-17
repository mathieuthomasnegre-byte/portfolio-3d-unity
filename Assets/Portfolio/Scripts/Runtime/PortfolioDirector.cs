using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Portfolio
{
    /// <summary>Chef d'orchestre : enchaîne les étapes, les transitions entre chambres et l'ambiance lumineuse.</summary>
    public class PortfolioDirector : MonoBehaviour
    {
        public RoomController[] rooms;
        public CameraRig rig;
        public PortfolioUI ui;
        public Light sun;
        public Camera cam;
        public Volume[] volumes;
        public float transitionSeconds = 2.6f;
        [Tooltip("Contour lumineux posé sur l'objet présenté (shader Portfolio/Outline).")]
        public Material outline;

        [Header("Son de construction")]
        public AudioSource sfx;
        [Tooltip("Clics de briques ; un clip est tiré au hasard à chaque brique posée.")]
        public AudioClip[] brickClicks;
        [Tooltip("Son joué quand la construction est terminée.")]
        public AudioClip brickFinish;

        struct Pose
        {
            public Vector3 position;
            public Vector3 scale;
        }

        /// <summary>Place d'origine d'un vaisseau : il y revient après chaque vol, prêt à repartir dans l'autre sens.</summary>
        struct Rest
        {
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;
        }

        const float IntroPullBack = 0.05f;
        static readonly int PowerId = Shader.PropertyToID("_Power");
        static readonly int HighlightId = Shader.PropertyToID("_Highlight");

        readonly Dictionary<Transform, Pose> rest = new Dictionary<Transform, Pose>();
        readonly Dictionary<Light, float> lightRest = new Dictionary<Light, float>();
        readonly List<Renderer> highlighted = new List<Renderer>();
        readonly List<GameObject> outlines = new List<GameObject>();
        readonly Dictionary<Transform, Rest> keepsakeRest = new Dictionary<Transform, Rest>();
        // Lévitation du vaisseau au moment de son départ : il la retrouve quand il revient se poser.
        readonly Dictionary<Transform, bool> floating = new Dictionary<Transform, bool>();
        Light[][] roomLights;
        // Étape la plus avancée de chaque chambre : on la retrouve en y revenant.
        int[] reached;
        MaterialPropertyBlock block;
        int room;
        int step = -1;
        // Fiche affichée : peut revenir en arrière sur les étapes déjà passées (step reste la plus avancée).
        int view = -1;
        bool busy;
        bool started;
        Interactable hovered;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            roomLights = new Light[rooms.Length][];
            reached = new int[rooms.Length];
            for (int r = 0; r < rooms.Length; r++) reached[r] = -1;
            for (int r = 0; r < rooms.Length; r++)
            {
                RoomController rc = rooms[r];
                roomLights[r] = rc.GetComponentsInChildren<Light>(true);
                foreach (RoomStep s in rc.steps)
                {
                    foreach (Transform t in Targets(s)) Hide(t);
                    if (s.screens != null) foreach (Renderer screen in s.screens) SetFloat(screen, PowerId, 0f);
                    if (s.lights != null) foreach (Light l in s.lights) Dim(l);
                }
                if (rc.finaleReveal != null) foreach (Transform t in rc.finaleReveal) Hide(t);
                if (rc.finaleLights != null) foreach (Light l in rc.finaleLights) Dim(l);
                if (rc.finaleEnable != null) foreach (Behaviour b in rc.finaleEnable) if (b) b.enabled = false;
            }
            // Après les étapes : on retient la pose des objets qui se montent à l'arrivée, sans les masquer.
            foreach (RoomController rc in rooms)
                if (rc.assemble != null)
                    foreach (Transform t in rc.assemble)
                        if (t && !rest.ContainsKey(t)) rest[t] = new Pose { position = t.localPosition, scale = t.localScale };
            foreach (RoomController rc in rooms)
                if (rc.keepsake)
                    keepsakeRest[rc.keepsake] = new Rest
                        { position = rc.keepsake.localPosition, rotation = rc.keepsake.localRotation, scale = rc.keepsake.localScale };
        }

        void Start()
        {
            ApplyBlend(0, 0, 0f);
            EnableRoomLights(0, true);
            for (int r = 1; r < rooms.Length; r++) EnableRoomLights(r, false);
            rig.Snap(rooms[0]);
            // Le visiteur est déjà dans la chambre : un demi-pas en arrière seulement, sans sortir de la pièce.
            rig.SetPullBack(IntroPullBack);

            ui.roomTitles = new string[rooms.Length];
            for (int r = 0; r < rooms.Length; r++) ui.roomTitles[r] = rooms[r].title;
            ui.EnsureBuilt();
            ui.Advance = Advance;
            ui.Back = Back;
            ui.Begin = Begin;
            ui.JumpTo = JumpTo;
            ui.Restart = () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            ui.ShowIntro();
        }

        void Update()
        {
            if (!started) return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ui.ToggleMenu();
            // Sommaire ou pages ouverts : la chambre ne réagit plus au clavier ni au survol.
            if (ui.OverlayOpen)
            {
                if (hovered != null) ui.SetHint(null);
                hovered = null;
                return;
            }
            if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame
                                     || keyboard.rightArrowKey.wasPressedThisFrame))
                Advance();
            if (keyboard != null && (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame))
                Back();

            // Survol : le nom de l'objet déjà découvert s'affiche sous le bouton ; un clic rouvre sa fiche.
            Pointer pointer = Pointer.current;
            Interactable item = null;
            if (pointer != null && !busy)
            {
                Vector2 position = pointer.position.ReadValue();
                if (!ui.IsPointerOverUI(position)
                    && Physics.Raycast(cam.ScreenPointToRay(position), out RaycastHit hit, 100f))
                {
                    item = hit.collider.GetComponentInParent<Interactable>();
                    if (item != null && (item.room != room || item.step > step)) item = null;
                }
            }

            if (item != hovered)
            {
                hovered = item;
                ui.SetHint(item != null ? "Relire : " + rooms[room].steps[item.step].title : null);
            }

            if (item == null || !pointer.press.wasPressedThisFrame) return;
            ShowView(item.step);
        }

        void Begin()
        {
            started = true;
            StartCoroutine(rig.Settle(IntroPullBack, 1.8f));
            ui.HideIntro();
            ui.SetChapter(rooms[0].chapter, rooms[0].title, rooms[0].subtitle);
            ui.SetChapterIndex(0);
            ui.SetProgress(-1, rooms[0].steps.Length);
            ui.SetAction(NextLabel());
            UpdateBack();
        }

        public void Advance()
        {
            if (busy || !started) return;
            // On relisait une fiche passée : on avance de fiche en fiche jusqu'à la plus récente.
            if (view < step)
            {
                ShowView(view + 1);
                return;
            }
            RoomController rc = rooms[room];
            if (step < rc.steps.Length - 1) StartCoroutine(RunStep(step + 1));
            else if (room < rooms.Length - 1) StartCoroutine(GoToRoom(room + 1));
            else ui.ShowPages();
        }

        /// <summary>Revient à la fiche précédente, sans défaire ce qui a été monté ; à la première, à la chambre précédente.</summary>
        public void Back()
        {
            if (busy || !started) return;
            if (view > 0) ShowView(view - 1);
            else if (room > 0) StartCoroutine(GoToRoom(room - 1));
        }

        /// <summary>Va directement à une chambre (sommaire, fil des chambres), dans un sens comme dans l'autre.</summary>
        public void JumpTo(int target)
        {
            if (busy || !started || target == room || target < 0 || target >= rooms.Length) return;
            StartCoroutine(GoToRoom(target));
        }

        void UpdateBack()
        {
            bool previousCard = view > 0;
            ui.SetBack(previousCard || room > 0, previousCard ? "Précédent" : "Chambre précédente");
        }

        void ShowView(int index)
        {
            view = index;
            RoomStep s = rooms[room].steps[index];
            ui.ShowCard(s.title, s.body, index, rooms[room].steps.Length, s.linkLabel, s.linkUrl, s.image);
            Highlight(s.focus);
            UpdateBack();
            ui.SetAction(NextLabel());
        }

        string NextLabel()
        {
            RoomController rc = rooms[room];
            if (view < step) return "Suivant";
            if (step < rc.steps.Length - 1) return rc.steps[step + 1].actionLabel;
            return rc.nextLabel;
        }

        IEnumerator RunStep(int index)
        {
            busy = true;
            step = index;
            view = index;
            reached[room] = Mathf.Max(reached[room], index);
            RoomController rc = rooms[room];
            RoomStep s = rc.steps[index];

            ui.SetAction(null);
            ui.SetBack(false);
            ui.ShowCard(s.title, s.body, index, rc.steps.Length, s.linkLabel, s.linkUrl, s.image);
            ui.SetProgress(index, rc.steps.Length);
            Highlight(s.focus);

            if (s.screens != null) foreach (Renderer screen in s.screens) StartCoroutine(PowerOn(screen));
            if (s.lights != null) foreach (Light l in s.lights) StartCoroutine(FadeIn(l, 0.9f));
            yield return Reveal(Targets(s), s.revealOrigin, s.revealChildren ? 0.07f : 0.15f, 0.55f, rc.brickSounds);

            if (index == rc.steps.Length - 1) yield return Finale(rc);

            ui.SetAction(NextLabel());
            UpdateBack();
            busy = false;
        }

        IEnumerator Finale(RoomController rc)
        {
            if (rc.brickSounds && sfx && brickFinish)
            {
                sfx.pitch = 1f;
                sfx.PlayOneShot(brickFinish, 0.9f);
            }
            if (rc.finaleLights != null) foreach (Light l in rc.finaleLights) StartCoroutine(FadeIn(l, 1.4f));
            if (rc.finaleEnable != null) foreach (Behaviour b in rc.finaleEnable) if (b) b.enabled = true;
            if (rc.finaleReveal != null && rc.finaleReveal.Length > 0)
                yield return Reveal(new List<Transform>(rc.finaleReveal), null, 0.1f, 0.5f);
        }

        IEnumerator GoToRoom(int next)
        {
            busy = true;
            ui.SetAction(null);
            ui.SetBack(false);
            ui.HideCard();
            ui.SetProgress(-1, 0);
            ui.SetChapter(null, null, null);
            Highlight(null);

            RoomController from = rooms[room], to = rooms[next];
            bool backwards = next < room;

            // Le vaisseau de la chambre d'arrivée reste caché : celui qu'on quitte va voler jusqu'à sa place.
            Transform ship = from.keepsake, landing = to.keepsake;
            bool flight = ship && landing && ship.gameObject.activeInHierarchy && from.windowPane && to.windowPane;
            Vector3 landingPosition = Vector3.zero, landingScale = Vector3.one;
            Quaternion landingRotation = Quaternion.identity;
            if (flight)
            {
                landingPosition = landing.position;
                landingRotation = landing.rotation;
                landingScale = landing.lossyScale;
                landing.gameObject.SetActive(false);
            }
            // Le vaisseau part par la fenêtre avant que la caméra ne quitte la chambre : on le voit sortir.
            ShipScale shipScale = flight ? MeasureShip(ship) : default;
            if (flight)
            {
                rig.SetFocus(from.windowPane.position);
                yield return FlyOut(ship, from, shipScale, 1.6f);
                rig.SetFocus(null);
            }

            // Les meubles de la chambre d'arrivée se monteront un à un.
            var pieces = new List<Transform>();
            if (to.assemble != null)
                foreach (Transform t in to.assemble)
                    if (t && t.gameObject.activeSelf && rest.ContainsKey(t))
                    {
                        t.localScale = Vector3.zero;
                        pieces.Add(t);
                    }

            // Fondu enchaîné : c'est la même chambre à un autre âge. On fige l'image de la chambre quittée,
            // la caméra passe au même point de vue dans la suivante, puis l'image figée se dissout : le décor
            // vieillit sous les yeux, sans coupure ni trajet dans le vide.
            RenderTexture still = Capture();
            ui.SetSnapshot(still, 1f);

            ApplyBlend(next, next, 0f);
            EnableRoomLights(next, true);
            EnableRoomLights(room, false);
            rig.Snap(to);
            ui.SetInterlude(to.chapter, backwards ? "Retour en arrière" : (to.interlude ?? to.title));
            Coroutine assembly = StartCoroutine(Reveal(pieces, null, 0.03f, 0.45f));

            bool cleared = false;
            for (float t = 0f; t < 1f; t += Time.deltaTime / transitionSeconds)
            {
                // Le temps de lire le titre, puis l'ancienne chambre s'efface lentement.
                ui.SetSnapshot(still, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.95f, t)));
                if (!cleared && t > 0.7f)
                {
                    cleared = true;
                    ui.SetInterlude(null, null);
                }
                yield return null;
            }
            ui.SetSnapshot(null, 0f);
            if (still) still.Release();
            ui.SetInterlude(null, null);
            // Pendant que les meubles se montent, le vaisseau revient par la fenêtre de la nouvelle chambre.
            Coroutine arrival = null;
            if (flight)
            {
                rig.SetFocus(to.windowPane.position);
                arrival = StartCoroutine(FlyIn(ship, landing, to, shipScale, landingPosition, landingRotation, landingScale, 1.8f));
            }
            if (assembly != null) yield return assembly;
            if (arrival != null) yield return arrival;
            rig.SetFocus(null);

            room = next;
            // Chambre déjà visitée : on retrouve son avancement et sa dernière fiche.
            step = reached[room];
            view = step;
            RoomController rc = rooms[room];
            ui.SetChapter(rc.chapter, rc.title, rc.subtitle);
            ui.SetChapterIndex(room);
            ui.SetProgress(step, rc.steps.Length);
            if (view >= 0) ShowView(view);
            ui.SetAction(NextLabel());
            UpdateBack();
            busy = false;
        }

        /// <summary>Image de la chambre telle que la caméra la voit maintenant (post-traitement compris, sans l'interface).</summary>
        RenderTexture Capture()
        {
            var still = new RenderTexture(Mathf.Max(Screen.width, 1), Mathf.Max(Screen.height, 1), 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = cam.targetTexture;
            cam.targetTexture = still;
            cam.Render();
            cam.targetTexture = previous;
            return still;
        }

        /// <summary>Échelle du vaisseau en vol : son échelle locale de départ multipliée par k ; span = sa plus grande dimension au départ.</summary>
        struct ShipScale
        {
            public Vector3 local;
            public float span;
            public void Apply(Transform ship, float k) => ship.localScale = local * k;
            /// <summary>Facteur qui fait tenir le vaisseau dans le carreau de passage, avec de la marge.</summary>
            public float Fit(RoomController room) =>
                Mathf.Min(1f, 0.65f * Mathf.Min(room.windowPaneSize.x, room.windowPaneSize.y) / Mathf.Max(span, 0.01f));
        }

        static ShipScale MeasureShip(Transform ship)
        {
            Renderer[] renderers = ship.GetComponentsInChildren<Renderer>();
            float span = 0f;
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
                span = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            }
            return new ShipScale { local = ship.localScale, span = span };
        }

        static Vector3 Bezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float e)
        {
            float i = 1f - e;
            return i * i * i * p0 + 3f * i * i * e * p1 + 3f * i * e * e * p2 + e * e * e * p3;
        }

        /// <summary>Le nez suit la trajectoire ; « settle » (0 à 1) ramène le vaisseau vers l'orientation « rest ».</summary>
        static void Steer(Transform ship, Vector3 point, ref Vector3 previous, Quaternion rest, float settle)
        {
            Vector3 heading = point - previous;
            previous = point;
            ship.position = point;
            Quaternion along = heading.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(heading.normalized, Vector3.up) : ship.rotation;
            ship.rotation = Quaternion.Slerp(along, rest, settle);
        }

        /// <summary>
        /// Le vaisseau décolle, se réduit pour passer par un carreau de la fenêtre et s'éloigne dans le ciel :
        /// il rapetisse jusqu'à disparaître, comme s'il partait au loin.
        /// </summary>
        IEnumerator FlyOut(Transform ship, RoomController from, ShipScale scale, float seconds)
        {
            Floaty floaty = ship.GetComponent<Floaty>();
            floating[ship] = floaty && floaty.enabled;
            if (floaty) floaty.enabled = false;

            Transform pane = from.windowPane;
            Vector3 p0 = ship.position, inside = pane.position - pane.forward * 0.9f, beyond = pane.position + pane.forward * 0.5f;
            Vector3 c0 = p0 + Vector3.up * 1.1f, c1 = inside - pane.forward * 0.9f;
            Quaternion r0 = ship.rotation;
            float fit = scale.Fit(from);
            Vector3 previous = p0;
            const float approach = 0.72f;

            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                Vector3 point;
                float k;
                if (t < approach)
                {
                    float u = t / approach, e = u * u * (3f - 2f * u);
                    point = Bezier(p0, c0, c1, inside, e);
                    k = Mathf.Lerp(1f, fit, e);
                }
                else
                {
                    float u = (t - approach) / (1f - approach);
                    point = Vector3.Lerp(inside, beyond, u);
                    k = fit * (1f - u * u);
                }
                Steer(ship, point, ref previous, r0, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.2f, t)));
                scale.Apply(ship, k);
                yield return null;
            }
            ship.gameObject.SetActive(false);
        }

        /// <summary>Le vaisseau revient du ciel par la fenêtre de la chambre d'arrivée et se pose à sa place.</summary>
        IEnumerator FlyIn(Transform ship, Transform landing, RoomController to, ShipScale scale, Vector3 targetPosition,
            Quaternion targetRotation, Vector3 targetScale, float seconds)
        {
            Transform pane = to.windowPane;
            Vector3 beyond = pane.position + pane.forward * 0.5f, inside = pane.position - pane.forward * 0.9f;
            Vector3 c0 = inside - pane.forward * 0.9f, c1 = targetPosition + Vector3.up * 0.9f;
            float fit = scale.Fit(to), arrival = targetScale.x / Mathf.Max(scale.local.x, 0.0001f) / Mathf.Max(ship.parent ? ship.parent.lossyScale.x : 1f, 0.0001f);
            ship.position = beyond;
            scale.Apply(ship, 0f);
            ship.gameObject.SetActive(true);
            Vector3 previous = beyond + pane.forward * 0.01f;
            const float entry = 0.28f;

            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                Vector3 point;
                float k;
                if (t < entry)
                {
                    float u = t / entry;
                    point = Vector3.Lerp(beyond, inside, u);
                    k = fit * (1f - (1f - u) * (1f - u));
                }
                else
                {
                    float u = (t - entry) / (1f - entry), e = u * u * (3f - 2f * u);
                    point = Bezier(inside, c0, c1, targetPosition, e);
                    k = Mathf.Lerp(fit, arrival, e);
                }
                Steer(ship, point, ref previous, targetRotation, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, t)));
                scale.Apply(ship, k);
                yield return null;
            }
            ship.gameObject.SetActive(false);
            // Le vaisseau parti reprend sa place, caché : il servira de point d'arrivée si l'on revient en arrière.
            if (keepsakeRest.TryGetValue(ship, out Rest home))
            {
                ship.localPosition = home.position;
                ship.localRotation = home.rotation;
                ship.localScale = home.scale;
            }
            Floaty landed = landing.GetComponent<Floaty>();
            if (landed && floating.TryGetValue(landing, out bool wasFloating)) landed.enabled = wasFloating;
            landing.gameObject.SetActive(true);
        }

        /// <summary>Mélange l'ambiance de deux chambres (soleil, lumière ambiante, fond, post-traitement).</summary>
        public void ApplyBlend(int a, int b, float t)
        {
            RoomController ra = rooms[a], rb = rooms[b];
            if (sun)
            {
                sun.transform.rotation = Quaternion.Slerp(
                    Quaternion.LookRotation(ra.sunDirection), Quaternion.LookRotation(rb.sunDirection), t);
                sun.color = Color.Lerp(ra.sunColor, rb.sunColor, t);
                sun.intensity = Mathf.Lerp(ra.sunIntensity, rb.sunIntensity, t);
            }

            RenderSettings.ambientSkyColor = Color.Lerp(ra.ambientSky, rb.ambientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(ra.ambientEquator, rb.ambientEquator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(ra.ambientGround, rb.ambientGround, t);

            Color background = Color.Lerp(ra.backgroundColor, rb.backgroundColor, t);
            RenderSettings.fogColor = background;
            if (cam) cam.backgroundColor = background;

            // Les volumes ont une priorité croissante : celui de la chambre suivante recouvre le précédent.
            for (int i = 0; i < volumes.Length; i++)
            {
                if (!volumes[i]) continue;
                volumes[i].weight = i == a ? 1f : (i == b ? t : 0f);
            }
        }

        /// <summary>Affiche une chambre telle qu'elle est une fois terminée (aperçus et captures dans l'éditeur).</summary>
        public void PreviewRoom(int index)
        {
            ApplyBlend(index, index, 0f);
            for (int r = 0; r < rooms.Length; r++)
                foreach (Light l in rooms[r].GetComponentsInChildren<Light>(true)) l.enabled = r == index;
            rig.Snap(rooms[index]);
            rig.Place(Vector2.zero);
        }

        void EnableRoomLights(int index, bool on)
        {
            foreach (Light l in roomLights[index]) l.enabled = on;
        }

        static List<Transform> Targets(RoomStep s)
        {
            var list = new List<Transform>();
            if (s.reveal == null) return list;
            foreach (Transform t in s.reveal)
            {
                if (!t) continue;
                if (s.revealChildren) foreach (Transform child in t) list.Add(child);
                else list.Add(t);
            }
            return list;
        }

        void Hide(Transform t)
        {
            if (!t || rest.ContainsKey(t)) return;
            rest[t] = new Pose { position = t.localPosition, scale = t.localScale };
            t.gameObject.SetActive(false);
        }

        void Dim(Light l)
        {
            if (!l || lightRest.ContainsKey(l)) return;
            lightRest[l] = l.intensity;
            l.intensity = 0f;
        }

        IEnumerator Reveal(List<Transform> targets, Transform origin, float stagger, float duration, bool clicks = false)
        {
            if (targets.Count == 0) yield break;
            foreach (Transform t in targets)
            {
                t.localScale = Vector3.zero;
                t.gameObject.SetActive(true);
            }

            float start = Time.time;
            bool done = false;
            // Le clic part quand la brique touche sa place (fin de la courbe), pas quand elle quitte le bac.
            var clicked = new bool[targets.Count];
            while (!done)
            {
                done = true;
                for (int i = 0; i < targets.Count; i++)
                {
                    Transform t = targets[i];
                    Pose pose = rest[t];
                    float u = Mathf.Clamp01((Time.time - start - i * stagger) / duration);
                    if (u < 1f) done = false;
                    if (clicks && !clicked[i] && u >= 0.72f)
                    {
                        clicked[i] = true;
                        Click();
                    }

                    Vector3 from = origin && t.parent
                        ? t.parent.InverseTransformPoint(origin.position)
                        : pose.position + Vector3.up * 0.5f;
                    float ease = 1f - Mathf.Pow(1f - u, 3f);
                    Vector3 position = Vector3.Lerp(from, pose.position, ease);
                    position.y += Mathf.Sin(u * Mathf.PI) * (origin ? 0.35f : 0.05f);
                    t.localPosition = position;
                    t.localScale = pose.scale * EaseOutBack(u);
                }
                yield return null;
            }
        }

        void Click()
        {
            if (!sfx || brickClicks == null || brickClicks.Length == 0) return;
            AudioClip clip = brickClicks[Random.Range(0, brickClicks.Length)];
            sfx.pitch = Random.Range(0.94f, 1.08f);
            sfx.PlayOneShot(clip, Random.Range(0.55f, 0.8f));
        }

        static float EaseOutBack(float u)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float v = u - 1f;
            return 1f + c3 * v * v * v + c1 * v * v;
        }

        IEnumerator PowerOn(Renderer screen)
        {
            if (!screen) yield break;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
            {
                SetFloat(screen, PowerId, t);
                yield return null;
            }
            SetFloat(screen, PowerId, 1f);
        }

        IEnumerator FadeIn(Light l, float seconds)
        {
            if (!l || !lightRest.TryGetValue(l, out float target)) yield break;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                l.intensity = target * t * t;
                yield return null;
            }
            l.intensity = target;
        }

        void Highlight(Transform focus)
        {
            foreach (Renderer r in highlighted) if (r) SetFloat(r, HighlightId, 0f);
            highlighted.Clear();
            foreach (GameObject o in outlines) if (o) Destroy(o);
            outlines.Clear();
            if (!focus)
            {
                rig.SetFocus(null);
                return;
            }

            bool any = false;
            Bounds bounds = new Bounds(focus.position, Vector3.zero);
            foreach (Renderer r in focus.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                SetFloat(r, HighlightId, 1f);
                highlighted.Add(r);
                AddOutline(r);
                if (any) bounds.Encapsulate(r.bounds);
                else bounds = r.bounds;
                any = true;
            }
            rig.SetFocus(bounds.center);
        }

        /// <summary>Contour lumineux : copie du maillage, attachée à l'objet (elle suit ses animations).</summary>
        void AddOutline(Renderer r)
        {
            if (!outline || !(r is MeshRenderer) || !r.sharedMaterial || r.sharedMaterial.shader.name != "Portfolio/BrickPlastic") return;
            MeshFilter filter = r.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh) return;
            var go = new GameObject("Contour");
            go.transform.SetParent(r.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer copy = go.AddComponent<MeshRenderer>();
            var slots = new Material[filter.sharedMesh.subMeshCount];
            for (int i = 0; i < slots.Length; i++) slots[i] = outline;
            copy.sharedMaterials = slots;
            copy.shadowCastingMode = ShadowCastingMode.Off;
            copy.receiveShadows = false;
            outlines.Add(go);
        }

        void SetFloat(Renderer r, int id, float value)
        {
            if (!r) return;
            r.GetPropertyBlock(block);
            block.SetFloat(id, value);
            r.SetPropertyBlock(block);
        }
    }
}
