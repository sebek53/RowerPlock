using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Rozmowy graczy z jednego pokoju. W pokoju otwartym, do którego może wejść każdy, są tylko gotowe zdania.
/// Własny tekst działa w pokoju na hasło, czyli między znajomymi. Odbiorca sprawdza to samo co nadawca.
/// Wiadomość z wulgaryzmem nie wychodzi, a za kolejne czat blokuje się sam na coraz dłużej.
/// </summary>
public class Czat
{
    /// <summary>W sieci idzie numer zdania, więc nowe zdania wolno tylko dopisywać na końcu.</summary>
    public static readonly string[] Gotowe = { "Cześć!", "Jeździmy razem?", "Chodź za mną", "Gdzie jesteś?", "Ścigamy się?", "Gramy w piłkę?", "Uwaga, policja!", "Tak", "Nie", "Pa!" };
    public const int MaxZnakow = 80; const int MaxLinii = 40, Widoczne = 7; const float Swieze = 14, Dymek = 7;

    class Linia { public Zdalny kto; public string id, nick, tresc; public float czas; }
    /// <summary>Kto ile już napisał: zapas wiadomości odnawia się z czasem, więc nie da się zasypać innych.</summary>
    class Nadawca { public float zapas = 4, kiedy; public readonly HashSet<int> numery = new HashSet<int>(); }

    readonly Siec siec; readonly List<Linia> linie = new List<Linia>(); readonly Dictionary<string, Nadawca> nadawcy = new Dictionary<string, Nadawca>(); readonly HashSet<string> wyciszeni = new HashSet<string>();
    Nadawca ja = new Nadawca(); string tekst = ""; int klatka; bool naKoniec; string uwaga = "";
    public bool Otwarty { get; private set; }
    public bool Wylaczony { get; private set; } = PlayerPrefs.GetInt("bezCzatu", 0) == 1;

    public Czat(Siec siec) => this.siec = siec;
    static float Teraz => Time.realtimeSinceStartup;

    public void Otworz() { Otwarty = naKoniec = true; klatka = Time.frameCount; tekst = uwaga = ""; }
    public void Zamknij() { if (!Otwarty) return; Otwarty = false; GUIUtility.keyboardControl = 0; }

    /// <summary>Nowy pokój to nowa rozmowa.</summary>
    public void Wyczysc() { linie.Clear(); nadawcy.Clear(); wyciszeni.Clear(); ja = new Nadawca(); Zamknij(); }
    public void Zapomnij(string id) { nadawcy.Remove(id); foreach (var l in linie) if (l.id == id) l.kto = null; }

    static bool Wolno(Nadawca n)
    {
        float t = Teraz; n.zapas = Mathf.Min(4, n.zapas + (t - n.kiedy) / 1.5f); n.kiedy = t; if (n.zapas < 1) return false; n.zapas--; return true;
    }

    // ------------------------------------------------------------ treść

    static readonly Regex Adres = new Regex(@"\S+@\S+|https?:\S*|www\.\S*|\b[\w-]+\.(pl|com|net|org|eu|gg|io|me|tv|be|ly|app|ru)\b\S*", RegexOptions.IgnoreCase);
    static readonly Regex Numer = new Regex(@"\d(?:[ .\-/()]*\d){6,}");

    /// <summary>Zakrywa adresy i numery telefonów, usuwa znaki sterujące i znaczniki.</summary>
    public static string Czysty(string s)
    {
        var b = new System.Text.StringBuilder(); foreach (char c in s ?? "") if (b.Length < MaxZnakow && !char.IsSurrogate(c)) b.Append(char.IsControl(c) ? ' ' : c == '<' ? '‹' : c == '>' ? '›' : c);
        string w = Adres.Replace(b.ToString(), "***"); return Numer.Replace(w, "***").Trim();
    }

    // ------------------------------------------------------------ kary

    /// <summary>Blokada w minutach za kolejne przewinienia. Pierwsze to ostrzeżenie. Po dobie bez nowych liczy się od początku.</summary>
    static readonly int[] Kary = { 0, 1, 5, 30 }; const int Doba = 86400, ProbZalewu = 6;
    int przewinienia = PlayerPrefs.GetInt("czatKary", 0), zaSzybko; long koniecKary = Liczba("czatDo"), ostatnie = Liczba("czatOstatnie");
    static long Zegar => System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    static long Liczba(string klucz) => long.TryParse(PlayerPrefs.GetString(klucz, "0"), out long l) ? l : 0;

    /// <summary>Ile sekund blokady zostało. Zmiana pokoju ani ponowne uruchomienie gry jej nie skraca.</summary>
    public int Blokada => (int)System.Math.Max(0, System.Math.Min(koniecKary - Zegar, Kary[Kary.Length - 1] * 60));
    string OpisBlokady => $"Czat zablokowany jeszcze {Blokada / 60}:{Blokada % 60:00}";

    void Ukaraj(string zaCo)
    {
        if (Zegar - ostatnie > Doba) przewinienia = 0; int minut = Kary[Mathf.Min(przewinienia, Kary.Length - 1)]; przewinienia++; ostatnie = Zegar; koniecKary = Zegar + minut * 60; zaSzybko = 0;
        uwaga = minut == 0 ? $"{zaCo}. Następnym razem blokada" : zaCo + $". Blokada na {minut} min"; if (Test.Uruchomiony) { Debug.Log($"[CZAT] kara {przewinienia}: {uwaga}"); return; }
        PlayerPrefs.SetInt("czatKary", przewinienia); PlayerPrefs.SetString("czatDo", koniecKary.ToString()); PlayerPrefs.SetString("czatOstatnie", ostatnie.ToString()); PlayerPrefs.Save();
    }

    // ------------------------------------------------------------ wysyłanie i odbiór

    public void Powiedz(int nr) { if (nr >= 0 && nr < Gotowe.Length) Wyslij(nr, Gotowe[nr]); }

    /// <summary>Własny tekst. Zwraca false, gdy wiadomość nie poszła i warto zostawić ją w polu.</summary>
    public bool Napisz(string s)
    {
        s = Czysty(s); if (s == "") return true; if (!siec.Zamkniety || Blokada > 0) return false;
        if (Wulgaryzmy.Zawiera(s)) { tekst = ""; Ukaraj("Bez wulgaryzmów"); return false; } return Wyslij(-1, s);
    }

    bool Wyslij(int nr, string tresc)
    {
        if (Wylaczony || Blokada > 0) return false; if (!siec.Polaczona) { uwaga = "Jeszcze łączę z pokojem"; return false; } if (!Wolno(ja)) { uwaga = "Za szybko, chwilę poczekaj"; if (++zaSzybko >= ProbZalewu) Ukaraj("Nie zasypuj innych"); return false; } zaSzybko = 0;
        siec.WyslijWiadomosc(nr, tresc); Dodaj(null, "", siec.Nick, tresc); uwaga = ""; return true;
    }

    /// <summary>Wiadomość od gracza, którego widać w pokoju. Nr gotowego zdania albo -1 i tekst.</summary>
    public void Odebrano(Zdalny kto, string id, int numer, int nr, string tresc)
    {
        if (Wylaczony || wyciszeni.Contains(id) || nr >= Gotowe.Length || nr < 0 && !siec.Zamkniety) return;
        if (!nadawcy.TryGetValue(id, out var n)) nadawcy[id] = n = new Nadawca(); if (n.numery.Contains(numer) || n.numery.Count > 5000) return;      // ta sama z drugiego serwera
        n.numery.Add(numer); if (!Wolno(n)) return; tresc = nr < 0 ? Czysty(tresc) : Gotowe[nr]; if (tresc == "") return;
        // Zwykła gra takiej wiadomości nie wyśle, więc to przerobiona: od razu wycisz nadawcę
        if (Wulgaryzmy.Zawiera(tresc)) { string nick = kto.Nick; Wycisz(id); Dodaj(null, "", "Czat", $"{nick} wyciszony za wulgaryzmy"); return; }
        Dodaj(kto, id, kto.Nick, tresc); if (Camera.main) Dzwiek.Graj("kapsel", Camera.main.transform.position + Camera.main.transform.forward, .35f, 1.5f);
    }

    void Dodaj(Zdalny kto, string id, string nick, string tresc)
    {
        linie.Add(new Linia { kto = kto, id = id, nick = nick, tresc = tresc, czas = Teraz }); if (linie.Count > MaxLinii) linie.RemoveAt(0);
        if (Test.Uruchomiony) Debug.Log($"[CZAT] {(id == "" ? "ja" : "od")} {nick}: {tresc}");
    }

    /// <summary>To, co gracz właśnie powiedział, do dymka nad głową.</summary>
    public string Mowi(Zdalny z) { for (int i = linie.Count - 1; i >= 0; i--) if (linie[i].kto == z) return Teraz - linie[i].czas < Dymek ? linie[i].tresc : null; return null; }

    void Wycisz(string id) { wyciszeni.Add(id); foreach (var l in linie.Where(l => l.id == id)) l.kto = null; linie.RemoveAll(l => l.id == id); }

    // ------------------------------------------------------------ obraz

    /// <summary>Ostatnie wiadomości i okno pisania. Dół to najniższy wolny wiersz ekranu.</summary>
    public void Rysuj(float x, float dol, GUIStyle ramka, GUIStyle maly, GUIStyle przycisk, GUIStyle pole)
    {
        if (Otwarty) dol = RysujPisanie(x, dol, ramka, maly, przycisk, pole); if (Wylaczony) return;
        string wycisz = null; int ile = 0;
        for (int i = linie.Count - 1; i >= 0 && ile < Widoczne; i--)
        {
            var l = linie[i]; float wiek = Teraz - l.czas; if (!Otwarty && wiek > Swieze) break; ile++; var r = new Rect(x, dol - ile * 38, 760, 36); GUI.color = new Color(1, 1, 1, Otwarty ? 1 : Mathf.Clamp01(Swieze - wiek));
            string s = $"<size=23><color={(l.id == "" ? "#ffcf87" : "#9df0a5")}><b>{l.nick}:</b></color> {l.tresc}</size>"; float w = Mathf.Min(maly.CalcSize(new GUIContent(s)).x + 24, 1200); GUI.Box(new Rect(r.x, r.y, w, 36), GUIContent.none, ramka); GUI.Label(new Rect(r.x + 12, r.y + 3, w, 32), s, maly);
            if (Otwarty && l.id != "") { var g = new Rect(r.x + w + 8, r.y, 110, 36); GUI.Box(g, GUIContent.none, ramka); if (GUI.Button(g, GUIContent.none, przycisk)) wycisz = l.id; GUI.Label(new Rect(g.x + 20, g.y + 4, 90, 30), "<size=20>wycisz</size>", maly); }
        }
        GUI.color = Color.white; if (wycisz != null) Wycisz(wycisz);
    }

    float RysujPisanie(float x, float dol, GUIStyle ramka, GUIStyle maly, GUIStyle przycisk, GUIStyle pole)
    {
        bool tekstem = siec.Zamkniety && !Wylaczony; var e = Event.current; const float w = 760;
        if (e.type == EventType.KeyDown && Time.frameCount > klatka + 1)
        {
            int cyfra = e.keyCode >= KeyCode.Alpha0 && e.keyCode <= KeyCode.Alpha9 ? e.keyCode - KeyCode.Alpha0 : -1;
            if (e.keyCode == KeyCode.Escape) { e.Use(); Zamknij(); return dol; }
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { e.Use(); if (!tekstem || Napisz(tekst)) { Zamknij(); return dol; } }
            else if (!tekstem && !Wylaczony && cyfra >= 0) { e.Use(); Powiedz((cyfra + 9) % 10); if (uwaga == "") { Zamknij(); return dol; } }
        }
        float h = tekstem ? 100 : 250, y = dol - h; GUI.Box(new Rect(x, y, w, h), GUIContent.none, ramka); GUI.Box(new Rect(x, y, w, h), GUIContent.none, ramka);
        string opis = Wylaczony ? "Czat jest wyłączony" : Blokada > 0 ? $"<color=#ffb0a5><b>{OpisBlokady}</b></color>" : uwaga != "" ? $"<color=#ffb0a5>{uwaga}</color>" : siec.Ilu == 0 ? "Nikogo więcej nie ma teraz w pokoju" : tekstem ? "Enter: wyślij     Esc: zamknij" : "Klawisz z cyfrą: powiedz     Esc: zamknij"; GUI.Label(new Rect(x + 16, y + 8, 560, 32), $"<size=22>{opis}</size>", maly);
        if (GUI.Button(new Rect(x + w - 176, y + 8, 160, 34), GUIContent.none, przycisk)) { Wylaczony = !Wylaczony; uwaga = ""; PlayerPrefs.SetInt("bezCzatu", Wylaczony ? 1 : 0); PlayerPrefs.Save(); }
        GUI.Label(new Rect(x + w - 160, y + 11, 150, 30), $"<size=20>{(Wylaczony ? "włącz czat" : "wyłącz czat")}</size>", maly); if (Wylaczony) return y - 8;
        for (int i = 0; i < (tekstem ? 0 : Gotowe.Length); i++)
        {
            var r = new Rect(x + 16 + i % 4 * 183, y + 50 + i / 4 * 46, 177, 40); if (GUI.Button(r, GUIContent.none, przycisk)) { Powiedz(i); if (uwaga == "") { Zamknij(); return dol; } }
            GUI.Label(new Rect(r.x + 8, r.y + 7, 172, 30), $"<size=18><b>{(i + 1) % 10}</b> {Gotowe[i]}</size>", maly);
        }
        if (!tekstem) { GUI.Label(new Rect(x + 16, y + 204, 730, 34), "<size=19>Własny tekst możesz pisać w pokoju na hasło (M: menu, Pokoje i hasło).</size>", maly); return y - 8; }
        GUI.SetNextControlName("czat"); tekst = GUI.TextField(new Rect(x + 16, y + 48, w - 32, 42), tekst, MaxZnakow, pole).Replace("\n", "");
        // Pole samo pilnuje kursora, więc nie trzeba w nie klikać. Po powrocie nic nie jest zaznaczone
        if (GUI.GetNameOfFocusedControl() != "czat") { GUI.FocusControl("czat"); naKoniec = true; } else if (naKoniec && e.type == EventType.Repaint) { naKoniec = false; var ed = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl); ed.cursorIndex = ed.selectIndex = tekst.Length; }
        return y - 8;
    }
}
