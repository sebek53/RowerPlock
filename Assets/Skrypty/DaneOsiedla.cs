using UnityEngine;

/// <summary>Dane osiedla z pliku osiedle.json: drzewa, napisy, wysokość terenu i maska trawników.</summary>
public class DaneOsiedla
{
    [System.Serializable] public class Napis { public string t, t2; public float[] p, n; public int typ; public float s; }

#pragma warning disable 649
    public float[] drzewa, terenZ;
    public Napis[] napisy;
    public int maskaX, maskaY, maskaN, terenX, terenY, terenKrok, terenNx, terenNy;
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

    public float Teren(float x, float z)
    {
        float a = Mathf.Clamp((-x - terenX) / terenKrok, 0, terenNx - 1.001f), b = Mathf.Clamp((-z - terenY) / terenKrok, 0, terenNy - 1.001f);
        int i = (int)a, j = (int)b, k = j * terenNx + i; a -= i; b -= j;
        return Mathf.Lerp(Mathf.Lerp(terenZ[k], terenZ[k + 1], a), Mathf.Lerp(terenZ[k + terenNx], terenZ[k + terenNx + 1], a), b);
    }
}
