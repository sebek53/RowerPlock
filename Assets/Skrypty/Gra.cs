using System.Collections.Generic;
using UnityEngine;

/// <summary>Wejście gracza, punkty za triki, pomiar zjazdu, powrót po upadku i ekran.</summary>
[DefaultExecutionOrder(-50)]
public class Gra : MonoBehaviour
{
    public Rower rower; public Jezdziec jezdziec; public Kamera kamera;
    public string[] nazwyStartow; public Vector3[] starty; public float[] katy; public Vector3[] zjazd;

    // Punkty i triki
    int punkty, rekord; string trik = ""; float trikCzas;
    Vector3 obrotyLotu; float szczytLotu, ziemiaLotu; Vector3 poczatekLotu; int oczekujace; string oczekujacyTrik; float oczekujCzas;
    float czasManuala;
    // Zjazd na czas
    bool wZjezdzie; float czasZjazdu, najlepszy; string komunikat = ""; float komunikatCzas;
    // Bezpieczne miejsce powrotu
    struct Miejsce { public Vector3 p; public float kat; }
    readonly Queue<Miejsce> bezpieczne = new Queue<Miejsce>(); float zapisCzas, upadekCzas;
    bool pionWolny, bokWolny;
    bool pomoc = true; GUIStyle duzy, sredni, maly, ramka; Texture2D tlo, pasek;
    Test test;

    void Start()
    {
        rekord = PlayerPrefs.GetInt("rekordPkt", 0); najlepszy = PlayerPrefs.GetFloat("zjazdCzas", 0);
        rower.Upadek += _ => { upadekCzas = 0; oczekujace = 0; trik = "UPADEK"; trikCzas = 1.6f; if (wZjezdzie) Komunikat("Upadek. Czas leci dalej."); };
        rower.Wybicie += () => { obrotyLotu = Vector3.zero; poczatekLotu = rower.transform.position; szczytLotu = ziemiaLotu = poczatekLotu.y; };
        rower.Wyladowal += Ocen;
        Teleport(1);
        test = Test.ZArgumentow(this);
        if (test != null) pomoc = false;
    }

    public void Teleport(int i)
    {
        wZjezdzie = false;
        Postaw(starty[i], katy[i]);
        Komunikat(nazwyStartow[i]);
    }

    public void Postaw(Vector3 p, float kat)
    {
        if (rower.Rozbity) jezdziec.Wstan();
        if (Physics.Raycast(p + Vector3.up * 1.0f, Vector3.down, out var h, 6f, ~((1 << 8) | (1 << 9) | (1 << 2)))) p = h.point;
        rower.Ustaw(p + Vector3.up * 0.03f, Quaternion.Euler(0, kat, 0));
        kamera.Przeskocz(); bezpieczne.Clear(); oczekujace = 0;
    }

    void Update()
    {
        if (test != null) { var p = test.Krok(); if (test.Reczny) Wejscie(); else rower.we = p; } else Wejscie();
        float dt = Time.deltaTime;
        trikCzas -= dt; komunikatCzas -= dt;

        if (rower.Rozbity)
        {
            upadekCzas += dt;
            if (upadekCzas > 3.2f) Wroc();
            return;
        }
        if (rower.transform.position.y < -8) Teleport(1);

        if (!rower.NaZiemi)
        {
            obrotyLotu += rower.transform.InverseTransformDirection(rower.Cialo.angularVelocity) * Mathf.Rad2Deg * dt;
            szczytLotu = Mathf.Max(szczytLotu, rower.transform.position.y);
        }
        else if (oczekujace > 0 && (oczekujCzas -= dt) <= 0)
        {
            // Punkty dopiero, gdy po lądowaniu postać utrzyma się na rowerze
            punkty += oczekujace; trik = $"{oczekujacyTrik}   +{oczekujace}"; trikCzas = 2.6f; oczekujace = 0;
            if (punkty > rekord) { rekord = punkty; if (test == null) PlayerPrefs.SetInt("rekordPkt", rekord); }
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

    void Wejscie()
    {
        var w = new Polecenia
        {
            skret = Input.GetAxis("Horizontal"),
            gaz = Mathf.Max(0, Input.GetAxis("Vertical")), hamulec = Mathf.Max(0, -Input.GetAxis("Vertical")),
            pochyl = Input.GetAxis("Vertical"),
            beczka = (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0),
            sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.JoystickButton1),
            skok = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton0),
            manual = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.JoystickButton2)
        };
        OdblokujTriki(ref w, Input.GetAxisRaw("Vertical"), Input.GetAxisRaw("Horizontal"));
        rower.we = w;
        if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.JoystickButton3)) Wroc();
        for (int i = 0; i < starty.Length; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Teleport(i);
        if (Input.GetKeyDown(KeyCode.C)) kamera.Zmien();
        if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.Tab)) pomoc = !pomoc;
        if (Input.GetKeyDown(KeyCode.T)) { rower.asysta = !rower.asysta; Komunikat(rower.asysta ? "Pomoc w locie włączona" : "Pomoc w locie wyłączona"); }
        if (Input.GetKeyDown(KeyCode.F11)) Screen.fullScreen = !Screen.fullScreen;
        if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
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

    void Wroc()
    {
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

    void Komunikat(string s, float t = 2.5f) { komunikat = s; komunikatCzas = t; }

    void OnGUI()
    {
        if (duzy == null)
        {
            tlo = Kolor(new Color(0.03f, 0.05f, 0.08f, 0.62f)); pasek = Kolor(new Color(1f, 0.55f, 0.1f));
            duzy = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            sredni = new GUIStyle(duzy); maly = new GUIStyle(GUI.skin.label) { wordWrap = false, richText = true };
            ramka = new GUIStyle { normal = { background = tlo } };
        }
        float s = Screen.height / 1080f, sz = Screen.width / s;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        duzy.fontSize = 62; sredni.fontSize = 34; maly.fontSize = 25;

        GUI.Box(new Rect(sz - 330, 930, 300, 120), GUIContent.none, ramka);
        GUI.Label(new Rect(sz - 330, 925, 300, 85), $"{rower.Cialo.linearVelocity.magnitude * 3.6f:0}", duzy);
        GUI.Label(new Rect(sz - 330, 1000, 300, 45), "km/h", sredni);
        GUI.Box(new Rect(30, 25, 330, 92), GUIContent.none, ramka);
        GUI.Label(new Rect(48, 30, 310, 42), $"<b>Punkty: {punkty}</b>", maly);
        GUI.Label(new Rect(48, 68, 310, 42), $"Rekord: {rekord}", maly);
        if (wZjezdzie) Cien(new Rect(sz / 2 - 200, 25, 400, 80), $"{czasZjazdu:0.00} s", duzy, Color.white);
        if (trikCzas > 0) Cien(new Rect(sz / 2 - 700, 210, 1400, 80), trik, duzy, trik == "UPADEK" ? new Color(1, .35f, .25f) : new Color(1, .8f, .25f));
        if (komunikatCzas > 0) Cien(new Rect(sz / 2 - 600, 130, 1200, 60), komunikat, sredni, Color.white);
        if (rower.Ladowanie > 0.02f)
        {
            GUI.DrawTexture(new Rect(sz / 2 - 130, 1000, 260, 16), tlo);
            GUI.DrawTexture(new Rect(sz / 2 - 128, 1002, 256 * rower.Ladowanie, 12), pasek);
        }
        if (!pomoc) { GUI.Label(new Rect(35, 1030, 500, 40), "H: sterowanie", maly); return; }
        GUI.Box(new Rect(30, 480, 690, 570), GUIContent.none, ramka);
        GUI.Label(new Rect(55, 490, 660, 560),
            "<b>JAZDA</b>\n<b>W</b> pedałuj     <b>Shift</b> sprint     <b>S</b> hamuj, potem cofaj\n<b>A / D</b> skręt     <b>Ctrl</b> jazda na tylnym kole\n" +
            "<b>Spacja</b> przytrzymaj i puść: skok\n\n<b>W POWIETRZU</b>\n<b>S</b> salto w tył     <b>W</b> salto w przód (wciśnij w locie)\n<b>A / D</b> obrót     <b>Q / E</b> beczka\n" +
            "Puść klawisze przed lądowaniem, rower się wyrówna.\n\n<b>MIEJSCA</b>\n<b>1</b> ul. Dąbrówki     <b>2</b> skatepark\n<b>3</b> wieża startowa     <b>4</b> góra, zjazd na czas\n\n" +
            "<b>R</b> powrót     <b>C</b> kamera     <b>T</b> pomoc w locie\n<b>H</b> ukryj     <b>F11</b> pełny ekran     <b>Esc</b> wyjście", maly);
        GUI.Label(new Rect(sz - 560, 20, 540, 40), "Mapa: © OpenStreetMap contributors (ODbL)", maly);
    }

    static void Cien(Rect r, string t, GUIStyle s, Color k)
    {
        s.normal.textColor = new Color(0, 0, 0, .75f); GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), t, s);
        s.normal.textColor = k; GUI.Label(r, t, s); s.normal.textColor = Color.white;
    }

    static Texture2D Kolor(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
}
