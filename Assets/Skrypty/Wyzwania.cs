using UnityEngine;

/// <summary>Przejazdy na czas przez bramki. Start: wjazd w niebieską bramkę albo przycisk w menu. Rekord osobny dla każdego pojazdu.</summary>
public class Wyzwania : MonoBehaviour
{
    public Rower rower; public Gra gra; public TextAsset json; public Material material;
    public DaneZycia.Wyzwanie[] Lista { get; private set; }
    /// <summary>Numer trwającego wyzwania albo -1.</summary>
    public int Trwa { get; private set; } = -1;
    public int Bramka { get; private set; } public int Ile => punkty[Trwa].Length - 1; public float Czas { get; private set; }

    static readonly Color Nastepna = new Color(1, .50f, .06f, .95f), Dalsza = new Color(1, .75f, .35f, .30f), Startowa = new Color(.15f, .55f, 1, .75f);
    static readonly string[] Medale = { "ZŁOTY MEDAL", "SREBRNY MEDAL", "BRĄZOWY MEDAL" }; static readonly float[] Progi = { .60f, .48f, .36f };
    Vector3[][] punkty; Transform[] slupy; Renderer[] rysunki; MaterialPropertyBlock blok; Vector3 poprz; float przerwa, najblizej;

    void Start()
    {
        Lista = JsonUtility.FromJson<DaneZycia>(json.text).wyzwania; punkty = new Vector3[Lista.Length][]; blok = new MaterialPropertyBlock();
        for (int i = 0; i < Lista.Length; i++) { punkty[i] = new Vector3[Lista[i].p.Length / 2]; for (int k = 0; k < punkty[i].Length; k++) punkty[i][k] = DaneZycia.NaZiemi(Lista[i].p, k); }
        // Dwa słupy na każdy start i na dwie najbliższe bramki
        slupy = new Transform[2 * (Lista.Length + 2)]; rysunki = new Renderer[slupy.Length];
        for (int i = 0; i < slupy.Length; i++)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(g.GetComponent<Collider>()); g.name = "Slup"; slupy[i] = g.transform; slupy[i].SetParent(transform); slupy[i].localScale = new Vector3(.22f, 1.7f, .22f);
            var r = rysunki[i] = g.GetComponent<Renderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }
        Pokaz();
    }

    Vector3 Kierunek(int w, int b) { var p = punkty[w]; Vector3 k = p[Mathf.Min(b + 1, p.Length - 1)] - p[Mathf.Max(b - 1, 0)]; k.y = 0; return k.normalized; }

    /// <summary>Ustawia słupy: w czasie wyzwania dwie najbliższe bramki, poza nim same starty.</summary>
    void Pokaz()
    {
        for (int i = 0; i < slupy.Length / 2; i++)
        {
            bool start = i < Lista.Length; int w = start ? i : Trwa, b = start ? 0 : Bramka + i - Lista.Length; bool widac = start ? Trwa < 0 : Trwa >= 0 && b < punkty[Trwa].Length;
            for (int s = 0; s < 2; s++)
            {
                var t = slupy[2 * i + s]; t.gameObject.SetActive(widac); if (!widac) continue;
                var bok = Vector3.Cross(Vector3.up, Kierunek(w, b)) * (s == 0 ? -1.6f : 1.6f); t.position = punkty[w][b] + bok + Vector3.up * 1.7f;
                blok.SetColor("_Color", start ? Startowa : i == Lista.Length ? Nastepna : Dalsza); rysunki[2 * i + s].SetPropertyBlock(blok);
            }
        }
    }

    public Vector3 Cel => punkty[Trwa][Bramka];
    /// <summary>Miejsce kilka metrów przed startem wyzwania i kierunek jazdy.</summary>
    public (Vector3 p, float kat) Start(int w) { var k = Kierunek(w, 0); return (DaneZycia.NaZiemi(punkty[w][0] - k * 5), Mathf.Atan2(k.x, k.z) * Mathf.Rad2Deg); }

    string Klucz(int w) => $"wyzwanie{w}_{(int)rower.typ}";
    public float Rekord(int w) => PlayerPrefs.GetFloat(Klucz(w), 0);
    /// <summary>Medal za czas: próg to ułamek najwyższej prędkości pojazdu, bo hulajnoga nie dogoni roweru. Zwraca 0-2 albo 3.</summary>
    public int Medal(int w, float czas) { float v = Lista[w].dlugosc / czas; for (int i = 0; i < 3; i++) if (v >= Mathf.Min(rower.Dane.vSprint, 12) * Progi[i]) return i; return 3; }

    public void Przerwij(string powod = "Wyzwanie przerwane") { if (Trwa < 0) return; Trwa = -1; przerwa = 3; Pokaz(); if (powod != null) gra.Komunikat(powod); }

    void Update()
    {
        Vector3 p = rower.transform.position; bool skok = (p - poprz).sqrMagnitude > 900; poprz = p; przerwa -= Time.deltaTime;
        if (rower.Pieszo) { Przerwij(); return; }
        if (skok) { Przerwij(null); return; }
        if (Trwa < 0)
        {
            if (gra.Menu || rower.Rozbity || przerwa > 0 || rower.Predkosc < .8f) return;
            // Liczy się tylko wjazd w kierunku trasy, żeby przejazd obok niczego nie włączał
            for (int w = 0; w < Lista.Length; w++) if (Blisko(p, punkty[w][0], 1.9f) && Vector3.Dot(rower.transform.forward, Kierunek(w, 0)) > .6f) { najblizej = float.MaxValue; Trwa = w; Bramka = 1; Czas = 0; Dzwiek.Graj("gwizdek", p, .6f); gra.Komunikat($"{Lista[w].nazwa}: jedź przez pomarańczowe bramki"); Pokaz(); return; }
            return;
        }
        Czas += Time.deltaTime;
        if (!Blisko(p, Cel, 3)) { float d = Vector3.Distance(p, Cel); najblizej = Mathf.Min(najblizej, d); if (d > najblizej + 35) Przerwij("Za daleko od bramki. Wyzwanie przerwane"); return; }
        Dzwiek.Graj("bramka", p, .7f, 1 + .5f * Bramka / Ile); if (++Bramka < punkty[Trwa].Length) { najblizej = float.MaxValue; Pokaz(); return; }
        Meta(p);
    }

    static bool Blisko(Vector3 a, Vector3 b, float r) { float dy = a.y - b.y; a.y = b.y = 0; return (a - b).sqrMagnitude < r * r && Mathf.Abs(dy) < 4; }

    void Meta(Vector3 p)
    {
        int w = Trwa, m = Medal(w, Czas); float stary = Rekord(w); bool rekord = stary <= 0 || Czas < stary; if (rekord && gra.Zapisuje) { PlayerPrefs.SetFloat(Klucz(w), Czas); PlayerPrefs.Save(); }
        Debug.Log($"[WYZWANIE] META {Lista[w].nazwa} {Czas:0.0} s medal={m}");
        gra.Nagroda($"{(m < 3 ? Medale[m] : "META")}  {Czas:0.0} s", new[] { 1000, 600, 300, 100 }[m]);
        gra.Komunikat(rekord ? "Nowy rekord trasy: " + Lista[w].nazwa : $"Rekord trasy: {stary:0.0} s", 5); Dzwiek.Graj("fanfara", p, .8f);
        Trwa = -1; przerwa = 4; Pokaz();
    }
}
