using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Wykroczenia gracza i pościg: radiowóz przyjeżdża na sygnale, wysiada dwoje policjantów i goni gracza.
/// Policjant, który widział, jak gracz schodzi do studzienki, idzie za nim do kanału.
/// Złapany gracz trafia na 15 sekund do więzienia, płaci mandat i dostaje wpis do kartoteki. Pościg kończy się też, gdy policja długo go nie widzi.
/// </summary>
public class Policja : MonoBehaviour
{
    public Rower rower; public Jezdziec jezdziec; public Pieszy pieszy; public Gra gra; public Przechodnie przechodnie; public Krzaki krzaki; public Kanaly kanaly; public Petardy petardy; public Przepisy przepisy; public TextAsset json; public Radiowoz radiowoz; public Policjant[] ludzie;
    public enum Stan { Spokoj, Zgloszenie, Poscig, Zatrzymanie, Wiezienie }
    enum Zaloga { Jedzie, Goni, Wraca }

    const float Zasieg = 1.3f, WidziAuto = 75, WidziPieszy = 50, LimitPrzed = 45, LimitPo = 18;
    public Stan Teraz { get; private set; }
    public bool Widzi { get; private set; }
    public float DoUcieczki => Mathf.Max(0, (kontakt ? LimitPo + 2 * Kartoteka : LimitPrzed) - niewidziany);
    public float Kara { get; private set; }
    public string Powod { get; private set; } = "";
    /// <summary>Gracz zatrzymany albo w więzieniu: nie steruje.</summary>
    public bool Trzyma => Teraz == Stan.Zatrzymanie || Teraz == Stan.Wiezienie;
    public bool Poscig => Teraz == Stan.Poscig || Teraz == Stan.Zgloszenie;
    /// <summary>Świadek z telefonem przy uchu albo null, gdy dzwoni ktoś z mieszkania.</summary>
    public Przechodzien Swiadek { get; private set; }
    /// <summary>Co się teraz dzieje, do pokazania graczowi.</summary>
    public string Opis => Teraz == Stan.Zgloszenie ? rozmowa <= 0 ? "Ludzie to widzieli" : Swiadek ? "Świadek dzwoni na policję" : "Ktoś dzwoni z okna na policję"
        : !radiowoz.gameObject.activeSelf ? $"Patrol w drodze: {Mathf.Max(1, Mathf.CeilToInt(przyjazd))} s" : Widzi ? "Widzą cię! Uciekaj" : kontakt ? $"Zgubili cię. Ukryj się: {DoUcieczki:0} s" : $"Szukają cię: {DoUcieczki:0} s";
    /// <summary>Ile razy gracz był ostatnio złapany, 0-5. Z każdym wpisem patrol jedzie szybciej, szuka dłużej, a mandat rośnie.</summary>
    public int Kartoteka { get; private set; }
    public int Mandat { get; private set; }
    const int MaxKartoteka = 5; const float CzystaMinuta = 120, BezPetard = 60; float grzeczny; int slad = -1; float trop;      // slad: studzienka, przez którą policja widziała gracza
    float rozmowa, czeka; bool powiedzial, skuty; Vector3 miejsce;

    Nawigacja ulice, biegowe; readonly List<Vector2> trasa = new List<Vector2>(); readonly Vector3[] szukane = new Vector3[2];
    Zaloga zaloga; Vector3 ostatnio; float niewidziany, odCzynu, oczy, plan, przyjazd, daleko, czasWracania, czasZatrzymania, krzyk, odjazd, kondycja; bool kontakt;
    float CzasKary => float.Parse(Test.Opcja("-kara", "15"), System.Globalization.CultureInfo.InvariantCulture);

    void Start()
    {
        var d = DaneZycia.Wczytaj(json); ulice = new Nawigacja(d.ulice); biegowe = new Nawigacja(d.biegowe);
        for (int i = 0; i < ludzie.Length; i++)
        {
            var j = ludzie[i].GetComponent<Jezdziec>(); j.rower = ludzie[i]; ludzie[i].gameObject.SetActive(true); j.UstawPostac(i); j.SkalaGlowy(.88f); j.UstawKolor(null, Color.black); ludzie[i].gameObject.SetActive(false);
        }
        radiowoz.gameObject.SetActive(false); Policjant.Omijany = rower; Policjant.Gracz = pieszy; Policjant.Kanaly = kanaly; if (gra.Zapisuje) Kartoteka = Mathf.Clamp(PlayerPrefs.GetInt("kartoteka", 0), 0, MaxKartoteka);
        kanaly.Zmiana += (w, _) => { if (Teraz == Stan.Poscig) { trop = 0; slad = Widzi || kontakt && niewidziany < 4 ? w : -1; Debug.Log($"[POLICJA] studzienka {w}, widzi={Widzi}, niewidziany {niewidziany:0.0} s, ślad {slad}"); } };
    }

    /// <summary>Odległość gracza od najbliższego policjanta albo radiowozu.</summary>
    public float DoPolicjanta { get { float d = radiowoz.gameObject.activeSelf ? (radiowoz.transform.position - Gracz).magnitude : 999; foreach (var p in ludzie) if (p.gameObject.activeSelf) d = Mathf.Min(d, (p.transform.position - Gracz).magnitude); return d; } }
    public Vector3 Gracz => rower.Pieszo ? jezdziec.Lezy ? jezdziec.PozycjaCiala + Vector3.down * .15f : pieszy.transform.position : rower.Rozbity ? jezdziec.PozycjaCiala + Vector3.down * .3f : rower.transform.position;
    float SzybkoscGracza => (rower.Pieszo ? pieszy.Predkosc : rower.PredkoscLiniowa).magnitude;

    // ------------------------------------------------------------ wykroczenia

    /// <summary>Gracz coś przeskrobał. Świadkowie przez chwilę mówią policji, gdzie jest.</summary>
    public void Zglos(string czyn, Vector3 gdzie)
    {
        if (Trzyma) return; if (!Powod.Contains(czyn)) Powod = Powod == "" ? czyn : Powod + ", " + czyn;
        przechodnie.Swiadkowie(gdzie); if (Teraz != Stan.Poscig || radiowoz.gameObject.activeSelf) { odCzynu = 0; niewidziany = 0; ostatnio = Gracz; } if (Poscig) return;
        Teraz = Stan.Zgloszenie; miejsce = gdzie; Swiadek = null; rozmowa = 0; czeka = 1.2f; odjazd = 0; gra.Komunikat($"{char.ToUpper(czyn[0])}{czyn.Substring(1)}!", 3); Debug.Log($"[POLICJA] czyn: {czyn}");
    }

    /// <summary>Od razu pościg, bez świadka i czekania (testy).</summary>
    public void Scigaj(string czyn, Vector3 gdzie) { Zglos(czyn, gdzie); if (Teraz == Stan.Zgloszenie) Wyslij(1.5f); }

    /// <summary>Świadek wyjmuje telefon i dzwoni. Gdy go wystraszyć albo przewrócić, rozmowa się urywa i dzwoni ktoś inny.</summary>
    void Zgloszenie(float dt)
    {
        odCzynu += dt;
        if (rozmowa <= 0)
        {
            if ((czeka -= dt) > 0) return; Swiadek = przechodnie.Swiadek(miejsce, Gracz); rozmowa = Swiadek ? 6 : 9; powiedzial = false;
            if (Swiadek) { Swiadek.dzwoni = true; Swiadek.Powiedz("Halo, policja?", 2.6f); } Debug.Log($"[POLICJA] dzwoni {(Swiadek ? "świadek " + Swiadek.name : "ktoś z okna")}"); return;
        }
        if (Swiadek)
        {
            if (!Swiadek.gameObject.activeSelf || Swiadek.lezy > 0 || Swiadek.strach > 0) { Rozlacz(); rozmowa = 0; czeka = 4; gra.Komunikat("Świadek przerwał rozmowę", 2.5f); Debug.Log("[POLICJA] rozmowa przerwana"); return; }
            if (!powiedzial && rozmowa < 3) { powiedzial = true; Swiadek.Powiedz("Osiedle Tysiąclecia, szybko!", 2.6f); }
            // Dopóki świadek widzi gracza, mówi, dokąd on idzie
            Vector3 oko = Swiadek.transform.position + Vector3.up * 1.5f, c = Gracz + Vector3.up; if (!Kanaly.Wewnatrz && (c - oko).sqrMagnitude < 55 * 55 && !Physics.Linecast(oko, c, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) ostatnio = Gracz;
        }
        if ((rozmowa -= dt) <= 0) Wyslij(float.Parse(Test.Opcja("-dojazd", (Random.Range(12f, 22f) - 1.5f * Kartoteka).ToString(System.Globalization.CultureInfo.InvariantCulture)), System.Globalization.CultureInfo.InvariantCulture));
    }

    void Rozlacz() { if (Swiadek) Swiadek.dzwoni = false; Swiadek = null; }

    /// <summary>Dyżurny wysyła patrol; radiowóz dojeżdża po podanym czasie.</summary>
    void Wyslij(float dojazd)
    {
        Rozlacz(); Teraz = Stan.Poscig; kontakt = Widzi = false; przyjazd = dojazd; plan = 0; odjazd = 0; niewidziany = 0; slad = -1; if (dojazd > 3) gra.Komunikat("Patrol dostał zgłoszenie. Masz chwilę, żeby się ukryć", 4); Debug.Log($"[POLICJA] wezwana: {Powod}, dojazd {dojazd:0} s");
    }

    /// <summary>Kamień trafia w policjanta: na chwilę go zatrzymuje.</summary>
    public bool Trafiony(Vector3 a, Vector3 b)
    {
        foreach (var p in ludzie)
        {
            if (!p.gameObject.activeSelf || p.Ogluszony || !Przechodnie.Dotyka(a, b, p.transform.position, 1.8f, .36f)) continue;
            p.Ogluszaj(1.6f); p.Powiedz("Ała! Stój!"); Dzwiek.Graj("krzyk", p.Oko, .8f, .72f); Zglos("napaść na policjanta", p.transform.position); return true;
        }
        return false;
    }

    /// <summary>Petarda przy policjantach ogłusza ich na chwilę.</summary>
    public void Huk(Vector3 gdzie)
    {
        foreach (var p in ludzie) if (p.gameObject.activeSelf && !p.Ogluszony && (p.transform.position - gdzie).sqrMagnitude < 9) { p.Ogluszaj(2.2f); p.Powiedz("Moje uszy!"); Zglos("napaść na policjanta", p.transform.position); }
    }

    /// <summary>Gracz wjechał autem w policjanta.</summary>
    void PodAutem()
    {
        var a = pieszy.Auto; if (!a || a.Cialo.linearVelocity.magnitude < 2) return;
        foreach (var p in ludzie)
        {
            if (!p.gameObject.activeSelf || p.Ogluszony || p.PodZiemia) continue; Vector3 l = a.transform.InverseTransformPoint(p.transform.position); if (Mathf.Abs(l.x) > a.szerokosc / 2 + .3f || Mathf.Abs(l.z) > a.dlugosc / 2 + .3f || Mathf.Abs(l.y) > 1.3f) continue;
            p.Odskocz(a.transform.right * (Mathf.Sign(l.x) * 5)); p.Ogluszaj(2); p.Powiedz("Wariat! Stój!"); Dzwiek.Graj("krzyk", p.Oko, .8f, .72f); a.Cialo.linearVelocity *= .7f; Zglos("napaść na policjanta", p.transform.position);
        }
    }

    // ------------------------------------------------------------ przebieg

    void Update()
    {
        float dt = Time.deltaTime; if (dt <= 0) return; radiowoz.szybko = pieszy.Auto; PodAutem();
        switch (Teraz)
        {
            case Stan.Spokoj:
                if (radiowoz.gameObject.activeSelf) Odjezdzaj(dt);
                if (Kartoteka > 0 && (grzeczny += dt) > CzystaMinuta) { grzeczny = 0; Wpisz(Kartoteka - 1); gra.Komunikat(Kartoteka == 0 ? "Kartoteka czysta. Brawo!" : "Dobre zachowanie: jeden wpis mniej w kartotece", 4); }
                break;
            case Stan.Zgloszenie: Zgloszenie(dt); break;
            case Stan.Poscig: Gon(dt); break;
            case Stan.Zatrzymanie: Skuwaj(dt); break;
            case Stan.Wiezienie: if ((Kara -= Time.unscaledDeltaTime) <= 0) Wypusc(); break;
        }
    }

    void Gon(float dt)
    {
        odCzynu += dt; krzyk -= dt;
        if ((oczy -= dt) <= 0) { oczy = .15f; Widzi = Patrza(); }
        // W kanale słychać bieg, więc po cichu łatwiej zgubić pościg
        if (!Widzi && Kanaly.Wewnatrz && SzybkoscGracza > 3.6f) foreach (var p in ludzie) if (p.gameObject.activeSelf && p.PodZiemia && (p.transform.position - Gracz).sqrMagnitude < 20 * 20) { ostatnio = Gracz; niewidziany = Mathf.Min(niewidziany, 6); break; }
        if (Widzi) { kontakt = true; niewidziany = 0; ostatnio = Gracz; } else if (radiowoz.gameObject.activeSelf) { if (Kanaly.Wewnatrz && slad >= 0 && (trop += dt) < 25 && !ludzie[0].PodZiemia && !ludzie[1].PodZiemia) niewidziany = Mathf.Min(niewidziany, 6); else niewidziany += dt; }      // wiedzą, gdzie zszedł, więc idą po śladzie
        if (!Kanaly.Wewnatrz && odCzynu < 5 && radiowoz.gameObject.activeSelf) ostatnio = Gracz;
        if (DoUcieczki <= 0) { Koniec(); gra.Komunikat("Policja zgubiła trop. Uciekłeś!", 4); Debug.Log("[POLICJA] gracz uciekł"); return; }
        if (!radiowoz.gameObject.activeSelf) { if ((przyjazd -= dt) <= 0) Wezwij(); return; }
        if (zaloga == Zaloga.Jedzie) Jazda(dt); else Pieszo(dt);
    }

    /// <summary>Czy ktoś z policji ma gracza na linii wzroku.</summary>
    bool Patrza()
    {
        Vector3 c = Gracz + Vector3.up * .95f, najblizszy = radiowoz.transform.position; foreach (var p in ludzie) if (p.gameObject.activeSelf && (p.Oko - c).sqrMagnitude < (najblizszy - c).sqrMagnitude) najblizszy = p.Oko;
        // Krzaki kryją, o ile nikt nie stoi tuż obok i nikt przed chwilą nie patrzył z bliska
        bool wKrzakach = krzaki.Schowany && !(Widzi && (c - najblizszy).sqrMagnitude < 144); bool Widac(Vector3 oko, float zasieg) => (c - oko).sqrMagnitude < (wKrzakach ? Krzaki.Blisko * Krzaki.Blisko : 1e9f) && (c - oko).sqrMagnitude < zasieg * zasieg && !Physics.Linecast(oko, c, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);
        if (!Kanaly.Wewnatrz && radiowoz.gameObject.activeSelf && zaloga == Zaloga.Jedzie && Widac(radiowoz.Oko, WidziAuto)) return true;
        foreach (var p in ludzie) if (p.gameObject.activeSelf && p.PodZiemia == Kanaly.Wewnatrz && Widac(p.Oko, WidziPieszy)) return true;
        return false;
    }

    /// <summary>Radiowóz pojawia się na ulicy poza wzrokiem gracza, 60-130 metrów od niego.</summary>
    void Wezwij()
    {
        int doo = ulice.Najblizszy(ostatnio), naj = -1; float ocena = float.MaxValue; var kam = Camera.main; przyjazd = 1;
        for (int i = 0; i < 14; i++)
        {
            int w = ulice.Losowy(ostatnio, 60, 130); if (w < 0) break; Vector3 p = DaneZycia.NaZiemi(new Vector3(ulice.Punkty[w].x, 0, ulice.Punkty[w].y)) + Vector3.up; Vector3 e = kam.WorldToViewportPoint(p);
            bool widoczny = e.z > 0 && e.x > -.1f && e.x < 1.1f && !Physics.Linecast(kam.transform.position, p, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);
            if (!ulice.Trasa(w, doo, trasa) || trasa.Count < 4) continue; float dl = 0; for (int j = 1; j < trasa.Count; j++) dl += (trasa[j] - trasa[j - 1]).magnitude; dl += widoczny ? 400 : 0; if (dl < ocena) { ocena = dl; naj = w; }
        }
        // Gracz jest daleko od ulic: auto rusza z ulicy najbliższej miejscu zdarzenia
        if (naj < 0) naj = ulice.Losowy(new Vector3(ulice.Punkty[doo].x, 0, ulice.Punkty[doo].y), 50, 140);
        if (naj < 0 || !ulice.Trasa(naj, doo, trasa) || trasa.Count < 2) return;
        radiowoz.Postaw(trasa); radiowoz.Wlacz(true); radiowoz.Ucisz(false); radiowoz.Zaloga(true); zaloga = Zaloga.Jedzie; plan = 1; Debug.Log($"[POLICJA] radiowóz rusza, odległość {(radiowoz.transform.position - Gracz).magnitude:0}");
    }

    void Jazda(float dt)
    {
        Vector3 tu = radiowoz.transform.position; float odl = Vector3.Distance(tu, ostatnio); radiowoz.Stoj = Widzi && odl < 15 && SzybkoscGracza < 6;
        if ((plan -= dt) <= 0)
        {
            plan = 1.2f; bool szuka = !Widzi && odl < 22 && niewidziany > 4; int c = szuka ? radiowoz.NaMiejscu ? ulice.Losowy(ostatnio, 15, 60) : -1 : ulice.Najblizszy(ostatnio);
            if (c >= 0 && ulice.Trasa(ulice.Najblizszy(tu + radiowoz.transform.forward * 3), c, trasa) && trasa.Count > 1) radiowoz.Jedz(trasa);
        }
        bool koniecDrogi = radiowoz.NaMiejscu && odl < 170 && !(Widzi && SzybkoscGracza > 8);
        bool zastawiony = radiowoz.Zablokowany > 1.5f && radiowoz.Zablokowany < 4 && odl < 60, objazd = odCzynu > 2 && niewidziany < 6 && odl < 55 && radiowoz.Zostalo > 2.5f * odl + 30 && SzybkoscGracza < 7;      // drogą byłoby dużo dalej niż pieszo
        if (objazd) radiowoz.Stoj = true; if ((radiowoz.Stoj || koniecDrogi || zastawiony || objazd) && radiowoz.Predkosc < .4f) Wysiadz();
    }

    void Wysiadz()
    {
        zaloga = Zaloga.Goni; daleko = 0; kondycja = 9; radiowoz.Stoj = true; radiowoz.Ucisz(true); radiowoz.Zaloga(false); var t = radiowoz.transform; Dzwiek.Graj("drzwi", t.position, .8f);
        for (int i = 0; i < ludzie.Length; i++) { Vector3 p = t.position + t.right * (i == 0 ? -1.35f : 1.35f) + t.forward * .3f; ludzie[i].Postaw(DaneZycia.NaZiemi(p), t.eulerAngles.y + (i == 0 ? -90 : 90)); szukane[i] = ostatnio; }
        ludzie[0].Powiedz("Stój! Policja!"); Dzwiek.Graj("gwizdek", t.position, .8f); krzyk = 4; Debug.Log($"[POLICJA] wysiadają, do gracza {(t.position - Gracz).magnitude:0} m");
    }

    Nawigacja SiecDla(Policjant p) => p.PodZiemia ? kanaly.Siec : biegowe;

    /// <summary>Policjant zmienia poziom: schodzi za graczem do kanału albo wraca na górę. Drugi pilnuje na powierzchni.</summary>
    bool Przechodzi(Policjant p, int i, bool wraca, float dt)
    {
        int w = -1; if (p.PodZiemia) { if (!Kanaly.Wewnatrz || wraca) w = !wraca && slad >= 0 ? slad : kanaly.NajblizszaDrabina(p.transform.position); }
        else if (Kanaly.Wewnatrz && !wraca && slad >= 0 && (i == 0 || !ludzie[0].gameObject.activeSelf)) w = slad;
        if (w < 0) return false; if (!p.Idz(SiecDla(p), p.PodZiemia ? kanaly.Drabina(w) : kanaly.Gora(w), 5.6f, p.PodZiemia ? .9f : 1.9f, dt) && p.przyWlazie <= 0) return true;
        if (p.przyWlazie <= 0) { kanaly.Otworz(w); if (!p.PodZiemia) p.Powiedz("Do kanału! Schodzę!", 2.5f); } if ((p.przyWlazie += dt) < 1.1f) return true;
        bool dol = !p.PodZiemia; p.Postaw(dol ? Vector3.Lerp(kanaly.Drabina(w), new Vector3(kanaly.Gora(w).x, kanaly.Drabina(w).y, kanaly.Gora(w).z), .3f) + Vector3.up * .05f : DaneZycia.NaZiemi(kanaly.Gora(w)), p.transform.eulerAngles.y, dol); szukane[i] = ostatnio; niewidziany = Mathf.Min(niewidziany, 8); Debug.Log($"[POLICJA] policjant {i} {(dol ? "schodzi do kanału" : "wychodzi na górę")}, do gracza {(p.transform.position - Gracz).magnitude:0} m"); return true;
    }

    void Pieszo(float dt)
    {
        bool wraca = zaloga == Zaloga.Wraca; int wAucie = 0;
        for (int i = 0; i < ludzie.Length; i++)
        {
            var p = ludzie[i]; if (!p.gameObject.activeSelf) { wAucie++; continue; } float d = Vector3.Distance(p.transform.position, Gracz);
            if (Zlapany(p)) { Zatrzymaj(p); return; }
            if (Przechodzi(p, i, wraca, dt)) { if (wraca && czasWracania > 9) p.gameObject.SetActive(false); continue; }
            if (wraca)
            {
                Vector3 drzwi = radiowoz.transform.position + radiowoz.transform.right * (i == 0 ? -1.4f : 1.4f);
                if (p.Idz(biegowe, drzwi, 5.4f, 1, dt) || czasWracania > 9) p.gameObject.SetActive(false); continue;
            }
            // Na początku sprint, potem bieg; szukając zagląda w okolice ostatniego miejsca
            float v = kondycja > 0 ? 6.3f : 5.3f; if (Widzi || odCzynu < 5) szukane[i] = ostatnio + (d > 9 ? Vector3.Cross(Vector3.up, (ostatnio - p.transform.position).normalized) * (i == 0 ? 1.2f : -1.2f) : Vector3.zero);
            if (p.Idz(SiecDla(p), szukane[i], Widzi ? v : p.PodZiemia ? 4.8f : 4, Widzi ? .6f : 1.5f, dt) && !Widzi) { var siec = SiecDla(p); int w = siec.Losowy(ostatnio, 4, 26); if (w >= 0) { var gdzie = new Vector3(siec.Punkty[w].x, 0, siec.Punkty[w].y); if (p.PodZiemia) gdzie.y = kanaly.Dno(gdzie); else gdzie = DaneZycia.NaZiemi(gdzie); szukane[i] = gdzie; } }
        }
        if (Widzi) kondycja -= dt; else kondycja = Mathf.Min(9, kondycja + dt * .5f);
        if (Widzi && krzyk <= 0) { krzyk = Random.Range(5, 9f); var p = ludzie[Random.Range(0, 2)]; if (p.gameObject.activeSelf) { p.Powiedz(Random.value < .5f ? "Policja! Stać!" : "Zatrzymaj się!"); Dzwiek.Graj("krzyk", p.Oko, .7f, .7f); } }
        if (wraca)
        {
            czasWracania += dt; if (wAucie < ludzie.Length) return;
            zaloga = Zaloga.Jedzie; radiowoz.Stoj = false; radiowoz.Ucisz(false); radiowoz.Zaloga(true); plan = 0; Dzwiek.Graj("drzwi", radiowoz.transform.position, .8f); return;
        }
        if (Kanaly.Wewnatrz) { daleko = 0; return; }
        // Gracz odjechał, a autem da się podjechać bliżej: z powrotem do radiowozu
        Vector2 q = Nawigacja.Plasko(ostatnio); float autem = (ulice.Punkty[ulice.Najblizszy(ostatnio)] - q).magnitude; float pieszych = float.MaxValue; foreach (var p in ludzie) pieszych = Mathf.Min(pieszych, (Nawigacja.Plasko(p.transform.position) - q).magnitude);
        float stad = (Nawigacja.Plasko(radiowoz.transform.position) - q).magnitude; daleko = pieszych > 30 && autem < pieszych - 12 && autem < stad - 15 ? daleko + dt : 0; if (daleko > 1.5f && !BliskoDroga(stad)) daleko = 0; if (daleko > 1.5f) { zaloga = Zaloga.Wraca; czasWracania = 0; }
    }

    /// <summary>Czy droga ulicami do gracza nie jest wielkim objazdem.</summary>
    bool BliskoDroga(float wProstej)
    {
        if (!ulice.Trasa(ulice.Najblizszy(radiowoz.transform.position), ulice.Najblizszy(ostatnio), trasa)) return false;
        float dl = 0; for (int i = 1; i < trasa.Count; i++) dl += (trasa[i] - trasa[i - 1]).magnitude; return dl < 2.2f * wProstej + 25;
    }

    bool Zlapany(Policjant p)
    {
        if (p.Ogluszony || p.PodZiemia != Kanaly.Wewnatrz || kanaly.Trwa) return false; Vector3 d = Gracz - p.transform.position; float dy = Mathf.Abs(d.y); d.y = 0; return dy < 1.5f && d.magnitude < Zasieg + (pieszy.Auto ? 1.1f : rower.Pieszo ? 0 : .3f) && (rower.Pieszo || rower.Rozbity || SzybkoscGracza < 3.5f);
    }

    // ------------------------------------------------------------ zatrzymanie i więzienie

    void Zatrzymaj(Policjant p)
    {
        Teraz = Stan.Zatrzymanie; czasZatrzymania = 6; skuty = false; p.Powiedz("Na ziemię!", 2); Dzwiek.Graj("krzyk", p.Oko, .9f, .7f);
        // Policjant ściąga gracza z pojazdu i kładzie na chodniku
        if (pieszy.Auto) pieszy.WysiadzZAuta(true); Vector3 od = Gracz - p.transform.position; od.y = 0; od = od.normalized * 1.7f + Vector3.up * .5f; if (rower.Pieszo) jezdziec.Przewroc(od + pieszy.Predkosc * .4f); else if (!rower.Rozbity) rower.Rozbij(od + rower.PredkoscLiniowa * .5f);
        gra.Zatrzymany(); Debug.Log($"[POLICJA] zatrzymany za: {Powod}");
    }

    /// <summary>Gracz leży, policjanci stają po obu stronach i zakładają kajdanki.</summary>
    void Skuwaj(float dt)
    {
        Vector3 g = Gracz; float kat = jezdziec.KatLezenia; for (int i = 0; i < ludzie.Length; i++) if (ludzie[i].gameObject.activeSelf && ludzie[i].PodZiemia == Kanaly.Wewnatrz) ludzie[i].Idz(SiecDla(ludzie[i]), g + Quaternion.Euler(0, kat + (i == 0 ? 90 : -90), 0) * Vector3.forward * .62f, 3.5f, .3f, dt, g);
        czasZatrzymania -= dt; if (!skuty && czasZatrzymania < 3.4f) { skuty = true; Policjant p = ludzie.Where(x => x.gameObject.activeSelf).OrderBy(x => (x.transform.position - g).sqrMagnitude).FirstOrDefault(); if (p) p.Powiedz("Mam cię! Jesteś zatrzymany.", 3); Dzwiek.Graj("kajdanki", g + Vector3.up * .3f, 1); }
        if (czasZatrzymania < 0) Zamknij();
    }

    void Zamknij()
    {
        if (jezdziec.Lezy) jezdziec.Podnies(); Teraz = Stan.Wiezienie; Kara = CzasKary; grzeczny = 0;
        // Konsekwencje: mandat w punktach, petardy w depozycie i wpis do kartoteki
        Wpisz(Mathf.Min(MaxKartoteka, Kartoteka + 1)); Mandat = gra.Ukaraj(100 * Kartoteka); petardy.Zabierz(Kara + BezPetard); radiowoz.Wlacz(false); radiowoz.gameObject.SetActive(false); foreach (var p in ludzie) p.gameObject.SetActive(false); Dzwiek.Graj("krata", Camera.main.transform.position, 1); Debug.Log($"[POLICJA] więzienie {Kara:0} s");
    }

    void Wpisz(int ile) { Kartoteka = ile; if (gra.Zapisuje) { PlayerPrefs.SetInt("kartoteka", ile); PlayerPrefs.Save(); } }

    void Wypusc() { Teraz = Stan.Spokoj; Powod = ""; gra.Wolny(); Debug.Log("[POLICJA] wypuszczony"); }

    void Koniec()
    {
        Teraz = Stan.Spokoj; Powod = ""; Widzi = false; odjazd = 0; plan = 0; czasWracania = 0; radiowoz.Wlacz(false);
    }

    /// <summary>Po pościgu policjanci wracają do auta i odjeżdżają; znikają dopiero daleko od gracza.</summary>
    void Odjezdzaj(float dt)
    {
        odjazd += dt; bool ktos = false;
        for (int i = 0; i < ludzie.Length; i++)
        {
            var p = ludzie[i]; if (!p.gameObject.activeSelf) continue; ktos = true; if (p.PodZiemia && odjazd <= 40) { Przechodzi(p, i, true, dt); continue; }
            if (p.Idz(biegowe, radiowoz.transform.position + radiowoz.transform.right * (i == 0 ? -1.4f : 1.4f), 2.6f, 1, dt) || odjazd > 40) p.gameObject.SetActive(false);
        }
        if (ktos) return; zaloga = Zaloga.Jedzie; radiowoz.Stoj = false; radiowoz.Zaloga(true);
        if ((plan -= dt) <= 0) { plan = 8; int c = ulice.Losowy(radiowoz.transform.position, 120, 240); if (c >= 0 && radiowoz.NaMiejscu | odjazd < 60 && ulice.Trasa(ulice.Najblizszy(radiowoz.transform.position + radiowoz.transform.forward * 3), c, trasa) && trasa.Count > 1) radiowoz.Jedz(trasa); }
        float d = (radiowoz.transform.position - Gracz).magnitude; if (d > 95 || d > 45 && odjazd > 70) radiowoz.gameObject.SetActive(false);
    }
}
