using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Testy automatyczne: RowerPlock.exe -test nazwa -zrzuty folder.
/// Skrypt steruje rowerem jak gracz, zapisuje telemetrię do logu i zrzuty ekranu.
/// </summary>
public class Test
{
    public static bool Uruchomiony { get; private set; }
    /// <summary>Opcja -postac 0 albo 1; bez niej -1, czyli wybór gracza.</summary>
    public static int Postac => int.Parse(Arg("-postac", "-1"));
    readonly Gra g; readonly string nazwa, folder; readonly float koniec; readonly float[] zrzuty;
    float t, logCzas; int nrZrzutu, indeks, upadki, loty; float vMax; Rower r => g.rower;

    Test(Gra g, string n, string f)
    {
        this.g = g; nazwa = n; folder = f; Uruchomiony = true;
        (koniec, zrzuty) = n switch
        {
            "punkty" => (Punkty.Length * 1.2f + .6f, Enumerable.Range(0, Punkty.Length).Select(i => i * 1.2f + 1).ToArray()),
            "trzymaj" => (7f, new[] { 4f }),
            "prosto" => (OdcinekProsto * g.starty.Length, new[] { 4f, 13.2f, 13.7f, 16.9f, 17.2f, 44f, 55.6f }),
            "trik" => (20f, new[] { 2.75f, 2.88f, 3.0f, 5.75f, 5.88f, 6.0f, 8.75f, 8.88f, 9.0f, 11.75f, 11.88f, 12.0f, 14.75f, 14.88f, 15.0f, 17.75f, 17.88f, 18.0f }),
            "patrz" => (44f, new[] { 6f, 9f, 11f, 12.5f, 14f, 16f }), "kamien" => (9f, new[] { 3.2f, 5.5f }), "plot" => (48f, new[] { 1.2f }), "noga" => (42f, new[] { 1.2f }),
            "auta" => (AutaZblizenia.Length * 1.2f + 1, Enumerable.Range(0, AutaZblizenia.Length).Select(i => i * 1.2f + 1).ToArray()),
            "park" => (WidokiParku.Length * 1.2f + 1, Enumerable.Range(0, WidokiParku.Length).Select(i => i * 1.2f + 1).ToArray()),
            "bowl" => (16f, new[] { 2f, 2.8f, 3.4f, 4f, 5f, 6f }), "polrura" => (12f, new[] { 1.5f, 2.5f, 3.5f, 5f }), "pump" => (30f, new[] { 3f, 7f, 10f, 18f }), "hopy" => (14f, new[] { 3.5f, 6f, 8.5f, 9.5f }), "schody" => (8f, new[] { 1.5f, 2.6f, 3.2f }),
            "ruchy" => (26f, Enumerable.Range(0, 48).Select(i => i < 24 ? 1.2f + i * .5f : 14.6f + (i - 24) * .45f).ToArray()),
            "wyzwanie" => (Arg("-trasa", "0") == "3" ? 225f : 62f, new[] { 1.5f, 4f, 8f, 12f, 16f, 20f }), "chodniki" => (3f, new float[0]), "balkony" => (40f, new float[0]), "swiadek" => (70f, new float[0]), "trawnik2" => (9f, new[] { 1.5f, 3f, 4.5f, 6f, 7.5f }), "petarda" => (19f, new[] { 2f, 3.5f }), "kapsle" => (32f, new[] { .5f, 8.5f, 31f }), "ludzie" => (24f, Enumerable.Range(1, 12).Select(i => i * 1.9f).ToArray()), "golebie" => (12f, new[] { 1f, 2.0f, 2.3f, 2.6f, 3f, 3.6f }),
            "potracenie" => (17f, new[] { 1.9f, 2.3f, 2.8f, 4f, 5.2f, 5.6f, 6.2f, 8f, 10.4f, 10.9f, 11.5f, 13f }),
            "karetka" => (95f, new float[0]), "policjant" => (110f, new float[0]), "policja" => (82f, new float[0]), "ucieczka" => (88f, new float[0]), "krzaki" => (70f, new float[0]), "baza" => (34f, new float[0]), "szkody" => (14f, new[] { 1.9f, 4.9f, 7.9f }),
            "prowadz" => (75f, new float[0]), "plac" => (52f, new float[0]), "podziemie" => (40f, new float[0]), "plecak" => (30f, new float[0]), "lampy" => (30f, new float[0]), "cmentarz" => (60f, new float[0]), "przeszkody" => (30f, new float[0]),
            "drganie" => (8f, new float[0]), "trawnik" => (20f, new[] { 3f }),
            "skret" => (10f, new[] { 3f, 6f, 9f }),
            "ulica" => (9f, new[] { 0.6f, 3f, 5.5f, 7f }),
            "wieza" => (9f, new[] { 0.5f, 2.2f, 2.8f, 3.1f, 3.4f, 3.8f, 4.4f }),
            "quarter" => (13f, new[] { 1f, 5.0f, 5.5f, 6f, 6.5f, 7f }),
            "salto" => (9f, new[] { 2.6f, 2.9f, 3.1f, 3.3f, 3.5f, 4.2f }),
            "gora" => (55f, new[] { 0.5f, 4f, 8f, 14f, 20f, 28f, 36f }),
            "upadek" => (10f, new[] { 2.6f, 2.9f, 3.1f, 3.4f, 4.2f, 6f }),
            "auto" => (14f, new[] { 3f, 7f, 10f, 13f }),
            "klawisze" => (14f, new[] { 13f }),
            "osiedle" => (20f, new[] { 1f, 5f, 9f, 13f, 17f }),
            "widoki" => (Widoki.Length * 1.5f + 1, Enumerable.Range(0, Widoki.Length).Select(i => i * 1.5f + 1.2f).ToArray()),
            "miasto" => (WidokiMiasta.Length * 1.5f + 1, Enumerable.Range(0, WidokiMiasta.Length).Select(i => i * 1.5f + 1.2f).ToArray()),
            "woda" => (30f, new float[0]), "rynek" => (18f, new[] { 1.5f, 5f, 9f, 13f, 17f }), "molo" => (18f, new[] { 1.5f, 5f, 9f, 13f, 17f }),
            "pokoje" => (14f, new[] { 10f, 13f }),
            "drzewo" => (30f, new[] { 4f, 7f, 10f, 15f, 17f, 20f }),
            "klatka" => (75f, new float[0]),
            "patrol" => (85f, new float[0]),
            "kamera" => (16f, new[] { 4f, 8.3f, 10f }),
            "jazda" => (16f, new[] { 3f, 5f }), "postoj" => (CzasPostoju * g.starty.Length, new float[0]), "zakrety" => (400f, new float[0]), "boty" => (70f, new[] { 6f, 14f, 22f, 30f, 38f, 46f }),
            "mysz" => (22f, new[] { 6f, 12f, 19f }),
            "czat" => (26f, new[] { 9f, 12f, 15.5f, 20f }),
            "siec" => (24f, new[] { 8f, 11f, 14f, 17f, 20f }),
            "menu" => (4f, new[] { 3f }),
            "bok" => (8f, new[] { 1.0f, 3f, 3.25f, 3.5f, 5.9f, 6.35f }),
            _ => (6f, new[] { 1f })
        };
        switch (n)
        {
            case "ulica": case "osiedle": g.Teleport(0); break;
            case "trik": g.Teleport(0); foreach (var p in Object.FindObjectsByType<Jezdziec>()) if (!p.modelRoweru) p.gameObject.SetActive(false); break;       // bez przechodniów na drodze
            case "trawnik": break;
            case "bowl": g.Postaw(P(24.5f, 103), 60); break;
            case "polrura": g.Postaw(P(-56, 95), 90); break;
            case "pump": g.Postaw(P(-82.5f, 150), 180); break;
            case "hopy": g.Postaw(P(-48, 137), 0); break;
            case "schody": g.Postaw(P(12.5f, 83.5f), 0); break;
            case "wyzwanie": case "swiadek": case "trawnik2": case "petarda": case "balkony": case "chodniki": case "kapsle": case "ludzie": case "golebie": case "potracenie": case "karetka": case "policjant": case "policja": case "szkody": g.Teleport(0); break;
            case "ucieczka": case "baza": case "krzaki": case "podziemie": case "plecak": case "lampy": case "cmentarz": case "prowadz": case "plac": case "przeszkody": g.Teleport(1); break;
            case "ruchy": g.Postaw(g.starty[0], g.katy[0]); break;
            case "woda": g.Teleport(9); break;
            case "rynek": g.Teleport(8); break;
            case "molo": g.Teleport(9); break;
            case "drganie": g.Teleport(3); Camera.onPreCull += k => { if (k == Camera.main) MierzKadr(k); }; break;
            case "plot": g.Postaw(new Vector3(165, Otoczenie.Dane.Teren(165, 116) + .5f, 116), 0); break;
            case "noga": case "patrz": g.Teleport(7); break;
            case "wieza": case "salto": case "trzymaj": g.Teleport(5); break;
            case "quarter": g.Postaw(P(-19.4f, 97), 0); break;
            case "gora": g.Teleport(6); break;
            case "auto": ruch = Object.FindObjectsByType<Ruch>(); var au = ruch[0]; g.Postaw(au.Punkt(au.S + 60), 90); break;
            case "siec": g.Teleport(4); g.siec.Dolacz(Arg("-nick", "Test"), Arg("-pokoj", "test-lokalny"), Arg("-haslo", "")); break;
            case "mysz": g.Teleport(Arg("-boisko", "") != "" ? 7 : 0); break;
            case "jazda": g.Teleport(7); break;
            case "postoj": break;
            case "kamera": g.Teleport(7); break;
            case "drzewo": case "patrol": case "klatka": g.Teleport(0); break;
            case "czat": g.Teleport(4); SprawdzFiltr(); break;
            case "pokoje": SprawdzSzyfr(); g.OtworzMenu(true); g.WybierzPokoj("blok17"); g.siec.Nasluchuj(true); break;
            case "menu": g.OtworzMenu(true); break;
            case "bok": g.Postaw(P(-10, 90), 0); break;
            case "skret": g.Postaw(P(-10, 90), 0); break;
            case "upadek": g.Postaw(P(-12, 122), 270); break;
        }
        if (int.TryParse(Arg("-pojazd", ""), out int typ)) g.UstawPojazd((Typ)typ);
        r.Upadek += v => { upadki++; ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/upadek{upadki}.png"); Debug.Log($"[TEST {nazwa}] t={t:0.00} UPADEK v={v.magnitude:0.0} rot={r.transform.eulerAngles} N={r.NormalnaPodloza} poz={r.transform.position}"); };
        if (Arg("-siec", "") != "") { g.siec.Dolacz(Arg("-nick", "Test"), Arg("-siec", ""), Arg("-haslo", "")); }
        r.WykonanoTrik += k => Debug.Log($"[TEST {nazwa}] t={t:0.00} TRIK {r.Dane.triki[k - 1]}");
        g.boiska.Trafienie += (o, p, _) => Debug.Log($"[TEST {nazwa}] t={t:0.00} TRAFIENIE {o}");
        r.Wyladowal += c => { if (c > .3f) loty++; Debug.Log($"[TEST {nazwa}] t={t:0.00} LADOWANIE lot={c:0.00} {g.OstatniLot}"); };
    }

    /// <summary>Punkt w układzie skateparku przeniesiony na mapę osiedla.</summary>
    Vector3 P(float x, float z) => g.przesuniecie + new Vector3(x, 0.3f, z);
    float Z => r.transform.position.z - g.przesuniecie.z;

    // Kamera nad nową częścią skateparku: x, wysokość, z, obrót, pochylenie
    static readonly float[][] WidokiParku = { new[] { 0f, 45, 60, 0, 32 }, new[] { 23f, 4, 100, 60, 18 }, new[] { 33f, .5f, 107, 60, 6 }, new[] { 38f, 11, 88, 0, 42 }, new[] { 4f, 3, 86, 50, 8 },
        new[] { -56f, 2.5f, 82, 0, 6 }, new[] { -56f, 7, 112, 322, 20 }, new[] { -45f, 3, 137, -10, 6 }, new[] { 70f, 30, 200, 218, 22 } };
    float dno, szczyt;

    /// <summary>Jazda po pumptracku: celuje w punkt toru kilka metrów dalej.</summary>
    void Tor(ref Polecenia w)
    {
        Vector3 p = r.transform.position - g.przesuniecie; float x = -p.x - 74, y = -p.z + 136; const float L = 15, R = 8.5f;     // układ modelu, środek toru w zerze
        float s = Mathf.Abs(y) <= L ? (x > 0 ? y + L : 3 * L + Mathf.PI * R - y) : y > 0 ? 2 * L + Mathf.Atan2(y - L, x) * R : 4 * L + Mathf.PI * R + (Mathf.Atan2(y + L, x) + Mathf.PI) * R;
        float o = 4 * L + 2 * Mathf.PI * R; s = Mathf.Repeat(s + 3.5f, o); Vector2 c;
        if (s < 2 * L) c = new Vector2(R, s - L); else if (s < 2 * L + Mathf.PI * R) { float a = (s - 2 * L) / R; c = new Vector2(R * Mathf.Cos(a), L + R * Mathf.Sin(a)); }
        else if (s < 4 * L + Mathf.PI * R) c = new Vector2(-R, L - (s - 2 * L - Mathf.PI * R)); else { float a = Mathf.PI + (s - 4 * L - Mathf.PI * R) / R; c = new Vector2(R * Mathf.Cos(a), -L + R * Mathf.Sin(a)); }
        Vector3 cel = r.transform.InverseTransformPoint(g.przesuniecie + new Vector3(-c.x - 74, p.y, -c.y + 136)); w.skret = Mathf.Clamp(Mathf.Atan2(cel.x, cel.z) * 2.2f, -1, 1); w.gaz = r.Predkosc < 5.5f ? 1 : 0;
        przejechane += r.Predkosc * Time.deltaTime; if (Mathf.Abs(Mathf.Sqrt(x * x + Mathf.Pow(Mathf.Max(0, Mathf.Abs(y) - L), 2)) - R) > 2.2f) pozaTorem += Time.deltaTime;
    }
    float przejechane, pozaTorem;

    /// <summary>Robot jedzie przez bramki wyzwania z opcji -trasa; sprawdza, czy trasa jest przejezdna.</summary>
    void Wyzwanie(ref Polecenia w)
    {
        int nr = int.Parse(Arg("-trasa", "0"));
        if (etap == 0 && t > .6f) { etap = 1; var (p, kat) = g.wyzwania.Start(nr); g.Postaw(p, kat); }
        if (etap == 0) return;
        if (etap == 1 && g.wyzwania.Trwa >= 0) etap = 2; if (etap == 2 && g.wyzwania.Trwa < 0) { etap = 3; Debug.Log($"[TEST wyzwanie] META koniec t={t:0.0}"); }
        if (etap == 3) { w.hamulec = r.Predkosc > .5f ? 1 : 0; return; }
        Vector3 cel = etap == 2 ? g.wyzwania.Cel : r.transform.position + r.transform.forward * 9, d = r.transform.InverseTransformPoint(cel); float kat2 = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        // Po zderzeniu cofnij i spróbuj inaczej
        if (r.Predkosc < .5f) stoi += Time.deltaTime; else if (r.Predkosc > 2) stoi = 0; if (stoi > 1.6f) { w.hamulec = 1; w.skret = -Mathf.Sign(kat2); if (stoi > 3) { stoi = -1; Debug.Log($"[TEST wyzwanie] cofam przy {r.transform.position} bramka {g.wyzwania.Bramka}"); } return; }
        w.skret = Mathf.Clamp(kat2 / 28, -1, 1); w.gaz = r.Predkosc < (Mathf.Abs(kat2) > 30 ? 3.2f : 6.8f) ? 1 : 0; w.hamulec = r.Predkosc > (Mathf.Abs(kat2) > 30 ? 4 : 8) ? .7f : 0;
    }
    float stoi;

    /// <summary>Szuka odcinków chodników zastawionych ławką, słupkiem albo płotem. Wynik czyta Narzedzia/zycie.py.</summary>
    float[][] balkony; int nrBalkonu = -1, przeszlo, sprawdzone; float odBalkonu;
    /// <summary>Gracz biegnie w 24 balkony na parterze, prosto i pod kątem. Nie może dojść do ściany.</summary>
    void Balkony()
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        if (balkony == null)
        {
            if (etap > 0) return; etap = 1; balkony = System.IO.File.ReadAllLines(folder + "/../balkony.csv").Select(x => x.Split(',').Select(v => float.Parse(v, ci)).ToArray()).ToArray();
            // Wszystkie balkony naraz: promień na wysokości pasa, z przodu i z obu boków
            int dziury = 0; foreach (var b in balkony) { var s = new Vector3(b[0], b[1], b[2]); var n = new Vector3(b[3], 0, b[4]); var bok = Vector3.Cross(Vector3.up, n); if (!Physics.Raycast(s + n * 2, -n, 1, DaneZycia.Podloze) || !Physics.Raycast(s + n * .6f + bok * 2.5f, -bok, 2, DaneZycia.Podloze) || !Physics.Raycast(s + n * .6f - bok * 2.5f, bok, 2, DaneZycia.Podloze)) dziury++; }
            Debug.Log($"[TEST balkony] META balkonów {balkony.Length} bez kolizji {dziury}"); g.Zejdz();
        }
        float te = t - czasEtapu; var p = g.pieszy; int ile = Mathf.Min(24, balkony.Length);
        if (nrBalkonu < 0 || te > 1.4f)
        {
            if (nrBalkonu >= 0 && odBalkonu < 1.1f) { przeszlo++; Debug.Log($"[TEST balkony] PRZESZEDŁ {nrBalkonu} do ściany {odBalkonu:0.00}"); }
            if (++nrBalkonu >= ile) { Debug.Log($"[TEST balkony] META biegów {ile} przeszło {przeszlo}"); Koniec(); return; }
            var b = balkony[nrBalkonu * balkony.Length / ile]; var n = new Vector3(b[3], 0, b[4]); var bok = Vector3.Cross(Vector3.up, n) * (nrBalkonu % 3 - 1) * 1.2f; var s = new Vector3(b[0], 0, b[2]) + n * 3.2f + bok;
            p.Przenies(DaneZycia.NaZiemi(s) + Vector3.up * .1f, Quaternion.LookRotation(-n - bok * .25f).eulerAngles.y); czasEtapu = t; odBalkonu = 9; return;
        }
        var bb = balkony[nrBalkonu * balkony.Length / ile]; var d = p.transform.position - new Vector3(bb[0], 0, bb[2]); float wBok = Mathf.Abs(d.x * bb[4] - d.z * bb[3]); if (wBok < 1.2f) odBalkonu = Mathf.Min(odBalkonu, d.x * bb[3] + d.z * bb[4]);
        p.we = new PoleceniaPieszego { ruch = 1, bieg = true }; if (te > 1.2f && te < 1.25f && nrBalkonu < 3) Zdjecie("b" + nrBalkonu);
    }

    global::Policja.Stan stanPoprz; float chwilaZdjecia;
    /// <summary>Pełny przebieg: kamień w człowieka, telefon świadka, dojazd patrolu, obalenie, kara i zwolnienie.</summary>
    void Swiadek()
    {
        var p = g.policja; if (t > 1 && etap == 0) { etap = 1; if (Arg("-pieszo", "") != "") g.Zejdz(); var c = g.przechodnie.Ludzie.Where(x => x.gameObject.activeSelf).OrderBy(x => (x.transform.position - r.transform.position).sqrMagnitude).First().transform; g.pieszy.kamienie.Rzuc(c.position - c.forward * 4 + Vector3.up * 1.2f, c.forward * 18 + Vector3.up, true); }
        if (p.Teraz != stanPoprz) { Debug.Log($"[TEST swiadek] META {stanPoprz} > {p.Teraz} t={t:0.0}"); stanPoprz = p.Teraz; czasEtapu = t; chwilaZdjecia = 0; if (p.Teraz == global::Policja.Stan.Spokoj) { Koniec(); return; } }
        if (p.Swiadek) { var s = p.Swiadek.transform; Kadr(s.position + Vector3.up * 1.2f, s.forward * 2 + s.right * 1.2f + Vector3.up * .2f); }
        else if (p.Teraz == global::Policja.Stan.Zatrzymanie) Kadr(p.Gracz + Vector3.up * .5f, new Vector3(2.6f, 1.5f, 2.6f)); else g.kamera.enabled = true;
        if (t - czasEtapu > chwilaZdjecia) { Zdjecie($"{p.Teraz}_{chwilaZdjecia:0}"); chwilaZdjecia += p.Teraz == global::Policja.Stan.Zatrzymanie ? 1 : 3; }
    }

    /// <summary>Wejście w kupę i przejazd przez kretowisko.</summary>
    void Trawnik2(ref Polecenia w)
    {
        var n = g.niespodzianki; if (t > .5f && etap == 0) { etap = 1; kadrPet = n.Najblizsza(r.transform.position, false); g.Zejdz(); g.pieszy.Przenies(kadrPet - Vector3.forward * 1.6f + Vector3.up * .05f, 0); }
        if (t > 4 && etap == 1) { etap = 2; Debug.Log($"[TEST trawnik2] META wdepnięte={n.Wdepniete}"); g.pieszy.Wsiadz(); kadrPet = n.Najblizsza(r.transform.position, true); g.Postaw(kadrPet - Vector3.forward * 6 + Vector3.up * .3f, 0); r.Cialo.linearVelocity = Vector3.forward * 6; }
        if (etap == 1) g.pieszy.we = new PoleceniaPieszego { ruch = t > 2 && t < 3.2f ? 1 : 0 }; else w.gaz = 1; Kadr(kadrPet + Vector3.up * .15f, etap == 1 ? new Vector3(1.3f, .7f, .5f) : new Vector3(3, 1, 1)); if (etap == 2) najwyzej = Mathf.Max(najwyzej, r.Cialo.linearVelocity.y); if (t > 8.7f && etap == 2) { etap = 3; Debug.Log($"[TEST trawnik2] META podskok={najwyzej:0.0}"); }
    }
    float najwyzej;

    int wybuchow; float czasWybuchu = 99; Vector3 kadrPet, odPet;
    /// <summary>Rzut petardą z ręki, petarda pod nogami człowieka, przy aucie i przy piłce, na końcu zrzut z roweru.</summary>
    void Petarda()
    {
        var pet = g.pieszy.petardy; var l = g.przechodnie; int faza = t < 1 ? 0 : t < 6 ? 1 : t < 10 ? 2 : t < 14 ? 3 : 4; var p = g.pieszy.transform;
        if (faza > etap)
        {
            etap = faza;
            if (faza == 1) g.Zejdz();
            else if (faza == 2) { var c = l.Ludzie.Where(x => x.gameObject.activeSelf && x.lezy <= 0).OrderBy(x => (x.transform.position - p.position).sqrMagnitude).First(); c.postoj = 2; kadrPet = c.transform.position + Vector3.up * .8f; odPet = c.transform.right * 5 + Vector3.up * .8f; pet.Upusc(c.transform.position + c.transform.forward * .9f + Vector3.up * .2f, Vector3.zero, .9f); }
            else if (faza == 3)
            {
                var d = Otoczenie.Dane.parking; int n = Enumerable.Range(0, d.Length / 8).OrderBy(i => (new Vector3(d[8 * i], d[8 * i + 1], d[8 * i + 2]) - g.starty[0]).sqrMagnitude).First(); var c = new Vector3(d[8 * n], d[8 * n + 1], d[8 * n + 2]); var q = Quaternion.Euler(0, d[8 * n + 3], 0);
                kadrPet = c + q * Vector3.forward * 3 + Vector3.up * .6f; odPet = q * new Vector3(3, 1, 4); pet.Upusc(c + q * Vector3.forward * 2.7f + Vector3.up * .2f, Vector3.zero, .9f); var b = g.pieszy.boiska.Pilki.First(); b.Pusc(Vector3.zero); b.Cialo.position = b.transform.position = c + q * Vector3.forward * 3.4f + Vector3.up * .15f; pilka = b;
            }
            else { Debug.Log($"[TEST petarda] META piłka v={pilka.Cialo.linearVelocity.magnitude:0.0} odleciała={(pilka.transform.position - kadrPet).magnitude:0.0}"); g.policja.enabled = false; g.pieszy.Wsiadz(); g.kamera.enabled = true; g.Teleport(0); }
        }
        if (faza == 1) { g.pieszy.we = new PoleceniaPieszego { petarda = t > 1.5f && t < 2.3f }; }
        if (faza == 2 || faza == 3) Kadr(kadrPet, odPet);
        if (faza == 4) { r.we = new Polecenia { gaz = 1 }; if (t > 15 && t < 15.1f) pet.Upusc(r.transform.position - r.transform.forward * .9f + Vector3.up * .5f, r.PredkoscLiniowa * .25f); }
        if (pet.Wybuchy > wybuchow) { wybuchow = pet.Wybuchy; czasWybuchu = t; klatkaWybuchu = 0; Debug.Log($"[TEST petarda] META wybuch {wybuchow} t={t:0.0} leży={l.Ludzie.Count(x => x.lezy > 0)} ucieka={l.Ludzie.Count(x => x.strach > 0)} powod='{g.policja.Powod}'"); }
        float[] chwile = { .03f, .12f, .4f, 1.1f }; if (klatkaWybuchu < 4 && t - czasWybuchu > chwile[klatkaWybuchu]) Zdjecie($"w{wybuchow}_{klatkaWybuchu++}");
    }
    int klatkaWybuchu = 9;

    void Chodniki()
    {
        if (t < 1 || etap > 0) return; etap = 1; var zle = new System.Collections.Generic.List<string>(); var ci = System.Globalization.CultureInfo.InvariantCulture; var wiersze = System.IO.File.ReadAllLines(folder + "/../odcinki.csv");
        foreach (string wiersz in wiersze)
        {
            float[] o = wiersz.Split(',').Select(x => float.Parse(x, ci)).ToArray(); Vector3 a = DaneZycia.NaZiemi(new Vector3(o[0], 0, o[1])) + Vector3.up * .85f, b = DaneZycia.NaZiemi(new Vector3(o[2], 0, o[3])) + Vector3.up * .85f; Vector3 k = b - a;
            bool stoi = Physics.CheckSphere(a, .5f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) || Physics.CheckSphere(b, .5f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);
            if (stoi || Physics.SphereCast(a, .5f, k.normalized, out _, k.magnitude, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) zle.Add(wiersz);
        }
        // Ulice dla radiowozu: szerszy pojazd, więc osobny pomiar
        var auto = System.IO.File.ReadAllLines(folder + "/../odcinki_auto.csv"); int dlaAuta = 0;
        foreach (string wiersz in auto)
        {
            float[] o = wiersz.Split(',').Select(x => float.Parse(x, ci)).ToArray(); Vector3 a = DaneZycia.NaZiemi(new Vector3(o[0], 0, o[1])) + Vector3.up * 1.3f, b = DaneZycia.NaZiemi(new Vector3(o[2], 0, o[3])) + Vector3.up * 1.3f; Vector3 k = b - a;
            if (Physics.CheckSphere(a, .95f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) || Physics.CheckSphere(b, .95f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) || Physics.SphereCast(a, .95f, k.normalized, out _, k.magnitude, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) { zle.Add("auto," + wiersz); dlaAuta++; }
        }
        Debug.Log($"[TEST chodniki] META dla auta zastawionych {dlaAuta} z {auto.Length}"); System.IO.File.WriteAllText(folder + "/zastawione.csv", string.Join("\n", zle)); Debug.Log($"[TEST chodniki] META zastawionych {zle.Count} z {wiersze.Length}");
    }

    /// <summary>Przenosi rower do każdego kapsla po kolei: wszystkie muszą dać się zebrać.</summary>
    void SprawdzKapsle()
    {
        var k = g.kapsle; if (t < 1 + etap * .9f || etap > k.Wszystkie) return;
        if (etap > 0 && k.Zebrane != etap) Debug.Log($"[TEST kapsle] Exception: kapsel {etap - 1} w {k.Miejsce(etap - 1)} nie zebrany, rower {r.transform.position}");
        if (etap < k.Wszystkie) g.Postaw(k.Miejsce(etap) + Vector3.down * .5f, 0); else Debug.Log($"[TEST kapsle] META zebrane {k.Zebrane} z {k.Wszystkie}"); etap++;
    }

    /// <summary>Jazda aleją między ludźmi, z kamerą przy najbliższym przechodniu.</summary>
    void Ludzie(ref Polecenia w)
    {
        w.gaz = t > 9 && t < 15 ? .8f : 0; var l = Object.FindAnyObjectByType<Przechodnie>(); if (t > koniec - .1f && etap == 0) { etap = 1; Debug.Log($"[TEST ludzie] META widocznych {l.Ludzie.Count(x => x.gameObject.activeSelf)} z {l.Ludzie.Count}, uskokow {l.Uskoki}, najszybszy ruch kosci {szarpMax:0}"); }
        if (t > 9 && t < 15) { g.kamera.enabled = true; return; }
        var p = l.Ludzie.Where(x => x.gameObject.activeSelf).OrderBy(x => (x.transform.position - r.transform.position).sqrMagnitude).Skip((int)(t / 1.9f) % 4).FirstOrDefault(); if (!p) return;
        g.kamera.enabled = false; var kam = Camera.main.transform; Vector3 c = p.transform.position + Vector3.up * .95f, od = p.transform.rotation * new Vector3(1.5f, .25f, 2.3f); kam.SetPositionAndRotation(c + od, Quaternion.LookRotation(-od));
    }

    void StadoGolebi(ref Polecenia w)
    {
        var s = Object.FindAnyObjectByType<Golebie>(); if (t > .3f && etap == 0) { etap = 1; g.Postaw(s.Srodek(0) + new Vector3(-9, .3f, 0), 90); }
        if (etap == 0) return; w.gaz = t > 1.1f && t < 3 ? 1 : 0; w.sprint = true; w.hamulec = t > 3.2f ? 1 : 0;
        g.kamera.enabled = false; var kam = Camera.main.transform; kam.position = s.Srodek(0) + new Vector3(1.5f, .9f, -4.2f); kam.LookAt(s.Srodek(0) + Vector3.up * (t < 1.8f ? .1f : 1)); if (t > 11.8f && etap == 1) { etap = 2; Debug.Log($"[TEST golebie] META zerwanych stad {s.Zerwane}"); }
    }

    /// <summary>Pokaz ruchów postaci: postój, jazda, sprint, zakręty, a potem stanie, chód, bieg i skok.</summary>
    void Ruchy(ref Polecenia w)
    {
        w.gaz = t > 2.7f && t < 8.8f ? 1 : 0; w.sprint = t > 5 && t < 7; w.skret = t > 7.2f && t < 8 ? .3f : t > 8 && t < 8.8f ? -.3f : 0; w.hamulec = t > 10.5f && t < 13 ? 1 : 0;
        if (t > 13.4f && etap == 0) { etap = 1; g.Zejdz(); }
        if (etap > 0) g.pieszy.we = new PoleceniaPieszego { ruch = t > 16.5f && t < 24.3f ? 1 : 0, bieg = t > 19.5f, obrot = t > 21.5f && t < 22.5f ? .6f : 0, skok = t > 23.2f && t < 23.4f };
    }

    readonly System.Collections.Generic.Dictionary<string, Quaternion> poprzKosci = new System.Collections.Generic.Dictionary<string, Quaternion>(); float szarpMax; string szarpGdzie = ""; Transform[] sledzone;
    /// <summary>Szuka skoków animacji: największa zmiana zgięcia kości w jednej klatce, w stopniach na sekundę.</summary>
    void Szarpniecia()
    {
        sledzone ??= r.GetComponent<Jezdziec>().Postac.GetComponentsInChildren<Transform>().Where(x => x.name.StartsWith("Pod") || x.name.StartsWith("Przed") || x.name is "Klatka" or "Glowa" or "Miednica").ToArray();
        if (r.Rozbity) poprzKosci.Clear();
        foreach (var k in sledzone)
        {
            if (poprzKosci.TryGetValue(k.name, out var q) && t > 1.5f && !r.Rozbity && Mathf.Abs(t - 13.6f) > .4f) { float s = Quaternion.Angle(q, k.localRotation) / Mathf.Max(.004f, Time.deltaTime); if (s > 1800) Debug.Log($"[TEST ruchy] SZARPNIECIE {k.name} {s:0} st./s dt={Time.deltaTime * 1000:0} ms t={t:0.00} v={r.Predkosc:0.0} ziemia={r.NaZiemi}"); if (s > szarpMax) { szarpMax = s; szarpGdzie = $"{k.name} w t={t:0.00}"; } }
            poprzKosci[k.name] = k.localRotation;
        }
    }

    public static string Opcja(string n, string d) => Arg(n, d);
    /// <summary>Opcje z wiersza poleceń, a w przeglądarce z adresu: ?arg=-test,klatka. Tylko na własnym komputerze, nie na stronie gry.</summary>
    static string[] Argumenty => argumenty ??= Application.platform != RuntimePlatform.WebGLPlayer ? System.Environment.GetCommandLineArgs() : Application.absoluteURL is var u && u.StartsWith("http://localhost:") && u.IndexOf("arg=") is var i && i > 0 ? u.Substring(i + 4).Split('&', '#')[0].Split(',') : new string[0];
    static string[] argumenty;
    /// <summary>Miejsca do obejrzenia z bliska: -punkty x:y;x:y w układzie mapy.</summary>
    static string[] Punkty => Arg("-punkty", "0:0").Split(';');
    static string Arg(string n, string inaczej) { string[] a = Argumenty; int i = System.Array.IndexOf(a, n); return i < 0 || i + 1 >= a.Length ? inaczej : a[i + 1]; }

    // Miejsca do zdjęć: x, wysokość nad terenem, z, obrót, nachylenie
    // Stare Miasto: kamera x, wysokość nad ziemią, y i cel x, wysokość, y w układzie mapy z Blendera
    static readonly float[][] WidokiMiasta =
    {
        new[] { -165f, 2, -912, -222, 8, -878 }, new[] { -215f, 24, -885, -120, 0, -950 }, new[] { -236f, 2, -912, -285, 9, -934 }, new[] { 196f, 2, -1000, 184, 5, -1080 }, new[] { 165f, 3, -1190, 222, 16, -1262 },
        new[] { 290f, 26, -1200, 224, 14, -1262 }, new[] { 110f, 6, -1215, 155, 8, -1240 }, new[] { -30f, 40, -1330, -20, 4, -1200 }, new[] { 120f, 12, -1440, -80, 3, -1400 }, new[] { -60f, 60, -1480, 100, 0, -1150 },
        new[] { -100f, 2, -760, -150, 4, -860 }, new[] { 260f, 2, -560, 280, 4, -480 }, new[] { 212f, 2, -905, 300, 4, -935 }, new[] { -40f, 50, -640, 60, 0, -760 }, new[] { -300f, 3, -1180, -60, 0, -1290 },
        // Droga do katedry: Tumska, plac Narutowicza, Mostowa i Kościuszki
        new[] { 158f, 2, -1060, 145, 3, -1120 }, new[] { 145f, 2, -1115, 175, 3, -1180 }, new[] { 160f, 2, -1125, 235, 3, -1120 }, new[] { 163f, 2, -1160, 260, 2, -1240 }, new[] { 215f, 2, -1085, 330, 3, -1125 },
        new[] { 205f, 8, -1190, 240, 3, -1130 }, new[] { -175f, 3, -1040, -215, 2, -1020 }, new[] { 300f, 3, -1110, 350, 3, -1180 }, new[] { -205f, 2, -1060, -225, 0, -1030 }
    };
    static readonly float[][] Widoki =
    {
        new[] { 300f, 330, 420, 180, 48 }, new[] { 204f, 45, 60, 0, 22 }, new[] { 342f, 14, 120, 180, 15 }, new[] { 42f, 25, 250, 180, 12 },
        new[] { 60f, 2, 187, 90, -4 }, new[] { 250f, 60, 250, 90, 25 }, new[] { 100f, 70, -100, 225, 25 }, new[] { 430f, 12, -60, 200, 8 }, new[] { 326f, 55, 270, 0, 25 }
    };

    public static Test ZArgumentow(Gra g)
    {
        string[] a = Argumenty;
        int i = System.Array.IndexOf(a, "-test"), j = System.Array.IndexOf(a, "-zrzuty");
        return i < 0 ? null : new Test(g, a[i + 1], j < 0 ? "." : a[j + 1]);
    }

    public Polecenia Krok()
    {
        t += Time.deltaTime; logCzas += Time.deltaTime;
        vMax = Mathf.Max(vMax, r.Predkosc);
        if (logCzas > 0.5f)
        {
            logCzas = 0;
            Debug.Log($"[TEST {nazwa}] t={t:0.0} v={r.Predkosc:0.0} poz={r.transform.position} rot={r.transform.eulerAngles} N={r.kola[0].nacisk:0}/{r.kola[1].nacisk:0} ug={r.kola[0].ugiecie:0.000}/{r.kola[1].ugiecie:0.000} ziemia={r.NaZiemi}");
        }
        if (nrZrzutu < zrzuty.Length && t > zrzuty[nrZrzutu]) ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"g_{nazwa}_{nrZrzutu++}.png"));
        if (nazwa == "widoki")
        {
            g.kamera.enabled = false; var w0 = Widoki[Mathf.Min(Widoki.Length - 1, (int)(t / 1.5f))]; var kam = Camera.main.transform; kam.GetComponent<Camera>().fieldOfView = 60;
            kam.SetPositionAndRotation(new Vector3(w0[0], Otoczenie.Dane.Teren(w0[0], w0[2]) + w0[1], w0[2]), Quaternion.Euler(w0[4], w0[3], 0));
        }
        if (nazwa == "punkty")
        {
            g.kamera.enabled = false; var q = Punkty[Mathf.Min(Punkty.Length - 1, (int)(t / 1.2f))].Split(':').Select(float.Parse).ToArray(); var c = new Vector3(-q[0], Otoczenie.Dane.Teren(-q[0], -q[1]) + .4f, -q[1]);
            var kam = Camera.main.transform; kam.GetComponent<Camera>().fieldOfView = 60; kam.SetPositionAndRotation(c + new Vector3(4, 4.5f, 4), Quaternion.LookRotation(new Vector3(-4, -4.5f, -4)));
        }
        if (nazwa == "miasto")
        {
            g.kamera.enabled = false; var w2 = WidokiMiasta[Mathf.Min(WidokiMiasta.Length - 1, (int)(t / 1.5f))]; var kam = Camera.main.transform; kam.GetComponent<Camera>().fieldOfView = 60; var d = Otoczenie.Dane;
            Vector3 skad = new Vector3(-w2[0], d.Teren(-w2[0], -w2[2]) + w2[1], -w2[2]), cel = new Vector3(-w2[3], d.Teren(-w2[3], -w2[5]) + w2[4], -w2[5]); kam.SetPositionAndRotation(skad, Quaternion.LookRotation(cel - skad));
        }
        if (nazwa == "auta") PokazAuta();
        if (nazwa == "park")
        {
            g.kamera.enabled = false; var w1 = WidokiParku[Mathf.Min(WidokiParku.Length - 1, (int)(t / 1.2f))]; var kam = Camera.main.transform; kam.GetComponent<Camera>().fieldOfView = 60;
            kam.SetPositionAndRotation(g.przesuniecie + new Vector3(w1[0], w1[1], w1[2]), Quaternion.Euler(w1[4], w1[3], 0));
        }
        if (t > 1) { float y = r.transform.position.y - g.przesuniecie.y; dno = Mathf.Min(dno, y); szczyt = Mathf.Max(szczyt, y); }
        if (nazwa == "patrz")
        {
            // Świadek w grze wspólnej: ogląda innego gracza i porównuje położenie piłki
            foreach (var z in g.siec.Gracze)
            {
                Vector3 c = z.Miejsce; g.kamera.enabled = false; var kam = Camera.main.transform; kam.position = c + new Vector3(2.6f, .5f, 2.2f); kam.LookAt(c - Vector3.up * .6f);
                if (t - logSieci > .5f) { logSieci = t; Debug.Log($"[TEST patrz] t={t:0.0} WIDZE pieszo={z.Pieszo} akcja={z.chod.akcja} trik={z.Trik} poz={c} pojazd={z.transform.position} pilka={g.boiska.Pilki.First(x => !x.doKosza).transform.position}"); }
            }
        }
        if (nazwa == "bok" || nazwa == "trik")
        {
            // Zdjęcia postawy z bliska: stojąc, w czasie odpychania i w skoku
            g.kamera.enabled = false; var kam = Camera.main.transform; Vector3 c = r.transform.position + Vector3.up * .8f, od = Quaternion.Euler(0, r.transform.eulerAngles.y, 0) * new Vector3(2.4f, .25f, 1.1f);
            kam.SetPositionAndRotation(c + od, Quaternion.LookRotation(-od)); kam.GetComponent<Camera>().fieldOfView = 48;
        }
        if (nazwa == "ruchy")
        {
            g.kamera.enabled = false; var kam = Camera.main.transform; var ja = r.Pieszo ? g.pieszy.transform : r.transform; Vector3 c = ja.position + Vector3.up * .8f, od = Quaternion.Euler(0, ja.eulerAngles.y, 0) * new Vector3(2.2f, .35f, 1.5f);
            kam.SetPositionAndRotation(c + od, Quaternion.LookRotation(-od)); kam.GetComponent<Camera>().fieldOfView = 46; Szarpniecia();
        }
        if (t > koniec) Koniec();

        var w = new Polecenia();
        switch (nazwa)
        {
            case "ulica":
                w.gaz = t < 6.5f ? 1 : 0; w.hamulec = t > 7.2f ? 1 : 0; w.skok = t > 3.6f && t < 4f; w.manual = t > 5 && t < 6.4f;
                break;
            case "trzymaj": w.gaz = w.pochyl = t < 5.5f ? 1 : 0; g.OdblokujTriki(ref w, w.pochyl, 0); break;
            case "trik": w.gaz = 1; for (int i = 0; i < 6; i++) if (t > 2.5f + 3 * i && t < 2.75f + 3 * i) w.trik = i + 1; break;
            case "plot": Plot(); break;
            case "noga": Noga(); break;
            case "kamien":
                // Kamień leci w szybę jadącego auta: ma zatrąbić, stanąć i po chwili ruszyć
                celAuta ??= Object.FindObjectsByType<Ruch>().OrderBy(x => x.dlugosc).First(); var ca = celAuta.transform;
                if (t > 3 && etap == 0) { etap = 1; g.pieszy.kamienie.Rzuc(ca.position + ca.right * 6 + ca.forward * (vAuta * .4f) + Vector3.up * 1.6f, -ca.right * 15 + Vector3.up * 1.2f, true); }
                if (t - logSieci > .5f) { vAuta = (celAuta.S - sAuta) / (t - logSieci); sAuta = celAuta.S; logSieci = t; Debug.Log($"[TEST kamien] t={t:0.0} AUTO v={vAuta:0.0}"); }
                break;
            case "potracenie": Potracenie(ref w); break;
            case "policja": Policja(ref w); break;
            case "karetka": Karetka(); break;
            case "policjant": Policjant(); break;
            case "ucieczka": Ucieczka(); break;
            case "krzaki": Krzaki(); break;
            case "baza": Baza(); break;
            case "szkody": Szkody(); break;
            case "prowadz": Prowadz(); break;
            case "plac": Plac(); break;
            case "plecak": SprawdzPlecak(); break;
            case "czat": Rozmowa(ref w); break;
            case "mysz": Myszka(ref w); break;
            case "jazda": Zwrotnosc(ref w); break;
            case "postoj": Postoj(); break;
            case "zakrety": Zakrety(ref w); break;
            case "boty": ZBotami(ref w); break;
            case "kamera": KlawiszeIMysz(ref w); break;
            case "drzewo": NaDrzewo(); break;
            case "patrol": Patrol(); break;
            case "klatka": WKlatce(); break;
            case "cmentarz": Cmentarz(); break;
            case "woda": Kapiel(); break;
            case "rynek": case "molo": w.gaz = .7f; w.skret = nazwa == "molo" ? 0 : Mathf.Sin(t * .7f) * .15f; break;
            case "lampy": Lampy(); break;
            case "podziemie": Podziemie(); break;
            case "przeszkody": Przeszkody(); break;
            case "drganie": w.gaz = 1; System.Threading.Thread.Sleep(nrKlatki++ % 3 == 0 ? 32 : 13); break;      // nierówne klatki jak w przeglądarce
            case "trawnik": Trawnik(ref w); break;
            case "ruchy": Ruchy(ref w); break;
            case "wyzwanie": Wyzwanie(ref w); break;
            case "chodniki": Chodniki(); break;
            case "balkony": Balkony(); break;
            case "petarda": Petarda(); break;
            case "swiadek": Swiadek(); break;
            case "trawnik2": Trawnik2(ref w); break;
            case "kapsle": SprawdzKapsle(); break;
            case "ludzie": Ludzie(ref w); break;
            case "golebie": StadoGolebi(ref w); break;
            case "bowl": case "polrura": w.gaz = t > .5f && t < (nazwa == "bowl" ? 9 : 7) ? 1 : 0; break;
            case "pump": Tor(ref w); break;
            case "hopy": w.gaz = t > .5f && r.NaZiemi ? 1 : 0; w.sprint = true; break;
            case "schody": w.gaz = t > .3f && t < 3 ? 1 : 0; break;
            case "auto": if (t > 1) foreach (var a in ruch) { var x = a.Wychylenie; nurk = Mathf.Max(nurk, x.x); przysiad = Mathf.Min(przysiad, x.x); bokiem = Mathf.Max(bokiem, Mathf.Abs(x.y)); } break;
            case "prosto": Prosto(ref w); break;
            case "skret": w.gaz = t < 8 ? 0.6f : 0; w.skret = t < 2 ? 0 : t < 5 ? 1 : -1; break;
            case "osiedle": w.gaz = 1; w.sprint = t > 8; w.skret = Mathf.Sin(t * .9f) * .12f; w.skok = t > 11 && t < 11.4f; break;
            case "siec": w.gaz = t > 3 ? .8f : 0; w.skret = t > 5 ? (Arg("-nick", "") == "A" ? 1 : .8f) : 0; w.skok = Mathf.Repeat(t, 4) < .4f; break;
            case "bok": w.gaz = t > 1.5f && t < 5 ? 1 : 0; w.skok = t > 5.4f && t < 5.8f; break;
            case "wieza": w.gaz = t < 2.0f ? 1 : 0; break;
            case "salto":
                w.gaz = t < 2.2f ? 1 : 0; w.skok = r.NaZiemi && t > 1.8f && Z > 111.6f;
                if (!r.NaZiemi && t > 2) { obrot += Mathf.Abs(r.transform.InverseTransformDirection(r.Cialo.angularVelocity).x) * Mathf.Rad2Deg * Time.deltaTime; if (obrot < 265) w.pochyl = -1; }
                break;
            case "quarter": w.gaz = Z < 124 && t < 6 ? 1 : 0; w.sprint = true; break;
            case "upadek": w.gaz = 1; w.sprint = true; break;
            case "gora": w = Pilot(); break;
        }
        return w;
    }
    // ------------------------------------------------------------ policja, kanały i bazy

    Przechodzien cel; Vector3 bokKamery; float odZdjecia;
    void Kadr(Vector3 c, Vector3 od, float kat = 55) { g.kamera.enabled = false; var k = Camera.main; k.transform.SetPositionAndRotation(c + od, Quaternion.LookRotation(-od)); k.fieldOfView = kat; }
    void CoIle(float s) { if (t - odZdjecia < s) return; odZdjecia = t; ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"c_{nazwa}_{t:00}.png")); }

    /// <summary>Wjeżdża w plecy przechodnia, potem rzuca kamieniem słabo i mocno.</summary>
    void Potracenie(ref Polecenia w)
    {
        int faza = t < 1 ? 0 : t < 5 ? 1 : t < 10 ? 2 : 3; var l = g.przechodnie;
        if (faza > etap)
        {
            etap = faza; cel = l.Ludzie.Where(x => x.gameObject.activeSelf && x.lezy <= 0 && x.strach <= 0 && x != cel).OrderBy(x => (x.transform.position - r.transform.position).sqrMagnitude).First(); var c = cel.transform; bokKamery = c.right * 3.2f + Vector3.up * .5f + c.forward * 1.5f;
            if (faza == 1) { g.Postaw(c.position - c.forward * 6.5f + Vector3.up * .3f, c.eulerAngles.y); r.Cialo.linearVelocity = r.transform.forward * 6; }
            else { float v = faza == 2 ? 9 : 20; g.pieszy.kamienie.Rzuc(c.position - c.forward * 5 + Vector3.up * 1.2f, c.forward * v + Vector3.up * (faza == 2 ? 2.4f : 1.1f), true); }
        }
        if (etap == 1 && cel) cel.ocena = -1;      // ten człowiek nie usłyszy roweru, więc wynik nie zależy od losu
        w.gaz = t < 2 ? 1 : 0; w.hamulec = t > 3 ? 1 : 0; if (cel) Kadr((cel.lezy > 0 ? cel.jez.PozycjaCiala : cel.transform.position + Vector3.up * .9f), bokKamery);
        if (t > koniec - .2f && etap < 9) { etap = 9; Debug.Log($"[TEST {nazwa}] META potracenia={l.Potracenia} trafieni={l.Trafieni} powod={g.policja.Powod} uciekajacy={l.Ludzie.Count(x => x.strach > 0)}"); }
    }

    /// <summary>Dwie osoby zostają ciężko ranne; karetka ma przyjechać, zabrać obie i odjechać.</summary>
    void Karetka()
    {
        var k = g.przechodnie.karetka;
        if (etap == 0 && t > 1.5f) { etap = 1; foreach (var p in g.przechodnie.Ludzie.Where(x => x.gameObject.activeSelf).OrderBy(x => (x.transform.position - r.transform.position).sqrMagnitude).Take(2).ToArray()) { p.lezy = 1; p.jez.Przewroc(p.transform.forward * 3 + Vector3.up); k.Wezwij(p); cel = p; } }
        if (t - logSieci > 2) { logSieci = t; Debug.Log($"[TEST karetka] t={t:0} stan={k.Teraz} auto={(k.auto.gameObject.activeSelf ? (k.auto.transform.position - cel.transform.position).magnitude : -1):0} v={k.auto.Predkosc:0.0}"); }
        var a = k.auto.transform; bool pieszo = k.ludzie[0].gameObject.activeSelf; if (k.auto.gameObject.activeSelf) Kadr(pieszo ? (k.ludzie[0].transform.position + k.ludzie[1].transform.position) / 2 + Vector3.up * .8f : a.position + Vector3.up * 1.1f, pieszo ? k.ludzie[0].transform.rotation * new Vector3(3.4f, 1.5f, 2.2f) : a.rotation * new Vector3(4.2f, 1.6f, 4.6f)); CoIle(pieszo ? 2 : 3);
        if (etap == 1 && k.Zabrani == 2 && k.Teraz == global::Karetka.Stan.Spokoj) { etap = 2; Debug.Log($"[TEST karetka] META zabrani={k.Zabrani} po {t:0} s"); Koniec(); }
    }

    /// <summary>Służba od początku do końca: jazda radiowozem na sygnale i po kolei wszystkie rodzaje wezwań.</summary>
    void Policjant()
    {
        var s = g.sluzba; var p = g.pieszy; float te = t - czasEtapu; var w = new PoleceniaPieszego(); if (t - logSieci > 2) { logSieci = t; Debug.Log($"[TEST policjant] t={t:0} etap={etap} {s.Teraz} cel={(s.Cel - p.transform.position).magnitude:0} postęp={s.Postep:0.0} v={(p.Auto ? p.Auto.Predkosc : p.Predkosc.magnitude):0.0} osoba={s.Osoba?.Co}"); }
        // Staje obok celu na piechotę, a auto zostawia tam, gdzie jest
        void DoCelu(Vector3 c, float ile) { if (p.Auto) p.WysiadzZAuta(true); Vector3 d = p.transform.position - c; d.y = 0; d = d.sqrMagnitude < .1f ? Vector3.right : d.normalized; p.Przenies(DaneZycia.NaZiemi(c + d * ile) + Vector3.up * .05f, Quaternion.LookRotation(-d).eulerAngles.y); }
        void Dalej(string co) { etap++; czasEtapu = t; CoIle(.1f); Debug.Log($"[TEST policjant] META {co} spraw={s.Zalatwione} po {t:0} s"); }
        CoIle(4);
        switch (etap)
        {
            case 0: if (t > 1.5f) { s.Zacznij(); Dalej("start"); } break;
            case 1: if (te > 2) { Debug.Log($"[TEST policjant] META w aucie={(bool)p.Auto}"); s.Syrena(true); Dalej("syrena"); } break;
            case 2: w.auto = new Samochod.Ster { gaz = te < 3 ? 1 : -1 }; if (te > 4.2f) Dalej($"jazda, v={p.Auto.Predkosc:0.0}"); break;
            case 3: if (s.Nowa(Sluzba.Sprawa.Poszukiwany)) Dalej("wezwanie"); break;
            case 4: if (te > 2) { DoCelu(s.Osoba.P, 9); etap = 5; czasEtapu = t; } break;
            case 5: if (s.Osoba.Co == Bot.Zajecie.Czeka) Dalej("poddał się"); else if (te > 1.5f) DoCelu(s.Osoba.P, 1.5f); break;      // dogania uciekającego
            case 6: if (te < .2f) DoCelu(s.Osoba.P, 1.6f); w.uzyj = te > 1.5f; if (s.Teraz == Sluzba.Sprawa.Brak) Dalej("kajdanki"); break;
            case 7: if (te > 2 && s.Nowa(Sluzba.Sprawa.Zaginiony)) Dalej("zaginiony"); break;
            case 8: if (te > 1 && te < 1.2f) DoCelu(s.Osoba.P, 1.8f); w.uzyj = te > 2.5f; if (s.Teraz == Sluzba.Sprawa.Brak) Dalej("odnaleziony"); break;
            case 9: if (te > 1 && s.Nowa(Sluzba.Sprawa.Pirat)) Dalej("pirat"); break;
            case 10: if (te > 1) { if (!p.Auto) { s.auto.Postaw(s.Cel + Vector3.up * 30, Quaternion.identity); p.Przenies(s.auto.transform.position, 0); p.WsiadzDoRadiowozu(s.auto); s.Syrena(true); } s.auto.Cialo.isKinematic = true; s.auto.transform.position = s.Cel + Vector3.up * 7; if (s.Postep >= 1) { s.auto.Cialo.isKinematic = false; Dalej("pirat zjeżdża"); } } break;      // leci nad nim, żeby nie zależeć od ruchu
            case 11: if (te > 3) { DoCelu(s.Cel, 2.4f); etap = 12; czasEtapu = t; } break;
            case 12: w.uzyj = te > 1; if (s.Teraz == Sluzba.Sprawa.Brak) Dalej("mandat"); else if (te > 3) { etap = 11; czasEtapu = t - 2; } break;
            case 13: if (te > 1 && s.Nowa(Sluzba.Sprawa.Wypadek)) Dalej("wypadek"); break;
            case 14: if (te > 1 && te < 1.2f) DoCelu(s.Cel, 4); if (s.Teraz == Sluzba.Sprawa.Brak) { Dalej("zabezpieczony"); s.Zakoncz(); } break;
            case 15: if (te > 1) { Debug.Log($"[TEST policjant] META koniec, spraw={s.Zalatwione} (ma być 4), auto stoi={!s.auto.gameObject.activeSelf}"); etap++; Koniec(); } break;
        }
        p.we = w;
    }

    /// <summary>Po wykroczeniu gracz stoi (albo z opcją -biegnie ucieka pieszo) i czeka na policję, a potem odsiaduje karę.</summary>
    void Policja(ref Polecenia w)
    {
        var p = g.policja; if (t > 1 && etap == 0) { etap = 1; p.Scigaj("próba testowa", r.transform.position); if (Arg("-biegnie", "") != "") g.Zejdz(); }
        if (r.Pieszo) g.pieszy.we = new PoleceniaPieszego { ruch = 1, bieg = true, obrot = Mathf.Sin(t * .7f) * .25f };
        if (etap == 1 && p.Teraz == global::Policja.Stan.Zatrzymanie) { etap = 2; czasEtapu = t; Debug.Log($"[TEST policja] META zlapany t={t:0.0}"); } if (etap == 2 && p.Teraz == global::Policja.Stan.Wiezienie) etap = 3; if (etap == 3 && p.Teraz == global::Policja.Stan.Spokoj) { etap = 4; Debug.Log($"[TEST policja] META wolny t={t:0.0} poz={r.transform.position}"); Koniec(); }
        if (t - logSieci > 1) { logSieci = t; Debug.Log($"[TEST policja] t={t:0} stan={p.Teraz} widzi={p.Widzi} zostalo={p.DoUcieczki:0} auto={(p.radiowoz.transform.position - p.Gracz).magnitude:0.0} v={p.radiowoz.Predkosc:0.0} ludzie={string.Join("/", p.ludzie.Select(x => x.gameObject.activeSelf ? $"{(x.transform.position - p.Gracz).magnitude:0.0}" : "-"))}"); }
        if (p.radiowoz.gameObject.activeSelf && Arg("-zbliska", "") != "") { var a = p.radiowoz.transform; if (p.ludzie[0].gameObject.activeSelf && t % 4 > 2) a = p.ludzie[0].transform; Kadr(a.position + Vector3.up * .9f, a.rotation * (a == p.radiowoz.transform ? new Vector3(3.6f, 1.3f, 3.8f) : new Vector3(1.4f, .5f, 2.4f))); CoIle(1); } else { g.kamera.enabled = true; CoIle(4); }
    }

    /// <summary>Zejście do studzienki w czasie pościgu, przejście kanałem i wyjście sąsiednią.</summary>
    void Ucieczka()
    {
        var p = g.pieszy; var k = g.kanaly; var w = new PoleceniaPieszego(); float te = t - czasEtapu; int nr = int.Parse(Arg("-wlaz", "0")), dokad = int.Parse(Arg("-dokad", k.Sasiedzi(nr).First().ToString())); CoIle(etap == 2 || etap == 5 ? .35f : 3);
        switch (etap)
        {
            case 0: if (t > .6f) { g.Postaw(k.Gora(nr) + new Vector3(3, .3f, 0), 0); Etap(1, "przy studzience"); } break;
            case 1: if (te > .6f) { if (!r.Pieszo) { g.Zejdz(); g.policja.Scigaj("próba testowa", p.transform.position); } if (Idz(k.Gora(nr), .9f, ref w) && (Arg("-czekaj", "") == "" || g.policja.Widzi && g.policja.DoPolicjanta < 22)) { w.uzyj = true; Etap(2, "schodzi: " + p.Podpowiedz); } } break;
            case 2: if (!k.Trwa && te > .5f) Etap(3, $"na dole={Kanaly.Wewnatrz}"); break;
            case 3:
                if (Arg("-czekaj", "") != "") { if (k.Hale.Any(h => (h - p.transform.position).magnitude < 3)) { if (te > 45 || g.policja.Trzyma) { Debug.Log($"[TEST ucieczka] META czekał pod ziemią, stan={g.policja.Teraz} policjanci pod ziemią={g.policja.ludzie.Count(x => x.PodZiemia)}"); etap = 7; Koniec(); } break; } }
                if (IdzTunelem(k.Drabina(dokad), ref w)) Etap(4, "druga komora"); break;
            case 4: if (Idz(k.Drabina(dokad), .8f, ref w)) { w.uzyj = true; Etap(5, "wychodzi: " + p.Podpowiedz); } break;
            case 5: if (!k.Trwa && te > .5f) Etap(6, $"na gorze={!Kanaly.Wewnatrz} od studzienki {(p.transform.position - k.Gora(dokad)).magnitude:0.0} stan={g.policja.Teraz}"); break;
            case 6: if (g.policja.Teraz == global::Policja.Stan.Spokoj) { Debug.Log($"[TEST ucieczka] META uciekl t={t:0.0}"); etap = 7; Koniec(); } break;
        }
        p.we = w;
    }

    readonly List<Vector2> droga = new List<Vector2>(); float policzTrase;

    /// <summary>Idzie krętym tunelem do celu po punktach sieci kanałów.</summary>
    bool IdzTunelem(Vector3 cel, ref PoleceniaPieszego w)
    {
        var siec = g.kanaly.Siec; Vector3 p = g.pieszy.transform.position; if ((p - cel).magnitude < 3.2f) return true;
        if (droga.Count == 0 || (policzTrase -= Time.deltaTime) <= 0) { policzTrase = 1; siec.Trasa(siec.Najblizszy(p), siec.Najblizszy(cel), droga); }
        var q = Nawigacja.Plasko(p); int naj = 0; for (int i = 1; i < droga.Count; i++) if ((droga[i] - q).sqrMagnitude < (droga[naj] - q).sqrMagnitude) naj = i; var c = droga[Mathf.Min(droga.Count - 1, naj + 1)]; Idz(new Vector3(c.x, p.y, c.y), .1f, ref w, true); return false;
    }

    /// <summary>Wypożycza auto, jedzie ulicami zgodnie z przepisami, potem je łamie, wysiada i kradnie inne auto.</summary>
    void Prowadz()
    {
        var p = g.pieszy; var pk = p.parking; var w = new PoleceniaPieszego(); float te = t - czasEtapu; var a = p.Auto; CoIle(Arg("-gesto", "") != "" ? .5f : 3); nawUlice ??= new Nawigacja(DaneZycia.Wczytaj(g.policja.json).ulice);
        int Szukaj(bool zielone) { int naj = -1; float d = float.MaxValue; for (int i = 0; i < pk.Ile; i++) { if (pk.NaMinuty(i) != zielone || Physics.BoxCast(pk.Miejsce(i) + Vector3.up * .8f + pk.Obrot(i) * Vector3.forward * 2.6f, new Vector3(.9f, .4f, .2f), pk.Obrot(i) * Vector3.forward, pk.Obrot(i), 9)) continue; float o = (pk.Miejsce(i) - p.transform.position).magnitude + 8 * nawUlice.Odleglosc(nawUlice.Najblizszy(pk.Miejsce(i)), Nawigacja.Plasko(pk.Miejsce(i))); if (o < d) { d = o; naj = i; } } return naj; }
        void StanObok(int i) => p.Przenies(pk.Miejsce(i) + pk.Obrot(i) * Vector3.left * 1.05f + Vector3.up * .1f, 0);
        switch (etap)
        {
            case 0: if (t > .8f) { g.Zejdz(); nrAuta = Szukaj(true); StanObok(nrAuta); Etap(1, $"obok auta {nrAuta} typ {pk.Typ(nrAuta)}"); } break;
            case 1: if (te > .7f) { Debug.Log("[TEST prowadz] podpowiedź: " + p.Podpowiedz); w.uzyj = true; Etap(2, "wsiada"); } break;
            case 2:
                if (!a) { if (te > 1) { Debug.Log("[TEST prowadz] UPADEK: nie wsiadł"); Koniec(); } break; } if (te > 4 && !naUlicy) NaUlice(a); JedzAutem(ref w.auto, Mathf.Max(18, g.przepisy.Limit) / 3.6f * .8f); vMax = Mathf.Max(vMax, a.Predkosc); przejechane += Mathf.Abs(a.Predkosc) * Time.deltaTime;
                if (t - logSieci > 1.5f) { logSieci = t; Debug.Log($"[TEST prowadz] t={t:0} v={a.Predkosc * 3.6f:0} km/h limit={g.przepisy.Limit} droga={przejechane:0} poz={a.transform.position} przechył={a.transform.up.y:0.00} złamane={g.przepisy.Zlamane}"); }
                if (te > 34) Etap(3, $"META zgodnie z przepisami: {przejechane:0} m, złamane={g.przepisy.Zlamane}"); break;
            case 3: if (!a) { Debug.Log("[TEST prowadz] UPADEK: stracił auto"); Koniec(); break; } JedzAutem(ref w.auto, 99); vMax = Mathf.Max(vMax, a.Predkosc); if (te > 7) Etap(4, $"META szybko: max {vMax * 3.6f:0} km/h, złamane={g.przepisy.Zlamane}, policja={g.policja.Teraz}"); break;
            case 4: if (!a) { Debug.Log("[TEST prowadz] UPADEK: stracił auto"); Koniec(); break; } w.auto.gaz = a.Predkosc > .5f ? -1 : 0; if (te > .5f && Mathf.Abs(a.Predkosc) < 1) { w.uzyj = true; Etap(5, $"hamowanie {te:0.0} s, wysiada"); } break;
            case 5: if (te > 1) { float d = (p.transform.position - pk.Miejsce(nrAuta)).magnitude; Etap(6, $"META wysiadł={!a}, auto obok {d:0.0} m"); } break;
            case 6: if (te > 1) { nrAuta = Szukaj(false); StanObok(nrAuta); Etap(7, "obok cudzego auta"); } break;
            case 7: if (te > .7f) { Debug.Log("[TEST prowadz] podpowiedź: " + p.Podpowiedz); w.uzyj = true; Etap(8, "kradzież"); } break;
            case 8: if (te > 1) { Debug.Log($"[TEST prowadz] META kradzież: w aucie={(bool)a}, policja={g.policja.Teraz}, powód={g.policja.Powod}"); etap = 9; } break;
            case 9: if (a) JedzAutem(ref w.auto, 12); if (te > 12) Koniec(); break;
        }
        p.we = w;
    }
    bool naUlicy; float stoiAuto, cofa; int nrAuta; Nawigacja nawUlice; readonly List<Vector2> trasaAuta = new List<Vector2>(); int celJazdy = -1;

    /// <summary>Stawia auto na najbliższej ulicy z dala od parkingu, zwrócone wzdłuż niej.</summary>
    void NaUlice(Samochod a)
    {
        naUlicy = true; celJazdy = -1; int i = nawUlice.Najblizszy(new Vector3(200, 0, 60)), j = nawUlice.Losowy(a.transform.position, 150, 400); if (!nawUlice.Trasa(i, j, trasaAuta) || trasaAuta.Count < 2) return; Vector2 k = trasaAuta[1] - trasaAuta[0];
        a.Cialo.linearVelocity = a.Cialo.angularVelocity = Vector3.zero; a.Cialo.position = a.transform.position = DaneZycia.NaZiemi(new Vector3(trasaAuta[0].x, 0, trasaAuta[0].y)) + Vector3.up * .4f; a.Cialo.rotation = a.transform.rotation = Quaternion.LookRotation(new Vector3(k.x, 0, k.y)); Debug.Log($"[TEST prowadz] na ulicy {a.transform.position}");
    }

    /// <summary>Kieruje autem po sieci ulic do losowych dalekich celów, przed zakrętem zwalnia.</summary>
    void JedzAutem(ref Samochod.Ster s, float vCel)
    {
        var a = g.pieszy.Auto; Vector3 p = a.transform.position; var q = Nawigacja.Plasko(p); if (celJazdy < 0 || (nawUlice.Punkty[celJazdy] - q).magnitude < 15) { for (int i = 0; i < 20; i++) { celJazdy = nawUlice.Losowy(p, 150, 400); if (celJazdy >= 0 && nawUlice.Trasa(nawUlice.Najblizszy(p + a.transform.forward * 6), celJazdy, trasaAuta) && trasaAuta.Count > 5) break; } }
        int naj = 0; for (int i = 1; i < trasaAuta.Count; i++) if ((trasaAuta[i] - q).sqrMagnitude < (trasaAuta[naj] - q).sqrMagnitude) naj = i; Vector2 Dalej(float ile) { int i = naj; while (i < trasaAuta.Count - 1 && ile > 0) { ile -= (trasaAuta[i + 1] - trasaAuta[i]).magnitude; i++; } return trasaAuta[i]; }
        Vector3 L(Vector2 c) => a.transform.InverseTransformPoint(new Vector3(c.x, p.y, c.y)); var b = L(Dalej(5 + a.Predkosc * .45f)); var d = L(Dalej(10 + a.Predkosc * 1.1f)); float kat = Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg, dalej = Mathf.Abs(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        // Zablokowane auto cofa ze skrętem w drugą stronę
        stoiAuto = Mathf.Abs(a.Predkosc) < .6f && cofa <= 0 ? stoiAuto + Time.deltaTime : 0; if (stoiAuto > 1.2f) { cofa = 2; stoiAuto = 0; } if ((cofa -= Time.deltaTime) > 0) { s.gaz = -.8f; s.skret = Mathf.Clamp(-kat / 22, -1, 1); return; }
        vCel = Mathf.Min(vCel, Mathf.Lerp(vCel, 4, dalej / 50)); s.skret = Mathf.Clamp(kat / 22, -1, 1); s.gaz = Mathf.Clamp((vCel - a.Predkosc) * .6f, -1, 1);
    }

    static readonly float[][] WidokiPlacu = { new[] { 300f, 34, 232, 125, 38 }, new[] { 365f, 2.2f, 146, 170, 4 }, new[] { 341f, 3, 192, 65, 9 }, new[] { 318f, 3.5f, 176, 20, 10 }, new[] { 352f, 2, 199, 250, 5 }, new[] { 325f, 2.4f, 190, 290, 6 } };

    /// <summary>Ogródek jordanowski: widoki, huśtawka z zeskokiem, trampolina, karuzela, skrzynia i plan osiedla.</summary>
    void Plac()
    {
        var p = g.pieszy; var o = p.ogrodek; var w = new PoleceniaPieszego(); float te = t - czasEtapu; var sp = o.Spis.Where(x => (x.p - new Vector3(352, x.p.y, 183)).magnitude < 60).ToList();
        switch (etap)
        {
            case 0: if (t > .8f) { g.Zejdz(); Etap(1, "widoki"); } break;
            case 1: { int i = Mathf.Min(WidokiPlacu.Length - 1, (int)(te / 1.2f)); var v = WidokiPlacu[i]; g.kamera.enabled = false; Camera.main.transform.SetPositionAndRotation(new Vector3(v[0], Otoczenie.Dane.Teren(v[0], v[2]) + v[1], v[2]), Quaternion.Euler(v[4], v[3], 0)); Camera.main.fieldOfView = 60; if (te > i * 1.2f + .7f) CoIle(1.1f); if (te > WidokiPlacu.Length * 1.2f) { g.kamera.enabled = true; var h = sp.First(x => x.co == 'h'); p.Przenies(h.p + Vector3.down * 1.9f + Vector3.forward * .6f, 0); Etap(2, "przy huśtawce"); } break; }
            case 2: if (te > .8f) { Debug.Log("[TEST plac] podpowiedź: " + p.Podpowiedz); w.uzyj = true; Etap(3, "wchodzi"); pilkaCel = p.transform.position; } break;
            case 3: CoIle(2); dno = te < .1f ? 99 : Mathf.Min(dno, p.transform.position.y); szczyt = te < .1f ? -99 : Mathf.Max(szczyt, p.transform.position.y); w.ruch = o.Hustany ? Mathf.Sign(poprzPion != 0 ? p.transform.position.z - poprzPion : 1) * Mathf.Sign(Vector3.Dot(p.transform.forward, Vector3.forward)) : 0; poprzPion = p.transform.position.z; if (te > 9 && p.transform.position.y > dno + (szczyt - dno) * .3f && w.ruch > 0 || te > 13) { w.skok = true; Etap(4, $"META huśtawka: na niej={o.Hustany}, rozhuśtana o {szczyt - dno:0.0} m"); pilkaCel = p.transform.position; } break;
            case 4: if (te > 1.8f) { var h = sp.First(x => x.co == 't'); Debug.Log($"[TEST plac] META zeskok {(p.transform.position - pilkaCel).magnitude:0.0} m"); p.Przenies(h.p + Vector3.up * .1f, 0); dno = h.p.y; szczyt = -99; Etap(5, "trampolina"); } break;
            case 5: CoIle(1.3f); w.skok = te > .4f; szczyt = Mathf.Max(szczyt, p.transform.position.y); if (te > 7) { Etap(6, $"META trampolina: skoków {o.Skoki}, wysokość {szczyt - dno:0.0} m"); var k = sp.First(x => x.co == 'k'); p.Przenies(k.p + new Vector3(.5f, .3f, 0), 0); } break;
            case 6: CoIle(2); w.bieg = te > .5f; katKaruzeli += te > .5f ? Mathf.Abs(Mathf.DeltaAngle(poprzPion, p.transform.eulerAngles.y)) : 0; poprzPion = p.transform.eulerAngles.y; if (te > 5) { var s = p.odkrycia.GdzieSkrzynie.First(x => x.y > Otoczenie.Dane.Teren(x.x, x.z) - 2); Etap(7, $"META karuzela: obrót {katKaruzeli:0} st."); p.Przenies(s + Vector3.forward * 1.1f + Vector3.up * .3f, 180); } break;
            case 7: if (te > 1) { CoIle(.1f); Debug.Log("[TEST plac] podpowiedź: " + p.Podpowiedz); w.uzyj = true; Etap(8, "skrzynia"); } break;
            case 8: if (te > 1.2f) { CoIle(.1f); Etap(9, $"META skrzynie={p.odkrycia.OtwarteSkrzynie}, odkryte={p.odkrycia.Odkryte} z {p.odkrycia.Miejsca.Count}, teren={p.odkrycia.Procent:0.0}%"); foreach (var m in p.odkrycia.Miejsca.Where(x => !x.hala).Take(6)) m.odkryte = true; p.odkrycia.Przelacz(); } break;
            case 9: if (te > 1) { CoIle(.1f); Etap(10, "plan"); } break;
            case 10: if (te > .7f) { p.odkrycia.Zamknij(); foreach (var m in p.odkrycia.Miejsca.Where(x => !x.hala)) { var c = g.przepisy.Chodnik(m.p); if (Physics.CheckCapsule(c + Vector3.up * .4f, c + Vector3.up * 1.2f, .25f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) Debug.Log($"[TEST plac] UPADEK: zajęte miejsce przeniesienia {m.nazwa} {c}"); } Koniec(); etap = 11; } break;
        }
        p.we = w;
    }
    float poprzPion, katKaruzeli;

    /// <summary>Schodzi do kanału, zbiera znaleziska w hali i stawia tam ścianę, mur i lampkę.</summary>
    void Podziemie()
    {
        var p = g.pieszy; var k = g.kanaly; var b = g.bazy; var w = new PoleceniaPieszego(); float te = t - czasEtapu; CoIle(2);
        switch (etap)
        {
            case 0: if (t > .8f) { g.Zejdz(); p.Przenies(k.Gora(0) + new Vector3(1, .2f, 0), 0); Etap(1, "przy studzience"); } break;
            case 1: if (te > .7f) { w.uzyj = true; Etap(2, "schodzi"); } break;
            case 2: if (!k.Trwa && te > 1) { p.Przenies(k.Hale[0] + Vector3.up * .1f, 0); Etap(3, $"hala, pod ziemią={Kanaly.Wewnatrz}"); } break;
            case 3: case 4: case 5: if (te > .6f) { var z = b.Najblizsze(p.transform.position); if (z is Vector3 q && (q - p.transform.position).magnitude < 60) { if ((q - p.transform.position).magnitude > 1) { p.Przenies(q + Vector3.up * .1f, 0); czasEtapu = t; break; } w.uzyj = true; Etap(etap + 1, "bierze: " + p.Podpowiedz); } else Etap(etap + 1, "UPADEK: brak znaleziska"); } break;
            case 6: if (te > .6f) { b.Dodaj(Bazy.Surowiec.Cegla, 20); b.Dodaj(Bazy.Surowiec.Lampka, 2); b.Dodaj(Bazy.Surowiec.Deska, 20); p.Przenies(k.Hale[0] + Vector3.up * .1f, 0); b.Przelacz(); Etap(7, $"buduje={b.Buduje}"); } break;
            case 7: case 8: case 9: if (te > 1) { int typ = etap == 7 ? 8 : etap == 8 ? Bazy.Lampa : 0; b.Wybierz(typ); p.Przenies(k.Hale[0] + Vector3.up * .1f, (etap - 7) * 90); bool ok = b.Postaw(); Etap(etap + 1, $"{Bazy.Elementy[typ].nazwa} ok={ok} uwaga='{b.Uwaga}'"); } break;
            case 10: if (te > 3) { Debug.Log($"[TEST podziemie] META postawionych={b.Postawionych}"); etap = 11; Koniec(); } break;
        }
        p.we = w;
    }

    int ileLampek;

    /// <summary>Zdejmuje lampę w tunelu, stawia ją w bazie, zdejmuje drugą i wiesza z powrotem.</summary>
    void Lampy()
    {
        var p = g.pieszy; var k = g.kanaly; var b = g.bazy; var w = new PoleceniaPieszego(); float te = t - czasEtapu; void Zrzut() { odZdjecia = -9; CoIle(.1f); }
        switch (etap)
        {
            case 0: if (t > .8f) { g.Zejdz(); p.Przenies(k.Gora(0) + new Vector3(1, .2f, 0), 0); Etap(1, $"lamp {k.IleLamp}"); } break;
            case 1: if (te > .7f) { w.uzyj = true; Etap(2, "schodzi"); } break;
            case 2: if (!k.Trwa && te > 1) { g.plecak.Latarka(); p.Przenies(k.PodLampa(0) + Vector3.up * .1f, 0); Etap(3, "pod lampą"); } break;
            case 3: if (te > .8f) { Zrzut(); Debug.Log("[TEST lampy] podpowiedź: " + p.Podpowiedz); w.uzyj = true; Etap(4, "zdejmuje"); } break;
            case 4: if (te > .8f) { Zrzut(); Etap(5, $"META zdjętych {k.Zdjetych}, lampek {b.Mam(Bazy.Surowiec.Lampka)}"); } break;
            case 5: if (te > .3f) { b.Przelacz(); b.Wybierz(Bazy.Lampa); bool ok = b.Postaw(); b.Przelacz(); Etap(6, $"META postawiona={ok} uwaga='{b.Uwaga}' lampek {b.Mam(Bazy.Surowiec.Lampka)}"); } break;
            case 6: if (te > .8f) { Zrzut(); p.Przenies(k.PodLampa(1) + Vector3.up * .1f, 0); Etap(7, "druga lampa"); } break;
            case 7: if (te > .6f && p.Podpowiedz != "E: zdejmij lampę") { w.uzyj = true; czasEtapu = t; ileLampek = b.Mam(Bazy.Surowiec.Lampka); break; } if (te > .6f) { ileLampek = b.Mam(Bazy.Surowiec.Lampka); w.uzyj = true; Etap(8, "zdejmuje drugą"); } break;
            case 8: if (te > .6f) { Debug.Log("[TEST lampy] podpowiedź: " + p.Podpowiedz); w.uzyj = true; Etap(9, $"zdjętych {k.Zdjetych}, wiesza"); } break;
            case 9: if (te > .6f) { Zrzut(); Debug.Log($"[TEST lampy] META na koniec zdjętych {k.Zdjetych} (ma być 1), lampek {b.Mam(Bazy.Surowiec.Lampka)} (ma być {ileLampek})"); etap = 10; Koniec(); } break;
        }
        p.we = w;
    }

    static readonly float[][] WidokiCmentarza = { new[] { 687f, 2.2f, 309, 180, 2 }, new[] { 690f, 1.9f, 338, 190, 4 }, new[] { 712f, 2, 420, 170, 5 }, new[] { 695f, 30, 290, 180, 24 }, new[] { 700f, 90, 560, 0, 38 }, new[] { 775f, 3, 405, 90, 5 } };

    /// <summary>Cmentarz: widoki, wejście główną bramą pieszo, zakaz budowania i rzucania.</summary>
    void Cmentarz()
    {
        var p = g.pieszy; var w = new PoleceniaPieszego(); float te = t - czasEtapu; Vector3 P(float x, float z) => DaneZycia.NaZiemi(new Vector3(x, 0, z)) + Vector3.up * .1f;
        if (etap < WidokiCmentarza.Length)
        {
            if (!naUlicy) { naUlicy = true; czasEtapu = t; var v = WidokiCmentarza[etap]; float y = Otoczenie.Dane.Teren(v[0], v[2]); g.kamera.enabled = false; Camera.main.transform.SetPositionAndRotation(new Vector3(v[0], y + v[1], v[2]), Quaternion.Euler(v[4], v[3] + 180, 0)); return; }
            if (te > 1.2f) { odZdjecia = -9; CoIle(.1f); naUlicy = false; Etap(etap + 1, "widok"); if (etap == WidokiCmentarza.Length) { g.kamera.enabled = true; g.Zejdz(); p.Przenies(P(687.5f, 318), 0); } } return;
        }
        int e = etap - WidokiCmentarza.Length; CoIle(4);
        switch (e)
        {
            case 0: if (te > .5f && (Idz(new Vector3(698.7f, 0, 370.3f), 1.5f, ref w) || te > 25)) { b0 = Otoczenie.Dane.Cisza(p.transform.position); g.bazy.Dodaj(Bazy.Surowiec.Deska, 20); g.bazy.Przelacz(); g.bazy.Wybierz(0); bool ok = g.bazy.Postaw(); Etap(etap + 1, $"META przeszedł bramą, na cmentarzu={b0}, baza={ok} uwaga='{g.bazy.Uwaga}'"); g.bazy.Przelacz(); } break;
            case 1: w.kamien = te > .3f && te < .9f; if (te > 2) { Debug.Log($"[TEST cmentarz] META zamach={p.Zamach:0.0}, policja={g.policja.Teraz}"); Etap(etap + 1, "koniec"); Koniec(); } break;
        }
        p.we = w;
    }
    bool b0;

    /// <summary>Plecak i latarka: zbiera rzeczy na górze i w kanale, porównuje widok z latarką i bez niej, używa baterii.</summary>
    void SprawdzPlecak()
    {
        var p = g.pieszy; var k = g.kanaly; var b = g.plecak; var w = new PoleceniaPieszego(); float te = t - czasEtapu;
        switch (etap)
        {
            case 0: if (t > .8f) { g.Zejdz(); Kadr(p.transform.position + Vector3.up * 1.1f, p.transform.rotation * new Vector3(1.1f, .4f, -1.9f)); Etap(1, $"na górze, leży {b.Lezacych}"); } break;
            case 1: if (te > .5f) { CoIle(.1f); g.kamera.enabled = true; if (b.Najblizsza(p.transform.position) is Vector3 q) p.Przenies(q + new Vector3(0, .1f, -2), 0); Etap(2, "przy rzeczy"); } break;
            case 2: if (te > .6f) CoIle(5); if (te > 1 && (te > 5 || b.Najblizsza(p.transform.position) is Vector3 r0 && Idz(r0, .3f, ref w) || Enumerable.Range(0, Plecak.Nazwy.Length).Sum(i => b.Ile((Plecak.Rzecz)i)) > 0)) { Debug.Log($"[TEST plecak] META zebrane na górze {Enumerable.Range(0, Plecak.Nazwy.Length).Sum(i => b.Ile((Plecak.Rzecz)i))}"); p.Przenies(k.Gora(0) + new Vector3(1, .2f, 0), 0); Etap(3, "przy studzience"); } break;
            case 3: if (te > .7f) { w.uzyj = true; Etap(4, "schodzi"); } break;
            case 4: if (!k.Trwa && te > 1) Etap(5, $"w tunelu, latarka={b.Swieci}"); break;
            case 5: if (te < 2.4f) { if (k.Siec.Punkty.Length > 0) IdzTunelem(k.Hale[0], ref w); } else { CoIle(.1f); b.Latarka(); Etap(6, "gasi"); } break;
            case 6: if (te > .6f) { odZdjecia = -9; CoIle(.1f); b.Latarka(); p.Przenies(k.Hale[0] + Vector3.up * .1f, 0); Etap(7, "hala"); } break;
            case 7: if (te > .8f) { odZdjecia = -9; CoIle(.1f); b.Wloz(Plecak.Rzecz.Butelka, 3); b.Wloz(Plecak.Rzecz.Jablko, 2); bool ok = b.Uzyj(Plecak.Rzecz.Butelka) && b.Uzyj(Plecak.Rzecz.Bateria) && b.Uzyj(Plecak.Rzecz.Jablko) && !b.Uzyj(Plecak.Rzecz.Moneta); b.Przelacz(); Etap(8, $"META używanie={ok} bateria={b.Bateria:0.00} skarby={b.Skarby}"); } break;
            case 8: if (te > .6f) { odZdjecia = -9; CoIle(.1f); Etap(9, "okno plecaka"); } break;
            case 9: if (te > .5f) { etap = 10; Koniec(); } break;
        }
        p.we = w;
    }

    /// <summary>Bieg przez skwer: sprint, zmęczenie, samoczynne przeskakiwanie niskich przeszkód.</summary>
    void Przeszkody()
    {
        var p = g.pieszy; var w = new PoleceniaPieszego(); if (t < 1) return; if (etap == 0) { g.Zejdz(); var ob = new GameObject("Plotek"); ob.transform.position = p.transform.position + p.transform.forward * 16; ob.transform.rotation = p.transform.rotation; for (int i = 0; i < 2; i++) { var c = ob.AddComponent<BoxCollider>(); c.size = new Vector3(30, 1.8f, .12f); c.center = new Vector3(0, 0, i * 9); } pilkaCel = p.transform.position; Etap(1, "start"); }
        CoIle(.8f); w.ruch = 1; w.bieg = true; float v = new Vector3(p.Predkosc.x, 0, p.Predkosc.z).magnitude; vMax = Mathf.Max(vMax, v); float d = (p.transform.position - pilkaCel).magnitude; if (t - logSieci > 1) { logSieci = t; Debug.Log($"[TEST przeszkody] t={t:0.0} d={d:0} v={v:0.0} siły={p.Kondycja:0.00} akcja={r.chod.akcja}"); }
        if (etap == 1 && d > 30) Etap(2, $"META przeszkody pokonane, v max={vMax:0.0}"); if (etap == 2 && t > 14) { Debug.Log($"[TEST przeszkody] META zmęczony={p.Zmeczony} v={v:0.0} d={d:0}"); etap = 3; Koniec(); } p.we = w;
    }

    /// <summary>Gracz zsiada przy krzakach, wchodzi w nie i czeka, aż policja odpuści.</summary>
    void Krzaki()
    {
        var kr = Object.FindAnyObjectByType<Krzaki>(); var p = g.pieszy; var w = new PoleceniaPieszego(); float te = t - czasEtapu; CoIle(4);
        if (etap == 0 && t > .6f) { pilkaCel = kr.Kepy.OrderBy(x => (x - g.starty[1]).sqrMagnitude).ElementAt(int.Parse(Arg("-kepa", "0"))); g.Postaw(pilkaCel + new Vector3(4.5f, .3f, 0), 270); Etap(1, $"kep {kr.Kepy.Count}"); }
        if (etap == 1 && te > .8f) { if (!r.Pieszo) { g.Zejdz(); g.policja.Scigaj("próba testowa", p.transform.position); } if (Idz(pilkaCel, .4f, ref w)) Etap(2, "w krzakach"); }
        if (etap == 2 && te > 1 && te - Time.deltaTime <= 1) Debug.Log($"[TEST krzaki] schowany={kr.Schowany}"); if (etap == 2 && g.policja.Teraz != global::Policja.Stan.Poscig) { etap = 3; Debug.Log($"[TEST krzaki] META koniec={g.policja.Teraz} t={t:0.0}"); Koniec(); }
        p.we = w;
    }
    Vector3 pilkaCel;

    /// <summary>Stawia cztery ściany i dach, sprawdza zasłanianie i rozbiera jeden element.</summary>
    void Baza()
    {
        var b = g.bazy; var p = g.pieszy; if (t < 1.2f) return; if (etap == 0) { g.Zejdz(); b.Dodaj(Bazy.Surowiec.Deska, 60); for (int i = 1; i < 5; i++) b.Dodaj((Bazy.Surowiec)i, 2); b.Przelacz(); Etap(1, "start buduje=" + b.Buduje); g.kamera.enabled = true; return; }
        if (etap >= 99 && Pietro() || t - czasEtapu < .8f) return; var srodek = pilkaCel == default ? pilkaCel = new Vector3(Mathf.Round(p.transform.position.x), p.transform.position.y, Mathf.Round(p.transform.position.z)) : pilkaCel; bool ok = true; string co = "";
        void Stan(Vector3 m, float kat) { p.Przenies(m, kat); }
        switch (etap)
        {
            case 1: case 2: case 3: b.Wybierz(0); Stan(srodek, (etap - 1) * 90); ok = b.Postaw(); co = "ściana"; break;
            case 4: b.Wybierz(2); Stan(srodek + new Vector3(0, 0, -2.1f), 0); ok = b.Postaw(); co = "dach"; break;
            case 5: b.Wybierz(4); Stan(srodek + new Vector3(3.2f, 0, -2), 0); ok = b.Postaw(); co = "skrzynka"; break;
            case 6: b.Wybierz(4); ok = b.Postaw(); co = "skrzynka na skrzynce"; break;
            case 7: b.Wybierz(5); Stan(srodek + new Vector3(-3.2f, 0, -2), 0); ok = b.Postaw(); co = "opona"; break;
            case 8: b.Wybierz(3); Stan(srodek + new Vector3(-3.2f, 0, -3.8f), 0); ok = b.Postaw(); co = "paleta"; break;
            case 9: b.Wybierz(6); Stan(srodek + new Vector3(3.2f, 0, -4.2f), 0); ok = b.Postaw(); co = "blacha"; break;
            case 10: Stan(srodek + new Vector3(3.2f, 0, -4.2f), 0); ok = b.Rozbierz(); co = "rozbiórka"; break;
            case 11: Stan(srodek + new Vector3(.3f, 0, -6), 0); co = "widok"; break;
        }
        int ile = etap; Etap(ile + 1, $"{co} ok={ok} uwaga='{b.Uwaga}' elementow={b.Postawionych} desek={b.Mam(Bazy.Surowiec.Deska)}"); if (ile == 12) { etap = 99; Debug.Log($"[TEST baza] META elementow={b.Postawionych}"); }
    }

    /// <summary>Druga baza z piętrem: dwie ściany, podłoga, schody, wejście na górę i ściana na piętrze.</summary>
    bool Pietro()
    {
        var b = g.bazy; var p = g.pieszy; float te = t - czasEtapu; if (te < .8f && etap != 105 || etap > 107) return true; var s = pilkaCel + new Vector3(0, 0, -14); s.y = Otoczenie.Dane.Teren(s.x, s.z) + .1f; bool ok = true; var w = new PoleceniaPieszego();
        switch (etap)
        {
            case 99: b.Wybierz(0); p.Przenies(s, 0); ok = b.Postaw(); break;
            case 100: p.Przenies(s + new Vector3(0, 0, 2), 0); break;
            case 101: ok = b.Postaw(); break;
            case 102: b.Wybierz(2); p.Przenies(s + new Vector3(2.1f, 0, 2.25f), 270); ok = b.Postaw(); break;
            case 103: b.Wybierz(Bazy.Schody); p.Przenies(s + new Vector3(4.1f, 0, 2.25f), 270); ok = b.Postaw(); break;
            case 104: p.Przenies(s + new Vector3(4.1f, .1f, 2.25f), 270); break;
            case 105: w.ruch = 1; if (te < 1.3f) { p.we = w; return true; } break;
            case 106: b.Wybierz(0); ok = b.Postaw(); break;
            case 107: Debug.Log($"[TEST baza] META elementow={b.Postawionych}"); g.kamera.Zmien(); break;
        }
        p.we = default; int ile = etap; Etap(ile + 1, $"ok={ok} uwaga='{b.Uwaga}' wysokosc={p.transform.position.y - s.y:0.00}"); return true;
    }

    /// <summary>Kamień w zaparkowane auto, w szybę budynku i w jadące auto.</summary>
    void Szkody()
    {
        int faza = t < 1.5f ? 0 : t < 4.5f ? 1 : t < 7.5f ? 2 : 3; var k = g.pieszy.kamienie; if (faza <= etap) return; etap = faza; Vector3 tu = g.starty[0];
        if (faza == 1)
        {
            var d = Otoczenie.Dane.parking; int n = Enumerable.Range(0, d.Length / 8).OrderBy(i => (new Vector3(d[8 * i], d[8 * i + 1], d[8 * i + 2]) - tu).sqrMagnitude).First(); var c = new Vector3(d[8 * n], d[8 * n + 1] + .6f, d[8 * n + 2]); var bok = Quaternion.Euler(0, d[8 * n + 3], 0) * Vector3.right; Kadr(c, bok * 4 + Vector3.up * 1.2f); k.Rzuc(c + bok * 3 + Vector3.up * .3f, -bok * 15, true);
        }
        else if (faza == 2)
        {
            // Szyba na pierwszym lub drugim piętrze widoczna z alei
            for (int i = 0; i < 4000; i++) { var q = Quaternion.Euler(Random.Range(-14f, -3), Random.Range(0, 360f), 0); Vector3 o = tu + Vector3.up * 1.6f; if (!Physics.Raycast(o, q * Vector3.forward, out var h, 90, 1 << 14) || Physics.Linecast(o, h.point + h.normal * .5f, DaneZycia.Podloze)) continue; Kadr(h.point, h.normal * 3 + Vector3.up * .3f); k.Rzuc(h.point + h.normal * 2.5f + Vector3.up * .2f, -h.normal * 17, true); Debug.Log($"[TEST szkody] szyba {h.point}"); break; }
        }
        else { var a = Object.FindObjectsByType<Ruch>().OrderBy(x => x.dlugosc).First().transform; k.Rzuc(a.position + a.right * 4 + a.forward * 3 + Vector3.up * 1.1f, -a.right * 15, true); Kadr(a.position + Vector3.up, a.right * 5 + Vector3.up + a.forward * 4); }
        Debug.Log($"[TEST szkody] META faza={faza} powod='{g.policja.Powod}'");
    }

    // ------------------------------------------------------------ gracz na piechotę

    Ruch celAuta; float sAuta, vAuta; float logKosza, logSieci; int etap; float czasEtapu; int proby; Pilka pilka;
    void Etap(int n, string opis) { etap = n; czasEtapu = t; Debug.Log($"[TEST {nazwa}] t={t:0.0} ETAP {n} {opis} poz={g.pieszy.transform.position}"); ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"e_{nazwa}_{n}_{proby}.png")); }
    void Zdjecie(string n) => ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"z_{nazwa}_{n}_{proby}.png"));

    /// <summary>Obraca się i idzie do punktu; zwraca true na miejscu.</summary>
    bool Idz(Vector3 cel, float blisko, ref PoleceniaPieszego w, bool bieg = false)
    {
        Vector3 d = cel - g.pieszy.transform.position; d.y = 0; if (d.magnitude < blisko) return true;
        w.obrot = Mathf.Clamp(Vector3.SignedAngle(g.pieszy.transform.forward, d, Vector3.up) / 12, -1, 1); w.ruch = Mathf.Abs(w.obrot) < .9f ? Mathf.Clamp(d.magnitude, .35f, 1) : 0; w.bieg = bieg && d.magnitude > 2; return false;
    }
    bool Obroc(Vector3 cel, ref PoleceniaPieszego w)
    {
        Vector3 d = cel - g.pieszy.transform.position; d.y = 0; float k = Vector3.SignedAngle(g.pieszy.transform.forward, d, Vector3.up); w.obrot = Mathf.Clamp(k / 15, -1, 1); return Mathf.Abs(k) < 1.5f;
    }

    /// <summary>Zejście przed siatką, przejście na boisko i trzy rzuty do kosza.</summary>
    void Plot()
    {
        var p = g.pieszy; var w = new PoleceniaPieszego(); float te = t - czasEtapu;
        switch (etap)
        {
            case 0: if (t > 1) { g.Zejdz(); Etap(1, "zejscie aktywny=" + p.Aktywny); } break;
            case 1:
                Idz(new Vector3(165, 0, 126), .5f, ref w); if (p.Podpowiedz.Contains("siatk")) { w.skok = true; Etap(2, "przy siatce"); }
                break;
            case 2:
                if (te > .75f && te - Time.deltaTime <= .75f) Zdjecie("wspinanie"); if (te > 1.25f && te - Time.deltaTime <= 1.25f) Zdjecie("gora");
                if (p.transform.position.z > 121.6f && te > 1.5f) Etap(3, "za siatka");
                break;
            case 3: if (te > .5f) { pilka = g.boiska.Najblizsza(p.transform.position, 40); if (Idz(pilka.transform.position, .8f, ref w, true)) { w.uzyj = true; Etap(4, "pilka"); } } break;
            case 4:
                var k = g.boiska.Kosze.OrderBy(x => (x.srodek - new Vector3(152, 0, 131.7f)).sqrMagnitude).First(); Vector3 os = new Vector3(1, 0, 0);
                if (te > 1 && te - Time.deltaTime <= 1) Zdjecie("kozlowanie");
                if (Idz(k.srodek + os * (3.5f + 1.7f * proby), .3f, ref w) && Obroc(k.srodek, ref w)) Etap(5, "rzut idealnie=" + p.Idealnie);
                break;
            case 5: w.akcja = p.Zamach < p.Idealnie || p.Idealnie < 0 && te < .4f; if (!w.akcja || te > 2) { Etap(6, "puszczona"); } break;
            case 6: if (te < 1.6f && t - logKosza > .1f) { logKosza = t; var kz = g.boiska.Kosze.OrderBy(x => (x.srodek - pilka.transform.position).sqrMagnitude).First(); Debug.Log($"[TEST plot] LOT {te:0.00} od kosza={pilka.transform.position - kz.srodek:0.00}"); }
                if (te > .12f && te - Time.deltaTime <= .12f) Zdjecie("rzut"); if (te > .9f && te - Time.deltaTime <= .9f) Zdjecie("lot"); if (te > 2.5f) { proby++; Etap(proby < 3 ? 3 : 7, "trafienia=" + g.Trafienia); } break;
        }
        p.we = w;
    }

    /// <summary>Prowadzenie piłki, strzał do bramki, rzut kamieniem i powrót na pojazd.</summary>
    void Noga()
    {
        var p = g.pieszy; var w = new PoleceniaPieszego(); float te = t - czasEtapu; var b = Otoczenie.Dane.boiska.First(x => x.noga); Vector3 c = new Vector3(b.p[0], b.p[1], b.p[2]), os = new Vector3(b.os[0], 0, b.os[1]), bramka = c + os * b.a;
        switch (etap)
        {
            case 0: if (t > 1) { g.Zejdz(); pilka = g.boiska.Pilki.First(x => !x.doKosza); Etap(1, "zejscie aktywny=" + p.Aktywny); } break;
            case 1: if (Idz(pilka.transform.position - os * 1.6f, .3f, ref w, true)) Etap(2, "za pilka"); break;
            case 2: Idz(bramka, .3f, ref w); if (te > 1.5f && te - Time.deltaTime <= 1.5f) Zdjecie("prowadzenie"); if (Vector3.Dot(p.transform.position - c, os) > b.a - 11 || te > 9) Etap(3, "prowadzona, odleglosc pilki=" + (pilka.transform.position - p.transform.position).magnitude.ToString("0.00")); break;
            case 3: Idz(pilka.transform.position, .75f, ref w); w.akcja = false; if ((pilka.transform.position - p.transform.position).magnitude < 1 && Obroc(bramka, ref w)) Etap(4, "zamach"); break;
            case 4: Obroc(bramka, ref w); w.akcja = p.Zamach < .35f; if (te > .2f && te - Time.deltaTime <= .2f) Zdjecie("zamach"); if (!w.akcja) Etap(5, "strzal"); break;
            case 5: if (te > .1f && te - Time.deltaTime <= .1f) Zdjecie("kop"); if (te > 3.5f) { Etap(6, "trafienia=" + g.Trafienia); } break;
            case 6: w.kamien = p.Zamach < .7f; if (te > .5f && te - Time.deltaTime <= .5f) Zdjecie("kamien_zamach"); if (!w.kamien) Etap(7, "kamien"); break;
            case 7: if (te > .1f && te - Time.deltaTime <= .1f) Zdjecie("kamien"); if (te > 1.5f && Idz(r.transform.position, 1.4f, ref w, true)) { w.uzyj = true; Etap(8, "wsiadanie"); } break;
            case 8: if (p.Aktywny && te % 1 < Time.deltaTime) w.uzyj = true; if (te > 4 && te - Time.deltaTime <= 4) Debug.Log($"[TEST {nazwa}] WSIADL pieszo={p.Aktywny} ziemia={r.NaZiemi}"); break;
        }
        p.we = w;
    }

    // Zbliżenia aut: numer na parkingu, kąt kamery
    static readonly float[][] AutaZblizenia = { new[] { 0f, 30 }, new[] { 1f, 150 }, new[] { 2f, 40 }, new[] { 3f, 210 }, new[] { 4f, 320 }, new[] { 5f, 35 }, new[] { 5f, 205 }, new[] { 6f, 30 }, new[] { 7f, 35 }, new[] { 7f, 210 }, new[] { 8f, 150 }, new[] { 8f, 30 }, new[] { 9f, 30 }, new[] { 10f, 30 }, new[] { 11f, 40 }, new[] { -1f, 30 }, new[] { -2f, 150 }, new[] { -2f, 320 } };
    void PokazAuta()
    {
        g.kamera.enabled = false; var z = AutaZblizenia[Mathf.Min(AutaZblizenia.Length - 1, (int)(t / 1.2f))]; Vector3 p; float kat, od = 5.2f; var kam = Camera.main;
        if (z[0] >= 0) { var d = Otoczenie.Dane.parking; int i = 0; float luz = 0;
            // Auto danego typu, wokół którego jest najwięcej miejsca
            for (int j = 0; j < d.Length; j += 8) { if (d[j + 4] != z[0]) continue; float m = 99; for (int n = 0; n < d.Length; n += 8) if (n != j) m = Mathf.Min(m, new Vector2(d[n] - d[j], d[n + 2] - d[j + 2]).magnitude); if (m > luz && !Physics.CheckSphere(new Vector3(d[j], d[j + 1] + 3, d[j + 2]), .5f)) { luz = m; i = j; } }
            p = new Vector3(d[i], d[i + 1], d[i + 2]); kat = d[i + 3]; }
        else { var a = Object.FindObjectsByType<Ruch>().First(x => x.dlugosc > 8 == z[0] < -1.5f); p = a.transform.position; kat = a.transform.eulerAngles.y; if (z[0] < -1.5f) od = 11; }
        Vector3 cel = p + Vector3.up * (od > 8 ? 1.4f : .7f); kam.transform.position = cel + Quaternion.Euler(0, kat + z[1], 0) * new Vector3(0, .17f, 1) * od; kam.transform.LookAt(cel); kam.fieldOfView = 50;
    }

    /// <summary>Z każdego miejsca startu rusza na wprost bez dotykania skrętu i mierzy, o ile pojazd zboczył.</summary>
    void Prosto(ref Polecenia w)
    {
        int nr = Mathf.Min(g.starty.Length - 1, (int)(t / OdcinekProsto)); float tu = t - nr * OdcinekProsto;
        if (nr != odcinek) { odcinek = nr; g.Teleport(nr); katStartu = r.transform.eulerAngles.y; startProsto = r.transform.position; logProsto = 0; }
        w.gaz = tu > 0.5f ? 1 : 0;
        if (tu < logProsto) return;
        logProsto += 1;
        Vector3 d = Quaternion.Euler(0, -katStartu, 0) * (r.transform.position - startProsto);
        Debug.Log($"[TEST prosto] PROSTO miejsce={nr} t={tu:0} v={r.Predkosc:0.0} kat={Mathf.DeltaAngle(katStartu, r.transform.eulerAngles.y):0.0} bok={d.x:0.00} dal={d.z:0.0} pochylosc={Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(r.NormalnaPodloza, r.transform.forward), r.transform.forward):0.0} ster={r.KatSkretu:0.0} ziemia={r.NaZiemi}");
    }
    /// <summary>Rozpędza pojazd najpierw na ulicy, potem na trawniku: prędkość po 4 s i droga wybiegu mają się różnić.</summary>
    void Trawnik(ref Polecenia w)
    {
        int faza = t < 10 ? 0 : 1; float tf = t - 10 * faza;
        if (etap == faza)
        {
            etap++; var d = Otoczenie.Dane; if (faza == 0) { g.Teleport(3); return; }
            // Pusty trawnik: 45 metrów trawy na wprost bez przeszkód
            for (float x = -150; x < 450; x += 7) for (float z = -100; z < 450; z += 7)
            {
                bool dobry = true; for (int i = 0; i < 90 && dobry; i++) dobry = d.Trawa(x, z + i * .5f); if (!dobry) continue;
                var p = new Vector3(x, d.Teren(x, z) + .4f, z); if (Physics.SphereCast(p + Vector3.up * .8f, .5f, Vector3.forward, out _, 45)) continue;
                g.Postaw(p, 0); return;
            }
        }
        w.gaz = tf > .5f && tf < 4.5f ? 1 : 0; if (tf < 4.5f) { vRozpedu = r.Predkosc; startProsto = r.transform.position; }
        if (tf > 9.4f && logProsto <= faza) { logProsto = faza + 1; Debug.Log($"[TEST trawnik] META {(faza == 0 ? "ulica" : "trawnik")} {r.Dane.nazwa}: po 4 s {vRozpedu * 3.6f:0} km/h, przez 5 s bez napędu {Vector3.Distance(startProsto, r.transform.position):0.0} m, miękko={r.Miekko:0.0} upadki={upadki}"); }
    }
    float vRozpedu;
    Ruch[] ruch; float nurk, przysiad, bokiem;             // największe wychylenia aut w teście

    /// <summary>Gracz ma stać w kadrze nieruchomo także wtedy, gdy klatki trwają nierówno.</summary>
    const float CzasPostoju = 3.5f; float katPostoju, sumaKata, najwPrzechyl, najwObrot; Vector3 miejscePostoju; int nrPostoju = -1;

    /// <summary>Pojazd zostawiony sam sobie ma stać: nie może się obracać, chwiać ani odjeżdżać. Kolejno wszystkie miejsca startu.</summary>
    void Postoj()
    {
        int i = Mathf.Min((int)(t / CzasPostoju), g.starty.Length - 1); float wMiejscu = t - i * CzasPostoju, kat = r.transform.eulerAngles.y;
        if (i != nrPostoju) { Podsumuj(); nrPostoju = i; g.Teleport(i); katPostoju = r.transform.eulerAngles.y; sumaKata = najwPrzechyl = najwObrot = 0; return; }
        if (wMiejscu < 1) { katPostoju = kat; miejscePostoju = r.transform.position; return; }         // przez pierwszą sekundę osiada na kołach
        sumaKata += Mathf.DeltaAngle(katPostoju, kat); katPostoju = kat; najwObrot = Mathf.Max(najwObrot, r.Cialo.angularVelocity.magnitude * Mathf.Rad2Deg);
        najwPrzechyl = Mathf.Max(najwPrzechyl, Mathf.Abs(Vector3.Dot(r.Cialo.angularVelocity, r.transform.forward)) * Mathf.Rad2Deg); if (t + Time.deltaTime > koniec) Podsumuj();
    }
    void Podsumuj()
    {
        if (nrPostoju < 0) return; float droga = Vector3.Distance(miejscePostoju, r.transform.position); bool zle = nrPostoju != 6 && (Mathf.Abs(sumaKata) > 1 || najwObrot > 3 || droga > .1f);      // góra jest stroma, tam zjazd jest w porządku
        Debug.Log($"[TEST postoj] META miejsce {nrPostoju + 1}: obrót {sumaKata:0.0} st., chwianie {najwPrzechyl:0.0} st./s, obracanie {najwObrot:0.0} st./s, przesunięcie {droga * 100:0} cm, krok fizyki {Time.fixedDeltaTime * 1000:0} ms{(zle ? "  ŹLE" : "")}");
    }

    void MierzKadr(Camera k)
    {
        Vector3 p = k.WorldToScreenPoint(r.transform.position + Vector3.up * .5f); float dl = Time.deltaTime;
        if (t > 4 && !skonczony) { skok = Mathf.Max(skok, Mathf.Abs(p.y - kadr.y)); skokZ = Mathf.Max(skokZ, Mathf.Abs(p.z - kadr.z)); sumaSkokow += Mathf.Abs(p.y - kadr.y); ileKadrow++; if (dl > 0) { dtMin = Mathf.Min(dtMin, dl); dtMax = Mathf.Max(dtMax, dl); } }
        kadr = p;
    }
    Vector3 kadr; float skok, skokZ, sumaSkokow, dtMin = 1, dtMax; int ileKadrow, nrKlatki;
    const float OdcinekProsto = 7; int odcinek = -1; float katStartu, logProsto; Vector3 startProsto;
    float obrot;
    public bool BezNapisow => nazwa == "widoki" || nazwa == "bok" || nazwa == "trik" || nazwa == "auta" || Arg("-czysto", "") != "";
    public bool Reczny => nazwa == "klawisze";

    /// <summary>Jedzie po osi trasy zjazdowej, hamując przed zakrętami.</summary>
    Polecenia Pilot()
    {
        var w = new Polecenia(); var z = g.zjazd; Vector3 p = r.transform.position;
        int naj = indeks; for (int i = Mathf.Max(0, indeks - 3); i < Mathf.Min(z.Length, indeks + 8); i++) if (Plaska(z[i] - p) < Plaska(z[naj] - p)) naj = i;
        indeks = naj;
        if (!skonczony && indeks >= z.Length - 6) { Debug.Log($"[TEST gora] META t={t:0.0}"); Koniec(); }
        float v = Mathf.Max(0, r.Predkosc);
        Vector3 Cel(float m) => z[Mathf.Min(z.Length - 1, indeks + Mathf.Max(1, Mathf.RoundToInt(m / 2)))];
        Vector3 d = r.transform.InverseTransformDirection(Cel(3.5f + v * 0.45f) - p); 
        float kat = Mathf.Atan2(d.x, Mathf.Max(0.1f, d.z)) * Mathf.Rad2Deg;
        w.skret = r.NaZiemi ? Mathf.Clamp(kat / 16f, -1, 1) : 0;
        Vector3 k1 = Cel(4) - Cel(0), k2 = Cel(8 + v) - Cel(4 + v); k1.y = k2.y = 0;
        float limit = Mathf.Lerp(12.5f, 5.5f, Vector3.Angle(k1, k2) / 55f);
        w.gaz = v < limit - 1 ? 1 : 0; w.hamulec = v > limit + 0.5f && r.NaZiemi ? 0.8f : 0;
        return w;
    }
    static float Plaska(Vector3 a) { a.y = 0; return a.magnitude; }

    /// <summary>Stawia pojazd na boisku tak, żeby przed nim było jak najwięcej wolnego miejsca.</summary>
    void NaSrodekBoiska()
    {
        Vector3 c = g.boiska.Pilki.First(x => !x.doKosza).transform.position + Vector3.up * .6f; float Wolne(Vector3 d) => Physics.SphereCast(c, .4f, d, out var h, 60, ~(1 << 11), QueryTriggerInteraction.Ignore) ? h.distance : 60;
        var kat = Enumerable.Range(0, 36).Select(i => i * 10f).OrderByDescending(a => { var d = Quaternion.Euler(0, a, 0) * Vector3.forward; return Mathf.Min(Wolne(d), 40) + Mathf.Min(Wolne(-d), 25); }).First(); var k = Quaternion.Euler(0, kat, 0); float tyl = Mathf.Max(0, Mathf.Min(Wolne(k * Vector3.back) - 3, 25));
        r.Ustaw(c + k * Vector3.back * tyl + k * Vector3.left * 3 - Vector3.up * .5f, k); g.kamera.Przeskocz();
    }

    /// <summary>Liczby o wrażeniu z jazdy: rozpęd, reakcja na skręt, promień, powrót na wprost i hamowanie. Klawisz narasta tak jak w grze.</summary>
    void Zwrotnosc(ref Polecenia w)
    {
        float dt = Time.deltaTime, kat = r.transform.eulerAngles.y, v = r.Predkosc, tempo = float.Parse(Arg("-os", "7")), te = t - czasEtapu; void Dalej(string s) { etap++; czasEtapu = t; katStartu = kat; startProsto = r.transform.position; Debug.Log("[TEST jazda] META " + s); }
        if (etap == 0) { if (t > .5f) { NaSrodekBoiska(); etap = -1; } return; } if (etap < 0) { if (t > 1.5f) { etap = 1; czasEtapu = t; } return; }
        wcisk = Mathf.MoveTowards(wcisk, etap == 3 ? 1 : 0, tempo * dt); w.gaz = etap < 5 ? 1 : 0; w.skret = wcisk; float skrecil = Mathf.Abs(Mathf.DeltaAngle(katStartu, kat)); droga2 += v * dt;
        if (r.Rozbity && !lezal) { lezal = true; Debug.Log($"[TEST jazda] META UPADEK etap={etap} v={v:0.0} poz={r.transform.position}"); }
        if (etap == 1 && (v > 4 || te > 6)) { float od = czasEtapu; Dalej($"do 14 km/h: {te:0.00} s"); czasEtapu = od; }
        else if (etap == 2 && te > 2.5f) { Dalej($"po 2,5 s: {v * 3.6f:0} km/h"); droga2 = 0; }
        else if (etap == 3) { if (pierwsze == 0 && skrecil > 10) pierwsze = te; if (skrecil > 88 || te > 4) Dalej($"skręt: 10 st. po {pierwsze:0.00} s, {skrecil:0} st. po {te:0.00} s, promień {droga2 / Mathf.Max(.1f, skrecil * Mathf.Deg2Rad):0.0} m, v={v * 3.6f:0} km/h"); }
        else if (etap == 4 && te > .1f && Mathf.Abs(r.Cialo.angularVelocity.y) < .1f || etap == 4 && te > 2) Dalej($"na wprost po {te:0.00} s, dokręcił {skrecil:0} st., v={v * 3.6f:0} km/h");
        else if (etap == 5) { w.hamulec = 1; if (v < .3f || te > 4) { Dalej($"hamowanie {te:0.00} s, {(r.transform.position - startProsto).magnitude:0.0} m, upadki={upadki}"); Koniec(); } }
    }
    float wcisk, pierwsze, droga2; bool lezal;

    /// <summary>Wejście na drzewo, obejście pnia, zeskok, a potem kucanie i skradanie się.</summary>
    void NaDrzewo()
    {
        var p = g.pieszy; var we = new PoleceniaPieszego(); bool Raz(int nr, float kiedy) { if (etap != nr || t < kiedy) return false; etap++; return true; } float h = p.transform.position.y - celDrzewa.y;
        if (Raz(0, 1)) g.Zejdz(); if (Raz(1, 2)) { celDrzewa = p.las.Duze(p.transform.position); p.Przenies(DaneZycia.NaZiemi(celDrzewa + Vector3.back * .75f) + Vector3.up * .05f, 0); }
        if (Raz(2, 3)) { Debug.Log($"[TEST drzewo] META podpowiedź: {p.Podpowiedz}"); we.uzyj = true; }
        if (t > 3.2f && t < 9) we.kier = Vector2.up; if (t > 9 && t < 11) we.kier = Vector2.right;
        if (Raz(3, 11)) Debug.Log($"[TEST drzewo] META na drzewie={p.NaDrzewie}, w koronie={p.WKoronie}, stopy {h:0.0} m nad ziemią, od pnia {Vector3.ProjectOnPlane(p.transform.position - celDrzewa, Vector3.up).magnitude:0.00} m");
        if (Raz(4, 11.3f)) we.skok = true; if (Raz(5, 13.5f)) { Debug.Log($"[TEST drzewo] META po zeskoku: na drzewie={p.NaDrzewie}, wysokość {p.transform.position.y - DaneZycia.NaZiemi(p.transform.position).y:0.00} m"); we.kucnij = true; }
        if (t > 14 && t < 18) we.kier = Vector2.up; if (Raz(6, 16)) Debug.Log($"[TEST drzewo] META kuca={p.Kuca}, v={p.Predkosc.magnitude:0.0}, wysokość postaci {p.GetComponent<CharacterController>().height:0.00}"); if (Raz(7, 18.5f)) we.kucnij = true;
        if (Raz(8, 21)) { Debug.Log($"[TEST drzewo] META wstał={!p.Kuca}"); Koniec(); } p.we = we;
    }
    Vector3 celDrzewa;

    /// <summary>Wejście do bloku, droga schodami na górę, dach i powrót; w wieżowcu (-pieter 9) także winda, a z -scigaj 1 policja idzie za graczem.</summary>
    void WKlatce()
    {
        var p = g.pieszy; var k = p.klatka; var we = new PoleceniaPieszego(); float te = t - czasEtapu; void Dalej(string s) { ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/k{etap}.png"); Debug.Log($"[TEST klatka] META {etap}: {s}; {Klatka.Gdzie}, wysokość {p.transform.position.y - celDrzewa.y:0.0} m, t={t:0.0}"); etap++; czasEtapu = t; }
        bool Do(Vector3 c, float blisko) { Vector3 d = c - p.transform.position; d.y = 0; if (d.magnitude < blisko) return true; p.transform.rotation = Quaternion.LookRotation(d); we.ruch = 1; we.bieg = true; return false; }
        bool wiezowiec = Arg("-pieter", "") == "9", scigaja = Arg("-scigaj", "") != "";
        switch (etap)
        {
            case 0: if (t > 1) { g.Zejdz(); celDrzewa = k.Najblizsza(p.transform.position, wiezowiec ? 9 : 3, out float kat, wiezowiec ? 99 : 8); p.Przenies(celDrzewa + Vector3.up * .1f, kat); g.kamera.Przeskocz(); if (scigaja) g.policja.Scigaj("rzucanie kamieniami", p.transform.position); etap = 1; czasEtapu = t; } break;
            case 1: if (scigaja ? g.policja.Widzi && g.policja.DoPolicjanta < 25 : te > 1.5f) { Dalej("przed drzwiami: " + p.Podpowiedz + ", płot=" + Pieszy.SzukajPlotu(p.transform.position, p.transform.forward, out _, out _, out _)); if (Physics.Raycast(p.transform.position + Vector3.up * .4f, p.transform.forward, out var hh, 2)) { Vector3 ss = hh.point + p.transform.forward * .05f + Vector3.up * 2; Physics.Raycast(ss, Vector3.down, out var gg, 4); Debug.Log($"[TEST klatka] META ściana {hh.collider.name} {hh.distance:0.00}, za nią {(gg.collider ? gg.collider.name : "-")} {gg.point.y - p.transform.position.y:0.00}"); } we.uzyj = true; } break;
            case 2: if (te > 1) Dalej("w środku: " + p.Podpowiedz); break;
            case 3: if (Do(k.Dalej(p.transform.position, k.Drabina), .25f) && Mathf.Abs(p.transform.position.y - k.Drabina.y) < .5f || te > 50) Dalej("na górze: " + p.Podpowiedz); else if (te > 2.2f && te - Time.deltaTime <= 2.2f || te > 4 && te - Time.deltaTime <= 4) ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/schody{te:0}.png"); break;
            case 4: if (te > .5f && te - Time.deltaTime <= .5f) we.uzyj = true; if (te > 2) Dalej("na dachu: " + p.Podpowiedz); break;
            case 5: p.transform.rotation = Quaternion.Euler(0, 40 + 100 * te, 0); if (scigaja ? g.policja.Teraz != global::Policja.Stan.Poscig || te > 45 : te > 2) Dalej("dach, policja " + g.policja.Teraz); break;
            case 6: if (scigaja) { Koniec(); break; } if (te > .1f && te < 4) { we.ruch = 1; we.bieg = true; } if (te > 4) Dalej("barierka zatrzymała"); break;
            // Powrót: właz, w wieżowcu winda, w niskim bloku schody, na końcu drzwi
            case 7: if (k.Podpowiedz(p.transform.position) != "" && te > .2f) { Dalej("przy włazie: " + p.Podpowiedz); we.uzyj = true; } else if (te > 8) { Dalej("BŁĄD: nie doszedł do włazu"); Koniec(); } else Do(k.PrzyWlazie, .3f); break;
            case 8: if (te > 1.2f) Dalej("z powrotem na schodach: " + p.Podpowiedz); break;
            case 9: if (!wiezowiec) { etap++; czasEtapu = t; } else if (Do(k.PrzedWinda, .3f) || te > 8) { Dalej("przy windzie: " + p.Podpowiedz); we.uzyj = true; } break;
            case 10: if (wiezowiec && te < 1.2f) break; if (Do(k.Dalej(p.transform.position, k.ZaDrzwiami), .3f) && Mathf.Abs(p.transform.position.y - k.ZaDrzwiami.y) < .5f || te > 30) { Dalej("przy drzwiach: " + p.Podpowiedz); we.uzyj = true; } break;
            case 11: if (te > 1.2f) { Dalej("wyszedł, do wejścia " + (p.transform.position - celDrzewa).magnitude.ToString("0.0") + " m"); Koniec(); } break;
        }
        p.we = we;
    }

    /// <summary>Czeka na patrol, pokazuje go, a gdy policjanci są blisko, rzuca petardę. Z opcją -schowaj ucieka i siada.</summary>
    void Patrol()
    {
        var pol = g.policja; var p = g.pieszy; if (etap == 0 && t > 1) { etap = 1; g.Zejdz(); } p.we = default; if (ostatniStan != pol.Teraz) { Debug.Log($"[TEST patrol] META {ostatniStan} > {pol.Teraz} t={t:0.0} do policji {pol.DoPolicjanta:0} m"); ostatniStan = pol.Teraz; }
        if (etap == 1 && pol.DoPolicjanta < 900) { etap = 2; czasEtapu = t; Debug.Log($"[TEST patrol] META patrol {(pol.ludzie[0].gameObject.activeSelf ? "pieszy" : "autem")} po {t:0} s, {pol.DoPolicjanta:0} m"); }
        if (etap == 2 && t > czasEtapu + 8) { etap = 3; czasEtapu = t; var c = pol.ludzie[0].gameObject.activeSelf ? pol.ludzie[0].transform : pol.radiowoz.transform; Vector3 m = DaneZycia.NaZiemi(c.position + c.forward * 11 + c.right * 2.5f); p.Przenies(m + Vector3.up * .05f, c.eulerAngles.y + 180); g.kamera.Przeskocz(); Debug.Log($"[TEST patrol] META podchodzi, v patrolu {pol.ludzie[0].PredkoscLiniowa.magnitude:0.0} / {pol.radiowoz.Predkosc:0.0} m/s"); }
        if (etap == 3 && t > czasEtapu + 1.2f) { etap = 4; czasEtapu = t; ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/patrol.png"); }
        if (etap == 4 && t > czasEtapu + .5f) { etap = 5; czasEtapu = t; pol.Zglos("rzucanie petard", p.transform.position); }
        if (etap == 5) { Vector3 od = p.transform.position - pol.policjanciGdzie; od.y = 0; p.transform.rotation = Quaternion.LookRotation(od); p.we.ruch = 1; p.we.bieg = true; if (t > czasEtapu + 3) { ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/poscig.png"); etap = 6; czasEtapu = t; if (Arg("-schowaj", "") != "") { var k = g.policja.krzaki.Kepy.OrderBy(x => (x - p.transform.position).sqrMagnitude).ElementAt(1); Vector3 d = pol.policjanciGdzie - p.transform.position; if (Arg("-schowaj", "") == "drzewo") { Vector3 dr = p.las.Duze(p.transform.position); p.Przenies(DaneZycia.NaZiemi(dr + Vector3.back * .75f) + Vector3.up * .05f, 0); p.we.uzyj = true; } else p.Przenies(k + Vector3.up * .1f, 0); Debug.Log($"[TEST patrol] META schowany, policja {d.magnitude:0} m stąd"); } } }
        if (etap == 6 && Arg("-schowaj", "") == "") { p.we.ruch = 1; p.we.bieg = true; }
        if (etap == 6 && Arg("-schowaj", "") == "drzewo") p.we.kier = t < czasEtapu + 4 ? Vector2.up : Vector2.zero;
        if (etap == 6 && t - Time.deltaTime < czasEtapu + 5 && t >= czasEtapu + 5) { ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/po5.png"); Debug.Log($"[TEST patrol] META po 5 s widzi={pol.Widzi} policja {pol.DoPolicjanta:0} m, {pol.Opis}"); }
        if (etap == 6 && (pol.Teraz == global::Policja.Stan.Wiezienie || pol.Teraz == global::Policja.Stan.Spokoj || t > 80)) { Debug.Log($"[TEST patrol] META koniec: {pol.Teraz} po {t - czasEtapu + 3:0} s"); Koniec(); }
    }
    global::Policja.Stan ostatniStan;

    /// <summary>Ostre skręty na małej prędkości w wielu punktach z listy miejsc: pojazd nie może się wywrócić bez zderzenia.</summary>
    void Zakrety(ref Polecenia w)
    {
        int tylko = int.Parse(Arg("-miejsce", "-1")), prob = tylko < 0 ? 16 : 80, nr = tylko < 0 ? etap / prob : tylko, i = etap % prob; if (tylko < 0 ? nr >= g.starty.Length : etap >= prob) { Time.timeScale = 1; Debug.Log($"[TEST zakrety] META prób {etap}, upadków {upadki}"); Koniec(); return; }
        if (czasEtapu <= 0) { Time.timeScale = 3; g.Teleport(nr); czasEtapu = t; upadkiPrzed = upadki; }
        float te = t - czasEtapu, skrec = tylko < 0 ? .7f + i / 2 * .22f : .6f + i / 2 * .03f; w.gaz = 1; w.skret = te > skrec ? (i % 2 == 0 ? 1 : -1) * (Arg("-kontra", "") != "" && te > skrec + .55f ? te > skrec + .8f ? 0 : -1 : 1) : 0;
        if (tylko >= 0 && te > skrec - .1f) Debug.Log($"[SLAD] {i} te={te - skrec:0.00} ster={r.KatSkretu:0} we={w.skret:0.0} y={r.transform.position.y:0.00} vy={r.PredkoscLiniowa.y:0.0} v={r.Predkosc:0.0} przechył={Mathf.DeltaAngle(0, r.transform.eulerAngles.z):0} N={r.kola[0].nacisk:0}/{r.kola[1].nacisk:0} ug={r.kola[0].ugiecie:0.00}/{r.kola[1].ugiecie:0.00} n={r.kola[0].normalna}/{r.kola[1].normalna}");
        if (upadki > upadkiPrzed) Debug.Log($"[TEST zakrety] META miejsce {nr} próba {i}: upadek {te - skrec:0.00} s po skręcie");
        if (upadki > upadkiPrzed || te > skrec + 1.1f) { etap++; czasEtapu = 0; }
    }
    int upadkiPrzed;

    /// <summary>Boty jeżdżą po okolicy: pomiar drogi, trików i utknięć, przenikania ścian, a potem ucieczka przed petardą i potrącenie.</summary>
    void ZBotami(ref Polecenia w)
    {
        var l = g.boty.Lista; if (l.Count == 0) return; drogaBotow ??= new Dictionary<Bot, (Vector3 p, float d, float vmax)>();
        foreach (var b in l)
        {
            if (!drogaBotow.TryGetValue(b, out var s)) s = (b.P, 0, 0); float d = (b.P - s.p).magnitude; if (d > .05f) { if (d < 3) { s.d += d; if (d > .3f && Physics.Linecast(s.p + Vector3.up * .8f, b.P + Vector3.up * .8f, out var h, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) && h.normal.y < .5f) { przezSciane++; Debug.Log($"[BOTY] {b.z.Nick} przez {h.collider.name} {b.P}"); } } s.p = b.P; } s.vmax = Mathf.Max(s.vmax, b.V); drogaBotow[b] = s;
            if (b.Utkniec != (utkniete.TryGetValue(b, out int u) ? u : 0)) { utkniete[b] = b.Utkniec; Debug.Log($"[BOTY] t={t:0.0} {b.z.Nick} utknięcie ({b.Co}) {b.P} przy {string.Join(",", Physics.OverlapSphere(b.P + Vector3.up, .9f, DaneZycia.Podloze | 1 << 10).Select(c => c.name).Distinct())}"); }
            if (b.Co != (coRobil.TryGetValue(b, out var c) ? c : (Bot.Zajecie)99)) { coRobil[b] = b.Co; Debug.Log($"[BOTY] t={t:0.0} {b.z.Nick}: {b.Co}, {(b.P - r.transform.position).magnitude:0} m od gracza"); }
        }
        // Opcja -pilka: gracz staje przy boisku, a boty mają iść grać
        if (Arg("-pilka", "0") != "0" && !przyBoisku) { var pi = g.boiska.Pilki.First(x => !x.doKosza); r.Ustaw(pi.transform.position + new Vector3(4, 1, 4), Quaternion.identity); przyBoisku = true; }
        if (przyBoisku && t > 4 && t < 45 && Time.frameCount % 120 == 0) foreach (var b in l) if (b.Co == Bot.Zajecie.Jedzie && szukali.Add(b)) Debug.Log($"[TEST boty] META {b.z.Nick} do piłki: {b.NaBoisko()}");
        // Opcja -za: kamera jedzie za wybranym botem
        int za = int.Parse(Arg("-za", "-1")); if (trafiony && t < 19 && Time.frameCount % 40 == 0) ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/traf_{t:00.0}.png"); if (za >= 0 && za < l.Count)
        {
            var z = l[za].z; g.kamera.enabled = false; Vector3 c = z.Miejsce, v = l[za].z.PredkoscLiniowa; if (v.magnitude > 1) zaKier = Vector3.Slerp(zaKier, v.normalized, Time.deltaTime * 2); zaKier.y = 0;
            Camera.main.transform.position = c - zaKier * 3.4f + Vector3.Cross(Vector3.up, zaKier) * 1.6f + Vector3.up * .5f; Camera.main.transform.LookAt(c - Vector3.up * .5f);
            if (Time.time > nastZdjecie) { nastZdjecie = Time.time + 4; ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/za_{(int)t:00}.png"); }
        }
        // Opcja -traf: gracz z rozpędu wjeżdża w bota
        if (Arg("-traf", "0") != "0")
        {
            if (!trafiony && t > 14) { var cel = l.FirstOrDefault(b => b.Co == Bot.Zajecie.Jedzie && b.V > 2); if (cel != null) { trafiony = true; Vector3 k = cel.z.transform.forward; k.y = 0; k.Normalize(); r.Ustaw(cel.z.transform.position - k * 3 + Vector3.up * .4f, Quaternion.LookRotation(k)); r.Cialo.linearVelocity = k * 13; Debug.Log($"[TEST boty] META gracz wjeżdża w: {cel.z.Nick}"); } }
            if (trafiony && t < 17) w.gaz = 1;
        }
        // Kamera patrzy na najbliższego bota
        var n = l.OrderBy(b => (b.P - r.transform.position).sqrMagnitude).First(); g.Mysz.Udawana = (new Vector2(Mathf.Clamp(Mathf.DeltaAngle(g.kamera.Kat, Mathf.Atan2(n.P.x - r.transform.position.x, n.P.z - r.transform.position.z) * Mathf.Rad2Deg), -90, 90) * Time.deltaTime * 4, 0), false, false);
        if (etap == 0 && t > 50) { etap = 1; ucieczek = l.Sum(b => b.Ucieczek); foreach (var b in l) b.Uciekaj(r.transform.position, 9, "Petarda! Wiejemy!"); Debug.Log($"[TEST boty] META ucieczka, odległości {string.Join(" ", l.Select(b => (b.P - r.transform.position).magnitude.ToString("0")))}"); }
        if (etap == 1 && t > 57) { etap = 2; ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/ucieczka.png"); Debug.Log($"[TEST boty] META po 7 s odległości {string.Join(" ", l.Select(b => (b.P - r.transform.position).magnitude.ToString("0")))}"); }
        if (t > 62) { foreach (var b in l) Debug.Log($"[TEST boty] META {b.z.Nick}: droga {drogaBotow[b].d:0} m, vmax {drogaBotow[b].vmax:0.0}, skoki {b.Skokow}, triki {b.Trikow}, kopnięcia {b.Kopniec}, utknięcia {b.Utkniec}, przeniesienia {b.Przeniesien}"); Debug.Log($"[TEST boty] META przez ścianę {przezSciane}"); Koniec(); }
    }
    Dictionary<Bot, (Vector3 p, float d, float vmax)> drogaBotow; readonly Dictionary<Bot, Bot.Zajecie> coRobil = new Dictionary<Bot, Bot.Zajecie>(); readonly Dictionary<Bot, int> utkniete = new Dictionary<Bot, int>(); int przezSciane, ucieczek; bool przyBoisku, trafiony; Vector3 zaKier = Vector3.forward; float nastZdjecie; readonly HashSet<Bot> szukali = new HashSet<Bot>();

    /// <summary>Jazda klawiszami z ręką na myszy: ruch myszy nie może skręcić pojazdu, a widok ma wrócić za plecy.</summary>
    void KlawiszeIMysz(ref Polecenia w)
    {
        if (!naBoisku && t > .5f) { naBoisku = true; NaSrodekBoiska(); } if (t < 1.5f) return;
        float dt = Time.deltaTime, kurs = r.transform.eulerAngles.y, od = Mathf.Abs(Mathf.DeltaAngle(kurs, g.kamera.Kat)); bool drga = t < 7, patrzy = t > 8 && t < 8.4f;
        g.Mysz.Udawana = (drga ? new Vector2(Mathf.Sin(t * 23) * 9, Mathf.Cos(t * 17) * 5) * dt : patrzy ? new Vector2(200 * dt, 0) : Vector2.zero, false, false);
        w.gaz = r.Predkosc < 5 ? 1 : 0; w.skret = t > 4 && t < 6 ? .8f : 0; g.GazMysza(ref w);
        if (etap == 0) { etap = 1; celPoz = kurs; }
        if (etap == 1 && t > 3.9f) { etap = 2; Debug.Log($"[TEST kamera] META na wprost z drgającą ręką: pojazd zboczył o {Mathf.DeltaAngle(celPoz, kurs):0.0} st."); }
        if (etap == 2 && t < 6) najdalej = Mathf.Max(najdalej, od);
        if (etap == 2 && t > 8) { etap = 3; celPoz = kurs; Debug.Log($"[TEST kamera] META zakręt klawiszem: widok najwyżej {najdalej:0} st. od pojazdu, teraz {od:0}"); }
        if (etap == 3) { spojrzal = Mathf.Max(spojrzal, od); if (od > 8) wrocil = t - 8.4f; if (t > 11.5f) { etap = 4; Debug.Log($"[TEST kamera] META spojrzenie w bok o {spojrzal:0} st.: pojazd zboczył o {Mathf.DeltaAngle(celPoz, kurs):0.0} st., widok wrócił po {wrocil:0.0} s, upadki={upadki}"); Koniec(); } }
    }
    float najdalej, spojrzal, wrocil;

    /// <summary>Gaz i hamulec na myszy; rozglądanie się nie może zmienić kierunku jazdy. Na końcu rozglądanie się na piechotę.</summary>
    void Myszka(ref Polecenia w)
    {
        if (!naBoisku && t > .5f) { naBoisku = true; NaSrodekBoiska(); } if (t < 1.5f) return;
        float kurs = r.transform.eulerAngles.y; bool lewy = t > 2 && t < 5, prawy = t > 5 && t < 7; if (t < 2) celPoz = kurs;
        g.Mysz.Udawana = (new Vector2(t > 3 && t < 3.5f ? 130 * Time.deltaTime : 0, 0), lewy, prawy); g.GazMysza(ref w);
        if (etap == 0 && t > 3.6f) { etap = 1; ScreenCapture.CaptureScreenshot($"{Arg("-zrzuty", ".")}/glowa.png"); Debug.Log($"[TEST mysz] META widok w bok o {Mathf.DeltaAngle(kurs, g.kamera.Kat):0} st., głowa o {Mathf.DeltaAngle(kurs, g.pieszy.jezdziec.KatGlowy):0} st."); }
        if (etap == 1 && t > 4.9f) { etap = 2; Debug.Log($"[TEST mysz] META pojazd zboczył o {Mathf.DeltaAngle(celPoz, kurs):0.0} st., widok {Mathf.DeltaAngle(kurs, g.kamera.Kat):0} st. obok, v={r.Predkosc:0.0}"); }
        if (etap == 2 && t > 6.9f) { etap = 3; Debug.Log($"[TEST mysz] META po hamowaniu v={r.Predkosc:0.0}, upadki={upadki}"); g.Zejdz(); }
        if (etap == 3) { g.Mysz.Udawana = (new Vector2(t > 8 && t < 9 ? 45 * Time.deltaTime : 0, 0), false, false); g.pieszy.we = new PoleceniaPieszego { kier = t > 9 ? Vector2.up : Vector2.zero }; if (t > 11) { Debug.Log($"[TEST mysz] META pieszo={g.pieszy.Aktywny}, idzie {Mathf.DeltaAngle(g.kamera.Kat, g.pieszy.transform.eulerAngles.y):0.0} st. od widoku, v={g.pieszy.Predkosc.magnitude:0.0}"); Koniec(); } }
    }
    float celPoz; bool naBoisku;

    static void SprawdzFiltr()
    {
        var zle = new List<string>(); void Ma(string s, string w) { string c = Czat.Czysty(s); if (c != w) zle.Add($"{s} > {c}"); }
        Ma("Hej, jedziemy na 2 boisko o 15:30?", "Hej, jedziemy na 2 boisko o 15:30?"); Ma("dzwoń 600 700-800", "dzwoń ***"); Ma("wejdź na www.cos.pl/a b", "wejdź na *** b"); Ma("pisz ja@cos.pl", "pisz ***"); Ma("<size=90>x</size>", "‹size=90›x‹/size›"); Ma("a\nb", "a b"); Ma("😀 ok", "ok"); Ma(new string('x', 200), new string('x', 80)); Ma("Zażółć gęślą jaźń", "Zażółć gęślą jaźń");
        foreach (var s in new[] { "o KURWA no", "k u r w a", "kurrrwa", "k.u.r.w.a", "ku*wa", "k***a ch*j", "spierd4laj", "ale j3b", "Chuj!", "wypierdalaj", "pojebało cię", "dupa", "FUCK you", "sh1t", "ty suko", "pizda", "zasrany" }) if (!Wulgaryzmy.Zawiera(s)) zle.Add("przepuszcza " + s);
        foreach (var s in new[] { "złamał mi się pedał", "krwawy kolor", "jadę do Chojnic", "kurczak i kurtka", "ruchome schody", "ruch uliczny", "on je bo lubi", "super droga", "kupa psia", "a i o w z u", "4x4 o 15:30", "chojrak", "sukces", "sucha trawa", "2*3*4", "Zażółć gęślą jaźń", "cicho", "shift i spacja", "ubierz kask", "obejrzyj" }) if (Wulgaryzmy.Zawiera(s)) zle.Add("karze za " + s);
        foreach (var s in Czat.Gotowe) if (Wulgaryzmy.Zawiera(s)) zle.Add("karze za " + s);
        if (global::Siec.CzystyNick("kurwa_1") != "Gracz" || global::Siec.CzystyNick("Ola 7") != "Ola 7") zle.Add("nick");
        Debug.Log($"[TEST czat] META filtr={(zle.Count == 0 ? "ok" : string.Join(" | ", zle))}");
    }

    /// <summary>Mówi gotowe zdanie, pisze własny tekst i próbuje zasypać innych wiadomościami.</summary>
    void Rozmowa(ref Polecenia w)
    {
        var c = g.siec.Czat; w.hamulec = 1; if (Arg("-nick", "") == "Bartek" && t > 1 && t < 3) { w.hamulec = 0; w.gaz = 1; } bool Raz(int nr, float kiedy) { if (etap != nr || t < kiedy) return false; etap++; return true; }
        if (Raz(0, 8)) c.Napisz("Cześć!"); if (Raz(1, 10)) Debug.Log($"[TEST czat] META własny tekst poszedł={c.Napisz("Jedziemy na skatepark?")}"); if (Raz(2, 11)) c.Otworz(); if (Raz(3, 14)) { c.Zamknij(); c.Napisz("Uwaga, policja!"); Debug.Log($"[TEST czat] META wulgaryzm poszedł={c.Napisz("ty ch*ju")} blokada={c.Blokada}"); }
        if (Raz(4, 15)) { c.Otworz(); Debug.Log($"[TEST czat] META drugi poszedł={c.Napisz("kurrwa")} blokada={c.Blokada}"); }
        if (Raz(5, 16)) { if (Arg("-nick", "") == "Bartek") g.siec.WyslijWiadomosc(-1, "kurwa"); }      // udaje przerobioną grę
        if (Raz(6, 18)) { int n = 0; for (int i = 0; i < 20; i++) { c.Napisz("Tak"); n++; } Debug.Log($"[TEST czat] META zalew {n} prób"); }
    }

    /// <summary>Zamek pokoju: ten sam klucz czyta, inne hasło, podmieniony nadawca i zepsuty pakiet nie.</summary>
    static void SprawdzSzyfr()
    {
        float t0 = Time.realtimeSinceStartup; var a = Szyfr.Dla("blok17", "żółw 7"); float ms = (Time.realtimeSinceStartup - t0) * 1000; var b = Szyfr.Dla("blok17", "zolw 7"); var c = Szyfr.Dla("blok18", "żółw 7"); var d = Szyfr.Dla("blok17", " żółw 7 ");
        var tresc = Enumerable.Range(0, 97).Select(i => (byte)i).ToArray(); var z = a.Zamknij("aaaaaaaaaaaa", tresc); var zly = (byte[])z.Clone(); zly[30] ^= 1;
        bool ok = d.Otworz("aaaaaaaaaaaa", z, 0, z.Length)?.SequenceEqual(tresc) == true && a.Znak == d.Znak && a.Znak != b.Znak && a.Znak != c.Znak;
        bool obcy = b.Otworz("aaaaaaaaaaaa", z, 0, z.Length) == null && c.Otworz("aaaaaaaaaaaa", z, 0, z.Length) == null && a.Otworz("bbbbbbbbbbbb", z, 0, z.Length) == null && a.Otworz("aaaaaaaaaaaa", zly, 0, zly.Length) == null && a.Otworz("aaaaaaaaaaaa", z, 0, 20) == null && a.Otworz("aaaaaaaaaaaa", tresc, 0, 64) == null;
        bool otwarte = Szyfr.Dla("plock", "x") == null && Szyfr.Dla("blok17", "  ") == null, nazwy = global::Siec.CzystyPokoj("Płock") == "plock" && global::Siec.CzystyPokoj("~#/+") == "plock";
        Debug.Log($"[TEST pokoje] META swój={ok} obcy odrzucony={obcy} otwarte={otwarte} nazwy={nazwy} klucz={ms:0} ms, pakiet {tresc.Length} > {z.Length}");
    }

    bool skonczony;
    /// <summary>Wjazd do Wisły na rowerze, potem skok na piechotę i autem. Za każdym razem gracz ma wrócić na suchy brzeg.</summary>
    void Kapiel()
    {
        var w = g.GetComponent<Woda>() ?? Object.FindFirstObjectByType<Woda>(); var d = Otoczenie.Dane; float te = t - czasEtapu; Vector3 rzeka = g.starty[9]; for (int i = 0; i < 200 && d.Teren(rzeka.x, rzeka.z) > d.woda - 1.5f; i++) rzeka.z += 2; rzeka.y = d.woda + .8f;
        bool Sucho(Vector3 p) => p.y > d.woda && d.Teren(p.x, p.z) > d.woda;
        var brzeg = g.starty[0];
        switch (etap)
        {
            case 0: if (te > 1) { g.Postaw(brzeg, 0); Etap(1, "na suchym"); } break;
            case 1: if (te > 1.6f) { r.Ustaw(rzeka, Quaternion.identity); Etap(2, "rower w wodzie"); } break;
            case 2: if (te > 2) { Etap(3, $"META rower: kąpieli {w.Kapiele}, sucho={Sucho(r.transform.position)}"); g.Zejdz(); } break;
            case 3: if (te > 1.6f) { g.pieszy.Przenies(rzeka, 0); Etap(4, "pieszy w wodzie"); } break;
            case 4: if (te > 2) { Etap(5, $"META pieszy: kąpieli {w.Kapiele}, sucho={Sucho(g.pieszy.transform.position)}"); Koniec(); } break;
        }
    }

    void Koniec()
    {
        if (skonczony) return; skonczony = true;
        if (nazwa is "bowl" or "polrura" or "pump" or "hopy" or "schody") Debug.Log($"[TEST {nazwa}] META najniżej {dno:0.0} m, najwyżej {szczyt:0.0} m względem płyty; tor {przejechane:0} m, poza torem {pozaTorem:0.0} s");
        if (nazwa == "ruchy") Debug.Log($"[TEST ruchy] META najszybsza zmiana kości {szarpMax:0} st./s: {szarpGdzie}");
        if (ruch != null) Debug.Log($"[TEST auto] META nadwozia {ruch.Length} aut: nurkowanie {nurk:0.0}, przysiad {przysiad:0.0}, na bok {bokiem:0.0} stopnia");
        Debug.Log($"[TEST {nazwa}] KONIEC t={t:0.0} vmax={vMax:0.0} upadki={upadki} loty={loty} fps={Time.frameCount / Time.timeSinceLevelLoad:0} graczy={g.siec.Ilu} pokoje={string.Join(",", g.siec.Wykaz.Lista.Select(p => p.nazwa + (p.zamkniety ? "*" : "") + ":" + p.graczy))} poz={r.transform.position}");
        if (ileKadrow > 0) Debug.Log($"[TEST {nazwa}] META klatki {dtMin * 1000:0}-{dtMax * 1000:0} ms, v={r.Predkosc:0.0}, skok gracza w kadrze: średnio {sumaSkokow / ileKadrow:0.00} px, najwyżej {skok:0.0} px, w głąb {skokZ * 100:0.0} cm");
        Application.Quit();
    }
}
