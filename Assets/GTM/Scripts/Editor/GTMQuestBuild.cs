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
    // Runs before every Android build. If VR could not be switched on it stops the build, because an APK
    // without the Oculus loader silently turns into a flat 2D app on the Quest.
    public class GTMBuildPrep : IPreprocessBuildWithReport
    {
        public int callbackOrder
        {
            get { return -1000; }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android)
            {
                return;
            }
            string problem = GTMQuestBuild.SetupAndCheck();
            if (problem != null)
            {
                throw new BuildFailedException("Granny GTM: VR is not switched on, so this would be a flat app. " + problem);
            }
        }
    }

    [InitializeOnLoad]
    public static class GTMQuestBuild
    {
        const string LoaderType = "Unity.XR.Oculus.OculusLoader";
        const string GeneralKey = "com.unity.xr.management.loader_settings";
        const string OculusKey = "Unity.XR.Oculus.Settings";
        const BuildTargetGroup Group = BuildTargetGroup.Android;

        // the Android package name of the app (a different name from the earlier builds, so the Quest installs it
        // next to them instead of over them)
        public const string PackageId = "com.JKDHorrorJacob.GrannyGTMVR";
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        static GTMQuestBuild()
        {
            // at once, so it is in place before any build starts (a build that is already running does not redo the
            // pictures it has imported)
            UseAstc();
            EditorApplication.delayCall += RunSetup;
        }

        // Unity's default on Android is ETC2, which keeps every picture that has an alpha channel at 8 bits a pixel
        // (all of this project's 489 do). ASTC 6x6 (what "compressed, normal quality" means for ASTC) is 3.6 bits a
        // pixel, about 45 percent of the memory for pictures just as sharp, and it is what the Quest's chip is
        // made for. The house at up to 2048 pixels is about 810 MB of ETC2 but about 360 MB of ASTC.
        // It is left out of SetupAndCheck on purpose: that runs inside the build, and changing how pictures are
        // stored there would start a re-import in the middle of it.
        static void UseAstc()
        {
            try
            {
                if (EditorUserBuildSettings.androidBuildSubtarget != MobileTextureSubtarget.ASTC)
                {
                    EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
                    Debug.Log("GTM: Android texture compression is now ASTC.");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("GTM: could not switch the textures to ASTC, they stay in the default format (more memory): " + e.Message);
            }
        }

        static void RunSetup()
        {
            UseAstc();
            string problem = SetupAndCheck();
            if (problem != null)
            {
                Debug.LogWarning("GTM: " + problem);
            }
        }

        // Unity Build Automation: this can be set as the pre-export method, but it is not needed
        public static void PreExport()
        {
            UseAstc();
            string problem = SetupAndCheck();
            if (problem != null)
            {
                throw new BuildFailedException("Granny GTM: " + problem);
            }
        }

        [MenuItem("GTM/1 Set up for Quest")]
        public static void Setup()
        {
            UseAstc();
            string problem = SetupAndCheck();
            Debug.Log(problem == null ? "GTM: Quest VR setup is done." : "GTM: " + problem);
        }

        [MenuItem("GTM/2 Build Quest APK")]
        public static void Build()
        {
            UseAstc();
            string problem = SetupAndCheck();
            if (problem != null)
            {
                throw new BuildFailedException("Granny GTM: " + problem);
            }
            string[] scenes = new string[EditorBuildSettings.scenes.Length];
            for (int i = 0; i < scenes.Length; i++)
            {
                scenes[i] = EditorBuildSettings.scenes[i].path;
            }
            Directory.CreateDirectory("Builds");
            BuildPipeline.BuildPlayer(scenes, "Builds/GrannyGTM.apk", BuildTarget.Android, BuildOptions.None);
        }

        // Returns null when everything is ready, otherwise a sentence saying what is missing.
        public static string SetupAndCheck()
        {
            PlayerSettings.SetApplicationIdentifier(Group, PackageId);
            PlayerSettings.productName = "Granny GTM";
            PlayerSettings.companyName = "JKDHorrorJacob";
            PlayerSettings.Android.bundleVersionCode = 10;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            // rooms talk to a public message server over a plain socket, which the build would not notice by itself:
            // without this the INTERNET permission is missing and joining a room can never work
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new GraphicsDeviceType[] { GraphicsDeviceType.OpenGLES3 });

            string problem = EnableOculusLoader();
            if (problem == null)
            {
                problem = EnsureOculusSettings();
            }
            if (problem == null)
            {
                problem = VerifyLoader();
            }
            AssetDatabase.SaveAssets();
            return problem;
        }

        // ------------------------------------------------------------ XR Plug-in Management, driven by name
        // The package classes are public or internal depending on the version, so they are reached with reflection
        // and every step reports what went wrong instead of failing quietly.

        static string EnableOculusLoader()
        {
            try
            {
                Type perBuildType = FindType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget");
                Type storeType = FindType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore");
                if (perBuildType == null || storeType == null)
                {
                    return "XR Plug-in Management is not installed (check that Packages/manifest.json has com.unity.xr.management).";
                }
                if (FindType(LoaderType) == null)
                {
                    return "The Oculus XR Plugin is not installed (check that Packages/manifest.json has com.unity.xr.oculus).";
                }

                // touching the package list makes the plug-ins register themselves and create their loader assets
                PropertyInfo packages = storeType.GetProperty("packages", All);
                if (packages != null)
                {
                    packages.GetValue(null, null);
                }

                ScriptableObject perBuild = null;
                MethodInfo getOrCreate = perBuildType.GetMethod("GetOrCreate", All);
                if (getOrCreate != null)
                {
                    perBuild = getOrCreate.Invoke(null, null) as ScriptableObject;
                }
                if (perBuild == null)
                {
                    perBuild = CreatePerBuildAsset(perBuildType);
                }
                if (perBuild == null)
                {
                    return "Could not create the XR settings asset.";
                }

                object[] arg = new object[] { Group };
                if (!(bool)perBuildType.GetMethod("HasSettingsForBuildTarget", All).Invoke(perBuild, arg))
                {
                    perBuildType.GetMethod("CreateDefaultSettingsForBuildTarget", All).Invoke(perBuild, arg);
                }
                if (!(bool)perBuildType.GetMethod("HasManagerSettingsForBuildTarget", All).Invoke(perBuild, arg))
                {
                    perBuildType.GetMethod("CreateDefaultManagerSettingsForBuildTarget", All).Invoke(perBuild, arg);
                }
                object general = perBuildType.GetMethod("SettingsForBuildTarget", All).Invoke(perBuild, arg);
                object manager = perBuildType.GetMethod("ManagerSettingsForBuildTarget", All).Invoke(perBuild, arg);
                if (general == null || manager == null)
                {
                    return "Could not create the Android XR settings.";
                }
                PropertyInfo init = general.GetType().GetProperty("InitManagerOnStart", All);
                if (init != null && init.CanWrite)
                {
                    init.SetValue(general, true, null);
                }

                if (!IsLoaderAssigned(storeType))
                {
                    MethodInfo assign = storeType.GetMethod("AssignLoader", All, null,
                        new Type[] { manager.GetType(), typeof(string), typeof(BuildTargetGroup) }, null);
                    if (assign == null)
                    {
                        return "XR Plug-in Management has no AssignLoader method (unexpected version).";
                    }
                    object ok = assign.Invoke(null, new object[] { manager, LoaderType, Group });
                    if (ok is bool && !(bool)ok)
                    {
                        Debug.LogWarning("GTM: XR Plug-in Management refused to assign the Oculus loader.");
                    }
                }

                EditorUtility.SetDirty(perBuild);
                return null;
            }
            catch (Exception e)
            {
                return "Could not enable the Oculus loader: " + (e.InnerException != null ? e.InnerException : e);
            }
        }

        static ScriptableObject CreatePerBuildAsset(Type perBuildType)
        {
            ScriptableObject existing;
            if (EditorBuildSettings.TryGetConfigObject<ScriptableObject>(GeneralKey, out existing) && existing != null)
            {
                return existing;
            }
            ScriptableObject created = ScriptableObject.CreateInstance(perBuildType);
            EnsureFolder("Assets/XR");
            AssetDatabase.CreateAsset(created, "Assets/XR/XRGeneralSettings.asset");
            EditorBuildSettings.AddConfigObject(GeneralKey, created, true);
            return created;
        }

        static bool IsLoaderAssigned(Type storeType)
        {
            MethodInfo check = storeType.GetMethod("IsLoaderAssigned", All, null, new Type[] { typeof(string), typeof(BuildTargetGroup) }, null);
            if (check == null)
            {
                return false;
            }
            return (bool)check.Invoke(null, new object[] { LoaderType, Group });
        }

        // The Oculus build step reads these settings without checking that they exist, so make sure they do.
        // Android uses multi pass stereo: the old Granny shaders and the fur shader are not written for multiview.
        static string EnsureOculusSettings()
        {
            try
            {
                Type settingsType = FindType("Unity.XR.Oculus.OculusSettings");
                if (settingsType == null)
                {
                    return "The Oculus XR Plugin has no OculusSettings class (unexpected version).";
                }

                ScriptableObject settings;
                EditorBuildSettings.TryGetConfigObject<ScriptableObject>(OculusKey, out settings);
                if (settings == null)
                {
                    string[] guids = AssetDatabase.FindAssets("t:OculusSettings");
                    if (guids.Length > 0)
                    {
                        settings = AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guids[0]), settingsType) as ScriptableObject;
                    }
                }
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance(settingsType);
                    EnsureFolder("Assets/XR");
                    EnsureFolder("Assets/XR/Settings");
                    AssetDatabase.CreateAsset(settings, "Assets/XR/Settings/OculusSettings.asset");
                }
                EditorBuildSettings.AddConfigObject(OculusKey, settings, true);

                FieldInfo stereo = settingsType.GetField("m_StereoRenderingModeAndroid", All);
                if (stereo != null && stereo.FieldType.IsEnum)
                {
                    stereo.SetValue(settings, Enum.Parse(stereo.FieldType, "MultiPass"));
                }
                SetBool(settingsType, settings, "TargetQuest", true);
                SetBool(settingsType, settings, "TargetQuest2", true);
                EditorUtility.SetDirty(settings);
                return null;
            }
            catch (Exception e)
            {
                return "Could not prepare the Oculus settings: " + (e.InnerException != null ? e.InnerException : e);
            }
        }

        static void SetBool(Type type, object target, string field, bool value)
        {
            FieldInfo f = type.GetField(field, All);
            if (f != null && f.FieldType == typeof(bool))
            {
                f.SetValue(target, value);
            }
        }

        // the same question the Oculus build step asks before it writes the VR parts of the manifest
        static string VerifyLoader()
        {
            Type storeType = FindType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore");
            if (storeType == null || !IsLoaderAssigned(storeType))
            {
                return "The Oculus loader is not assigned for Android (Project Settings > XR Plug-in Management > Android > Oculus).";
            }
            ScriptableObject oculus;
            EditorBuildSettings.TryGetConfigObject<ScriptableObject>(OculusKey, out oculus);
            if (oculus == null)
            {
                return "The Oculus settings asset is missing.";
            }
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }
            int cut = path.LastIndexOf('/');
            string parent = path.Substring(0, cut);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(cut + 1));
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
