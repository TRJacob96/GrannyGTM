using UnityEngine;
using UnityEngine.SceneManagement;

public class clickSkipButton : MonoBehaviour
{
	private bool buttonPressed;

	public GameObject blackLoadingScreen;

	public GameObject sound;

	public void Update()
	{
		if (GTM.GTMInput.KeyDown(KeyCode.Escape) && !buttonPressed)
		{
			buttonPressed = true;
			blackLoadingScreen.SetActive(true);
			sound.SetActive(false);
			SceneManager.LoadScene("Scene");
		}
	}
}
