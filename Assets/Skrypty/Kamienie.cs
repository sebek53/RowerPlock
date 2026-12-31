using UnityEngine;

/// <summary>Kamienie do rzucania: stały zapas, najstarszy wraca do ręki. Trafione jadące auto trąbi i staje.</summary>
public class Kamienie : MonoBehaviour
{
    public Mesh siatka; public Material material;
    const int Ile = 24; Rigidbody[] kamienie; int nast;
    // Ostatni rzut do wysłania innym graczom
    public byte Numer { get; private set; } public Vector3 Skad { get; private set; } public Vector3 Predkosc { get; private set; }

    void Start()
    {
        kamienie = new Rigidbody[Ile]; var m = new PhysicsMaterial("kamien") { bounciness = .3f, dynamicFriction = .7f, staticFriction = .8f };
        for (int i = 0; i < Ile; i++)
        {
            var g = new GameObject("Kamien") { layer = 12 }; g.transform.SetParent(transform); g.transform.localScale = Vector3.one * (.75f + i % 5 * .12f);
            g.AddComponent<MeshFilter>().sharedMesh = siatka; g.AddComponent<MeshRenderer>().sharedMaterial = material;
            var k = g.AddComponent<SphereCollider>(); k.radius = .042f; k.material = m;
            var r = g.AddComponent<Rigidbody>(); r.mass = .15f; r.angularDamping = 2.5f; r.linearDamping = .02f; r.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; r.interpolation = RigidbodyInterpolation.Interpolate;
            g.AddComponent<Kamien>(); g.SetActive(false); kamienie[i] = r;
        }
    }

    public Rigidbody Rzuc(Vector3 p, Vector3 v, bool moj)
    {
        var r = kamienie[nast]; nast = (nast + 1) % Ile; r.gameObject.SetActive(false); r.transform.SetPositionAndRotation(p, Random.rotation); r.gameObject.SetActive(true);
        r.linearVelocity = v; r.angularVelocity = Random.insideUnitSphere * 12;
        if (moj) { Numer++; Skad = p; Predkosc = v; }
        return r;
    }
}

/// <summary>Pojedynczy kamień: stuk przy uderzeniu i reakcja aut.</summary>
public class Kamien : MonoBehaviour
{
    float ostatni;
    void OnCollisionEnter(Collision c)
    {
        float v = c.relativeVelocity.magnitude; if (v < 1.2f || Time.time - ostatni < .05f) return; ostatni = Time.time;
        var auto = c.collider.GetComponentInParent<Ruch>(); Dzwiek.Graj(auto ? "blacha" : "stuk", transform.position, Mathf.Clamp01(v / 14), Random.Range(.9f, 1.15f));
        if (auto && v > 4) auto.Zatrab();
    }
}
