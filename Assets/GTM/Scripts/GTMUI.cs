using UnityEngine;

namespace GTM
{
    // makes the soft rounded panels, circles and glows for the stage in code
    public static class GTMUI
    {
        public static Texture2D RoundedRect(int w, int h, int radius, Color top, Color bottom, Color border, int borderPx)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                Color fill = Color.Lerp(bottom, top, (float)y / (h - 1));
                for (int x = 0; x < w; x++)
                {
                    float d = Distance(x + 0.5f, y + 0.5f, w, h, radius);
                    float alpha = Mathf.Clamp01(0.5f - d);
                    float edge = Mathf.Clamp01(d + borderPx + 0.5f);
                    Color c = Color.Lerp(fill, border, edge);
                    c.a = Mathf.Lerp(fill.a, border.a, edge) * alpha;
                    px[y * w + x] = c;
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // signed distance from the edge of a rounded rectangle, negative inside
        static float Distance(float x, float y, int w, int h, int r)
        {
            float dx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r);
            float dy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
            float ox = Mathf.Max(dx, 0f);
            float oy = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
        }

        public static Texture2D Circle(int size, Color fill, Color ring, int ringPx)
        {
            return RoundedRect(size, size, size / 2, fill, fill, ring, ringPx);
        }

        public static Texture2D Glow(int size, Color color)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    Color c = color;
                    c.a = color.a * d * d;
                    px[y * size + x] = c;
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        public static Material Flat(Texture2D tex, Color tint, int queue)
        {
            Material m = new Material(Shader.Find("Sprites/Default"));
            m.mainTexture = tex;
            m.color = tint;
            m.renderQueue = queue;
            return m;
        }
    }
}
