using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Wykaz pokojów: każda gra co kilka sekund ogłasza, w jakim pokoju jest i czy pokój jest na hasło.
/// Samego hasła nie wysyła. Ogłoszenia są obce, więc przed użyciem są sprawdzane.
/// </summary>
public class Pokoje
{
    public const string Ogolny = "plock";
    const byte Wersja = 1; const float Co = 4, Milczenie = 13; const int MaxOsob = 500;

    public class Pokoj { public string nazwa; public bool zamkniety; public int graczy; }
    class Wpis { public string nazwa, znak; public float slyszany, od; }

    readonly Dictionary<string, Wpis> wpisy = new Dictionary<string, Wpis>(); readonly List<Mqtt> lacza = new List<Mqtt>(); readonly List<string> stare = new List<string>();
    readonly string id = Guid.NewGuid().ToString("N").Substring(0, 12), przedrostek; float teraz, wyslane = -99, policzone = -99; string moj, mojZnak; float mojOd;

    /// <summary>Pokoje, w których ktoś jest. Ogólny jest zawsze pierwszy.</summary>
    public List<Pokoj> Lista { get; private set; } = new List<Pokoj> { new Pokoj { nazwa = Ogolny } };
    public int Razem { get; private set; }
    public bool Polaczony { get { foreach (var l in lacza) if (l.Gotowy) return true; return false; } }

    public Pokoje(bool test) => przedrostek = test ? "rowerplock/wykaz-test/" : "rowerplock/wykaz/";

    public void Wlacz(string[] serwery) { if (lacza.Count == 0) foreach (var s in serwery) lacza.Add(new Mqtt(s, przedrostek + "+", przedrostek + id, new byte[] { Wersja, 2 }, Odebrano)); }
    public void Wylacz() { foreach (var l in lacza) l.Dispose(); lacza.Clear(); wpisy.Clear(); Policz(0); }

    /// <summary>Gdzie teraz jestem. Null oznacza wyjście z pokoju.</summary>
    public void Jestem(string pokoj, string znak)
    {
        if (moj != null && pokoj == null) foreach (var l in lacza) l.Opublikuj(new byte[] { Wersja, 2 });
        moj = pokoj; mojZnak = znak; mojOd = teraz; wyslane = policzone = -99;
    }

    public void Krok(float czas, int wPokoju)
    {
        teraz = czas; foreach (var l in lacza) l.Krok(czas);
        if (moj != null && teraz - wyslane > Co && Polaczony) { wyslane = teraz; var d = Ogloszenie(); foreach (var l in lacza) l.Opublikuj(d); }
        if (teraz - policzone > .5f) Policz(wPokoju);
    }

    byte[] Ogloszenie()
    {
        int wiek = (int)Math.Min(60000, teraz - mojOd); var n = Encoding.ASCII.GetBytes(moj); var b = new List<byte> { Wersja, 1, (byte)(wiek >> 8), (byte)wiek, (byte)(mojZnak == null ? 0 : 1) };
        for (int i = 0; i < 4; i++) b.Add(mojZnak == null ? (byte)0 : Convert.ToByte(mojZnak.Substring(i * 2, 2), 16)); b.Add((byte)n.Length); b.AddRange(n); return b.ToArray();
    }

    void Odebrano(string temat, byte[] d, int od, int ile)
    {
        if (!temat.StartsWith(przedrostek)) return; string kto = temat.Substring(przedrostek.Length); if (kto == id || kto.Length != 12 || ile < 2 || d[od] != Wersja) return;
        if (d[od + 1] == 2) { wpisy.Remove(kto); policzone = -99; return; }
        if (d[od + 1] != 1 || ile < 11 || d[od + 9] > 20 || ile != 10 + d[od + 9]) return;
        string nazwa = Encoding.ASCII.GetString(d, od + 10, d[od + 9]); if (nazwa != Siec.CzystyPokoj(nazwa) || Wulgaryzmy.Zawiera(nazwa)) return; bool zamek = d[od + 4] == 1 && nazwa != Ogolny;
        if (!wpisy.TryGetValue(kto, out var w)) { if (wpisy.Count >= MaxOsob) return; wpisy[kto] = w = new Wpis(); policzone = -99; }
        w.nazwa = nazwa; w.znak = zamek ? BitConverter.ToString(d, od + 5, 4).Replace("-", "").ToLowerInvariant() : null; w.slyszany = teraz; w.od = teraz - (d[od + 2] << 8 | d[od + 3]);
    }

    void Policz(int wPokoju)
    {
        policzone = teraz; foreach (var w in wpisy) if (teraz - w.Value.slyszany > Milczenie) stare.Add(w.Key); foreach (var k in stare) wpisy.Remove(k); stare.Clear();
        var razem = new Dictionary<string, Pokoj>(); var ogolny = new Pokoj { nazwa = Ogolny }; razem[Ogolny] = ogolny;
        Pokoj Daj(string n, string znak) { string k = znak == null ? n : n + "~" + znak; if (!razem.TryGetValue(k, out var p)) razem[k] = p = new Pokoj { nazwa = n, zamkniety = znak != null }; return p; }
        foreach (var w in wpisy.Values) Daj(w.nazwa, w.znak).graczy++;
        // Starsze wersje gry się nie ogłaszają, więc u siebie liczy się też to, kogo widać
        if (moj != null) { var p = Daj(moj, mojZnak); p.graczy = Math.Max(p.graczy + 1, wPokoju); }
        var lista = new List<Pokoj>(razem.Values); lista.Remove(ogolny); lista.Sort((a, b) => a.graczy != b.graczy ? b.graczy - a.graczy : string.CompareOrdinal(a.nazwa, b.nazwa)); lista.Insert(0, ogolny);
        Lista = lista; Razem = 0; foreach (var p in lista) Razem += p.graczy;
    }

    /// <summary>Dlaczego nie można wejść do pokoju. Null, gdy można. Pierwszeństwo ma ten, kto wszedł wcześniej.</summary>
    public string Odmowa(string pokoj, string znak, float odKiedy)
    {
        if (pokoj == Ogolny) return null; if (Wulgaryzmy.Zawiera(pokoj)) return "Taka nazwa pokoju\nnie przejdzie. Zmień ją."; bool otwarty = false, inny = false;
        foreach (var w in wpisy.Values)
        {
            if (w.nazwa != pokoj || w.od > odKiedy) continue;
            if (w.znak == znak) return null; if (w.znak == null) otwarty = true; else inny = true;
        }
        if (inny) return znak == null ? "Ten pokój jest zarezerwowany.\nWpisz hasło." : "Złe hasło. Ten pokój\nzarezerwował ktoś inny.";
        return otwarty ? "W tym pokoju ktoś już gra\nbez hasła. Wybierz inną nazwę." : null;
    }
}
