using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTM
{
    // runs before every build, so VR is on even when no pre-export method is set
    public class GTMBuildPrep : IPreprocessBuildWithReport
    {
        public int callbackOrder
        {
            get { return -1000; }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            GTMQuestBuild.Setup();
        }
    }

    [InitializeOnLoad]
    public static class GTMQuestBuild
    {
        static GTMQuestBuild()
        {
            EditorApplication.delayCall += Setup;
        }

        // Unity Build Automation: set this as the pre-export method
        public static void PreExport()
        {
            Setup();
        }

        [MenuItem("GTM/1 Set up for Quest")]
        public static void Setup()
        {
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.granny.gtm");
            PlayerSettings.productName = "Granny GTM";
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new GraphicsDeviceType[] { GraphicsDeviceType.OpenGLES3 });
            EnableOculusLoader();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("GTM/2 Build Quest APK")]
        public static void Build()
        {
            Setup();
            string[] scenes = new string[EditorBuildSettings.scenes.Length];
            for (int i = 0; i < scenes.Length; i++)
            {
                scenes[i] = EditorBuildSettings.scenes[i].path;
            }
            Directory.CreateDirectory("Builds");
            BuildPipeline.BuildPlayer(scenes, "Builds/GrannyGTM.apk", BuildTarget.Android, BuildOptions.None);
        }

        // XR Plug-in Management has no stable public API for this, so it is done by name
        // and any failure is only logged.
        static void EnableOculusLoader()
        {
            try
            {
                Type perBuildType = FindType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget");
                Type storeType = FindType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore");
                if (perBuildType == null || storeType == null)
                {
                    Debug.LogWarning("GTM: XR Plug-in Management is not installed");
                    return;
                }
                const string key = "com.unity.xr.management.loader_settings";
                BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

                ScriptableObject perBuild;
                if (!EditorBuildSettings.TryGetConfigObject<ScriptableObject>(key, out perBuild) || perBuild == null)
                {
                    perBuild = ScriptableObject.CreateInstance(perBuildType);
                    Directory.CreateDirectory("Assets/XR");
                    AssetDatabase.CreateAsset(perBuild, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                    EditorBuildSettings.AddConfigObject(key, perBuild, true);
                }

                BuildTargetGroup group = BuildTargetGroup.Android;
                object[] arg = new object[] { group };
                if (!(bool)perBuildType.GetMethod("HasSettingsForBuildTarget", all).Invoke(perBuild, arg))
                {
                    perBuildType.GetMethod("CreateDefaultSettingsForBuildTarget", all).Invoke(perBuild, arg);
                }
                if (!(bool)perBuildType.GetMethod("HasManagerSettingsForBuildTarget", all).Invoke(perBuild, arg))
                {
                    perBuildType.GetMethod("CreateDefaultManagerSettingsForBuildTarget", all).Invoke(perBuild, arg);
                }
                object manager = perBuildType.GetMethod("ManagerSettingsForBuildTarget", all).Invoke(perBuild, arg);
                object general = perBuildType.GetMethod("SettingsForBuildTarget", all).Invoke(perBuild, arg);
                if (general != null)
                {
                    PropertyInfo init = general.GetType().GetProperty("InitManagerOnStart");
                    if (init != null)
                    {
                        init.SetValue(general, true, null);
                    }
                }
                storeType.GetMethod("AssignLoader", all).Invoke(null, new object[] { manager, "Unity.XR.Oculus.OculusLoader", group });
                EditorUtility.SetDirty(perBuild);
                AssetDatabase.SaveAssets();
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not enable the Oculus loader: " + e);
            }
        }

        static Type FindType(string name)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = a.GetType(name);
                if (t != null)
                {
                    return t;
                }
            }
            return null;
        }
    }
}
