using UnityEngine;

/// <summary>
/// Przepisy drogowe dla gracza za kierownicą. Złamanie przepisu to od razu wykroczenie: zgłasza je Policja.Zglos.
/// Sprawdzana jest prędkość, jazda po trawniku i chodniku oraz stłuczki; potrącenia ludzi pilnuje Przechodnie.
/// </summary>
public class Przepisy : MonoBehaviour
{
    public Pieszy pieszy; public Policja policja; public Gra gra; public TextAsset json;
    const float Tolerancja = 12, Przerwa = 12;          // km/h ponad znak i sekundy między kolejnymi mandatami za to samo
    Nawigacja ulice, chodniki; float sprawdz, zaSzybko, trawnik, chodnik, stluczka = -99; readonly float[] ostatnio = { -99, -99, -99, -99 };
    /// <summary>Ograniczenie w tym miejscu w km/h; 0, gdy gracz nie jedzie autem.</summary>
    public int Limit { get; private set; }
    public bool ZaSzybko => Limit > 0 && Kmh > Limit + 2;
    public int Zlamane { get; private set; }
    float Kmh => Mathf.Abs(pieszy.Auto.Predkosc) * 3.6f;

    void Start() { var d = DaneZycia.Wczytaj(json); ulice = new Nawigacja(d.ulice); chodniki = new Nawigacja(new DaneZycia.Siec { w = d.wezly, k = d.krawedzie }); }

    /// <summary>Najbliższe miejsce na chodniku.</summary>
    public Vector3 Chodnik(Vector3 p) { var q = chodniki.Punkty[chodniki.Najblizszy(p)]; return DaneZycia.NaZiemi(new Vector3(q.x, 0, q.y)) + Vector3.up * .3f; }

    void Update()
    {
        if (!pieszy.Auto) { Limit = 0; return; } float dt = Time.deltaTime; Vector3 p = pieszy.Auto.transform.position; var q = Nawigacja.Plasko(p);
        if ((sprawdz -= dt) <= 0)
        {
            sprawdz = .25f; int u = ulice.Najblizszy(p); float doUlicy = ulice.Odleglosc(u, q); Limit = ulice.Limit(u); bool jedzie = Kmh > 9;
            trawnik = jedzie && Otoczenie.Dane.Trawa(p.x, p.z) && doUlicy > 5 ? trawnik + .25f : 0;
            chodnik = jedzie && trawnik <= 0 && doUlicy > 7 && (chodniki.Punkty[chodniki.Najblizszy(p)] - q).magnitude < 2 ? chodnik + .25f : 0;
        }
        zaSzybko = Kmh > Limit + Tolerancja ? zaSzybko + dt : 0;
        if (zaSzybko > 1.5f) Zlam(0, $"przekroczenie prędkości, {Kmh:0} na {Limit}"); if (trawnik > 1.2f) Zlam(1, "jazda autem po trawniku"); if (chodnik > 1.2f) Zlam(2, "jazda autem po chodniku");
        if (pieszy.Auto.CzasStluczki > stluczka) { stluczka = pieszy.Auto.CzasStluczki; Zlam(3, "stłuczka"); }
    }

    void Zlam(int nr, string co)
    {
        if (Time.time - ostatnio[nr] < Przerwa) return; ostatnio[nr] = Time.time; Zlamane++; Debug.Log($"[PRZEPISY] {co}"); policja.Zglos(co, pieszy.Auto.transform.position); if (policja.Teraz != Policja.Stan.Zgloszenie && !gra.sluzba.Trwa) gra.Komunikat("Wykroczenie: " + co, 3);
    }
}
