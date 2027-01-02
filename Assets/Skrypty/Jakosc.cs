using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>Poziomy jakości obrazu. Gdy gra nie nadąża, poziom sam spada; klawisz J ustawia go ręcznie.</summary>
public class Jakosc : MonoBehaviour
{
    public class Poziom { public string nazwa; public float cienie, drzewa, trawa, dal, piksele, skala; public int kaskady, wygladzanie; public bool miekkie, poswiata, zakamarki; }
    static readonly Poziom[] Poziomy =
    {
        new Poziom { nazwa = "najniższa", cienie = 18, drzewa = .32f, trawa = 9, dal = 280, piksele = 1, skala = .7f },
        new Poziom { nazwa = "niska", cienie = 28, drzewa = .42f, trawa = 13, dal = 380, piksele = 1, skala = .85f },
        new Poziom { nazwa = "średnia", cienie = 42, drzewa = .6f, trawa = 18, dal = 520, piksele = 1, skala = 1, poswiata = true },
        new Poziom { nazwa = "wysoka", cienie = 60, drzewa = .8f, trawa = 23, dal = 700, piksele = 1.25f, skala = 1, kaskady = 2, wygladzanie = 2, miekkie = true, poswiata = true, zakamarki = true },
        new Poziom { nazwa = "najwyższa", cienie = 95, drzewa = 1, trawa = 30, dal = 900, piksele = 2, skala = 1, kaskady = 4, wygladzanie = 4, miekkie = true, poswiata = true, zakamarki = true }
    };
    public static Poziom Teraz { get; private set; } = Poziomy[4];
    /// <summary>Rozdzielczość obrazu świata względem okna. Napisy i menu są zawsze w pełnej.</summary>
    public static float Skala { get; private set; } = 1;
    public static bool Przegladarka => Application.platform == RuntimePlatform.WebGLPlayer;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern float PikseliStrony();
    [DllImport("__Internal")] static extern int SlabaKarta();
    [DllImport("__Internal")] static extern float Odswiezanie(); [DllImport("__Internal")] static extern void UstawRytmKlatek(int ile);
#else
    static int SlabaKarta() => 0;
    static float Odswiezanie() => 60; static void UstawRytmKlatek(int ile) { }
    static float PikseliStrony() => 1;
#endif

    float hz = 60; int rytm = 1, rytmStart = 1, spokojne, powroty;     // gra rysuje co rytm-te odświeżenie ekranu
    int nr; float okno; bool auto = true, bylMenu; Gra gra; readonly List<float> klatki = new List<float>();
    /// <summary>Trwa przygotowanie obrazu: ekran jest zasłonięty.</summary>
    public bool Rozgrzewka { get; private set; }
    public int Postep { get; private set; }

    void Awake()
    {
        int start = !Przegladarka ? 4 : SlabaKarta() == 1 ? 2 : 3;
        string u = Application.absoluteURL ?? ""; int i = u.IndexOf("jakosc=");
        if (i >= 0 && i + 7 < u.Length && int.TryParse(u.Substring(i + 7, 1), out int z)) { start = z; auto = false; }
        var arg = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(arg, "-jakosc"); if (k >= 0 && k + 1 < arg.Length && int.TryParse(arg[k + 1], out z)) { start = z; auto = false; }
        Ustaw(start);
        // Po przycięciu nie nadrabiaj całej fizyki naraz, bo następna klatka też się przytnie
        if (Przegladarka) { Time.maximumDeltaTime = .1f; Rozgrzewka = true; ZmierzEkran(); }
    }

    /// <summary>Strona mierzy ekran cały czas, więc wynik może się poprawić już w trakcie gry.</summary>
    bool ZmierzEkran()
    {
        float nowe = Mathf.Clamp(Odswiezanie(), 30, 360); if (Mathf.Abs(nowe - hz) < 5) return false;
        hz = nowe; rytmStart = Mathf.Clamp(Mathf.RoundToInt(hz / 60), 1, 4); return true;
    }

    /// <summary>
    /// Przeglądarka kompiluje shadery dopiero przy pierwszym użyciu, co zatrzymywało jazdę nawet na sekundę.
    /// Dlatego przed menu pokazujemy kamerze wszystkie miejsca, a potem mierzymy, jaki poziom udźwignie komputer.
    /// </summary>
    IEnumerator Start()
    {
        if (!Rozgrzewka) yield break;
        var gra = FindAnyObjectByType<Gra>(); var kam = Camera.main; var napisy = GetComponent<Napisy>(); int cel = nr;
        yield return null; kam.GetComponent<Kamera>().enabled = false;
        var probki = Probki(kam.transform);
        // Poziomy 0, 1 i 2 używają tych samych shaderów, więc wystarczy obejrzeć jeden z nich
        float koniec = Time.realtimeSinceStartup + 30; int od = auto ? Mathf.Min(cel, 2) : cel, ile = gra.starty.Length * 3;      // limit na wypadek zajętej karty graficznej
        for (int p = od; p <= cel; p++)
        {
            Ustaw(p);
            for (int i = 0; i < ile && Time.realtimeSinceStartup < koniec; i++)
            {
                Patrz(kam, gra, i / 3, i % 3 * 120); napisy.Odswiez(); Postep = 100 * ((p - od) * ile + i) / ((cel - od + 1) * ile);
                yield return null;
            }
        }
        Destroy(probki);
        // Próba na alei z drzewami, najcięższym miejscu: poziom spada od razu, a nie dopiero podczas jazdy
        Patrz(kam, gra, 0, 0);
        int uspiona = 0;
        while (auto && nr > 0)
        {
            for (int i = 0; i < 5; i++) yield return null;
            float start = Time.realtimeSinceStartup; int n = 0;
            while (n < 30 && Time.realtimeSinceStartup - start < 1) { n++; yield return null; }
            if (n < 3 && uspiona++ < 300) continue;                 // klatka na sekundę: karta jest w tle, próba nic nie mówi o komputerze
            float fps = n / (Time.realtimeSinceStartup - start); if (fps >= 36) break;
            Debug.Log($"[JAKOSC] próba: {fps:0} kl./s na poziomie {nr}"); Ustaw(fps < 15 ? 0 : nr - 1);
        }
        ZmierzEkran(); UstawRytm(rytmStart); kam.GetComponent<Kamera>().enabled = true; Rozgrzewka = false; klatki.Clear(); okno = 0;
    }

    /// <summary>Płytki ze wszystkimi materiałami sceny przed kamerą: blisko, w zasięgu cieni, i daleko, bo to osobne wersje shadera.</summary>
    static GameObject Probki(Transform kam)
    {
        var grupa = new GameObject("Probki"); grupa.transform.SetParent(kam, false);
        var wzor = GameObject.CreatePrimitive(PrimitiveType.Quad); DestroyImmediate(wzor.GetComponent<Collider>()); wzor.SetActive(false); wzor.transform.SetParent(grupa.transform, false);
        var materialy = new HashSet<Material>(); foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include)) foreach (var m in r.sharedMaterials) if (m) materialy.Add(m);
        int n = 0;
        foreach (var m in materialy)
        {
            foreach (float d in new[] { 4f, 120f })
            {
                var q = Instantiate(wzor, grupa.transform); q.GetComponent<Renderer>().sharedMaterial = m;
                q.transform.localPosition = new Vector3((n % 12 - 5.5f) * .04f, (n / 12 - 3) * .04f, 1) * d; q.transform.localScale = Vector3.one * (.03f * d); q.SetActive(true);
            }
            n++;
        }
        return grupa;
    }

    static void Patrz(Camera kam, Gra gra, int miejsce, float obrot) =>
        kam.transform.SetPositionAndRotation(gra.starty[miejsce] + Vector3.up * 2.5f, Quaternion.Euler(8, gra.katy[miejsce] + obrot, 0));

    void Ustaw(int n)
    {
        nr = Mathf.Clamp(n, 0, Poziomy.Length - 1); var p = Teraz = Poziomy[nr];
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
        QualitySettings.shadows = p.cienie <= 0 ? ShadowQuality.Disable : p.miekkie ? ShadowQuality.All : ShadowQuality.HardOnly;
        QualitySettings.shadowDistance = p.cienie; QualitySettings.shadowCascades = Mathf.Max(1, p.kaskady); QualitySettings.antiAliasing = p.wygladzanie;
        QualitySettings.shadowResolution = nr == 4 ? ShadowResolution.VeryHigh : nr == 3 ? ShadowResolution.High : ShadowResolution.Medium;
        // Słabszy sprzęt dostaje prostsze oświetlenie i zwykłe filtrowanie tekstur
        Shader.globalMaximumLOD = nr >= 3 ? 1000 : 150; QualitySettings.anisotropicFiltering = nr >= 3 ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
        Camera.main.farClipPlane = p.dal; RenderSettings.fogDensity = Mathf.Max(.0022f, 1.35f / p.dal);     // mgła zakrywa krawędź zasięgu
        Skala = Mathf.Min(1, p.skala * p.piksele / PikseliStrony());
        QualitySettings.lodBias = nr >= 3 ? 2 : 1;                 // auta wcześniej tracą fotele i pasażerów, których z daleka nie widać
    }

    /// <summary>
    /// Na szybkim ekranie klatki trwające na zmianę 12, 18 i 24 ms szarpią obrazem bardziej niż równe 24 ms.
    /// Dlatego przy częstych spóźnieniach gra przechodzi na wolniejszy, ale równy rytm.
    /// </summary>
    void PilnujRytmu(float spoznione)
    {
        if (spoznione > .2f) { spokojne = 0; if (rytm < 4 && hz / (rytm + 1) > 36) UstawRytm(rytm + 1); return; }
        if (spoznione > .02f || rytm <= rytmStart || powroty >= 3) { spokojne = 0; return; }
        if (++spokojne >= 5 << powroty) { powroty++; UstawRytm(rytm - 1); }       // zapas mocy: próba szybszego rytmu, coraz rzadsza
    }
    void UstawRytm(int r) { rytm = r; spokojne = 0; UstawRytmKlatek(r); Debug.Log($"[JAKOSC] ekran {hz:0} Hz, {hz / r:0} kl./s"); }

    /// <summary>Następny poziom; wyłącza automat. Zwraca nazwę do pokazania graczowi.</summary>
    public string Nastepny() { auto = false; Ustaw((nr + 1) % Poziomy.Length); return Teraz.nazwa; }

    void Update()
    {
        if (!Przegladarka && (!auto || nr == 0) || Rozgrzewka) return;
        // Menu rysuje postać z bliska i jest cięższe od jazdy, więc jego klatki nie mogą spowalniać późniejszej jazdy
        if (!gra) gra = FindAnyObjectByType<Gra>(); if (gra.Menu != bylMenu) { bylMenu = gra.Menu; klatki.Clear(); okno = 0; return; }
        float dt = Time.unscaledDeltaTime; if (dt > .8f) { klatki.Clear(); okno = 0; return; }        // karta przeglądarki była w tle
        klatki.Add(dt); if ((okno += dt) < 2) return;
        // Mediana: pojedyncze przycięcie nie obniża jakości, stałe spowolnienie tak
        klatki.Sort(); float typowa = klatki[klatki.Count / 2]; int spoznione = 0; foreach (float k in klatki) if (k > 1.5f * rytm / hz) spoznione++;
        float czescSpoznionych = (float)spoznione / klatki.Count; klatki.Clear(); okno = 0;
        if (Przegladarka && ZmierzEkran()) { UstawRytm(rytmStart); return; }
        if (Przegladarka && !gra.Menu) PilnujRytmu(czescSpoznionych);
        if (auto && nr > 0 && typowa > 1 / 32f) { Ustaw(nr - (typowa > 1 / 20f && nr > 1 ? 2 : 1)); Debug.Log($"[JAKOSC] {1 / typowa:0} kl./s, poziom {nr}"); }
    }
}
