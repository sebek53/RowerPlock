using System.IO;
using UnityEngine;

/// <summary>
/// Testy automatyczne: RowerPlock.exe -test nazwa -zrzuty folder.
/// Skrypt steruje rowerem jak gracz, zapisuje telemetrię do logu i zrzuty ekranu.
/// </summary>
public class Test
{
    readonly Gra g; readonly string nazwa, folder; readonly float koniec; readonly float[] zrzuty;
    float t, logCzas; int nrZrzutu, indeks, upadki, loty; float vMax, vMin = 99; Rower r => g.rower;

    Test(Gra g, string n, string f)
    {
        this.g = g; nazwa = n; folder = f;
        (koniec, zrzuty) = n switch
        {
            "trzymaj" => (7f, new[] { 4f }),
            "skret" => (10f, new[] { 3f, 6f, 9f }),
            "ulica" => (9f, new[] { 0.6f, 3f, 5.5f, 7f }),
            "wieza" => (9f, new[] { 0.5f, 2.2f, 2.8f, 3.1f, 3.4f, 3.8f, 4.4f }),
            "quarter" => (13f, new[] { 1f, 5.0f, 5.5f, 6f, 6.5f, 7f }),
            "salto" => (9f, new[] { 2.6f, 2.9f, 3.1f, 3.3f, 3.5f, 4.2f }),
            "gora" => (55f, new[] { 0.5f, 4f, 8f, 14f, 20f, 28f, 36f }),
            "upadek" => (10f, new[] { 2.6f, 2.9f, 3.1f, 3.4f, 4.2f, 6f }),
            "auto" => (14f, new[] { 3f, 7f, 10f, 13f }),
            "klawisze" => (14f, new[] { 13f }),
            _ => (6f, new[] { 1f })
        };
        switch (n)
        {
            case "ulica": g.Teleport(0); break;
            case "wieza": case "salto": case "trzymaj": g.Teleport(2); break;
            case "quarter": g.Postaw(new Vector3(-19.4f, 0.3f, 97), 0); break;
            case "gora": g.Teleport(3); break;
            case "auto": g.Postaw(new Vector3(1.35f, 0.3f, 15), 90); break;
            case "skret": g.Postaw(new Vector3(-10, 0.3f, 90), 0); break;
            case "upadek": g.Postaw(new Vector3(-12, 0.3f, 122), 270); break;
        }
        r.Upadek += v => { upadki++; Debug.Log($"[TEST {nazwa}] t={t:0.00} UPADEK v={v.magnitude:0.0} rot={r.transform.eulerAngles} N={r.NormalnaPodloza} poz={r.transform.position}"); };
        r.Wyladowal += c => { if (c > .3f) loty++; Debug.Log($"[TEST {nazwa}] t={t:0.00} LADOWANIE lot={c:0.00} {g.OstatniLot}"); };
    }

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
        if (t > koniec) Koniec();

        var w = new Polecenia();
        switch (nazwa)
        {
            case "ulica":
                w.gaz = t < 6.5f ? 1 : 0; w.hamulec = t > 7.2f ? 1 : 0; w.skok = t > 3.6f && t < 4f; w.manual = t > 5 && t < 6.4f;
                break;
            case "trzymaj": w.gaz = w.pochyl = t < 5.5f ? 1 : 0; g.OdblokujTriki(ref w, w.pochyl, 0); break;
            case "skret": w.gaz = t < 8 ? 0.6f : 0; w.skret = t < 2 ? 0 : t < 5 ? 1 : -1; break;
            case "wieza": w.gaz = t < 2.0f ? 1 : 0; break;
            case "salto":
                w.gaz = t < 2.2f ? 1 : 0; w.skok = r.NaZiemi && t > 1.8f && r.transform.position.z > 111.6f;
                if (!r.NaZiemi && t > 2) { obrot += Mathf.Abs(r.transform.InverseTransformDirection(r.Cialo.angularVelocity).x) * Mathf.Rad2Deg * Time.deltaTime; if (obrot < 265) w.pochyl = -1; }
                break;
            case "quarter": w.gaz = r.transform.position.z < 124 && t < 6 ? 1 : 0; w.sprint = true; break;
            case "upadek": w.gaz = 1; w.sprint = true; break;
            case "gora": w = Pilot(); break;
        }
        return w;
    }
    float obrot;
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
        Debug.Log($"[TEST {nazwa}] KONIEC t={t:0.0} vmax={vMax:0.0} upadki={upadki} loty={loty} fps={Time.frameCount / Time.realtimeSinceStartup:0} poz={r.transform.position}");
        Application.Quit();
    }
}
