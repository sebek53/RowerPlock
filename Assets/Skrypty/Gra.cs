using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Wejście gracza, punkty za triki, pomiar zjazdu, powrót po upadku i ekran.</summary>
[DefaultExecutionOrder(-50)]
public partial class Gra : MonoBehaviour
{
    public Rower rower; public Jezdziec jezdziec; public Kamera kamera; public Siec siec; public Jakosc jakosc; public Pieszy pieszy; public Boiska boiska; public Wyzwania wyzwania; public Kapsle kapsle; public Policja policja; public Boty boty; public Kanaly kanaly; public Przechodnie przechodnie; public Bazy bazy; public Niespodzianki niespodzianki; public Przepisy przepisy; public Odkrycia odkrycia; public Plecak plecak;
    public string[] nazwyStartow; public Vector3[] starty; public float[] katy; public Vector3[] zjazd; public Vector3 przesuniecie;

    // Punkty i triki
    int punkty, rekord; string trik = ""; float trikCzas;
    Vector3 obrotyLotu; float szczytLotu, ziemiaLotu; Vector3 poczatekLotu; int oczekujace; string oczekujacyTrik; float oczekujCzas;
    float czasManuala; readonly List<string> triki = new List<string>(); public int Trafienia { get; private set; }
    // Zjazd na czas
    bool wZjezdzie; float czasZjazdu, najlepszy; string komunikat = ""; float komunikatCzas;
    // Bezpieczne miejsce powrotu
    struct Miejsce { public Vector3 p; public float kat; }
    readonly Queue<Miejsce> bezpieczne = new Queue<Miejsce>(); float zapisCzas, upadekCzas;
    bool pionWolny, bokWolny;
    bool pomoc = true; GUIStyle duzy, sredni, maly, prawy, ramka, przycisk, wybrany, start, pole, tabliczka; Texture2D tlo, pasek;
    Test test;

    void Start()
    {
        rekord = PlayerPrefs.GetInt("rekordPkt", 0); najlepszy = PlayerPrefs.GetFloat("zjazdCzas", 0);
        rower.Upadek += _ => { upadekCzas = 0; oczekujace = 0; trik = "UPADEK"; trikCzas = 1.6f; if (wZjezdzie) Komunikat("Upadek. Czas leci dalej."); };
        rower.Wybicie += () => { triki.Clear(); obrotyLotu = Vector3.zero; poczatekLotu = rower.transform.position; szczytLotu = ziemiaLotu = poczatekLotu.y; };
        rower.Wyladowal += Ocen; rower.WykonanoTrik += t => triki.Add(rower.Dane.triki[t - 1]);
        boiska.Trafienie += (opis, pkt, _) => { Dopisz(pkt); Trafienia++; trik = $"{opis}   +{pkt}"; trikCzas = 2.6f; };
        Teleport(1);
        WczytajUstawienia();
        test = Test.ZArgumentow(this);
        if (test != null) pomoc = false; else OtworzMenu(true);
    }

    public void Teleport(int i)
    {
        wZjezdzie = false; miejsce = i;
        Postaw(starty[i], i < 4 ? WolnyKat(starty[i], katy[i]) : katy[i]);
        Komunikat(nazwyStartow[i]);
    }

    /// <summary>Kierunek najbliższy podanemu, w którym nic nie stoi przed kołem, na przykład ławka.</summary>
    static float WolnyKat(Vector3 p, float kat)
    {
        for (int i = 0; i < 24; i++)
        {
            float k = kat + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 15; if (!Physics.SphereCast(p + Vector3.up * .8f, .5f, Quaternion.Euler(0, k, 0) * Vector3.forward, out _, 16, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) return k;
        }
        return kat;
    }

    public void Postaw(Vector3 p, float kat)
    {
        if (rower.Rozbity) jezdziec.Wstan();
        pieszy.Wsiadz();
        if (Physics.Raycast(p + Vector3.up * 1.0f, Vector3.down, out var h, 6f, ~((1 << 8) | (1 << 9) | (1 << 11) | (1 << 12) | (1 << 2)))) p = h.point;
        rower.Ustaw(p + Vector3.up * 0.03f, Quaternion.Euler(0, kat, 0));
        kamera.Przeskocz(); bezpieczne.Clear(); oczekujace = 0;
    }

    void Update()
    {
        if (Mysz.Krok(!Menu && !jakosc.Rozgrzewka && !policja.Trzyma && policja.Teraz != Policja.Stan.Wiezienie && !siec.Czat.Otwarty && !plecak.Otwarty && !odkrycia.Otwarta)) OtworzMenu(true);
        if (test != null) { var p = test.Krok(); if (test.Reczny) Wejscie(); else rower.we = p; } else Wejscie();
        if (policja.Trzyma) { rower.we = new Polecenia { hamulec = rower.Predkosc > .3f ? 1 : 0 }; pieszy.we = default; }
        float dt = Time.deltaTime;
        if (siec.Odrzucony != null && !Test.Uruchomiony && !Menu && !Scigany()) { string powod = siec.Odrzucony; siec.Odrzucony = null; OtworzMenu(true); uwagaPokoju = powod; pokazPokoje = true; }
        trikCzas -= dt; komunikatCzas -= dt;

        if (pieszy.Aktywny) { pieszy.Krok(dt); return; }
        if (rower.Rozbity)
        {
            upadekCzas += dt;
            if (upadekCzas > 2.1f && !policja.Trzyma) Wroc();
            return;
        }
        if (rower.transform.position.y < Otoczenie.Dane.Teren(rower.transform.position.x, rower.transform.position.z) - 25) Teleport(1);   // wypadł poza mapę

        if (!rower.NaZiemi)
        {
            obrotyLotu += rower.transform.InverseTransformDirection(rower.Cialo.angularVelocity) * Mathf.Rad2Deg * dt;
            szczytLotu = Mathf.Max(szczytLotu, rower.transform.position.y);
        }
        else if (oczekujace > 0 && (oczekujCzas -= dt) <= 0)
        {
            // Punkty dopiero, gdy po lądowaniu postać utrzyma się na rowerze
            Dopisz(oczekujace); trik = $"{oczekujacyTrik}   +{oczekujace}"; trikCzas = 2.6f; oczekujace = 0;
        }

        bool manual = rower.we.manual && rower.kola[1].styk && !rower.kola[0].styk;
        if (manual) czasManuala += dt;
        else { if (czasManuala > 0.8f && rower.NaZiemi) Dolicz($"Manual {czasManuala:0.0} s", (int)(czasManuala * 60)); czasManuala = 0; }

        zapisCzas += dt;
        if (zapisCzas > 0.4f && rower.kola[0].styk && rower.kola[1].styk && rower.NormalnaPodloza.y > 0.93f && rower.Cialo.angularVelocity.magnitude < 2.5f)
        {
            zapisCzas = 0; bezpieczne.Enqueue(new Miejsce { p = rower.transform.position, kat = rower.transform.eulerAngles.y });
            if (bezpieczne.Count > 5) bezpieczne.Dequeue();
        }
        Zjazd(dt);
    }

    void Dopisz(int ile)
    {
        punkty += ile; if (punkty <= rekord) return;
        rekord = punkty; if (test == null) PlayerPrefs.SetInt("rekordPkt", rekord);
    }

    /// <summary>Mandat: zabiera punkty, ale nie rekord. Zwraca, ile naprawdę zabrał.</summary>
    public int Ukaraj(int ile) { ile = Mathf.Min(ile, punkty); punkty -= ile; return ile; }

    static readonly KeyCode[] KlawiszeTrikow = { KeyCode.U, KeyCode.I, KeyCode.O, KeyCode.P, KeyCode.K, KeyCode.L };

    void Wejscie()
    {
        if (Menu || jakosc.Rozgrzewka) { rower.we = default; pieszy.we = default; return; }
        if (policja.Trzyma) { odkrycia.Zamknij(); plecak.Zamknij(); siec.Czat.Zamknij(); return; }
        // Przy pisaniu klawisze należą do czatu, a nie do jazdy
        if (siec.Czat.Otwarty) { rower.we = default; pieszy.we = default; return; }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            if (!siec.Wlaczona) { Komunikat("Czat działa w grze wspólnej. Włącz ją w menu (M)", 4); return; }
            plecak.Zamknij(); odkrycia.Zamknij(); siec.Czat.Otworz(); rower.we = default; pieszy.we = default; return;
        }
        if (Input.GetKeyDown(KeyCode.N)) { odkrycia.Przelacz(); plecak.Zamknij(); }
        if (pieszy.Aktywny && !pieszy.Auto) { if (Input.GetKeyDown(KeyCode.K)) { plecak.Przelacz(); odkrycia.Zamknij(); } if (Input.GetKeyDown(KeyCode.L)) plecak.Latarka(); }
        if (plecak.Otwarty) { pieszy.we = default; if (Input.GetKeyDown(KeyCode.Escape)) plecak.Zamknij(); return; }
        if (odkrycia.Otwarta) { rower.we = default; pieszy.we = default; if (Input.GetKeyDown(KeyCode.Escape)) odkrycia.Zamknij(); return; }
        if (pieszy.Aktywny) WejsciePieszo(); else WejscieJazdy();
        if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.JoystickButton3)) Wroc();
        if (bazy.Buduje) WejscieBudowy(); else for (int i = 0; i < starty.Length; i++) if (Input.GetKeyDown(i == 9 ? KeyCode.Alpha0 : KeyCode.Alpha1 + i) && !Scigany() && !NaWezwaniu()) Teleport(i);
        if (Input.GetKeyDown(KeyCode.J)) Komunikat("Jakość obrazu: " + jakosc.Nastepny());
        if (Input.GetKeyDown(KeyCode.C)) kamera.Zmien();
        if (Input.GetKeyDown(KeyCode.Y)) { Mysz.Przelacz(); Komunikat(Mysz.Wlaczona ? "Sterowanie myszą włączone" : "Sterowanie myszą wyłączone"); }
        if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.Tab)) pomoc = !pomoc;
        if (Input.GetKeyDown(KeyCode.F11) && !Przegladarka) Screen.fullScreen = !Screen.fullScreen;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.M)) OtworzMenu(true);
    }

    /// <summary>W czasie pościgu nie da się uciec przeniesieniem w inne miejsce.</summary>
    bool Scigany() { if (!policja.Poscig) return false; Komunikat("Goni cię policja! Najpierw ją zgub"); return true; }

    void WejscieBudowy()
    {
        for (int i = 0; i < Bazy.Elementy.Length; i++) if (Input.GetKeyDown(i == 9 ? KeyCode.Alpha0 : KeyCode.Alpha1 + i)) bazy.Wybierz(i);
        float k = Input.mouseScrollDelta.y; if (k != 0) bazy.Wybierz((bazy.Wybrany + (k < 0 ? 1 : Bazy.Elementy.Length - 1)) % Bazy.Elementy.Length);
        if (Input.GetKeyDown(KeyCode.Q)) bazy.Obroc(); if (Input.GetKeyDown(KeyCode.F) || Mysz.Klikniety(0)) bazy.Postaw(); if (Input.GetKeyDown(KeyCode.X)) bazy.Rozbierz();
    }

    /// <summary>Policjant złapał gracza: koniec wyzwania i sterowania.</summary>
    public void Zatrzymany() { if (Menu) OtworzMenu(false); pomoc = false; wZjezdzie = false; oczekujace = 0; if (wyzwania.Trwa >= 0) wyzwania.Przerwij("Zatrzymany. Wyzwanie przerwane"); trik = "ZATRZYMANY"; trikCzas = 2.4f; }
    public void Wolny() { Teleport(1); Komunikat("Kara odsiedziana. Jesteś wolny", 5); }

    void WejsciePieszo()
    {
        bool wez = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton4); float pion = Input.GetAxis("Vertical"), bok = Input.GetAxis("Horizontal");
        if (pieszy.Auto)
        {
            if (Mysz.Jazda(0)) pion = 1; else if (Mysz.Jazda(1)) pion = -1;
            kamera.klawisze = Mathf.Abs(bok) > .1f || pieszy.Auto.Predkosc < -.3f;
            pieszy.we = new PoleceniaPieszego { uzyj = wez, auto = new Samochod.Ster { gaz = pion, skret = bok, reczny = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton0), klakson = Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.JoystickButton2) } }; return;
        }
        if (Input.GetKeyDown(KeyCode.B)) bazy.Przelacz(); bool buduje = bazy.Buduje, celuje = buduje || pieszy.Zamach > 0;      // przy celowaniu i budowaniu A/D obraca w miejscu
        if (celuje && Mysz.Ruszana(3) && Mathf.Abs(bok) < .1f) pieszy.transform.rotation = Quaternion.Euler(0, Mathf.MoveTowardsAngle(pieszy.transform.eulerAngles.y, kamera.Kat, 540 * Time.deltaTime), 0);
        pieszy.we = new PoleceniaPieszego
        {
            ruch = celuje ? pion : 0, obrot = celuje ? bok : 0, kier = celuje ? Vector2.zero : Vector2.ClampMagnitude(new Vector2(bok, pion), 1), bieg = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.JoystickButton1),
            skok = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton0), akcja = !buduje && (Input.GetKey(KeyCode.F) || Mysz.Przycisk(0) || Input.GetKey(KeyCode.JoystickButton2)),
            kamien = !buduje && (Input.GetKey(KeyCode.G) || Mysz.Przycisk(1) || Input.GetKey(KeyCode.JoystickButton5)), petarda = !buduje && Input.GetKey(KeyCode.Z), uzyj = wez, kucnij = !buduje && Input.GetKeyDown(KeyCode.X)
        };
    }

    void WejscieJazdy()
    {
        var w = new Polecenia
        {
            skret = Input.GetAxis("Horizontal"),
            gaz = Mathf.Max(0, Input.GetAxis("Vertical")), hamulec = Mathf.Max(0, -Input.GetAxis("Vertical")),
            pochyl = Input.GetAxis("Vertical"),
            beczka = (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0),
            sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.JoystickButton1),
            skok = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton0),
            manual = Input.GetKey(KeyCode.F) || !Przegladarka && Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.JoystickButton2)
        };
        GazMysza(ref w);
        OdblokujTriki(ref w, Input.GetAxisRaw("Vertical"), Input.GetAxisRaw("Horizontal"));
        rower.we = w;
        for (int i = 0; i < KlawiszeTrikow.Length; i++) if (Input.GetKey(KlawiszeTrikow[i])) rower.we.trik = i + 1;
        if (Input.GetKeyDown(KeyCode.T)) { rower.asysta = !rower.asysta; Komunikat(rower.asysta ? "Pomoc w locie włączona" : "Pomoc w locie wyłączona"); }
        if (Input.GetKeyDown(KeyCode.Z) && !rower.Rozbity) pieszy.petardy.Upusc(rower.transform.position - rower.transform.forward * .9f + Vector3.up * .5f, rower.PredkoscLiniowa * .25f);
        if (Input.GetKeyDown(KeyCode.V)) UstawPojazd((Typ)(((int)rower.typ + 1) % Pojazd.Wszystkie.Length));
        if (rower.NaZiemi && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton4))) Zejdz();
        if (pomoc && rower.Cialo.linearVelocity.magnitude > 6) pomoc = false;
    }

    /// <summary>Klawisz trzymany od najazdu nie robi salta: w locie trzeba go puścić i wcisnąć ponownie.</summary>
    public void OdblokujTriki(ref Polecenia w, float pion, float bok)
    {
        if (rower.NaZiemi) { pionWolny = bokWolny = false; return; }
        if (Mathf.Abs(pion) < 0.2f) pionWolny = true;
        if (Mathf.Abs(bok) < 0.2f || rower.CzasLotu > 0.3f) bokWolny = true;
        if (!pionWolny) w.pochyl = 0;
        if (!bokWolny) w.skret = 0;
    }

    public void Zejdz()
    {
        if (rower.Rozbity || !rower.NaZiemi) return;
        if (!pieszy.Zejdz()) { Komunikat("Zwolnij, żeby zejść"); return; }
        wZjezdzie = false; oczekujace = 0; pomoc = false; Komunikat("Idziesz pieszo");
    }

    void Wroc()
    {
        if (sluzba.Trwa && pieszy.Aktywny) { sluzba.Ratuj(); return; }
        if (pieszy.Aktywny) { if (pieszy.Auto && Scigany()) return; if (kanaly.Trwa || Vector3.Distance(pieszy.transform.position, rower.transform.position) > 3 && Scigany()) return; pieszy.Wsiadz(); return; }
        if (bezpieczne.Count > 0) { var m = bezpieczne.Peek(); Postaw(m.p + Vector3.up * 0.2f, m.kat); }
        else Postaw(rower.transform.position + Vector3.up * 0.5f, rower.transform.eulerAngles.y);
    }

    void Ocen(float czas)
    {
        if (czas < 0.38f) return;
        var cz = new List<string>(); int p = (int)(czas * 100);
        int os = Mathf.RoundToInt(Mathf.Abs(obrotyLotu.y) / 180f) * 180;
        int salta = Mathf.RoundToInt(Mathf.Abs(obrotyLotu.x) / 360f), beczki = Mathf.RoundToInt(Mathf.Abs(obrotyLotu.z) / 360f);
        if (salta > 0) { cz.Add((salta > 1 ? salta + "x " : "") + (obrotyLotu.x < 0 ? "Backflip" : "Frontflip")); p += 400 * salta * salta; }
        if (beczki > 0) { cz.Add((beczki > 1 ? beczki + "x " : "") + "Beczka"); p += 450 * beczki * beczki; }
        if (os >= 180) { cz.Add("Obrót " + os); p += os; }
        // Kilka trików w jednym locie jest wartych więcej niż ich suma
        foreach (var t in triki) cz.Add(t); p += 250 * triki.Count * triki.Count; triki.Clear();
        if (cz.Count == 0) cz.Add("Skok");
        float odl = Vector3.Distance(Vector3.ProjectOnPlane(rower.transform.position, Vector3.up), Vector3.ProjectOnPlane(poczatekLotu, Vector3.up));
        Dolicz(string.Join(" + ", cz) + $"  ({czas:0.0} s, {odl:0.0} m)", p + (int)(odl * 10));
        OstatniLot = $"czas={czas:0.00} odl={odl:0.0} szczyt={szczytLotu - ziemiaLotu:0.00} obroty={obrotyLotu}";
    }
    public string OstatniLot { get; private set; } = "";

    void Dolicz(string n, int p) { oczekujacyTrik = oczekujace > 0 ? oczekujacyTrik + " + " + n : n; oczekujace += p; oczekujCzas = 0.45f; }

    void Zjazd(float dt)
    {
        Vector3 p = rower.transform.position;
        if (!wZjezdzie && Vector3.Distance(p, zjazd[4]) < 4f && rower.Predkosc > 1) { wZjezdzie = true; czasZjazdu = 0; Komunikat("Start! Jedź do mety."); }
        if (!wZjezdzie) return;
        czasZjazdu += dt;
        if (Vector3.Distance(p, zjazd[zjazd.Length - 7]) < 5f)
        {
            wZjezdzie = false; bool rek = najlepszy <= 0 || czasZjazdu < najlepszy;
            if (rek) { najlepszy = czasZjazdu; if (test == null) PlayerPrefs.SetFloat("zjazdCzas", najlepszy); }
            Komunikat($"Meta: {czasZjazdu:0.00} s" + (rek ? "   NOWY REKORD" : $"   (rekord {najlepszy:0.00} s)"), 6);
        }
    }

    /// <summary>Test nie nadpisuje rekordów gracza.</summary>
    public bool Zapisuje => !Test.Uruchomiony;
    public void Nagroda(string opis, int pkt) { Dopisz(pkt); trik = $"{opis}   +{pkt}"; trikCzas = 2.6f; }
    /// <summary>Wygląd postaci z ustawień: wybrana osoba, a za komplet kapsli złoty kask.</summary>
    public void UbierzPostac() { jezdziec.UstawPostac(rower.postac); jezdziec.UstawKolor(null, kapsle.Wszystkie > 0 && kapsle.Komplet ? new Color(1, .70f, .15f) : new Color(.07f, .075f, .085f)); }

    public void Komunikat(string s, float t = 2.5f) { komunikat = s; komunikatCzas = t; }

    void OnGUI()
    {
        if (test != null && test.BezNapisow) return;
        if (jakosc.Rozgrzewka) { Zaslona(); return; }
        if (duzy == null)
        {
            tlo = Kolor(new Color(0.03f, 0.05f, 0.08f, 0.62f)); pasek = Kolor(new Color(1f, 0.55f, 0.1f));
            duzy = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            sredni = new GUIStyle(duzy); maly = new GUIStyle(GUI.skin.label) { wordWrap = false, richText = true };
            ramka = new GUIStyle { normal = { background = tlo } }; prawy = new GUIStyle(maly) { alignment = TextAnchor.UpperRight, fontSize = 22 }; tabliczka = new GUIStyle(duzy) { fontSize = 24, richText = false };
            GUIStyle Guzik(Color a, Color b) => new GUIStyle(duzy) { fontSize = 28, normal = { background = Kolor(a), textColor = Color.white }, hover = { background = Kolor(b), textColor = Color.white }, active = { background = Kolor(b), textColor = Color.white } };
            przycisk = Guzik(new Color(1, 1, 1, .10f), new Color(1, 1, 1, .22f)); wybrany = Guzik(new Color(.10f, .45f, .75f, .85f), new Color(.13f, .52f, .85f, .95f)); start = Guzik(new Color(.90f, .45f, .05f), new Color(1, .55f, .12f)); start.fontSize = 40;
            pole = new GUIStyle(GUI.skin.textField) { fontSize = 25, alignment = TextAnchor.MiddleLeft, richText = false };
        }
        float s = Screen.height / 1080f, sz = Screen.width / s;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        duzy.fontSize = 62; sredni.fontSize = 34; maly.fontSize = 25;

        if (policja.Teraz == Policja.Stan.Wiezienie) { RysujWiezienie(sz); return; }
        if (Menu) { Tabliczki(s); RysujMenu(); if (komunikatCzas > 0 && policja.Poscig) Cien(new Rect(sz / 2 - 600, 60, 1200, 60), komunikat, sredni, Color.white); return; }
        if (Mathf.Max(kanaly.Ciemnosc, pieszy.klatka.Ciemnosc) is var ciemno && ciemno > 0) { GUI.color = new Color(0, 0, 0, ciemno); GUI.DrawTexture(new Rect(0, 0, sz, 1080), Texture2D.whiteTexture); GUI.color = Color.white; }
        if (odkrycia.Otwarta)
        {
            var m = odkrycia.RysujDuzy(sz, ramka, maly, tabliczka, Strzalka); if (m != null && !Scigany() && !NaWezwaniu()) { odkrycia.Zamknij(); wZjezdzie = false; miejsce = -1; var w = przepisy.Chodnik(m.p); Postaw(w, 0); Komunikat(m.nazwa); }
            if (komunikatCzas > 0) Cien(new Rect(sz / 2 - 600, 10, 1200, 50), komunikat, sredni, Color.white); return;
        }
        odkrycia.RysujMaly(new Rect(34, 128, 188, 188), ramka, Strzalka); plecak.RysujWskaznik(sz, maly); if (plecak.Otwarty) { plecak.Rysuj(sz, ramka, maly, przycisk); if (komunikatCzas > 0) Cien(new Rect(sz / 2 - 600, 112, 1200, 50), komunikat, sredni, Color.white); return; }
        GUI.Box(new Rect(sz - 330, 930, 300, 120), GUIContent.none, ramka);
        GUI.Label(new Rect(sz - 330, 925, 300, 85), $"{(pieszy.Aktywny ? pieszy.Predkosc : rower.Cialo.linearVelocity).magnitude * 3.6f:0}", duzy);
        GUI.Label(new Rect(sz - 330, 1000, 300, 45), "km/h", sredni);
        if (pieszy.Auto) RysujZnak(sz); else if (pieszy.Aktywny && pieszy.Kondycja < .99f) { GUI.DrawTexture(new Rect(sz - 330, 908, 300, 14), tlo); GUI.color = pieszy.Zmeczony ? new Color(1, .35f, .25f) : new Color(.4f, .9f, .5f); GUI.DrawTexture(new Rect(sz - 328, 910, 296 * pieszy.Kondycja, 10), Texture2D.whiteTexture); GUI.color = Color.white; }
        GUI.Box(new Rect(30, 25, 420, 92), GUIContent.none, ramka);
        GUI.Label(new Rect(48, 30, 310, 42), $"<b>Punkty: {punkty}</b>", maly);
        GUI.Label(new Rect(48, 68, 310, 42), $"Rekord: {rekord}", maly); if (siec.Polaczona) GUI.Label(new Rect(262, 30, 188, 42), $"<color=#9df0a5>Gracze: {siec.Ilu + 1}</color>", maly);
        GUI.Label(new Rect(262, 68, 188, 42), $"Kapsle: {kapsle.Zebrane}/{kapsle.Wszystkie}", maly);
        if (wyzwania.Trwa >= 0) RysujWyzwanie(sz); else if (policja.Poscig) RysujPoscig(sz); else if (sluzba.Trwa) RysujSluzbe(sz); if (bazy.Buduje) RysujBudowe(sz);
        if (wZjezdzie) Cien(new Rect(sz / 2 - 200, 25, 400, 80), $"{czasZjazdu:0.00} s", duzy, Color.white);
        if (trikCzas > 0) Cien(new Rect(sz / 2 - 700, 210, 1400, 80), trik, duzy, trik == "UPADEK" ? new Color(1, .35f, .25f) : new Color(1, .8f, .25f));
        if (komunikatCzas > 0) Cien(new Rect(sz / 2 - 600, 130, 1200, 60), komunikat, sredni, Color.white);
        if (pieszy.Aktywny)
        {
            if (pieszy.Podpowiedz != "") Cien(new Rect(sz / 2 - 600, 940, 1200, 50), pieszy.Podpowiedz, sredni, Color.white);
            if (pieszy.Zamach > 0)
            {
                GUI.DrawTexture(new Rect(sz / 2 - 130, 1000, 260, 16), tlo); GUI.DrawTexture(new Rect(sz / 2 - 128, 1002, 256 * pieszy.Zamach, 12), pasek);
                if (pieszy.Idealnie > 0) GUI.DrawTexture(new Rect(sz / 2 - 128 + 256 * (pieszy.Idealnie - .06f), 994, 256 * .12f, 28), Znacznik);
            }
        }
        if (rower.Ladowanie > 0.02f)
        {
            GUI.DrawTexture(new Rect(sz / 2 - 130, 1000, 260, 16), tlo);
            GUI.DrawTexture(new Rect(sz / 2 - 128, 1002, 256 * rower.Ladowanie, 12), pasek);
        }
        Tabliczki(s);
        if (siec.Wlaczona) GUI.Label(new Rect(sz - 920, 60, 900, 40), siec.Polaczona ? $"Pokój <b>{siec.Pokoj}</b>, graczy: {siec.Ilu + 1}{(siec.Zamkniety ? ", na hasło" : "")}. W całej grze: {Mathf.Max(siec.Wykaz.Razem, siec.Ilu + 1)}" : "Łączenie z pokojem...", prawy);
        GUI.Label(new Rect(sz - 860, 20, 840, 40), "Mapa: © OpenStreetMap contributors (ODbL), ortofoto i teren: GUGiK", prawy);
        if (siec.Wlaczona) siec.Czat.Rysuj(pomoc ? 790 : 35, bazy.Buduje ? 800 : 920, ramka, maly, przycisk, pole);
        if (!pomoc) { GUI.Label(new Rect(35, 1030, 1100, 40), (pieszy.Auto && sluzba.Trwa ? "H: sterowanie   Q: syrena   E: wysiądź   F: klakson   R: na ulicę   M: menu" : pieszy.Auto ? "H: sterowanie   E: wysiądź   F: klakson   M: menu" : pieszy.Aktywny ? "H: sterowanie   E: wsiądź, weź   B: buduj   K: plecak   L: latarka   N: plan   M: menu" : "H: sterowanie   E: zejdź   V: zmień pojazd   N: plan   M: menu") + (siec.Wlaczona ? "   Enter: czat" : ""), maly); return; }
        GUI.Box(new Rect(30, 330, 740, 720), GUIContent.none, ramka); GUI.Label(new Rect(55, 340, 710, 710), sluzba.Trwa && pieszy.Aktywny ? PomocSluzby : pieszy.Auto ? PomocAuta : pieszy.Aktywny ? PomocPieszo : PomocJazdy, maly);
    }

    /// <summary>Czas, numer bramki i strzałka do następnej.</summary>
    void RysujWyzwanie(float sz)
    {
        var w = wyzwania; GUI.Box(new Rect(sz / 2 - 170, 14, 340, 104), GUIContent.none, ramka);
        Cien(new Rect(sz / 2 - 170, 12, 340, 70), $"{w.Czas:0.0} s", duzy, Color.white); GUI.Label(new Rect(sz / 2 - 170, 76, 340, 40), $"<size=26>bramka {w.Bramka} z {w.Ile}</size>", sredni);
        Wskaz(sz, w.Cel, 178);
    }

    /// <summary>Strzałka w stronę celu; znika, gdy cel jest na wprost.</summary>
    void Wskaz(float sz, Vector3 cel, float y)
    {
        Vector3 d = cel - Camera.main.transform.position; float kat = Vector3.SignedAngle(Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up), Vector3.ProjectOnPlane(d, Vector3.up), Vector3.up);
        if (Mathf.Abs(kat) < 14) return;                       // bramka jest na wprost, strzałka tylko by zasłaniała
        var stara = GUI.matrix; GUIUtility.RotateAroundPivot(kat, new Vector2(sz / 2, y) * (Screen.height / 1080f)); GUI.DrawTexture(new Rect(sz / 2 - 34, y - 34, 68, 68), Strzalka); GUI.matrix = stara;
    }

    /// <summary>Pościg: czy policja widzi gracza, ile jeszcze się chować i gdzie jest najbliższa studzienka.</summary>
    void RysujPoscig(float sz)
    {
        bool niebieski = Mathf.Repeat(Time.time * 2, 1) < .5f; GUI.Box(new Rect(sz / 2 - 230, 14, 460, 104), GUIContent.none, ramka);
        Cien(new Rect(sz / 2 - 230, 14, 460, 62), "POLICJA", duzy, niebieski ? new Color(.35f, .6f, 1) : new Color(1, .35f, .3f));
        GUI.Label(new Rect(sz / 2 - 230, 74, 460, 40), $"<size=25>{policja.Opis}</size>", sredni);
        if (Kanaly.Wewnatrz) return; float d = kanaly.DoNajblizszej(policja.Gracz, out var gdzie); if (d < 2) return; Wskaz(sz, gdzie, 262); Cien(new Rect(sz / 2 - 200, 296, 400, 36), $"studzienka {d:0} m", tabliczka, Color.white);
    }

    /// <summary>Znak z ograniczeniem prędkości w miejscu, w którym jedzie auto.</summary>
    void RysujZnak(float sz)
    {
        if (!znak)
        {
            znak = new Texture2D(96, 96, TextureFormat.RGBA32, false); for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++) { float r = new Vector2(x - 47.5f, y - 47.5f).magnitude; var k = r < 34 ? Color.white : Color.Lerp(Color.white, new Color(.80f, .06f, .05f), r - 34); k.a = Mathf.Clamp01(47.5f - r); znak.SetPixel(x, y, k); } znak.Apply();
        }
        bool mruga = przepisy.ZaSzybko && Mathf.Repeat(Time.time * 3, 1) < .5f; float w = mruga ? 124 : 110; var p = new Rect(sz - 180 - w / 2, 855 - w / 2, w, w); GUI.DrawTexture(p, znak); sredni.normal.textColor = Color.black; sredni.fontSize = 42; GUI.Label(p, przepisy.Limit.ToString(), sredni); sredni.fontSize = 34; sredni.normal.textColor = Color.white;
    }
    Texture2D znak;

    /// <summary>Pasek budowania: elementy, koszt i zapas.</summary>
    void RysujBudowe(float sz)
    {
        int n = Bazy.Elementy.Length; float w = Mathf.Min(176, (sz - 370) / n); float x = sz / 2 - n * w / 2; if (x + n * w > sz - 340) x = Mathf.Max(20, sz - 350 - n * w);
        for (int i = 0; i < n; i++)
        {
            var e = Bazy.Elementy[i]; var r = new Rect(x + i * w, 810, w - 8, 84); GUI.Box(r, GUIContent.none, bazy.Wybrany == i ? wybrany : ramka); bool stac = bazy.Mam(e.z) >= e.ile;
            GUI.Label(new Rect(r.x + 10, r.y + 6, w, 80), $"<size=22><b>{(i + 1) % 10}</b> {e.nazwa}</size>\n<size=19><color={(stac ? "#9df0a5" : "#ffb0a5")}>{Bazy.NazwySurowcow[(int)e.z]} {bazy.Mam(e.z)}/{e.ile}</color></size>", maly);
        }
        Cien(new Rect(x, 900, n * w, 36), (bazy.Uwaga == "" ? "F: postaw" : bazy.Uwaga) + "   Q: obróć   X: rozbierz   B: koniec", tabliczka, bazy.Uwaga == "" ? Color.white : new Color(1, .7f, .6f));
    }

    /// <summary>Cela: kraty, powód zatrzymania i odliczanie.</summary>
    void RysujWiezienie(float sz)
    {
        void Pole(float x, float y, float w, float h, Color k) { GUI.color = k; GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture); GUI.color = Color.white; }
        Pole(0, 0, sz, 1080, new Color(.15f, .155f, .165f)); for (int i = 0; i < 9; i++) { Pole(0, i * 96, sz, 4, new Color(.11f, .115f, .12f)); for (float x = i % 2 * 110; x < sz; x += 220) Pole(x, i * 96, 4, 96, new Color(.11f, .115f, .12f)); }
        Pole(0, 860, sz, 220, new Color(.10f, .10f, .105f)); Pole(sz * .72f, 110, 210, 150, new Color(.55f, .68f, .80f)); for (int i = 0; i < 4; i++) Pole(sz * .72f + 25 + i * 48, 110, 12, 150, new Color(.07f, .07f, .08f));
        Pole(90, 690, 420, 34, new Color(.30f, .22f, .15f)); Pole(110, 724, 22, 150, new Color(.2f, .15f, .1f)); Pole(468, 724, 22, 150, new Color(.2f, .15f, .1f));
        for (float x = 40; x < sz; x += 150) { Pole(x, 0, 30, 1080, new Color(.045f, .047f, .052f)); Pole(x + 7, 0, 6, 1080, new Color(.20f, .21f, .23f)); } Pole(0, 180, sz, 26, new Color(.045f, .047f, .052f)); Pole(0, 940, sz, 26, new Color(.045f, .047f, .052f));
        Pole(sz / 2 - 430, 320, 860, 400, new Color(.03f, .04f, .06f, .93f)); duzy.fontSize = 74; Cien(new Rect(sz / 2 - 430, 335, 860, 95), "WIĘZIENIE", duzy, new Color(1, .45f, .3f));
        sredni.wordWrap = true; sredni.fontSize = 29; GUI.Label(new Rect(sz / 2 - 400, 430, 800, 95), "Za: " + policja.Powod, sredni); sredni.wordWrap = false; duzy.fontSize = 96; GUI.Label(new Rect(sz / 2 - 400, 525, 800, 110), $"{Mathf.CeilToInt(policja.Kara)} s", duzy);
        sredni.fontSize = 27; GUI.Label(new Rect(sz / 2 - 400, 632, 800, 80), $"Mandat: {policja.Mandat} pkt. Wpisów w kartotece: {policja.Kartoteka}\nPetardy oddamy za minutę", sredni);
    }

    Texture2D strzalka; Texture2D Strzalka
    {
        get
        {
            if (strzalka) return strzalka;
            strzalka = new Texture2D(64, 64, TextureFormat.RGBA32, false); 
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                // Grot z wcięciem u dołu, miękki brzeg
                float bok = Mathf.Abs(x - 31.5f), g = Mathf.Min((62 - y) * .5f - bok, y - 4 - (22 - bok * .8f)); strzalka.SetPixel(x, y, new Color(1, .55f, .1f, Mathf.Clamp01(g * .7f + .5f)));
            }
            strzalka.Apply(); return strzalka;
        }
    }

    const string PomocMiejsca = "\n\n<b>MIEJSCA</b>\n<b>1</b> aleja spacerowa     <b>2</b> skwer z fontanną     <b>3</b> wieżowce\n<b>4</b> ul. Hermana     <b>5</b> skatepark     <b>6</b> wieża startowa\n<b>7</b> góra, zjazd na czas     <b>8</b> boiska przy szkole\n<b>9</b> Stary Rynek     <b>0</b> nabrzeże Wisły\n<b>Niebieska bramka</b>: wyzwanie na czas\n\n";
    static string PomocKoniec => "<b>C</b> kamera     <b>J</b> jakość     <b>N</b> plan     <b>H</b> ukryj     <b>M</b> menu\n<b>Enter</b> czat     <b>Y</b> mysz: tak / nie" + (Przegladarka ? "" : "     <b>F11</b> pełny ekran");

    string PomocJazdy
    {
        get
        {
            string[] t = rower.Dane.triki; string wTriki = "\n<b>TRIKI</b> (z ziemi albo w locie)\n"; for (int i = 0; i < t.Length; i++) wTriki += $"<b>{KlawiszeTrikow[i]}</b> {t[i]}" + (i % 3 == 2 ? "\n" : "     ");
            return $"<b>{rower.Dane.nazwa.ToUpper()}</b>\n<b>W</b> {(rower.Dane.naped ? "gaz" : rower.typ == Typ.Rower ? "pedałuj" : "odpychaj się")}     <b>Shift</b> szybciej     <b>S</b> hamuj, potem cofaj\n<b>A / D</b> skręt     <b>{KlawiszManual}</b> jazda na tylnym kole\n" +
                "<b>Spacja</b> przytrzymaj i puść: skok\n<b>E</b> zejdź i idź pieszo\n" + wTriki + "\n<b>W POWIETRZU</b>\n<b>S</b> salto w tył     <b>W</b> salto w przód (wciśnij w locie)\n<b>A / D</b> obrót     <b>Q / E</b> beczka\n" +
                "Puść klawisze przed lądowaniem, pojazd się wyrówna.\n\n<b>MYSZ</b>\nRuch: rozglądasz się, pojazd jedzie prosto\n<b>Lewy przycisk</b> jedź     <b>prawy</b> hamuj" + PomocMiejsca + "<b>V</b> pojazd     <b>R</b> powrót     <b>Z</b> petarda     <b>T</b> pomoc w locie\n" + PomocKoniec;
        }
    }

    static string PomocAuta => "<b>AUTO</b>\n<b>W</b> gaz     <b>S</b> hamulec, potem wsteczny     <b>A / D</b> skręt\n<b>Spacja</b> hamulec ręczny     <b>F</b> klakson     <b>E</b> wysiądź\n<b>Mysz</b> rozglądaj się\n<b>Lewy przycisk</b> jedź\n<b>Prawy przycisk</b> hamuj, potem cofaj\n\nZielone auta są na minuty i wolno je brać.\nKażde inne ma właściciela, więc to kradzież.\n\n<b>PRZEPISY</b>\nJedź najwyżej tyle, ile pokazuje znak. Policja przyjedzie też\nza jazdę po trawniku i chodniku, stłuczkę i potrącenie.\n\n" + PomocKoniec;
    static string PomocPieszo => "<b>PIESZO</b>\n<b>W S A D</b> idź     <b>mysz</b> rozglądaj się     <b>Shift</b> sprint (męczy)\n<b>Spacja</b> skok, przejście przez siatkę     <b>X</b> kucnij\n<b>E</b> wsiądź, weź rzecz, wejdź na drzewo,\n   do klatki w bloku albo do studzienki\n" +
        "<b>PIŁKA</b>  <b>F</b> albo lewy przycisk, przytrzymaj: strzał, rzut.\nDo kosza puść <b>F</b> na zielonym znaczniku.\n<b>KAMIENIE</b>  <b>G</b>     <b>PETARDY</b>  <b>Z</b>  przytrzymaj i puść\n<b>BAZA</b>  zbieraj graty (<b>E</b>), potem <b>B</b>: buduj. Także w kanałach!\n<b>PLECAK</b>  <b>K</b>     <b>LATARKA</b>  <b>L</b>     Podejdź, żeby zebrać.\n<b>POLICJA</b>  Chowaj się w krzakach, w bazie albo w kanałach.\nGdy widzi, jak schodzisz do studzienki, pójdzie za tobą.\n\n" +
        "<b>R</b> wróć na pojazd" + PomocMiejsca + PomocKoniec;

    Texture2D znacznik; Texture2D Znacznik => znacznik ? znacznik : znacznik = Kolor(new Color(.35f, .95f, .45f, .65f));

    // ------------------------------------------------------------ menu i gracze

    const string KlawiszManual =
#if UNITY_WEBGL && !UNITY_EDITOR
        "F";
#else
        "Ctrl / F";
#endif
    static bool Przegladarka => Application.platform == RuntimePlatform.WebGLPlayer;
    public bool Menu { get; private set; }
    string nick, pokoj, haslo = "", uwagaPokoju; bool wspolna, pokazPokoje; int miejsce = 1;

    Mysz mysz; public Mysz Mysz => mysz ??= kamera.mysz = new Mysz();

    /// <summary>Lewy przycisk to gaz, prawy hamulec. Ruch myszy obraca tylko głowę i widok, skręca się klawiszami.</summary>
    public void GazMysza(ref Polecenia w)
    {
        if (Mysz.Jazda(0)) w.gaz = 1; else if (Mysz.Jazda(1)) w.hamulec = 1;
        kamera.klawisze = Mathf.Abs(w.skret) > .1f || rower.Predkosc < -.3f;
    }

    public void WybierzPokoj(string nazwa) { pokoj = nazwa; pokazPokoje = true; }

    /// <summary>Sprawdza, czy wybrany pokój wpuści gracza. Gdy nie, otwiera listę pokojów z powodem.</summary>
    bool MoznaWejsc()
    {
        pokoj = Siec.CzystyPokoj(pokoj); haslo = Szyfr.Czyste(haslo); uwagaPokoju = wspolna ? siec.Odmowa(pokoj, haslo) : null; if (uwagaPokoju != null) pokazPokoje = true; return uwagaPokoju == null;
    }

    public void OtworzMenu(bool tak)
    {
        siec.Czat.Zamknij();
        Menu = tak; kamera.podglad = tak;
        if (tak) return;
        nick = Siec.CzystyNick(nick); pokoj = Siec.CzystyPokoj(pokoj);
        PlayerPrefs.SetString("nick", nick); PlayerPrefs.SetString("pokoj", pokoj); PlayerPrefs.SetString("haslo", haslo); PlayerPrefs.SetInt("wspolna", wspolna ? 1 : 0); PlayerPrefs.Save();
        if (!wspolna) { siec.Opusc(); siec.Nasluchuj(false); } else if (MoznaWejsc()) siec.Dolacz(nick, pokoj, haslo); pokazPokoje = false;
        kamera.Przeskocz();
    }

    public void UstawPojazd(Typ t)
    {
        if (rower.Rozbity || pieszy.Aktywny && Scigany()) return;
        pieszy.Wsiadz();
        rower.typ = t; jezdziec.Zmien(t); PlayerPrefs.SetInt("pojazd", (int)t);
        if (!Menu) Komunikat(rower.Dane.nazwa);
    }

    void WczytajUstawienia()
    {
        nick = PlayerPrefs.GetString("nick", "Gracz" + Random.Range(100, 1000)); pokoj = PlayerPrefs.GetString("pokoj", "plock"); wspolna = PlayerPrefs.GetInt("wspolna", 1) == 1; haslo = PlayerPrefs.GetString("haslo", "");
        // Link z pokojem: ...?pokoj=nazwa
        string u = Application.absoluteURL ?? ""; int i = u.IndexOf("pokoj="); if (i >= 0) { string p = Siec.CzystyPokoj(u.Substring(i + 6).Split('&', '#')[0]); if (p != pokoj) haslo = ""; pokoj = p; wspolna = true; }
        if (wspolna && !Test.Uruchomiony) siec.Nasluchuj(true);
        rower.postac = (Test.Postac >= 0 ? Test.Postac : PlayerPrefs.GetInt("postac", 0)) == 1 ? 1 : 0;
        UstawPojazd((Typ)Mathf.Clamp(PlayerPrefs.GetInt("pojazd", 0), 0, Pojazd.Wszystkie.Length - 1));
    }

    void RysujMenu()
    {
        const float x = 40, w = 700;
        GUI.Box(new Rect(x, 130, w, 900), GUIContent.none, ramka);
        sredni.alignment = TextAnchor.MiddleLeft; GUI.Label(new Rect(x + 30, 140, w, 60), "Płock: Tysiąclecia i Stare Miasto", sredni); sredni.alignment = TextAnchor.MiddleCenter;
        GUI.Label(new Rect(x + 30, 200, 600, 35), "<b>Na czym jedziesz?</b>", maly);
        for (int i = 0; i < Pojazd.Wszystkie.Length; i++)
        {
            var r = new Rect(x + 30 + i % 2 * 325, 240 + i / 2 * 135, 315, 125); bool w1 = (int)rower.typ == i;
            if (GUI.Button(r, GUIContent.none, w1 ? wybrany : przycisk)) UstawPojazd((Typ)i);
            GUI.Label(new Rect(r.x + 16, r.y + 8, 295, 115), $"<b>{Pojazd.Wszystkie[i].nazwa}</b>\n<size=21>{Pojazd.Wszystkie[i].opis}</size>", maly);
        }
        GUI.Label(new Rect(x + 30, 520, 600, 35), "<b>Skąd ruszasz?</b>", maly);
        for (int i = 0; i < starty.Length; i++)
        {
            var r = new Rect(x + 30 + i % 2 * 325, 558 + i / 2 * 41, 315, 37);
            if (GUI.Button(r, GUIContent.none, miejsce == i ? wybrany : przycisk) && !Scigany() && !NaWezwaniu()) Teleport(i);
            GUI.Label(new Rect(r.x + 12, r.y + 3, 300, 32), $"<size=20>{nazwyStartow[i]}</size>", maly);
        }
        if (GUI.Button(new Rect(x + 30, 768, 640, 44), GUIContent.none, wspolna ? wybrany : przycisk)) { wspolna = !wspolna; siec.Nasluchuj(wspolna); pokazPokoje = false; }
        GUI.Label(new Rect(x + 46, 773, 620, 40), wspolna ? "<b>Gra wspólna: tak</b>   <size=21>wpisz ksywkę, nie nazwisko</size>" : "<b>Gra wspólna: nie</b>   <size=21>jeździsz sam</size>", maly);
        if (wspolna)
        {
            GUI.Label(new Rect(x + 30, 824, 130, 40), "Pseudonim", maly); nick = GUI.TextField(new Rect(x + 165, 822, 180, 42), nick, 16, pole);
            GUI.Label(new Rect(x + 375, 824, 90, 40), "Pokój", maly); pokoj = GUI.TextField(new Rect(x + 455, 822, 215, 42), pokoj, 20, pole);
            if (GUI.Button(new Rect(x + 30, 872, 640, 42), GUIContent.none, pokazPokoje ? wybrany : przycisk)) pokazPokoje = !pokazPokoje;
            GUI.Label(new Rect(x + 46, 877, 620, 36), $"<b>Pokoje i hasło</b>   <size=21>{(siec.Wykaz.Polaczony ? $"teraz w grze: {siec.Wykaz.Razem}" : "łączenie...")}{(haslo != "" && Siec.CzystyPokoj(pokoj) != Pokoje.Ogolny ? ", pokój na hasło" : "")}</size>", maly);
        }
        if (wspolna && pokazPokoje) RysujPokoje(); else RysujZabawy();
        if (GUI.Button(new Rect(x + 30, 925, Przegladarka ? 640 : 420, 80), "JEDŹ", start) && MoznaWejsc()) OtworzMenu(false);
        if (!Przegladarka && GUI.Button(new Rect(x + 470, 925, 200, 80), "Wyjście", przycisk)) Application.Quit();
    }

    /// <summary>Lista pokojów z liczbą graczy oraz rezerwacja pokoju na hasło.</summary>
    void RysujPokoje()
    {
        float x = Screen.width * 1080f / Screen.height - 420; GUI.Box(new Rect(x, 130, 380, 785), GUIContent.none, ramka); var wykaz = siec.Wykaz; string czysty = Siec.CzystyPokoj(pokoj); bool ogolny = czysty == Pokoje.Ogolny;
        GUI.Label(new Rect(x + 25, 145, 330, 80), $"<b>Kto gdzie gra</b>\n<size=20>{(wykaz.Polaczony ? $"Wszystkich graczy: {wykaz.Razem}" : "Łączenie z listą pokojów...")}</size>", maly);
        int ile = Mathf.Min(wykaz.Lista.Count, 6);
        for (int i = 0; i < ile; i++)
        {
            var p = wykaz.Lista[i]; var r = new Rect(x + 25, 222 + i * 56, 330, 50);
            if (GUI.Button(r, GUIContent.none, p.nazwa == czysty && p.zamkniety == (haslo != "" && !ogolny) ? wybrany : przycisk)) { if (p.nazwa != czysty || !p.zamkniety) haslo = ""; pokoj = p.nazwa; uwagaPokoju = p.zamkniety && haslo == "" ? "Ten pokój jest zarezerwowany.\nWpisz hasło." : null; GUI.FocusControl(""); }
            GUI.Label(new Rect(r.x + 14, r.y + 8, 250, 40), $"<size=23><b>{p.nazwa}</b></size> <size=18>{(i == 0 ? "dla wszystkich" : p.zamkniety ? "na hasło" : "otwarty")}</size>", maly); GUI.Label(new Rect(r.xMax - 60, r.y + 8, 50, 36), $"<b>{p.graczy}</b>", prawy);
        }
        if (wykaz.Lista.Count > ile) GUI.Label(new Rect(x + 25, 558, 330, 30), $"<size=19>i jeszcze pokojów: {wykaz.Lista.Count - ile}</size>", maly);
        GUI.Label(new Rect(x + 25, 590, 330, 36), "<b>Zarezerwuj pokój</b>", maly);
        if (ogolny) GUI.Label(new Rect(x + 25, 630, 330, 130), "<size=20>Pokój plock jest zawsze otwarty.\nŻeby grać tylko ze znajomymi,\nwpisz po lewej inną nazwę.</size>", maly);
        else
        {
            GUI.Label(new Rect(x + 25, 634, 90, 40), "Hasło", maly); string h = GUI.TextField(new Rect(x + 110, 632, 245, 42), haslo, Szyfr.MaxHasla, pole); if (h != haslo) { haslo = h; uwagaPokoju = null; }
            GUI.Label(new Rect(x + 25, 682, 340, 130), "<size=20>Wejdzie tylko ten, kto zna hasło.\nPodaj je znajomym. Wymyśl nowe,\nnie takie jak do innych kont.\nBez hasła pokój jest otwarty.</size>", maly);
        }
        if (uwagaPokoju != null) GUI.Label(new Rect(x + 25, 808, 340, 90), $"<size=22><color=#ffb0a5><b>{uwagaPokoju}</b></color></size>", maly);
    }

    /// <summary>Prawa strona menu: postać, wyzwania i kapsle.</summary>
    void RysujZabawy()
    {
        float x = Screen.width * 1080f / Screen.height - 420; GUI.Box(new Rect(x, 130, 380, 700), GUIContent.none, ramka); GUI.Label(new Rect(x + 25, 735, 330, 90), $"<b>Odkryte miejsca: {odkrycia.Odkryte} z {odkrycia.Miejsca.Count}</b>\n<size=20>Skrzynie: {odkrycia.OtwarteSkrzynie} z {odkrycia.IleSkrzynek}. Plan pod klawiszem N.</size>", maly);
        if (GUI.Button(new Rect(x, 842, 380, 48), GUIContent.none, boty.Wlaczone ? wybrany : przycisk)) boty.Przelacz();
        GUI.Label(new Rect(x + 20, 849, 350, 40), boty.Wlaczone ? $"<b>Boty: tak</b>   <size=21>do {Boty.Najwiecej}, jeżdżą z tobą</size>" : "<b>Boty: nie</b>", maly);
        PrzyciskSluzby(x);
        GUI.Label(new Rect(x + 25, 145, 330, 35), "<b>Kim jesteś?</b>", maly);
        for (int i = 0; i < 2; i++)
        {
            var r = new Rect(x + 25 + i * 168, 185, 160, 48); if (GUI.Button(r, GUIContent.none, rower.postac == i ? wybrany : przycisk)) { rower.postac = i; PlayerPrefs.SetInt("postac", i); UbierzPostac(); }
            GUI.Label(new Rect(r.x + 12, r.y + 7, 150, 38), i == 0 ? "Chłopak" : "Dziewczyna", maly);
        }
        GUI.Label(new Rect(x + 25, 258, 330, 35), "<b>Wyzwania na czas</b>", maly);
        for (int i = 0; i < wyzwania.Lista.Length; i++)
        {
            var r = new Rect(x + 25, 298 + i * 70, 330, 62); if (GUI.Button(r, GUIContent.none, przycisk)) { if (Scigany() || NaWezwaniu() || !MoznaWejsc()) return; var (p, kat) = wyzwania.Start(i); wZjezdzie = false; miejsce = -1; Postaw(p, kat); OtworzMenu(false); Komunikat("Wjedź w niebieską bramkę, żeby ruszył czas", 5); return; }
            float rek = wyzwania.Rekord(i); int m = rek > 0 ? wyzwania.Medal(i, rek) : 3; string kolor = m == 0 ? "#ffd24a" : m == 1 ? "#d5dbe2" : m == 2 ? "#e09a5a" : "#ffffff";
            GUI.Label(new Rect(r.x + 14, r.y + 3, 310, 60), $"<size=23>{wyzwania.Lista[i].nazwa}, {wyzwania.Lista[i].dlugosc:0} m</size>\n<size=19><color={kolor}>{(rek > 0 ? $"rekord {rek:0.0} s" : "jeszcze bez rekordu")}</color></size>", maly);
        }
        GUI.Label(new Rect(x + 25, 590, 330, 130), $"<b>Złote kapsle: {kapsle.Zebrane} z {kapsle.Wszystkie}</b>\n<size=20>{(kapsle.Komplet ? "Komplet! Masz złoty kask." : "Szukaj ich na chodnikach,\nboiskach i w skateparku.\nZa komplet jest złoty kask.")}</size>", maly);
    }

    /// <summary>Gracze z pokoju i boty.</summary>
    public IEnumerable<Zdalny> Inni => siec.Gracze.Concat(boty.Widoczne);

    /// <summary>Pseudonimy nad innymi graczami i botami.</summary>
    void Tabliczki(float s)
    {
        var kam = Camera.main;
        if (!Menu) { foreach (var p in przechodnie.Ludzie) Okrzyk(p); foreach (var p in policja.ludzie) Okrzyk(p); }
        void Okrzyk(Jazda p)
        {
            if (!p.gameObject.activeSelf || p.Dymek == "") return; Vector3 e = kam.WorldToViewportPoint(p.transform.position + Vector3.up * 1.95f); if (e.z < .5f || e.z > 45) return;
            float x = e.x * Screen.width / s, y = (1 - e.y) * Screen.height / s, w = tabliczka.CalcSize(new GUIContent(p.Dymek)).x + 28; GUI.Box(new Rect(x - w / 2, y - 42, w, 42), GUIContent.none, ramka); Cien(new Rect(x - w / 2, y - 42, w, 42), p.Dymek, tabliczka, new Color(1, .93f, .6f));
        }
        foreach (var z in Inni.Concat(boty.ZWezwan))
        {
            Vector3 e = kam.WorldToViewportPoint(z.Miejsce + Vector3.up * .35f);
            if (e.z < 1 || e.z > 160) continue;
            if (!sluzba.Trwa) Cien(new Rect(e.x * Screen.width / s - 200, (1 - e.y) * Screen.height / s - 40, 400, 40), z.Nick, tabliczka, Color.white);      // policjant rozpoznaje ludzi po wyglądzie
            if (e.z > 60 || (z.Dymek != "" ? z.Dymek : siec.Czat.Mowi(z)) is not string mowi) continue;
            float w = tabliczka.CalcSize(new GUIContent(mowi)).x + 28, dx = e.x * Screen.width / s - w / 2, dy = (1 - e.y) * Screen.height / s - 86; GUI.Box(new Rect(dx, dy, w, 42), GUIContent.none, ramka); Cien(new Rect(dx, dy, w, 42), mowi, tabliczka, new Color(.8f, 1, .82f));
        }
    }

    void Zaslona()
    {
        if (!zaslona) { zaslona = Kolor(new Color(.08f, .125f, .17f)); napisZaslony = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Screen.height / 30 }; }
        var r = new Rect(0, 0, Screen.width, Screen.height); GUI.DrawTexture(r, zaslona); GUI.Label(r, $"Przygotowuję osiedle: {jakosc.Postep}%", napisZaslony);
    }
    Texture2D zaslona; GUIStyle napisZaslony;

    static void Cien(Rect r, string t, GUIStyle s, Color k)
    {
        s.normal.textColor = new Color(0, 0, 0, .75f); GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), t, s);
        s.normal.textColor = k; GUI.Label(r, t, s); s.normal.textColor = Color.white;
    }

    static Texture2D Kolor(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
}
