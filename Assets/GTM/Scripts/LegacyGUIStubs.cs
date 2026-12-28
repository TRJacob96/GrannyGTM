using UnityEngine;

// Unity 2020 removed GUITexture and GUIText. The old touch-screen scripts still
// mention them, so these empty versions keep the project compiling.
public class GUITexture : MonoBehaviour
{
    public Texture texture;
    public Color color = Color.white;
    public Rect pixelInset;

    public bool HitTest(Vector3 screenPosition)
    {
        return false;
    }
}

public class GUIText : MonoBehaviour
{
    public string text = "";
    public Color color = Color.white;
}
