using UnityEngine;

/// <summary>Dane z zycie.json: chodniki, trasy wyzwań, kapsle i stada gołębi (skrypt Narzedzia/zycie.py).</summary>
[System.Serializable]
public class DaneZycia
{
    [System.Serializable] public class Wyzwanie { public string nazwa; public float dlugosc; public float[] p; }
[System.Serializable] public class Siec { public float[] w; public int[] k, v; }   // punkty x, z, pary połączonych numerów i dozwolona prędkość na ulicach
    [System.Serializable] public class Miejsce { public string nazwa; public float x, z, r; }
#pragma warning disable 649
    public float[] wezly, kapsle, golebie; public int[] krawedzie; public Wyzwanie[] wyzwania;
    public int naOsiedlu;                                        // tyle pierwszych punktów chodników leży na osiedlu, reszta w śródmieściu
    public Miejsce[] miejsca; public float[] mapa, skrzynie;      // miejsca do odkrycia, rogi obrazka mapy i ukryte skrzynie
    public Siec ulice, biegowe; public float[] wlazy; public int[] tunele; public int tuneleOsiedla; public string[] nazwyWlazow;
#pragma warning restore 649
    static DaneZycia wczytane;
    /// <summary>Plik czytany jest raz, dla wszystkich skryptów.</summary>
    public static DaneZycia Wczytaj(TextAsset json) => wczytane ??= JsonUtility.FromJson<DaneZycia>(json.text);

    /// <summary>Wszystko poza graczami, autami, piłkami i kamieniami.</summary>
    public const int Podloze = ~((1 << 8) | (1 << 9) | (1 << 10) | (1 << 11) | (1 << 12) | (1 << 14) | (1 << 2));

    /// <summary>Punkt nr i z listy x, z postawiony na ziemi.</summary>
    public static Vector3 NaZiemi(float[] xz, int i) => NaZiemi(new Vector3(xz[2 * i], 0, xz[2 * i + 1]));
    public static Vector3 NaZiemi(Vector3 p)
    {
        p.y = Otoczenie.Dane.Teren(p.x, p.z);
        return Physics.Raycast(p + Vector3.up * 2.4f, Vector3.down, out var h, 9, Podloze, QueryTriggerInteraction.Ignore) ? h.point : p;
    }
}
