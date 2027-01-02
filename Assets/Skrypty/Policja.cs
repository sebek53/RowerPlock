using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Wykroczenia gracza i pościg: radiowóz przyjeżdża na sygnale, wysiada dwoje policjantów i goni gracza.
/// Policjant, który widział, jak gracz schodzi do studzienki, idzie za nim do kanału.
/// Co jakiś czas po osiedlu krąży patrol, pieszy albo w aucie. Gdy sam zobaczy wykroczenie, rusza od razu, bez telefonu od świadka.
/// W pościgu jeden goni, a drugi zachodzi drogę. Po zgubieniu gracza sprawdzają, dokąd biegł i gdzie mógł się schować, i nasłuchują.
/// Złapany gracz trafia na 15 sekund do więzienia, płaci mandat i dostaje wpis do kartoteki. Pościg kończy się też, gdy policja długo go nie widzi.
/// </summary>
public class Policja : MonoBehaviour
{
    public Rower rower; public Jezdziec jezdziec; public Pieszy pieszy; public Gra gra; public Przechodnie przechodnie; public Krzaki krzaki; public Kanaly kanaly; public Petardy petardy; public Przepisy przepisy; public TextAsset json; public Radiowoz radiowoz; public Policjant[] ludzie;
    public enum Stan { Spokoj, Zgloszenie, Poscig, Zatrzymanie, Wiezienie }
    enum Zaloga { Jedzie, Goni, Wraca }

    const float Zasieg = 1.3f, WidziAuto = 75, WidziPieszy = 50, LimitPrzed = 45, LimitPo = 22;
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
    public string Opis => pieszy.WKoronie && Widzi && Teraz == Stan.Poscig && !radiowozJedzie ? "Stoją pod drzewem" : Teraz == Stan.Zgloszenie ? rozmowa <= 0 ? "Ludzie to widzieli" : Swiadek ? "Świadek dzwoni na policję" : "Ktoś dzwoni z okna na policję"
        : !radiowoz.gameObject.activeSelf && !Pieszych ? $"Patrol w drodze: {Mathf.Max(1, Mathf.CeilToInt(przyjazd))} s" : Widzi ? "Widzą cię! Uciekaj" : kontakt ? $"Zgubili cię. Ukryj się: {DoUcieczki:0} s" : $"Szukają cię: {DoUcieczki:0} s";
    /// <summary>Ile razy gracz był ostatnio złapany, 0-5. Z każdym wpisem patrol jedzie szybciej, szuka dłużej, a mandat rośnie.</summary>
    public int Kartoteka { get; private set; }
    public int Mandat { get; private set; }
    const int MaxKartoteka = 5; const float CzystaMinuta = 120, BezPetard = 60; float grzeczny; int slad = -1; float trop;      // slad: studzienka, przez którą policja widziała gracza
    float rozmowa, czeka; bool powiedzial, skuty; Vector3 miejsce;

    Nawigacja ulice, biegowe; readonly List<Vector2> trasa = new List<Vector2>(); readonly Vector3[] szukane = new Vector3[2];
    Zaloga zaloga; Vector3 ostatnio; float niewidziany, odCzynu, oczy, plan, przyjazd, daleko, czasWracania, czasZatrzymania, krzyk, odjazd, kondycja; bool kontakt;
    float CzasKary => float.Parse(Test.Opcja("-kara", "15"), System.Globalization.CultureInfo.InvariantCulture);

    void Start()
    { PilnujBlokow();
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
    Vector3 RuchGracza => rower.Pieszo ? pieszy.Predkosc : rower.PredkoscLiniowa;
    float SzybkoscGracza => RuchGracza.magnitude;
    bool Pieszych => ludzie[0].gameObject.activeSelf || ludzie[1].gameObject.activeSelf;
    bool radiowozJedzie => radiowoz.gameObject.activeSelf && zaloga == Zaloga.Jedzie;

    // ------------------------------------------------------------ wykroczenia

    /// <summary>Gracz coś przeskrobał. Świadkowie przez chwilę mówią policji, gdzie jest.</summary>
    public void Zglos(string czyn, Vector3 gdzie)
    {
        if (gra.sluzba.Trwa) { gra.sluzba.Skarga(czyn); return; } if (Trzyma) return; bool naOczach = Teraz == Stan.Spokoj && (Pieszych || radiowoz.gameObject.activeSelf) && Patrza(); if (!Powod.Contains(czyn)) Powod = Powod == "" ? czyn : Powod + ", " + czyn;
        przechodnie.Swiadkowie(gdzie); if (Teraz != Stan.Poscig || radiowoz.gameObject.activeSelf) { odCzynu = 0; niewidziany = 0; ostatnio = Gracz; } if (Poscig) return;
        if (naOczach || patrol != Patrol.Brak && !Kanaly.Wewnatrz && (policjanciGdzie - gdzie).sqrMagnitude < 30 * 30) { Przejmij(czyn, naOczach, naOczach ? "Patrol to widział" : "Patrol to usłyszał"); return; }
        Teraz = Stan.Zgloszenie; miejsce = gdzie; Swiadek = null; rozmowa = 0; czeka = 1.2f; odjazd = 0; gra.Komunikat($"{char.ToUpper(czyn[0])}{czyn.Substring(1)}!", 3); Debug.Log($"[POLICJA] czyn: {czyn}");
    }

    /// <summary>Patrol, który jest na osiedlu, sam zajmuje się sprawą: widział, usłyszał albo dostał wezwanie przez radio.</summary>
    void Przejmij(string czyn, bool widzi, string skad)
    {
        Teraz = Stan.Poscig; kontakt = Widzi = byloWidac = widzi; reakcja = 1; niewidziany = odCzynu = plan = odjazd = 0; slad = -1; ostatnio = Gracz; sprawdzone.Clear(); krzyk = 3; radiowoz.patrol = false; patrol = Patrol.Brak; kondycja = 9; daleko = 0; gra.Komunikat($"{char.ToUpper(czyn[0])}{czyn.Substring(1)}! {skad}", 3.5f);
        if (Pieszych) { zaloga = Zaloga.Goni; for (int i = 0; i < 2; i++) szukane[i] = ostatnio; var p = ludzie[0].gameObject.activeSelf ? ludzie[0] : ludzie[1]; p.Powiedz(widzi ? "Ej! Stój, policja!" : "Co tam się dzieje? Sprawdzamy"); Dzwiek.Graj("gwizdek", p.Oko, .8f); }
        else { zaloga = Zaloga.Jedzie; radiowoz.Stoj = false; radiowoz.Wlacz(true); radiowoz.Ucisz(false); radiowoz.Zaloga(true); }
        Debug.Log($"[POLICJA] patrol, widzi={widzi}: {czyn}, pieszo={Pieszych}");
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
        Rozlacz(); if (patrol != Patrol.Brak && (policjanciGdzie - ostatnio).magnitude < 170) { Przejmij(Powod, false, "Zgłoszenie przyjął patrol na osiedlu"); return; } patrol = Patrol.Brak; radiowoz.patrol = false;
        Teraz = Stan.Poscig; kontakt = Widzi = false; byloWidac = false; sprawdzone.Clear(); przyjazd = dojazd; plan = 0; odjazd = 0; niewidziany = 0; slad = -1; if (dojazd > 3) gra.Komunikat("Patrol dostał zgłoszenie. Masz chwilę, żeby się ukryć", 4); Debug.Log($"[POLICJA] wezwana: {Powod}, dojazd {dojazd:0} s");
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
        float dt = Time.deltaTime; if (dt <= 0) return; Klatka_.zajeta = ludzie[0].gameObject.activeSelf && ludzie[0].strefa != Klatka.Strefa.Dwor || ludzie[1].gameObject.activeSelf && ludzie[1].strefa != Klatka.Strefa.Dwor; radiowoz.szybko = pieszy.Auto; PodAutem();
        switch (Teraz)
        {
            case Stan.Spokoj:
                if (patrol != Patrol.Brak) Patroluj(dt); else if (radiowoz.gameObject.activeSelf) Odjezdzaj(dt); else if (Pieszych) { patrol = Patrol.Pieszy; czasPatrolu = 20; } else if ((doPatrolu -= dt) <= 0) ZacznijPatrol();
                if (Kartoteka > 0 && (grzeczny += dt) > CzystaMinuta) { grzeczny = 0; Wpisz(Kartoteka - 1); gra.Komunikat(Kartoteka == 0 ? "Kartoteka czysta. Brawo!" : "Dobre zachowanie: jeden wpis mniej w kartotece", 4); }
                break;
            case Stan.Zgloszenie: if (patrol != Patrol.Brak) Patroluj(dt); Zgloszenie(dt); break;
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
        if (Widzi) { kontakt = true; niewidziany = 0; ostatnio = Gracz; kierunek = RuchGracza; kierunek.y = 0; if (sprawdzone.Count > 0) sprawdzone.Clear(); } else if (radiowoz.gameObject.activeSelf || Pieszych) { if (Kanaly.Wewnatrz && slad >= 0 && (trop += dt) < 25 && !ludzie[0].PodZiemia && !ludzie[1].PodZiemia) niewidziany = Mathf.Min(niewidziany, 6); else niewidziany += dt; }      // wiedzą, gdzie zszedł, więc idą po śladzie
        if (!Kanaly.Wewnatrz && odCzynu < 5 && (radiowoz.gameObject.activeSelf || Pieszych)) ostatnio = Gracz;
        if (sladKlatki && Klatka.Gdzie != Klatka.Strefa.Dwor && (czasKlatki += dt) < 45) niewidziany = Mathf.Min(niewidziany, 6);       // wiedzą, że jest w bloku
        if (!Widzi) Nasluchuj();
        if (DoUcieczki <= 0) { Koniec(); gra.Komunikat("Policja zgubiła trop. Uciekłeś!", 4); Debug.Log("[POLICJA] gracz uciekł"); return; }
        if (!radiowoz.gameObject.activeSelf && !Pieszych) { if ((przyjazd -= dt) <= 0) Wezwij(); return; }
        if (zaloga == Zaloga.Jedzie) Jazda(dt); else Pieszo(dt);
    }

    /// <summary>Czy ktoś z policji ma gracza na linii wzroku.</summary>
    bool Patrza()
    {
        Vector3 c = Gracz + Vector3.up * (pieszy.Kuca ? .5f : .95f), najblizszy = radiowoz.transform.position; foreach (var p in ludzie) if (p.gameObject.activeSelf && (p.Oko - c).sqrMagnitude < (najblizszy - c).sqrMagnitude) najblizszy = p.Oko;
        // Krzaki kryją, o ile nikt nie stoi tuż obok i nikt przed chwilą nie patrzył z bliska
        bool wKrzakach = (krzaki.Schowany || pieszy.WKoronie) && !(Widzi && (c - najblizszy).sqrMagnitude < 144); bool Widac(Vector3 oko, float zasieg) => (c - oko).sqrMagnitude < (wKrzakach ? Krzaki.Blisko * Krzaki.Blisko : 1e9f) && (c - oko).sqrMagnitude < zasieg * zasieg && !Physics.Linecast(oko, c, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);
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
        radiowoz.patrol = false; radiowoz.Postaw(trasa); radiowoz.Wlacz(true); radiowoz.Ucisz(false); radiowoz.Zaloga(true); zaloga = Zaloga.Jedzie; plan = 1; Debug.Log($"[POLICJA] radiowóz rusza, odległość {(radiowoz.transform.position - Gracz).magnitude:0}");
    }

    void Jazda(float dt)
    {
        Vector3 tu = radiowoz.transform.position; float odl = Vector3.Distance(tu, ostatnio); radiowoz.Stoj = Widzi && odl < 15 && SzybkoscGracza < 6;
        if ((plan -= dt) <= 0)
        {
            plan = 1.2f; bool szuka = !Widzi && odl < 22 && niewidziany > 4; int c = szuka ? radiowoz.NaMiejscu ? ulice.Losowy(ostatnio, 15, 60) : -1 : ulice.Najblizszy(ostatnio + (Widzi && SzybkoscGracza > 5 && odl < 60 ? RuchGracza * 2 : Vector3.zero));      // rozpędzonemu zajeżdża drogę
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
        if (reakcja > 0) { reakcja -= dt; foreach (var p in ludzie) if (p.gameObject.activeSelf) p.Idz(SiecDla(p), p.transform.position, 0, 1, dt, Gracz); return; }        // zanim ruszą, muszą się zorientować
        bool wraca = zaloga == Zaloga.Wraca; int wAucie = 0;
        for (int i = 0; i < ludzie.Length; i++)
        {
            var p = ludzie[i]; if (!p.gameObject.activeSelf) { wAucie++; continue; } float d = Vector3.Distance(p.transform.position, Gracz);
            if (Zlapany(p)) { Zatrzymaj(p); return; }
            if (WBloku(p, i, wraca, dt)) { if (wraca && czasWracania > 9) p.gameObject.SetActive(false); continue; }
            if (Przechodzi(p, i, wraca, dt)) { if (wraca && czasWracania > 9) p.gameObject.SetActive(false); continue; }
            if (wraca)
            {
                Vector3 drzwi = radiowoz.transform.position + radiowoz.transform.right * (i == 0 ? -1.4f : 1.4f);
                if (p.Idz(biegowe, drzwi, 5.4f, 1, dt) || czasWracania > 9) p.gameObject.SetActive(false); continue;
            }
            // Na początku sprint, potem bieg; szukając zagląda w okolice ostatniego miejsca
            float v = kondycja > 0 ? 6.3f : 5.3f; if (Widzi || odCzynu < 5) szukane[i] = Cel(p, i, d);
            if (p.Idz(SiecDla(p), szukane[i], Widzi ? v : p.PodZiemia ? 4.8f : 4, Widzi ? .6f : 1.5f, dt) && !Widzi && odCzynu >= 5) szukane[i] = NastepneMiejsce(p, i);
        }
        if (Widzi) kondycja -= dt; else kondycja = Mathf.Min(9, kondycja + dt * .5f);
        if (byloWidac && !Widzi && krzyk < 3) { var p = ludzie.FirstOrDefault(x => x.gameObject.activeSelf); if (p) { krzyk = 5; p.Powiedz(pieszy.WKoronie || krzaki.Schowany ? "Gdzieś tu się schował" : "Zgubiłem go! Sprawdź tamtą stronę"); } for (int i = 0; i < 2; i++) szukane[i] = ostatnio + Vector3.ClampMagnitude(kierunek * (i == 0 ? 1.2f : 2.6f), i == 0 ? 7 : 15); } byloWidac = Widzi;      // najpierw tam, dokąd biegł
        if (PodDrzewem(dt)) return;
        if (Widzi && krzyk <= 0) { krzyk = Random.Range(5, 9f); var p = ludzie[Random.Range(0, 2)]; if (p.gameObject.activeSelf) { p.Powiedz(Random.value < .5f ? "Policja! Stać!" : "Zatrzymaj się!"); Dzwiek.Graj("krzyk", p.Oko, .7f, .7f); } }
        if (wraca)
        {
            czasWracania += dt; if (wAucie < ludzie.Length) return;
            zaloga = Zaloga.Jedzie; radiowoz.Stoj = false; radiowoz.Ucisz(false); radiowoz.Zaloga(true); plan = 0; Dzwiek.Graj("drzwi", radiowoz.transform.position, .8f); return;
        }
        if (Kanaly.Wewnatrz || Klatka.Gdzie != Klatka.Strefa.Dwor) { daleko = 0; return; }
        if (!radiowoz.gameObject.activeSelf)
        {
            // Pieszy patrol nie ma auta: gdy gracz odjedzie, wzywa radiowóz przez radio
            bool uciekl = ludzie.All(p => !p.gameObject.activeSelf || (p.transform.position - ostatnio).magnitude > 32); daleko = uciekl ? daleko + dt : 0; if (daleko < 2.5f) return;
            var r = ludzie.FirstOrDefault(p => p.gameObject.activeSelf); if (daleko - dt < 2.5f && r) { r.Powiedz("Radiowóz na Tysiąclecia! Ucieka!", 3); gra.Komunikat("Patrol wezwał radiowóz", 3); }
            if (daleko > 6) { foreach (var p in ludzie) p.gameObject.SetActive(false); przyjazd = 3; zaloga = Zaloga.Jedzie; daleko = 0; } return;
        }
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

    // ------------------------------------------------------------ myślenie

    readonly List<Vector3> sprawdzone = new List<Vector3>(); Vector3 kierunek; bool byloWidac; float podDrzewem, reakcja;

    /// <summary>Pierwszy biegnie prosto na gracza, drugi tam, gdzie gracz będzie za chwilę.</summary>
    Vector3 Cel(Policjant p, int i, float d)
    {
        if (i == 0 && ludzie[1].gameObject.activeSelf || d < 5 || !Widzi || Kanaly.Wewnatrz) return ostatnio; Vector3 c = ostatnio + Vector3.ClampMagnitude(RuchGracza * Mathf.Min(3, d / 6), 18); return i == 0 ? Vector3.Lerp(ostatnio, c, .4f) : DaneZycia.NaZiemi(c);
    }

    /// <summary>Gdzie teraz szukać: krzaki w pobliżu śladu, a potem chodniki w stronę, w którą gracz uciekał. Dwaj policjanci nie sprawdzają tego samego.</summary>
    Vector3 NastepneMiejsce(Policjant p, int i)
    {
        sprawdzone.Add(p.transform.position); Vector3 slad = ostatnio + Vector3.ClampMagnitude(kierunek * 2, 12); bool Nowe(Vector3 c) => !sprawdzone.Any(s => (s - c).sqrMagnitude < 16) && (szukane[1 - i] - c).sqrMagnitude > 25;
        if (!p.PodZiemia && Random.value < .5f + .08f * Kartoteka)
        {
            Vector3? naj = null; float ocena = 26; foreach (var k in krzaki.Kepy) { float o = (k - slad).magnitude + .3f * (k - p.transform.position).magnitude; if (o < ocena && Nowe(k)) { ocena = o; naj = k; } }
            if (naj is Vector3 kepa) { if (krzyk <= 0) { krzyk = 5; p.Powiedz("Sprawdzę w krzakach"); } Debug.Log($"[POLICJA] policjant {i} sprawdza krzaki {(kepa - ostatnio).magnitude:0} m od śladu"); return kepa; }
        }
        var siec = SiecDla(p); Vector3 wybrane = ostatnio; float najlepsza = float.MaxValue;
        for (int proba = 0; proba < 6; proba++)
        {
            int w = siec.Losowy(ostatnio, 4, 28); if (w < 0) break; var c = new Vector3(siec.Punkty[w].x, 0, siec.Punkty[w].y); c = p.PodZiemia ? new Vector3(c.x, kanaly.Dno(c), c.z) : DaneZycia.NaZiemi(c);
            float o = (c - slad).magnitude + (Nowe(c) ? 0 : 30) + Random.Range(0, 6f); if (o < najlepsza) { najlepsza = o; wybrane = c; }
        }
        return wybrane;
    }

    /// <summary>Bieg słychać z kilkunastu metrów. Kto się skrada, tego nie słychać.</summary>
    void Nasluchuj()
    {
        if (Kanaly.Wewnatrz || pieszy.Kuca || pieszy.NaDrzewie || SzybkoscGracza < 5 || pieszy.Auto) return;
        for (int i = 0; i < 2; i++) { var p = ludzie[i]; if (!p.gameObject.activeSelf || p.PodZiemia || (p.transform.position - Gracz).sqrMagnitude > 15 * 15) continue; ostatnio = Gracz; szukane[i] = Gracz; kierunek = RuchGracza; if (krzyk <= 0) { krzyk = 5; p.Powiedz("Słyszę go!"); } }
    }

    /// <summary>Gracza na drzewie policjanci pilnują z dołu i po chwili ściągają.</summary>
    bool PodDrzewem(float dt)
    {
        var p = pieszy.NaDrzewie && Widzi ? ludzie.Where(x => x.gameObject.activeSelf && !x.Ogluszony).OrderBy(x => (x.transform.position - Gracz).sqrMagnitude).FirstOrDefault() : null;
        Vector3 d = p ? p.transform.position - Gracz : default; d.y = 0; if (!p || d.magnitude > 2.6f) { podDrzewem = Mathf.Max(0, podDrzewem - dt); return false; }
        if (podDrzewem <= 0) { p.Powiedz("Złaź z tego drzewa!", 3); krzyk = 6; } if ((podDrzewem += dt) < 9) return false; podDrzewem = 0; pieszy.Przenies(DaneZycia.NaZiemi(Gracz + d.normalized * .7f), pieszy.transform.eulerAngles.y); Zatrzymaj(p); return true;
    }

    // ------------------------------------------------------------ patrole

    // ------------------------------------------------------------ w bloku

    bool sladKlatki; float czasKlatki; Klatka Klatka_ => pieszy.klatka;

    void PilnujBlokow()
    {
        Klatka_.Zamykana += () => { foreach (var p in ludzie) if (p.gameObject.activeSelf && p.strefa != Klatka.Strefa.Dwor) p.Postaw(Klatka_.PrzedDrzwiami, 0); };
        // Idą za graczem do środka tylko wtedy, gdy przed chwilą go widzieli
        Klatka_.Zmiana += (bylo, jest) => { if (bylo == Klatka.Strefa.Dwor) { sladKlatki = Teraz == Stan.Poscig && kontakt && niewidziany < 4; czasKlatki = 0; } else if (jest == Klatka.Strefa.Dwor) sladKlatki = false; };
    }

    /// <summary>Pierwszy policjant wchodzi za graczem do klatki i na dach, drugi pilnuje drzwi.</summary>
    bool WBloku(Policjant p, int i, bool wraca, float dt)
    {
        var k = Klatka_; var cel = wraca ? Klatka.Strefa.Dwor : Klatka.Gdzie; bool pierwszy = i == 0 || !ludzie[0].gameObject.activeSelf;
        if (p.strefa == cel)
        {
            if (cel == Klatka.Strefa.Dwor) return false; p.Idz(biegowe, cel == Klatka.Strefa.Schody ? k.Dalej(p.transform.position, Gracz) : Gracz, 4.7f, .4f, dt, Gracz); return true;
        }
        if (p.strefa == Klatka.Strefa.Dwor)
        {
            if (!sladKlatki) return false; Vector3 d = k.PrzedDrzwiami; if (!pierwszy) d += k.Bok * 1.9f; bool jest = p.Idz(biegowe, d, 5.6f, .8f, dt, k.PrzedDrzwiami); if (!jest || !pierwszy) return true;
            if (p.przyWlazie <= 0) p.Powiedz("Wszedł do bloku! Pilnuj drzwi!", 3); if ((p.przyWlazie += dt) > 1.3f) Przestaw(p, Klatka.Strefa.Schody, k.ZaDrzwiami); return true;
        }
        bool zDachu = p.strefa == Klatka.Strefa.Dach, naDol = cel == Klatka.Strefa.Dwor; Vector3 w = zDachu ? k.PrzyWlazie : naDol ? k.ZaDrzwiami : k.Drabina, o = w - p.transform.position; float dy = Mathf.Abs(o.y); o.y = 0;
        if (o.magnitude > .8f || dy > 1) { p.Idz(biegowe, zDachu ? w : k.Dalej(p.transform.position, w), 4.7f, .3f, dt); return true; }
        if ((p.przyWlazie += dt) > 1.1f) Przestaw(p, zDachu ? Klatka.Strefa.Schody : naDol ? Klatka.Strefa.Dwor : Klatka.Strefa.Dach, zDachu ? k.Drabina : naDol ? k.PrzedDrzwiami : k.PrzyWlazie); return true;
    }
    void Przestaw(Policjant p, Klatka.Strefa s, Vector3 gdzie) { p.Postaw(gdzie + Vector3.up * .03f, p.transform.eulerAngles.y); p.strefa = s; Dzwiek.Graj("drzwi", gdzie, .6f); Debug.Log($"[POLICJA] policjant przeszedł: {s}, do gracza {(gdzie - Gracz).magnitude:0} m"); }

    public Vector3 policjanciGdzie => ludzie.Where(p => p.gameObject.activeSelf).Select(p => p.transform.position).DefaultIfEmpty(radiowoz.transform.position).First();

    enum Patrol { Brak, Pieszy, Auto }
    Patrol patrol; bool autem = Test.Opcja("-autem", "") != ""; float doPatrolu = float.Parse(Test.Opcja("-patrol", "35"), System.Globalization.CultureInfo.InvariantCulture), czasPatrolu, pozdrowienie; readonly Vector3[] celPatrolu = new Vector3[2];

    bool Widoczne(Vector3 p) { var kam = Camera.main; p += Vector3.up; Vector3 e = kam.WorldToViewportPoint(p); return e.z > 0 && e.x > -.1f && e.x < 1.1f && !Physics.Linecast(kam.transform.position, p, DaneZycia.Podloze, QueryTriggerInteraction.Ignore); }
    static Vector3 Wezel(Nawigacja s, int i) => DaneZycia.NaZiemi(new Vector3(s.Punkty[i].x, 0, s.Punkty[i].y));

    /// <summary>Patrol pojawia się poza wzrokiem gracza, na zmianę pieszo i autem.</summary>
    void ZacznijPatrol()
    {
        doPatrolu = 5; if (Kanaly.Wewnatrz) return; var siec = autem ? ulice : biegowe;
        for (int i = 0; i < 12; i++)
        {
            int w = siec.Losowy(Gracz, autem ? 70 : 40, autem ? 150 : 75); if (w < 0) return; Vector3 p = Wezel(siec, w); if (Widoczne(p)) continue;
            if (autem) { int c = ulice.Losowy(Gracz, 0, 45); if (c < 0) c = ulice.Najblizszy(Gracz); if (!ulice.Trasa(w, c, trasa) || trasa.Count < 3) continue; radiowoz.patrol = true; radiowoz.Postaw(trasa); radiowoz.Wlacz(false); radiowoz.Zaloga(true); zaloga = Zaloga.Jedzie; }
            else { Vector3 b = DaneZycia.NaZiemi(p + Vector3.right * .9f); ludzie[0].Postaw(p, 0); ludzie[1].Postaw(b, 0); celPatrolu[0] = celPatrolu[1] = p; }
            patrol = autem ? Patrol.Auto : Patrol.Pieszy; czasPatrolu = autem ? 80 : 110; plan = 1; Widzi = false; Debug.Log($"[POLICJA] patrol {(autem ? "autem" : "pieszy")}, {(p - Gracz).magnitude:0} m od gracza"); autem = !autem; return;
        }
    }

    void Patroluj(float dt)
    {
        czasPatrolu -= dt; plan -= dt; pozdrowienie -= dt; bool koniec = czasPatrolu <= 0; if (patrol == Patrol.Auto)
        {
            if (radiowoz.NaMiejscu && plan <= 0) { plan = 2; int c = koniec ? ulice.Losowy(Gracz, 110, 230) : ulice.Losowy(Gracz, 15, 90); if (c >= 0 && ulice.Trasa(ulice.Najblizszy(radiowoz.transform.position + radiowoz.transform.forward * 3), c, trasa) && trasa.Count > 1) radiowoz.Jedz(trasa); }
            if (koniec && (radiowoz.transform.position - Gracz).magnitude > 60 && !Widoczne(radiowoz.transform.position)) { radiowoz.gameObject.SetActive(false); KoniecPatrolu(); } return;
        }
        for (int i = 0; i < 2; i++)
        {
            var p = ludzie[i]; if (!p.gameObject.activeSelf) continue; if (p.PodZiemia) { Przechodzi(p, i, true, dt); continue; }
            // Drugi idzie obok pierwszego
            Vector3 c = i == 0 || !ludzie[0].gameObject.activeSelf ? celPatrolu[0] : ludzie[0].transform.position + ludzie[0].transform.right * 1; float odstaje = (c - p.transform.position).magnitude;
            bool jest = p.Idz(biegowe, c, i == 1 && odstaje > 2.5f ? 2.6f : 1.5f, i == 0 ? .8f : .35f, dt, c + ludzie[0].transform.forward * 5); if (i == 0 && jest) { int w = koniec ? biegowe.Losowy(Gracz, 60, 110) : biegowe.Losowy(Vector3.Lerp(p.transform.position, Gracz, .4f), 12, 45); if (w >= 0) celPatrolu[0] = Wezel(biegowe, w); }
            if (pozdrowienie <= 0 && !Kanaly.Wewnatrz && (p.transform.position - Gracz).sqrMagnitude < 20 && SzybkoscGracza < 7) { pozdrowienie = 25; p.Powiedz(Kartoteka > 0 ? "Znowu ty? Mam cię na oku" : pieszy.NaDrzewie ? "Zejdź, bo spadniesz!" : rower.Pieszo ? "Dzień dobry" : "Dzień dobry. Uważaj na pieszych"); }
        }
        if (koniec && ludzie.All(p => !p.gameObject.activeSelf || (p.transform.position - Gracz).magnitude > 35 && !Widoczne(p.transform.position))) { foreach (var p in ludzie) p.gameObject.SetActive(false); KoniecPatrolu(); }
    }

    void KoniecPatrolu() { patrol = Patrol.Brak; radiowoz.patrol = false; doPatrolu = Random.Range(45f, 90f); Debug.Log("[POLICJA] koniec patrolu"); }

    bool Zlapany(Policjant p)
    {
        if (p.Ogluszony || p.strefa != Klatka.Gdzie || p.PodZiemia != Kanaly.Wewnatrz || kanaly.Trwa) return false; Vector3 d = Gracz - p.transform.position; float dy = Mathf.Abs(d.y); d.y = 0; return dy < 1.5f && d.magnitude < Zasieg + (pieszy.Auto ? 1.1f : rower.Pieszo ? 0 : .3f) && (rower.Pieszo || rower.Rozbity || SzybkoscGracza < 3.5f);
    }

    // ------------------------------------------------------------ zatrzymanie i więzienie

    void Zatrzymaj(Policjant p)
    {
        patrol = Patrol.Brak; Teraz = Stan.Zatrzymanie; czasZatrzymania = 6; skuty = false; p.Powiedz("Na ziemię!", 2); Dzwiek.Graj("krzyk", p.Oko, .9f, .7f);
        // Policjant ściąga gracza z pojazdu i kładzie na chodniku
        if (pieszy.Auto) pieszy.WysiadzZAuta(true); Vector3 od = Gracz - p.transform.position; od.y = 0; od = od.normalized * 1.7f + Vector3.up * .5f; if (rower.Pieszo) jezdziec.Przewroc(od + pieszy.Predkosc * .4f); else if (!rower.Rozbity) rower.Rozbij(od + rower.PredkoscLiniowa * .5f);
        gra.Zatrzymany(); Debug.Log($"[POLICJA] zatrzymany za: {Powod}");
    }

    /// <summary>Gracz leży, policjanci stają po obu stronach i zakładają kajdanki.</summary>
    void Skuwaj(float dt)
    {
        Vector3 g = Gracz; float kat = jezdziec.KatLezenia; for (int i = 0; i < ludzie.Length; i++) if (ludzie[i].gameObject.activeSelf && ludzie[i].PodZiemia == Kanaly.Wewnatrz && ludzie[i].strefa == Klatka.Gdzie) ludzie[i].Idz(SiecDla(ludzie[i]), g + Quaternion.Euler(0, kat + (i == 0 ? 90 : -90), 0) * Vector3.forward * .62f, 3.5f, .3f, dt, g);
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

    void Wypusc() { doPatrolu = Random.Range(40f, 70f); Teraz = Stan.Spokoj; Powod = ""; gra.Wolny(); Debug.Log("[POLICJA] wypuszczony"); }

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
