using System.Collections.Generic;
using UnityEngine;

namespace GTM
{
    // Fredoka One (SIL Open Font Licence, see Assets/GTM/Resources/GTM/Fonts/OFL.txt) for all the menu text.
    public static class GTMFont
    {
        const string ResourcePath = "GTM/Fonts/FredokaOne-Regular";

        // A headset shows about 20 pixels to the degree. The font is drawn at about the size the letters take on the
        // screen, in a few steps: shrunk many times over the text shimmers, blown up it blurs.
        const float PixelsPerRadian = 1145f;
        static readonly int[] Steps = { 32, 48, 72, 104, 144, 208 };

        static Font font;
        static bool tried;
        static bool hooked;
        static readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();

        public static Font Get()
        {
            if (font == null)
            {
                if (!tried)
                {
                    tried = true;
                    try
                    {
                        font = Resources.Load<Font>(ResourcePath);
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogWarning("GTM: could not load the font: " + e.Message);
                    }
                    if (font == null)
                    {
                        Debug.LogWarning("GTM: Fredoka One is missing, using the built in font");
                    }
                }
                if (font == null)
                {
                    font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                if (!hooked)
                {
                    hooked = true;
                    // the letters live in one texture; if it is ever rebuilt the copies of the material follow it
                    Font.textureRebuilt += OnRebuilt;
                }
            }
            return font;
        }

        static void OnRebuilt(Font changed)
        {
            if (changed != font || font == null)
            {
                return;
            }
            Texture texture = font.material.mainTexture;
            foreach (Material m in materials.Values)
            {
                if (m != null)
                {
                    m.mainTexture = texture;
                }
            }
        }

        // the font size to ask for, for letters this tall (metres) seen from this far away (metres)
        public static int SizeFor(float letterHeight, float distance)
        {
            float pixels = PixelsOnScreen(letterHeight, distance) * 1.4f;
            for (int i = 0; i < Steps.Length; i++)
            {
                if (pixels <= Steps[i])
                {
                    return Steps[i];
                }
            }
            return Steps[Steps.Length - 1];
        }

        public static float PixelsOnScreen(float letterHeight, float distance)
        {
            return letterHeight / Mathf.Max(0.1f, distance) * PixelsPerRadian;
        }

        // asks for the letters up front so the texture is complete before a piece of text is drawn
        public static void Prepare(string text, int size)
        {
            if (!string.IsNullOrEmpty(text))
            {
                Get().RequestCharactersInTexture(text, size, FontStyle.Normal);
            }
        }

        // one material for each draw order, so all the text in a screen can be drawn together
        public static Material ForQueue(int queue)
        {
            Material m;
            if (materials.TryGetValue(queue, out m) && m != null)
            {
                return m;
            }
            m = new Material(Get().material);
            m.renderQueue = queue;
            materials[queue] = m;
            return m;
        }
    }

    // A piece of text in the world: white letters with a black outline. The outline is copies of the text around
    // the white one, drawn first.
    public class GTMLabel
    {
        public const float DefaultDistance = 2.6f;

        readonly TextMesh[] outline;
        readonly TextMesh main;
        readonly GameObject root;
        readonly int fontSize;
        string current;

        public GameObject Root { get { return root; } }

        public string Text
        {
            get { return current; }
            set
            {
                if (value == null || value == current)
                {
                    return;
                }
                current = value;
                GTMFont.Prepare(value, fontSize);
                main.text = value;
                for (int i = 0; i < outline.Length; i++)
                {
                    outline[i].text = value;
                }
            }
        }

        public void SetActive(bool on)
        {
            root.SetActive(on);
        }

        // fades the whole label (letters and outline)
        public void SetAlpha(float alpha)
        {
            Color dark = new Color(0f, 0f, 0f, alpha);
            for (int i = 0; i < outline.Length; i++)
            {
                outline[i].color = dark;
            }
            main.color = new Color(1f, 1f, 1f, alpha);
        }

        // size is the TextMesh character size at a font size of 96: the letters are about size * 9.6 tall
        public static GTMLabel Create(Transform parent, string text, Vector3 localPosition, Quaternion localRotation, float size, int queue)
        {
            return new GTMLabel(parent, text, localPosition, localRotation, size, queue, DefaultDistance);
        }

        // viewDistance is how far from the eyes the text is meant to be read (it only decides how sharp a font to use)
        public static GTMLabel Create(Transform parent, string text, Vector3 localPosition, Quaternion localRotation, float size, int queue, float viewDistance)
        {
            return new GTMLabel(parent, text, localPosition, localRotation, size, queue, viewDistance);
        }

        GTMLabel(Transform parent, string text, Vector3 localPosition, Quaternion localRotation, float size, int queue, float viewDistance)
        {
            root = new GameObject("Label " + text);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = localRotation;

            float letters = size * 9.6f;
            fontSize = GTMFont.SizeFor(letters, viewDistance);
            float character = letters / (fontSize * 0.1f);

            // small text gets a thinner, cheaper outline
            int copies = GTMFont.PixelsOnScreen(letters, viewDistance) < 40f ? 4 : 8;
            outline = new TextMesh[copies];
            float reach = letters * 0.055f;
            for (int i = 0; i < copies; i++)
            {
                float a = (i + (copies == 4 ? 0.5f : 0f)) * (Mathf.PI * 2f / copies);
                Vector3 at = new Vector3(Mathf.Cos(a) * reach, Mathf.Sin(a) * reach, 0f);
                outline[i] = Mesh(root.transform, "Outline " + i, at, character, Color.black, queue);
            }
            main = Mesh(root.transform, "Text", Vector3.zero, character, Color.white, queue + 5);
            Text = text;
        }

        TextMesh Mesh(Transform parent, string name, Vector3 at, float character, Color color, int queue)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = GTMFont.Get();
            tm.fontSize = fontSize;
            tm.characterSize = character;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = GTMFont.ForQueue(queue);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return tm;
        }
    }
}
