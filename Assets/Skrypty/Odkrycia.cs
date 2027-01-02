using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Odkrywanie osiedla: plan jest zakryty mgłą, która znika tam, gdzie gracz był. Do znalezienia są nazwane miejsca,
/// hale w kanałach i ukryte skrzynie ze skarbami. Na odkryte miejsce na planie można się przenieść.
/// </summary>
public class Odkrycia : MonoBehaviour
{
    public Gra gra; public Pieszy pieszy; public Rower rower; public Kanaly kanaly; public Bazy bazy; public Plecak plecak; public Policja policja; public Parking parking; public TextAsset json; public Texture2D plan; public Mesh skrzynia, wieko; public Material material;
    const int N = 128, IleSkrzyn = 20; const float Widok = 42;
    public class Miejsce { public string nazwa; public Vector3 p; public float r; public bool hala, odkryte; }
    class Skrzynia { public Vector3 p; public Quaternion q; public bool otwarta; public float ruch; }
    public readonly List<Miejsce> Miejsca = new List<Miejsce>(); readonly List<Skrzynia> skrzynie = new List<Skrzynia>(); readonly byte[] odsloniete = new byte[N * N]; Texture2D mgla; Color32[] piksele; float[] rogi; float czas, zapis; bool zmiana; int ileOdslonietych; MaterialPropertyBlock blok;

    public bool Otwarta { get; private set; }
    public int Odkryte { get { int n = 0; foreach (var m in Miejsca) if (m.odkryte) n++; return n; } }
    public int OtwarteSkrzynie { get { int n = 0; foreach (var s in skrzynie) if (s.otwarta) n++; return n; } }
    public int IleSkrzynek => skrzynie.Count;
    public float Procent => 100f * ileOdslonietych / (N * N);
    public IEnumerable<Vector3> GdzieSkrzynie { get { foreach (var s in skrzynie) yield return s.p; } }
    Vector3 Gracz => pieszy.Auto ? pieszy.Auto.transform.position : rower.Pieszo ? pieszy.transform.position : rower.transform.position;
    float Kierunek => pieszy.Auto ? pieszy.Auto.transform.eulerAngles.y : (rower.Pieszo ? pieszy.transform : rower.transform).eulerAngles.y;

    void Start()
    {
        var d = DaneZycia.Wczytaj(json); rogi = d.mapa; blok = new MaterialPropertyBlock(); blok.SetColor(Parking.Kolor, Color.white); kanaly.Zbuduj();
        foreach (var m in d.miejsca) Miejsca.Add(new Miejsce { nazwa = m.nazwa, p = DaneZycia.NaZiemi(new Vector3(m.x, 0, m.z)), r = m.r });
        for (int i = 0; i < kanaly.Hale.Count; i++) Miejsca.Add(new Miejsce { nazwa = "Podziemna hala " + (i + 1), p = kanaly.Hale[i], r = 5, hala = true });
        Ukryj(d); mgla = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; piksele = new Color32[N * N]; Wczytaj(); Maluj(); Debug.Log($"[ODKRYCIA] miejsc {Miejsca.Count}, skrzyń {skrzynie.Count}");
    }

    /// <summary>Chowa skrzynie na trawie z dala od chodników, a kilka w halach pod ziemią.</summary>
    void Ukryj(DaneZycia d)
    {
        var los = new System.Random(77); var teren = Otoczenie.Dane; var chodniki = new Nawigacja(new DaneZycia.Siec { w = d.wezly, k = d.krawedzie });
        void WHali(int i) { float a = 6.28f * (float)los.NextDouble(); skrzynie.Add(new Skrzynia { p = kanaly.Hale[i] + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 4.6f, q = Quaternion.Euler(0, a * Mathf.Rad2Deg + 180, 0) }); }
        for (int i = 0; i < d.tuneleOsiedla; i += 4) WHali(i);
        for (int proba = 0; proba < 8000 && skrzynie.Count < IleSkrzyn; proba++)
        {
            int i = los.Next(d.naOsiedlu); float a = 6.28f * (float)los.NextDouble(), r = 9 + 16 * (float)los.NextDouble(); var p = new Vector3(d.wezly[2 * i] + Mathf.Cos(a) * r, 0, d.wezly[2 * i + 1] + Mathf.Sin(a) * r); if (!teren.Trawa(p.x, p.z)) continue;
            var n = chodniki.Punkty[chodniki.Najblizszy(p)]; if ((n - Nawigacja.Plasko(p)).magnitude < 8) continue; p.y = teren.Teren(p.x, p.z); if (Physics.CheckSphere(p + Vector3.up * 1.2f, .9f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) continue;
            bool blisko = false; foreach (var s in skrzynie) blisko |= (s.p - p).sqrMagnitude < 55 * 55; if (blisko || !Physics.Raycast(p + Vector3.up, Vector3.down, out var h, 2, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) continue;
            skrzynie.Add(new Skrzynia { p = h.point, q = Quaternion.FromToRotation(Vector3.up, h.normal) * Quaternion.Euler(0, 360 * (float)los.NextDouble(), 0) });
        }
        for (int i = d.tuneleOsiedla; i < kanaly.Hale.Count; i += 4) WHali(i);      // na końcu, żeby zapis otwartych skrzyń pasował do starych numerów
    }

    // ------------------------------------------------------------ odkrywanie

    void Update()
    {
        Rysuj(); Trawnik.Depcze = Gracz; if ((czas -= Time.deltaTime) > 0) return; czas = .25f; Vector3 p = Gracz; if (!Kanaly.Wewnatrz) Odslon(p);
        foreach (var m in Miejsca)
        {
            if (m.odkryte || m.hala != Kanaly.Wewnatrz) continue; Vector3 d = m.p - p; d.y = 0; if (d.sqrMagnitude > m.r * m.r) continue;
            m.odkryte = zmiana = true; gra.Nagroda("Odkryto: " + m.nazwa, 150); gra.Komunikat($"Odkryte miejsca: {Odkryte} z {Miejsca.Count}. N: plan osiedla", 4); Dzwiek.Graj("fanfara", p + Vector3.up, .5f); Debug.Log("[ODKRYCIA] " + m.nazwa);
        }
        if ((zapis -= .25f) > 0 || !zmiana) return; zapis = 5; zmiana = false; Zapisz();
    }

    void Odslon(Vector3 p)
    {
        float m = (rogi[2] - rogi[0]) / N; int ci = Mathf.FloorToInt((-p.x - rogi[0]) / m), cj = Mathf.FloorToInt((-p.z - rogi[1]) / m), r = Mathf.CeilToInt(Widok / m); bool nowe = false;
        for (int j = cj - r; j <= cj + r; j++) for (int i = ci - r; i <= ci + r; i++)
        {
            if (i < 0 || j < 0 || i >= N || j >= N || odsloniete[j * N + i] != 0 || (i - ci) * (i - ci) + (j - cj) * (j - cj) > r * r) continue; odsloniete[j * N + i] = 1; ileOdslonietych++; nowe = true;
        }
        if (nowe) { zmiana = true; Maluj(); }
    }

    /// <summary>Brzeg odsłoniętego obszaru jest miękki: przezroczystość to średnia z sąsiadów.</summary>
    void Maluj()
    {
        for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int s = 0, n = 0; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int x = i + a, y = j + b; if (x < 0 || y < 0 || x >= N || y >= N) continue; n++; s += odsloniete[y * N + x]; } piksele[j * N + i] = new Color32(44, 52, 62, (byte)(246 * (1 - s / (float)n))); }
        mgla.SetPixels32(piksele); mgla.Apply();
    }

    // ------------------------------------------------------------ skrzynie

    Skrzynia Obok(Vector3 p) { foreach (var s in skrzynie) if (!s.otwarta && (s.p - p).sqrMagnitude < 2.2f) return s; return null; }
    public string Podpowiedz(Vector3 p) => Obok(p) != null ? "E: otwórz skrzynię" : "";

    public bool Otworz(Vector3 p)
    {
        var s = Obok(p); if (s == null) return false; s.otwarta = zmiana = true; int i = skrzynie.IndexOf(s); var co = (Bazy.Surowiec)(new[] { 0, 5, 6, 4 }[i % 4]); int ile = co == Bazy.Surowiec.Deska ? 16 : co == Bazy.Surowiec.Cegla ? 12 : 3; bazy.Dodaj(co, ile); plecak.Wloz((Plecak.Rzecz)(Plecak.PierwszySkarb + i % Plecak.IleSkarbow)); gra.Nagroda("Skarb", 250);
        gra.Komunikat($"W skrzyni: {Bazy.NazwySurowcow[(int)co]} ({ile}). Skrzynie: {OtwarteSkrzynie} z {skrzynie.Count}", 4); Dzwiek.Graj("drewno", s.p, .8f, .7f); Dzwiek.Graj("fanfara", s.p, .7f, 1.2f); return true;
    }

    void Rysuj()
    {
        Vector3 oko = Camera.main.transform.position; foreach (var s in skrzynie)
        {
            if (s.otwarta) s.ruch = Mathf.MoveTowards(s.ruch, 1, Time.deltaTime * 2); if ((s.p - oko).sqrMagnitude > 70 * 70 || s.p.y < Otoczenie.Dane.Teren(s.p.x, s.p.z) - 3 != Kanaly.Wewnatrz) continue;
            var m = Matrix4x4.TRS(s.p, s.q, Vector3.one); Graphics.DrawMesh(skrzynia, m, material, 0, null, 0, blok); Graphics.DrawMesh(wieko, m * Matrix4x4.TRS(new Vector3(0, .38f, -.22f), Quaternion.Euler(-105 * Mathf.SmoothStep(0, 1, s.ruch), 0, 0), Vector3.one), material, 0, null, 0, blok);
        }
    }

    // ------------------------------------------------------------ plan

    public void Przelacz() => Otwarta = !Otwarta;
    public void Zamknij() => Otwarta = false;
    Vector2 NaPlanie(Vector3 p) => new Vector2((-p.x - rogi[0]) / (rogi[2] - rogi[0]), (-p.z - rogi[1]) / (rogi[3] - rogi[1]));

    /// <summary>Mały plan w rogu, obracany na północ; środek to gracz.</summary>
    public void RysujMaly(Rect r, GUIStyle ramka, Texture2D strzalka)
    {
        GUI.Box(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), GUIContent.none, ramka); Vector2 s = NaPlanie(Gracz); const float pol = .085f; var uv = new Rect(s.x - pol, s.y - pol, 2 * pol, 2 * pol); GUI.DrawTextureWithTexCoords(r, plan, uv); GUI.DrawTextureWithTexCoords(r, mgla, uv);
        void Punkt(Vector3 p, Color k, float w) { Vector2 q = NaPlanie(p) - s; if (Mathf.Abs(q.x) > pol || Mathf.Abs(q.y) > pol) return; GUI.color = k; GUI.DrawTexture(new Rect(r.center.x + q.x / pol * r.width / 2 - w / 2, r.center.y - q.y / pol * r.height / 2 - w / 2, w, w), Texture2D.whiteTexture); GUI.color = Color.white; }
        foreach (var m in Miejsca) if (!m.hala) Punkt(m.p, m.odkryte ? new Color(1, .8f, .2f) : new Color(1, 1, 1, .8f), 8);
        if (policja.Poscig) { foreach (var p in policja.ludzie) if (p.gameObject.activeSelf) Punkt(p.transform.position, new Color(.15f, .4f, 1), 9); if (policja.radiowoz.gameObject.activeSelf) Punkt(policja.radiowoz.transform.position, new Color(.15f, .4f, 1), 13); }
        foreach (var z in gra.Inni) Punkt(z.Miejsce, KolorGracza, 10);
        Strzalka(r.center, strzalka, 30);
    }

    void Strzalka(Vector2 c, Texture2D t, float w) { var stara = GUI.matrix; GUIUtility.RotateAroundPivot(Kierunek + 180, c * (Screen.height / 1080f)); GUI.DrawTexture(new Rect(c.x - w / 2, c.y - w / 2, w, w), t); GUI.matrix = stara; }

    static readonly Color KolorGracza = new Color(.35f, 1, .45f);

    /// <summary>Cały plan. Zwraca miejsce, które gracz wybrał do przeniesienia.</summary>
    public Miejsce RysujDuzy(float sz, GUIStyle ramka, GUIStyle maly, GUIStyle tabliczka, Texture2D strzalka)
    {
        const float w = 960; var r = new Rect(sz / 2 - w / 2 - 190, 60, w, w); GUI.Box(new Rect(r.x - 12, r.y - 12, w + 404, w + 24), GUIContent.none, ramka); GUI.DrawTexture(r, plan); GUI.DrawTexture(r, mgla); Miejsce wybrane = null; Vector2 mysz = Event.current.mousePosition;
        Vector2 Na(Vector3 p) { var q = NaPlanie(p); return new Vector2(r.x + q.x * w, r.yMax - q.y * w); }
        foreach (var m in Miejsca)
        {
            if (m.hala && !m.odkryte) continue; Vector2 c = Na(m.p); var k = new Rect(c.x - 9, c.y - 9, 18, 18); bool pod = k.Contains(mysz); GUI.color = m.odkryte ? m.hala ? new Color(.55f, .85f, 1) : new Color(1, .8f, .2f) : new Color(1, 1, 1, .75f); GUI.DrawTexture(k, Texture2D.whiteTexture); GUI.color = Color.white;
            if (!m.odkryte) { GUI.Label(new Rect(c.x - 20, c.y - 16, 40, 32), "?", ciemny ??= new GUIStyle(tabliczka) { normal = { textColor = Color.black } }); continue; }
            if (!m.hala || pod) { GUI.Label(new Rect(c.x - 149, c.y + 8, 300, 26), m.nazwa, ciemny ??= new GUIStyle(tabliczka) { normal = { textColor = Color.black } }); GUI.Label(new Rect(c.x - 150, c.y + 7, 300, 26), m.nazwa, tabliczka); }
            if (!m.hala && GUI.Button(k, GUIContent.none, GUIStyle.none)) wybrane = m;
        }
        foreach (var s in skrzynie) if (s.otwarta) { Vector2 c = Na(s.p); GUI.color = new Color(.6f, .35f, .15f); GUI.DrawTexture(new Rect(c.x - 5, c.y - 4, 10, 8), Texture2D.whiteTexture); GUI.color = Color.white; }
        if (gra.sluzba.Wezwany) { Vector2 c = Na(gra.sluzba.Cel); GUI.color = new Color(1, .25f, .2f); GUI.DrawTexture(new Rect(c.x - 11, c.y - 11, 22, 22), Texture2D.whiteTexture); GUI.color = Color.white; }
        if (!gra.sluzba.Trwa) foreach (var z in gra.Inni) { Vector2 c = Na(z.Miejsce); if (!r.Contains(c)) continue; GUI.color = KolorGracza; GUI.DrawTexture(new Rect(c.x - 8, c.y - 8, 16, 16), Texture2D.whiteTexture); GUI.color = Color.black; GUI.Label(new Rect(c.x - 149, c.y - 35, 300, 26), z.Nick, tabliczka); GUI.color = KolorGracza; GUI.Label(new Rect(c.x - 150, c.y - 36, 300, 26), z.Nick, tabliczka); GUI.color = Color.white; }
        Strzalka(Na(Gracz), strzalka, 38); float x = r.xMax + 20;
        if (gra.siec.Wlaczona)
        {
            var wykaz = gra.siec.Wykaz; var s = new System.Text.StringBuilder($"<b>Gracze na mapie: {gra.siec.Ilu + 1}</b>{(gra.boty.Ile > 0 ? $", boty: {gra.boty.Ile}" : "")}\n<size=20>Zielone kwadraty to inni z pokoju i boty.\n"); for (int i = 0; i < Mathf.Min(6, wykaz.Lista.Count); i++) { var p = wykaz.Lista[i]; s.Append($"\n{p.nazwa}{(p.zamkniety ? " (na hasło)" : "")}: <b>{p.graczy}</b>"); }
            GUI.Label(new Rect(x, 730, 370, 280), s.Append("</size>").ToString(), maly);
        }
        GUI.Label(new Rect(x, 70, 370, 900), $"<size=36><b>Plan osiedla</b></size>\n\nOdkryte miejsca: <b>{Odkryte}</b> z {Miejsca.Count}\nSkrzynie ze skarbami: <b>{OtwarteSkrzynie}</b> z {skrzynie.Count}\nPoznany teren: <b>{Procent:0}%</b>\n\n<size=22>Znak zapytania to miejsce,\nktórego jeszcze nie znasz.\nIdź tam i zobacz, co to jest.\n\nKliknij żółty punkt, żeby się\ntam przenieść.\n\nSkrzynie są schowane w trawie\ni pod ziemią.\n\nN: zamknij plan</size>", maly); return wybrane;
    }
    GUIStyle ciemny;

    // ------------------------------------------------------------ zapis

    void Zapisz()
    {
        if (!gra.Zapisuje) return; var b = new byte[N * N / 8]; for (int i = 0; i < odsloniete.Length; i++) if (odsloniete[i] != 0) b[i >> 3] |= (byte)(1 << (i & 7)); PlayerPrefs.SetString("mgla2", System.Convert.ToBase64String(b));
        PlayerPrefs.SetString("odkryte", string.Join(";", Miejsca.FindAll(m => m.odkryte).ConvertAll(m => m.nazwa))); var s = ""; foreach (var k in skrzynie) s += k.otwarta ? '1' : '0'; PlayerPrefs.SetString("skrzynie", s); PlayerPrefs.Save();
    }

    void Wczytaj()
    {
        if (!gra.Zapisuje) return; try { var b = System.Convert.FromBase64String(PlayerPrefs.GetString("mgla2", "")); if (b.Length == N * N / 8) for (int i = 0; i < odsloniete.Length; i++) if ((b[i >> 3] >> (i & 7) & 1) != 0) { odsloniete[i] = 1; ileOdslonietych++; } } catch (System.FormatException) { }      // uszkodzony zapis: mgła od nowa
        var o = new HashSet<string>(PlayerPrefs.GetString("odkryte", "").Split(';')); foreach (var m in Miejsca) m.odkryte = o.Contains(m.nazwa); var s = PlayerPrefs.GetString("skrzynie", ""); for (int i = 0; i < s.Length && i < skrzynie.Count; i++) if (s[i] == '1') { skrzynie[i].otwarta = true; skrzynie[i].ruch = 1; }
    }
}
