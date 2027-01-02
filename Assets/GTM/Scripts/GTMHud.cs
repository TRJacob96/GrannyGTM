using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GTM
{
    // Granny's messages, hints and buttons are drawn on top of the screen (Screen Space Overlay). A headset has no
    // such screen, so none of it could be seen. Every one of those canvases is turned into a panel in the world that
    // floats in front of you, drawn by its own camera so a wall can never hide it:
    //  - messages and prompts: a panel straight ahead that follows your head lazily
    //  - blood, black screens and fades: stuck to the head and big enough to fill the view
    //  - the crosshair and its rings: sit where the hand's laser lands, since that is what you are looking at now
    // The hand can press the game's own buttons (continue, skip, the pause menu). All the distances and widths below
    // are real metres; the panels and their camera are scaled to the house (GTMWorld) so they look the same size.
    public class GTMHud
    {
        const int HudLayer = 5;
        const float PanelWidth = 1.9f;          // metres wide, whatever the canvas size is
        const float FullWidth = 2.8f;           // the panels that must fill the view are drawn this wide, close up
        const float PanelDistance = 1.7f;

        enum Kind { Panel, FullView, Crosshair }

        class Panel
        {
            public Canvas canvas;
            public RectTransform rect;
            public Kind kind;
            public float width = 800f;
        }

        readonly List<Panel> panels = new List<Panel>();
        readonly HashSet<int> known = new HashSet<int>();
        readonly List<Graphic> graphics = new List<Graphic>();
        Camera cam;
        Vector3 anchorPos;
        float anchorYaw;
        bool anchored;
        bool content;
        float nextScan;
        float nextContent;

        public int Count { get { return panels.Count; } }

        // the hand panel is drawn by this camera too: while it is open the camera runs even with no message showing
        public bool Force;

        public void Create(Transform parent, Transform player)
        {
            // the camera sits under a parent that carries the scale of the house: a headset takes the eye distance
            // from what is above the camera, and the panels must be seen the way the rest of the world is
            GameObject holder = new GameObject("GTM HUD Scale");
            holder.transform.SetParent(parent, false);
            holder.transform.localScale = Vector3.one * GTMWorld.Scale;
            GameObject go = new GameObject("GTM HUD Camera");
            go.transform.SetParent(holder.transform, false);
            cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Depth;
            cam.cullingMask = 1 << HudLayer;
            cam.depth = 50f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.stereoTargetEye = StereoTargetEyeMask.Both;
            GTMInput.DriveExternally(cam);
            cam.enabled = false;
        }

        public void Destroy()
        {
            if (cam != null)
            {
                Object.Destroy(cam.transform.parent != null ? cam.transform.parent.gameObject : cam.gameObject);
            }
        }

        // ---------------------------------------------------------------- finding canvases

        void Scan()
        {
            Canvas[] all = Resources.FindObjectsOfTypeAll<Canvas>();
            for (int i = 0; i < all.Length; i++)
            {
                Canvas c = all[i];
                if (c == null || !c.gameObject.scene.IsValid() || !c.gameObject.scene.isLoaded || !c.isRootCanvas)
                {
                    continue;
                }
                if (c.renderMode == RenderMode.WorldSpace || c.GetComponentInParent<GTMCharacterStage>() != null)
                {
                    continue;
                }
                int id = c.GetInstanceID();
                if (known.Contains(id))
                {
                    continue;
                }
                known.Add(id);
                Convert(c);
            }
        }

        void Convert(Canvas c)
        {
            RectTransform rt = c.transform as RectTransform;
            if (rt == null)
            {
                return;
            }
            Vector2 size = new Vector2(800f, 600f);
            CanvasScaler scaler = c.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize && scaler.referenceResolution.x > 1f && scaler.referenceResolution.y > 1f)
                {
                    size = scaler.referenceResolution;
                }
                scaler.dynamicPixelsPerUnit = 2f;
            }

            Panel p = new Panel();
            p.canvas = c;
            p.rect = rt;
            p.kind = KindOf(c);
            p.width = size.x;
            if (p.kind == Kind.Crosshair)
            {
                Transform dot = c.transform.Find("Mittenprick");
                if (dot != null)
                {
                    foreach (Graphic g in dot.GetComponentsInChildren<Graphic>(true))
                    {
                        g.enabled = false;
                    }
                }
            }

            c.renderMode = RenderMode.WorldSpace;
            c.worldCamera = cam;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            SetWorldScale(rt, PanelWidth / size.x);
            SetLayer(c.transform, HudLayer);
            panels.Add(p);
        }

        static Kind KindOf(Canvas c)
        {
            string n = c.name.ToLowerInvariant();
            if (n.Contains("blood") || n.Contains("black") || n.Contains("fade"))
            {
                return Kind.FullView;
            }
            if (c.transform.Find("Mittenprick") != null || c.transform.Find("See_Door_Ring") != null)
            {
                return Kind.Crosshair;
            }
            // a canvas that is mostly pictures stretched over the whole screen (blood, fades, black screens) has to
            // fill the view too
            Graphic[] all = c.GetComponentsInChildren<Graphic>(true);
            int full = 0;
            for (int i = 0; i < all.Length; i++)
            {
                RectTransform r = all[i].rectTransform;
                if (r.anchorMin.x < 0.02f && r.anchorMin.y < 0.02f && r.anchorMax.x > 0.98f && r.anchorMax.y > 0.98f)
                {
                    full++;
                }
            }
            if (full > 0 && full * 2 >= all.Length)
            {
                return Kind.FullView;
            }
            return Kind.Panel;
        }

        // sets how big something is in the world, whatever its parents are scaled to
        static void SetWorldScale(Transform t, float s)
        {
            Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(s / Mathf.Max(0.0001f, Mathf.Abs(p.x)), s / Mathf.Max(0.0001f, Mathf.Abs(p.y)), s / Mathf.Max(0.0001f, Mathf.Abs(p.z)));
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayer(t.GetChild(i), layer);
            }
        }

        // ---------------------------------------------------------------- every frame

        // headWorld/headRot are the player's head; the hit point is where the hand's laser lands
        public void Place(Vector3 headWorld, Quaternion headRot, bool hasHit, Vector3 hitPoint, bool visible)
        {
            if (cam == null)
            {
                return;
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1f;
                try { Scan(); } catch (System.Exception e) { Debug.LogWarning("GTM: HUD scan failed: " + e.Message); }
            }
            if (Time.unscaledTime >= nextContent)
            {
                nextContent = Time.unscaledTime + 0.25f;
                content = HasContent();
            }
            cam.enabled = visible && (content || Force);
            float S = GTMWorld.Scale;
            cam.transform.SetPositionAndRotation(headWorld, headRot);
            if (!cam.enabled)
            {
                return;
            }

            // the panel straight ahead trails the head a little so reading is easy and turning does not drag it along
            Vector3 fwd = headRot * Vector3.forward;
            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            float yaw = flat.sqrMagnitude > 0.01f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : anchorYaw;
            if (!anchored)
            {
                anchorYaw = yaw;
                anchored = true;
            }
            float delta = Mathf.DeltaAngle(anchorYaw, yaw);
            if (Mathf.Abs(delta) > 8f)
            {
                anchorYaw += (Mathf.Abs(delta) - 8f) * Mathf.Sign(delta) * Mathf.Clamp01(Time.unscaledDeltaTime * 5f);
            }
            Quaternion yawRot = Quaternion.Euler(0f, anchorYaw, 0f);
            Vector3 want = headWorld + yawRot * new Vector3(0f, -0.08f * S, PanelDistance * S);
            anchorPos = Vector3.Lerp(anchorPos == Vector3.zero ? want : anchorPos, want, Mathf.Clamp01(Time.unscaledDeltaTime * 8f));

            for (int i = 0; i < panels.Count; i++)
            {
                Panel p = panels[i];
                if (p.canvas == null || p.rect == null)
                {
                    continue;
                }
                Transform t = p.rect;
                switch (p.kind)
                {
                    case Kind.FullView:
                        t.SetPositionAndRotation(headWorld + headRot * new Vector3(0f, 0f, (0.5f - 0.002f * i) * S), headRot);
                        SetWorldScale(t, FullWidth * S / p.width);
                        break;
                    case Kind.Crosshair:
                    {
                        Vector3 at = hasHit ? hitPoint : headWorld + fwd * 2.5f * S;
                        Vector3 look = at - headWorld;
                        float dist = Mathf.Max(0.6f * S, look.magnitude);
                        t.SetPositionAndRotation(at, Quaternion.LookRotation(look.sqrMagnitude > 0.0001f ? look : fwd, Vector3.up));
                        SetWorldScale(t, 0.35f * dist / p.width);
                        break;
                    }
                    default:
                        // panels that overlap are pulled apart a little so they do not flicker against each other
                        t.SetPositionAndRotation(anchorPos + yawRot * new Vector3(0f, 0f, -0.004f * i * S), yawRot);
                        SetWorldScale(t, PanelWidth * S / p.width);
                        break;
                }
            }
        }

        // is anything on any panel actually showing? (the camera costs a little, so it only runs when needed)
        bool HasContent()
        {
            for (int i = 0; i < panels.Count; i++)
            {
                Canvas c = panels[i].canvas;
                if (c == null || !c.gameObject.activeInHierarchy || !c.enabled)
                {
                    continue;
                }
                c.GetComponentsInChildren<Graphic>(false, graphics);
                for (int k = 0; k < graphics.Count; k++)
                {
                    Graphic g = graphics[k];
                    if (g != null && g.enabled && g.color.a * g.canvasRenderer.GetAlpha() > 0.02f && g.canvasRenderer.GetColor().a > 0.02f)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- pressing the game's buttons with the laser

        public bool Click(Ray ray)
        {
            if (!cam.enabled || EventSystem.current == null)
            {
                return false;
            }
            Selectable[] all = Object.FindObjectsOfType<Selectable>();
            Selectable best = null;
            float bestDistance = 8f * GTMWorld.Scale;
            for (int i = 0; i < all.Length; i++)
            {
                Selectable s = all[i];
                if (s == null || !s.IsInteractable() || !s.gameObject.activeInHierarchy)
                {
                    continue;
                }
                RectTransform rt = s.transform as RectTransform;
                Canvas root = s.GetComponentInParent<Canvas>();
                if (rt == null || root == null || root.renderMode != RenderMode.WorldSpace)
                {
                    continue;
                }
                Plane plane = new Plane(rt.forward, rt.position);
                float enter;
                if (!plane.Raycast(ray, out enter) || enter <= 0f || enter >= bestDistance)
                {
                    continue;
                }
                Vector3 local = rt.InverseTransformPoint(ray.GetPoint(enter));
                if (rt.rect.Contains(new Vector2(local.x, local.y)))
                {
                    best = s;
                    bestDistance = enter;
                }
            }
            if (best == null)
            {
                return false;
            }
            PointerEventData data = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(best.gameObject, data, ExecuteEvents.pointerClickHandler);
            return true;
        }
    }
}
