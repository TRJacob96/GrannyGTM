using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace GTM
{
    // A button on the start screen: grows a little when pointed at, pops when pressed, and a lit layer fades in
    // and out when it is chosen.
    public class GTMStageButton : MonoBehaviour
    {
        public Action onClick;
        public Renderer view;
        public Renderer lit;
        public Color tint = Color.white;
        public float hoverScale = 1.06f;
        public float idle;            // a slow breathing, to show what to press next
        public bool selected;
        public bool hovered;
        public int choice;            // which of a row of choices this button is (the same choice can be on two screens)

        Vector3 baseScale;
        Material viewMaterial;
        Material litMaterial;
        float amount = 1f;
        float pulse;
        float chosen;
        bool started;

        void Start()
        {
            baseScale = transform.localScale;
            viewMaterial = view != null ? view.material : null;
            litMaterial = lit != null ? lit.material : null;
            chosen = selected ? 1f : 0f;
            started = true;
        }

        public void Pulse()
        {
            pulse = 0.12f;
        }

        void Update()
        {
            if (!started || viewMaterial == null)
            {
                return;
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            amount = Mathf.Lerp(amount, hovered ? hoverScale : 1f, 1f - Mathf.Exp(-14f * dt));
            pulse = Mathf.Lerp(pulse, 0f, 1f - Mathf.Exp(-10f * dt));
            chosen = Mathf.Lerp(chosen, selected ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));
            float breathe = idle > 0f ? Mathf.Sin(Time.unscaledTime * 3.2f) * idle : 0f;
            transform.localScale = baseScale * (amount + pulse + breathe);

            Color c = tint;
            if (hovered)
            {
                c = Color.Lerp(c, Color.white, 0.22f);
            }
            viewMaterial.color = c;
            if (litMaterial != null)
            {
                litMaterial.color = new Color(1f, 1f, 1f, chosen);
            }
        }
    }

    // The start screen. It is a world of its own, far below the house, and is thrown away when the house loads.
    // It has pages, one in front of you at a time:
    //   Loading  the key art and a loading bar (when the game starts, and while the house loads)
    //   Terms    the warnings, terms and privacy text, which must be scrolled to the end (the first time only)
    //   Menu     how hard Granny is, the extra lock, how tall you feel, the colour of the gorilla, PLAY
    //   Welcome  the story, and CONTINUE
    //   Pause    the game is frozen: RESUME, or back to the start screen (opened by the menu button in the house)
    //   Room     the settings room: a room to walk around in, with the settings on its walls (GTMStageRoom.cs)
    // This file has the menu and the pointing; GTMStagePages.cs has the other pages.
    public partial class GTMCharacterStage : MonoBehaviour
    {
        enum Page
        {
            Loading = 0,
            Terms = 1,
            Menu = 2,
            Welcome = 3,
            Pause = 4,
            Room = 5
        }

        static GTMCharacterStage current;
        static bool splashShown;          // the logo screen is shown once each time the app starts
        static bool openAsPause;          // set just before the stage is made, to open it as the pause screen
        static bool openAsLeave;          // ... and to leave for the start screen at once (the hand panel's MAIN MENU)
        bool pauseBuilt;                  // the pause screen exists (it is only made when it is needed)

        const float Ring = 2.6f;          // how far from you the panels are
        const float SideAngle = 38f;      // the two side panels, left and right of the middle
        const int QBack = 1990;
        const int QPanel = 2100;
        const int QButton = 2110;
        const int QLit = 2120;
        const int QText = 2300;

        Camera cam;
        Transform content;
        readonly Transform[] roots = new Transform[6];
        Transform backdrop;               // the glows and sparkles; everything but the room has them
        Transform buildRoot;
        Page page = Page.Loading;
        Texture2D glow;
        Transform sparkles;
        LineRenderer laser;
        Transform dot;
        GTMStageButton hover;
        readonly List<GTMStageButton> swatches = new List<GTMStageButton>();
        readonly List<GTMStageButton> difficulty = new List<GTMStageButton>();
        readonly List<GTMStageButton> heights = new List<GTMStageButton>();
        readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        readonly List<Camera> hiddenCameras = new List<Camera>();
        GTMAvatar preview;
        Transform previewHolder;
        float previewBase;
        GTMStageButton lockButton;
        GTMLabel lockState;
        GTMLabel difficultyNote;
        GTMLabel heightNote;
        GTMLabel status;
        GTMLabel problem;
        bool driven;
        float nextStatus;
        bool pointRight = true;
        bool pointedWithHand;
        float dwell;
        GTMStageButton dwellTarget;
        bool starting;
        bool leaving;                     // going back to the start screen from the pause screen
        bool holdingPause;                // this stage is what has the game frozen
        float opened;

        // the night behind everything: a deep grey, lit by big soft lights in paler greys
        static readonly Color Ink = new Color(0.085f, 0.085f, 0.09f);
        static readonly Color White = new Color(1f, 1f, 1f, 0.9f);

        static readonly Color[] DifficultyColours =
        {
            new Color(0.30f, 0.78f, 1.00f),     // Practice
            new Color(0.38f, 0.90f, 0.42f),     // Easy
            new Color(1.00f, 0.86f, 0.22f),     // Normal
            new Color(1.00f, 0.52f, 0.16f),     // Hard
            new Color(1.00f, 0.22f, 0.30f)      // Extreme
        };

        static readonly Color[] HeightColours =
        {
            new Color(0.30f, 0.58f, 1.00f),     // Tall
            new Color(0.15f, 0.82f, 0.85f),     // Medium
            new Color(0.38f, 0.88f, 0.36f),     // Short
            new Color(1.00f, 0.40f, 0.72f)      // Tiny
        };

        public static bool IsOpen
        {
            get { return current != null; }
        }

        public static void Open()
        {
            if (current != null)
            {
                return;
            }
            GameObject go = new GameObject("GTM Character Stage");
            go.transform.position = new Vector3(0f, -400f, 0f);
            current = go.AddComponent<GTMCharacterStage>();
        }

        public static void CloseIfOpen()
        {
            if (current != null)
            {
                current.Close();
            }
        }

        // the menu button in the house: freezes the game and shows the pause screen
        public static void OpenPause()
        {
            if (current != null)
            {
                return;
            }
            openAsPause = true;
            Open();
        }

        // MAIN MENU on the hand panel: no pause screen, straight to the loading picture and the start screen
        public static void LeaveToMenu()
        {
            if (current != null)
            {
                return;
            }
            openAsPause = true;
            openAsLeave = true;
            Open();
        }

        // the menu button, clicked while the start screen or the pause screen is up
        public static void OnMenuButton()
        {
            if (current != null)
            {
                current.MenuButton();
            }
        }

        void MenuButton()
        {
            if (starting || leaving)
            {
                return;
            }
            if (page == Page.Pause)
            {
                Resume();
            }
            else if (page == Page.Room || page == Page.Welcome)
            {
                ShowPage(Page.Menu);
            }
        }

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            bool pause = openAsPause;
            openAsPause = false;
            bool leave = openAsLeave;
            openAsLeave = false;
            if (pause)
            {
                // the house stops while this screen is up (see GTMPause)
                GTMPause.Begin();
                holdingPause = true;
            }
            else
            {
                GTMPause.Clear();
            }

            GameObject camGo = new GameObject("Stage Camera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Ink;
            cam.depth = 100f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.allowHDR = false;

            content = new GameObject("Content").transform;
            content.SetParent(transform, false);
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject r = new GameObject("Page " + (Page)i);
                r.transform.SetParent(content, false);
                r.SetActive(false);
                roots[i] = r.transform;
            }
            buildRoot = roots[(int)Page.Menu];

            HideOthers();
            SceneManager.sceneLoaded += OnSceneLoaded;
            GTMPerformance.Foveation(1);      // the menu has small text all over it: draw it sharp

            glow = GTMUI.Glow(128, Color.white);
            Build(BuildBackdrop);
            Build(BuildLoadingPage);
            Build(BuildPointer);

            if (pause)
            {
                if (leave)
                {
                    // the pause screen is only built if leaving fails
                    LeaveGame();
                    return;
                }
                // only what the pause screen needs; the start screen is built if you leave the game
                Build(BuildPause);
                pauseBuilt = true;
                ShowPage(Page.Pause);
                return;
            }

            bool logo = !splashShown;
            splashShown = true;
            opened = Time.unscaledTime;
            if (logo)
            {
                // the key art and the bar come first; the rest of the screens are built behind it, a piece a frame
                splashStart = Time.unscaledTime;
                splashFirstRun = !GTMSettings.TermsAccepted;
                ShowPage(Page.Loading);
                StartCoroutine(BuildRest());
            }
            else
            {
                BuildEverything();
                EnterFirstPage();
            }
        }

        // a problem in one part of the screen must not leave it without the others (above all the PLAY button)
        void Build(Action part)
        {
            try
            {
                part();
            }
            catch (Exception e)
            {
                Debug.LogError("GTM: the start screen could not build " + part.Method.Name + ": " + e);
            }
        }

        void BuildEverything()
        {
            Action[] parts = Parts();
            for (int i = 0; i < parts.Length; i++)
            {
                Build(parts[i]);
            }
        }

        Action[] Parts()
        {
            return new Action[]
            {
                BuildTitle, BuildGorilla, BuildDifficulty, BuildOptions, BuildHeight, BuildPlayButton, BuildStatus,
                BuildWelcome, BuildTerms
            };
        }

        IEnumerator BuildRest()
        {
            yield return null;          // let the logo reach the screen first
            Action[] parts = Parts();
            for (int i = 0; i < parts.Length; i++)
            {
                Build(parts[i]);
                built = (i + 1f) / parts.Length;
                yield return null;
            }
            built = 1f;
            ready = true;
        }

        // the first page after the logo: the terms the first time, the menu after that
        void EnterFirstPage()
        {
            if (!GTMSettings.TermsAccepted && termsBuilt)
            {
                ShowPage(Page.Terms);
            }
            else
            {
                ShowPage(Page.Menu);
            }
        }

        void ShowPage(Page next)
        {
            if (page == Page.Room && next != Page.Room)
            {
                LeaveRoom();
            }
            if (next == Page.Room)
            {
                EnsureRoom();
            }
            page = next;
            if (backdrop != null)
            {
                backdrop.gameObject.SetActive(next != Page.Room);
            }
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null)
                {
                    roots[i].gameObject.SetActive(i == (int)next);
                }
            }
            if (hover != null)
            {
                hover.hovered = false;
                hover = null;
            }
            dwell = 0f;
            dwellTarget = null;
            opened = Time.unscaledTime;      // the page settles into place
            if (next == Page.Room)
            {
                EnterRoom();
            }
            else
            {
                Recenter();
            }
        }

        // A page opens in front of you, whichever way you are facing and wherever you stand (you may have walked
        // round the play space, or been turned round in the house when the pause screen opened).
        void Recenter()
        {
            Vector3 p;
            Quaternion r;
            if (GTMInput.VRActive && GTMInput.HeadPose(out p, out r))
            {
                content.localPosition = new Vector3(p.x, 0f, p.z);
                content.localRotation = Quaternion.Euler(0f, GTMRig.Yaw(r), 0f);
            }
            else
            {
                content.localPosition = Vector3.zero;
                content.localRotation = Quaternion.identity;
            }
            Physics.SyncTransforms();
        }

        void OnEnable()
        {
            Application.onBeforeRender += BeforeRender;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= BeforeRender;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (holdingPause)
            {
                // never leave the house frozen behind
                holdingPause = false;
                GTMPause.End();
            }
        }

        // keep the view glued to the headset as late as possible
        void BeforeRender()
        {
            Drive();
            GTMInput.ApplyHead(cam.transform);
            if (page == Page.Room)
            {
                RoomVisuals();
            }
        }

        void LateUpdate()
        {
            if (page == Page.Room)
            {
                RoomVisuals();
            }
        }

        void Drive()
        {
            if (!driven && GTMInput.VRActive)
            {
                driven = true;
                GTMInput.DriveExternally(cam);
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!starting)
            {
                HideOthers();
            }
        }

        // the old menu scenes bring their own cameras and canvases; keep them out of the way
        void HideOthers()
        {
            foreach (Canvas c in FindObjectsOfType<Canvas>())
            {
                if (c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    c.enabled = false;
                    hiddenCanvases.Add(c);
                }
            }
            foreach (Camera c in FindObjectsOfType<Camera>())
            {
                if (c != cam && c.enabled)
                {
                    c.enabled = false;
                    hiddenCameras.Add(c);
                }
            }
        }

        // ---------------------------------------------------------------- building

        // a flat picture, facing the way its parent does
        GameObject Quad(string name, Transform parent, Vector3 pos, Vector2 size, Texture2D tex, Color tint, int queue, bool solid)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = GTMUI.Flat(tex, GTMUI.Menu(tint), queue);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (!solid)
            {
                Destroy(go.GetComponent<Collider>());
            }
            return go;
        }

        // a panel on the ring of panels around you, turned to face you (on the page being built)
        Transform Anchor(string name, float degrees, float height)
        {
            float a = degrees * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            GameObject go = new GameObject(name);
            go.transform.SetParent(buildRoot, false);
            go.transform.localPosition = dir * Ring + Vector3.up * height;
            go.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            return go.transform;
        }

        GTMLabel Label(Transform parent, string text, Vector3 pos, float size)
        {
            return GTMLabel.Create(parent, text, pos + new Vector3(0f, 0f, -0.012f), Quaternion.identity, size, QText);
        }

        // a rounded panel that goes from one colour at the top to another at the bottom, with an edge
        Texture2D Panel(int w, int h, int radius, Color top, Color bottom, Color edge)
        {
            return GTMUI.RoundedRect(w, h, radius, GTMUI.Menu(top), GTMUI.Menu(bottom), GTMUI.Menu(edge), 4);
        }

        Texture2D Pill(int w, int h, Color top, Color bottom, Color edge, int edgePx)
        {
            return GTMUI.RoundedRect(w, h, h / 2, GTMUI.Menu(top), GTMUI.Menu(bottom), GTMUI.Menu(edge), edgePx);
        }

        // the same colour, dimmed and darkened: a choice that is not picked
        static Color Deep(Color c)
        {
            Color d = Color.Lerp(c, new Color(0.08f, 0.04f, 0.2f, 1f), 0.62f);
            d.a = 0.96f;
            return d;
        }

        static Color Bright(Color c, float amount)
        {
            return new Color(c.r * amount, c.g * amount, c.b * amount, c.a);
        }

        GTMStageButton Button(string name, Transform parent, Vector3 pos, Vector2 size, Texture2D normal, Texture2D chosen, Action click, bool selected)
        {
            GameObject go = Quad(name, parent, pos, size, normal, Color.white, QButton, true);
            GTMStageButton b = go.AddComponent<GTMStageButton>();
            b.view = go.GetComponent<Renderer>();
            b.selected = selected;
            b.onClick = click;
            if (chosen != null)
            {
                GameObject lit = Quad("Lit", go.transform, new Vector3(0f, 0f, -0.001f), Vector2.one, chosen, new Color(1f, 1f, 1f, 0f), QLit, false);
                b.lit = lit.GetComponent<Renderer>();
            }
            return b;
        }

        // a soft glow behind something, in a colour
        void Halo(string name, Transform parent, Vector3 pos, Vector2 size, Color colour, int queue)
        {
            Quad(name, parent, pos, size, glow, colour, queue, false);
        }

        void BuildBackdrop()
        {
            // big soft colours far behind everything, and sparkles all around
            backdrop = new GameObject("Backdrop").transform;
            backdrop.SetParent(content, false);
            GameObject floor = Quad("Floor glow", backdrop, new Vector3(0f, 0.01f, Ring), new Vector2(14f, 14f), glow, new Color(0.55f, 0.3f, 1f, 0.6f), QBack, false);
            floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Halo("Glow pink", backdrop, new Vector3(-4.8f, 2.4f, 5.2f), new Vector2(10f, 8f), new Color(1f, 0.25f, 0.6f, 0.62f), QBack + 1);
            Halo("Glow cyan", backdrop, new Vector3(4.8f, 1.9f, 5.2f), new Vector2(10f, 8f), new Color(0.1f, 0.85f, 1f, 0.55f), QBack + 2);
            Halo("Glow violet", backdrop, new Vector3(0f, 2.1f, Ring + 1f), new Vector2(8f, 6f), new Color(0.62f, 0.35f, 1f, 0.55f), QBack + 3);
            Halo("Glow gold", backdrop, new Vector3(0f, 0.3f, 6.5f), new Vector2(13f, 4.5f), new Color(1f, 0.6f, 0.12f, 0.45f), QBack + 4);
            BuildSparkles();
        }

        // little coloured lights on a dome around you, in one mesh so it costs one draw
        void BuildSparkles()
        {
            const int count = 110;
            System.Random rnd = new System.Random(11);
            Vector3[] verts = new Vector3[count * 4];
            Vector2[] uvs = new Vector2[count * 4];
            Color[] colours = new Color[count * 4];
            int[] tris = new int[count * 6];
            Color[] palette =
            {
                new Color(0.95f, 0.95f, 0.95f), new Color(0.78f, 0.78f, 0.78f), new Color(0.6f, 0.6f, 0.6f),
                new Color(0.86f, 0.86f, 0.86f), new Color(0.68f, 0.68f, 0.68f)
            };
            Vector3 eye = new Vector3(0f, 1.6f, 0f);
            for (int i = 0; i < count; i++)
            {
                float yaw = (float)(rnd.NextDouble() * 360.0);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float dist = Mathf.Lerp(5f, 9f, (float)rnd.NextDouble());
                Vector3 pos = eye + dir * dist + Vector3.up * Mathf.Lerp(-1.2f, 4.5f, (float)rnd.NextDouble());
                float half = Mathf.Lerp(0.06f, 0.22f, (float)rnd.NextDouble());
                Vector3 toEye = (eye - pos).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, toEye).normalized;
                Vector3 up = Vector3.Cross(toEye, right);
                Color c = palette[rnd.Next(palette.Length)];
                c.a = Mathf.Lerp(0.55f, 1f, (float)rnd.NextDouble());
                int v = i * 4;
                verts[v] = pos - right * half - up * half;
                verts[v + 1] = pos + right * half - up * half;
                verts[v + 2] = pos + right * half + up * half;
                verts[v + 3] = pos - right * half + up * half;
                uvs[v] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(0f, 1f);
                colours[v] = colours[v + 1] = colours[v + 2] = colours[v + 3] = c;
                int t = i * 6;
                tris[t] = v;
                tris[t + 1] = v + 2;
                tris[t + 2] = v + 1;
                tris[t + 3] = v;
                tris[t + 4] = v + 3;
                tris[t + 5] = v + 2;
            }
            Mesh mesh = new Mesh();
            mesh.name = "GTM Sparkles";
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colours;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            GameObject go = new GameObject("Sparkles");
            go.transform.SetParent(backdrop != null ? backdrop : content, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GTMUI.Flat(glow, Color.white, QBack + 10);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            sparkles = go.transform;
        }

        void BuildTitle()
        {
            buildRoot = roots[(int)Page.Menu];
            Transform t = Anchor("Title", 0f, 2.62f);
            Halo("Title glow", t, new Vector3(0f, 0f, 0.01f), new Vector2(3.2f, 1.5f), new Color(1f, 0.45f, 0.35f, 0.5f), QPanel - 10);
            Quad("Title panel", t, Vector3.zero, new Vector2(1.9f, 0.68f), Panel(384, 137, 52, new Color(1f, 0.3f, 0.62f, 0.96f), new Color(1f, 0.62f, 0.16f, 0.96f), White), Color.white, QPanel, false);
            Label(t, "GRANNY GTM", new Vector3(0f, 0.08f, 0f), 0.0185f);
            Label(t, "Gorilla Tag movement in Granny's house", new Vector3(0f, -0.2f, 0f), 0.0052f);
        }

        void BuildGorilla()
        {
            buildRoot = roots[(int)Page.Menu];
            preview = GTMAvatar.Create(GTMCharacters.SelectedId, 1f);
            AvatarInfo info = GTMCharacters.LoadInfo(GTMCharacters.SelectedId);
            if (preview == null || info == null)
            {
                return;
            }
            float size = 0.6f;
            preview.size = size;

            previewHolder = new GameObject("Gorilla").transform;
            previewHolder.SetParent(buildRoot, false);
            previewBase = 2.02f;
            previewHolder.localPosition = new Vector3(0f, previewBase, Ring);
            previewHolder.localRotation = Quaternion.Euler(0f, 180f, 0f);
            preview.transform.SetParent(previewHolder, false);
            Halo("Gorilla glow", buildRoot, new Vector3(0f, previewBase, Ring + 0.2f), new Vector2(2.6f, 2.2f), new Color(0.75f, 0.5f, 1f, 0.55f), QPanel - 20);

            // the hands hang at the sides, as they do in the rest pose
            Transform head = new GameObject("head").transform;
            Transform left = new GameObject("left").transform;
            Transform right = new GameObject("right").transform;
            head.SetParent(previewHolder, false);
            left.SetParent(previewHolder, false);
            right.SetParent(previewHolder, false);
            left.localPosition = info.wristL * size;
            right.localPosition = info.wristR * size;
            left.localRotation = info.handRestL;
            right.localRotation = info.handRestR;
            preview.wristOffset = Vector3.zero;
            preview.headTarget = head;
            preview.leftTarget = left;
            preview.rightTarget = right;
            preview.SetColor(GTMCharacters.SelectedTint);
        }

        void BuildDifficulty()
        {
            buildRoot = roots[(int)Page.Menu];
            Transform t = Anchor("Difficulty", -SideAngle, 1.42f);
            Quad("Difficulty panel", t, Vector3.zero, new Vector2(1.5f, 1.95f),
                Panel(256, 332, 44, new Color(0.52f, 0.24f, 0.95f, 0.95f), new Color(0.2f, 0.14f, 0.6f, 0.96f), new Color(0.55f, 0.95f, 1f, 0.95f)), Color.white, QPanel, false);
            Label(t, "HOW HARD IS GRANNY", new Vector3(0f, 0.78f, 0f), 0.0064f);

            int selected = GTMSettings.Difficulty;
            for (int i = 0; i < GTMSettings.DifficultyNames.Length; i++)
            {
                int captured = i;
                Color c = DifficultyColours[i];
                Texture2D normal = Pill(512, 90, Deep(c), Bright(Deep(c), 0.7f), new Color(1f, 1f, 1f, 0.3f), 3);
                Texture2D chosen = Pill(512, 90, c, Bright(c, 0.72f), White, 5);
                Vector3 pos = new Vector3(0f, 0.44f - i * 0.27f, -0.01f);
                GTMStageButton b = Button("Difficulty " + GTMSettings.DifficultyNames[i], t, pos, new Vector2(1.2f, 0.21f), normal, chosen, delegate { PickDifficulty(captured); }, i == selected);
                b.hoverScale = 1.06f;
                difficulty.Add(b);
                Label(t, GTMSettings.DifficultyNames[i], pos, 0.0078f);
            }
            difficultyNote = Label(t, GTMSettings.DifficultyNotes[selected], new Vector3(0f, -0.86f, 0f), 0.0052f);
        }

        // the extra lock and the colour of the fur, on the panel to the right
        void BuildOptions()
        {
            buildRoot = roots[(int)Page.Menu];
            Transform t = Anchor("Options", SideAngle, 1.42f);
            Quad("Options panel", t, Vector3.zero, new Vector2(1.5f, 1.95f),
                Panel(256, 332, 44, new Color(0.08f, 0.8f, 0.84f, 0.95f), new Color(0.1f, 0.3f, 0.72f, 0.96f), new Color(1f, 0.95f, 0.4f, 0.95f)), Color.white, QPanel, false);

            Label(t, "EXTRA LOCK", new Vector3(0f, 0.8f, 0f), 0.0085f);
            Texture2D off = Pill(256, 70, new Color(0.1f, 0.22f, 0.5f, 0.96f), new Color(0.05f, 0.12f, 0.34f, 0.96f), new Color(1f, 1f, 1f, 0.35f), 3);
            Texture2D on = Pill(256, 70, new Color(1f, 0.82f, 0.22f, 1f), new Color(1f, 0.5f, 0.16f, 1f), White, 5);
            lockButton = Button("Extra lock toggle", t, new Vector3(0f, 0.47f, -0.01f), new Vector2(1.1f, 0.3f), off, on, ToggleLock, GTMSettings.ExtraLock);
            lockButton.hoverScale = 1.06f;
            lockState = Label(t, LockText(), new Vector3(0f, 0.47f, 0f), 0.012f);
            Label(t, "One more lock on the way out.\nExtreme always has it.", new Vector3(0f, 0.17f, 0f), 0.0047f);

            Label(t, "FUR COLOUR", new Vector3(0f, -0.2f, 0f), 0.0085f);
            int selected = GTMCharacters.SelectedColor;
            Texture2D plain = GTMUI.Circle(128, Color.white, new Color(1f, 1f, 1f, 0.5f), 4);
            Texture2D ringed = GTMUI.Circle(128, new Color(1f, 1f, 1f, 0f), Color.white, 14);
            for (int i = 0; i < GTMCharacters.Palette.Length; i++)
            {
                int captured = i;
                Vector3 pos = new Vector3((i % 3 - 1) * 0.42f, -0.46f - (i / 3) * 0.34f, -0.01f);
                GTMStageButton b = Button("Colour " + i, t, pos, new Vector2(0.28f, 0.28f), plain, ringed, delegate { PickColour(captured); }, i == selected);
                b.tint = GTMCharacters.Palette[i];
                b.hoverScale = 1.14f;
                swatches.Add(b);
            }
        }

        string LockText()
        {
            return GTMSettings.ExtraLock ? "ON" : "OFF";
        }

        // how tall you feel: the higher the floor, the less you have to bend to touch it
        void BuildHeight()
        {
            buildRoot = roots[(int)Page.Menu];
            Transform t = Anchor("Height", 0f, 1.3f);
            Halo("Height glow", t, new Vector3(0f, 0f, 0.01f), new Vector2(3.3f, 1.4f), new Color(1f, 0.75f, 0.2f, 0.4f), QPanel - 10);
            Quad("Height panel", t, Vector3.zero, new Vector2(2.05f, 0.76f),
                Panel(410, 152, 50, new Color(1f, 0.82f, 0.22f, 0.97f), new Color(0.98f, 0.48f, 0.16f, 0.97f), White), Color.white, QPanel, false);
            Label(t, "HOW TALL DO YOU FEEL?", new Vector3(0f, 0.27f, 0f), 0.0066f);

            int selected = GTMSettings.Height;
            for (int i = 0; i < GTMSettings.HeightNames.Length; i++)
            {
                int captured = i;
                Color c = HeightColours[i];
                Texture2D normal = Pill(256, 88, Deep(c), Bright(Deep(c), 0.7f), new Color(1f, 1f, 1f, 0.35f), 3);
                Texture2D chosen = Pill(256, 88, c, Bright(c, 0.72f), Color.white, 5);
                Vector3 pos = new Vector3(-0.72f + i * 0.48f, -0.01f, -0.01f);
                GTMStageButton b = Button("Height " + GTMSettings.HeightNames[i], t, pos, new Vector2(0.44f, 0.2f), normal, chosen, delegate { PickHeight(captured); }, i == selected);
                b.hoverScale = 1.08f;
                b.choice = i;
                heights.Add(b);
                Label(t, GTMSettings.HeightNames[i], pos, 0.0072f);
            }
            heightNote = Label(t, GTMSettings.HeightNotes[selected], new Vector3(0f, -0.27f, 0f), 0.0056f);
        }

        void BuildPlayButton()
        {
            buildRoot = roots[(int)Page.Menu];
            Transform t = Anchor("Play", 0f, 0.56f);
            Halo("Play glow", t, new Vector3(0f, 0f, 0.01f), new Vector2(4.2f, 1.2f), new Color(0.4f, 1f, 0.5f, 0.5f), QPanel - 10);
            Texture2D tex = Pill(512, 114, new Color(0.62f, 1f, 0.42f, 1f), new Color(0.1f, 0.74f, 0.46f, 1f), White, 5);
            GTMStageButton b = Button("Play", t, new Vector3(-0.72f, 0f, 0f), new Vector2(1.45f, 0.38f), tex, null, StartGame, false);
            b.hoverScale = 1.07f;
            b.idle = 0.012f;
            Label(t, "PLAY", new Vector3(-0.72f, 0f, 0f), 0.0175f);

            // the settings room: a room to walk around in, with more settings, a computer and the controls
            Texture2D room = Pill(512, 114, new Color(0.55f, 0.85f, 1f, 1f), new Color(0.35f, 0.3f, 0.95f, 1f), White, 5);
            GTMStageButton r = Button("Settings room", t, new Vector3(0.78f, 0f, 0f), new Vector2(1.35f, 0.38f), room, null, delegate { ShowPage(Page.Room); }, false);
            r.hoverScale = 1.07f;
            Label(t, "SETTINGS ROOM", new Vector3(0.78f, 0f, 0f), 0.0074f);
        }

        void BuildStatus()
        {
            buildRoot = roots[(int)Page.Menu];
            status = GTMLabel.Create(buildRoot, GTMInput.Describe(), new Vector3(0f, 0.22f, Ring - 0.05f), Quaternion.identity, 0.0038f, QText);
            problem = GTMLabel.Create(buildRoot, GTMDiagnostics.Summary(), new Vector3(0f, 0.14f, Ring - 0.05f), Quaternion.identity, 0.0034f, QText);
        }

        // the beam and the dot that point at the buttons (only on this screen)
        void BuildPointer()
        {
            GameObject go = new GameObject("Laser");
            go.transform.SetParent(transform, false);
            laser = go.AddComponent<LineRenderer>();
            laser.positionCount = 2;
            laser.startWidth = 0.006f;
            laser.endWidth = 0.003f;
            laser.sharedMaterial = GTMUI.Flat(null, new Color(0.9f, 0.9f, 0.9f, 0.85f), 3000);
            laser.useWorldSpace = true;
            laser.enabled = false;

            dot = Quad("Dot", transform, Vector3.zero, new Vector2(0.03f, 0.03f), GTMUI.Circle(32, Color.white, Color.white, 0), new Color(0.9f, 0.9f, 0.9f, 1f), 3001, false).transform;
            dot.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- choosing

        void PickColour(int index)
        {
            GTMCharacters.SelectedColor = index;
            for (int i = 0; i < swatches.Count; i++)
            {
                swatches[i].selected = i == index;
            }
            if (preview != null)
            {
                preview.SetColor(GTMCharacters.Palette[index]);
            }
        }

        void PickDifficulty(int index)
        {
            GTMSettings.Difficulty = index;
            for (int i = 0; i < difficulty.Count; i++)
            {
                difficulty[i].selected = i == index;
            }
            difficultyNote.Text = GTMSettings.DifficultyNotes[index];
            RefreshLock();
        }

        void PickHeight(int index)
        {
            GTMSettings.Height = index;
            for (int i = 0; i < heights.Count; i++)
            {
                heights[i].selected = heights[i].choice == index;
            }
            if (heightNote != null)
            {
                heightNote.Text = GTMSettings.HeightNotes[index];
            }
            if (roomHeightNote != null)
            {
                roomHeightNote.Text = GTMSettings.HeightNotes[index];
            }
            HeightChanged();
        }

        void ToggleLock()
        {
            if (GTMSettings.LockForced)
            {
                return;
            }
            GTMSettings.ExtraLock = !GTMSettings.ExtraLock;
            RefreshLock();
        }

        void RefreshLock()
        {
            lockButton.selected = GTMSettings.ExtraLock;
            lockState.Text = LockText();
        }

        // ---------------------------------------------------------------- starting

        // PLAY: the story first
        void StartGame()
        {
            if (starting)
            {
                return;
            }
            if (welcomeBuilt)
            {
                if (daysLine != null)
                {
                    daysLine.Text = GTMSettings.DaysLine;
                }
                ShowPage(Page.Welcome);
            }
            else
            {
                Continue();
            }
        }

        // CONTINUE on the story page. The house is big. Loading it in one go freezes the headset for seconds (and
        // Android may decide the app has hung), so it loads in the background while this screen stays alive and
        // shows how far it has got.
        void Continue()
        {
            if (starting)
            {
                return;
            }
            starting = true;
            GTMSettings.ApplyToGame();
            if (laser != null)
            {
                laser.enabled = false;
            }
            if (dot != null)
            {
                dot.gameObject.SetActive(false);
            }
            SetProgress(0f, "Loading...");
            ShowPage(Page.Loading);
            StartCoroutine(LoadGame());
        }

        IEnumerator LoadGame()
        {
            // let the loading page reach the screen first
            yield return null;
            yield return null;
            GTMDiagnostics.GameStarting();
            AsyncOperation op = null;
            try
            {
                op = SceneManager.LoadSceneAsync("Scene");
            }
            catch (Exception e)
            {
                Debug.LogError("GTM: could not start loading the game: " + e.Message);
            }
            if (op == null)
            {
                SetProgress(0f, "Could not load the game");
                yield return new WaitForSecondsRealtime(3f);
                starting = false;
                ShowPage(Page.Menu);
                yield break;
            }
            float shownProgress = 0f;
            while (!op.isDone)
            {
                float target = Mathf.Clamp01(op.progress / 0.9f);
                shownProgress = Mathf.MoveTowards(shownProgress, target, Time.unscaledDeltaTime * 0.8f);
                SetProgress(shownProgress, "Loading the house...  " + Mathf.RoundToInt(shownProgress * 100f) + "%");
                yield return null;
            }
        }

        public void Close()
        {
            LeaveRoom();
            foreach (Canvas c in hiddenCanvases)
            {
                if (c != null)
                {
                    c.enabled = true;
                }
            }
            foreach (Camera c in hiddenCameras)
            {
                if (c != null)
                {
                    c.enabled = true;
                }
            }
            current = null;
            Destroy(gameObject);
        }

        // ---------------------------------------------------------------- pointing

        int failures;

        void Update()
        {
            try
            {
                Frame();
            }
            catch (Exception e)
            {
                if (failures++ < 3)
                {
                    Debug.LogError("GTM: the start screen had a problem: " + e);
                }
            }
        }

        void Frame()
        {
            Drive();
            GTMInput.ApplyHead(cam.transform);

            if (sparkles != null)
            {
                sparkles.Rotate(0f, 1.6f * Time.unscaledDeltaTime, 0f, Space.Self);
            }
            AnimateLoading();
            if (starting || leaving)
            {
                return;
            }

            // everything settles into place when a page opens (the room stays as it is: you are standing in it)
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - opened) / 0.5f));
            content.localScale = Vector3.one * (page == Page.Room ? 1f : Mathf.Lerp(0.9f, 1f, k));
            if (page == Page.Room)
            {
                RoomStep();
            }
            else if (page == Page.Pause)
            {
                TickPause();
            }

            if (page == Page.Loading)
            {
                // the logo screen at the start of the app: nothing to press, just wait for it
                TickSplash();
                if (laser != null)
                {
                    laser.enabled = false;
                }
                if (dot != null)
                {
                    dot.gameObject.SetActive(false);
                }
                return;
            }

            Ray ray;
            bool click;
            bool haveRay = GetRay(out ray, out click);

            GTMStageButton hit = null;
            RaycastHit info;
            float reach = 8f;
            // while the game is paused no physics step happens: the buttons are told to the physics engine by hand
            Physics.SyncTransforms();
            if (haveRay && Physics.Raycast(ray, out info, reach, PointerMask, QueryTriggerInteraction.Ignore))
            {
                hit = info.collider.GetComponent<GTMStageButton>();
                reach = info.distance;
            }

            if (hover != null && hover != hit)
            {
                hover.hovered = false;
            }
            if (hit != null && hit != hover && pointedWithHand)
            {
                GTMInput.Buzz(pointRight, 0.12f, 0.03f);
            }
            hover = hit;
            if (hover != null)
            {
                hover.hovered = true;
                if (click && hover.onClick != null)
                {
                    hover.Pulse();
                    if (pointedWithHand)
                    {
                        GTMInput.Buzz(pointRight, 0.4f, 0.06f);
                    }
                    Action act = hover.onClick;
                    act();
                    if (current != this)
                    {
                        return;
                    }
                }
            }

            if (page == Page.Terms)
            {
                TickTerms(ray, haveRay);
            }

            // the beam and the dot are shown for the controller and for the gaze pointer, never for the mouse
            bool beam = haveRay && (pointedWithHand || GTMInput.VRActive) && laser != null && dot != null && !starting;
            if (laser != null)
            {
                laser.enabled = beam;
            }
            if (dot != null)
            {
                dot.gameObject.SetActive(beam);
            }
            if (beam)
            {
                Vector3 end = ray.origin + ray.direction * reach;
                laser.SetPosition(0, pointedWithHand ? ray.origin + ray.direction * 0.05f : ray.origin + ray.direction * 0.5f + Vector3.down * 0.05f);
                laser.SetPosition(1, end);
                dot.position = end - ray.direction * 0.01f;
                dot.rotation = cam.transform.rotation;
                float size = Mathf.Max(0.02f, reach * 0.011f);
                dot.localScale = new Vector3(size, size, 1f);
            }

            if (page == Page.Menu)
            {
                if (Time.unscaledTime >= nextStatus && status != null && problem != null)
                {
                    nextStatus = Time.unscaledTime + 0.5f;
                    status.Text = GTMInput.Describe();
                    problem.Text = GTMDiagnostics.Summary();
                }

                // the gorilla turns slowly and breathes a little
                if (previewHolder != null)
                {
                    previewHolder.Rotate(0f, 16f * Time.unscaledDeltaTime, 0f, Space.Self);
                    Vector3 p = previewHolder.localPosition;
                    p.y = previewBase + Mathf.Sin(Time.unscaledTime * 1.4f) * 0.018f;
                    previewHolder.localPosition = p;
                }
            }
        }

        // the pointer sees everything except the player's own body (the gorilla's layer)
        static int PointerMask
        {
            get { return ~(1 << 3); }
        }

        // True while the pointer's button is held down (the trigger of the hand that points, or the mouse).
        bool PointerHeld()
        {
            if (pointedWithHand)
            {
                return GTMInput.Held(pointRight ? Btn.RTrigger : Btn.LTrigger);
            }
            if (GTMInput.VRActive && GTMInput.HeadTracked)
            {
                return false;
            }
            return Input.GetMouseButton(0);
        }

        // Returns the pointing ray. A controller is used when there is one (the last one that pressed a
        // button wins), then the gaze with a short dwell click, then the mouse.
        bool GetRay(out Ray ray, out bool click)
        {
            click = false;
            Transform space = cam.transform.parent;

            Vector3 rp, lp;
            Quaternion rr, lr;
            bool haveRight = GTMInput.HandPose(true, out rp, out rr);
            bool haveLeft = GTMInput.HandPose(false, out lp, out lr);
            if (haveRight || haveLeft)
            {
                if (haveLeft && GTMInput.SelectPressed(false))
                {
                    pointRight = false;
                }
                else if (haveRight && GTMInput.SelectPressed(true))
                {
                    pointRight = true;
                }
                else if (pointRight && !haveRight)
                {
                    pointRight = false;
                }
                else if (!pointRight && !haveLeft)
                {
                    pointRight = true;
                }
                Vector3 pos = pointRight ? rp : lp;
                Quaternion rot = pointRight ? rr : lr;
                ray = new Ray(space.TransformPoint(pos), space.rotation * rot * Vector3.forward);
                click = GTMInput.SelectPressed(pointRight);
                pointedWithHand = true;
                dwell = 0f;
                return true;
            }
            pointedWithHand = false;

            if (GTMInput.VRActive && GTMInput.HeadTracked)
            {
                ray = new Ray(cam.transform.position, cam.transform.forward);
                click = GTMInput.SelectPressed(true) || GTMInput.SelectPressed(false);
                if (hover != null && hover == dwellTarget)
                {
                    dwell += Time.unscaledDeltaTime;
                    if (dwell > 1.4f)
                    {
                        click = true;
                        dwell = 0f;
                    }
                }
                else
                {
                    dwell = 0f;
                }
                dwellTarget = hover;
                return true;
            }

            ray = cam.ScreenPointToRay(Input.mousePosition);
            click = Input.GetMouseButtonDown(0);
            return true;
        }
    }
}
