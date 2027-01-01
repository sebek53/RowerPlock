using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Świat rysuje się do osobnego obrazu, często mniejszego niż ekran, a potem trafia na ekran z wygładzonymi krawędziami.
/// Dzięki temu na słabszych kartach zmniejsza się tylko obraz świata, a napisy i menu zostają ostre.
/// </summary>
[RequireComponent(typeof(Camera))]
public class Ekran : MonoBehaviour
{
    public Camera swiat; public Material material, cienie; public Light slonce;
    RenderTexture obraz; CommandBuffer zakamarki; bool wlaczone;
    static readonly int Krok = Shader.PropertyToID("_Krok"), Szeroka = Shader.PropertyToID("_Szeroka"), Slonce = Shader.PropertyToID("_Slonce"), Poswiata = Shader.PropertyToID("_Poswiata"), Sila = Shader.PropertyToID("_SilaPoswiaty");

    void LateUpdate()
    {
        Zakamarki(Jakosc.Teraz.zakamarki);
        float s = Jakosc.Teraz.skala; int w = Mathf.Max(64, Mathf.RoundToInt(Screen.width * s)), h = Mathf.Max(64, Mathf.RoundToInt(Screen.height * s)), aa = Mathf.Max(1, Jakosc.Teraz.wygladzanie);
        if (obraz && obraz.width == w && obraz.height == h && obraz.antiAliasing == aa) return;
        swiat.targetTexture = null; if (obraz) { obraz.Release(); Destroy(obraz); }
        obraz = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = aa, filterMode = FilterMode.Bilinear };
        swiat.targetTexture = obraz;
    }

    /// <summary>Cienie w zakamarkach: pod ławkami, przy ścianach i między deskami.</summary>
    void Zakamarki(bool maja)
    {
        if (maja == wlaczone) return; wlaczone = maja;
        if (!maja) { swiat.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque, zakamarki); swiat.depthTextureMode = DepthTextureMode.None; return; }
        if (zakamarki == null)
        {
            zakamarki = new CommandBuffer { name = "Zakamarki" }; int a = Shader.PropertyToID("_ZakamarkiA"), b = Shader.PropertyToID("_ZakamarkiB");
            zakamarki.GetTemporaryRT(a, -2, -2, 0, FilterMode.Bilinear, RenderTextureFormat.R8); zakamarki.GetTemporaryRT(b, -2, -2, 0, FilterMode.Bilinear, RenderTextureFormat.R8);
            zakamarki.Blit(BuiltinRenderTextureType.None, a, cienie, 0); zakamarki.Blit(a, b, cienie, 1); zakamarki.Blit(b, BuiltinRenderTextureType.CameraTarget, cienie, 2); zakamarki.ReleaseTemporaryRT(a); zakamarki.ReleaseTemporaryRT(b);
        }
        swiat.depthTextureMode = DepthTextureMode.Depth; swiat.AddCommandBuffer(CameraEvent.AfterForwardOpaque, zakamarki);
    }

    void OnPostRender()
    {
        if (!obraz) return; if (!Jakosc.Teraz.poswiata) { material.SetFloat(Sila, 0); Graphics.Blit(obraz, (RenderTexture)null, material, 0); return; }
        int w = Mathf.Max(8, obraz.width / 4), h = Mathf.Max(8, obraz.height / 4); RenderTexture Maly(int dz) { var r = RenderTexture.GetTemporary(w / dz, h / dz, 0, RenderTextureFormat.ARGB32); r.filterMode = FilterMode.Bilinear; r.wrapMode = TextureWrapMode.Clamp; return r; }
        var a = Maly(1); var b = Maly(1); var c = Maly(4); var d = Maly(4);
        Graphics.Blit(obraz, a, material, 1); Rozmyj(a, b, a); Graphics.Blit(a, c); Rozmyj(c, d, c); Rozmyj(c, d, c);
        // Smugi tylko wtedy, gdy słońce jest przed kamerą
        Vector3 s = swiat.WorldToViewportPoint(swiat.transform.position - slonce.transform.forward * 500); float przed = Kanaly.Wewnatrz || s.z <= 0 ? 0 : Mathf.Clamp01(1.6f - 1.3f * new Vector2(s.x - .5f, s.y - .5f).magnitude);
        material.SetVector(Slonce, new Vector4(s.x, s.y, przed)); material.SetTexture(Szeroka, c); Graphics.Blit(a, b, material, 3);
        material.SetTexture(Poswiata, b); material.SetFloat(Sila, .55f); Graphics.Blit(obraz, (RenderTexture)null, material, 0);
        foreach (var r in new[] { a, b, c, d }) RenderTexture.ReleaseTemporary(r);
    }

    void Rozmyj(RenderTexture z, RenderTexture pomoc, RenderTexture doo)
    {
        material.SetVector(Krok, new Vector4(1f / z.width, 0)); Graphics.Blit(z, pomoc, material, 2); material.SetVector(Krok, new Vector4(0, 1f / z.height)); Graphics.Blit(pomoc, doo, material, 2);
    }
}
