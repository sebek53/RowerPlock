using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Granie wspólne bez własnego serwera: gracze z tego samego pokoju wymieniają stan jazdy
/// przez dwa publiczne serwery MQTT (drugi działa, gdy pierwszy padnie). Wysyłane są tylko pseudonim i ruch pojazdu.
/// </summary>
public class Siec : MonoBehaviour
{
    public Rower rower; public Zdalny wzor;
    static readonly string[] Serwery = { "wss://broker.emqx.io:8084/mqtt", "wss://broker.hivemq.com:8884/mqtt" };
    const byte Wersja = 1; const int MaxGraczy = 24; const float Milczenie = 6;

    readonly List<Mqtt> lacza = new List<Mqtt>(); readonly Dictionary<string, Zdalny> gracze = new Dictionary<string, Zdalny>(); readonly List<string> doUsuniecia = new List<string>();
    string id, przedrostek; float czasWysylki; ushort numer;
    public string Nick { get; private set; } = ""; public string Pokoj { get; private set; } = "";
    public bool Wlaczona => lacza.Count > 0;
    public bool Polaczona { get { foreach (var l in lacza) if (l.Gotowy) return true; return false; } }
    public IEnumerable<Zdalny> Gracze => gracze.Values;
    public int Ilu => gracze.Count;

    public void Dolacz(string nick, string pokoj)
    {
        nick = CzystyNick(nick); pokoj = CzystyPokoj(pokoj);
        if (Wlaczona && nick == Nick && pokoj == Pokoj) return;
        Opusc();
        Nick = nick; Pokoj = pokoj; id = Guid.NewGuid().ToString("N").Substring(0, 12); przedrostek = $"rowerplock/v{Wersja}/{pokoj}/";
        foreach (var s in Serwery) lacza.Add(new Mqtt(s, przedrostek + "+", przedrostek + id, new byte[] { Wersja, 2 }, Odebrano));
    }

    public void Opusc()
    {
        foreach (var l in lacza) l.Dispose(); lacza.Clear();
        foreach (var z in gracze.Values) z.Usun(); gracze.Clear();
    }

    void OnDestroy() => Opusc();

    public static string CzystyNick(string s)
    {
        var b = new StringBuilder(); foreach (char c in s ?? "") if ((char.IsLetterOrDigit(c) || " _-.".IndexOf(c) >= 0) && b.Length < 16) b.Append(c);
        string w = b.ToString().Trim(); return w.Length > 0 ? w : "Gracz";
    }

    public static string CzystyPokoj(string s)
    {
        var b = new StringBuilder(); foreach (char c in (s ?? "").ToLowerInvariant()) if ((c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-') && b.Length < 20) b.Append(c);
        return b.Length > 0 ? b.ToString() : "plock";
    }

    void Update()
    {
        if (!Wlaczona) return;
        float t = Time.realtimeSinceStartup;
        foreach (var l in lacza) l.Krok(t);
        if (t - czasWysylki > .1f && Polaczona) { czasWysylki = t; var d = Zapisz(); foreach (var l in lacza) l.Opublikuj(d); }
        foreach (var p in gracze) if (t - p.Value.OstatniPakiet > Milczenie) doUsuniecia.Add(p.Key);
        foreach (var k in doUsuniecia) { gracze[k].Usun(); gracze.Remove(k); }
        doUsuniecia.Clear();
    }

    // ------------------------------------------------------------ pakiet stanu

    byte[] Zapisz()
    {
        var b = new List<byte>(64) { Wersja, 1 }; numer++; b.Add((byte)(numer >> 8)); b.Add((byte)numer);
        var w = rower.we; var tr = rower.transform; var v = rower.Cialo.linearVelocity;
        b.Add((byte)rower.typ);
        b.Add((byte)((rower.NaZiemi ? 1 : 0) | (rower.Rozbity ? 2 : 0) | (rower.Pedaluje ? 4 : 0) | (w.manual ? 8 : 0) | (w.sprint ? 16 : 0)));
        // Położenie bez ugięcia zawieszenia, bo zdalny gracz go nie liczy
        Vector3 p = tr.position + (rower.Rozbity ? Vector3.zero : tr.up * ((rower.kola[0].ugiecie + rower.kola[1].ugiecie) * .5f)); var q = tr.rotation;
        for (int i = 0; i < 3; i++) b.AddRange(BitConverter.GetBytes(p[i]));
        for (int i = 0; i < 4; i++) b.AddRange(BitConverter.GetBytes((short)(q[i] * 32000)));
        for (int i = 0; i < 3; i++) b.AddRange(BitConverter.GetBytes((short)Mathf.Clamp(v[i] * 100, -32000, 32000)));
        b.Add((byte)(sbyte)Mathf.Clamp(rower.KatSkretu * 2, -127, 127)); b.Add((byte)(rower.Przysiad * 255)); b.Add((byte)(Mathf.Repeat(rower.KatKorby / (2 * Mathf.PI), 1) * 255));
        var n = Encoding.UTF8.GetBytes(Nick); b.Add((byte)n.Length); b.AddRange(n);
        return b.ToArray();
    }

    /// <summary>Dane z sieci są obce, więc każda wartość jest sprawdzana przed użyciem.</summary>
    void Odebrano(string temat, byte[] d, int od, int ile)
    {
        if (!temat.StartsWith(przedrostek)) return;
        string kto = temat.Substring(przedrostek.Length);
        if (kto == id || kto.Length != 12 || ile < 2 || d[od] != Wersja) return;
        if (d[od + 1] == 2) { if (gracze.TryGetValue(kto, out var x)) { x.Usun(); gracze.Remove(kto); } return; }
        const int Stale = 36;
        if (d[od + 1] != 1 || ile < Stale || ile != Stale + d[od + Stale - 1] || d[od + Stale - 1] > 48) return;
        var s = new Zdalny.Stan { numer = (ushort)(d[od + 2] << 8 | d[od + 3]), typ = d[od + 4], flagi = d[od + 5] };
        if (s.typ >= Pojazd.Wszystkie.Length) return;
        int k = od + 6;
        for (int i = 0; i < 3; i++, k += 4) { float f = BitConverter.ToSingle(d, k); if (float.IsNaN(f) || Mathf.Abs(f) > 3000) return; s.p[i] = f; }
        for (int i = 0; i < 4; i++, k += 2) s.q[i] = BitConverter.ToInt16(d, k) / 32000f;
        float dl = s.q.x * s.q.x + s.q.y * s.q.y + s.q.z * s.q.z + s.q.w * s.q.w; if (dl < .8f || dl > 1.2f) return; s.q = Quaternion.Normalize(s.q);
        for (int i = 0; i < 3; i++, k += 2) s.v[i] = Mathf.Clamp(BitConverter.ToInt16(d, k) / 100f, -60, 60);
        s.skret = (sbyte)d[k++] / 2f; s.przysiad = d[k++] / 255f; s.korba = d[k++] / 255f * 2 * Mathf.PI;
        if (!gracze.TryGetValue(kto, out var z))
        {
            if (gracze.Count >= MaxGraczy) return;
            z = Instantiate(wzor); z.gameObject.SetActive(true); gracze[kto] = z; z.UstawKolor(kto);
            Debug.Log("[SIEC] dołączył gracz");
        }
        z.Nick = CzystyNick(Encoding.UTF8.GetString(d, od + Stale, ile - Stale));
        z.Przyjmij(s);
    }
}
