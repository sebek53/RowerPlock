using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Granie wspólne bez własnego serwera: gracze z tego samego pokoju wymieniają stan jazdy
/// przez dwa publiczne serwery MQTT (drugi działa, gdy pierwszy padnie). Wysyłane są tylko pseudonim i ruch pojazdu.
/// Pokój z hasłem ma osobny temat i szyfrowane pakiety, więc bez hasła nikt nie wejdzie ani nie podejrzy.
/// </summary>
public class Siec : MonoBehaviour
{
    public Rower rower; public Zdalny wzor; public Pieszy pieszy; public Boiska boiska; public Kamienie kamienie;
    static readonly string[] Serwery = { "wss://broker.emqx.io:8084/mqtt", "wss://broker.hivemq.com:8884/mqtt" };
    const byte Wersja = 2; const int MaxGraczy = 24; const float Milczenie = 6;

    readonly List<Mqtt> lacza = new List<Mqtt>(); readonly Dictionary<string, Zdalny> gracze = new Dictionary<string, Zdalny>(); readonly List<string> doUsuniecia = new List<string>();
    string id, przedrostek, haslo = ""; float czasWysylki, czasWejscia; ushort numer; Szyfr szyfr;
    public string Nick { get; private set; } = ""; public string Pokoj { get; private set; } = "";
    public bool Wlaczona => lacza.Count > 0;
    public bool Polaczona { get { foreach (var l in lacza) if (l.Gotowy) return true; return false; } }
    public IEnumerable<Zdalny> Gracze => gracze.Values;
    public int Ilu => gracze.Count;
    public bool Zamkniety => szyfr != null;
    /// <summary>Powód wyproszenia z pokoju, gdy dopiero po wejściu okazało się, że jest zajęty.</summary>
    [NonSerialized] public string Odrzucony;
    Czat czat; public Czat Czat => czat ??= new Czat(this);
    byte[] powtorka; float czasPowtorki; ushort numerCzatu;
    Pokoje wykaz; public Pokoje Wykaz => wykaz ??= new Pokoje(Test.Uruchomiony);

    /// <summary>Wykaz pokojów działa już w menu, zanim gracz gdzieś wejdzie.</summary>
    public void Nasluchuj(bool tak) { if (tak) Wykaz.Wlacz(Serwery); else Wykaz.Wylacz(); }
    public string Odmowa(string pokoj, string haslo) => Wlaczona && pokoj == Pokoj && haslo == this.haslo ? null : Wykaz.Odmowa(pokoj, Szyfr.Dla(pokoj, haslo)?.Znak, float.MaxValue);

    public void Dolacz(string nick, string pokoj, string haslo = "")
    {
        nick = CzystyNick(nick); pokoj = CzystyPokoj(pokoj); haslo = Szyfr.Czyste(haslo);
        if (Wlaczona && nick == Nick && pokoj == Pokoj && haslo == this.haslo) return;
        Opusc();
        Nick = nick; Pokoj = pokoj; this.haslo = haslo; Odrzucony = null; czasWejscia = Time.realtimeSinceStartup; id = Guid.NewGuid().ToString("N").Substring(0, 12);
        Czat.Wyczysc(); powtorka = null; numerCzatu = (ushort)UnityEngine.Random.Range(0, 60000);
        szyfr = Szyfr.Dla(pokoj, haslo); przedrostek = $"rowerplock/v{Wersja}/{pokoj}{(szyfr == null ? "" : "~" + szyfr.Znak)}/"; byte[] koniec = { Wersja, 2 }; if (szyfr != null) koniec = szyfr.Zamknij(id, koniec);
        foreach (var s in Serwery) lacza.Add(new Mqtt(s, przedrostek + "+", przedrostek + id, koniec, Odebrano));
        Nasluchuj(true); Wykaz.Jestem(pokoj, szyfr?.Znak);
    }

    public void Opusc()
    {
        foreach (var l in lacza) l.Dispose(); lacza.Clear(); if (wykaz != null) wykaz.Jestem(null, null);
        foreach (var z in gracze.Values) Usun(z); gracze.Clear(); czat?.Wyczysc();
    }

    void OnDestroy() { Opusc(); wykaz?.Wylacz(); }

    void Usun(Zdalny z) { if (z.Pilka >= 0 && z.Pilka < boiska.Pilki.Length) boiska.Pilki[z.Pilka].Zwolnij(); z.Usun(); }

    public static string CzystyNick(string s)
    {
        var b = new StringBuilder(); foreach (char c in s ?? "") if ((char.IsLetterOrDigit(c) || " _-.".IndexOf(c) >= 0) && b.Length < 16) b.Append(c);
        string w = b.ToString().Trim(); return w.Length > 0 && !Wulgaryzmy.Zawiera(w.Replace('_', ' ')) ? w : "Gracz";
    }

    public static string CzystyPokoj(string s)
    {
        var b = new StringBuilder(); foreach (char z in (s ?? "").ToLowerInvariant()) { int i = "ąćęłńóśźż".IndexOf(z); char c = i < 0 ? z : "acelnoszz"[i]; if ((c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-') && b.Length < 20) b.Append(c); }
        return b.Length > 0 ? b.ToString() : Pokoje.Ogolny;
    }

    void Update()
    {
        float t = Time.realtimeSinceStartup; wykaz?.Krok(t, Ilu + 1);
        if (!Wlaczona) return;
        // Wykaz mógł się jeszcze nie wczytać przy wejściu, dlatego przez chwilę sprawdzamy jeszcze raz
        if (t - czasWejscia < 15 && Wykaz.Odmowa(Pokoj, szyfr?.Znak, czasWejscia - 1) is string powod) { Opusc(); Odrzucony = powod; Debug.Log("[SIEC] odmowa: " + powod.Replace('\n', ' ')); return; }
        foreach (var l in lacza) l.Krok(t);
        if (t - czasWysylki > .1f && Polaczona) { czasWysylki = t; Nadaj(Zapisz()); }
        if (powtorka != null && t > czasPowtorki) { Nadaj(powtorka); powtorka = null; }
        foreach (var p in gracze) if (t - p.Value.OstatniPakiet > Milczenie) doUsuniecia.Add(p.Key);
        foreach (var k in doUsuniecia) { Usun(gracze[k]); gracze.Remove(k); Czat.Zapomnij(k); }
        doUsuniecia.Clear();
    }

    void Nadaj(byte[] d) { if (szyfr != null) d = szyfr.Zamknij(id, d); foreach (var l in lacza) l.Opublikuj(d); }

    // ------------------------------------------------------------ czat

    /// <summary>Wiadomość idzie dwa razy, bo serwer nie potwierdza dostarczenia. Odbiorca pozna powtórkę po numerze.</summary>
    public void WyslijWiadomosc(int nr, string tresc)
    {
        numerCzatu++; var b = new List<byte> { Wersja, 3, (byte)(numerCzatu >> 8), (byte)numerCzatu, (byte)(nr < 0 ? 255 : nr) };
        if (nr < 0) { var n = Encoding.UTF8.GetBytes(tresc); b.AddRange(BitConverter.GetBytes((short)n.Length)); b.AddRange(n); }
        powtorka = b.ToArray(); czasPowtorki = Time.realtimeSinceStartup + .8f; Nadaj(powtorka);
    }

    void Wiadomosc(string kto, Czytnik c)
    {
        int numer = c.Bajt() << 8 | c.Bajt(), nr = c.Bajt(); string tresc = ""; if (nr == 255) { nr = -1; int dl = c.Krotka(); if (dl < 1 || dl > Czat.MaxZnakow * 4) return; tresc = c.Napis(dl); }
        if (!c.Zle && c.Koniec && gracze.TryGetValue(kto, out var z)) Czat.Odebrano(z, kto, numer, nr, tresc);
    }

    // ------------------------------------------------------------ pakiet stanu

    const int Pieszo = 1, WLocie = 2, Trzyma = 4, Rzucil = 8, WAucie = 16, Kuca = 32;    // dodatkowe flagi

    byte[] Zapisz()
    {
        var b = new List<byte>(96) { Wersja, 1 }; numer++; b.Add((byte)(numer >> 8)); b.Add((byte)numer);
        var w = rower.we; var tr = rower.Pieszo ? pieszy.transform : rower.transform; var v = rower.Pieszo ? pieszy.Predkosc : rower.Cialo.linearVelocity; var ch = rower.chod;
        b.Add((byte)rower.typ);
        b.Add((byte)((rower.NaZiemi ? 1 : 0) | (rower.Rozbity ? 2 : 0) | (rower.Pedaluje ? 4 : 0) | (w.manual ? 8 : 0) | (w.sprint ? 16 : 0) | (rower.postac == 1 ? 32 : 0)));
        // Położenie bez ugięcia zawieszenia, bo zdalny gracz go nie liczy
        Wektor(b, tr.position + (rower.Pieszo ? Vector3.zero : Ugiecie)); var q = tr.rotation;
        for (int i = 0; i < 4; i++) b.AddRange(BitConverter.GetBytes((short)(q[i] * 32000)));
        Predkosc(b, v);
        b.Add((byte)(sbyte)Mathf.Clamp(rower.KatSkretu * 2, -127, 127)); b.Add((byte)(rower.Przysiad * 255)); b.Add((byte)(Mathf.Repeat(rower.KatKorby / (2 * Mathf.PI), 1) * 255));
        // Trik albo chód, porzucony pojazd, ostatni kamień i piłki, które prowadzi ten gracz
        bool kamien = kamienie.Numer > 0;
        b.Add((byte)((rower.Pieszo ? Pieszo : 0) | (ch.wLocie ? WLocie : 0) | (ch.trzyma ? Trzyma : 0) | (kamien ? Rzucil : 0) | (rower.Pieszo && ch.wAucie ? WAucie : 0) | (rower.Pieszo && ch.kuca ? Kuca : 0)));
        b.Add((byte)(rower.Pieszo ? (int)ch.akcja : rower.Trik)); b.Add((byte)(Mathf.Clamp01(rower.Pieszo ? ch.postep : rower.PostepTriku) * 255));      // w aucie: typ i lakier
        b.Add((byte)(sbyte)Mathf.Clamp(ch.predkosc * 10, -127, 127));
        if (rower.Pieszo) { Wektor(b, rower.transform.position + Ugiecie); b.AddRange(BitConverter.GetBytes((short)(Mathf.DeltaAngle(0, rower.transform.eulerAngles.y) * 100))); }
        if (kamien) { b.Add(kamienie.Numer); Wektor(b, kamienie.Skad); Predkosc(b, kamienie.Predkosc); }
        int gdzie = b.Count, ile = 0; b.Add(0);
        foreach (var p in boiska.Pilki)
        {
            if (!p.Moja || !p.Trzymana && p.Cialo.linearVelocity.sqrMagnitude < .003f && numer % 10 != 0) continue;
            ile++; b.Add((byte)(p.nr | (p.Trzymana ? 128 : 0))); Wektor(b, p.transform.position); Predkosc(b, p.Trzymana ? Vector3.zero : p.Cialo.linearVelocity);
        }
        b[gdzie] = (byte)ile;
        var n = Encoding.UTF8.GetBytes(Nick); b.Add((byte)n.Length); b.AddRange(n);
        return b.ToArray();
    }

    Vector3 Ugiecie => rower.Rozbity ? Vector3.zero : rower.transform.up * ((rower.kola[0].ugiecie + rower.kola[1].ugiecie) * .5f);
    static void Wektor(List<byte> b, Vector3 v) { for (int i = 0; i < 3; i++) b.AddRange(BitConverter.GetBytes(v[i])); }
    static void Predkosc(List<byte> b, Vector3 v) { for (int i = 0; i < 3; i++) b.AddRange(BitConverter.GetBytes((short)Mathf.Clamp(v[i] * 100, -32000, 32000))); }

    /// <summary>Czyta pakiet i pilnuje jego granic: po pierwszym błędzie zwraca same zera i Zle = true.</summary>
    struct Czytnik
    {
        readonly byte[] d; int k; readonly int koniec; public bool Zle;
        public Czytnik(byte[] d, int od, int ile) { this.d = d; k = od; koniec = od + ile; Zle = false; }
        public bool Koniec => k == koniec;
        int Dalej(int n) { if (Zle || k + n > koniec) { Zle = true; return -1; } k += n; return k - n; }
        public byte Bajt() { int i = Dalej(1); return i < 0 ? (byte)0 : d[i]; }
        public short Krotka() { int i = Dalej(2); return i < 0 ? (short)0 : BitConverter.ToInt16(d, i); }
        public Vector3 Wektor()
        {
            Vector3 v = default; for (int j = 0; j < 3; j++) { int i = Dalej(4); if (i < 0) return default; float f = BitConverter.ToSingle(d, i); if (float.IsNaN(f) || Mathf.Abs(f) > 3000) { Zle = true; return default; } v[j] = f; } return v;
        }
        public Vector3 Predkosc() { Vector3 v = default; for (int j = 0; j < 3; j++) v[j] = Mathf.Clamp(Krotka() / 100f, -60, 60); return v; }
        public string Napis(int n) { int i = Dalej(n); return i < 0 ? "" : Encoding.UTF8.GetString(d, i, n); }
    }

    struct StanPilki { public int nr; public bool trzymana; public Vector3 p, v; }
    readonly List<StanPilki> odebrane = new List<StanPilki>();

    /// <summary>Dane z sieci są obce, więc każda wartość jest sprawdzana przed użyciem.</summary>
    void Odebrano(string temat, byte[] d, int od, int ile)
    {
        if (!temat.StartsWith(przedrostek)) return;
        string kto = temat.Substring(przedrostek.Length);
        if (kto == id || kto.Length != 12) return;
        if (szyfr != null) { d = szyfr.Otworz(kto, d, od, ile); if (d == null) return; od = 0; ile = d.Length; }
        if (ile < 2 || d[od] != Wersja) return;
        if (d[od + 1] == 2) { if (gracze.TryGetValue(kto, out var x)) { Usun(x); gracze.Remove(kto); Czat.Zapomnij(kto); } return; }
        if (d[od + 1] == 3) { Wiadomosc(kto, new Czytnik(d, od + 2, ile - 2)); return; }
        if (d[od + 1] != 1) return;
        var c = new Czytnik(d, od + 2, ile - 2); var s = new Zdalny.Stan { numer = (ushort)(c.Bajt() << 8 | c.Bajt()), typ = c.Bajt(), flagi = c.Bajt(), p = c.Wektor(), pilka = -1 };
        if (s.typ >= Pojazd.Wszystkie.Length) return;
        for (int i = 0; i < 4; i++) s.q[i] = c.Krotka() / 32000f;
        float dl = s.q.x * s.q.x + s.q.y * s.q.y + s.q.z * s.q.z + s.q.w * s.q.w; if (dl < .8f || dl > 1.2f) return; s.q = Quaternion.Normalize(s.q);
        s.v = c.Predkosc(); s.skret = (sbyte)c.Bajt() / 2f; s.przysiad = c.Bajt() / 255f; s.korba = c.Bajt() / 255f * 2 * Mathf.PI;
        int f = c.Bajt(); s.pieszo = (f & Pieszo) != 0; s.wLocie = (f & WLocie) != 0; s.trzyma = (f & Trzyma) != 0; s.wAucie = s.pieszo && (f & WAucie) != 0; s.kuca = s.pieszo && (f & Kuca) != 0; s.akcja = c.Bajt(); s.postep = c.Bajt() / 255f; s.chod = (sbyte)c.Bajt() / 10f;
        if (s.akcja > (s.pieszo ? (int)Akcja.Wspinanie : 4)) return;
        if (s.pieszo) { s.pojazd = c.Wektor(); s.katPojazdu = c.Krotka() / 100f; }
        byte kamien = 0; Vector3 kp = default, kv = default; if ((f & Rzucil) != 0) { kamien = c.Bajt(); kp = c.Wektor(); kv = c.Predkosc(); }
        odebrane.Clear(); int pilek = c.Bajt(); if (pilek > boiska.Pilki.Length) return;
        for (int i = 0; i < pilek; i++) { int nr = c.Bajt(); var o = new StanPilki { nr = nr & 127, trzymana = nr > 127, p = c.Wektor(), v = c.Predkosc() }; if (o.nr >= boiska.Pilki.Length) return; odebrane.Add(o); if (o.trzymana) s.pilka = o.nr; }
        int dlNick = c.Bajt(); if (dlNick > 48) return; string nick = c.Napis(dlNick);
        if (c.Zle || !c.Koniec) return;

        if (!gracze.TryGetValue(kto, out var z))
        {
            if (gracze.Count >= MaxGraczy) return;
            z = Instantiate(wzor); z.gameObject.SetActive(true); gracze[kto] = z; z.UstawKolor(kto); z.boiska = boiska; z.samochody = pieszy.samochody; z.Kamien = kamien;
            Debug.Log("[SIEC] dołączył gracz");
        }
        z.Nick = CzystyNick(nick);
        if (!z.Przyjmij(s)) return;                         // powtórka z drugiego serwera
        foreach (var o in odebrane) boiska.Pilki[o.nr].ZSieci(o.p, o.v, o.trzymana);
        if (kamien != z.Kamien) { z.Kamien = kamien; if (kamien > 0) { kamienie.Rzuc(kp, Vector3.ClampMagnitude(kv, 30), false); Debug.Log("[SIEC] kamień od gracza"); } }
    }
}
