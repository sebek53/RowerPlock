using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Na ziemi i w kanałach. Budowanie baz: deski, palety, skrzynki, opony i blachy leżą na osiedlu, a gracz na piechotę stawia z nich ściany, schody i kolejne piętra.
/// Gotowa baza zasłania przed policją i zostaje zapisana.
/// </summary>
public class Bazy : MonoBehaviour
{
    public Pieszy pieszy; public Gra gra; public TextAsset json; public Material material, duch, swiecaca; public Kanaly kanaly; public Mesh[] siatki, lezace;    // siatki: po jednej na element, lezace: po jednej na surowiec
    public enum Surowiec { Deska, Paleta, Skrzynka, Opona, Blacha, Cegla, Lampka }
    public static readonly string[] NazwySurowcow = { "deski", "palety", "skrzynki", "opony", "blachy", "cegły", "lampki" };
    public class Element { public string nazwa; public Surowiec z; public int ile; public Vector3 wymiar; }
    public static readonly Element[] Elementy =
    {
        new Element { nazwa = "Ściana", z = Surowiec.Deska, ile = 4, wymiar = new Vector3(2, 1.75f, .08f) },
        new Element { nazwa = "Niska ściana", z = Surowiec.Deska, ile = 2, wymiar = new Vector3(2, .85f, .08f) },
        new Element { nazwa = "Dach", z = Surowiec.Deska, ile = 4, wymiar = new Vector3(2, .08f, 2) },
        new Element { nazwa = "Paleta", z = Surowiec.Paleta, ile = 1, wymiar = new Vector3(1.25f, .15f, .75f) },
        new Element { nazwa = "Skrzynka", z = Surowiec.Skrzynka, ile = 1, wymiar = new Vector3(.6f, .5f, .5f) },
        new Element { nazwa = "Opona", z = Surowiec.Opona, ile = 1, wymiar = new Vector3(.64f, .2f, .64f) },
        new Element { nazwa = "Blacha", z = Surowiec.Blacha, ile = 1, wymiar = new Vector3(1.75f, 1.75f, .05f) },
        new Element { nazwa = "Schody", z = Surowiec.Deska, ile = 5, wymiar = new Vector3(1, Pietro, 2) },
        new Element { nazwa = "Mur", z = Surowiec.Cegla, ile = 4, wymiar = new Vector3(1.5f, 1.75f, .22f) },
        new Element { nazwa = "Lampka", z = Surowiec.Lampka, ile = 1, wymiar = new Vector3(.22f, .36f, .22f) }
    };
    public const int Dach = 2, Schody = 7, Lampa = 9, Stopni = 8; public const float Pietro = 1.83f;      // ściana z dachem, więc schody kończą się równo z podłogą piętra
    const int Limit = 500, IleZnalezisk = 110; const float Siega = 1.5f, Widac = 80;

    class Znalezisko { public Vector3 p; public Quaternion q; public Surowiec s; public int ile; public float wroci; public bool podZiemia; }
    class Postawiony { public int typ; public GameObject g; }
    readonly List<Znalezisko> znaleziska = new List<Znalezisko>(); readonly List<Postawiony> baza = new List<Postawiony>(); readonly int[] mam = new int[NazwySurowcow.Length]; static readonly Vector4[] swiatla = new Vector4[8]; Nawigacja ulice; MaterialPropertyBlock blok, lakier, zar; int obrot; bool dobrze; Vector3 gdzie; Quaternion jak; string czemu = "";

    public bool Buduje { get; private set; }
    public int Wybrany { get; private set; }
    public int Mam(Surowiec s) => mam[(int)s];
    public int Postawionych => baza.Count;
    public string Uwaga => czemu;
    public bool Dobrze => dobrze;

    void Start()
    {
        blok = new MaterialPropertyBlock(); lakier = new MaterialPropertyBlock(); lakier.SetColor(Parking.Kolor, Color.white); zar = new MaterialPropertyBlock(); zar.SetFloat("_Emisja", 1.6f); var d = DaneZycia.Wczytaj(json); ulice = new Nawigacja(d.ulice); var los = new System.Random(31); float L(float a, float b) => a + (b - a) * (float)los.NextDouble(); var teren = Otoczenie.Dane;
        for (int proba = 0; proba < 6000 && znaleziska.Count < IleZnalezisk; proba++)
        {
            int i = los.Next(d.wezly.Length / 2); float a = L(0, 2 * Mathf.PI), r = L(2.5f, 7); var p = new Vector3(d.wezly[2 * i] + Mathf.Cos(a) * r, 0, d.wezly[2 * i + 1] + Mathf.Sin(a) * r); if (!teren.Trawa(p.x, p.z)) continue;
            p.y = teren.Teren(p.x, p.z); if (Physics.CheckSphere(p + Vector3.up * 1.3f, 1, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) continue; bool blisko = false; foreach (var z in znaleziska) if ((z.p - p).sqrMagnitude < 12 * 12) { blisko = true; break; }
            if (blisko) continue; int w = los.Next(10); var s = w < 5 ? Surowiec.Deska : (Surowiec)(w < 6 ? 1 : w < 8 ? 2 : w < 9 ? 3 : 4); Vector3 n = Physics.Raycast(p + Vector3.up, Vector3.down, out var h, 2, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) ? h.normal : Vector3.up;
            znaleziska.Add(new Znalezisko { p = h.collider ? h.point : p, q = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, L(0, 360), 0), s = s, ile = s == Surowiec.Deska ? 4 : 1 });
        }
        // Pod ziemią cegły, lampki i graty, które ktoś tam zostawił
        kanaly.Zbuduj(); int nr = 0; foreach (var p0 in kanaly.Skrytki)
        {
            int w = nr++ % 10; var s = w % 2 == 0 ? Surowiec.Cegla : w == 1 || w == 7 ? Surowiec.Lampka : w == 3 ? Surowiec.Skrzynka : w == 5 ? Surowiec.Deska : Surowiec.Blacha;
            znaleziska.Add(new Znalezisko { p = p0, q = Quaternion.Euler(0, L(0, 360), 0), s = s, ile = s == Surowiec.Deska || s == Surowiec.Cegla ? 4 : 1, podZiemia = true });
        }
        Wczytaj(); Debug.Log($"[BAZA] znalezisk {znaleziska.Count}, zapisanych elementów {baza.Count}");
    }

    // ------------------------------------------------------------ zbieranie

    Znalezisko Obok(Vector3 p) { Znalezisko n = null; float d = Siega * Siega; foreach (var z in znaleziska) if (z.wroci <= 0 && z.podZiemia == Kanaly.Wewnatrz && (z.p - p).sqrMagnitude < d) { d = (z.p - p).sqrMagnitude; n = z; } return n; }
    public string Podpowiedz(Vector3 p) { var z = Obok(p); return z == null ? kanaly.PodpowiedzLampy(p, Mam(Surowiec.Lampka) > 0) : $"E: weź {NazwySurowcow[(int)z.s]}{(z.ile > 1 ? $" ({z.ile})" : "")}"; }
    public Vector3? Najblizsze(Vector3 p) { Vector3? n = null; float d = float.MaxValue; foreach (var z in znaleziska) if (z.wroci <= 0 && z.podZiemia == Kanaly.Wewnatrz && (z.p - p).sqrMagnitude < d) { d = (z.p - p).sqrMagnitude; n = z.p; } return n; }
    public void Dodaj(Surowiec s, int ile) { mam[(int)s] += ile; Zapisz(); }

    public bool Wez(Vector3 p)
    {
        var z = Obok(p); if (z == null) return WezLampe(p); z.wroci = 240; Dodaj(z.s, z.ile); Dzwiek.Graj("drewno", z.p, .7f, z.s == Surowiec.Blacha ? 1.6f : 1); gra.Komunikat($"Masz {NazwySurowcow[(int)z.s]}: {Mam(z.s)}. B: buduj"); return true;
    }

    /// <summary>Lampa spod sklepienia trafia do plecaka i można ją postawić w bazie, a w pustym miejscu powiesić z powrotem.</summary>
    bool WezLampe(Vector3 p)
    {
        int ile = kanaly.Lampa(p, Mam(Surowiec.Lampka) > 0); if (ile == 0) return false; Dodaj(Surowiec.Lampka, ile); Dzwiek.Graj("zapalka", p, .6f, .8f);
        gra.Komunikat(ile > 0 ? $"Masz lampki: {Mam(Surowiec.Lampka)}. Postaw je w bazie (B)" : "Lampa znowu świeci"); return true;
    }

    // ------------------------------------------------------------ stawianie

    public void Przelacz() { Buduje = !Buduje; obrot = 0; czemu = ""; }
    public void Wybierz(int i) => Wybrany = Mathf.Clamp(i, 0, Elementy.Length - 1);
    public void Obroc() => obrot = (obrot + 1) % 8;

    /// <summary>Szuka miejsca przed graczem: element ląduje na najwyższej rzeczy pod sobą, w siatce co 25 cm.</summary>
    void Przymierz()
    {
        var e = Elementy[Wybrany]; Vector3 ja = pieszy.transform.position, p = ja + pieszy.transform.forward * (1.1f + e.wymiar.z / 2); p.x = Mathf.Round(p.x * 4) / 4; p.z = Mathf.Round(p.z * 4) / 4;
        jak = Quaternion.Euler(0, Mathf.Round(pieszy.transform.eulerAngles.y / 45) * 45 + obrot * 45, 0); Vector3 pol = e.wymiar / 2; float od = 3.2f, luz = Wybrany == Dach ? .01f : .06f;      // dach zahacza o środek ściany na swojej krawędzi
        if (Physics.Raycast(ja + Vector3.up * 1.2f, Vector3.up, out var sufit, 2, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) && e.wymiar.y > .3f) od = sufit.point.y - ja.y - .1f;      // pod dachem stawia się pod dachem
        dobrze = false; gdzie = new Vector3(p.x, ja.y, p.z);
        if (!Physics.BoxCast(new Vector3(p.x, ja.y + od, p.z), new Vector3(pol.x - luz, .02f, Mathf.Max(.02f, pol.z - luz)), Vector3.down, out var h, jak, od + 2, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) { czemu = "Tu się nie da"; return; }
        gdzie.y = h.point.y; Vector3 sr = gdzie + Vector3.up * (pol.y + .03f);
        if (baza.Count >= Limit) czemu = "Baza ma już największy rozmiar";
        else if (mam[(int)e.z] < e.ile) czemu = $"Brakuje: {NazwySurowcow[(int)e.z]} ({mam[(int)e.z]} z {e.ile})";
        else if (!Kanaly.Wewnatrz && Otoczenie.Dane.Cisza(gdzie)) czemu = "Nie na cmentarzu";
        else if (!Kanaly.Wewnatrz && (ulice.Punkty[ulice.Najblizszy(gdzie)] - Nawigacja.Plasko(gdzie)).magnitude < 4.2f) czemu = "Nie na ulicy";
        else if (Physics.CheckBox(sr, new Vector3(pol.x - .12f, Mathf.Max(.01f, pol.y - .05f), Mathf.Max(.01f, pol.z - .12f)), jak, DaneZycia.Podloze | (1 << 8), QueryTriggerInteraction.Ignore)) czemu = "Coś tu stoi";
        else { czemu = ""; dobrze = true; }
    }

    public bool Postaw()
    {
        Przymierz(); if (!dobrze) { gra.Komunikat(czemu); return false; }
        var e = Elementy[Wybrany]; mam[(int)e.z] -= e.ile; Stworz(Wybrany, gdzie, jak); Dzwiek.Graj("drewno", gdzie, .9f, e.z == Surowiec.Blacha ? 1.6f : .9f); Zapisz(); return true;
    }

    void Stworz(int typ, Vector3 p, Quaternion q)
    {
        var g = new GameObject("Baza_" + Elementy[typ].nazwa); g.transform.SetParent(transform); g.transform.SetPositionAndRotation(p, q); g.AddComponent<MeshFilter>().sharedMesh = siatki[typ]; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = typ == Lampa ? swiecaca : material; r.SetPropertyBlock(typ == Lampa ? zar : lakier);
        var w = Elementy[typ].wymiar; if (typ != Schody) { var c = g.AddComponent<BoxCollider>(); c.size = w; c.center = Vector3.up * (w.y / 2); }
        else for (int i = 0; i < Stopni; i++) { var c = g.AddComponent<BoxCollider>(); float h = w.y / Stopni, gora = h * (i + 1), dol = Mathf.Max(0, gora - 2 * h), d = w.z / Stopni; c.size = new Vector3(w.x, gora - dol, d); c.center = new Vector3(0, (gora + dol) / 2, d * (i + .5f) - w.z / 2); }
        baza.Add(new Postawiony { typ = typ, g = g });
    }

    /// <summary>Rozbiera element, na który patrzy gracz; materiał wraca do plecaka.</summary>
    public bool Rozbierz()
    {
        Vector3 oko = pieszy.transform.position + Vector3.up * .8f; Postawiony naj = null; float ocena = 2.6f;
        foreach (var b in baza) foreach (var c in b.g.GetComponents<Collider>()) { Vector3 k = c.ClosestPoint(oko + pieszy.transform.forward * .8f) - oko; float d = k.magnitude; if (d < ocena && Vector3.Dot(k, pieszy.transform.forward) > -.1f) { ocena = d; naj = b; } }
        if (naj == null) { gra.Komunikat("Nie ma tu czego rozebrać"); return false; }
        var e = Elementy[naj.typ]; mam[(int)e.z] += e.ile; baza.Remove(naj); Dzwiek.Graj("drewno", naj.g.transform.position, .8f, .75f); Destroy(naj.g); Zapisz(); return true;
    }

    void Update()
    {
        if (Buduje && (!pieszy.Aktywny || pieszy.Auto || kanaly.Trwa)) Buduje = false; var kam = Camera.main.transform.position; float dt = Time.deltaTime;
        foreach (var z in znaleziska)
        {
            float d = (z.p - kam).sqrMagnitude; if (z.wroci > 0) { if (d > 40 * 40 || z.wroci > dt) z.wroci -= dt; if (z.wroci > 0) continue; }
            if (d < Widac * Widac && z.podZiemia == Kanaly.Wewnatrz) Graphics.DrawMesh(lezace[(int)z.s], Matrix4x4.TRS(z.p, z.q, Vector3.one), material, 0, null, 0, lakier, d < 900);
        }
        if (Kanaly.Wewnatrz) Oswietl(kam); if (!Buduje) return; Przymierz(); blok.SetColor("_Color", dobrze ? new Color(.3f, 1, .4f, .5f) : new Color(1, .25f, .2f, .45f)); Graphics.DrawMesh(siatki[Wybrany], Matrix4x4.TRS(gdzie + Vector3.up * .01f, jak, Vector3.one), duch, 0, null, 0, blok, false, false);
    }

    /// <summary>Osiem najbliższych lampek rozświetla ściany kanału.</summary>
    void Oswietl(Vector3 oko)
    {
        int n = 0; for (int i = 0; i < swiatla.Length; i++) swiatla[i] = Vector4.zero;
        foreach (var b in baza)
        {
            if (b.typ != Lampa) continue; Vector3 p = b.g.transform.position + Vector3.up * .25f; float d = (p - oko).sqrMagnitude; if (d > 45 * 45) continue;
            int k = n < swiatla.Length ? n++ : -1; if (k < 0) { float naj = d; for (int i = 0; i < swiatla.Length; i++) { float e = ((Vector3)swiatla[i] - oko).sqrMagnitude; if (e > naj) { naj = e; k = i; } } } if (k >= 0) swiatla[k] = new Vector4(p.x, p.y, p.z, 1);
        }
        Shader.SetGlobalVectorArray("_Lampki", swiatla);
    }

    // ------------------------------------------------------------ zapis

    void Zapisz()
    {
        if (!gra.Zapisuje) return; var c = CultureInfo.InvariantCulture; var w = new List<string>();
        foreach (var b in baza) { var p = b.g.transform.position; w.Add(string.Format(c, "{0},{1:0.###},{2:0.###},{3:0.###},{4:0}", b.typ, p.x, p.y, p.z, b.g.transform.eulerAngles.y)); }
        PlayerPrefs.SetString("baza", string.Join(";", w)); PlayerPrefs.SetString("surowce", string.Join(",", mam)); PlayerPrefs.Save();
    }

    void Wczytaj()
    {
        if (!gra.Zapisuje) return; var c = CultureInfo.InvariantCulture; var m = PlayerPrefs.GetString("surowce", "").Split(','); for (int i = 0; i < m.Length && i < mam.Length; i++) if (int.TryParse(m[i], out int ile)) mam[i] = Mathf.Max(0, ile);
        foreach (var x in PlayerPrefs.GetString("baza", "").Split(';'))
        {
            var d = x.Split(','); var f = new float[5]; if (d.Length != 5) continue; bool ok = true; for (int i = 0; i < 5; i++) ok &= float.TryParse(d[i], NumberStyles.Float, c, out f[i]); int typ = (int)f[0];
            if (ok && typ >= 0 && typ < Elementy.Length && baza.Count < Limit) Stworz(typ, new Vector3(f[1], f[2], f[3]), Quaternion.Euler(0, f[4], 0));
        }
    }
}
