using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Testy automatyczne: RowerPlock.exe -test nazwa -zrzuty folder.
/// Skrypt steruje rowerem jak gracz, zapisuje telemetrię do logu i zrzuty ekranu.
/// </summary>
public class Test
{
    readonly Gra g; readonly string nazwa, folder; readonly float koniec; readonly float[] zrzuty;
    float t, logCzas; int nrZrzutu, indeks, upadki, loty; float vMax; Rower r => g.rower;

    Test(Gra g, string n, string f)
    {
        this.g = g; nazwa = n; folder = f;
        (koniec, zrzuty) = n switch
        {
            "trzymaj" => (7f, new[] { 4f }),
            "prosto" => (OdcinekProsto * g.starty.Length, new[] { 4f }),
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
            case "wieza": case "salto": case "trzymaj": g.Teleport(5); break;
            case "quarter": g.Postaw(P(-19.4f, 97), 0); break;
            case "gora": g.Teleport(6); break;
            case "auto": var au = Object.FindObjectsByType<Ruch>()[0]; g.Postaw(au.Punkt(au.S + 60), 90); break;
            case "siec": g.Teleport(4); g.siec.Dolacz(Arg("-nick", "Test"), Arg("-pokoj", "test-lokalny")); break;
            case "menu": g.OtworzMenu(true); break;
            case "bok": g.Postaw(P(-10, 90), 0); break;
            case "skret": g.Postaw(P(-10, 90), 0); break;
            case "upadek": g.Postaw(P(-12, 122), 270); break;
        }
        if (int.TryParse(Arg("-pojazd", ""), out int typ)) g.UstawPojazd((Typ)typ);
        r.Upadek += v => { upadki++; Debug.Log($"[TEST {nazwa}] t={t:0.00} UPADEK v={v.magnitude:0.0} rot={r.transform.eulerAngles} N={r.NormalnaPodloza} poz={r.transform.position}"); };
        r.Wyladowal += c => { if (c > .3f) loty++; Debug.Log($"[TEST {nazwa}] t={t:0.00} LADOWANIE lot={c:0.00} {g.OstatniLot}"); };
    }

    /// <summary>Punkt w układzie skateparku przeniesiony na mapę osiedla.</summary>
    Vector3 P(float x, float z) => g.przesuniecie + new Vector3(x, 0.3f, z);
    float Z => r.transform.position.z - g.przesuniecie.z;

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
        if (nazwa == "bok")
        {
            // Zdjęcia postawy z bliska: stojąc, w czasie odpychania i w skoku
            g.kamera.enabled = false; var kam = Camera.main.transform; Vector3 c = r.transform.position + Vector3.up * .8f, od = Quaternion.Euler(0, r.transform.eulerAngles.y, 0) * new Vector3(2.4f, .25f, 1.1f);
            kam.SetPositionAndRotation(c + od, Quaternion.LookRotation(-od)); kam.GetComponent<Camera>().fieldOfView = 48;
        }
        if (t > koniec) Koniec();

        var w = new Polecenia();
        switch (nazwa)
        {
            case "ulica":
                w.gaz = t < 6.5f ? 1 : 0; w.hamulec = t > 7.2f ? 1 : 0; w.skok = t > 3.6f && t < 4f; w.manual = t > 5 && t < 6.4f;
                break;
            case "trzymaj": w.gaz = w.pochyl = t < 5.5f ? 1 : 0; g.OdblokujTriki(ref w, w.pochyl, 0); break;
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
    const float OdcinekProsto = 7; int odcinek = -1; float katStartu, logProsto; Vector3 startProsto;
    float obrot;
    public bool BezNapisow => nazwa == "widoki" || nazwa == "bok" || Arg("-czysto", "") != "";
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
        Debug.Log($"[TEST {nazwa}] KONIEC t={t:0.0} vmax={vMax:0.0} upadki={upadki} loty={loty} fps={Time.frameCount / Time.timeSinceLevelLoad:0} graczy={g.siec.Ilu} poz={r.transform.position}");
        Application.Quit();
    }
}
