using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GTM
{
    // Hooks the start screen into the menu scenes and the VR rig into the game scenes.
    public static class GTMBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            GTMDiagnostics.Init();
            GTMPerformance.Apply();
            SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

            GameObject keys = new GameObject("GTM Keys");
            keys.AddComponent<GTMKeys>();
            UnityEngine.Object.DontDestroyOnLoad(keys);
        }

        static bool IsGameScene(string name)
        {
            return name == "Scene" || name == "ForestScene" || name == "EndScene";
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
            {
                return;
            }
            try
            {
                if (IsGameScene(scene.name))
                {
                    GTMCharacterStage.CloseIfOpen();
                    GTMDiagnostics.GameStarted(scene.name);
                    GTMRig.Create();
                }
                else
                {
                    // the menu scenes of the old game are only ever the start screen now
                    GTMDiagnostics.GameLeft();
                    GTMCharacterStage.Open();
                }
            }
            catch (Exception e)
            {
                Debug.LogError("GTM: could not set up scene " + scene.name + ": " + e);
            }
        }
    }

    // Keeps a short note of what last went wrong, so that a crash can be understood instead of guessed at.
    // The last problem, and whether the previous run ended without leaving the game, show on the start screen.
    public static class GTMDiagnostics
    {
        const string KeyRunning = "GTM.Running";
        const string KeyScene = "GTM.RunningScene";
        const string KeyProblem = "GTM.Problem";

        static string problem = "";
        static int problems;
        static string before = "";
        static bool endedBadly;
        static bool shrunk;
        static float nextSave;
        static bool initialised;

        public static void Init()
        {
            if (initialised)
            {
                return;
            }
            initialised = true;
            endedBadly = PlayerPrefs.GetInt(KeyRunning, 0) == 1;
            before = PlayerPrefs.GetString(KeyProblem, "");
            if (endedBadly)
            {
                before = "(in " + PlayerPrefs.GetString(KeyScene, "the game") + (before.Length > 0 ? ": " + before : "") + ")";
            }
            PlayerPrefs.SetInt(KeyRunning, 0);
            PlayerPrefs.SetString(KeyProblem, "");

            Application.logMessageReceived += OnLog;
            Application.lowMemory += OnLowMemory;
            Application.quitting += OnQuit;
        }

        public static void GameStarting()
        {
            PlayerPrefs.SetInt(KeyRunning, 1);
            PlayerPrefs.SetString(KeyScene, "Scene");
            PlayerPrefs.Save();
        }

        public static void GameStarted(string scene)
        {
            PlayerPrefs.SetInt(KeyRunning, 1);
            PlayerPrefs.SetString(KeyScene, scene);
            PlayerPrefs.Save();
        }

        public static void GameLeft()
        {
            PlayerPrefs.SetInt(KeyRunning, 0);
        }

        static void OnQuit()
        {
            PlayerPrefs.SetInt(KeyRunning, 0);
            PlayerPrefs.Save();
        }

        static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
            {
                return;
            }
            problems++;
            string line = message ?? "";
            int cut = line.IndexOf('\n');
            if (cut >= 0)
            {
                line = line.Substring(0, cut);
            }
            if (line.Length > 110)
            {
                line = line.Substring(0, 110);
            }
            problem = line;
            if (Time.realtimeSinceStartup >= nextSave)
            {
                nextSave = Time.realtimeSinceStartup + 3f;
                PlayerPrefs.SetString(KeyProblem, problem);
            }
        }

        // a headset kills an app that uses too much memory without any warning, so when the system says memory is
        // short, give some back before that happens
        static void OnLowMemory()
        {
            Debug.LogWarning("GTM: the system is short of memory, freeing some");
            if (!shrunk)
            {
                shrunk = true;
                GTMQuality.MemoryShort();
            }
            Resources.UnloadUnusedAssets();
            GC.Collect();
        }

        // one line for the start screen
        public static string Summary()
        {
            if (problems > 0)
            {
                return "Last problem: " + problem + (problems > 1 ? "  (+" + (problems - 1) + " more)" : "");
            }
            if (endedBadly)
            {
                return "The last run did not end normally " + before;
            }
            if (before.Length > 0)
            {
                return "Last run's last problem: " + before;
            }
            return "";
        }
    }

    // Clicking the left menu button pauses the game: the house freezes and a screen offers RESUME or the MAIN MENU.
    // Clicking it again resumes. (In the forest scene the button still skips the walk, as before.) C on a keyboard
    // opens the start screen when there is no headset.
    public class GTMKeys : MonoBehaviour
    {
        int failures;

        void Update()
        {
            try
            {
                Step();
            }
            catch (Exception e)
            {
                if (failures++ < 3)
                {
                    Debug.LogError("GTM: the menu button had a problem: " + e);
                }
            }
        }

        void Step()
        {
            bool vr = GTMInput.VRActive;
            if (!vr && Input.GetKeyDown(KeyCode.C))
            {
                GTMCharacterStage.Open();
            }
            bool menu = vr ? GTMInput.Pressed(Btn.Menu) : Input.GetKeyDown(KeyCode.Escape);
            if (!menu)
            {
                return;
            }
            if (GTMCharacterStage.IsOpen)
            {
                GTMCharacterStage.OnMenuButton();
                return;
            }
            string scene = SceneManager.GetActiveScene().name;
            if (scene == "Scene" || scene == "EndScene")
            {
                // a small panel over the left hand; the old pause screen only when the panel cannot be carried (the
                // wake up, being caught, a cutscene) or could not be built
                if (!GTMRig.ToggleHandPanel())
                {
                    GTMCharacterStage.OpenPause();
                }
            }
        }
    }
}
