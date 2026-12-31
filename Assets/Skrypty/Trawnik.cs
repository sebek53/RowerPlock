using UnityEngine;

/// <summary>Kępki trawy wokół gracza: rosną tylko tam, gdzie maska z ortofotomapy ma trawnik.</summary>
[DefaultExecutionOrder(111)]
public class Trawnik : MonoBehaviour
{
    public Mesh kepka; public Material material; public float zasieg = 26, odstep = .36f;
    const int NaRaz = 1023;
    Matrix4x4[][] m; int[] ile; int paczek; Vector3 srodek = Vector3.one * 1e6f; Transform kam;
    static readonly int Srodek = Shader.PropertyToID("_SrodekTrawy");

    void Start()
    {
        kam = Camera.main.transform; if (Jakosc.Przegladarka) odstep *= 1.3f;
        int n = Mathf.CeilToInt(Mathf.PI * (zasieg + 3) * (zasieg + 3) / (odstep * odstep) / NaRaz) + 1;
        m = new Matrix4x4[n][]; ile = new int[n]; for (int i = 0; i < n; i++) m[i] = new Matrix4x4[NaRaz];
        zasieg = 0;
    }

    void LateUpdate()
    {
        if (zasieg != Jakosc.Teraz.trawa) { zasieg = Jakosc.Teraz.trawa; material.SetFloat("_Zasieg", zasieg); srodek = Vector3.one * 1e6f; }
        if (zasieg <= 0) return;
        // Środek lekko przed kamerą, bo tam trawa jest widoczna
        Vector3 p = kam.position + Vector3.ProjectOnPlane(kam.forward, Vector3.up).normalized * (zasieg * .55f);
        Shader.SetGlobalVector(Srodek, p);
        if ((p - srodek).sqrMagnitude > 4) { srodek = p; Rozsiej(); }
        var gr = new Bounds(srodek, new Vector3(zasieg * 2 + 6, 40, zasieg * 2 + 6));
        for (int i = 0; i < paczek; i++)
            Graphics.RenderMeshInstanced(new RenderParams(material) { worldBounds = gr, receiveShadows = true, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off }, kepka, 0, m[i], ile[i]);
    }

    void Rozsiej()
    {
        var d = Otoczenie.Dane; float r = zasieg + 2.5f; int n = 0; paczek = 0;
        int x0 = Mathf.FloorToInt((srodek.x - r) / odstep), x1 = Mathf.CeilToInt((srodek.x + r) / odstep), z0 = Mathf.FloorToInt((srodek.z - r) / odstep), z1 = Mathf.CeilToInt((srodek.z + r) / odstep);
        for (int i = x0; i <= x1; i++)
            for (int j = z0; j <= z1; j++)
            {
                // Stałe losowanie z numeru pola: kępka nie zmienia miejsca, gdy gracz wraca
                uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663); h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                float a = (h & 1023) / 1023f, b = (h >> 10 & 1023) / 1023f, c = (h >> 20 & 1023) / 1023f;
                float x = (i + a) * odstep, z = (j + b) * odstep, dx = x - srodek.x, dz = z - srodek.z;
                if (dx * dx + dz * dz > r * r || !d.Trawa(x, z)) continue;
                float s = .75f + .6f * c, kat = a * 6.283f, co = Mathf.Cos(kat) * s, si = Mathf.Sin(kat) * s;
                var q = Matrix4x4.identity; q.m00 = co; q.m02 = si; q.m20 = -si; q.m22 = co; q.m11 = .7f + .7f * b; q.m03 = x; q.m13 = d.Teren(x, z) + .07f; q.m23 = z;
                m[paczek][n++] = q;
                if (n == NaRaz) { ile[paczek++] = n; n = 0; if (paczek == m.Length) return; }
            }
        if (n > 0) ile[paczek++] = n;
    }
}
