using System;
using System.Collections.Generic;
using System.Text;

/// <summary>Najprostszy klient MQTT 3.1.1 (QoS 0) po WebSocket: jeden temat z odczytem, jeden do wysyłania.</summary>
public class Mqtt : IDisposable
{
    readonly string adres, czytaj, pisz; readonly byte[] pozegnanie; readonly Action<string, byte[], int, int> odbior;
    Gniazdo g; readonly List<byte> bufor = new List<byte>(); float teraz, start, ostatniPing, ostatniOdbior, ponow; int proby; bool powitany;
    public bool Gotowy { get; private set; }

    public Mqtt(string adres, string czytaj, string pisz, byte[] pozegnanie, Action<string, byte[], int, int> odbior)
    { this.adres = adres; this.czytaj = czytaj; this.pisz = pisz; this.pozegnanie = pozegnanie; this.odbior = odbior; }

    public void Krok(float czas)
    {
        teraz = czas;
        if (g == null) { if (teraz >= ponow) Polacz(); return; }
        if (g.Stan == Gniazdo.Faza.Zamkniete || (!Gotowy && teraz - start > 12) || (Gotowy && teraz - ostatniOdbior > 50)) { Rozlacz(); return; }
        if (g.Stan != Gniazdo.Faza.Otwarte) return;
        if (!powitany) { powitany = true; Powitaj(); }
        try { while (g != null && g.Odbierz(bufor)) Rozbierz(); }
        catch (Exception) { Rozlacz(); return; }
        if (Gotowy && teraz - ostatniPing > 20) { ostatniPing = teraz; g.Wyslij(new byte[] { 0xC0, 0 }); }
    }

    public void Opublikuj(byte[] d) { if (Gotowy && g != null) g.Wyslij(Publikacja(d)); }

    void Polacz() { bufor.Clear(); powitany = Gotowy = false; start = ostatniOdbior = teraz; g = new Gniazdo(adres); }

    void Rozlacz()
    {
        g?.Dispose(); g = null; Gotowy = false;
        ponow = teraz + Math.Min(30, 2 << Math.Min(proby++, 4));
    }

    void Powitaj()
    {
        var c = new List<byte>(); Napis(c, "MQTT"); c.Add(4); c.Add(0x06); c.Add(0); c.Add(40);     // czysta sesja, wiadomość na wypadek zerwania
        Napis(c, "rp" + Guid.NewGuid().ToString("N").Substring(0, 18)); Napis(c, pisz); c.Add((byte)(pozegnanie.Length >> 8)); c.Add((byte)pozegnanie.Length); c.AddRange(pozegnanie);
        g.Wyslij(Pakiet(0x10, c));
    }

    byte[] Publikacja(byte[] d) { var c = new List<byte>(d.Length + 64); Napis(c, pisz); c.AddRange(d); return Pakiet(0x30, c); }

    static void Napis(List<byte> c, string s) { var b = Encoding.UTF8.GetBytes(s); c.Add((byte)(b.Length >> 8)); c.Add((byte)b.Length); c.AddRange(b); }

    static byte[] Pakiet(byte typ, List<byte> c)
    {
        var w = new List<byte>(c.Count + 5) { typ }; int n = c.Count;
        do { byte b = (byte)(n & 127); n >>= 7; w.Add(n > 0 ? (byte)(b | 128) : b); } while (n > 0);
        w.AddRange(c); return w.ToArray();
    }

    void Rozbierz()
    {
        ostatniOdbior = teraz;
        while (bufor.Count >= 2)
        {
            int n = 0, p = 1, mnoz = 0;
            while (true)
            {
                if (p >= bufor.Count) return;
                byte b = bufor[p++]; n |= (b & 127) << mnoz; mnoz += 7;
                if ((b & 128) == 0) break;
                if (mnoz > 21) throw new FormatException("zła długość pakietu");
            }
            if (n > 65536) throw new FormatException("za duży pakiet");
            if (bufor.Count < p + n) return;
            var c = bufor.GetRange(p, n).ToArray(); int typ = bufor[0]; bufor.RemoveRange(0, p + n);
            if (typ >> 4 == 2)
            {
                if (n < 2 || c[1] != 0) throw new FormatException("serwer odmówił");
                var s = new List<byte> { 0, 1 }; Napis(s, czytaj); s.Add(0); g.Wyslij(Pakiet(0x82, s)); Gotowy = true; proby = 0; ostatniPing = teraz;
            }
            else if (typ >> 4 == 3 && n > 2)
            {
                int l = c[0] << 8 | c[1], od = 2 + l + ((typ & 6) != 0 ? 2 : 0);
                if (od <= n) odbior(Encoding.UTF8.GetString(c, 2, l), c, od, n - od);
            }
        }
    }

    public void Dispose()
    {
        if (Gotowy && g != null) { g.Wyslij(Publikacja(pozegnanie)); g.Wyslij(new byte[] { 0xE0, 0 }); }
        g?.Dispose(); g = null; Gotowy = false;
    }
}
