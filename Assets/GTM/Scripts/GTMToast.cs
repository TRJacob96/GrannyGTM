using UnityEngine;

namespace GTM
{
    // A short message floating in front of the head, for hints and for telling you what the game found.
    public class GTMToast : MonoBehaviour
    {
        TextMesh text;
        MeshRenderer back;
        float until;

        public static GTMToast Create(Transform head)
        {
            GameObject go = new GameObject("GTM Toast");
            go.transform.SetParent(head, false);
            go.transform.localPosition = new Vector3(0f, -0.2f, 1.3f);
            go.transform.localRotation = Quaternion.identity;
            GTMToast t = go.AddComponent<GTMToast>();
            t.Build();
            t.Hide();
            return t;
        }

        void Build()
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Back";
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            Destroy(quad.GetComponent<Collider>());
            back = quad.GetComponent<MeshRenderer>();
            Texture2D panel = GTMUI.RoundedRect(256, 96, 36, new Color(0.05f, 0.06f, 0.1f, 0.8f), new Color(0.05f, 0.06f, 0.1f, 0.8f), new Color(1f, 1f, 1f, 0.25f), 2);
            back.sharedMaterial = GTMUI.Flat(panel, Color.white, 3900);

            GameObject label = new GameObject("Text");
            label.transform.SetParent(transform, false);
            text = label.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.font = font;
            Material m = new Material(font.material);
            m.renderQueue = 4000;
            label.GetComponent<MeshRenderer>().sharedMaterial = m;
            text.characterSize = 0.0075f;
            text.fontSize = 64;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.white;
        }

        public void Show(string message, float seconds)
        {
            text.text = message;
            until = Time.unscaledTime + seconds;

            // size the panel from the text itself; the renderer bounds would grow whenever the head turns
            string[] lines = message.Split('\n');
            int longest = 1;
            for (int i = 0; i < lines.Length; i++)
            {
                longest = Mathf.Max(longest, lines[i].Length);
            }
            float em = text.characterSize * text.fontSize * 0.1f;
            back.transform.localScale = new Vector3(longest * em * 0.52f + 0.14f, lines.Length * em * 1.15f + 0.08f, 1f);
            text.gameObject.SetActive(true);
            back.gameObject.SetActive(true);
        }

        public void Hide()
        {
            text.gameObject.SetActive(false);
            back.gameObject.SetActive(false);
        }

        void Update()
        {
            if (text.gameObject.activeSelf && Time.unscaledTime > until)
            {
                Hide();
            }
        }
    }
    // A black sheet glued in front of the eyes that fades away; used after waking up and when the game moves you.
    public class GTMFade : MonoBehaviour
    {
        Renderer sheet;
        Material material;
        float start;
        float length = 1f;
        bool running;
        bool flashing;
        Color flashColor;
        float flashStrength;
        float flashStart;
        float flashLength = 1f;

        public static GTMFade Create(Transform head)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "GTM Fade";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(head, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(2.5f, 2.5f, 1f);
            GTMFade f = go.AddComponent<GTMFade>();
            f.sheet = go.GetComponent<Renderer>();
            f.material = GTMUI.Flat(Texture2D.whiteTexture, Color.black, 4001);
            f.sheet.sharedMaterial = f.material;
            f.sheet.enabled = false;
            return f;
        }

        public void Begin(float seconds)
        {
            start = Time.unscaledTime;
            length = Mathf.Max(0.05f, seconds);
            running = true;
            flashing = false;
            material.color = Color.black;
            sheet.enabled = true;
        }

        // a coloured flash that is strongest at once and dies away (a hard landing); not while the screen is fading
        public void Flash(Color color, float strength, float seconds)
        {
            if (running)
            {
                return;
            }
            flashColor = color;
            flashStrength = Mathf.Clamp01(strength);
            flashStart = Time.unscaledTime;
            flashLength = Mathf.Max(0.05f, seconds);
            flashing = true;
            material.color = new Color(color.r, color.g, color.b, flashStrength);
            sheet.enabled = true;
        }

        void Update()
        {
            if (flashing && !running)
            {
                float f = (Time.unscaledTime - flashStart) / flashLength;
                if (f >= 1f)
                {
                    flashing = false;
                    sheet.enabled = false;
                }
                else
                {
                    float fade = flashStrength * (1f - f) * (1f - f);
                    material.color = new Color(flashColor.r, flashColor.g, flashColor.b, fade);
                }
                return;
            }
            if (!running)
            {
                return;
            }
            float k = (Time.unscaledTime - start) / length;
            if (k >= 1f)
            {
                running = false;
                sheet.enabled = false;
                return;
            }
            // stay dark for a moment, then ease out
            float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.15f) / 0.85f));
            material.color = new Color(0f, 0f, 0f, a);
        }
    }
}
