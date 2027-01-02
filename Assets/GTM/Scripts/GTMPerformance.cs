using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GTM
{
    // What a headset needs that a flat screen does not. Every extra full-screen pass, every pixel light and every
    // shadow is paid for twice (two eyes) at 72 frames a second, so the house is drawn the cheapest way that still
    // looks the same: no shadows, one pixel light for each object, no HDR buffers, no full-screen image effects,
    // the edges of the view drawn coarser while playing, and hardware anti-aliasing instead of a filter.
    //
    // None of this changes how the game plays.
    public static class GTMPerformance
    {
        static readonly HashSet<int> trimmed = new HashSet<int>();
        static readonly Dictionary<Type, bool> costly = new Dictionary<Type, bool>();
        static MethodInfo foveation;
        static MethodInfo dynamicFoveation;
        static bool foveationLooked;
        static float nextSweep;

        // once, when the app starts
        public static void Apply()
        {
            try
            {
                QualitySettings.vSyncCount = 0;                 // the headset paces the frames
                QualitySettings.antiAliasing = 4;               // 4x MSAA is cheap on the headset's kind of GPU
                QualitySettings.shadows = ShadowQuality.Disable;
                QualitySettings.softParticles = false;
                QualitySettings.realtimeReflectionProbes = false;
                QualitySettings.billboardsFaceCameraPosition = false;
                QualitySettings.pixelLightCount = 1;
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not set the quality: " + e.Message);
            }
            // picture size, texture filtering and edge blur: the saved choice (see GTMQuality)
            GTMQuality.Apply();
        }

        // Fixed foveated rendering: the edges of each eye are drawn with fewer pixels. Level 0 is off, 4 the most.
        // The Oculus plug-in is looked for by name, so the game still builds and runs without it.
        public static void Foveation(int level)
        {
            if (!foveationLooked)
            {
                foveationLooked = true;
                try
                {
                    Type utils = Type.GetType("Unity.XR.Oculus.Utils, Unity.XR.Oculus");
                    if (utils != null)
                    {
                        foveation = utils.GetMethod("SetFoveationLevel", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(int) }, null);
                        dynamicFoveation = utils.GetMethod("EnableDynamicFFR", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(bool) }, null);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("GTM: could not look for foveated rendering: " + e.Message);
                }
            }
            if (foveation == null)
            {
                return;
            }
            try
            {
                foveation.Invoke(null, new object[] { level });
                if (dynamicFoveation != null)
                {
                    // the headset lowers the level by itself when it has frames to spare
                    dynamicFoveation.Invoke(null, new object[] { level > 0 });
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not set foveated rendering: " + (e.InnerException != null ? e.InnerException.Message : e.Message));
            }
        }

        // Looks at every camera in the game now and then, and takes the costly things off the ones not seen before:
        // HDR buffers and any full-screen image effect (anything that draws the whole picture again).
        public static void TrimCameras()
        {
            if (Time.unscaledTime < nextSweep)
            {
                return;
            }
            nextSweep = Time.unscaledTime + 3f;
            Camera[] all = Resources.FindObjectsOfTypeAll<Camera>();
            for (int i = 0; i < all.Length; i++)
            {
                Camera c = all[i];
                if (c == null || !c.gameObject.scene.IsValid() || !c.gameObject.scene.isLoaded || !trimmed.Add(c.GetInstanceID()))
                {
                    continue;
                }
                c.allowHDR = false;
                c.allowDynamicResolution = false;
                MonoBehaviour[] parts = c.GetComponents<MonoBehaviour>();
                for (int k = 0; k < parts.Length; k++)
                {
                    MonoBehaviour part = parts[k];
                    if (part != null && part.enabled && IsFullScreenEffect(part.GetType()))
                    {
                        part.enabled = false;
                        Debug.Log("GTM: switched off " + part.GetType().Name + " on " + c.name + " (it redraws the whole picture)");
                    }
                }
            }
        }

        static bool IsFullScreenEffect(Type type)
        {
            bool answer;
            if (costly.TryGetValue(type, out answer))
            {
                return answer;
            }
            answer = false;
            if (type.Namespace == null || !type.Namespace.StartsWith("GTM"))
            {
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
                answer = type.GetMethod("OnRenderImage", any) != null || type.Name.Contains("PostProcess");
            }
            costly[type] = answer;
            return answer;
        }
    }
}
