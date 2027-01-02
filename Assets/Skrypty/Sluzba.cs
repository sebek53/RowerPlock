using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Tryb policjanta: gracz w mundurze czeka na wezwanie, dostaje portret i opis, jedzie radiowozem i zbiera punkty za załatwione sprawy.
/// Zwykła policja w tym czasie gracza nie ściga, a za wykroczenia na służbie są skargi i mniej punktów.
/// </summary>
public class Sluzba : MonoBehaviour
{
    public enum Sprawa { Brak, Poszukiwany, Zaginiony, Pirat, Wypadek }

    public Gra gra; public Rower rower; public Pieszy pieszy; public Jezdziec jezdziec; public Boty boty; public Policja policja; public Przechodnie przechodnie; public TextAsset json;
    public Radiowoz radiowoz; public Samochod auto; public GameObject[] czapki; public Material[] mundury;

    public bool Trwa { get; private set; }
    public Sprawa Teraz { get; private set; }
    public string Tytul { get; private set; } = ""; public string Opis { get; private set; } = "";
    public Texture Portret => zdjecie && maZdjecie ? zdjecie : null;
    /// <summary>Miejsce, do którego prowadzi strzałka.</summary>
    public Vector3 Cel { get; private set; }
    public float Pozostalo { get; private set; }
    /// <summary>Jak blisko jest zatrzymanie albo zabezpieczenie miejsca, 0-1.</summary>
    public float Postep { get; private set; }
    public int Zalatwione { get; private set; }
    public bool Wezwany => Trwa && Teraz != Sprawa.Brak;
    public bool Sygnal => radiowoz.Sygnal;
    /// <summary>Osoba z portretu (testy).</summary>
    public Bot Osoba => osoba;

    static readonly (int od, string nazwa)[] Stopnie = { (0, "Posterunkowy"), (3, "Sierżant"), (8, "Aspirant"), (16, "Komisarz"), (30, "Inspektor") };
    public string Stopien => Stopnie.Last(s => Zalatwione >= s.od).nazwa;
    /// <summary>Ile spraw brakuje do awansu; 0, gdy wyższego stopnia nie ma.</summary>
    public int DoAwansu => Stopnie.Where(s => s.od > Zalatwione).Select(s => s.od - Zalatwione).FirstOrDefault();

    static readonly (string nazwa, Color k)[] Bluzy = { ("czerwona", new Color(.72f, .07f, .06f)), ("żółta", new Color(.82f, .66f, .06f)), ("zielona", new Color(.08f, .45f, .14f)), ("niebieska", new Color(.08f, .22f, .66f)), ("pomarańczowa", new Color(.86f, .34f, .04f)), ("fioletowa", new Color(.36f, .10f, .52f)), ("biała", new Color(.86f, .86f, .84f)), ("czarna", new Color(.05f, .05f, .06f)) };
    static readonly string[] Czyny = { "kradzież roweru", "malowanie po bloku", "wybicie szyby w sklepie", "rzucanie petard w ludzi", "kradzież telefonu", "niszczenie ławek", "włamanie do piwnicy" };

    const float CzasSprawy = 260, BliskoAuto = 6.5f, BliskoPieszo = 2.8f, Reka = 2.6f;
    Nawigacja ulice; Ruch[] ruch; float czekaj, widziany, skarga, odZlapania; Bot osoba; Ruch pirat; float piratV; Przechodzien ranny; int zabrani; RenderTexture zdjecie; bool maZdjecie, zlapany; Material[][] ubrania;

    Vector3 Gracz => rower.Pieszo ? pieszy.transform.position : rower.transform.position;
    bool WRadiowozie => pieszy.Auto == auto && auto;

    void Start() { ulice = new Nawigacja(DaneZycia.Wczytaj(json).ulice); ruch = FindObjectsByType<Ruch>(); if (!Test.Uruchomiony) Zalatwione = PlayerPrefs.GetInt("sluzbaSprawy", 0); auto.gameObject.SetActive(false); }

    // ------------------------------------------------------------ początek i koniec służby

    public void Zacznij() { if (!Trwa) { Trwa = true; StartCoroutine(Poczatek()); } }

    IEnumerator Poczatek()
    {
        Ubierz(true); Teraz = Sprawa.Brak; czekaj = 7; PodstawAuto(Gracz); var t = auto.transform; gra.Postaw(t.position - t.right * 2.4f + Vector3.up * .3f, t.eulerAngles.y);
        for (int i = 0; i < 90 && Trwa && !pieszy.Aktywny; i++) { yield return null; pieszy.Zejdz(); }
        if (Trwa && pieszy.Aktywny) pieszy.WsiadzDoRadiowozu(auto); gra.Komunikat($"{Stopien}, służba rozpoczęta. Czekaj na wezwanie", 5); Debug.Log($"[SŁUŻBA] początek, auto={(bool)pieszy.Auto}");
    }

    public void Zakoncz()
    {
        if (!Trwa) return; Sprzatnij(); Teraz = Sprawa.Brak; Trwa = false; if (WRadiowozie) pieszy.Wsiadz(); radiowoz.Wlacz(false); auto.gameObject.SetActive(false); Ubierz(false); gra.Komunikat("Koniec służby", 3);
    }

    /// <summary>Mundur i czapka zamiast zwykłego ubrania i kasku.</summary>
    void Ubierz(bool tak)
    {
        var siatki = jezdziec.postacie.SelectMany(p => p.GetComponentsInChildren<SkinnedMeshRenderer>(true)).ToArray(); ubrania ??= siatki.Select(s => s.sharedMaterials).ToArray();
        for (int i = 0; i < siatki.Length; i++)
        {
            if (siatki[i].name == "Kask") siatki[i].gameObject.SetActive(!tak);
            siatki[i].sharedMaterials = tak ? ubrania[i].Select(m => mundury.FirstOrDefault(x => x.name == m.name.Replace("_cialo", "_mundur")) ?? m).ToArray() : ubrania[i];
        }
        foreach (var c in czapki) c.SetActive(tak); foreach (var p in gra.plecak.naPlecach) p.SetActive(!tak); gra.UbierzPostac();
    }

    /// <summary>Stawia radiowóz na bocznej ulicy blisko miejsca, z dala od tras innych aut.</summary>
    void PodstawAuto(Vector3 p)
    {
        int naj = ulice.Najblizszy(p); float ocena = float.MaxValue; var g = Nawigacja.Plasko(p);
        for (int i = 0; i < ulice.Punkty.Length; i++)
        {
            float d = (ulice.Punkty[i] - g).magnitude; if (d > 170 || d < 4) continue; d += ulice.Limit(i) is > 30 or < 30 ? 50 : 0; if (d >= ocena || NaTrasie(ulice.Punkty[i]) || !Wolne(i)) continue; ocena = d; naj = i;
        }
        var k = ulice.Kierunek(naj); auto.Postaw(Ziemia(naj), Quaternion.LookRotation(new Vector3(k.x, 0, k.y)));
    }
    Vector3 Ziemia(int i) => DaneZycia.NaZiemi(new Vector3(ulice.Punkty[i].x, 0, ulice.Punkty[i].y));
    bool NaTrasie(Vector2 q) { foreach (var r in ruch) foreach (var t in r.trasa) if ((Nawigacja.Plasko(t) - q).sqrMagnitude < 64) return true; return false; }
    bool Wolne(int i) { var k = ulice.Kierunek(i); return !Physics.CheckBox(Ziemia(i) + Vector3.up * 1.2f, new Vector3(1.2f, .5f, 2.8f), Quaternion.LookRotation(new Vector3(k.x, 0, k.y)), DaneZycia.Podloze | 1 << 10 | 1 << 8, QueryTriggerInteraction.Ignore); }

    /// <summary>Klawisz R na służbie: auto wraca na ulicę, a do gracza bez auta podjeżdża radiowóz.</summary>
    public void Ratuj()
    {
        if (!WRadiowozie && (auto.transform.position - Gracz).magnitude < 12) { gra.Komunikat("Radiowóz stoi obok. E: wsiądź", 2.5f); return; }
        bool jechal = WRadiowozie; PodstawAuto(jechal ? auto.transform.position : Gracz); gra.Komunikat(jechal ? "Radiowóz wrócił na ulicę" : "Radiowóz podjechał na najbliższą ulicę", 3);
    }

    // ------------------------------------------------------------ wezwania

    void Update()
    {
        if (!Trwa) return; float dt = Time.deltaTime; skarga -= dt;
        if (WRadiowozie && Input.GetKeyDown(KeyCode.Q) && !gra.Menu && !gra.siec.Czat.Otwarty) Syrena(!radiowoz.Sygnal);
        if (gra.Menu) return;
        if (Teraz == Sprawa.Brak) { if (osoba != null && (odZlapania += dt) > 5 && ((osoba.P - Gracz).magnitude > 35 || odZlapania > 14)) UsunOsobe(); if ((czekaj -= dt) <= 0) Nowa((Sprawa)Random.Range(1, 5)); return; }
        if ((Pozostalo -= dt) <= 0) { Porazka(Teraz == Sprawa.Zaginiony ? "Osobę znalazł inny patrol" : Teraz == Sprawa.Wypadek ? "Karetka poradziła sobie sama" : "Sprawca uciekł"); return; }
        switch (Teraz) { case Sprawa.Poszukiwany: Scigaj(dt); break; case Sprawa.Zaginiony: Szukaj(); break; case Sprawa.Pirat: Zatrzymuj(dt); break; case Sprawa.Wypadek: Zabezpieczaj(dt); break; }
    }

    public void Syrena(bool tak) { radiowoz.Wlacz(tak); radiowoz.Ucisz(false); }

    /// <summary>Dyżurny podaje nową sprawę. Zwraca false, gdy akurat takiej nie da się ułożyć.</summary>
    public bool Nowa(Sprawa s)
    {
        if (!boty.Gotowe) { czekaj = 1; return false; }
        Sprzatnij(); maZdjecie = zlapany = false; Postep = 0; Pozostalo = CzasSprawy; widziany = 0;
        bool jest = s == Sprawa.Poszukiwany || s == Sprawa.Zaginiony ? NowaOsoba(s) : s == Sprawa.Pirat ? NowyPirat() : NowyWypadek();
        if (!jest) { czekaj = 2; return false; }
        Teraz = s; Dzwiek.Graj("bramka", Camera.main.transform.position, .8f); Dzwiek.Graj("gwizdek", Camera.main.transform.position, .15f, .5f); gra.Komunikat("Dyżurny: " + Tytul, 5); Debug.Log($"[SŁUŻBA] {s}: {Tytul}; {Opis.Replace('\n', ' ')}"); return true;
    }

    bool NowaOsoba(Sprawa s)
    {
        int w = boty.Losowy(Gracz, 80, 180); if (w < 0) return false; bool szukany = s == Sprawa.Poszukiwany;
        // Para postać i pojazd inna niż u botów, więc opis pasuje tylko do jednej osoby
        int postac = Random.Range(0, 2); var typ = postac == 0 ? Random.value < .5f ? Typ.Hulajnoga : Typ.Elektryczna : Random.value < .5f ? Typ.Rower : Typ.Deskorolka; var bluza = Bluzy[Random.Range(0, Bluzy.Length)];
        osoba = boty.Dodaj(postac, typ, bluza.k, w, !szukany); Cel = osoba.P; StartCoroutine(Zdjecie(postac, bluza.k)); string kto = postac == 0 ? "Chłopak" : "Dziewczyna", naCzym = typ == Typ.Rower ? "na rowerze" : typ == Typ.Hulajnoga ? "na hulajnodze" : typ == Typ.Elektryczna ? "na hulajnodze elektrycznej" : "na deskorolce";
        Tytul = szukany ? "Poszukiwany sprawca" : "Zaginiona osoba";
        if (!szukany) { var los = Random.insideUnitCircle * 22; Cel = DaneZycia.NaZiemi(osoba.P + new Vector3(los.x, 0, los.y)); }
        Opis = szukany ? $"Za: {Czyny[Random.Range(0, Czyny.Length)]}\n{kto} {naCzym}\nBluza {bluza.nazwa}, bez kasku" : $"{kto}, bluza {bluza.nazwa}.\nNie zna drogi do domu, czeka\ngdzieś w tej okolicy"; return true;
    }

    bool NowyPirat()
    {
        var l = ruch.Where(r => r.dlugosc < 7 && (r.transform.position - Gracz).magnitude is > 50 and < 420).ToArray(); if (l.Length == 0) return false; pirat = l[Random.Range(0, l.Length)]; pirat.pirat = true; piratV = pirat.predkosc; pirat.predkosc = 17.5f; Cel = pirat.transform.position;
        Tytul = "Pirat drogowy"; Opis = $"{Kolor(pirat.lakier)} {pirat.name.Replace("Auto_", "")} jedzie\nza szybko. Podjedź na sygnale (Q),\nzatrzymaj i skontroluj kierowcę"; return true;
    }

    static string Kolor(Color k)
    {
        Color.RGBToHSV(k, out float h, out float s, out float v); if (s < .2f) return v > .8f ? "Biały" : v > .5f ? "Srebrny" : v > .2f ? "Szary" : "Czarny"; return h < .05f || h > .94f ? "Czerwony" : h < .2f ? "Żółty" : h < .5f ? "Zielony" : "Granatowy";
    }

    bool NowyWypadek()
    {
        var k = przechodnie.karetka; if (k.Teraz != Karetka.Stan.Spokoj) return false; ranny = przechodnie.Ludzie.Where(p => p.gameObject.activeSelf && p.lezy <= 0 && !p.ranny).OrderByDescending(p => (p.transform.position - Gracz).sqrMagnitude).FirstOrDefault(); if (!ranny) return false;
        ranny.lezy = 1; ranny.jez.Przewroc(ranny.transform.forward * 3 + Vector3.up); zabrani = k.Zabrani; k.Wezwij(ranny); Cel = ranny.transform.position; Pozostalo = 110; Tytul = "Wypadek"; Opis = "Ktoś leży na chodniku.\nDojedź przed karetką i pilnuj\nmiejsca, aż zabiorą rannego"; return true;
    }

    /// <summary>Zdjęcie twarzy poszukiwanej osoby: osobna postać wysoko nad mapą i jednorazowy aparat.</summary>
    IEnumerator Zdjecie(int postac, Color bluza)
    {
        var p = new Vector3(0, 700, 0); var z = Instantiate(gra.siec.wzor); z.name = "Do_zdjecia"; z.gameObject.SetActive(true); z.UstawKolor(bluza); z.BezKasku(); z.Przyjmij(new Zdalny.Stan { numer = 1, p = p, q = Quaternion.identity, pieszo = true, pojazd = p + Vector3.back * 8, flagi = (byte)(1 | (postac == 1 ? 32 : 0)), pilka = -1 });
        for (int i = 0; i < 4; i++) yield return null;
        if (!zdjecie) zdjecie = new RenderTexture(256, 300, 24) { antiAliasing = 4 };
        var g = z.Glowa; var k = new GameObject("Aparat").AddComponent<Camera>(); k.enabled = false; k.clearFlags = CameraClearFlags.SolidColor; k.backgroundColor = new Color(.52f, .58f, .64f); k.fieldOfView = 25; k.nearClipPlane = .1f; k.farClipPlane = 5; k.allowHDR = false; k.targetTexture = zdjecie;
        k.transform.position = g + new Vector3(.22f, .02f, 1.15f); k.transform.LookAt(g + Vector3.down * .05f); k.Render(); k.targetTexture = null; Destroy(k.gameObject); z.Usun(); maZdjecie = true;
    }

    // ------------------------------------------------------------ przebieg spraw

    bool Widac(Vector3 p, float zasieg) => (p - Gracz).magnitude < zasieg && !Physics.Linecast(Gracz + Vector3.up * 1.5f, p + Vector3.up * 1.2f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);

    /// <summary>Dyżurny co kilkanaście sekund podaje, gdzie ktoś widział sprawcę. Gdy policjant sam go widzi, strzałka prowadzi prosto do niego.</summary>
    void Scigaj(float dt)
    {
        Vector3 p = osoba.P; float odl = (p - Gracz).magnitude; bool widac = Widac(p, 55); widziany = widac ? 0 : widziany + dt;
        if (widac) Cel = p; else if (widziany > 13) { widziany = 0; Cel = p; gra.Komunikat($"Dyżurny: widziano {(osoba.Postac == 0 ? "go" : "ją")} tu: {Okolica(p)}", 4); }
        if (zlapany) { Cel = p; return; }
        bool blisko = odl < (pieszy.Auto ? BliskoAuto : BliskoPieszo) || osoba.Co == Bot.Zajecie.Lezy && odl < BliskoAuto; Postep = Mathf.Clamp01(Postep + (blisko ? dt / 1.4f : -dt / 4));
        if (Postep < 1) return; zlapany = true; osoba.Poddaj("Dobra, poddaję się!"); Dzwiek.Graj("gwizdek", Gracz, .7f); gra.Komunikat("Stoi! Podejdź pieszo i załóż kajdanki (E)", 5);
    }

    string Okolica(Vector3 p) => gra.odkrycia.Miejsca.Where(m => !m.hala).OrderBy(m => (m.p - p).sqrMagnitude).Select(m => m.nazwa).FirstOrDefault() ?? "osiedle";

    void Szukaj() { if (!zlapany && Widac(osoba.P, 14)) { zlapany = true; Cel = osoba.P; osoba.z.Powiedz("Tu jestem! Zgubiłem się".Replace("Zgubiłem", osoba.Postac == 0 ? "Zgubiłem" : "Zgubiłam")); } }

    void Zatrzymuj(float dt)
    {
        Cel = pirat.transform.position; if (zlapany) { pirat.Zatrzymaj(2); return; }
        float odl = (Cel - Gracz).magnitude; Postep = Mathf.Clamp01(Postep + (odl < 16 && WRadiowozie && radiowoz.Sygnal ? dt / 2.2f : -dt / 5)); if (Postep < 1) return; zlapany = true; pirat.predkosc = piratV; gra.Komunikat("Zjeżdża na bok. Podejdź do kierowcy (E)", 5);
    }

    void Zabezpieczaj(float dt)
    {
        Cel = ranny.jez.PozycjaCiala; if ((Cel - Gracz).magnitude < 9) Postep = Mathf.Min(1, Postep + dt / 6); var k = przechodnie.karetka; if (k.Zabrani == zabrani && ranny.ranny) return;
        if (Postep >= 1) Sukces(200, "Miejsce wypadku zabezpieczone"); else Porazka(k.Zabrani > zabrani ? "Karetka była szybsza od ciebie" : "Ranny wstał sam");
    }

    /// <summary>Klawisz E przy osobie, aucie albo radiowozie.</summary>
    public bool Uzyj(Vector3 ja)
    {
        if (!Trwa) return false; string co = Zadanie(ja); if (co == "") { if (!PrzyAucie(ja)) return false; pieszy.WsiadzDoRadiowozu(auto); return true; }
        if (Teraz == Sprawa.Poszukiwany) { osoba.Zakuj(); Dzwiek.Graj("kajdanki", ja, .9f); Sukces(300, "Sprawca zatrzymany"); }
        else if (Teraz == Sprawa.Zaginiony) { osoba.z.Powiedz("Dziękuję!"); Sukces(180, osoba.Postac == 0 ? "Zaginiony odnaleziony" : "Zaginiona odnaleziona"); }
        else { pirat.Pusc(); Sukces(220, "Mandat wystawiony"); }
        return true;
    }

    public string Podpowiedz(Vector3 ja) => !Trwa ? "" : Zadanie(ja) is var z && z != "" ? z : PrzyAucie(ja) ? "E: wsiądź do radiowozu" : "";

    string Zadanie(Vector3 ja)
    {
        if (Teraz == Sprawa.Pirat) return zlapany && pirat.Stoi && (pirat.transform.position - ja).magnitude < 3.6f ? "E: skontroluj kierowcę" : "";
        if (osoba == null || Teraz == Sprawa.Brak || (osoba.P - ja).magnitude > Reka) return ""; return Teraz == Sprawa.Zaginiony ? "E: pomóż wrócić do domu" : zlapany ? "E: załóż kajdanki" : "";
    }
    bool PrzyAucie(Vector3 ja) { if (!auto.gameObject.activeSelf || pieszy.Auto) return false; var l = auto.transform.InverseTransformPoint(ja); return Mathf.Abs(l.y) < 1.5f && Mathf.Abs(l.x) < auto.szerokosc / 2 + 1.1f && Mathf.Abs(l.z) < auto.dlugosc / 2 + .8f; }

    // ------------------------------------------------------------ nagrody i skargi

    void Sukces(int pkt, string co)
    {
        string byl = Stopien; pkt += Mathf.RoundToInt(Mathf.Max(0, Pozostalo) / 2); Zalatwione++; if (!Test.Uruchomiony) PlayerPrefs.SetInt("sluzbaSprawy", Zalatwione);
        gra.Nagroda(pkt, co); Dzwiek.Graj("fanfara", Camera.main.transform.position, .7f); if (Stopien != byl) gra.Komunikat($"Awans! Nowy stopień: {Stopien}", 6); Debug.Log($"[SŁUŻBA] {co}, +{pkt}, spraw {Zalatwione}"); Zamknij();
    }

    void Porazka(string co) { gra.Komunikat(co + ". Czekaj na następne wezwanie", 5); Debug.Log("[SŁUŻBA] nieudane: " + co); UsunOsobe(); Zamknij(); }

    void Zamknij() { if (pirat) { pirat.pirat = false; pirat.predkosc = piratV; pirat.Pusc(); pirat = null; } ranny = null; Teraz = Sprawa.Brak; Postep = 0; odZlapania = 0; czekaj = Random.Range(8f, 16f); Syrena(false); }
    void UsunOsobe() { if (osoba != null) boty.Usun(osoba); osoba = null; }
    void Sprzatnij() { UsunOsobe(); if (pirat) { pirat.pirat = false; pirat.predkosc = piratV; pirat.Pusc(); pirat = null; } ranny = null; }

    /// <summary>Wykroczenie policjanta na służbie. Na sygnale wolno jechać szybko i po chodniku.</summary>
    public void Skarga(string czyn)
    {
        if (skarga > 0 || radiowoz.Sygnal && WRadiowozie && (czyn.StartsWith("przekroczenie") || czyn.StartsWith("jazda"))) return;
        skarga = 6; int ile = gra.Ukaraj(50); gra.Komunikat($"Skarga na policjanta: {czyn}" + (ile > 0 ? $", -{ile} pkt" : ""), 4); Debug.Log("[SŁUŻBA] skarga: " + czyn);
    }

    void OnDestroy() { if (zdjecie) zdjecie.Release(); }
}
