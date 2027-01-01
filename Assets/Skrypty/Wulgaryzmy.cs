using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Rozpoznaje wulgaryzmy, także pisane z cyframi, gwiazdkami, kropkami, odstępami i powtórzonymi literami.
/// Sprawdza całe wyrazy, żeby nie karać za zwykłe słowa (pedał w rowerze, krwawy, Chojnice).
/// </summary>
public static class Wulgaryzmy
{
    // Wyrazy są już bez polskich znaków i bez podwójnych liter
    static readonly Regex Rdzenie = new Regex("k[uv]rw|kurew|qrw|chuj|^huj|[zo]huj|pierd|jeb|pizd|cwel|dziwk|kutas|fiut|gown|sukins|fuck|shit|bitch|cunt|ashol|nig(a|u)|" +
        "^choj$|^cip(a|y|e|o|ka|ki|ke)$|^dup(a|y|e|ie|sko|ek)$|^suk(a|o)$|^(za|ze|wy|na|ob|po)?sra(c|j|l|la|m|sz|ny|na|nie)$|^(wy|prze|po)?rucha(c|j|l|m|ny|na|nie)$|^(dick|pusy|niger|nigers)$");
    static readonly Regex Gwiazdki = new Regex(@"(^|[^\w*])(k[*#]+r?w|ku[*#]+w?a|c?h[*#]+j|j[*#]+b|p[*#]+(r?d|zd)|f[*#]+c?k)");

    static char Zwykla(char c)
    {
        int i = "ąćęłńóśźż0134578@$!|€".IndexOf(c); return i < 0 ? c : "acelnoszzoieastbasiie"[i];
    }

    public static bool Zawiera(string s)
    {
        s = (s ?? "").ToLowerInvariant(); if (Gwiazdki.IsMatch(s)) return true; var pojedyncze = new StringBuilder();
        foreach (var wyraz in s.Split(' ', ',', ';', '?', ':', '"', '(', ')', '\n', '\t'))
        {
            var b = new StringBuilder(); foreach (char z in wyraz.TrimEnd('!')) { char c = Zwykla(z); if (c >= 'a' && c <= 'z' && (b.Length == 0 || b[b.Length - 1] != c)) b.Append(c); }
            if (b.Length == 0) continue; if (Rdzenie.IsMatch(b.ToString())) return true;
            // Litery rozdzielone odstępami składają się w jeden wyraz
            if (b.Length == 1) { if (pojedyncze.Length == 0 || pojedyncze[pojedyncze.Length - 1] != b[0]) pojedyncze.Append(b[0]); } else if (Zly(pojedyncze)) return true;
        }
        return Zly(pojedyncze);
    }

    static bool Zly(StringBuilder b) { bool zly = b.Length > 2 && Rdzenie.IsMatch(b.ToString()); b.Clear(); return zly; }
}
