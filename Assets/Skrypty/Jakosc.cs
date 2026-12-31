using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>Poziomy jakości obrazu. Gdy gra nie nadąża, poziom sam spada; klawisz J ustawia go ręcznie.</summary>
public class Jakosc : MonoBehaviour
{
    public class Poziom { public string nazwa; public float cienie, drzewa, trawa, dal, piksele; public int kaskady, wygladzanie; public bool miekkie; }
    static readonly Poziom[] Poziomy =
    {
        new Poziom { nazwa = "najniższa", cienie = 0, drzewa = .30f, trawa = 0, dal = 260, piksele = .6f, kaskady = 0, wygladzanie = 0 },
        new Poziom { nazwa = "niska", cienie = 0, drzewa = .45f, trawa = 9, dal = 380, piksele = .8f, kaskady = 0, wygladzanie = 0 },
        new Poziom { nazwa = "średnia", cienie = 38, drzewa = .6f, trawa = 14, dal = 520, piksele = 1, kaskady = 0, wygladzanie = 0 },
        new Poziom { nazwa = "wysoka", cienie = 60, drzewa = .8f, trawa = 20, dal = 700, piksele = 1.25f, kaskady = 2, wygladzanie = 2, miekkie = true },
        new Poziom { nazwa = "najwyższa", cienie = 95, drzewa = 1, trawa = 26, dal = 900, piksele = 2, kaskady = 4, wygladzanie = 4, miekkie = true }
    };
    public static Poziom Teraz { get; private set; } = Poziomy[4];
    public static bool Przegladarka => Application.platform == RuntimePlatform.WebGLPlayer;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void UstawPiksele(float ile);
#else
    static void UstawPiksele(float ile) { }
#endif

    int nr, slabe; float czas; int klatki; bool auto = true;

    void Awake()
    {
        int start = Przegladarka ? 3 : 4;
        string u = Application.absoluteURL ?? ""; int i = u.IndexOf("jakosc=");
        if (i >= 0 && i + 7 < u.Length && int.TryParse(u.Substring(i + 7, 1), out int z)) { start = z; auto = false; }
        Ustaw(start);
    }

    void Ustaw(int n)
    {
        nr = Mathf.Clamp(n, 0, Poziomy.Length - 1); var p = Teraz = Poziomy[nr];
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
        QualitySettings.shadows = p.cienie <= 0 ? ShadowQuality.Disable : p.miekkie ? ShadowQuality.All : ShadowQuality.HardOnly;
        QualitySettings.shadowDistance = p.cienie; QualitySettings.shadowCascades = Mathf.Max(1, p.kaskady); QualitySettings.antiAliasing = p.wygladzanie;
        QualitySettings.shadowResolution = nr == 4 ? ShadowResolution.VeryHigh : ShadowResolution.High;
        Camera.main.farClipPlane = p.dal; RenderSettings.fogDensity = Mathf.Max(.0022f, 1.35f / p.dal);     // mgła zakrywa krawędź zasięgu
        UstawPiksele(p.piksele);
    }

    /// <summary>Następny poziom; wyłącza automat. Zwraca nazwę do pokazania graczowi.</summary>
    public string Nastepny() { auto = false; Ustaw((nr + 1) % Poziomy.Length); return Teraz.nazwa; }

    void Update()
    {
        if (!auto || Time.timeSinceLevelLoad < 4) return;
        // Długa klatka oznacza kartę w tle, nie słaby komputer
        if (Time.unscaledDeltaTime > .5f) { czas = klatki = 0; return; }
        czas += Time.unscaledDeltaTime; klatki++; if (czas < 1.5f) return;
        float fps = klatki / czas; czas = klatki = 0;
        slabe = fps < 28 ? slabe + 1 : 0;
        if (nr > 0 && (slabe >= 2 || fps < 14)) { slabe = 0; Ustaw(nr - 1); Debug.Log($"[JAKOSC] {fps:0} kl./s, poziom {nr}"); }
    }
}
