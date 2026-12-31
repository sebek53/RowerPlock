using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Kępki trawy i kwiaty wokół gracza: rosną tylko tam, gdzie maska z ortofotomapy ma trawnik.</summary>
[DefaultExecutionOrder(111)]
public class Trawnik : MonoBehaviour
{
    public Mesh kepka, kwiaty; public Material material; public float najdalej = 30, odstep = .32f;
    const int NaRaz = 1023;
    float zasieg = -1; Vector3 srodek = Vector3.one * 1e6f; Transform kam; Zestaw trawa, kwiat;
    static readonly int Srodek = Shader.PropertyToID("_SrodekTrawy");

    /// <summary>Kopie jednej siatki podzielone na paczki, bo karta rysuje najwyżej 1023 naraz.</summary>
    class Zestaw
    {
        readonly Mesh siatka; readonly Matrix4x4[][] m; int n;
        public Zestaw(Mesh s, int ile) { siatka = s; m = new Matrix4x4[ile / NaRaz + 1][]; for (int i = 0; i < m.Length; i++) m[i] = new Matrix4x4[NaRaz]; }
        public void Czysc() => n = 0;
        public void Dodaj(in Matrix4x4 q) { if (n < m.Length * NaRaz) { m[n / NaRaz][n % NaRaz] = q; n++; } }
        public void Rysuj(in RenderParams p) { for (int i = 0; i * NaRaz < n; i++) Graphics.RenderMeshInstanced(p, siatka, 0, m[i], Mathf.Min(NaRaz, n - i * NaRaz)); }
    }

    void Start()
    {
        kam = Camera.main.transform; if (Jakosc.Przegladarka) odstep = .37f;
        int n = Mathf.CeilToInt(Mathf.PI * (najdalej + 3) * (najdalej + 3) / (odstep * odstep));
        trawa = new Zestaw(kepka, n); kwiat = new Zestaw(kwiaty, n / 8);
    }

    void LateUpdate()
    {
        if (zasieg != Jakosc.Teraz.trawa) { zasieg = Mathf.Min(najdalej, Jakosc.Teraz.trawa); material.SetFloat("_Zasieg", zasieg); srodek = Vector3.one * 1e6f; }
        if (zasieg <= 0) return;
        // Środek przed kamerą, bo tam trawa jest widoczna
        Vector3 p = kam.position + Vector3.ProjectOnPlane(kam.forward, Vector3.up).normalized * (zasieg * .75f);
        Shader.SetGlobalVector(Srodek, p);
        if ((p - srodek).sqrMagnitude > 4) { srodek = p; Rozsiej(); }
        var rp = new RenderParams(material) { worldBounds = new Bounds(srodek, new Vector3(zasieg * 2 + 6, 40, zasieg * 2 + 6)), receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off };
        trawa.Rysuj(rp); kwiat.Rysuj(rp);
    }

    void Rozsiej()
    {
        var d = Otoczenie.Dane; float r = zasieg + 2.5f; trawa.Czysc(); kwiat.Czysc();
        int x0 = Mathf.FloorToInt((srodek.x - r) / odstep), x1 = Mathf.CeilToInt((srodek.x + r) / odstep), z0 = Mathf.FloorToInt((srodek.z - r) / odstep), z1 = Mathf.CeilToInt((srodek.z + r) / odstep);
        for (int i = x0; i <= x1; i++)
            for (int j = z0; j <= z1; j++)
            {
                // Stałe losowanie z numeru pola: kępka nie zmienia miejsca, gdy gracz wraca
                uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663); h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                float a = (h & 1023) / 1023f, b = (h >> 10 & 1023) / 1023f, c = (h >> 20 & 1023) / 1023f;
                float x = (i + a) * odstep, z = (j + b) * odstep, dx = x - srodek.x, dz = z - srodek.z;
                if (dx * dx + dz * dz > r * r || !d.Trawa(x, z)) continue;
                // Raz wyższa, raz niższa trawa, a kwiaty w skupiskach
                float bujna = Mathf.PerlinNoise(x * .09f + 500, z * .09f + 500), s = .85f + .5f * c, kat = a * 6.283f, co = Mathf.Cos(kat) * s, si = Mathf.Sin(kat) * s;
                var q = Matrix4x4.identity; q.m00 = co; q.m02 = si; q.m20 = -si; q.m22 = co; q.m11 = .45f + .45f * b + .75f * bujna; q.m03 = x; q.m13 = d.Teren(x, z) + .06f; q.m23 = z;
                trawa.Dodaj(q);
                if (c < .22f && Mathf.PerlinNoise(x * .07f + 900, z * .07f + 100) > .55f) { q.m11 = .8f + .4f * b; kwiat.Dodaj(q); }
            }
    }
}
