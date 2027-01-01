using UnityEngine;

/// <summary>Liście i pyłki niesione wiatrem wokół kamery. Jedna mała siatka przeliczana co klatkę.</summary>
public class Listki : MonoBehaviour
{
    public Material material;
    const int Ile = 46; const float Zasieg = 16, Wysoko = 6;
    readonly Vector3[] p = new Vector3[Ile], os = new Vector3[Ile], v = new Vector3[Ile * 4], n = new Vector3[Ile * 4]; readonly float[] faza = new float[Ile], rozmiar = new float[Ile]; Mesh siatka; MaterialPropertyBlock blok; Transform kam;

    void Start()
    {
        kam = Camera.main.transform; blok = new MaterialPropertyBlock(); blok.SetColor(Parking.Kolor, Color.white); var k = new Color32[Ile * 4]; var t = new int[Ile * 12]; var barwy = new[] { new Color32(120, 140, 50, 40), new Color32(170, 140, 50, 40), new Color32(150, 90, 40, 40), new Color32(90, 120, 50, 40), new Color32(226, 226, 214, 30) };
        for (int i = 0; i < Ile; i++)
        {
            p[i] = new Vector3(Random.Range(-Zasieg, Zasieg), Random.Range(0, Wysoko), Random.Range(-Zasieg, Zasieg)); os[i] = Random.onUnitSphere; faza[i] = Random.value * 6.28f; var kol = barwy[i % barwy.Length]; rozmiar[i] = i % barwy.Length == 4 ? .012f : Random.Range(.022f, .042f);
            for (int j = 0; j < 4; j++) k[i * 4 + j] = kol; int s = i * 4, c = i * 12; foreach (int x in new[] { 0, 1, 2, 0, 2, 3, 2, 1, 0, 3, 2, 0 }) t[c++] = s + x;
        }
        siatka = new Mesh { name = "Listki" }; siatka.MarkDynamic(); siatka.vertices = v; siatka.normals = n; siatka.colors32 = k; siatka.triangles = t;
    }

    void LateUpdate()
    {
        if (Kanaly.Wewnatrz || Jakosc.Teraz.trawa <= 0) return; float dt = Time.deltaTime, w = Dzwiek.Podmuch, czas = Time.time; Vector3 c = kam.position; float ziemia = Otoczenie.Dane.Teren(c.x, c.z);
        for (int i = 0; i < Ile; i++)
        {
            float f = czas * 1.7f + faza[i]; Vector3 q = p[i] + new Vector3(.84f * (.5f + 5.5f * w) + Mathf.Sin(f) * .5f, -.35f + w * 1.1f * Mathf.Sin(f * .7f), .54f * (.5f + 5.5f * w) + Mathf.Cos(f * 1.3f) * .5f) * dt;
            // Obszar przesuwa się z kamerą: liść, który wyleci z jednej strony, wraca z drugiej
            q.x = c.x + Mathf.Repeat(q.x - c.x + Zasieg, 2 * Zasieg) - Zasieg; q.z = c.z + Mathf.Repeat(q.z - c.z + Zasieg, 2 * Zasieg) - Zasieg; q.y = ziemia + Mathf.Repeat(q.y - ziemia, Wysoko); p[i] = q;
            var o = Quaternion.AngleAxis((czas * (90 + 160 * w) + faza[i] * 57) % 360, os[i]); Vector3 a = o * Vector3.right * rozmiar[i] * .55f, b = o * Vector3.forward * rozmiar[i], m = o * Vector3.up; if (m.y < 0) m = -m;
            int s = i * 4; v[s] = q - b; v[s + 1] = q - a; v[s + 2] = q + b; v[s + 3] = q + a; for (int j = 0; j < 4; j++) n[s + j] = m;
        }
        siatka.vertices = v; siatka.normals = n; siatka.bounds = new Bounds(c, Vector3.one * 40); Graphics.DrawMesh(siatka, Matrix4x4.identity, material, 0, null, 0, blok, false, false);
    }
}
