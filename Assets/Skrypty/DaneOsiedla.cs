using UnityEngine;

/// <summary>Dane osiedla z pliku osiedle.json: drzewa, napisy, wysokość terenu i maska trawników.</summary>
public class DaneOsiedla
{
    [System.Serializable] public class Napis { public string t, t2; public float[] p, n; public int typ; public float s; }

    /// <summary>Sprzęt na placu zabaw: huśtawka (p to zawieszenie, r długość łańcucha), karuzela albo trampolina (r promień).</summary>
    [System.Serializable] public class Ruchomy { public string rodzaj; public float[] p; public float kat, r; }

    [System.Serializable] public class Boisko { public bool noga; public float[] p, os; public float a, b; }

#pragma warning disable 649
    public float[] klatki;                            // wejścia do bloków: x, y, z drzwi, kierunek na zewnątrz (x, z), piętra, wysokość dachu
    public float[] drzewa, terenZ, parking;           // parking: x, y, z, kierunek, typ i kolor każdego auta
    public float[] cisza;                            // obrys cmentarza: x, z kolejnych rogów
    public Boisko[] boiska;
    public Napis[] napisy; public Ruchomy[] ruchome;
    public int maskaX, maskaY, maskaN, terenX, terenY, terenKrok, terenNx, terenNy; public float woda;      // woda: poziom Wisły
#pragma warning restore 649
    [System.NonSerialized] byte[] maska;

    public static DaneOsiedla Wczytaj(TextAsset json, TextAsset maska)
    {
        var d = JsonUtility.FromJson<DaneOsiedla>(json.text); d.maska = maska.bytes; return d;
    }

    // Dane mają osie z Blendera: x = -X, y = -Z układu gry
    public bool Trawa(float x, float z)
    {
        int i = Mathf.FloorToInt((-x - maskaX) * 2), j = Mathf.FloorToInt((-z - maskaY) * 2);
        if (i < 0 || j < 0 || i >= maskaN || j >= maskaN) return false;
        return (maska[(j * maskaN + i) >> 3] >> (i & 7) & 1) != 0;
    }

    /// <summary>Cmentarz: nie buduje się tu baz i nie rzuca kamieniami ani petardami.</summary>
    public bool Cisza(Vector3 p)
    {
        bool w = false; int n = cisza.Length / 2; for (int i = 0, j = n - 1; i < n; j = i++) { float ax = cisza[2 * i], az = cisza[2 * i + 1], bx = cisza[2 * j], bz = cisza[2 * j + 1]; if (az > p.z != bz > p.z && p.x < (bx - ax) * (p.z - az) / (bz - az) + ax) w = !w; }
        return w;
    }

    /// <summary>Usuwa trawę z prostokąta.</summary>
    public void Wytnij(Bounds b)
    {
        int i0 = Mathf.FloorToInt((-b.max.x - maskaX) * 2), i1 = Mathf.CeilToInt((-b.min.x - maskaX) * 2), j0 = Mathf.FloorToInt((-b.max.z - maskaY) * 2), j1 = Mathf.CeilToInt((-b.min.z - maskaY) * 2);
        for (int j = Mathf.Max(0, j0); j < Mathf.Min(maskaN, j1); j++)
            for (int i = Mathf.Max(0, i0); i < Mathf.Min(maskaN, i1); i++) { int k = j * maskaN + i; maska[k >> 3] &= (byte)~(1 << (k & 7)); }
    }

    public float Teren(float x, float z)
    {
        float a = Mathf.Clamp((-x - terenX) / terenKrok, 0, terenNx - 1.001f), b = Mathf.Clamp((-z - terenY) / terenKrok, 0, terenNy - 1.001f);
        int i = (int)a, j = (int)b, k = j * terenNx + i; a -= i; b -= j;
        return Mathf.Lerp(Mathf.Lerp(terenZ[k], terenZ[k + 1], a), Mathf.Lerp(terenZ[k + terenNx], terenZ[k + terenNx + 1], a), b);
    }
}
