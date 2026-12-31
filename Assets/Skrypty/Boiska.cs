using System.Collections.Generic;
using UnityEngine;

/// <summary>Piłki, obręcze i bramki: rozstawia je na boiskach z mapy, liczy gole i kosze.</summary>
public class Boiska : MonoBehaviour
{
    public Mesh siatkaNoga, siatkaKosz; public Material material;
    public Pilka[] Pilki { get; private set; } = new Pilka[0];
    public event System.Action<string, int, Vector3> Trafienie;      // opis, punkty, miejsce

    public const float WysObreczy = 3.05f, PromienObreczy = .225f;
    public class Kosz { public Vector3 srodek; }
    class Bramka { public Vector3 srodek, naZewnatrz; }
    public readonly List<Kosz> Kosze = new List<Kosz>(); readonly List<Bramka> bramki = new List<Bramka>();
    Vector3[] poprz; float[] przerwa;

    void Start()
    {
        var pilki = new List<Pilka>(); var gladka = new PhysicsMaterial("obrecz") { bounciness = .35f };
        foreach (var b in Otoczenie.Dane.boiska)
        {
            Vector3 c = new Vector3(b.p[0], b.p[1], b.p[2]), os = new Vector3(b.os[0], 0, b.os[1]), bok = new Vector3(-os.z, 0, os.x);
            foreach (int zn in new[] { -1, 1 })
            {
                if (b.noga) { bramki.Add(new Bramka { srodek = c + os * (zn * b.a), naZewnatrz = os * zn }); continue; }
                var k = new Kosz { srodek = c + os * (zn * (b.a - 1.575f)) + Vector3.up * WysObreczy }; Kosze.Add(k); Obrecz(k.srodek, gladka);
            }
            for (int i = 0; i < 2; i++)
            {
                var g = new GameObject(b.noga ? "Pilka_noga" : "Pilka_kosz"); g.transform.SetParent(transform);
                g.transform.position = c + (b.noga ? bok * (i * 3f) : os * (i == 0 ? 6 : -6)) + Vector3.up * .3f;
                g.AddComponent<MeshFilter>().sharedMesh = b.noga ? siatkaNoga : siatkaKosz; g.AddComponent<MeshRenderer>().sharedMaterial = material;
                g.SetActive(false); g.AddComponent<Rigidbody>(); var p = g.AddComponent<Pilka>(); p.doKosza = !b.noga; p.nr = pilki.Count; g.SetActive(true); pilki.Add(p);
            }
        }
        Pilki = pilki.ToArray(); poprz = new Vector3[Pilki.Length]; przerwa = new float[Pilki.Length];
    }

    /// <summary>Obręcz z krótkich kapsuł; sama siatka tylko hamuje piłkę.</summary>
    void Obrecz(Vector3 c, PhysicsMaterial m)
    {
        const int n = 12; var g = new GameObject("Obrecz"); g.transform.SetParent(transform); g.transform.position = c;
        for (int i = 0; i < n; i++)
        {
            float a = (i + .5f) * 2 * Mathf.PI / n; var o = new GameObject("Czesc"); o.transform.SetParent(g.transform, false);
            o.transform.localPosition = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * PromienObreczy; o.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            var k = o.AddComponent<CapsuleCollider>(); k.direction = 2; k.radius = .012f; k.height = .14f; k.material = m;
        }
    }

    void FixedUpdate()
    {
        for (int i = 0; i < Pilki.Length; i++)
        {
            var p = Pilki[i]; Vector3 a = poprz[i], b = p.Cialo.position; poprz[i] = b; przerwa[i] -= Time.fixedDeltaTime;
            if (p.Trzymana || przerwa[i] > 0 || (a - b).sqrMagnitude > 1) continue;
            if (p.doKosza) SprawdzKosz(p, i, a, b); else SprawdzBramke(p, i, a, b);
        }
    }

    void SprawdzKosz(Pilka p, int i, Vector3 a, Vector3 b)
    {
        foreach (var k in Kosze)
        {
            if (a.y <= k.srodek.y || b.y > k.srodek.y || Plasko(b - k.srodek).magnitude > PromienObreczy - .04f) continue;
            przerwa[i] = 1; var v = p.Cialo.linearVelocity; p.Cialo.linearVelocity = new Vector3(v.x * .25f, v.y * .45f, v.z * .25f); Dzwiek.Graj("siatka", k.srodek, .8f);
            if (!p.Moja) return;
            float z = Plasko(p.SkadRzut - k.srodek).magnitude; int pkt = z > 6 ? 3 : 2; Trafienie?.Invoke($"KOSZ za {pkt}!  ({z:0.0} m)", pkt * 100, k.srodek); return;
        }
    }

    void SprawdzBramke(Pilka p, int i, Vector3 a, Vector3 b)
    {
        foreach (var g in bramki)
        {
            Vector3 d = b - g.srodek; float u = Vector3.Dot(d, g.naZewnatrz), w = Vector3.Dot(d, new Vector3(-g.naZewnatrz.z, 0, g.naZewnatrz.x));
            // Cała piłka za linią, między słupkami
            if (u < .12f || u > .9f || Vector3.Dot(a - g.srodek, g.naZewnatrz) > .12f || Mathf.Abs(w) > 1.5f || d.y > 2 || d.y < -.3f) continue;
            przerwa[i] = 3; Dzwiek.Graj("gwizdek", g.srodek, .6f); var q = p; StartCoroutine(Wznow(q));
            if (p.Moja) Trafienie?.Invoke($"GOL!  ({Plasko(p.SkadRzut - g.srodek).magnitude:0} m)", 200, g.srodek); return;
        }
    }

    System.Collections.IEnumerator Wznow(Pilka p) { yield return new WaitForSeconds(2.5f); if (!p.Trzymana) p.NaSrodek(); }

    static Vector3 Plasko(Vector3 v) { v.y = 0; return v; }

    /// <summary>Kosz, na który patrzy gracz, w zasięgu rzutu.</summary>
    public Kosz NaWprost(Vector3 p, Vector3 przod)
    {
        Kosz naj = null; float w = 1e9f;
        foreach (var k in Kosze) { Vector3 d = Plasko(k.srodek - p); float o = d.magnitude, kat = Vector3.Angle(d, przod); if (o < .6f || o > 13 || kat > 40) continue; float oc = o + kat * .1f; if (oc < w) { w = oc; naj = k; } }
        return naj;
    }

    /// <summary>Prędkość, z którą piłka rzucona pod danym kątem trafi w cel.</summary>
    public static Vector3 RzutDo(Vector3 z, Vector3 cel, float stopnie)
    {
        Vector3 d = Plasko(cel - z); float x = d.magnitude, y = cel.y - z.y, t = Mathf.Tan(stopnie * Mathf.Deg2Rad), c = Mathf.Cos(stopnie * Mathf.Deg2Rad);
        float v2 = 9.81f * x * x / (2 * c * c * Mathf.Max(.05f, x * t - y)); float v = Mathf.Sqrt(v2);
        return d.normalized * (v * c) + Vector3.up * (v * c * t + 9.81f * Time.fixedDeltaTime / 2);      // poprawka na krok fizyki
    }

    public Pilka Najblizsza(Vector3 p, float zasieg)
    {
        Pilka naj = null; foreach (var q in Pilki) { float o = (q.transform.position - p).magnitude; if (!q.Trzymana && o < zasieg) { zasieg = o; naj = q; } } return naj;
    }
}
