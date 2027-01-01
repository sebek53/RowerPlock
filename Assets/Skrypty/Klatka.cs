using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Klatki schodowe w blokach. Gracz wchodzi drzwiami, idzie schodami albo jedzie windą, a na górze wychodzi przez właz na dach.
/// Wnętrze stoi dokładnie tam, gdzie prawdziwa klatka, i powstaje przy pierwszym wejściu. W jednej chwili istnieje tylko jedno.
/// Układ: x w prawo, y w górę, z od drzwi w głąb budynku.
/// </summary>
[DefaultExecutionOrder(119)]
public class Klatka : MonoBehaviour
{
    public enum Strefa { Dwor, Schody, Dach }
    public Pieszy pieszy; public Kamera kamera; public Gra gra; public Material material; public Shader napisy;
    /// <summary>Gdzie jest gracz.</summary>
    public static Strefa Gdzie { get; private set; }
    /// <summary>Gracz przeszedł: skąd i dokąd.</summary>
    public event System.Action<Strefa, Strefa> Zmiana;
    /// <summary>Przed zmianą bloku: w starym nikogo nie wolno zostawić.</summary>
    public event System.Action Zamykana;
    public float Ciemnosc { get; private set; }
    public bool Trwa => etap > 0;

    class Wejscie { public Vector3 p; public Quaternion q; public int pietra; public float dach; public bool Winda => pietra >= 9; }
    const float X = 1.35f, F = 1.25f, B = 3.95f, D = 5.6f, H = 2.8f, Pol = 1.4f, P = .88f, Plyta = .16f, Szpara = .05f, Gora = 2.7f, DoWlazu = 5;
    static readonly Color[] Lamperie = { new Color(.25f, .38f, .28f), new Color(.24f, .34f, .46f), new Color(.50f, .40f, .24f), new Color(.42f, .20f, .18f), new Color(.34f, .38f, .40f), new Color(.45f, .44f, .20f) };
    readonly List<Wejscie> wejscia = new List<Wejscie>(); readonly Dictionary<(int, bool), GameObject> wnetrza = new Dictionary<(int, bool), GameObject>();
    Wejscie w; GameObject wnetrze; int etap; float t, sprzatanie; Strefa dokad; Vector3 cel; float katCelu;

    public int Ile => wejscia.Count;
    static float L(int k) => P + k * H;
    static float M(int k) => P + k * H + Pol;
    int Gorne => w.pietra - 1;
    Vector3 Sw(Vector3 l) => w.p + w.q * l;
    Vector3 Lok(Vector3 s) => Quaternion.Inverse(w.q) * (s - w.p);

    void Start()
    {
        float[] d = Otoczenie.Dane.klatki; Gdzie = Strefa.Dwor; if (d == null) return;
        for (int i = 0; i + 6 < d.Length; i += 7) if (d[i + 5] > 1.5f) wejscia.Add(new Wejscie { p = new Vector3(d[i], d[i + 1], d[i + 2]), q = Quaternion.LookRotation(new Vector3(-d[i + 3], 0, -d[i + 4])), pietra = (int)d[i + 5], dach = d[i + 6] });
    }
    void OnDestroy() => Gdzie = Strefa.Dwor;

    // ------------------------------------------------------------ przejścia

    public Vector3 PrzedDrzwiami => Sw(new Vector3(0, .03f, -1)); public Vector3 ZaDrzwiami => Sw(new Vector3(0, .05f, .7f)); public Vector3 Drabina => Sw(new Vector3(X - .45f, L(Gorne) + .05f, 4.8f));
    public Vector3 PrzedWinda => Sw(new Vector3(0, L(Gorne) + .05f, D - .7f));
    public Vector3 Bok => w.q * Vector3.right;
    Vector3 Wlaz => new Vector3(Sw(Vector3.forward * DoWlazu).x, w.dach, Sw(Vector3.forward * DoWlazu).z);
    /// <summary>Wolne miejsce na dachu obok włazu.</summary>
    public Vector3 PrzyWlazie
    {
        get
        {
            for (int i = 0; i < 8; i++) { Vector3 q = Wlaz + w.q * Quaternion.Euler(0, i * 45, 0) * Vector3.forward * 1.15f; if (Physics.Raycast(q + Vector3.up, Vector3.down, out var h, 1.6f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.point.y - w.dach) < .1f) return h.point + Vector3.up * .05f; }
            return Wlaz + Vector3.up * .5f;
        }
    }

    Wejscie Drzwi(Vector3 p) { foreach (var x in wejscia) { Vector3 d = p - (x.p + x.q * Vector3.back * .7f); if (Mathf.Abs(d.y) < 1.5f && d.x * d.x + d.z * d.z < 1.5f) return x; } return null; }
    bool PrzyWindzie(Vector3 l) => w.Winda && l.z > D - 1.1f && Mathf.Abs(l.x) < .7f;
    bool PrzyDrabinie(Vector3 l) => l.y > L(Gorne) - .4f && (l - new Vector3(X - .3f, l.y, 4.8f)).magnitude < .75f;
    static bool PrzyDrzwiach(Vector3 l) => l.y < .6f && l.z < 1.15f;
    int Pietro(Vector3 l) => Mathf.Clamp(Mathf.RoundToInt((l.y - P) / H), 0, Gorne);

    public string Podpowiedz(Vector3 p)
    {
        if (Gdzie == Strefa.Dwor) return Drzwi(p) != null ? "E: wejdź do klatki" : "";
        if (Gdzie == Strefa.Dach) return (p - Wlaz).sqrMagnitude < 3.2f ? "E: zejdź przez właz" : "";
        Vector3 l = Lok(p); return PrzyDrzwiach(l) ? "E: wyjdź z bloku" : PrzyDrabinie(l) ? "E: wejdź na dach" : PrzyWindzie(l) ? Pietro(l) * 2 < Gorne ? "E: winda na górę" : "E: winda na dół" : "";
    }

    /// <summary>Gracz naciska E. Zwraca true, gdy drzwi, winda albo właz zadziałały.</summary>
    public bool Uzyj(Vector3 p)
    {
        if (Gdzie == Strefa.Dwor) { var x = Drzwi(p); if (x == null) return false; Otworz(x); Przejdz(Strefa.Schody, ZaDrzwiami, 0, "drzwi"); return true; }
        if (Gdzie == Strefa.Dach) { if ((p - Wlaz).sqrMagnitude >= 3.2f) return false; Przejdz(Strefa.Schody, Drabina, -90, "wlaz"); return true; }
        Vector3 l = Lok(p);
        if (PrzyDrzwiach(l)) Przejdz(Strefa.Dwor, PrzedDrzwiami, 180, "drzwi"); else if (PrzyDrabinie(l)) Przejdz(Strefa.Dach, PrzyWlazie, 0, "wlaz");
        else if (PrzyWindzie(l)) { int k = Pietro(l) * 2 < Gorne ? Gorne : 0; Przejdz(Strefa.Schody, Sw(new Vector3(0, L(k) + .05f, D - .7f)), 180, "drzwi"); gra.Komunikat(k == 0 ? "Winda: parter" : $"Winda: {k} piętro", 2.5f); } else return false;
        return true;
    }

    void Przejdz(Strefa s, Vector3 p, float kat, string dzwiek) { etap = 1; t = 0; dokad = s; cel = p; katCelu = w.q.eulerAngles.y + kat; Dzwiek.Graj(dzwiek, pieszy.transform.position, .6f); }

    /// <summary>Ściemnienie, przeniesienie i rozjaśnienie; wywoływane przez Pieszy zamiast zwykłego kroku.</summary>
    public void Krok(float dt)
    {
        t += dt; if (etap == 2) { Ciemnosc = 1 - Mathf.Clamp01(t / .3f); if (t > .3f) { etap = 0; Ciemnosc = 0; } return; }
        Ciemnosc = Mathf.Clamp01(t / .25f); if (t < .3f) return; etap = 2; t = 0; var bylo = Gdzie; Gdzie = dokad;
        pieszy.transform.SetPositionAndRotation(cel, Quaternion.Euler(0, katCelu, 0)); Physics.SyncTransforms(); kamera.Przeskocz(); Zmiana?.Invoke(bylo, dokad); Debug.Log($"[KLATKA] {bylo} > {dokad}, blok {w.pietra} pięter");
    }

    /// <summary>Gracz zniknął z bloku w inny sposób, na przykład trafił do więzienia.</summary>
    public void Przerwij() { etap = 0; Ciemnosc = 0; if (Gdzie == Strefa.Dwor) return; var bylo = Gdzie; Gdzie = Strefa.Dwor; Zmiana?.Invoke(bylo, Strefa.Dwor); }

    void Otworz(Wejscie x)
    {
        if (w != x) Zamykana?.Invoke(); w = x; if (wnetrze) wnetrze.SetActive(false); var klucz = (x.pietra, x.Winda);
        if (!wnetrza.TryGetValue(klucz, out wnetrze)) wnetrza[klucz] = wnetrze = Zbuduj(x.pietra - 1, x.Winda);
        wnetrze.transform.SetPositionAndRotation(x.p, x.q); var b = new MaterialPropertyBlock(); b.SetColor("_Lamperia", Lamperie[wejscia.IndexOf(x) % Lamperie.Length]); wnetrze.GetComponent<MeshRenderer>().SetPropertyBlock(b); wnetrze.SetActive(true); Physics.SyncTransforms();
    }

    /// <summary>Czy ktoś poza graczem jeszcze potrzebuje wnętrza; ustawia policja.</summary>
    [System.NonSerialized] public bool zajeta;
    void Update() { if (!wnetrze || !wnetrze.activeSelf) return; sprzatanie = Gdzie == Strefa.Dwor && !zajeta && etap == 0 ? sprzatanie + Time.deltaTime : 0; if (sprzatanie > 1) wnetrze.SetActive(false); }

    // ------------------------------------------------------------ droga po schodach dla policjantów

    /// <summary>Punkty zakrętu na schodach, od drzwi do ostatniego piętra.</summary>
    Vector3 Zakret(int i) { if (i <= 0) return new Vector3(-.3f, 0, .7f); if (i == 1) return new Vector3(-.7f, 0, 1); if (i == 2) return new Vector3(-.7f, P, 4.4f); i -= 3; int k = i / 4; return (i % 4) switch { 0 => new Vector3(.7f, L(k), 4.4f), 1 => new Vector3(.7f, M(k), .7f), 2 => new Vector3(-.7f, M(k), .7f), _ => new Vector3(-.7f, L(k + 1), 4.4f) }; }
    int Zakretow => 4 + 4 * Gorne;

    float Postep(Vector3 l)
    {
        float naj = 0, blisko = float.MaxValue; for (int i = 0; i + 1 < Zakretow; i++)
        {
            Vector3 a = Zakret(i), k = Zakret(i + 1) - a; float u = Mathf.Clamp01(Vector3.Dot(l - a, k) / k.sqrMagnitude); Vector3 d = l - a - k * u; d.y *= 3; if (d.sqrMagnitude < blisko) { blisko = d.sqrMagnitude; naj = i + u; }
        }
        return naj;
    }

    /// <summary>Następny punkt w drodze po schodach z jednego miejsca do drugiego.</summary>
    public Vector3 Dalej(Vector3 skad, Vector3 dokad)
    {
        float a = Postep(Lok(skad)), b = Postep(Lok(dokad)); if (Mathf.Abs(a - b) < .3f) return dokad;
        if (b > a) { int i = Mathf.FloorToInt(a + .14f) + 1; return i >= b ? dokad : Sw(Zakret(i)); } else { int i = Mathf.CeilToInt(a - .14f) - 1; return i <= b ? dokad : Sw(Zakret(i)); }
    }

    /// <summary>Do testów: wejście do najbliższego bloku o podanej najmniejszej liczbie pięter.</summary>
    public Vector3 Najblizsza(Vector3 p, int pieter, out float kat, int najwyzej = 99) { Vector3 n = p; kat = 0; float d = float.MaxValue; foreach (var x in wejscia) if (x.pietra >= pieter && x.pietra <= najwyzej && (x.p - p).sqrMagnitude < d) { d = (x.p - p).sqrMagnitude; n = x.p + x.q * Vector3.back * .9f; kat = x.q.eulerAngles.y; } return n; }

    // ------------------------------------------------------------ budowa wnętrza

    readonly List<Vector3> v = new List<Vector3>(), kv = new List<Vector3>(), pv = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(), sila = new List<Vector2>(); readonly List<Color> kol = new List<Color>(); readonly List<int> tr = new List<int>(), kt = new List<int>(), pt = new List<int>();
    readonly List<Vector3> lampy = new List<Vector3>(), okna = new List<Vector3>(); Transform korzen;
    const float Sciana = 0, Lastryko = .25f, Gladkie = .5f, Swieci = 1;
    static readonly Color Biel = new Color(.62f, .60f, .55f), Szary = new Color(.40f, .39f, .37f), Ciemny = new Color(.10f, .10f, .11f), Metal = new Color(.44f, .46f, .48f);

    /// <summary>Jasność od lamp pod sufitami i okien na półpiętrach: siła i udział światła dziennego.</summary>
    Vector2 Swiatlo(Vector3 p)
    {
        float a = .30f, b = .06f; foreach (var l in lampy) { Vector3 d = p - l; a += .75f * Mathf.Clamp01(1.15f - Mathf.Abs(d.y) / 3.1f) / (1 + .42f * d.sqrMagnitude); }
        foreach (var o in okna) { Vector3 d = p - o; b += .62f * Mathf.Clamp01(1.2f - Mathf.Abs(d.y) / 2.4f) / (1 + .22f * d.sqrMagnitude); } return new Vector2(a + b, b / (a + b));
    }

    /// <summary>Płat między czterema rogami, podzielony na kratkę, widoczny od strony „przod”.</summary>
    void Plat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int nu, int nv, Color k, float rodzaj, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 przod, bool kolizja = false)
    {
        int s = v.Count; k.a = rodzaj; for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
        {
            float x = i / (float)nu, y = j / (float)nv; Vector3 p = Vector3.Lerp(Vector3.Lerp(a, b, x), Vector3.Lerp(d, c, x), y); v.Add(p); uv.Add(Vector2.Lerp(Vector2.Lerp(ua, ub, x), Vector2.Lerp(ud, uc, x), y)); sila.Add(Swiatlo(p + przod * .05f)); kol.Add(k);
        }
        bool prosto = Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), przod) > 0;
        for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int p = s + j * (nu + 1) + i, q = p + 1, r = q + nu + 1, z = r - 1; tr.AddRange(prosto ? new[] { p, q, r, p, r, z } : new[] { p, r, q, p, z, r }); }
        if (kolizja) Bryla(kv, kt, a, b, c, d, prosto);
    }
    static void Bryla(List<Vector3> w, List<int> i, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool prosto) { int s = w.Count; w.Add(a); w.Add(b); w.Add(c); w.Add(d); i.AddRange(prosto ? new[] { s, s + 1, s + 2, s, s + 2, s + 3 } : new[] { s, s + 2, s + 1, s, s + 3, s + 2 }); }

    void Skrzynka(Vector3 sr, Vector3 wym, Color k, float rodzaj = Gladkie, Quaternion? obrot = null)
    {
        var q = obrot ?? Quaternion.identity; Vector3 h = wym / 2;
        for (int o = 0; o < 3; o++) foreach (int zn in new[] { -1, 1 })
        {
            Vector3 n = Vector3.zero, a = Vector3.zero, b = Vector3.zero; n[o] = zn * h[o]; a[(o + 1) % 3] = h[(o + 1) % 3]; b[(o + 2) % 3] = h[(o + 2) % 3]; float cien = o == 1 ? zn > 0 ? 1.05f : .6f : o == 0 ? .86f : .95f; Color c = rodzaj == Swieci ? k : k * cien;
            Plat(sr + q * (n - a - b), sr + q * (n + a - b), sr + q * (n + a + b), sr + q * (n - a + b), 1, 1, c, rodzaj, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, q * n.normalized);
        }
    }

    /// <summary>Ściana boczna między dwiema liniami podłogi; wysokość w uv liczona od dolnej, żeby lamperia szła za schodami.</summary>
    void Bok_(float x, float z0, float z1, float d0, float d1, float g0, float g1, float podnies = 0)
        => Plat(new Vector3(x, d0, z0), new Vector3(x, d1, z1), new Vector3(x, g1, z1), new Vector3(x, g0, z0), Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / .55f)), 5, Biel, Sciana, new Vector2(z0, podnies), new Vector2(z1, podnies), new Vector2(z1, g1 - d1 + podnies), new Vector2(z0, g0 - d0 + podnies), Vector3.left * Mathf.Sign(x), true);
    void Poprzeczna(float z, float x0, float x1, float d, float g, float zn) => Plat(new Vector3(x0, d, z), new Vector3(x1, d, z), new Vector3(x1, g, z), new Vector3(x0, g, z), 5, 5, Biel, Sciana, new Vector2(x0, 0), new Vector2(x1, 0), new Vector2(x1, g - d), new Vector2(x0, g - d), Vector3.forward * zn, true);

    void Poziom(float y, float z0, float z1, bool podloga, float x0 = -X, float x1 = X) { Vector2 U(float a, float b) => new Vector2(a, b); Plat(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), 5, 4, podloga ? Szary : Biel, podloga ? Lastryko : Gladkie, U(x0, z0), U(x1, z0), U(x1, z1), U(x0, z1), podloga ? Vector3.up : Vector3.down, true); }

    /// <summary>Spocznik: posadzka, spód i krawędź od strony schodów.</summary>
    void Spocznik(float y, float z0, float z1) { Poziom(y, z0, z1, true); Poziom(y - Plyta, z0, z1, false); float k = z0 > 1 ? z0 : z1; Plat(new Vector3(-X, y - Plyta, k), new Vector3(X, y - Plyta, k), new Vector3(X, y, k), new Vector3(-X, y, k), 4, 1, Szary * .8f, Gladkie, default, default, default, default, Vector3.forward * (z0 > 1 ? -1 : 1)); }

    /// <summary>Bieg schodów od (zs, ys) w górę do (ze, ye) po jednej stronie klatki, z poręczą od środka.</summary>
    void Bieg(float strona, float zs, float ys, float ze, float ye, int n, bool spod = true)
    {
        float xa = strona * Szpara, xb = strona * X, dz = (ze - zs) / n, dy = (ye - ys) / n; Vector3 przed = Vector3.back * Mathf.Sign(dz); Vector3 V(float x, float y, float z) => new Vector3(x, y, z); Vector2 U(float a, float b) => new Vector2(a, b);
        for (int i = 0; i < n; i++)
        {
            float z = zs + i * dz, y = ys + i * dy; Plat(V(xa, y, z), V(xb, y, z), V(xb, y + dy, z), V(xa, y + dy, z), 2, 1, Szary * .72f, Lastryko, U(0, 0), U(1.3f, 0), U(1.3f, dy), U(0, dy), przed);
            Plat(V(xa, y + dy, z), V(xb, y + dy, z), V(xb, y + dy, z + dz), V(xa, y + dy, z + dz), 2, 1, Szary, Lastryko, U(xa, z), U(xb, z), U(xb, z + dz), U(xa, z + dz), Vector3.up); Skrzynka(V((xa + xb) / 2, y + dy + .002f, z + dz * .07f), V(X - Szpara, .006f, .035f), Ciemny * 1.6f);
            if (i % 2 == 0) Skrzynka(V(strona * (Szpara + .05f), y + dy + .44f, z + dz / 2), V(.022f, .88f, .022f), Metal);
        }
        Plat(V(xa, ys - (spod ? Plyta : 0), zs), V(xa, ye - Plyta, ze), V(xa, ye + .02f, ze), V(xa, ys + dy, zs), 4, 1, Szary * .7f, Gladkie, default, default, default, default, Vector3.left * strona);
        if (spod) Plat(V(xa, ys - Plyta, zs), V(xb, ys - Plyta, zs), V(xb, ye - Plyta, ze), V(xa, ye - Plyta, ze), 2, 4, Biel, Gladkie, default, default, default, default, Vector3.down, true);
        Vector3 a0 = V(strona * (Szpara + .05f), ys + dy * .5f + .94f, zs), a1 = V(strona * (Szpara + .05f), ye + dy * .5f + .94f, ze); Skrzynka((a0 + a1) / 2, V(.055f, .05f, (a1 - a0).magnitude + .1f), new Color(.34f, .16f, .09f), Gladkie, Quaternion.LookRotation(a1 - a0));
        // Kolizja: gładka pochylnia zamiast stopni oraz niewidzialna ścianka przy poręczy
        Vector3 r0 = V(xa, ys, zs - dz * .5f), r1 = V(xb, ys, zs - dz * .5f), g1 = V(xb, ye, ze - dz * .5f), g0 = V(xa, ye, ze - dz * .5f); bool pr = Vector3.Dot(Vector3.Cross(r1 - r0, g1 - r0), Vector3.up) > 0; Bryla(kv, kt, r0, r1, g1, g0, pr); Vector3 h0 = V(xa, ye, ze), h1 = V(xb, ye, ze); Bryla(kv, kt, g0, g1, h1, h0, pr);
        Porecz(V(xa, ys - .1f, zs), V(xa, ye - .1f, ze));
    }
    void Porecz(Vector3 a, Vector3 b) { Vector3 g = Vector3.up * 1.2f; Bryla(pv, pt, a, b, b + g, a + g, true); Bryla(pv, pt, a, b, b + g, a + g, false); }

    void Mieszkanie(Vector3 p, float kat, int nr, int los)
    {
        var q = Quaternion.Euler(0, kat, 0); Color[] barwy = { new Color(.36f, .20f, .11f), new Color(.24f, .13f, .08f), new Color(.46f, .30f, .17f), new Color(.30f, .32f, .30f), new Color(.40f, .12f, .10f) }; Color k = barwy[los % barwy.Length]; Vector3 W(float x, float y, float z) => p + q * new Vector3(x, y, z);      // z na klatkę
        Skrzynka(W(0, 1.04f, .015f), new Vector3(1.06f, 2.12f, .03f), Szary * 1.1f, Gladkie, q); Skrzynka(W(0, 1.01f, .035f), new Vector3(.92f, 2.02f, .04f), k, Gladkie, q);
        foreach (float y in new[] { .55f, 1.50f }) Skrzynka(W(0, y, .057f), new Vector3(.66f, .72f, .012f), k * 1.16f, Gladkie, q); Skrzynka(W(.37f, 1.02f, .075f), new Vector3(.12f, .03f, .035f), Metal * 1.3f, Gladkie, q); Skrzynka(W(0, 1.56f, .068f), new Vector3(.035f, .035f, .02f), Ciemny, Gladkie, q);
        if (los % 3 != 1) Skrzynka(W(0, .01f, .34f), new Vector3(.62f, .02f, .40f), los % 2 == 0 ? new Color(.20f, .15f, .10f) : new Color(.14f, .20f, .24f), Gladkie, q); Napis(nr.ToString(), W(0, 1.78f, .066f), kat + 180, .05f, new Color(.95f, .88f, .60f)); Skrzynka(W(.62f, 1.25f, .02f), new Vector3(.07f, .11f, .03f), Biel * 1.4f, Gladkie, q);
    }

    void Napis(string s, Vector3 p, float kat, float wys, Color k)
    {
        var g = new GameObject("Napis"); g.transform.SetParent(korzen, false); g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(0, kat, 0); g.transform.localScale = Vector3.one * (wys * .2f); var tm = g.AddComponent<TextMesh>();
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); tm.fontSize = 48; tm.characterSize = 1; tm.anchor = TextAnchor.MiddleCenter; tm.text = s; tm.color = k; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = new Material(napisy) { mainTexture = tm.font.material.mainTexture }; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    GameObject Zbuduj(int n, bool winda)
    {
        foreach (var l in new[] { v, kv, pv, lampy, okna }) l.Clear(); uv.Clear(); sila.Clear(); kol.Clear(); tr.Clear(); kt.Clear(); pt.Clear(); var g = new GameObject("Klatka"); g.transform.SetParent(transform); korzen = g.transform; float top = L(n) + Gora; var los = new System.Random(n * 7 + 1);
        lampy.Add(new Vector3(0, M(0) - Plyta - .03f, .62f)); for (int k = 0; k <= n; k++) lampy.Add(new Vector3(0, (k < n ? L(k + 1) - Plyta : top) - .03f, 4.7f)); for (int k = 0; k < n; k++) { okna.Add(new Vector3(0, M(k) + 1.55f, .1f)); if (k % 2 == 1) lampy.Add(new Vector3(0, (k < n - 1 ? M(k + 1) - Plyta : top) - .03f, .62f)); }

        // Posadzki, schody i sufit
        Poziom(0, 0, F, true); Bieg(-1, F, 0, B, P, 5, false); Poziom(P, B, D, true); for (int k = 0; k < n; k++) { Spocznik(M(k), 0, F); Spocznik(L(k + 1), B, D); Bieg(1, B, L(k), F, M(k), 8); Bieg(-1, F, M(k), B, L(k + 1), 8); } Poziom(top, 0, D, false);
        Porecz(new Vector3(Szpara, L(n), B), new Vector3(X, L(n), B)); Skrzynka(new Vector3((X + Szpara) / 2, L(n) + .95f, B), new Vector3(X, .05f, .055f), new Color(.34f, .16f, .09f)); for (int i = 0; i < 6; i++) Skrzynka(new Vector3(.12f + i * .23f, L(n) + .46f, B), new Vector3(.022f, .92f, .022f), Metal);

        // Ściany boczne: pas za pasem, od linii podłogi do następnej linii
        Bok_(-X, 0, F, 0, 0, M(0), M(0)); Bok_(-X, F, B, 0, P, M(0), L(1)); Bok_(-X, B, D, P, P, n > 0 ? L(1) : top, n > 0 ? L(1) : top);
        for (int k = 0; k < n; k++) { bool o = k == n - 1; Bok_(-X, 0, F, M(k), M(k), o ? top : M(k + 1), o ? top : M(k + 1)); Bok_(-X, F, B, M(k), L(k + 1), o ? top : M(k + 1), o ? top : L(k + 2)); Bok_(-X, B, D, L(k + 1), L(k + 1), o ? top : L(k + 2), o ? top : L(k + 2)); }
        Bok_(X, 0, F, 0, 0, M(0), M(0)); for (int k = 0; k < n; k++) { Bok_(X, 0, F, M(k), M(k), k < n - 1 ? M(k + 1) : top, k < n - 1 ? M(k + 1) : top); Bok_(X, F, B, M(k), L(k), k < n - 1 ? M(k + 1) : top, k < n - 1 ? L(k + 1) : top); Bok_(X, B, D, L(k), L(k), L(k + 1), L(k + 1)); } Bok_(X, B, D, L(n), L(n), top, top);
        // Front z oknami, tył z drzwiami, pomieszczenie pod schodami
        Poprzeczna(.05f, -X, X, 0, M(0), 1); for (int k = 0; k < n; k++) { Poprzeczna(.05f, -X, X, M(k), k < n - 1 ? M(k + 1) : top, 1); Okno(M(k), k, los); } for (int k = 0; k <= n; k++) Poprzeczna(D, -X, X, L(k), k < n ? L(k + 1) : top, -1);
        Poprzeczna(F, Szpara, X, 0, M(0) - Plyta, -1); Plat(new Vector3(Szpara, 0, F), new Vector3(Szpara, P - .01f, B), new Vector3(Szpara, P, B), new Vector3(Szpara, M(0) - Plyta, F), 5, 4, Biel, Sciana, new Vector2(F, 0), new Vector2(B, 0), new Vector2(B, 0), new Vector2(F, M(0) - Plyta), Vector3.left, true);

        // Parter: drzwi wejściowe, skrzynki na listy, tablica ogłoszeń, piwnica
        Skrzynka(new Vector3(0, 1.1f, .07f), new Vector3(1.7f, 2.2f, .04f), Metal); foreach (var (x, sz) in new[] { (-.50f, .60f), (.33f, .96f) }) { Skrzynka(new Vector3(x, 1.06f, .095f), new Vector3(sz, 2.06f, .03f), Ciemny * 2); Skrzynka(new Vector3(x, 1.42f, .112f), new Vector3(sz - .18f, 1.1f, .012f), new Color(.80f, .90f, .98f), Swieci); Skrzynka(new Vector3(x, .46f, .112f), new Vector3(sz - .18f, .5f, .012f), new Color(.55f, .62f, .66f), Swieci); }
        Skrzynka(new Vector3(-.10f, 1.05f, .14f), new Vector3(.03f, .30f, .04f), Metal * 1.4f); Skrzynka(new Vector3(0, .01f, .55f), new Vector3(1.3f, .02f, .55f), Ciemny * 1.5f);
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) { Vector3 p = new Vector3(X - .09f, .95f + j * .17f, .30f + i * .21f); Skrzynka(p, new Vector3(.17f, .155f, .195f), new Color(.52f, .44f, .22f)); Skrzynka(p + new Vector3(-.088f, .045f, 0), new Vector3(.006f, .018f, .13f), Ciemny); Skrzynka(p + new Vector3(-.088f, -.03f, .06f), new Vector3(.01f, .02f, .02f), Metal * 1.5f); }
        Skrzynka(new Vector3(-X + .02f, 1.45f, .62f), new Vector3(.03f, .75f, .85f), new Color(.34f, .22f, .12f)); for (int i = 0; i < 5; i++) Skrzynka(new Vector3(-X + .04f, 1.60f - (i / 3) * .34f, .34f + i % 3 * .27f), new Vector3(.008f, .28f, .20f), i == 1 ? new Color(.78f, .70f, .36f) : i == 3 ? new Color(.45f, .60f, .76f) : Biel * 1.35f);
        Napis("OGŁOSZENIA", new Vector3(-X + .042f, 1.79f, .62f), -90, .06f, Color.white); Skrzynka(new Vector3(.70f, .98f, F - .02f), new Vector3(.82f, 1.94f, .04f), new Color(.28f, .30f, .32f)); Skrzynka(new Vector3(.40f, 1, F - .06f), new Vector3(.03f, .14f, .04f), Metal); Napis("PIWNICA", new Vector3(.70f, 1.62f, F - .045f), 0, .07f, Color.white);

        // Piętra: drzwi mieszkań, winda, numery; na ostatnim drabina na dach zamiast jednych drzwi
        int nr = 1; for (int k = 0; k <= n; k++)
        {
            float y = L(k); Mieszkanie(new Vector3(-X, y, 4.85f), 90, nr++, los.Next(20)); if (!winda) Mieszkanie(new Vector3(0, y, D), 180, nr++, los.Next(20)); if (k < n) Mieszkanie(new Vector3(X, y, 4.85f), -90, nr++, los.Next(20));
            if (winda) { Skrzynka(new Vector3(0, y + 1.08f, D - .015f), new Vector3(1.06f, 2.16f, .03f), Ciemny * 1.5f); foreach (int zn in new[] { -1, 1 }) Skrzynka(new Vector3(zn * .225f, y + 1.04f, D - .04f), new Vector3(.44f, 2.06f, .03f), Metal * 1.15f); Skrzynka(new Vector3(.68f, y + 1.1f, D - .02f), new Vector3(.09f, .18f, .03f), Metal * .8f); Skrzynka(new Vector3(.68f, y + 1.12f, D - .04f), new Vector3(.03f, .03f, .01f), new Color(1, .45f, .15f), Swieci); }
            Napis(k == 0 ? "PARTER" : k + " PIĘTRO", new Vector3(-.95f, y + 2.05f, D - .012f), 0, .10f, new Color(.25f, .25f, .25f));
        }
        for (int i = 0; i < 9; i++) Skrzynka(new Vector3(X - .11f, L(n) + .30f + i * .29f, 4.8f), new Vector3(.03f, .03f, .42f), Metal); foreach (int zn in new[] { -1, 1 }) Skrzynka(new Vector3(X - .11f, L(n) + Gora / 2, 4.8f + zn * .22f), new Vector3(.045f, Gora, .035f), Metal);
        Skrzynka(new Vector3(X - .45f, top - .02f, 4.8f), new Vector3(.80f, .05f, .80f), Metal * .8f); Skrzynka(new Vector3(X - .45f, top - .05f, 4.8f), new Vector3(.66f, .02f, .66f), new Color(.70f, .80f, .88f), Swieci); foreach (var l in lampy) { Skrzynka(l, new Vector3(.34f, .05f, .34f), Metal); Skrzynka(l + Vector3.down * .04f, new Vector3(.28f, .05f, .28f), new Color(1, .95f, .82f), Swieci); }
        if (n > 1) { Skrzynka(new Vector3(-1.02f, L(1) + .17f, 5.3f), new Vector3(.42f, .34f, .36f), new Color(.46f, .33f, .18f)); Skrzynka(new Vector3(-1.0f, L(1) + .45f, 5.32f), new Vector3(.32f, .22f, .28f), new Color(.50f, .37f, .21f)); }

        var m = Siatka(v, tr); m.SetUVs(0, uv); m.SetUVs(1, sila); m.SetColors(kol); g.AddComponent<MeshFilter>().sharedMesh = m; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = material; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.AddComponent<MeshCollider>().sharedMesh = Siatka(kv, kt); var p2 = new GameObject("Porecze") { layer = 2 }; p2.transform.SetParent(g.transform, false); p2.AddComponent<MeshCollider>().sharedMesh = Siatka(pv, pt); Debug.Log($"[KLATKA] wnętrze {n + 1} pięter, {tr.Count / 3} trójkątów"); return g;
    }
    static Mesh Siatka(List<Vector3> w, List<int> i) { var m = new Mesh { name = "Klatka", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(w); m.SetTriangles(i, 0); m.RecalculateBounds(); return m; }

    /// <summary>Okno na półpiętrze: jasna szyba, rama, parapet z kwiatkiem i grzejnik.</summary>
    void Okno(float y, int k, System.Random los)
    {
        Skrzynka(new Vector3(0, y + 1.55f, .065f), new Vector3(1.26f, 1.16f, .03f), Biel * 1.3f); foreach (int zn in new[] { -1, 1 }) Skrzynka(new Vector3(zn * .30f, y + 1.55f, .082f), new Vector3(.54f, 1.02f, .012f), new Color(.80f, .90f, .99f), Swieci); Skrzynka(new Vector3(0, y + .94f, .15f), new Vector3(1.36f, .04f, .20f), Biel * 1.2f);
        for (int i = 0; i < 9; i++) Skrzynka(new Vector3(-.44f + i * .11f, y + .46f, .13f), new Vector3(.08f, .58f, .09f), Biel * 1.25f);
        if (k % 2 == 0) { float x = los.Next(2) * .7f - .35f; Skrzynka(new Vector3(x, y + 1.03f, .16f), new Vector3(.15f, .14f, .15f), new Color(.50f, .24f, .14f)); for (int i = 0; i < 7; i++) Skrzynka(new Vector3(x + .08f * Mathf.Cos(i * 2.4f), y + 1.20f + i * .025f, .17f + .05f * Mathf.Sin(i * 2.4f)), new Vector3(.03f, .22f, .10f), new Color(.13f, .28f + i * .02f, .10f), Gladkie, Quaternion.Euler(20 * Mathf.Cos(i * 2), i * 50, 25 * Mathf.Sin(i * 2.4f))); }
    }
}
