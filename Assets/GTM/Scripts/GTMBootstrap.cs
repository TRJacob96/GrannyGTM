using UnityEngine;
using UnityEngine.SceneManagement;

namespace GTM
{
    // Hooks the start screen into the menu scenes and the VR rig into the game scene.
    public static class GTMBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

            GameObject keys = new GameObject("GTM Keys");
            keys.AddComponent<GTMKeys>();
            Object.DontDestroyOnLoad(keys);
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
            {
                return;
            }
            if (scene.name == "Scene" || scene.name == "ForestScene")
            {
                GTMCharacterStage.CloseIfOpen();
                if (scene.name == "Scene")
                {
                    GTMRig.Create();
                }
            }
            else
            {
                GTMCharacterStage.Open();
            }
        }
    }

    // C on a keyboard, or holding the left menu button for a moment, goes back to the start screen
    public class GTMKeys : MonoBehaviour
    {
        float held;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.C) && !GTMInput.VRActive)
            {
                GTMCharacterStage.Open();
            }
            if (GTMInput.Held(Btn.Menu))
            {
                held += Time.unscaledDeltaTime;
                if (held > 1.5f)
                {
                    held = 0f;
                    GTMCharacterStage.Open();
                }
            }
            else
            {
                held = 0f;
            }
        }
    }
}
