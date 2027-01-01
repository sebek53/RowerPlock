using System.Collections.Generic;
using UnityEngine;

/// <summary>Urozmaicenia trawników: kretowiska, na których pojazd podskakuje, i psie kupy, w które można wdepnąć.</summary>
public class Niespodzianki : MonoBehaviour
{
    public Mesh kupa, kretowisko; public Material material; public TextAsset json; public Rower rower; public Pieszy pieszy; public Gra gra;
    const int IleKup = 170, IleKopcow = 190, NaRaz = 40; const float Widac = 48;
    class Rzecz { public Vector3 p; public Matrix4x4 m; public float skala, kat, wroci; public bool kopiec; }
    readonly List<Rzecz> rzeczy = new List<Rzecz>(); readonly Matrix4x4[] kupy = new Matrix4x4[NaRaz], kopce = new Matrix4x4[NaRaz]; MaterialPropertyBlock blok; float ostatnia; Transform kam;
    public int Kup { get; private set; } public int Kopcow { get; private set; } public int Wdepniete { get; private set; }

    void Start()
    {
        kam = Camera.main.transform; blok = new MaterialPropertyBlock(); blok.SetColor(Parking.Kolor, Color.white); var d = DaneZycia.Wczytaj(json); var los = new System.Random(77); float L(float a, float b) => a + (b - a) * (float)los.NextDouble(); var dane = Otoczenie.Dane;
        // Psy załatwiają się blisko chodników, krety kopią dalej, po kilka kopców obok siebie
        for (int i = 0; i < 6000 && (Kup < IleKup || Kopcow < IleKopcow); i++)
        {
            int w = los.Next(d.wezly.Length / 2); bool kopiec = i % 2 == 0; float kat = L(0, 6.28f), r = kopiec ? L(4, 14) : L(1.3f, 5), x = d.wezly[2 * w] + Mathf.Cos(kat) * r, z = d.wezly[2 * w + 1] + Mathf.Sin(kat) * r;
            if (!kopiec) { if (Kup < IleKup && dane.Trawa(x, z)) { Dodaj(x, z, L(.85f, 1.3f), L(0, 360), false); Kup++; } continue; }
            for (int j = los.Next(2, 6); j > 0 && Kopcow < IleKopcow; j--) { float x2 = x + L(-1.8f, 1.8f), z2 = z + L(-1.8f, 1.8f); if (dane.Trawa(x2, z2) && dane.Trawa(x2 + .4f, z2) && dane.Trawa(x2 - .4f, z2)) { Dodaj(x2, z2, L(.7f, 1.25f), L(0, 360), true); Kopcow++; } }
        }
        Debug.Log($"[NIESPODZIANKI] kup {Kup}, kretowisk {Kopcow}");
    }

    void Dodaj(float x, float z, float skala, float kat, bool kopiec)
    {
        var p = DaneZycia.NaZiemi(new Vector3(x, 0, z)); rzeczy.Add(new Rzecz { p = p, skala = skala, kat = kat, kopiec = kopiec, m = Matrix4x4.TRS(p, Quaternion.Euler(0, kat, 0), Vector3.one * skala) });
    }

    public Vector3 Najblizsza(Vector3 p, bool kopiec) { Vector3 n = p; float d = 1e9f; foreach (var r in rzeczy) if (r.kopiec == kopiec && (r.p - p).sqrMagnitude < d) { d = (r.p - p).sqrMagnitude; n = r.p; } return n; }

    void Update()
    {
        Vector3 oko = kam.position, ja = rower.Pieszo ? pieszy.transform.position : rower.transform.position; int a = 0, b = 0; bool gracz = !Kanaly.Wewnatrz && !rower.Rozbity;
        foreach (var r in rzeczy)
        {
            if ((r.p - oko).sqrMagnitude > Widac * Widac) continue;
            if (r.wroci > 0 && Time.time > r.wroci) { r.wroci = 0; r.m = Matrix4x4.TRS(r.p, Quaternion.Euler(0, r.kat, 0), Vector3.one * r.skala); }
            if (gracz && (r.p - ja).sqrMagnitude < 2.5f) Sprawdz(r, ja);
            if (r.kopiec) { kopce[a++] = r.m; if (a == NaRaz) { Rysuj(kretowisko, kopce, ref a); } } else { kupy[b++] = r.m; if (b == NaRaz) Rysuj(kupa, kupy, ref b); }
        }
        Rysuj(kretowisko, kopce, ref a); Rysuj(kupa, kupy, ref b);
    }

    void Rysuj(Mesh m, Matrix4x4[] t, ref int n) { if (n > 0) Graphics.DrawMeshInstanced(m, 0, material, t, n, blok, UnityEngine.Rendering.ShadowCastingMode.Off); n = 0; }

    void Sprawdz(Rzecz r, Vector3 ja)
    {
        Vector3 v = rower.Pieszo ? pieszy.Predkosc : rower.PredkoscLiniowa; if (v.magnitude < .4f || Time.time - ostatnia < .5f) return;
        bool trafil;
        if (rower.Pieszo) { Vector3 d = r.p - ja; trafil = Mathf.Abs(d.y) < .25f && d.x * d.x + d.z * d.z < .2f * .2f; }
        else { Vector3 d = rower.transform.InverseTransformPoint(r.p); trafil = rower.NaZiemi && Mathf.Abs(d.y) < .3f && Mathf.Abs(d.x) < (r.kopiec ? .22f : .12f) && Mathf.Abs(d.z) < .8f; }
        if (!trafil) return;
        if (r.kopiec) { if (rower.Pieszo || v.magnitude < 2.5f) return; ostatnia = Time.time; rower.Cialo.linearVelocity += Vector3.up * Mathf.Min(1.9f, .5f + v.magnitude * .14f); Dzwiek.Graj("szelest", r.p, .6f, .7f); return; }
        if (r.wroci > 0) return; ostatnia = Time.time; Wdepniete++; r.wroci = Time.time + 120; r.m = Matrix4x4.TRS(r.p, Quaternion.Euler(0, r.kat, 0), new Vector3(1.5f, .3f, 1.5f) * r.skala);
        Dzwiek.Graj("plask", r.p, .9f, Random.Range(.9f, 1.1f)); gra.Komunikat(rower.Pieszo ? "Fuj! Wdepnąłeś w psią kupę" : "Fuj! Psia kupa na kole", 3);
    }
}
