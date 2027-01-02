using UnityEngine;
using UnityEngine.Rendering;

namespace GTM
{
    // Granny is pitch black on purpose: the scene has no ambient light, most surfaces are dark, and only a few lamps
    // light a few rooms. In a headset that just means you cannot see. This lights the whole house.
    //
    // Most of the house uses the Standard shader, which multiplies the surface colour by the light that reaches it,
    // and the textures are dark. So the lift has to be a lot more than "1": the ambient light is pushed well past it.
    // Shadows from the 60 odd lamps are switched off too: they cost a great deal on a headset and add nothing here.
    // There is no lamp on the head any more: the ambient light is already as bright as the game can take.
    public static class GTMLight
    {
        struct Level
        {
            public float ambient;
            public float fill;
            public float lamp;
            public float lampRange;
        }

        static readonly Level[] levels =
        {
            new Level(),
            new Level { ambient = 0.85f, fill = 0.7f, lamp = 1.0f, lampRange = 12f },
            new Level { ambient = 1.5f, fill = 1.0f, lamp = 1.2f, lampRange = 14f },
            // a touch less than it was (2.3 and 1.3): still easy to see everywhere, but the corners are a little dim
            new Level { ambient = 2.0f, fill = 1.15f, lamp = 1.5f, lampRange = 16f },
        };

        static Cubemap reflection;

        // once per scene, as soon as the scene is up
        public static void ApplyScene()
        {
            // no realtime shadows at all: it is the biggest single cost in this house on a headset
            QualitySettings.shadows = ShadowQuality.Disable;
            // one pixel light per object: the house has sixty lamps, and every extra one is another pass over everything near it
            QualitySettings.pixelLightCount = 1;
            QualitySettings.softParticles = false;
            QualitySettings.billboardsFaceCameraPosition = false;

            int level = Mathf.Clamp(GTMSettings.Brightness, 0, levels.Length - 1);
            if (level == 0)
            {
                return;
            }
            Level l = levels[level];

            Color ambient = new Color(l.ambient, l.ambient * 1.02f, l.ambient * 1.08f, 1f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            RenderSettings.ambientIntensity = 1f;
            SphericalHarmonicsL2 probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(ambient);
            RenderSettings.ambientProbe = probe;

            // metal reflects the sky, and the house has none: without this shiny things come out black
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflection = Reflection();
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = false;
            DynamicGI.UpdateEnvironment();

            // a soft light from above that shows the shape of things; no shadows
            GameObject old = GameObject.Find("GTM Fill");
            if (old != null)
            {
                Object.Destroy(old);
            }
            GameObject go = new GameObject("GTM Fill");
            go.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.9f);
            light.intensity = l.fill;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
        }

        static Cubemap Reflection()
        {
            if (reflection != null)
            {
                return reflection;
            }
            const int size = 16;
            Cubemap cube = new Cubemap(size, TextureFormat.RGB24, false);
            cube.name = "GTM Reflection";
            Color up = new Color(0.78f, 0.8f, 0.86f);
            Color side = new Color(0.55f, 0.55f, 0.58f);
            Color down = new Color(0.3f, 0.28f, 0.26f);
            Fill(cube, CubemapFace.PositiveY, up, size);
            Fill(cube, CubemapFace.NegativeY, down, size);
            Fill(cube, CubemapFace.PositiveX, side, size);
            Fill(cube, CubemapFace.NegativeX, side, size);
            Fill(cube, CubemapFace.PositiveZ, side, size);
            Fill(cube, CubemapFace.NegativeZ, side, size);
            cube.Apply(false);
            reflection = cube;
            return cube;
        }

        static void Fill(Cubemap cube, CubemapFace face, Color color, int size)
        {
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = color;
            }
            cube.SetPixels(pixels, face);
        }
    }
}
