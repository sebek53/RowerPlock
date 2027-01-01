using UnityEngine;

/// <summary>Kamienie do rzucania: stały zapas, najstarszy wraca do ręki. Trafione jadące auto trąbi i staje.</summary>
public class Kamienie : MonoBehaviour
{
    public Mesh siatka, pekniecie; public Material material; public Przechodnie przechodnie; public Policja policja; public Parking parking;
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
            g.AddComponent<Kamien>().zapas = this; g.SetActive(false); kamienie[i] = r;
        }
    }

    public Rigidbody Rzuc(Vector3 p, Vector3 v, bool moj)
    {
        var r = kamienie[nast]; nast = (nast + 1) % Ile; r.gameObject.SetActive(false); r.transform.SetPositionAndRotation(p, Random.rotation); r.gameObject.SetActive(true);
        r.linearVelocity = v; r.angularVelocity = Random.insideUnitSphere * 12;
        r.GetComponent<Kamien>().Wyrzucony(moj, p);
        if (moj) { Numer++; Skad = p; Predkosc = v; }
        return r;
    }

    /// <summary>Ślad po kamieniu: pęknięta szyba albo odprysk. Najstarszy znika.</summary>
    public void Slad(Vector3 p, Vector3 n, Transform rodzic)
    {
        var g = slady[nastSlad]; if (!g) { g = new GameObject("Pekniecie"); g.AddComponent<MeshFilter>().sharedMesh = pekniecie; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; slady[nastSlad] = g; }
        nastSlad = (nastSlad + 1) % slady.Length; g.transform.SetParent(rodzic ? rodzic : transform, true); g.transform.SetPositionAndRotation(p + n * .015f, Quaternion.LookRotation(n) * Quaternion.Euler(0, 0, Random.value * 360));
    }
    readonly GameObject[] slady = new GameObject[20]; int nastSlad;
}

/// <summary>Pojedynczy kamień: stuk przy uderzeniu i reakcja aut.</summary>
public class Kamien : MonoBehaviour
{
    public Kamienie zapas; float ostatni; bool moj; Vector3 poprz; Rigidbody rb; const int Szyby = 1 << 14;
    public void Wyrzucony(bool m, Vector3 p) { moj = m; poprz = p; rb = GetComponent<Rigidbody>(); }

    /// <summary>Ludzie nie mają kolizji, więc trafienie liczone jest na odcinku przebytym od ostatniej klatki.</summary>
    void FixedUpdate()
    {
        Vector3 p = rb.position, a = poprz; poprz = p; if (!moj || rb.linearVelocity.sqrMagnitude < 9) return;
        if (!zapas.przechodnie.Kamien(a, p, rb.linearVelocity) && !zapas.policja.Trafiony(a, p)) return;
        moj = false; rb.linearVelocity *= -.15f; Dzwiek.Graj("stuk", p, .5f, .6f);
    }

    void OnCollisionEnter(Collision c)
    {
        float v = c.relativeVelocity.magnitude; if (v < 1.2f || Time.time - ostatni < .05f) return; ostatni = Time.time;
        var auto = c.collider.GetComponentInParent<Ruch>(); Dzwiek.Graj(auto ? "blacha" : "stuk", transform.position, Mathf.Clamp01(v / 14), Random.Range(.9f, 1.15f));
        if (auto && v > 4) { auto.Zatrab(); if (moj) { Slad(c, auto.transform); zapas.policja.Zglos("rzucanie w samochody", transform.position); } }
        if (!moj || auto || v < 6) return; Vector3 p = c.GetContact(0).point, n = c.GetContact(0).normal;
        if (zapas.parking.Alarm(p)) { moj = false; Dzwiek.Graj("blacha", p, .8f); Slad(c, null); zapas.policja.Zglos("zniszczenie samochodu", p); }
        else if (Physics.CheckSphere(p, .2f, Szyby))
        {
            moj = false; if (Physics.Raycast(p + n * .6f, -n, out var h, 1, Szyby)) { p = h.point; n = h.normal; }
            zapas.Slad(p, n, null); Dzwiek.Graj("szyba", p, 1); zapas.policja.Zglos("wybicie szyby", p);
        }
    }
    void Slad(Collision c, Transform rodzic)
    {
        var k = c.GetContact(0); zapas.Slad(k.point, k.normal, rodzic);
    }
}
