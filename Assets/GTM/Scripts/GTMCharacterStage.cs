using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace GTM
{
    public class GTMStageButton : MonoBehaviour
    {
        public Action onClick;
        public Renderer view;
        public Texture2D normalTex;
        public Texture2D selectedTex;
        public Color tint = Color.white;
        public float hoverScale = 1.06f;
        public bool selected;
        public bool hovered;

        Vector3 baseScale;
        float amount = 1f;
        float pulse;

        void Start()
        {
            baseScale = transform.localScale;
        }

        public void Pulse()
        {
            pulse = 0.12f;
        }

        void Update()
        {
            if (view == null)
            {
                return;
            }
            float want = hovered ? hoverScale : 1f;
            amount = Mathf.Lerp(amount, want, 1f - Mathf.Exp(-14f * Time.deltaTime));
            pulse = Mathf.Lerp(pulse, 0f, 1f - Mathf.Exp(-10f * Time.deltaTime));
            transform.localScale = baseScale * (amount + pulse);

            Material m = view.material;
            if (normalTex != null)
            {
                m.mainTexture = selected && selectedTex != null ? selectedTex : normalTex;
            }
            Color c = tint;
            if (hovered)
            {
                c = Color.Lerp(c, Color.white, 0.25f);
            }
            m.color = c;
        }
    }

    // The start screen: pick a character and a fur colour, then press play.
    public class GTMCharacterStage : MonoBehaviour
    {
        static GTMCharacterStage current;

        Camera cam;
        LineRenderer laser;
        Transform dot;
        GTMStageButton hover;
        readonly List<GTMStageButton> cards = new List<GTMStageButton>();
        readonly List<GTMStageButton> swatches = new List<GTMStageButton>();
        readonly List<GTMAvatar> previews = new List<GTMAvatar>();
        readonly List<Transform> holders = new List<Transform>();
        readonly List<float> baseHeights = new List<float>();
        readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        readonly List<Camera> hiddenCameras = new List<Camera>();
        readonly List<GTMStageButton> glows = new List<GTMStageButton>();
        readonly List<GTMStageButton> sizes = new List<GTMStageButton>();
        readonly List<GTMStageButton> chasers = new List<GTMStageButton>();
        TextMesh status;
        TextMesh problem;
        TextMesh loading;
        bool driven;
        float nextStatus;
        bool pointRight = true;
        bool pointedWithHand;
        float dwell;
        GTMStageButton dwellTarget;
        bool starting;

        static readonly Color Ink = new Color(0.04f, 0.05f, 0.09f);
        static readonly Color Accent = new Color(0.42f, 0.9f, 0.45f);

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
            cam.farClipPlane = 60f;

            HideOthers();
            SceneManager.sceneLoaded += OnSceneLoaded;

            BuildFloor();
            BuildTitle();
            BuildCards();
            BuildColorBar();
            BuildBrightness();
            BuildSize();
            BuildChasers();
            BuildPlayButton();
            BuildStatus();
            BuildLaser();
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

        // keep the view glued to the headset, and the pointer to the controller, as late as possible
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

        GameObject Quad(string name, Vector3 pos, Vector2 size, Texture2D tex, Color tint, int queue)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.GetComponent<Renderer>().sharedMaterial = GTMUI.Flat(tex, tint, queue);
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        // quads face -z, so rotate them to look back at the viewer
        static Quaternion Facing(Vector3 from)
        {
            Vector3 flat = new Vector3(from.x, 0f, from.z);
            return Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        TextMesh Label(string text, Vector3 pos, Quaternion rot, float size, Color color, int queue)
        {
            GameObject go = new GameObject("Label " + text);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            TextMesh tm = go.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            tm.font = font;
            Material m = new Material(font.material);
            m.renderQueue = queue;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            tm.text = text;
            tm.characterSize = size;
            tm.fontSize = 96;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            return tm;
        }

        void BuildFloor()
        {
            GameObject glow = Quad("Floor glow", new Vector3(0f, 0.01f, 2.4f), new Vector2(11f, 11f), GTMUI.Glow(256, new Color(0.25f, 0.45f, 0.9f, 0.55f)), Color.white, 2000);
            glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject ring = Quad("Floor ring", new Vector3(0f, 0.02f, 0f), new Vector2(2.2f, 2.2f), GTMUI.Circle(256, new Color(0, 0, 0, 0), new Color(1f, 1f, 1f, 0.35f), 3), Color.white, 2001);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        void BuildTitle()
        {
            Vector3 pos = new Vector3(0f, 2.95f, 3.4f);
            Texture2D panel = GTMUI.RoundedRect(512, 128, 48, new Color(0.14f, 0.17f, 0.27f, 0.85f), new Color(0.08f, 0.1f, 0.18f, 0.85f), new Color(1f, 1f, 1f, 0.18f), 3);
            Quad("Title panel", pos, new Vector2(3.4f, 0.85f), panel, Color.white, 2100);
            Label("GRANNY GTM", pos + new Vector3(0f, 0.12f, -0.02f), Quaternion.identity, 0.016f, Color.white, 2200);
            Label("Choose your gorilla", pos + new Vector3(0f, -0.22f, -0.02f), Quaternion.identity, 0.0075f, new Color(0.7f, 0.78f, 0.95f), 2200);
        }

        void BuildCards()
        {
            string selected = GTMCharacters.SelectedId;
            Texture2D normal = GTMUI.RoundedRect(256, 448, 40, new Color(0.15f, 0.18f, 0.29f, 0.8f), new Color(0.07f, 0.09f, 0.16f, 0.9f), new Color(1f, 1f, 1f, 0.16f), 3);
            Texture2D chosen = GTMUI.RoundedRect(256, 448, 40, new Color(0.17f, 0.28f, 0.27f, 0.9f), new Color(0.08f, 0.16f, 0.15f, 0.95f), new Color(Accent.r, Accent.g, Accent.b, 1f), 6);
            Texture2D disc = GTMUI.Glow(128, new Color(0.45f, 0.7f, 1f, 0.7f));

            for (int i = 0; i < GTMCharacters.Ids.Length; i++)
            {
                string id = GTMCharacters.Ids[i];
                float angle = (i - 1) * 30f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                Vector3 spot = dir * 3.1f;
                Quaternion face = Facing(dir);

                GameObject card = GameObject.CreatePrimitive(PrimitiveType.Quad);
                card.name = "Card " + id;
                card.transform.SetParent(transform, false);
                card.transform.localPosition = spot + Vector3.up * 1.5f;
                card.transform.localRotation = face;
                card.transform.localScale = new Vector3(1.25f, 2.2f, 1f);
                card.GetComponent<Renderer>().sharedMaterial = GTMUI.Flat(normal, Color.white, 2100);
                GTMStageButton b = card.AddComponent<GTMStageButton>();
                b.view = card.GetComponent<Renderer>();
                b.normalTex = normal;
                b.selectedTex = chosen;
                b.selected = id == selected;
                string captured = id;
                b.onClick = delegate { Choose(captured); };
                cards.Add(b);

                Quad("Spot " + id, spot * 0.97f + Vector3.up * 0.03f, new Vector2(1.1f, 1.1f), disc, Color.white, 2050).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                AvatarInfo info = GTMCharacters.LoadInfo(id);
                if (info != null)
                {
                    BuildPreview(id, info, spot * 0.94f, face);
                    Vector3 labelPos = spot * 0.97f + Vector3.up * 0.62f;
                    Label(info.displayName, labelPos, face, 0.0085f, Color.white, 2200);
                }
            }
        }

        void BuildPreview(string id, AvatarInfo info, Vector3 spot, Quaternion face)
        {
            GTMAvatar avatar = GTMAvatar.Create(id, 1f);
            if (avatar == null)
            {
                return;
            }
            float drop = Mathf.Max(0.3f, -Mathf.Min(info.wristL.y, info.wristR.y));
            float size = Mathf.Min(0.62f, 0.62f / drop);
            avatar.size = size;

            GameObject holder = new GameObject("Preview " + id);
            holder.transform.SetParent(transform, false);
            float baseY = 0.85f + drop * size;
            holder.transform.localPosition = spot + new Vector3(0f, baseY, 0f);
            holder.transform.localRotation = face * Quaternion.Euler(0f, 180f, 0f);
            avatar.transform.SetParent(holder.transform, false);

            Transform head = new GameObject("head").transform;
            Transform left = new GameObject("left").transform;
            Transform right = new GameObject("right").transform;
            head.SetParent(holder.transform, false);
            left.SetParent(holder.transform, false);
            right.SetParent(holder.transform, false);
            left.localPosition = info.wristL * size;
            right.localPosition = info.wristR * size;
            left.localRotation = info.handRestL;
            right.localRotation = info.handRestR;
            avatar.wristOffset = Vector3.zero;
            avatar.headTarget = head;
            avatar.leftTarget = left;
            avatar.rightTarget = right;
            previews.Add(avatar);
            holders.Add(holder.transform);
            baseHeights.Add(spot.y + baseY);
        }

        void BuildColorBar()
        {
            Vector3 pos = new Vector3(0f, 1.34f, 2.2f);
            Texture2D panel = GTMUI.RoundedRect(512, 128, 60, new Color(0.14f, 0.17f, 0.27f, 0.85f), new Color(0.08f, 0.1f, 0.18f, 0.85f), new Color(1f, 1f, 1f, 0.18f), 3);
            Quad("Colour panel", pos, new Vector2(2.3f, 0.45f), panel, Color.white, 2100);

            int selected = GTMCharacters.SelectedColor;
            Texture2D plain = GTMUI.Circle(128, Color.white, new Color(1f, 1f, 1f, 0.35f), 4);
            Texture2D ringed = GTMUI.Circle(128, Color.white, Color.white, 14);
            for (int i = 0; i < GTMCharacters.Palette.Length; i++)
            {
                Vector3 p = pos + new Vector3((i - 2.5f) * 0.34f, 0f, -0.02f);
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Quad);
                s.name = "Colour " + i;
                s.transform.SetParent(transform, false);
                s.transform.localPosition = p;
                s.transform.localScale = new Vector3(0.26f, 0.26f, 1f);
                s.GetComponent<Renderer>().sharedMaterial = GTMUI.Flat(plain, GTMCharacters.Palette[i], 2200);
                GTMStageButton b = s.AddComponent<GTMStageButton>();
                b.view = s.GetComponent<Renderer>();
                b.normalTex = plain;
                b.selectedTex = ringed;
                b.tint = GTMCharacters.Palette[i];
                b.hoverScale = 1.15f;
                b.selected = i == selected;
                int captured = i;
                b.onClick = delegate { PickColor(captured); };
                swatches.Add(b);
            }
        }

        void BuildBrightness()
        {
            BuildRow("Brightness", GTMSettings.BrightnessNames, GTMSettings.Brightness, 1.12f, 1.03f, 0.68f, 0.64f, glows, PickBrightness);
        }

        void BuildSize()
        {
            BuildRow("Body size", GTMSettings.SizeNames, GTMSettings.Size, 0.90f, 0.81f, 0.82f, 0.76f, sizes, PickSize);
        }

        void BuildChasers()
        {
            BuildRow("Who chases you", GTMSettings.ChaserNames, GTMSettings.Chasers, 0.68f, 0.59f, 0.82f, 0.76f, chasers, PickChasers);
        }

        // a title with a row of choices under it
        void BuildRow(string title, string[] names, int selected, float labelY, float rowY, float spacing, float width, List<GTMStageButton> into, Action<int> pick)
        {
            Label(title, new Vector3(0f, labelY, 2.2f), Quaternion.identity, 0.0052f, new Color(0.7f, 0.78f, 0.95f), 2200);

            Texture2D normal = GTMUI.RoundedRect(256, 80, 40, new Color(0.15f, 0.18f, 0.29f, 0.85f), new Color(0.08f, 0.1f, 0.18f, 0.9f), new Color(1f, 1f, 1f, 0.2f), 3);
            Texture2D chosen = GTMUI.RoundedRect(256, 80, 40, new Color(0.3f, 0.62f, 0.4f, 1f), new Color(0.18f, 0.45f, 0.3f, 1f), new Color(1f, 1f, 1f, 0.7f), 4);
            float middle = (names.Length - 1) * 0.5f;
            for (int i = 0; i < names.Length; i++)
            {
                Vector3 pos = new Vector3((i - middle) * spacing, rowY, 2.2f);
                GameObject pill = GameObject.CreatePrimitive(PrimitiveType.Quad);
                pill.name = title + " " + names[i];
                pill.transform.SetParent(transform, false);
                pill.transform.localPosition = pos;
                pill.transform.localScale = new Vector3(width, 0.2f, 1f);
                pill.GetComponent<Renderer>().sharedMaterial = GTMUI.Flat(normal, Color.white, 2100);
                GTMStageButton b = pill.AddComponent<GTMStageButton>();
                b.view = pill.GetComponent<Renderer>();
                b.normalTex = normal;
                b.selectedTex = chosen;
                b.selected = i == selected;
                b.hoverScale = 1.07f;
                int captured = i;
                b.onClick = delegate { pick(captured); };
                into.Add(b);
                Label(names[i], pos + new Vector3(0f, 0f, -0.02f), Quaternion.identity, 0.0062f, Color.white, 2200);
            }
        }

        void BuildStatus()
        {
            status = Label(GTMInput.Describe(), new Vector3(0f, 0.07f, 2.2f), Quaternion.identity, 0.0042f, new Color(0.62f, 0.7f, 0.85f), 2200);
            problem = Label(GTMDiagnostics.Summary(), new Vector3(0f, 0f, 2.2f), Quaternion.identity, 0.0036f, new Color(1f, 0.72f, 0.5f), 2200);
            loading = Label("Loading...", new Vector3(0f, 1.7f, 2.0f), Quaternion.identity, 0.02f, Color.white, 2300);
            loading.gameObject.SetActive(false);
        }

        void BuildPlayButton()
        {
            Vector3 pos = new Vector3(0f, 0.3f, 2.2f);
            Texture2D tex = GTMUI.RoundedRect(512, 128, 62, new Color(0.45f, 0.92f, 0.5f, 1f), new Color(0.2f, 0.65f, 0.35f, 1f), new Color(1f, 1f, 1f, 0.5f), 3);
            GameObject btn = GameObject.CreatePrimitive(PrimitiveType.Quad);
            btn.name = "Play";
            btn.transform.SetParent(transform, false);
            btn.transform.localPosition = pos;
            btn.transform.localScale = new Vector3(1.5f, 0.34f, 1f);
            btn.GetComponent<Renderer>().sharedMaterial = GTMUI.Flat(tex, Color.white, 2100);
            GTMStageButton b = btn.AddComponent<GTMStageButton>();
            b.view = btn.GetComponent<Renderer>();
            b.normalTex = tex;
            b.hoverScale = 1.08f;
            b.onClick = StartGame;
            Label("PLAY", pos + new Vector3(0f, 0f, -0.02f), Quaternion.identity, 0.014f, new Color(0.04f, 0.15f, 0.08f), 2200);
        }

        void BuildLaser()
        {
            GameObject go = new GameObject("Laser");
            go.transform.SetParent(transform, false);
            laser = go.AddComponent<LineRenderer>();
            laser.positionCount = 2;
            laser.startWidth = 0.006f;
            laser.endWidth = 0.003f;
            laser.sharedMaterial = GTMUI.Flat(null, new Color(0.8f, 0.9f, 1f, 0.9f), 3000);
            laser.useWorldSpace = true;
            laser.enabled = false;

            GameObject d = Quad("Dot", Vector3.zero, new Vector2(0.03f, 0.03f), GTMUI.Circle(32, Color.white, Color.white, 0), new Color(0.8f, 0.9f, 1f, 1f), 3001);
            dot = d.transform;
            dot.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- choosing

        void Choose(string id)
        {
            GTMCharacters.SelectedId = id;
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].selected = GTMCharacters.Ids[i] == id;
            }
        }

        void PickColor(int index)
        {
            GTMCharacters.SelectedColor = index;
            for (int i = 0; i < swatches.Count; i++)
            {
                swatches[i].selected = i == index;
            }
            foreach (GTMAvatar a in previews)
            {
                a.SetColor(GTMCharacters.Palette[index]);
            }
        }

        void PickBrightness(int index)
        {
            GTMSettings.Brightness = index;
            for (int i = 0; i < glows.Count; i++)
            {
                glows[i].selected = i == index;
            }
        }

        void PickChasers(int index)
        {
            GTMSettings.Chasers = index;
            for (int i = 0; i < chasers.Count; i++)
            {
                chasers[i].selected = i == index;
            }
        }

        void PickSize(int index)
        {
            GTMSettings.Size = index;
            for (int i = 0; i < sizes.Count; i++)
            {
                sizes[i].selected = i == index;
            }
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

            // only the camera and the loading text stay on screen
            for (int i = 0; i < transform.childCount; i++)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (child != cam.gameObject && child != loading.gameObject)
                {
                    child.SetActive(false);
                }
            }
            loading.gameObject.SetActive(true);
            loading.text = "Loading...";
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
                loading.text = "Could not load the game";
                yield break;
            }
            while (!op.isDone)
            {
                loading.text = "Loading... " + Mathf.RoundToInt(Mathf.Clamp01(op.progress / 0.9f) * 100f) + "%";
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

        void Update()
        {
            Drive();
            GTMInput.ApplyHead(cam.transform);
            if (starting)
            {
                return;
            }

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
            bool beam = haveRay && (pointedWithHand || GTMInput.VRActive);
            laser.enabled = beam;
            dot.gameObject.SetActive(beam);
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

            if (Time.unscaledTime >= nextStatus)
            {
                nextStatus = Time.unscaledTime + 0.5f;
                status.text = GTMInput.Describe();
                problem.text = GTMDiagnostics.Summary();
            }

            // previews turn slowly and bob a little
            for (int i = 0; i < previews.Count; i++)
            {
                bool over = hover == cards[i];
                holders[i].Rotate(0f, (over ? 55f : 18f) * Time.deltaTime, 0f, Space.Self);
                Vector3 p = holders[i].localPosition;
                p.y = baseHeights[i] + Mathf.Sin(Time.time * 1.6f + i) * 0.02f;
                holders[i].localPosition = p;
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
