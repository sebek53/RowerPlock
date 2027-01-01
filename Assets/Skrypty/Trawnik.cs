using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Kępki trawy i kwiaty wokół gracza: rosną tylko tam, gdzie maska z ortofotomapy ma trawnik.
/// Trawa jest podzielona na kafle. Kafel liczy się raz, a potem karta dostaje tylko listę położeń kępek (3 kB),
/// bo wysyłanie pełnych macierzy co klatkę zajmowało w przeglądarce kilkanaście milisekund.
/// </summary>
[DefaultExecutionOrder(111)]
public class Trawnik : MonoBehaviour
{
    public Mesh kepka, kwiaty; public Material material; public float najdalej = 30, odstep = .32f;

    const int Bok = 14, Pelny = Bok * Bok, IleKwiatow = 24, Czesci = 4;      // rozmiary muszą pasować do tablicy w shaderze Zdzbla
    class Kafel { public readonly MaterialPropertyBlock trawa = new MaterialPropertyBlock(), kwiat = new MaterialPropertyBlock(); public int ileTrawy, ileKwiatow; public Bounds obszar; public Vector2Int nr; }

    readonly Dictionary<Vector2Int, Kafel> kafle = new Dictionary<Vector2Int, Kafel>(); readonly Stack<Kafel> wolne = new Stack<Kafel>(); readonly List<Vector2Int> usun = new List<Vector2Int>();
    readonly Vector4[] trawaKafla = new Vector4[Pelny], kwiatyKafla = new Vector4[Pelny];
    /// <summary>Gdzie stoi albo jedzie gracz: tam trawa się ugina.</summary>
    public static Vector3 Depcze; static readonly int NrDepcze = Shader.PropertyToID("_Depcze");
    readonly Mesh[] platy = new Mesh[Czesci]; Mesh platKwiatow; float zasieg = -1; Transform kam;
    static readonly int Srodek = Shader.PropertyToID("_SrodekTrawy"), Kepki = Shader.PropertyToID("_Kepki");

    void Start()
    {
        kam = Camera.main.transform; if (Jakosc.Przegladarka) odstep = .37f;
        for (int i = 0; i < Czesci; i++) platy[i] = Powiel(kepka, Pelny * (i + 1) / Czesci);
        platKwiatow = Powiel(kwiaty, IleKwiatow);
    }

    /// <summary>Siatka z wieloma kopiami wzoru; numer kopii w UV wskazuje shaderowi położenie kępki.</summary>
    static Mesh Powiel(Mesh wzor, int ile)
    {
        Vector3[] v = wzor.vertices; Color32[] k = wzor.colors32; int[] t = wzor.triangles; int n = v.Length;
        var v2 = new Vector3[n * ile]; var k2 = new Color32[n * ile]; var u2 = new Vector2[n * ile]; var t2 = new int[t.Length * ile];
        for (int i = 0; i < ile; i++)
        {
            System.Array.Copy(v, 0, v2, i * n, n); System.Array.Copy(k, 0, k2, i * n, n);
            for (int j = 0; j < n; j++) u2[i * n + j] = new Vector2(i, 0);
            for (int j = 0; j < t.Length; j++) t2[i * t.Length + j] = t[j] + i * n;
        }
        var m = new Mesh { name = wzor.name + "_x" + ile, indexFormat = IndexFormat.UInt32, vertices = v2, colors32 = k2, uv = u2, triangles = t2 }; m.UploadMeshData(true); return m;
    }

    void LateUpdate()
    {
        if (zasieg != Jakosc.Teraz.trawa) { zasieg = Mathf.Min(najdalej, Jakosc.Teraz.trawa); material.SetFloat("_Zasieg", zasieg); }
        if (zasieg <= 0) return;
        // Środek przed kamerą, bo tam trawa jest widoczna
        Vector3 s = kam.position + Vector3.ProjectOnPlane(kam.forward, Vector3.up).normalized * (zasieg * .75f);
        Shader.SetGlobalVector(Srodek, s); Shader.SetGlobalVector(NrDepcze, Depcze);

        // Kafle z zapasem poza widoczną trawą: nowe powstają po dwa na klatkę, zanim gracz do nich dojedzie
        float bok = Bok * odstep, blisko = zasieg + bok * .71f, zapas = blisko + 5; int doZrobienia = 2;
        int x0 = Mathf.FloorToInt((s.x - zapas) / bok), x1 = Mathf.FloorToInt((s.x + zapas) / bok), z0 = Mathf.FloorToInt((s.z - zapas) / bok), z1 = Mathf.FloorToInt((s.z + zapas) / bok);
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                float dx = (x + .5f) * bok - s.x, dz = (z + .5f) * bok - s.z, d2 = dx * dx + dz * dz; if (d2 > zapas * zapas) continue;
                var nr = new Vector2Int(x, z); bool widac = d2 < blisko * blisko;
                if (!kafle.TryGetValue(nr, out var k)) { if (!widac && doZrobienia-- <= 0) continue; kafle[nr] = k = Rozsiej(nr, bok); }
                if (!widac) continue;
                if (k.ileTrawy > 0) Rysuj(platy[(k.ileTrawy - 1) * Czesci / Pelny], k.trawa, k);
                if (k.ileKwiatow > 0) Rysuj(platKwiatow, k.kwiat, k);
            }
        if (kafle.Count < 220) return;
        foreach (var p in kafle) if (((p.Key + Vector2.one * .5f) * bok - new Vector2(s.x, s.z)).sqrMagnitude > zapas * zapas) usun.Add(p.Key);
        foreach (var nr in usun) { wolne.Push(kafle[nr]); kafle.Remove(nr); }
        usun.Clear();
    }

    void Rysuj(Mesh siatka, MaterialPropertyBlock blok, Kafel k) =>
        Graphics.RenderMesh(new RenderParams(material) { worldBounds = k.obszar, matProps = blok, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off, lightProbeUsage = LightProbeUsage.Off }, siatka, 0, Matrix4x4.identity);

    Kafel Rozsiej(Vector2Int nr, float bok)
    {
        var d = Otoczenie.Dane; var kafel = wolne.Count > 0 ? wolne.Pop() : new Kafel(); int n = 0, nk = 0; float dol = 1e6f, gora = -1e6f;
        for (int i = nr.x * Bok; i < (nr.x + 1) * Bok; i++)
            for (int j = nr.y * Bok; j < (nr.y + 1) * Bok; j++)
            {
                // Stałe losowanie z numeru pola: kępka nie zmienia miejsca, gdy gracz wraca
                uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663); h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                float a = (h & 1023) / 1023f, b = (h >> 10 & 1023) / 1023f, c = (h >> 20 & 1023) / 1023f, x = (i + a) * odstep, z = (j + b) * odstep;
                if (!d.Trawa(x, z)) continue;
                // Raz wyższa, raz niższa trawa, a kwiaty w skupiskach
                float y = d.Teren(x, z) + .06f, bujna = Mathf.PerlinNoise(x * .09f + 500, z * .09f + 500); dol = Mathf.Min(dol, y); gora = Mathf.Max(gora, y);
                trawaKafla[n++] = new Vector4(x, y, z, .60f + .55f * b + 1.15f * bujna * bujna);
                if (nk < IleKwiatow && c < .22f && Mathf.PerlinNoise(x * .07f + 900, z * .07f + 100) > .55f) kwiatyKafla[nk++] = new Vector4(x, y, z, .8f + .4f * b);
            }
        kafel.nr = nr; kafel.ileTrawy = n; kafel.ileKwiatow = nk; if (n == 0) return kafel;
        System.Array.Clear(trawaKafla, n, Pelny - n); System.Array.Clear(kwiatyKafla, nk, Pelny - nk);       // wysokość 0 chowa niepotrzebne kopie
        kafel.trawa.SetVectorArray(Kepki, trawaKafla); kafel.kwiat.SetVectorArray(Kepki, kwiatyKafla);
        kafel.obszar = new Bounds(new Vector3((nr.x + .5f) * bok, (dol + gora) / 2 + .2f, (nr.y + .5f) * bok), new Vector3(bok + 1, gora - dol + 1, bok + 1));
        return kafel;
    }
}
