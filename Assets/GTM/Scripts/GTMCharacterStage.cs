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
        public bool selected;
        public bool hovered;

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
            transform.localScale = baseScale * (amount + pulse);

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

    // The start screen: choose how hard Granny is, whether the way out gets an extra lock and the colour of the
    // gorilla, then press play. It is a world of its own, far below the house, and is thrown away when the house
    // loads.
    public class GTMCharacterStage : MonoBehaviour
    {
        static GTMCharacterStage current;

        const float Ring = 2.6f;          // how far from you the panels are
        const float SideAngle = 38f;      // the two side panels, left and right of the middle
        const int QPanel = 2100;
        const int QButton = 2110;
        const int QLit = 2120;
        const int QText = 2300;

        Camera cam;
        Transform content;
        LineRenderer laser;
        Transform dot;
        GTMStageButton hover;
        readonly List<GTMStageButton> swatches = new List<GTMStageButton>();
        readonly List<GTMStageButton> difficulty = new List<GTMStageButton>();
        readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        readonly List<Camera> hiddenCameras = new List<Camera>();
        GTMAvatar preview;
        Transform previewHolder;
        float previewBase;
        GTMStageButton lockButton;
        GTMLabel lockState;
        GTMLabel difficultyNote;
        GTMLabel status;
        GTMLabel problem;
        GTMLabel loading;
        bool driven;
        float nextStatus;
        bool pointRight = true;
        bool pointedWithHand;
        float dwell;
        GTMStageButton dwellTarget;
        bool starting;
        float opened;

        static readonly Color Ink = new Color(0.03f, 0.04f, 0.08f);
        static readonly Color PanelTop = new Color(0.14f, 0.17f, 0.27f, 0.88f);
        static readonly Color PanelBottom = new Color(0.07f, 0.09f, 0.17f, 0.9f);
        static readonly Color Edge = new Color(1f, 1f, 1f, 0.18f);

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

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Time.timeScale = 1f;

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

            HideOthers();
            SceneManager.sceneLoaded += OnSceneLoaded;
            GTMPerformance.Foveation(1);      // the menu has small text all over it: draw it sharp

            Build(BuildBackdrop);
            Build(BuildTitle);
            Build(BuildGorilla);
            Build(BuildDifficulty);
            Build(BuildOptions);
            Build(BuildPlayButton);
            Build(BuildStatus);
            Build(BuildPointer);
            opened = Time.unscaledTime;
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
        }

        // keep the view glued to the headset as late as possible
        void BeforeRender()
        {
            Drive();
            GTMInput.ApplyHead(cam.transform);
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
            r.sharedMaterial = GTMUI.Flat(tex, tint, queue);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (!solid)
            {
                Destroy(go.GetComponent<Collider>());
            }
            return go;
        }

        // a panel on the ring of panels around you, turned to face you
        Transform Anchor(string name, float degrees, float height)
        {
            float a = degrees * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            GameObject go = new GameObject(name);
            go.transform.SetParent(content, false);
            go.transform.localPosition = dir * Ring + Vector3.up * height;
            go.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            return go.transform;
        }

        GTMLabel Label(Transform parent, string text, Vector3 pos, float size)
        {
            return GTMLabel.Create(parent, text, pos + new Vector3(0f, 0f, -0.012f), Quaternion.identity, size, QText);
        }

        Texture2D PanelTexture(int w, int h, int radius)
        {
            return GTMUI.RoundedRect(w, h, radius, PanelTop, PanelBottom, Edge, 3);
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

        void BuildBackdrop()
        {
            // a soft light on the floor, and one behind the gorilla
            GameObject glow = Quad("Floor glow", content, new Vector3(0f, 0.01f, Ring), new Vector2(14f, 14f), GTMUI.Glow(256, new Color(0.25f, 0.45f, 0.9f, 0.45f)), Color.white, 2000, false);
            glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Quad("Backdrop glow", content, new Vector3(0f, 1.75f, Ring + 0.9f), new Vector2(7f, 5f), GTMUI.Glow(256, new Color(0.3f, 0.45f, 0.95f, 0.38f)), Color.white, 1990, false);
        }

        void BuildTitle()
        {
            Transform t = Anchor("Title", 0f, 2.62f);
            Quad("Title panel", t, Vector3.zero, new Vector2(1.9f, 0.68f), PanelTexture(384, 137, 52), Color.white, QPanel, false);
            Label(t, "GRANNY GTM", new Vector3(0f, 0.08f, 0f), 0.0185f);
            Label(t, "Gorilla Tag movement in Granny's house", new Vector3(0f, -0.2f, 0f), 0.0052f);
        }

        void BuildGorilla()
        {
            preview = GTMAvatar.Create(GTMCharacters.SelectedId, 1f);
            AvatarInfo info = GTMCharacters.LoadInfo(GTMCharacters.SelectedId);
            if (preview == null || info == null)
            {
                return;
            }
            float size = 0.62f;
            preview.size = size;

            previewHolder = new GameObject("Gorilla").transform;
            previewHolder.SetParent(content, false);
            previewBase = 2.0f;
            previewHolder.localPosition = new Vector3(0f, previewBase, Ring);
            previewHolder.localRotation = Quaternion.Euler(0f, 180f, 0f);
            preview.transform.SetParent(previewHolder, false);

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
            Transform t = Anchor("Difficulty", -SideAngle, 1.42f);
            Quad("Difficulty panel", t, Vector3.zero, new Vector2(1.5f, 1.95f), PanelTexture(256, 332, 44), Color.white, QPanel, false);
            Label(t, "HOW HARD IS GRANNY", new Vector3(0f, 0.78f, 0f), 0.0064f);

            Texture2D normal = GTMUI.RoundedRect(512, 90, 45, new Color(0.17f, 0.2f, 0.32f, 0.95f), new Color(0.09f, 0.11f, 0.2f, 0.95f), Edge, 3);
            Texture2D chosen = GTMUI.RoundedRect(512, 90, 45, new Color(0.36f, 0.78f, 0.45f, 1f), new Color(0.2f, 0.58f, 0.34f, 1f), new Color(1f, 1f, 1f, 0.75f), 4);
            int selected = GTMSettings.Difficulty;
            for (int i = 0; i < GTMSettings.DifficultyNames.Length; i++)
            {
                int captured = i;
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
            Transform t = Anchor("Options", SideAngle, 1.42f);
            Quad("Options panel", t, Vector3.zero, new Vector2(1.5f, 1.95f), PanelTexture(256, 332, 44), Color.white, QPanel, false);

            Label(t, "EXTRA LOCK", new Vector3(0f, 0.8f, 0f), 0.0085f);
            Texture2D off = GTMUI.RoundedRect(256, 70, 35, new Color(0.17f, 0.2f, 0.32f, 0.95f), new Color(0.09f, 0.11f, 0.2f, 0.95f), Edge, 3);
            Texture2D on = GTMUI.RoundedRect(256, 70, 35, new Color(0.36f, 0.78f, 0.45f, 1f), new Color(0.2f, 0.58f, 0.34f, 1f), new Color(1f, 1f, 1f, 0.75f), 4);
            lockButton = Button("Extra lock toggle", t, new Vector3(0f, 0.47f, -0.01f), new Vector2(1.1f, 0.3f), off, on, ToggleLock, GTMSettings.ExtraLock);
            lockButton.hoverScale = 1.06f;
            lockState = Label(t, LockText(), new Vector3(0f, 0.47f, 0f), 0.012f);
            Label(t, "One more lock on the way out.\nExtreme always has it.", new Vector3(0f, 0.17f, 0f), 0.0047f);

            Label(t, "FUR COLOUR", new Vector3(0f, -0.2f, 0f), 0.0085f);
            int selected = GTMCharacters.SelectedColor;
            Texture2D plain = GTMUI.Circle(128, Color.white, new Color(1f, 1f, 1f, 0.35f), 4);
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

        void BuildPlayButton()
        {
            Transform t = Anchor("Play", 0f, 0.66f);
            Texture2D tex = GTMUI.RoundedRect(512, 114, 57, new Color(0.45f, 0.92f, 0.5f, 1f), new Color(0.2f, 0.65f, 0.35f, 1f), new Color(1f, 1f, 1f, 0.6f), 3);
            GTMStageButton b = Button("Play", t, Vector3.zero, new Vector2(1.7f, 0.38f), tex, null, StartGame, false);
            b.hoverScale = 1.07f;
            Label(t, "PLAY", Vector3.zero, 0.0175f);
        }

        void BuildStatus()
        {
            status = GTMLabel.Create(transform, GTMInput.Describe(), new Vector3(0f, 0.3f, Ring - 0.05f), Quaternion.identity, 0.0038f, QText);
            problem = GTMLabel.Create(transform, GTMDiagnostics.Summary(), new Vector3(0f, 0.22f, Ring - 0.05f), Quaternion.identity, 0.0034f, QText);
            loading = GTMLabel.Create(transform, "Loading...", new Vector3(0f, 1.7f, 2.0f), Quaternion.identity, 0.02f, QText + 20, 2.0f);
            loading.SetActive(false);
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
            laser.sharedMaterial = GTMUI.Flat(null, new Color(0.85f, 0.93f, 1f, 0.85f), 3000);
            laser.useWorldSpace = true;
            laser.enabled = false;

            dot = Quad("Dot", transform, Vector3.zero, new Vector2(0.03f, 0.03f), GTMUI.Circle(32, Color.white, Color.white, 0), new Color(0.85f, 0.93f, 1f, 1f), 3001, false).transform;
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

        // The house is big. Loading it in one go freezes the headset for seconds (and Android may decide the app
        // has hung), so it loads in the background while this screen stays alive and says so.
        void StartGame()
        {
            if (starting)
            {
                return;
            }
            starting = true;
            GTMSettings.ApplyToGame();

            // only the camera and the loading text stay on screen
            for (int i = 0; i < transform.childCount; i++)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (child != cam.gameObject && (loading == null || child != loading.Root))
                {
                    child.SetActive(false);
                }
            }
            if (loading != null)
            {
                loading.SetActive(true);
                loading.Text = "Loading...";
            }
            StartCoroutine(LoadGame());
        }

        IEnumerator LoadGame()
        {
            // let the "Loading..." text reach the screen first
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
                starting = false;
                if (loading != null)
                {
                    loading.Text = "Could not load the game";
                }
                yield break;
            }
            while (!op.isDone)
            {
                if (loading != null)
                {
                    loading.Text = "Loading... " + Mathf.RoundToInt(Mathf.Clamp01(op.progress / 0.9f) * 100f) + "%";
                }
                yield return null;
            }
        }

        public void Close()
        {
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
            if (starting)
            {
                return;
            }

            // everything settles into place when the screen opens
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - opened) / 0.7f));
            content.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, k);

            Ray ray;
            bool click;
            bool haveRay = GetRay(out ray, out click);

            GTMStageButton hit = null;
            RaycastHit info;
            float reach = 8f;
            if (haveRay && Physics.Raycast(ray, out info, reach, ~0, QueryTriggerInteraction.Ignore))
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

            // the beam and the dot are shown for the controller and for the gaze pointer, never for the mouse
            bool beam = haveRay && (pointedWithHand || GTMInput.VRActive) && laser != null && dot != null;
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

            if (Time.unscaledTime >= nextStatus && status != null && problem != null)
            {
                nextStatus = Time.unscaledTime + 0.5f;
                status.Text = GTMInput.Describe();
                problem.Text = GTMDiagnostics.Summary();
            }

            // the gorilla turns slowly and breathes a little
            if (previewHolder != null)
            {
                previewHolder.Rotate(0f, 16f * Time.deltaTime, 0f, Space.Self);
                Vector3 p = previewHolder.localPosition;
                p.y = previewBase + Mathf.Sin(Time.time * 1.4f) * 0.018f;
                previewHolder.localPosition = p;
            }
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
                    dwell += Time.deltaTime;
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
