using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Studzienki na osiedlu i na Starym Mieście oraz kręte kanały, które je łączą. Gracz otwiera właz, schodzi po drabince i wychodzi inną studzienką.
/// W połowie drogi między studzienkami jest hala, w której zmieści się baza.
/// Siatki kanałów powstają przy starcie z listy studzienek i tuneli (Narzedzia/zycie.py).
/// </summary>
[DefaultExecutionOrder(120)]
public class Kanaly : MonoBehaviour
{
    public Pieszy pieszy; public Kamera kamera; public Gra gra; public TextAsset json; public Mesh wlaz, obrecz, dziura, szczebel; public Material material, kanal; public Shader napisy; public Light slonce;
    const float Glebokosc = 6.5f, Pol = 1.3f, Sciana = 1.5f, Siega = 1.35f;
    /// <summary>Gracz jest pod ziemią.</summary>
    public static bool Wewnatrz { get; private set; }

    class Studnia { public float r = 3, strop = 3.5f, otwarte; public bool hala; public Vector3 gora, dol, drabina; public float katDrabiny; public string nazwa; public Transform wlaz; public GameObject dziura; public readonly List<int> tunele = new List<int>(); }
    Studnia[] s = new Studnia[0]; int ileWlazow; enum Etap { Brak, Otwiera, Schodzi, NaDole, Wspina, Wychodzi, Odchodzi }
    Etap etap; int ktora; float t, kapie; Vector3 skad; Transform podziemia;
    Color niebo, rownik, ziemia; UnityEngine.Rendering.AmbientMode tryb;

    /// <summary>Zaciemnienie ekranu podczas schodzenia, 0..1.</summary>
    public float Ciemnosc { get; private set; }
    public bool Trwa => etap != Etap.Brak;
    public int Ile => ileWlazow;
    public Vector3 Gora(int i) => s[i].gora;
    public Vector3 Drabina(int i) => s[i].drabina;
    /// <summary>Studzienki, do których prowadzą tunele z tej studzienki.</summary>
    public IEnumerable<int> Sasiedzi(int i) { foreach (int h in s[i].tunele) yield return Dalej(i, h); }
    int Dalej(int skad, int hala) => s[hala].tunele[0] == skad ? s[hala].tunele[1] : s[hala].tunele[0];
    /// <summary>Gracz przeszedł przez właz: numer i czy w dół.</summary>
    public event System.Action<int, bool> Zmiana;
    /// <summary>Sieć dróg pod ziemią, dla policjantów.</summary>
    public Nawigacja Siec { get; private set; }
    /// <summary>Wysokość dna kanału w tym miejscu.</summary>
    public float Dno(Vector3 p) => dno[Siec.Najblizszy(p)];
    /// <summary>Miejsca na znaleziska: na chodnikach tuneli i w halach.</summary>
    public readonly List<Vector3> Skrytki = new List<Vector3>();
    /// <summary>Środki hal.</summary>
    public readonly List<Vector3> Hale = new List<Vector3>();
    readonly List<float> dno = new List<float>();
    public string Nazwa(int i) => s[i].nazwa;

    void Start() { Zbuduj(); Pokaz(false); }

    /// <summary>Budowa przy pierwszym użyciu, bo bazy potrzebują podziemi już na starcie.</summary>
    public void Zbuduj()
    {
        if (podziemia) return; var d = DaneZycia.Wczytaj(json); ileWlazow = d.wlazy.Length / 2; s = new Studnia[ileWlazow + d.tunele.Length / 2]; podziemia = new GameObject("Kanal").transform; podziemia.SetParent(transform);
        for (int i = 0; i < ileWlazow; i++)
        {
            var g = DaneZycia.NaZiemi(d.wlazy, i); s[i] = new Studnia { gora = g, dol = new Vector3(g.x, Otoczenie.Dane.Teren(g.x, g.z) - Glebokosc, g.z), nazwa = d.nazwyWlazow[i] };
            Vector3 n = Physics.Raycast(g + Vector3.up, Vector3.down, out var h, 2, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) ? h.normal : Vector3.up; var q = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, i * 57, 0);
            Obiekt("Obrecz", obrecz, material, g + n * .004f, q); s[i].wlaz = Obiekt("Wlaz", wlaz, material, g + n * .006f, q).transform; s[i].dziura = Obiekt("Dziura", dziura, material, g + n * .012f, q); s[i].dziura.SetActive(false);
        }
        var los = new System.Random(8); var drogi = new List<Droga>();
        for (int i = 0; i < d.tunele.Length / 2; i++)
        {
            // Hala w połowie drogi, lekko z boku od prostej
            int a = d.tunele[2 * i], b = d.tunele[2 * i + 1], h = ileWlazow + i; Vector3 os = s[b].dol - s[a].dol, bok = Vector3.Cross(Vector3.up, os).normalized;
            s[h] = new Studnia { r = 5.5f, strop = 4.4f, hala = true, dol = (s[a].dol + s[b].dol) / 2 + bok * (8 * (float)los.NextDouble() - 4), nazwa = "Hala " + (i + 1) }; s[h].gora = s[h].dol + Vector3.up * Glebokosc; Hale.Add(s[h].dol);
            foreach (int w in new[] { a, b }) { s[w].tunele.Add(h); s[h].tunele.Add(w); drogi.Add(Wytycz(w, h, drogi, los)); }
        }
        float start = Time.realtimeSinceStartup; foreach (var x in drogi) Tunel(x); WczytajLampy(); for (int i = 0; i < s.Length; i++) Komora(i); Polacz(drogi, los); Debug.Log($"[KANAL] siatki w {Time.realtimeSinceStartup - start:0.00} s");
    }

    // ------------------------------------------------------------ kręte drogi

    /// <summary>Oś tunelu między dwiema komorami, z gładkimi zakrętami.</summary>
    class Droga
    {
        public int a, b; public float dl; readonly List<Vector3> p; readonly List<float> odc = new List<float>();
        public Droga(int a, int b, List<Vector3> p) { this.a = a; this.b = b; this.p = p; for (int i = 0; i < p.Count; i++) { if (i > 0) dl += Plasko(p[i] - p[i - 1]).magnitude; odc.Add(dl); } }
        public Vector3 Punkt(float q) { int i = odc.BinarySearch(q); if (i < 0) i = ~i; i = Mathf.Clamp(i, 1, p.Count - 1); return Vector3.Lerp(p[i - 1], p[i], (q - odc[i - 1]) / Mathf.Max(1e-4f, odc[i] - odc[i - 1])); }
        public Vector3 Kierunek(float q) => Plasko(Punkt(Mathf.Min(dl, q + .5f)) - Punkt(Mathf.Max(0, q - .5f))).normalized;
    }
    static Vector3 Plasko(Vector3 v) { v.y = 0; return v; }

    /// <summary>Losuje zakręty tak, żeby tunel nie wpadł na inny.</summary>
    Droga Wytycz(int a, int b, List<Droga> gotowe, System.Random los)
    {
        Droga naj = null; float ocena = -1; Vector3 pa = s[a].dol, os = Plasko(s[b].dol - pa); float l = os.magnitude; os /= l; Vector3 bok = Vector3.Cross(Vector3.up, os); float od = 2 * s[a].r + 2, doo = l - 2 * s[b].r - 2;
        for (int proba = 0; proba < 12 && ocena < 4.5f; proba++)
        {
            var p = new List<Vector3> { pa, pa + os * od }; int n = Mathf.Max(2, Mathf.RoundToInt((doo - od) / 13)); float zn = los.Next(2) * 2 - 1;
            for (int i = 1; i <= n; i++) { float u = Mathf.Lerp(od, doo, i / (n + 1f)), w = Mathf.Min((8 - proba * .4f) * (.6f + .4f * (float)los.NextDouble()), .33f * Mathf.Min(u, l - u)); p.Add(pa + os * u + bok * (w * zn)); zn = -zn; }
            p.Add(pa + os * doo); p.Add(pa + os * l);
            // Ścinanie rogów zamienia łamaną w łuki; początek i koniec zostają proste
            for (int k = 0; k < 3; k++) { var g = new List<Vector3> { p[0] }; for (int i = 1; i < p.Count; i++) { g.Add(Vector3.Lerp(p[i - 1], p[i], .25f)); g.Add(Vector3.Lerp(p[i - 1], p[i], .75f)); } g.Add(p[p.Count - 1]); p = g; }
            float ra = s[a].r, rb = s[b].r, q = 0, dl = 0; for (int i = 1; i < p.Count; i++) dl += Plasko(p[i] - p[i - 1]).magnitude;
            for (int i = 0; i < p.Count; i++) { if (i > 0) q += Plasko(p[i] - p[i - 1]).magnitude; var v = p[i]; v.y = Mathf.Lerp(pa.y, s[b].dol.y, Mathf.Clamp01((q - ra) / (dl - ra - rb))); p[i] = v; }
            var x = new Droga(a, b, p); float odstep = 99;
            foreach (var g in gotowe) if (Plasko(x.Punkt(dl / 2) - g.Punkt(g.dl / 2)).magnitude < (dl + g.dl) / 2 + 20) for (float e = 12; e < dl - 6; e += 2) { Vector3 t = x.Punkt(e); for (float f = 12; f < g.dl - 6; f += 2) odstep = Mathf.Min(odstep, Plasko(t - g.Punkt(f)).magnitude); }
            if (odstep > ocena) { ocena = odstep; naj = x; }
        }
        if (ocena < 3.2f) Debug.LogWarning($"[KANAL] tunel {a}-{b} za blisko innego: {ocena:0.0} m"); gotoweOdstepy = Mathf.Min(gotoweOdstepy, ocena); return naj;
    }
    float gotoweOdstepy = 99;

    /// <summary>Punkty sieci dla policji i miejsca na znaleziska.</summary>
    void Polacz(List<Droga> drogi, System.Random los)
    {
        var w = new List<float>(); var k = new List<int>(); int Wezel(Vector3 p) { w.Add(p.x); w.Add(p.z); dno.Add(p.y); return dno.Count - 1; } for (int i = 0; i < s.Length; i++) Wezel(s[i].dol);
        foreach (var x in drogi)
        {
            int poprz = x.a, n = Mathf.CeilToInt(x.dl / 2.5f); for (int i = 1; i < n; i++) { int t = Wezel(x.Punkt(x.dl * i / n)); k.Add(poprz); k.Add(t); poprz = t; } k.Add(poprz); k.Add(x.b);
            for (float q = s[x.a].r + 6; q < x.dl - s[x.b].r - 2; q += 13 + 6 * (float)los.NextDouble()) Skrytki.Add(x.Punkt(q) + Vector3.Cross(Vector3.up, x.Kierunek(q)) * (los.Next(2) * 1.7f - .85f));
        }
        foreach (var x in s) if (x.hala) { float a0 = 6.28f * (float)los.NextDouble(); for (int i = 0; i < 2; i++) Skrytki.Add(x.dol + new Vector3(Mathf.Sin(a0 + i * 2.4f), 0, Mathf.Cos(a0 + i * 2.4f)) * 3.9f); }
        Siec = new Nawigacja(new DaneZycia.Siec { w = w.ToArray(), k = k.ToArray() }); Debug.Log($"[KANAL] studzienek {ileWlazow}, hal {s.Length - ileWlazow}, punktów {dno.Count}, najmniejszy odstęp tuneli {gotoweOdstepy:0.0} m");
    }

    GameObject Obiekt(string n, Mesh m, Material mt, Vector3 p, Quaternion q)
    {
        var g = new GameObject(n); g.transform.SetParent(transform); g.transform.SetPositionAndRotation(p, q); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mt; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
    }

    // ------------------------------------------------------------ siatki

    class Siatka
    {
        public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<Color> k = new List<Color>(); public readonly List<int> t = new List<int>();
        public int Dodaj(Vector3 p, Vector2 u, float swiatlo, float rodzaj) { v.Add(p); uv.Add(u); var c = new Color(1, .84f, .58f) * Mathf.Min(1, swiatlo); c.a = rodzaj; k.Add(c); return v.Count - 1; }
        /// <summary>Czworokąt widoczny od strony, w którą patrzy normalna.</summary>
        public void Pole(int a, int b, int c, int d, Vector3 doSrodka)
        {
            Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]); if (n.sqrMagnitude < 1e-9f) n = Vector3.Cross(v[c] - v[a], v[d] - v[a]);
            if (Vector3.Dot(n, doSrodka) > 0) t.AddRange(new[] { a, b, c, a, c, d }); else t.AddRange(new[] { a, c, b, a, d, c });
        }
    }

    Mesh Zbuduj(string n, Siatka x, bool kolizja)
    {
        var m = new Mesh { name = n, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(x.v); m.SetUVs(0, x.uv); m.SetColors(x.k); m.SetTriangles(x.t, 0); m.RecalculateBounds();
        var g = Obiekt(n, m, kanal, Vector3.zero, Quaternion.identity); g.transform.SetParent(podziemia); if (kolizja) g.AddComponent<MeshCollider>().sharedMesh = m; return m;
    }

    /// <summary>Przekrój tunelu: chodniki po bokach, rynna z wodą pośrodku, ceglane łukowe sklepienie.</summary>
    static readonly Vector2[] Profil = Przekroj(); const int OdSciany = 6;
    static Vector2[] Przekroj()
    {
        var p = new List<Vector2> { new Vector2(-Pol, 0), new Vector2(-.5f, 0), new Vector2(-.42f, -.15f), new Vector2(.42f, -.15f), new Vector2(.5f, 0), new Vector2(Pol, 0), new Vector2(Pol, 0), new Vector2(Pol, .75f) };
        for (int i = 0; i <= 18; i++) { float a = Mathf.PI * i / 18; p.Add(new Vector2(Mathf.Cos(a) * Pol, Sciana + Mathf.Sin(a) * Pol)); }
        p.Add(new Vector2(-Pol, .75f)); p.Add(new Vector2(-Pol, 0)); return p.ToArray();
    }

    /// <summary>Jasność od lamp wiszących co 14 metrów pod sklepieniem; w komorach jest jaśniej. Zdjęte lampy nie świecą.</summary>
    static float Lampy(float wzdluz, float dl, Vector2 p, int ile, bool[] wisi = null)
    {
        float j = .06f; for (int i = 0; i <= ile; i++) { if (wisi != null && !wisi[i]) continue; float d = new Vector2(wzdluz - dl * i / ile, 0).sqrMagnitude + (p - new Vector2(0, 2.5f)).sqrMagnitude; j += (i == 0 || i == ile ? 1.3f : .75f) / (1 + .30f * d); }
        return j;
    }

    void Tunel(Droga dr)
    {
        float dl = dr.dl, ra = s[dr.a].r, rb = s[dr.b].r; int ile = Mathf.Max(2, Mathf.RoundToInt(dl / 14)), kroki = Mathf.CeilToInt((dl - ra - rb) / 1.3f); var x = new Siatka(); var woda = new Siatka(); var o = new Oswietlenie { dl = dl, wisi = new bool[ile + 1] }; System.Array.Fill(o.wisi, true);
        float Miejsce(float x0, float u0, float zap) => Mathf.Lerp(Mathf.Sqrt(ra * ra - x0 * x0) - zap, dl - Mathf.Sqrt(rb * rb - x0 * x0) + zap, u0); Vector3 W(float q, float x0, float y) { var c = dr.Punkt(q); return c + Vector3.Cross(Vector3.up, dr.Kierunek(q)) * x0 + Vector3.up * y; } int n = Profil.Length; float obwod = 0; var u = new float[n]; for (int i = 1; i < n; i++) u[i] = obwod += Vector2.Distance(Profil[i - 1], Profil[i]);
        for (int j = 0; j <= kroki; j++)
        {
            for (int i = 0; i < n; i++)
            {
                // Końce tunelu leżą na walcu komory, z małą zakładką, żeby nie było szpar
                float q = Miejsce(Profil[i].x, j / (float)kroki, .03f); Vector3 p = W(q, Profil[i].x, Profil[i].y);
                bool sc = i >= OdSciany; x.Dodaj(p, sc ? new Vector2(q, u[i] - u[OdSciany]) : new Vector2(Profil[i].x, q), Lampy(q, dl, Profil[i], ile), sc ? 0 : .5f); o.sciany.Add(new Vector3(q, Profil[i].x, Profil[i].y));
                if (j == 0 || i == 0 || i == OdSciany) continue; int k = j * n + i; Vector3 srodek = W(q, 0, 1.3f); x.Pole(k - n - 1, k - n, k, k - 1, srodek - p);
            }
            foreach (int zn in new[] { -1, 1 }) { float q = Miejsce(.45f, j / (float)kroki, 0); Vector3 p = W(q, .46f * zn, -.06f); woda.Dodaj(p, new Vector2(.46f * zn, q), Lampy(q, dl, new Vector2(0, 0), ile), 1); o.woda.Add(new Vector3(q, 0, 0)); }
            if (j > 0) { int k = j * 2; woda.Pole(k - 2, k - 1, k + 1, k, Vector3.up); }
        }
        o.tunel = Zbuduj("Tunel", x, true); o.rynna = Zbuduj("Woda", woda, false);
        // Lampy: jasne kostki pod sklepieniem, każda osobno, bo można ją zdjąć
        for (int i = 1; i < ile; i++) { float q = dl * i / ile; Vector3 os = dr.Kierunek(q); var l = new Siatka(); Kostka(l, W(q, 0, Sciana + Pol - .09f), os * .28f, Vector3.Cross(Vector3.up, os) * .08f, Vector3.up * .05f, 3); Zbuduj("Lampa", l, false); oprawy.Add(new Oprawa { p = W(q, 0, 0), nr = i, o = o, g = podziemia.GetChild(podziemia.childCount - 1).gameObject }); }
    }

    // ------------------------------------------------------------ zdejmowanie lamp

    class Oswietlenie { public float dl; public bool[] wisi; public Mesh tunel, rynna; public readonly List<Vector3> sciany = new List<Vector3>(), woda = new List<Vector3>(); }
    class Oprawa { public Vector3 p; public int nr; public Oswietlenie o; public GameObject g; public bool Wisi => o.wisi[nr]; }
    readonly List<Oprawa> oprawy = new List<Oprawa>();
    public int IleLamp => oprawy.Count;
    public int Zdjetych { get { int n = 0; foreach (var x in oprawy) if (!x.Wisi) n++; return n; } }
    public Vector3 PodLampa(int i) => oprawy[i].p;

    Oprawa Nad(Vector3 p) { if (!Wewnatrz) return null; Oprawa n = null; float d = Siega * Siega; foreach (var x in oprawy) if ((x.p - p).sqrMagnitude < d) { d = (x.p - p).sqrMagnitude; n = x; } return n; }

    public string PodpowiedzLampy(Vector3 p, bool mamLampke) { var x = Nad(p); return x == null ? "" : x.Wisi ? "E: zdejmij lampę" : mamLampke ? "E: powieś lampę" : ""; }

    /// <summary>Zdejmuje lampę nad graczem albo wiesza ją z powrotem. Zwraca zmianę liczby lampek w plecaku.</summary>
    public int Lampa(Vector3 p, bool mamLampke)
    {
        var x = Nad(p); if (x == null || !x.Wisi && !mamLampke) return 0; Powies(x, !x.Wisi); var zdjete = new List<string>(); for (int i = 0; i < oprawy.Count; i++) if (!oprawy[i].Wisi) zdjete.Add(i.ToString());
        if (gra.Zapisuje) PlayerPrefs.SetString("lampy", string.Join(",", zdjete)); return x.Wisi ? -1 : 1;
    }

    /// <summary>Bez lampy ten kawałek tunelu naprawdę gaśnie: kolory wierzchołków liczone są od nowa.</summary>
    static void Powies(Oprawa x, bool tak)
    {
        var o = x.o; o.wisi[x.nr] = tak; x.g.SetActive(tak);
        foreach (var (m, w) in new[] { (o.tunel, o.sciany), (o.rynna, o.woda) }) { var k = m.colors; for (int i = 0; i < k.Length; i++) { float a = k[i].a; k[i] = new Color(1, .84f, .58f) * Mathf.Min(1, Lampy(w[i].x, o.dl, new Vector2(w[i].y, w[i].z), o.wisi.Length - 1, o.wisi)); k[i].a = a; } m.colors = k; }
    }

    void WczytajLampy() { if (gra.Zapisuje) foreach (var n in PlayerPrefs.GetString("lampy", "").Split(',')) if (int.TryParse(n, out int i) && i >= 0 && i < oprawy.Count) Powies(oprawy[i], false); }

    static void Kostka(Siatka x, Vector3 c, Vector3 a, Vector3 b, Vector3 h, float jasnosc)
    {
        foreach (var (n, p, r) in new[] { (a, b, h), (-a, b, h), (b, a, h), (-b, a, h), (h, a, b), (-h, a, b) })
        {
            int i = x.v.Count; foreach (var q in new[] { -p - r, p - r, p + r, -p + r }) { x.v.Add(c + n + q); x.uv.Add(Vector2.zero); x.k.Add(new Color(1, .9f, .7f, .5f) * jasnosc); } for (int j = i; j < i + 4; j++) { var k = x.k[j]; k.a = .5f; x.k[j] = k; }
            x.Pole(i, i + 1, i + 2, i + 3, n);
        }
    }

    /// <summary>Okrągła komora pod studzienką albo hala: wyloty tuneli, drabinka w wolnym miejscu ściany i tabliczki z kierunkami.</summary>
    void Komora(int nr)
    {
        var st = s[nr]; var x = new Siatka(); const int N = 120; float R = st.r, Strop = st.strop; int kregi = st.hala ? 6 : 3; var katy = new List<float>(); foreach (int j in st.tunele) { Vector3 k = s[j].dol - st.dol; katy.Add(Mathf.Atan2(k.x, k.z)); }
        float Wylot(float a) { foreach (float k in katy) { float r = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, k * Mathf.Rad2Deg)) * Mathf.Deg2Rad; float b = r < 1.5f ? R * Mathf.Sin(r) : 99; if (b < Pol) return Sciana + Mathf.Sqrt(Pol * Pol - b * b); } return 0; }
        float Jasno(Vector3 p) => st.hala ? .16f + 1.5f / (1 + .07f * (p - Vector3.up * 3.6f).sqrMagnitude) : .12f + 1.5f / (1 + .22f * (p - Vector3.up * 3).sqrMagnitude);
        Vector3 Na(float a, float r, float y) => new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
        // Ściana: nad wylotami zaczyna się od łuku
        var granice = new List<float>(); for (int i = 0; i <= N; i++) granice.Add(2 * Mathf.PI * i / N); float pol = Mathf.Asin(Pol / R); foreach (float k in katy) foreach (int zn in new[] { -1, 1 }) foreach (float e in new[] { -.0005f, .0005f }) granice.Add(Mathf.Repeat(k + zn * pol + e, 2 * Mathf.PI)); granice.Sort();
        for (int i = 1; i < granice.Count; i++)
        {
            float a = granice[i - 1], b = granice[i]; if (b - a < 1e-5f) continue; Vector3 sr = -Na((a + b) / 2, 1, 0);
            for (int j = 0; j < 4; j++)
            {
                float ya = Wylot(a), yb = Wylot(b); Vector3 P(float k, float y0, float f) => Na(k, R, Mathf.Lerp(y0, Strop, f)); Vector3 p1 = P(a, ya, j / 4f), p2 = P(b, yb, j / 4f), p3 = P(b, yb, (j + 1) / 4f), p4 = P(a, ya, (j + 1) / 4f); int i0 = x.v.Count;
                foreach (var (p, k) in new[] { (p1, a), (p2, b), (p3, b), (p4, a) }) x.Dodaj(st.dol + p, new Vector2(k * R, p.y), Jasno(p), 0); x.Pole(i0, i0 + 1, i0 + 2, i0 + 3, sr);
            }
            // Próg przy rynnie, podłoga i strop
            int f0 = x.v.Count; foreach (var (k, y) in new[] { (a, 0f), (b, 0f), (b, -.2f), (a, -.2f) }) x.Dodaj(st.dol + Na(k, R, y), new Vector2(k * R, y), Jasno(Na(k, R, 0)), .5f); x.Pole(f0, f0 + 1, f0 + 2, f0 + 3, -sr);
            for (int j = 0; j < kregi; j++) foreach (float y in new[] { 0, Strop }) { float r1 = R * j / kregi, r2 = R * (j + 1) / kregi; int i1 = x.v.Count; foreach (var p in new[] { Na(a, r1, y), Na(a, r2, y), Na(b, r2, y), Na(b, r1, y) }) x.Dodaj(st.dol + p, new Vector2(p.x, p.z), Jasno(p), .5f); x.Pole(i1, i1 + 1, i1 + 2, i1 + 3, y > 0 ? Vector3.down : Vector3.up); }
        }
        Zbuduj("Komora", x, true);
        for (int i = 0; i < katy.Count; i++) { var o = s[st.hala ? st.tunele[i] : Dalej(nr, st.tunele[i])]; Tabliczka(st.dol + Na(katy[i], R - .2f, 3.14f), katy[i], $"{o.nazwa}  {(o.gora - st.gora).magnitude:0} m"); }
        if (st.hala)
        {
            var hl = new Siatka(); foreach (var (hx, hz) in new[] { (-1.6f, -1.6f), (1.6f, -1.6f), (1.6f, 1.6f), (-1.6f, 1.6f) }) Kostka(hl, st.dol + new Vector3(hx, Strop - .07f, hz), Vector3.right * .35f, Vector3.forward * .1f, Vector3.up * .05f, 3); Zbuduj("Lampy", hl, false); return;
        }
        // Drabinka tam, gdzie najdalej do wylotów; nad nią widać światło dnia
        float naj = -1; for (int i = 0; i < 72; i++) { float a = 2 * Mathf.PI * i / 72, m = 9; foreach (float k in katy) m = Mathf.Min(m, Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, k * Mathf.Rad2Deg))*Mathf.Deg2Rad); if (m > naj) { naj = m; st.katDrabiny = a; } }
        float kd = st.katDrabiny; st.drabina = st.dol + Na(kd, R - .62f, 0); var qd = Quaternion.Euler(0, kd * Mathf.Rad2Deg, 0); for (int i = 0; i < 11; i++) Obiekt("Szczebel", szczebel, material, st.dol + Na(kd, R - .14f, .25f + i * .31f), qd).transform.SetParent(podziemia);
        var l = new Siatka(); Vector3 c = st.dol + Na(kd, R - .62f, Strop - .01f); int s0 = l.v.Count; for (int i = 0; i < 24; i++) { float a = i * Mathf.PI / 12; l.v.Add(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .36f); l.uv.Add(Vector2.zero); l.k.Add(new Color(2.6f, 3.1f, 3.6f, .5f)); if (i > 1) l.Pole(s0, s0 + i - 1, s0 + i, s0 + i, Vector3.down); }
        Kostka(l, st.dol + Vector3.up * (Strop - .06f), Vector3.right * .2f, Vector3.forward * .2f, Vector3.up * .05f, 3); Zbuduj("Swiatlo", l, false);
        Tabliczka(st.dol + Na(kd + .42f, R - .2f, 2.2f), kd + .42f, "Wyjście: " + st.nazwa);
    }

    Font czcionka; Material tekst;
    void Tabliczka(Vector3 p, float kat, string co)
    {
        if (!czcionka) { czcionka = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); tekst = new Material(napisy) { mainTexture = czcionka.material.mainTexture }; }
        // Przód tabliczki patrzy do środka komory
        var g = new GameObject("Tabliczka"); g.transform.SetParent(podziemia); g.transform.SetPositionAndRotation(p, Quaternion.Euler(0, kat * Mathf.Rad2Deg, 0)); var x = new Siatka(); Kostka(x, p, g.transform.right * .92f, Vector3.up * .15f, g.transform.forward * .012f, .22f); Zbuduj("Plyta", x, false);
        g.transform.position -= g.transform.forward * .016f; Napisy.Tekst(g.transform, co, czcionka, tekst, Color.white, 1.7f, .17f, 0);
    }

    // ------------------------------------------------------------ schodzenie i wychodzenie

    /// <summary>Numer studzienki w zasięgu ręki albo -1. Na dole liczy się drabinka.</summary>
    public int Obok(Vector3 p)
    {
        for (int i = 0; i < ileWlazow; i++) if (((Wewnatrz ? s[i].drabina : s[i].gora) - p).sqrMagnitude < Siega * Siega) return i;
        return -1;
    }
    public float DoNajblizszej(Vector3 p, out Vector3 gdzie) { float n = float.MaxValue; gdzie = p; for (int i = 0; i < ileWlazow; i++) { float d = (s[i].gora - p).magnitude; if (d < n) { n = d; gdzie = s[i].gora; } } return n; }
    /// <summary>Numer studzienki, której drabinka jest najbliżej.</summary>
    public int NajblizszaDrabina(Vector3 p) { int naj = 0; for (int i = 1; i < ileWlazow; i++) if ((s[i].drabina - p).sqrMagnitude < (s[naj].drabina - p).sqrMagnitude) naj = i; return naj; }
    /// <summary>Ktoś inny niż gracz otwiera właz na chwilę.</summary>
    public void Otworz(int i) { if (s[i].otwarte > 0) return; s[i].otwarte = 2; Dzwiek.Graj("wlaz", Wewnatrz ? s[i].drabina + Vector3.up * 3 : s[i].gora, .8f); }

    public void Uzyj(int i)
    {
        ktora = i; t = 0; skad = pieszy.transform.position; etap = Wewnatrz ? Etap.Wspina : Etap.Otwiera; if (!Wewnatrz) Dzwiek.Graj("wlaz", s[i].gora, .9f);
    }

    /// <summary>Przy przeniesieniu gracza w inne miejsce.</summary>
    public void Przerwij() { if (ileWlazow == 0) return; etap = Etap.Brak; Ciemnosc = 0; if (Wewnatrz) Przejdz(false); for (int i = 0; i < ileWlazow; i++) Uchyl(s[i], 0); }

    void Uchyl(Studnia x, float ile)
    {
        x.dziura.SetActive(ile > .02f); var q = x.wlaz.rotation; x.wlaz.position = x.gora + Vector3.up * (.006f + .05f * Mathf.Sin(Mathf.Min(1, ile * 1.4f) * Mathf.PI * .8f)) + Vector3.ProjectOnPlane(q * Vector3.right, Vector3.up).normalized * (.80f * ile);
    }

    /// <summary>Światło otoczenia pod ziemią bez latarki.</summary>
    public static readonly Color Polmrok = new Color(.15f, .13f, .10f);

    /// <summary>Z góry podziemi nie widać, a karta i tak dostawała setki ich części w każdej klatce.</summary>
    void Pokaz(bool tak) { foreach (var r in podziemia.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !tak; }

    void Przejdz(bool dol)
    {
        if (dol == Wewnatrz) return; Wewnatrz = dol; Pokaz(dol);
        if (dol) { tryb = RenderSettings.ambientMode; niebo = RenderSettings.ambientSkyColor; rownik = RenderSettings.ambientEquatorColor; ziemia = RenderSettings.ambientGroundColor; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = Polmrok; }
        else { RenderSettings.ambientMode = tryb; RenderSettings.ambientSkyColor = niebo; RenderSettings.ambientEquatorColor = rownik; RenderSettings.ambientGroundColor = ziemia; Camera.main.farClipPlane = Jakosc.Teraz.dal; }
        slonce.enabled = !dol; Camera.main.clearFlags = dol ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox; Camera.main.backgroundColor = Color.black;
    }
    void OnDestroy() => Wewnatrz = false;

    /// <summary>Prowadzi gracza przez właz; wywoływane przez Pieszy zamiast zwykłego kroku.</summary>
    public void Krok(float dt, ref Chod ch)
    {
        t += dt; var x = s[ktora]; var tr = pieszy.transform; ch.predkosc = 0; ch.wLocie = false; ch.akcja = Akcja.Brak;
        switch (etap)
        {
            case Etap.Otwiera:
                Uchyl(x, Mathf.SmoothStep(0, 1, t / .7f)); if (t > .45f) { float u = Mathf.Clamp01((t - .45f) / .5f); tr.position = Vector3.Lerp(skad, x.gora, u); ch.predkosc = 1.5f; }
                if (t > .95f) { etap = Etap.Schodzi; t = 0; } break;
            case Etap.Schodzi:
                ch.akcja = Akcja.Wspinanie; ch.postep = .6f - t * .3f; tr.position = x.gora + Vector3.down * (1.75f * Mathf.Min(1, t / 1.1f)); Ciemnosc = Mathf.Clamp01((t - .7f) / .4f);
                if (t > 1.2f) { Uchyl(x, 0); Przejdz(true); Zmiana?.Invoke(ktora, true); tr.SetPositionAndRotation(Vector3.Lerp(x.dol, x.drabina, .45f) + Vector3.up * .05f, Quaternion.Euler(0, x.katDrabiny * Mathf.Rad2Deg + 180, 0)); kamera.Przeskocz(); etap = Etap.NaDole; t = 0; Debug.Log($"[KANAL] zejście {ktora} {x.nazwa}"); } break;
            case Etap.NaDole: case Etap.Odchodzi:
                Ciemnosc = 1 - Mathf.Clamp01(t / .5f); if (etap == Etap.Odchodzi) { Uchyl(x, 1 - Mathf.SmoothStep(0, 1, t / .6f)); float u = Mathf.Clamp01(t / .6f); tr.position = DaneZycia.NaZiemi(x.gora + tr.forward * (.85f * u)); ch.predkosc = u < 1 ? 1.5f : 0; }
                if (t > .65f) { etap = Etap.Brak; Ciemnosc = 0; } break;
            case Etap.Wspina:
                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.Euler(0, x.katDrabiny * Mathf.Rad2Deg, 0), 1 - Mathf.Exp(-10 * dt)); ch.akcja = Akcja.Wspinanie; ch.postep = Mathf.Repeat(t * .4f, .6f);
                tr.position = Vector3.Lerp(skad, x.drabina, Mathf.Clamp01(t / .3f)) + Vector3.up * (1.5f * Mathf.Clamp01((t - .2f) / 1.3f)); Ciemnosc = Mathf.Clamp01((t - 1) / .45f);
                if (t > 1.5f) { Przejdz(false); Zmiana?.Invoke(ktora, false); tr.SetPositionAndRotation(x.gora + Vector3.down * 1.75f, WolnaStrona(x)); kamera.Przeskocz(); etap = Etap.Wychodzi; t = 0; Dzwiek.Graj("wlaz", x.gora, .9f); Debug.Log($"[KANAL] wyjście {ktora} {x.nazwa}"); } break;
            case Etap.Wychodzi:
                Uchyl(x, 1); Ciemnosc = 1 - Mathf.Clamp01(t / .5f); ch.akcja = Akcja.Wspinanie; ch.postep = .3f + t * .3f; tr.position = x.gora + Vector3.down * (1.75f * (1 - Mathf.Min(1, t / 1.1f)));
                if (t > 1.1f) { etap = Etap.Odchodzi; t = .0f; } break;
        }
        if (etap == Etap.Odchodzi) Ciemnosc = 0;
    }

    /// <summary>Kierunek wyjścia, w którym nic nie stoi.</summary>
    static Quaternion WolnaStrona(Studnia x)
    {
        for (int i = 0; i < 12; i++) { var q = Quaternion.Euler(0, i * 30, 0); if (!Physics.CheckCapsule(x.gora + q * Vector3.forward * .9f + Vector3.up * .55f, x.gora + q * Vector3.forward * .9f + Vector3.up * 1.3f, .3f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) return q; }
        return Quaternion.identity;
    }

    void LateUpdate()
    {
        for (int i = 0; i < ileWlazow; i++) if (s[i].otwarte > 0 && !(Trwa && ktora == i)) { s[i].otwarte -= Time.deltaTime; Uchyl(s[i], Mathf.SmoothStep(0, 1, Mathf.Min(1, Mathf.Min(s[i].otwarte, 2 - s[i].otwarte) * 2.5f))); }
        if (!Wewnatrz) return; if (!pieszy.Aktywny) { Przerwij(); return; }
        Camera.main.farClipPlane = 90; if ((kapie -= Time.deltaTime) > 0) return; kapie = Random.Range(.5f, 2.6f);
        Dzwiek.Graj("kapniecie", pieszy.transform.position + new Vector3(Random.Range(-7f, 7), 0, Random.Range(-7f, 7)), Random.Range(.2f, .6f), Random.Range(.8f, 1.25f));
    }
}
