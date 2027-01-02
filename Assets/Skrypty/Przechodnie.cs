using System.Collections.Generic;
using UnityEngine;

/// <summary>Ludzie na chodnikach wokół gracza. Chodzą po sieci chodników z mapy, przystają i odskakują przed rozpędzonym graczem.</summary>
public class Przechodnie : MonoBehaviour
{
    public Rower rower; public Pieszy pieszy; public Przechodzien wzor; public TextAsset json; public Policja policja; public Karetka karetka; public Mesh telefon; public Material material;
    const float Blisko = 32, Daleko = 75; Vector2[] wezly; List<int>[] sasiedzi; readonly List<Przechodzien> ludzie = new List<Przechodzien>(); readonly List<int> wZasiegu = new List<int>(); int kolej;
    public IReadOnlyList<Przechodzien> Ludzie => ludzie; public int Uskoki { get; private set; }

    void Start()
    {
        var d = DaneZycia.Wczytaj(json); wezly = new Vector2[d.wezly.Length / 2]; sasiedzi = new List<int>[wezly.Length];
        for (int i = 0; i < wezly.Length; i++) { wezly[i] = new Vector2(d.wezly[2 * i], d.wezly[2 * i + 1]); sasiedzi[i] = new List<int>(3); }
        for (int i = 0; i < d.krawedzie.Length; i += 2) { sasiedzi[d.krawedzie[i]].Add(d.krawedzie[i + 1]); sasiedzi[d.krawedzie[i + 1]].Add(d.krawedzie[i]); }
        for (int i = 0, n = Jakosc.Przegladarka ? 7 : 14; i < n; i++)
        {
            var p = Instantiate(wzor, transform); p.gameObject.SetActive(true); p.name = "Przechodzien" + i; var j = p.GetComponent<Jezdziec>(); j.rower = p; p.jez = j; j.UstawPostac(i % 2);
            // Co druga para to dorośli: wyżsi, z mniejszą głową w stosunku do ciała
            bool dorosly = i % 4 >= 2; p.transform.localScale = Vector3.one * (dorosly ? Random.Range(1.17f, 1.26f) : Random.Range(.96f, 1.06f)); if (dorosly) j.SkalaGlowy(.88f);
            foreach (var r in p.GetComponentsInChildren<Renderer>(true)) if (r.name == "Kask") r.gameObject.SetActive(false);
            j.UstawKolor(Color.HSVToRGB(Random.value, Random.Range(.08f, .65f), Random.Range(.25f, .8f)), Color.black);
            p.tempo = Random.Range(1.05f, 1.5f); p.odsun = Random.Range(.25f, .7f); ludzie.Add(p); p.gameObject.SetActive(false);
        }
    }

    Vector3 Gracz => rower.Pieszo ? pieszy.transform.position : rower.transform.position;

    /// <summary>Stawia przechodnia na losowym węźle w pierścieniu wokół gracza.</summary>
    void Postaw(Przechodzien p, Vector3 ja)
    {
        wZasiegu.Clear(); var g = new Vector2(ja.x, ja.z); bool start = Time.timeSinceLevelLoad < 3;
        for (int i = 0; i < wezly.Length; i++) { float d = (wezly[i] - g).magnitude; if (d > (start ? 9 : Blisko) && d < Daleko - 10 && sasiedzi[i].Count > 0) wZasiegu.Add(i); }
        if (wZasiegu.Count == 0) { p.gameObject.SetActive(false); return; }
        p.skad = wZasiegu[Random.Range(0, wZasiegu.Count)]; p.cel = sasiedzi[p.skad][Random.Range(0, sasiedzi[p.skad].Count)]; p.sciezka = new Vector3(wezly[p.skad].x, 0, wezly[p.skad].y); p.uskok = p.postoj = p.strach = p.gapi = 0; p.ocena = 0; p.gameObject.SetActive(true);
        var k = wezly[p.cel] - wezly[p.skad]; p.transform.SetPositionAndRotation(DaneZycia.NaZiemi(p.sciezka), Quaternion.LookRotation(new Vector3(k.x, 0, k.y)));
    }

    void Update()
    {
        Vector3 ja = Gracz; float dt = Time.deltaTime; if (dt <= 0) return; kolej = (kolej + 1) % ludzie.Count;
        for (int i = 0; i < ludzie.Count; i++)
        {
            var p = ludzie[i]; Vector3 d = p.transform.position - ja; d.y = 0;
            if (p.ranny) { p.lezy = 1; continue; } if (p.lezy > 0) { if ((p.lezy -= dt) <= 0) Podnies(p, ja); continue; }
            // Zniknięcie i pojawienie się tylko daleko od gracza, po jednej osobie na klatkę
            if (!p.gameObject.activeSelf || d.sqrMagnitude > Daleko * Daleko) { if (i == kolej) Postaw(p, ja); if (!p.gameObject.activeSelf) continue; }
            if (!Kanaly.Wewnatrz && Potracony(p, ja)) continue;
            Idz(p, ja, dt);
        }
    }

    // ------------------------------------------------------------ reakcje na gracza

    static readonly string[] Krzyki = { "Ała!", "Auć!", "Co robisz?!", "Uważaj!" }, Oburzenie = { "Dzwonię po policję!", "Policja!", "Co ty wyprawiasz?!", "Łobuz!", "Zostaw go!" };
    static string Jeden(string[] t) => t[Random.Range(0, t.Length)];
    void Krzyk(Przechodzien p, string co, float glos = 1) { p.Powiedz(co); Dzwiek.Graj("krzyk", p.transform.position + Vector3.up * 1.4f, .8f, glos * (p.jez.Ktora == 0 ? .85f : 1.12f) * Random.Range(.93f, 1.07f)); }

    /// <summary>Rozpędzony pojazd przewraca człowieka, powolny tylko go potrąca.</summary>
    bool Potracony(Przechodzien p, Vector3 ja)
    {
        if (rower.Rozbity) return false; if (pieszy.Auto) return PodAutem(p); Vector3 v = rower.Pieszo ? pieszy.Predkosc : rower.PredkoscLiniowa, d = p.transform.position - ja; float dy = d.y; v.y = d.y = 0; if (Mathf.Abs(dy) > 1.3f || v.sqrMagnitude < 2) return false;
        Vector3 os = (rower.Pieszo ? pieszy.transform : rower.transform).forward; float wzdluz = Vector3.Dot(d, os), wBok = (d - os * wzdluz).magnitude; if (wBok > .42f || Mathf.Abs(wzdluz) > (rower.Pieszo ? .45f : 1.05f) || Vector3.Dot(d, v) < 0) return false;
        if (rower.Pieszo || v.magnitude < 2.4f) { if (p.Dymek == "") { Krzyk(p, rower.Pieszo ? "Ej, uważaj!" : "Ej! Patrz, jak jedziesz!"); p.postoj = 1.5f; p.gapi = 1.5f; } return false; }
        Potracenia++; Przewroc(p, v * .8f + Vector3.up * 1.3f, v.magnitude > 7.5f); Dzwiek.Graj("odbicie", p.transform.position, 1, .55f);
        var c = rower.Cialo; if (v.magnitude > 7) rower.Rozbij(c.linearVelocity * .6f); else c.linearVelocity *= .5f;
        policja.Zglos("potrącenie człowieka", p.transform.position); return true;
    }
    public int Potracenia { get; private set; }

    /// <summary>Gracz potrącił kogoś autem: człowiek odlatuje na bok, a auto traci prędkość.</summary>
    bool PodAutem(Przechodzien p)
    {
        var a = pieszy.Auto; Vector3 l = a.transform.InverseTransformPoint(p.transform.position), v = a.Cialo.linearVelocity; if (Mathf.Abs(l.x) > a.szerokosc / 2 + .22f || Mathf.Abs(l.z) > a.dlugosc / 2 + .2f || Mathf.Abs(l.y) > 1.3f) return false;
        float sz = v.magnitude; if (sz < 1.2f) { p.uskok = Mathf.Sign(l.x) * 1.2f; return false; }
        Potracenia++; Przewroc(p, Vector3.ClampMagnitude(v * .45f, 5) + a.transform.right * (Mathf.Sign(l.x) * 1.8f) + Vector3.up * 1.6f, sz > 5); Dzwiek.Graj("odbicie", p.transform.position, 1, .55f); a.Cialo.linearVelocity = v * .55f; policja.Zglos("potrącenie człowieka autem", p.transform.position); return true;
    }

    /// <summary>Przewraca człowieka. Ciężko ranny sam nie wstanie i czeka na karetkę.</summary>
    void Przewroc(Przechodzien p, Vector3 v, bool ciezko = false) { Krzyk(p, Jeden(Krzyki), 1.1f); p.chod.predkosc = 0; p.lezy = Random.Range(2.4f, 3.4f); p.jez.Przewroc(v); if (ciezko && karetka) karetka.Wezwij(p); }

    void Podnies(Przechodzien p, Vector3 ja)
    {
        p.lezy = 0; Vector3 m = p.jez.PozycjaCiala; float kat = p.jez.KatLezenia; p.transform.SetPositionAndRotation(DaneZycia.NaZiemi(m), Quaternion.Euler(0, kat, 0)); p.jez.Podnies();
        // Wraca na chodnik w najbliższym miejscu i ucieka
        Vector2 a = wezly[p.skad], k = wezly[p.cel] - a, q = new Vector2(m.x, m.z) - a; q = a + k * Mathf.Clamp01(Vector2.Dot(q, k) / Mathf.Max(.01f, k.sqrMagnitude)); p.sciezka = new Vector3(q.x, 0, q.y); p.uskok = 0; p.postoj = 1.3f; Uciekaj(p, ja, 11);
    }

    void Uciekaj(Przechodzien p, Vector3 ja, float czas)
    {
        p.strach = czas; Vector2 g = new Vector2(ja.x, ja.z); if ((wezly[p.cel] - g).sqrMagnitude < (wezly[p.skad] - g).sqrMagnitude) (p.cel, p.skad) = (p.skad, p.cel);
    }

    /// <summary>Czy odcinek a-b przechodzi przez stojącego człowieka.</summary>
    public static bool Dotyka(Vector3 a, Vector3 b, Vector3 stopy, float wzrost, float r)
    {
        Vector3 k = b - a; k.y = 0; Vector3 d = stopy - a; d.y = 0; float u = k.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(d, k) / k.sqrMagnitude) : 0, y = Mathf.Lerp(a.y, b.y, u) - stopy.y; return (d - k * u).sqrMagnitude < r * r && y > -.05f && y < wzrost;
    }

    /// <summary>Kamień gracza przeleciał od a do b. Mocny przewraca, słabszy przepłasza.</summary>
    public bool Kamien(Vector3 a, Vector3 b, Vector3 v)
    {
        foreach (var p in ludzie)
        {
            if (!p.gameObject.activeSelf || p.lezy > 0 || !Dotyka(a, b, p.transform.position, 1.65f * p.transform.localScale.y, .32f)) continue; Trafieni++;
            if (v.magnitude > 15) Przewroc(p, v * .16f); else { Krzyk(p, Jeden(Krzyki), 1.1f); p.postoj = .7f; Uciekaj(p, Gracz, 10); }
            policja.Zglos("rzucanie kamieniami w ludzi", p.transform.position); return true;
        }
        return false;
    }
    public int Trafieni { get; private set; }

    /// <summary>Wybuch petardy: najbliżsi się przewracają, dalsi uciekają. Zwraca true, gdy ktoś to widział.</summary>
    public bool Huk(Vector3 gdzie)
    {
        bool ktos = false; int krzyczy = 0;
        foreach (var p in ludzie)
        {
            if (!p.gameObject.activeSelf || p.lezy > 0) continue; Vector3 d = p.transform.position - gdzie; float l = d.magnitude; if (l > 20) continue; ktos |= l < 14; d.y = 0;
            if (l < 2.4f && !Physics.Linecast(gdzie + Vector3.up * .3f, p.transform.position + Vector3.up, DaneZycia.Podloze)) { Trafieni++; Przewroc(p, d.normalized * 2.4f + Vector3.up * 1.6f, l < 1.1f); continue; }
            Uciekaj(p, gdzie, Random.Range(7, 12f)); p.postoj = Random.Range(0, .35f); if (krzyczy++ < 3) Krzyk(p, Jeden(Krzyki));
        }
        return ktos;
    }

    /// <summary>Ludzie w pobliżu zdarzenia uciekają albo przystają i krzyczą.</summary>
    public void Swiadkowie(Vector3 gdzie)
    {
        int krzyczy = 0; foreach (var p in ludzie)
        {
            if (!p.gameObject.activeSelf || p.lezy > 0 || p.strach > 0 || p.dzwoni || (p.transform.position - gdzie).sqrMagnitude > 22 * 22) continue;
            if (Random.value < .5f) Uciekaj(p, Gracz, Random.Range(6, 10f)); else { p.postoj = p.gapi = Random.Range(3, 5f); if (krzyczy++ < 2) Krzyk(p, Jeden(Oburzenie)); }
        }
    }

    /// <summary>Osoba, która zadzwoni na policję: najbliższa spokojna, a jak wszyscy uciekają, to ta najdalej od gracza.</summary>
    public Przechodzien Swiadek(Vector3 gdzie, Vector3 ja)
    {
        Przechodzien naj = null; float ocena = float.MaxValue;
        foreach (var p in ludzie)
        {
            if (!p.gameObject.activeSelf || p.lezy > 0) continue; float d = (p.transform.position - gdzie).magnitude, od = (p.transform.position - ja).magnitude; if (d > 45) continue;
            float o = p.strach > 0 ? 200 - od : d + (od < 5 ? 30 : 0); if (o < ocena) { ocena = o; naj = p; }
        }
        if (naj) { naj.strach = 0; naj.uskok = 0; } return naj;
    }

    /// <summary>Telefon w dłoni dzwoniącego.</summary>
    void LateUpdate()
    {
        foreach (var p in ludzie)
        {
            if (!p.dzwoni || !p.gameObject.activeSelf) continue; var t = p.transform; Vector3 m = p.jez.PrawaDlon.position + (t.up * .07f - t.right * .01f) * t.localScale.y;
            Graphics.DrawMesh(telefon, Matrix4x4.TRS(m, t.rotation * Quaternion.Euler(-22, 0, 8), Vector3.one), material, 0);
        }
    }

    /// <summary>Omijanie stojącego radiowozu i karetki: kierunek kroku w bok; true, gdy maska jest tuż przed człowiekiem i trzeba najpierw zejść na bok.</summary>
    bool Obejdz(Vector3 tu, Vector3 k, out Vector3 obok)
    {
        return Obejdz(policja.radiowoz, tu, k, out obok) || obok == Vector3.zero && karetka && Obejdz(karetka.auto, tu, k, out obok);
    }

    static bool Obejdz(Radiowoz auto, Vector3 tu, Vector3 k, out Vector3 obok)
    {
        obok = Vector3.zero; if (!auto || !auto.gameObject.activeSelf) return false;
        Vector3 l = Quaternion.Inverse(auto.transform.rotation) * (tu - auto.transform.position); if (Mathf.Abs(l.x) > 1.4f || Mathf.Abs(l.z) > 3.6f || Mathf.Abs(l.y) > 2) return false;
        obok = auto.transform.right * (l.x >= 0 ? 1 : -1); obok.y = 0; Vector3 dalej = Quaternion.Inverse(auto.transform.rotation) * (tu + k * .5f - auto.transform.position); return Mathf.Abs(dalej.x) < 1.2f && Mathf.Abs(dalej.z) < 2.8f;
    }

    void Idz(Przechodzien p, Vector3 ja, float dt)
    {
        p.chod.akcja = p.dzwoni ? Akcja.Telefon : Akcja.Brak; if (p.dzwoni) { p.postoj = Mathf.Max(p.postoj, .3f); p.gapi = .3f; }
        var cel = new Vector3(wezly[p.cel].x, 0, wezly[p.cel].y); Vector3 k = cel - p.sciezka; float dl = k.magnitude;
        if (dl < .35f)
        {
            // Na skrzyżowaniu wybiera inną drogę niż ta, którą przyszedł
            var s = sasiedzi[p.cel]; int nowy = p.skad; if (p.strach > 0) { float naj = -1; foreach (int w in s) { float od = (wezly[w] - new Vector2(ja.x, ja.z)).sqrMagnitude; if (od > naj) { naj = od; nowy = w; } } } else if (s.Count > 1) do nowy = s[Random.Range(0, s.Count)]; while (nowy == p.skad);
            p.skad = p.cel; p.cel = nowy; if (Random.value < .02f) p.postoj = Random.Range(3, 8f); return;
        }
        k /= dl; Vector3 bok = Vector3.Cross(Vector3.up, k), tu = p.transform.position;
        // Rozpędzony gracz przejedzie tuż obok: odskok w stronę przeciwną do jego toru
        Vector3 v = rower.Pieszo ? pieszy.Predkosc : rower.PredkoscLiniowa, wzgl = tu - ja; if (Kanaly.Wewnatrz) v = Vector3.zero; v.y = wzgl.y = 0; float szybko = v.magnitude, za = szybko > 1.5f ? Vector3.Dot(wzgl, v) / (szybko * szybko) : -1; bool uwaga = false; if (za < 0 || za > 2) p.ocena = 0;
        if (za > -.15f && za < 1.5f)
        {
            Vector3 mija = wzgl - v * za; float tor = pieszy.Auto ? 2.1f : 1.5f; if (mija.magnitude < tor && p.ocena == 0) p.ocena = pieszy.Auto ? 1 : Random.value < (Vector3.Dot(p.transform.forward, wzgl) < 0 ? .85f : .4f) ? 1 : -1;      // z tyłu nie każdy usłyszy
            if (mija.magnitude < tor && p.ocena > 0)
            {
                uwaga = true; if (Mathf.Abs(p.uskok) < .05f) { Uskoki++; float str = Vector3.Dot(mija, bok); p.uskok = str >= 0 ? .06f : -.06f; }
                p.uskok = Mathf.MoveTowards(p.uskok, Mathf.Sign(p.uskok) * (pieszy.Auto ? 2.4f : 1.7f), (pieszy.Auto ? 4.6f : 3.4f) * dt);
            }
        }
        if (!uwaga) p.uskok = Mathf.MoveTowards(p.uskok, 0, .7f * dt);
        p.postoj -= dt; p.strach -= dt; p.gapi -= dt; float tempo = uwaga ? .3f : p.postoj > 0 ? 0 : p.strach > 0 ? 4.4f : p.tempo; bool stoi = Obejdz(tu, k, out Vector3 obok); if (!stoi) p.sciezka += k * (tempo * dt);
        Vector3 nowe = p.sciezka + bok * (p.odsun + p.uskok); nowe.y = tu.y; Vector3 krok = nowe - tu;
        // Wyrównanie do ścieżki jest stopniowe, więc na zakrętach postać nie przeskakuje
        krok = Vector3.ClampMagnitude(krok, Mathf.Max(tempo * 1.25f, uwaga ? pieszy.Auto ? 4.6f : 3.4f : .8f) * dt); if (stoi) krok = Vector3.zero; if (tempo > 0) krok += obok * (2.5f * dt); nowe = tu + krok;
        if (Physics.Raycast(nowe + Vector3.up * .8f, Vector3.down, out var h, 2.2f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) && h.point.y - tu.y < .3f) nowe.y = Mathf.Lerp(tu.y, h.point.y, 1 - Mathf.Exp(-14 * dt));
        krok.y = 0; float szybkosc = krok.magnitude / dt; p.chod.predkosc = Mathf.Lerp(p.chod.predkosc, szybkosc, 1 - Mathf.Exp(-8 * dt));
        Vector3 patrz = uwaga ? -wzgl.normalized + k : p.gapi > 0 ? -wzgl : szybkosc > .3f ? krok : k; p.transform.SetPositionAndRotation(nowe, Quaternion.Slerp(p.transform.rotation, Quaternion.LookRotation(patrz.sqrMagnitude > .001f ? patrz : k), 1 - Mathf.Exp(-5 * dt)));
    }
}
