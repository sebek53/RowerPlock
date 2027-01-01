using System;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Zamek pokoju: z nazwy i hasła powstaje klucz, którym szyfrowane i podpisywane są pakiety.
/// Serwer jest publiczny i nikogo nie zatrzyma, więc pokój zamyka samo szyfrowanie.
/// </summary>
public class Szyfr
{
    const int Powtorzen = 20000, DlIv = 16, DlPodpisu = 16; public const int MaxHasla = 24;
    readonly byte[] klucz, podpis; readonly RandomNumberGenerator los = RandomNumberGenerator.Create();

    /// <summary>Skrót klucza: po nim widać, czy dwie osoby mają to samo hasło.</summary>
    public string Znak { get; }

    public static string Czyste(string haslo) { haslo = (haslo ?? "").Trim(); return haslo.Length > MaxHasla ? haslo.Substring(0, MaxHasla) : haslo; }

    static string ostatni; static Szyfr gotowy;

    /// <summary>Zamek dla pokoju albo null, gdy pokój jest otwarty. Ostatni zostaje w pamięci, bo liczenie klucza celowo trwa.</summary>
    public static Szyfr Dla(string pokoj, string haslo)
    {
        haslo = Czyste(haslo); if (haslo == "" || pokoj == Pokoje.Ogolny) return null;
        string k = pokoj + "\n" + haslo; if (k != ostatni) { gotowy = new Szyfr(pokoj, haslo); ostatni = k; } return gotowy;
    }

    Szyfr(string pokoj, string haslo)
    {
        using var p = new Rfc2898DeriveBytes(haslo, Encoding.UTF8.GetBytes("rowerplock/" + pokoj), Powtorzen, HashAlgorithmName.SHA256); var glowny = p.GetBytes(32);
        byte[] Pochodny(string nazwa) { using var h = new HMACSHA256(glowny); return h.ComputeHash(Encoding.UTF8.GetBytes(nazwa)); }
        klucz = Pochodny("szyfr"); podpis = Pochodny("podpis"); Znak = BitConverter.ToString(Pochodny("znak"), 0, 4).Replace("-", "").ToLowerInvariant();
    }

    Aes Nowy(byte[] iv) => new AesManaged { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = klucz, IV = iv };

    /// <summary>Podpis obejmuje identyfikator nadawcy, więc pakietu nie da się wysłać jako ktoś inny.</summary>
    byte[] Podpisz(string kto, byte[] d, int od, int ile)
    {
        var n = Encoding.UTF8.GetBytes(kto); var c = new byte[n.Length + ile]; n.CopyTo(c, 0); Buffer.BlockCopy(d, od, c, n.Length, ile); using var h = new HMACSHA256(podpis); return h.ComputeHash(c);
    }

    public byte[] Zamknij(string kto, byte[] d)
    {
        var iv = new byte[DlIv]; los.GetBytes(iv); using var a = Nowy(iv); using var t = a.CreateEncryptor(); var s = t.TransformFinalBlock(d, 0, d.Length);
        var w = new byte[DlIv + s.Length + DlPodpisu]; iv.CopyTo(w, 0); s.CopyTo(w, DlIv); Buffer.BlockCopy(Podpisz(kto, w, 0, DlIv + s.Length), 0, w, DlIv + s.Length, DlPodpisu); return w;
    }

    /// <summary>Zwraca treść albo null, gdy pakiet nie powstał z tym samym hasłem.</summary>
    public byte[] Otworz(string kto, byte[] d, int od, int ile)
    {
        int tresc = ile - DlIv - DlPodpisu; if (tresc < 16 || tresc % 16 != 0) return null;
        var p = Podpisz(kto, d, od, DlIv + tresc); int roznica = 0; for (int i = 0; i < DlPodpisu; i++) roznica |= p[i] ^ d[od + DlIv + tresc + i]; if (roznica != 0) return null;
        var iv = new byte[DlIv]; Buffer.BlockCopy(d, od, iv, 0, DlIv);
        try { using var a = Nowy(iv); using var t = a.CreateDecryptor(); return t.TransformFinalBlock(d, od + DlIv, tresc); } catch (CryptographicException) { return null; }
    }
}
