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
            "trzymaj" => (7f, new[] { 4f }),
            "prosto" => (OdcinekProsto * g.starty.Length, new[] { 4f }),
            "trik" => (14f, new[] { 2.75f, 2.88f, 3.0f, 5.75f, 5.88f, 6.0f, 8.75f, 8.88f, 9.0f, 11.75f, 11.88f, 12.0f }),
            "patrz" => (44f, new[] { 6f, 9f, 11f, 12.5f, 14f, 16f }), "kamien" => (9f, new[] { 3.2f, 5.5f }), "plot" => (48f, new[] { 1.2f }), "noga" => (42f, new[] { 1.2f }),
            "auta" => (AutaZblizenia.Length * 1.2f + 1, Enumerable.Range(0, AutaZblizenia.Length).Select(i => i * 1.2f + 1).ToArray()),
            "park" => (WidokiParku.Length * 1.2f + 1, Enumerable.Range(0, WidokiParku.Length).Select(i => i * 1.2f + 1).ToArray()),
            "bowl" => (16f, new[] { 2f, 2.8f, 3.4f, 4f, 5f, 6f }), "polrura" => (12f, new[] { 1.5f, 2.5f, 3.5f, 5f }), "pump" => (30f, new[] { 3f, 7f, 10f, 18f }), "hopy" => (14f, new[] { 3.5f, 6f, 8.5f, 9.5f }), "schody" => (8f, new[] { 1.5f, 2.6f, 3.2f }),
            "ruchy" => (26f, Enumerable.Range(0, 48).Select(i => i < 24 ? 1.2f + i * .5f : 14.6f + (i - 24) * .45f).ToArray()),
            "wyzwanie" => (Arg("-trasa", "0") == "3" ? 225f : 62f, new[] { 1.5f, 4f, 8f, 12f, 16f, 20f }), "chodniki" => (3f, new float[0]), "kapsle" => (32f, new[] { .5f, 8.5f, 31f }), "ludzie" => (24f, Enumerable.Range(1, 12).Select(i => i * 1.9f).ToArray()), "golebie" => (12f, new[] { 1f, 2.0f, 2.3f, 2.6f, 3f, 3.6f }),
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
            "siec" => (24f, new[] { 8f, 11f, 14f, 17f, 20f }),
            "menu" => (4f, new[] { 3f }),
            "bok" => (8f, new[] { 1.0f, 3f, 3.25f, 3.5f, 5.9f, 6.35f }),
            _ => (6f, new[] { 1f })
        };
        switch (n)
        {
            case "ulica": case "osiedle": g.Teleport(0); break;
            case "trik": g.Teleport(0); break;
            case "trawnik": break;
            case "bowl": g.Postaw(P(24.5f, 103), 60); break;
            case "polrura": g.Postaw(P(-56, 95), 90); break;
            case "pump": g.Postaw(P(-82.5f, 150), 180); break;
            case "hopy": g.Postaw(P(-48, 137), 0); break;
            case "schody": g.Postaw(P(12.5f, 83.5f), 0); break;
            case "wyzwanie": case "chodniki": case "kapsle": case "ludzie": case "golebie": g.Teleport(0); break;
            case "ruchy": g.Postaw(g.starty[0], g.katy[0]); break;
            case "drganie": g.Teleport(3); Camera.onPreCull += k => { if (k == Camera.main) MierzKadr(k); }; break;
            case "plot": g.Postaw(new Vector3(165, Otoczenie.Dane.Teren(165, 116) + .5f, 116), 0); break;
            case "noga": case "patrz": g.Teleport(7); break;
            case "wieza": case "salto": case "trzymaj": g.Teleport(5); break;
            case "quarter": g.Postaw(P(-19.4f, 97), 0); break;
            case "gora": g.Teleport(6); break;
            case "auto": ruch = Object.FindObjectsByType<Ruch>(); var au = ruch[0]; g.Postaw(au.Punkt(au.S + 60), 90); break;
            case "siec": g.Teleport(4); g.siec.Dolacz(Arg("-nick", "Test"), Arg("-pokoj", "test-lokalny")); break;
            case "menu": g.OtworzMenu(true); break;
            case "bok": g.Postaw(P(-10, 90), 0); break;
            case "skret": g.Postaw(P(-10, 90), 0); break;
            case "upadek": g.Postaw(P(-12, 122), 270); break;
        }
        if (int.TryParse(Arg("-pojazd", ""), out int typ)) g.UstawPojazd((Typ)typ);
        r.Upadek += v => { upadki++; Debug.Log($"[TEST {nazwa}] t={t:0.00} UPADEK v={v.magnitude:0.0} rot={r.transform.eulerAngles} N={r.NormalnaPodloza} poz={r.transform.position}"); };
        if (Arg("-siec", "") != "") { g.siec.Dolacz(Arg("-nick", "Test"), Arg("-siec", "")); }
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
    void Chodniki()
    {
        if (t < 1 || etap > 0) return; etap = 1; var zle = new System.Collections.Generic.List<string>(); var ci = System.Globalization.CultureInfo.InvariantCulture; var wiersze = System.IO.File.ReadAllLines(folder + "/../odcinki.csv");
        foreach (string wiersz in wiersze)
        {
            float[] o = wiersz.Split(',').Select(x => float.Parse(x, ci)).ToArray(); Vector3 a = DaneZycia.NaZiemi(new Vector3(o[0], 0, o[1])) + Vector3.up * .85f, b = DaneZycia.NaZiemi(new Vector3(o[2], 0, o[3])) + Vector3.up * .85f; Vector3 k = b - a;
            bool stoi = Physics.CheckSphere(a, .5f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) || Physics.CheckSphere(b, .5f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);
            if (stoi || Physics.SphereCast(a, .5f, k.normalized, out _, k.magnitude, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) zle.Add(wiersz);
        }
        System.IO.File.WriteAllText(folder + "/zastawione.csv", string.Join("\n", zle)); Debug.Log($"[TEST chodniki] META zastawionych {zle.Count} z {wiersze.Length}");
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

    static string Arg(string n, string inaczej) { string[] a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, n); return i < 0 || i + 1 >= a.Length ? inaczej : a[i + 1]; }

    // Miejsca do zdjęć: x, wysokość nad terenem, z, obrót, nachylenie
    static readonly float[][] Widoki =
    {
        new[] { 300f, 330, 420, 180, 48 }, new[] { 204f, 45, 60, 0, 22 }, new[] { 342f, 14, 120, 180, 15 }, new[] { 42f, 25, 250, 180, 12 },
        new[] { 60f, 2, 187, 90, -4 }, new[] { 250f, 60, 250, 90, 25 }, new[] { 100f, 70, -100, 225, 25 }, new[] { 430f, 12, -60, 200, 8 }, new[] { 326f, 55, 270, 0, 25 }
    };

    public static Test ZArgumentow(Gra g)
    {
        string[] a = System.Environment.GetCommandLineArgs();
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
            case "trik": w.gaz = 1; for (int i = 0; i < 4; i++) if (t > 2.5f + 3 * i && t < 2.6f + 3 * i) w.trik = i + 1; break;
            case "plot": Plot(); break;
            case "noga": Noga(); break;
            case "kamien":
                // Kamień leci w szybę jadącego auta: ma zatrąbić, stanąć i po chwili ruszyć
                celAuta ??= Object.FindObjectsByType<Ruch>().OrderBy(x => x.dlugosc).First(); var ca = celAuta.transform;
                if (t > 3 && etap == 0) { etap = 1; g.pieszy.kamienie.Rzuc(ca.position + ca.right * 6 + ca.forward * (vAuta * .4f) + Vector3.up * 1.6f, -ca.right * 15 + Vector3.up * 1.2f, true); }
                if (t - logSieci > .5f) { vAuta = (celAuta.S - sAuta) / (t - logSieci); sAuta = celAuta.S; logSieci = t; Debug.Log($"[TEST kamien] t={t:0.0} AUTO v={vAuta:0.0}"); }
                break;
            case "drganie": w.gaz = 1; System.Threading.Thread.Sleep(nrKlatki++ % 3 == 0 ? 32 : 13); break;      // nierówne klatki jak w przeglądarce
            case "trawnik": Trawnik(ref w); break;
            case "ruchy": Ruchy(ref w); break;
            case "wyzwanie": Wyzwanie(ref w); break;
            case "chodniki": Chodniki(); break;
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
    static readonly float[][] AutaZblizenia = { new[] { 0f, 30 }, new[] { 1f, 150 }, new[] { 2f, 40 }, new[] { 3f, 210 }, new[] { 4f, 320 }, new[] { -1f, 30 }, new[] { -2f, 150 }, new[] { -2f, 320 } };
    void PokazAuta()
    {
        g.kamera.enabled = false; var z = AutaZblizenia[Mathf.Min(AutaZblizenia.Length - 1, (int)(t / 1.2f))]; Vector3 p; float kat, od = 5.2f; var kam = Camera.main;
        if (z[0] >= 0) { var d = Otoczenie.Dane.parking; int i = 0; while (d[i + 4] != z[0] || new Vector2(d[i] - 342, d[i + 2] - 88).magnitude > 260) i += 8; p = new Vector3(d[i], d[i + 1], d[i + 2]); kat = d[i + 3]; }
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

    bool skonczony;
    void Koniec()
    {
        if (skonczony) return; skonczony = true;
        if (nazwa is "bowl" or "polrura" or "pump" or "hopy" or "schody") Debug.Log($"[TEST {nazwa}] META najniżej {dno:0.0} m, najwyżej {szczyt:0.0} m względem płyty; tor {przejechane:0} m, poza torem {pozaTorem:0.0} s");
        if (nazwa == "ruchy") Debug.Log($"[TEST ruchy] META najszybsza zmiana kości {szarpMax:0} st./s: {szarpGdzie}");
        if (ruch != null) Debug.Log($"[TEST auto] META nadwozia {ruch.Length} aut: nurkowanie {nurk:0.0}, przysiad {przysiad:0.0}, na bok {bokiem:0.0} stopnia");
        Debug.Log($"[TEST {nazwa}] KONIEC t={t:0.0} vmax={vMax:0.0} upadki={upadki} loty={loty} fps={Time.frameCount / Time.timeSinceLevelLoad:0} graczy={g.siec.Ilu} poz={r.transform.position}");
        if (ileKadrow > 0) Debug.Log($"[TEST {nazwa}] META klatki {dtMin * 1000:0}-{dtMax * 1000:0} ms, v={r.Predkosc:0.0}, skok gracza w kadrze: średnio {sumaSkokow / ileKadrow:0.00} px, najwyżej {skok:0.0} px, w głąb {skokZ * 100:0.0} cm");
        Application.Quit();
    }
}
