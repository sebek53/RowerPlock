using UnityEngine;

/// <summary>
/// Świat rysuje się do osobnego obrazu, często mniejszego niż ekran, a potem trafia na ekran z wygładzonymi krawędziami.
/// Dzięki temu na słabszych kartach zmniejsza się tylko obraz świata, a napisy i menu zostają ostre.
/// </summary>
[RequireComponent(typeof(Camera))]
public class Ekran : MonoBehaviour
{
    public Camera swiat; public Material material;
    RenderTexture obraz;

    void LateUpdate()
    {
        float s = Jakosc.Teraz.skala; int w = Mathf.Max(64, Mathf.RoundToInt(Screen.width * s)), h = Mathf.Max(64, Mathf.RoundToInt(Screen.height * s)), aa = Mathf.Max(1, Jakosc.Teraz.wygladzanie);
        if (obraz && obraz.width == w && obraz.height == h && obraz.antiAliasing == aa) return;
        swiat.targetTexture = null; if (obraz) { obraz.Release(); Destroy(obraz); }
        obraz = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = aa, filterMode = FilterMode.Bilinear };
        swiat.targetTexture = obraz;
    }

    void OnPostRender() { if (obraz) Graphics.Blit(obraz, (RenderTexture)null, material); }
}
