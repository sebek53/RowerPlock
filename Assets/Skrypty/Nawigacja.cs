using System.Collections.Generic;
using UnityEngine;

/// <summary>Sieć punktów na mapie i najkrótsza droga między nimi (algorytm A*).</summary>
public class Nawigacja
{
    public readonly Vector2[] Punkty; readonly int[] limity; readonly int[][] sasiedzi;
    readonly float[] koszt, ocena; readonly int[] skad, runda; readonly List<int> kopiec = new List<int>(); int nr;

    public Nawigacja(DaneZycia.Siec d)
    {
        limity = d.v; int n = d.w.Length / 2; Punkty = new Vector2[n]; sasiedzi = new int[n][]; koszt = new float[n]; ocena = new float[n]; skad = new int[n]; runda = new int[n];
        var s = new List<int>[n]; for (int i = 0; i < n; i++) { Punkty[i] = new Vector2(d.w[2 * i], d.w[2 * i + 1]); s[i] = new List<int>(3); }
        for (int i = 0; i < d.k.Length; i += 2) { s[d.k[i]].Add(d.k[i + 1]); s[d.k[i + 1]].Add(d.k[i]); }
        for (int i = 0; i < n; i++) sasiedzi[i] = s[i].ToArray();
    }

    /// <summary>Dozwolona prędkość na ulicy w km/h.</summary>
    public int Limit(int i) => limity != null && i < limity.Length ? limity[i] : 50;

    /// <summary>Odległość punktu od odcinków wychodzących z węzła i.</summary>
    public float Odleglosc(int i, Vector2 p)
    {
        float naj = (Punkty[i] - p).magnitude; foreach (int j in sasiedzi[i]) { Vector2 k = Punkty[j] - Punkty[i]; naj = Mathf.Min(naj, (Punkty[i] + k * Mathf.Clamp01(Vector2.Dot(p - Punkty[i], k) / Mathf.Max(.01f, k.sqrMagnitude)) - p).magnitude); } return naj;
    }

    /// <summary>Kierunek ulicy w węźle i.</summary>
    public Vector2 Kierunek(int i) => sasiedzi[i].Length > 0 ? (Punkty[sasiedzi[i][0]] - Punkty[i]).normalized : Vector2.up;

    public static Vector2 Plasko(Vector3 p) => new Vector2(p.x, p.z);

    public int Najblizszy(Vector3 p)
    {
        Vector2 q = Plasko(p); int naj = 0; float d = float.MaxValue;
        for (int i = 0; i < Punkty.Length; i++) { float x = (Punkty[i] - q).sqrMagnitude; if (x < d) { d = x; naj = i; } }
        return naj;
    }

    /// <summary>Losowy punkt w pierścieniu wokół miejsca; -1, gdy takiego nie ma.</summary>
    public int Losowy(Vector3 p, float od, float doo)
    {
        Vector2 q = Plasko(p); int wybrany = -1, ile = 0;
        for (int i = 0; i < Punkty.Length; i++) { float d = (Punkty[i] - q).magnitude; if (d >= od && d <= doo && Random.Range(0, ++ile) == 0) wybrany = i; }
        return wybrany;
    }

    /// <summary>Wpisuje do listy punkty od a do b. Zwraca false, gdy nie ma przejścia.</summary>
    public bool Trasa(int a, int b, List<Vector2> wynik)
    {
        wynik.Clear(); nr++; kopiec.Clear(); koszt[a] = 0; skad[a] = -1; runda[a] = nr; ocena[a] = (Punkty[a] - Punkty[b]).magnitude; Wloz(a);
        while (kopiec.Count > 0)
        {
            int x = Wyjmij(); if (x == b) { for (int i = b; i >= 0; i = skad[i]) wynik.Add(Punkty[i]); wynik.Reverse(); return true; }
            foreach (int y in sasiedzi[x])
            {
                float k = koszt[x] + (Punkty[x] - Punkty[y]).magnitude; if (runda[y] == nr && k >= koszt[y] - 1e-4f) continue;
                runda[y] = nr; koszt[y] = k; skad[y] = x; ocena[y] = k + (Punkty[y] - Punkty[b]).magnitude; Wloz(y);
            }
        }
        return false;
    }

    // Kopiec binarny: na górze punkt o najmniejszej ocenie. Powtórzony wpis tylko wydłuża kolejkę.
    void Wloz(int x)
    {
        kopiec.Add(x); int i = kopiec.Count - 1;
        while (i > 0 && ocena[kopiec[(i - 1) / 2]] > ocena[kopiec[i]]) { (kopiec[i], kopiec[(i - 1) / 2]) = (kopiec[(i - 1) / 2], kopiec[i]); i = (i - 1) / 2; }
    }
    int Wyjmij()
    {
        int w = kopiec[0], o = kopiec.Count - 1; kopiec[0] = kopiec[o]; kopiec.RemoveAt(o);
        for (int i = 0; ;)
        {
            int l = 2 * i + 1, m = i; if (l < o && ocena[kopiec[l]] < ocena[kopiec[m]]) m = l; if (l + 1 < o && ocena[kopiec[l + 1]] < ocena[kopiec[m]]) m = l + 1;
            if (m == i) return w; (kopiec[i], kopiec[m]) = (kopiec[m], kopiec[i]); i = m;
        }
    }
}
