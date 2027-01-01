using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plecak i latarka. Drobne rzeczy leżą na osiedlu i w kanałach, a gracz na piechotę zbiera je, przechodząc obok.
/// Baterie zasilają latarkę, jabłka dodają sił, butelki można wymienić na baterię, a skarby tworzą kolekcję.
/// </summary>
public class Plecak : MonoBehaviour
{
    public enum Rzecz { Bateria, Jablko, Butelka, Moneta, Klucz, Kompas, Zegarek, Resorak, Krysztal }
    public static readonly string[] Nazwy = { "Bateria", "Jabłko", "Butelka", "Stara moneta", "Zardzewiały klucz", "Kompas", "Zegarek", "Resorak", "Kryształ" };
    static readonly string[] Opisy = { "ładuje latarkę", "dodaje sił", "3 sztuki: bateria", "skarb", "skarb", "skarb", "skarb", "skarb", "skarb" };
    public const int PierwszySkarb = (int)Rzecz.Moneta, Butelek = 3;

    public Pieszy pieszy; public Gra gra; public Kanaly kanaly; public Bazy bazy; public Policja policja; public TextAsset json; public Mesh[] modele; public Material material; public GameObject[] naPlecach, wDloni;
    const int NaGorze = 90; const float Siega = 1.1f, Widac = 45, CzasBaterii = 240, Przybywa = 300, Slaba = .35f;
    class Lezy { public Vector3 p; public int co; public float wroci; public bool podZiemia; }
    readonly List<Lezy> lezace = new List<Lezy>(); readonly int[] mam = new int[Nazwy.Length]; MaterialPropertyBlock blok; bool byloPodZiemia; static readonly int Poz = Shader.PropertyToID("_Latarka"), Kier = Shader.PropertyToID("_LatarkaKier"); float zapis;

    public bool Otwarty { get; private set; }
    public bool Swieci { get; private set; }
    /// <summary>Stan baterii 0-1. Pusta nie gaśnie całkiem, tylko świeci słabo.</summary>
    public float Bateria { get; private set; } = 1;
    public int Ile(Rzecz r) => mam[(int)r];
    public int Skarby { get { int n = 0; for (int i = PierwszySkarb; i < mam.Length; i++) if (mam[i] > 0) n++; return n; } }
    public static int IleSkarbow => Nazwy.Length - PierwszySkarb;
    public int Lezacych => lezace.Count;

    void Start()
    {
        blok = new MaterialPropertyBlock(); blok.SetColor(Parking.Kolor, Color.white); kanaly.Zbuduj(); var d = DaneZycia.Wczytaj(json); var los = new System.Random(58); float L(float a, float b) => a + (b - a) * (float)los.NextDouble(); var teren = Otoczenie.Dane;
        int Losuj(bool dol) { float x = L(0, 1); return dol ? x < .30f ? 0 : x < .42f ? 2 : x < .62f ? (int)Rzecz.Krysztal : x < .74f ? 3 : x < .84f ? 4 : x < .92f ? 5 : 6 : x < .14f ? 0 : x < .42f ? 1 : x < .74f ? 2 : x < .84f ? 3 : x < .92f ? 7 : x < .96f ? 6 : 4; }
        for (int proba = 0; proba < 5000 && lezace.Count < NaGorze; proba++)
        {
            int i = los.Next(d.wezly.Length / 2); float a = L(0, 6.28f), r = L(1, 6); var p = new Vector3(d.wezly[2 * i] + Mathf.Cos(a) * r, 0, d.wezly[2 * i + 1] + Mathf.Sin(a) * r); p.y = teren.Teren(p.x, p.z); bool blisko = false; foreach (var z in lezace) blisko |= (z.p - p).sqrMagnitude < 20 * 20;
            if (blisko || Physics.CheckSphere(p + Vector3.up * 1.1f, .8f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) || !Physics.Raycast(p + Vector3.up, Vector3.down, out var h, 2, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) continue; lezace.Add(new Lezy { p = h.point, co = Losuj(false) });
        }
        for (int i = 0; i < kanaly.Hale.Count; i++) for (int j = 0; j < 3; j++) { float a = L(0, 6.28f), r = L(1.5f, 4); lezace.Add(new Lezy { p = kanaly.Hale[i] + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), co = Losuj(true), podZiemia = true }); }
        for (int i = 1; i < kanaly.Skrytki.Count; i += 4) { var q = kanaly.Siec.Punkty[kanaly.Siec.Najblizszy(kanaly.Skrytki[i])]; var p = Vector3.Lerp(kanaly.Skrytki[i], new Vector3(q.x, kanaly.Skrytki[i].y, q.y), .45f); lezace.Add(new Lezy { p = p, co = Losuj(true), podZiemia = true }); }
        Wczytaj(); foreach (var g in wDloni) g.SetActive(false); Debug.Log($"[PLECAK] rzeczy {lezace.Count}, skarbów {Skarby}");
    }

    // ------------------------------------------------------------ zbieranie i używanie

    public void Wloz(Rzecz r, int ile = 1)
    {
        bool nowy = (int)r >= PierwszySkarb && mam[(int)r] == 0; mam[(int)r] += ile; if (!nowy) { gra.Komunikat($"Do plecaka: {Nazwy[(int)r]} ({mam[(int)r]})", 2); Zapisz(); return; }
        gra.Nagroda("Nowy skarb: " + Nazwy[(int)r], 200); gra.Komunikat(Skarby == IleSkarbow ? "Masz całą kolekcję skarbów! +1500" : $"Kolekcja skarbów: {Skarby} z {IleSkarbow}. K: plecak", 4); if (Skarby == IleSkarbow) gra.Nagroda("Cała kolekcja skarbów", 1500); Zapisz();
    }

    /// <summary>Kliknięcie rzeczy w plecaku.</summary>
    public bool Uzyj(Rzecz r)
    {
        if (r == Rzecz.Butelka && Ile(r) >= Butelek) { mam[(int)r] -= Butelek; mam[0]++; gra.Komunikat("Butelki oddane: masz nową baterię"); }
        else if (r == Rzecz.Bateria && Ile(r) > 0) { mam[0]--; Bateria = 1; gra.Komunikat("Latarka naładowana"); }
        else if (r == Rzecz.Jablko && Ile(r) > 0) { mam[1]--; pieszy.Odpocznij(); gra.Komunikat("Masz znowu pełno sił"); }
        else return false;
        Dzwiek.Graj("szelest", pieszy.transform.position, .5f); Zapisz(); return true;
    }

    public void Latarka() { Swieci = !Swieci; Dzwiek.Graj("zapalka", pieszy.transform.position, .4f, Swieci ? 1.3f : 1); }
    public void Przelacz() => Otwarty = !Otwarty;
    public void Zamknij() => Otwarty = false;

    void Update()
    {
        // Pod ziemią latarka włącza się sama, a na górze gaśnie
        if (Kanaly.Wewnatrz != byloPodZiemia) { byloPodZiemia = Kanaly.Wewnatrz; if (Swieci != byloPodZiemia) Latarka(); if (byloPodZiemia) gra.Komunikat("L: latarka   K: plecak", 4); }
        float dt = Time.deltaTime, moc = Bateria > 0 ? 1 : Slaba; if (Swieci) { float byla = Bateria; Bateria = Mathf.Max(0, Bateria - dt / CzasBaterii); if (byla > 0 && Bateria == 0) gra.Komunikat(Ile(Rzecz.Bateria) > 0 ? "Bateria pada. K: włóż nową" : "Bateria pada. Poszukaj nowej", 4); }
        Transform kam = Camera.main.transform; Vector3 ja = pieszy.transform.position, k = kam.forward; k.y = Mathf.Clamp(k.y, -.35f, .25f); k.Normalize(); bool pieszo = pieszy.Aktywny && !pieszy.Auto; if (!pieszo) Otwarty = false;
        Shader.SetGlobalVector(Poz, (Vector4)(ja + Vector3.up * 1.05f + k * .35f) + new Vector4(0, 0, 0, Swieci && pieszo ? moc : 0)); Shader.SetGlobalVector(Kier, k); if (Kanaly.Wewnatrz) RenderSettings.ambientLight = Kanaly.Polmrok * (Swieci ? 1 + 1.5f * moc : 1);
        foreach (var g in wDloni) if (g.activeSelf != (Swieci && pieszo)) g.SetActive(Swieci && pieszo);
        foreach (var z in lezace)
        {
            if (z.wroci > 0) { z.wroci -= dt; continue; } if (z.podZiemia != Kanaly.Wewnatrz || (z.p - kam.position).sqrMagnitude > Widac * Widac) continue;
            float f = Time.time * 1.6f + z.p.x; Graphics.DrawMesh(modele[z.co], Matrix4x4.TRS(z.p + Vector3.up * (.16f + .05f * Mathf.Sin(f * 1.4f)), Quaternion.Euler(0, f * 40, 0), Vector3.one * 1.7f), material, 0, null, 0, blok);
            if (!pieszo || kanaly.Trwa || policja.Trzyma || (z.p - ja).sqrMagnitude > Siega * Siega) continue; z.wroci = Przybywa; Dzwiek.Graj("kapsel", z.p, .5f, 1.1f); Wloz((Rzecz)z.co);
        }
        if ((zapis += dt) > 15) { zapis = 0; if (Swieci) Zapisz(); }
    }

    /// <summary>Najbliższa leżąca rzecz na poziomie gracza (testy).</summary>
    public Vector3? Najblizsza(Vector3 p) { Vector3? n = null; float d = float.MaxValue; foreach (var z in lezace) if (z.wroci <= 0 && z.podZiemia == Kanaly.Wewnatrz && (z.p - p).sqrMagnitude < d) { d = (z.p - p).sqrMagnitude; n = z.p; } return n; }

    // ------------------------------------------------------------ okno

    public void RysujWskaznik(float sz, GUIStyle maly)
    {
        if (!Swieci) return; GUI.Label(new Rect(sz - 330, 862, 300, 34), "Latarka", maly); GUI.color = new Color(0, 0, 0, .5f); GUI.DrawTexture(new Rect(sz - 220, 872, 190, 14), Texture2D.whiteTexture); GUI.color = Bateria > .2f ? new Color(1, .85f, .35f) : new Color(1, .35f, .25f); GUI.DrawTexture(new Rect(sz - 218, 874, 186 * Bateria, 10), Texture2D.whiteTexture); GUI.color = Color.white;
    }

    public void Rysuj(float sz, GUIStyle ramka, GUIStyle maly, GUIStyle przycisk)
    {
        float x = sz / 2 - 480, y = 170; for (int i = 0; i < 3; i++) GUI.Box(new Rect(x, y, 960, 740), GUIContent.none, ramka); GUI.Label(new Rect(x + 30, y + 16, 900, 50), $"<size=36><b>Plecak</b></size>   skarby: {Skarby} z {IleSkarbow}", maly);
        for (int i = 0; i < Nazwy.Length; i++)
        {
            var r = new Rect(x + 30 + i % 3 * 305, y + 85 + i / 3 * 132, 290, 120); bool jest = mam[i] > 0, uzywalne = i < PierwszySkarb && mam[i] >= (i == (int)Rzecz.Butelka ? Butelek : 1); GUI.color = jest ? Color.white : new Color(1, 1, 1, .45f);
            if (GUI.Button(r, GUIContent.none, uzywalne ? przycisk : ramka) && uzywalne) Uzyj((Rzecz)i); GUI.Label(new Rect(r.x + 14, r.y + 10, 270, 100), $"<b>{(jest || i < PierwszySkarb ? Nazwy[i] : "???")}</b>\n<size=20>{(uzywalne ? "Kliknij: " : "")}{Opisy[i]}</size>\n<b>{mam[i]}</b>", maly); GUI.color = Color.white;
        }
        var w = ""; for (int i = 0; i < Bazy.NazwySurowcow.Length; i++) w += $"{Bazy.NazwySurowcow[i]} <b>{bazy.Mam((Bazy.Surowiec)i)}</b>{(i == 3 ? "\n" : "      ")}";
        GUI.Label(new Rect(x + 30, y + 495, 900, 220), $"<b>Na budowę bazy</b>\n{w}\n\n<size=22>Bateria latarki: {Bateria * 100:0}%      L: włącz albo zgaś latarkę      K: zamknij plecak</size>", maly);
    }

    // ------------------------------------------------------------ zapis

    void Zapisz() { if (!gra.Zapisuje) return; PlayerPrefs.SetString("plecak", string.Join(",", mam)); PlayerPrefs.SetFloat("bateria", Bateria); PlayerPrefs.Save(); }
    void Wczytaj() { if (!gra.Zapisuje) return; Bateria = Mathf.Clamp01(PlayerPrefs.GetFloat("bateria", 1)); var m = PlayerPrefs.GetString("plecak", "").Split(','); for (int i = 0; i < m.Length && i < mam.Length; i++) if (int.TryParse(m[i], out int n)) mam[i] = Mathf.Max(0, n); }
}
