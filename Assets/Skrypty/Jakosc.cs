using System.Collections;
using System.Collections.Generic;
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
        new Poziom { nazwa = "najniższa", cienie = 0, drzewa = .28f, trawa = 0, dal = 240, piksele = .6f },
        new Poziom { nazwa = "niska", cienie = 0, drzewa = .4f, trawa = 8, dal = 340, piksele = .8f },
        new Poziom { nazwa = "średnia", cienie = 30, drzewa = .5f, trawa = 12, dal = 450, piksele = 1 },
        new Poziom { nazwa = "wysoka", cienie = 55, drzewa = .8f, trawa = 20, dal = 700, piksele = 1.25f, kaskady = 2, wygladzanie = 2, miekkie = true },
        new Poziom { nazwa = "najwyższa", cienie = 95, drzewa = 1, trawa = 26, dal = 900, piksele = 2, kaskady = 4, wygladzanie = 4, miekkie = true }
    };
    public static Poziom Teraz { get; private set; } = Poziomy[4];
    public static bool Przegladarka => Application.platform == RuntimePlatform.WebGLPlayer;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void UstawPiksele(float ile);
    [DllImport("__Internal")] static extern int SlabaKarta();
#else
    static int SlabaKarta() => 0;
    static void UstawPiksele(float ile) { }
#endif

    int nr; float okno; bool auto = true; readonly List<float> klatki = new List<float>();
    /// <summary>Trwa przygotowanie obrazu: ekran jest zasłonięty.</summary>
    public bool Rozgrzewka { get; private set; }

    void Awake()
    {
        int start = !Przegladarka ? 4 : SlabaKarta() == 1 ? 1 : 3;
        string u = Application.absoluteURL ?? ""; int i = u.IndexOf("jakosc=");
        if (i >= 0 && i + 7 < u.Length && int.TryParse(u.Substring(i + 7, 1), out int z)) { start = z; auto = false; }
        Ustaw(start);
        // Po przycięciu nie nadrabiaj całej fizyki naraz, bo następna klatka też się przytnie
        if (Przegladarka) { Time.maximumDeltaTime = .05f; Rozgrzewka = true; }
    }

    /// <summary>
    /// Przeglądarka kompiluje shadery dopiero przy pierwszym użyciu, co zatrzymywało jazdę nawet na sekundę.
    /// Dlatego przed menu pokazujemy kamerze wszystkie miejsca na każdym poziomie, na który gra może zejść.
    /// </summary>
    IEnumerator Start()
    {
        if (!Rozgrzewka) yield break;
        var gra = FindAnyObjectByType<Gra>(); var kam = Camera.main; var napisy = GetComponent<Napisy>(); int cel = nr;
        yield return null; kam.GetComponent<Kamera>().enabled = false;
        for (int p = auto ? 0 : cel; p <= cel; p++)
        {
            Ustaw(p);
            for (int i = 0; i < gra.starty.Length; i++)
                for (int obrot = 0; obrot < 360; obrot += 120)
                {
                    kam.transform.SetPositionAndRotation(gra.starty[i] + Vector3.up * 2.5f, Quaternion.Euler(8, gra.katy[i] + obrot, 0)); napisy.Odswiez();
                    yield return null;
                }
        }
        kam.GetComponent<Kamera>().enabled = true; Rozgrzewka = false; klatki.Clear(); okno = 0;
    }

    void Ustaw(int n)
    {
        nr = Mathf.Clamp(n, 0, Poziomy.Length - 1); var p = Teraz = Poziomy[nr];
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
        QualitySettings.shadows = p.cienie <= 0 ? ShadowQuality.Disable : p.miekkie ? ShadowQuality.All : ShadowQuality.HardOnly;
        QualitySettings.shadowDistance = p.cienie; QualitySettings.shadowCascades = Mathf.Max(1, p.kaskady); QualitySettings.antiAliasing = p.wygladzanie;
        QualitySettings.shadowResolution = nr == 4 ? ShadowResolution.VeryHigh : ShadowResolution.High;
        // Słabszy sprzęt dostaje prostsze oświetlenie i zwykłe filtrowanie tekstur
        Shader.globalMaximumLOD = nr >= 3 ? 1000 : 150; QualitySettings.anisotropicFiltering = nr >= 3 ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Disable;
        Camera.main.farClipPlane = p.dal; RenderSettings.fogDensity = Mathf.Max(.0022f, 1.35f / p.dal);     // mgła zakrywa krawędź zasięgu
        UstawPiksele(p.piksele);
    }

    /// <summary>Następny poziom; wyłącza automat. Zwraca nazwę do pokazania graczowi.</summary>
    public string Nastepny() { auto = false; Ustaw((nr + 1) % Poziomy.Length); return Teraz.nazwa; }

    void Update()
    {
        if (!auto || Rozgrzewka || nr == 0) return;
        float dt = Time.unscaledDeltaTime; if (dt > 2) { klatki.Clear(); okno = 0; return; }        // karta przeglądarki była w tle
        klatki.Add(dt); if ((okno += dt) < 2) return;
        // Mediana: pojedyncze przycięcie nie obniża jakości, stałe spowolnienie tak
        klatki.Sort(); float typowa = klatki[klatki.Count / 2]; klatki.Clear(); okno = 0;
        if (typowa > 1 / 40f) { Ustaw(nr - (typowa > 1 / 20f && nr > 1 ? 2 : 1)); Debug.Log($"[JAKOSC] {1 / typowa:0} kl./s, poziom {nr}"); }
    }
}
