using UnityEngine;

public class Grade : MonoBehaviour
{
    Material m;
    void Awake() { m = new Material(Resources.Load<Shader>("Grade")); }
    void OnRenderImage(RenderTexture src, RenderTexture dst) { Graphics.Blit(src, dst, m); }
}
