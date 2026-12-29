using UnityEngine;
using UnityEngine.Rendering;

namespace GTM
{
    // Options chosen on the start screen. Granny is very dark on purpose, so brightness comes first.
    public static class GTMSettings
    {
        public static readonly string[] BrightnessNames = { "Dark", "Brighter", "Bright" };

        const string BrightnessKey = "GTM.Brightness";

        public static int Brightness
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(BrightnessKey, 2), 0, BrightnessNames.Length - 1); }
            set { PlayerPrefs.SetInt(BrightnessKey, value); PlayerPrefs.Save(); }
        }

        static readonly float[] ambient = { 0f, 0.3f, 0.55f };
        static readonly float[] lampIntensity = { 0f, 0.55f, 0.9f };
        static readonly float[] lampRange = { 0f, 7f, 10f };
        static readonly float[] glowIntensity = { 0f, 0.7f, 1f };

        // lifts the flat ambient light of the scene and adds a soft lamp on the head and glow on the hands
        public static void ApplyLighting(Transform head, Transform left, Transform right)
        {
            int level = Brightness;
            if (level <= 0)
            {
                return;
            }
            float a = ambient[level];
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(a, a * 1.04f, a * 1.2f);

            // the head lamp is always drawn per pixel, even where the scene already uses up its pixel light budget
            Light lamp = AddLight(head, new Vector3(0f, 0.1f, 0.15f), lampRange[level], lampIntensity[level], new Color(1f, 0.93f, 0.8f));
            if (lamp != null)
            {
                lamp.renderMode = LightRenderMode.ForcePixel;
            }
            AddLight(left, new Vector3(0f, 0.05f, 0.05f), 2f, glowIntensity[level], new Color(1f, 0.85f, 0.6f));
            AddLight(right, new Vector3(0f, 0.05f, 0.05f), 2f, glowIntensity[level], new Color(1f, 0.85f, 0.6f));
        }

        static Light AddLight(Transform parent, Vector3 offset, float range, float intensity, Color color)
        {
            if (parent == null)
            {
                return null;
            }
            GameObject go = new GameObject("GTM Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
