using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Petardy: gracz podpala lont, rzuca albo upuszcza, a po chwili jest huk, błysk i dym.
/// Ludzie i gołębie uciekają, autom włącza się alarm, piłki odlatują. Iskry i dym to jedna siatka kart zwróconych do kamery.
/// </summary>
[DefaultExecutionOrder(120)]
public class Petardy : MonoBehaviour
{
    public Mesh siatka; public Material material, iskry; public Gra gra; public Rower rower; public Pieszy pieszy; public Przechodnie przechodnie; public Policja policja; public Parking parking; public Golebie golebie; public Kamienie kamienie;
    const float Lont = 3.2f, NajkrotszyWRece = 1.1f; const int Ile = 8, NajwiecejCzastek = 900, Szyby = 1 << 14;
    class Petarda { public Rigidbody rb; public float lont; public AudioSource syk; public float iskra; }
    enum Rodzaj { Blask, Dym, Slad }
    struct Czastka { public Vector3 p, v; public float wiek, zycie, od, doo, ciezar, obrot; public Color kolor; public Rodzaj rodzaj; }
    readonly Petarda[] petardy = new Petarda[Ile]; readonly List<Czastka> czastki = new List<Czastka>(); Petarda wRece; int klatkaReki; float ostatnia = -9;
    Mesh chmura; Renderer obraz; Transform kam; readonly List<Vector3> wierz = new List<Vector3>(); readonly List<Vector3> uv = new List<Vector3>(); readonly List<Color> barwy = new List<Color>(); readonly List<int> ind = new List<int>();

    public int Wybuchy { get; private set; }
    public bool WRece => wRece != null;
    /// <summary>Lont się kończy, trzeba rzucać.</summary>
    public bool CzasRzucac => wRece != null && wRece.lont < NajkrotszyWRece;

    void Start()
    {
        kam = Camera.main.transform; var fiz = new PhysicsMaterial("petarda") { bounciness = .25f, dynamicFriction = .8f, staticFriction = .9f };
        for (int i = 0; i < Ile; i++)
        {
            var g = new GameObject("Petarda") { layer = 12 }; g.transform.SetParent(transform); g.AddComponent<MeshFilter>().sharedMesh = siatka; g.AddComponent<MeshRenderer>().sharedMaterial = material;
            var k = g.AddComponent<CapsuleCollider>(); k.radius = .022f; k.height = .13f; k.material = fiz;
            var r = g.AddComponent<Rigidbody>(); r.mass = .08f; r.angularDamping = 3; r.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; r.interpolation = RigidbodyInterpolation.Interpolate;
            var s = g.AddComponent<AudioSource>(); s.clip = Dzwiek.Nagranie("lont"); s.loop = true; s.playOnAwake = false; s.spatialBlend = 1; s.minDistance = 2; s.maxDistance = 30; s.volume = .5f; s.dopplerLevel = 0;
            g.SetActive(false); petardy[i] = new Petarda { rb = r, syk = s };
        }
        chmura = new Mesh { name = "Iskry" }; chmura.MarkDynamic(); GetComponent<MeshFilter>().sharedMesh = chmura; obraz = GetComponent<MeshRenderer>(); obraz.enabled = false;
    }

    // ------------------------------------------------------------ podpalanie i rzut

    Petarda Wolna() { foreach (var p in petardy) if (!p.rb.gameObject.activeSelf) return p; return null; }

    Petarda Podpal(Vector3 p, float lont)
    {
        var n = Wolna(); if (n == null) return null; ostatnia = Time.time; n.lont = lont; n.iskra = 0;
        n.rb.transform.SetPositionAndRotation(p, Random.rotation); n.rb.gameObject.SetActive(true); if (!n.syk.clip) n.syk.clip = Dzwiek.Nagranie("lont"); n.syk.Play(); Dzwiek.Graj("zapalka", p, .6f); return n;
    }

    float zabraneDo = -1;
    /// <summary>Policja zabiera petardy na podany czas.</summary>
    public void Zabierz(float ile) => zabraneDo = Time.time + ile;
    bool WDepozycie() { if (Time.time >= zabraneDo) return false; gra.Komunikat($"Petardy zabrała policja. Wrócą za {zabraneDo - Time.time:0} s"); return true; }

    /// <summary>Gracz wyjmuje petardę i podpala lont.</summary>
    public bool WezDoReki(Vector3 reka)
    {
        if (WDepozycie()) return false;
        if (wRece != null || Time.time - ostatnia < .5f) return false; wRece = Podpal(reka, Lont); if (wRece == null) return false;
        wRece.rb.isKinematic = true; klatkaReki = Time.frameCount; return true;
    }

    /// <summary>Wołane co klatkę, dopóki gracz trzyma petardę.</summary>
    public void Trzymaj(Vector3 reka, Quaternion q) { if (wRece == null) return; klatkaReki = Time.frameCount; wRece.rb.transform.SetPositionAndRotation(reka, q); }

    public void Rzuc(Vector3 v)
    {
        if (wRece == null) return; var r = wRece.rb; wRece = null; r.position = r.transform.position; r.isKinematic = false; r.linearVelocity = v; r.angularVelocity = Random.insideUnitSphere * 14;
    }

    /// <summary>Petarda upuszczona z pojazdu albo położona na ziemi.</summary>
    public bool Upusc(Vector3 p, Vector3 v, float lont = Lont)
    {
        if (WDepozycie()) return false;
        if (Time.time - ostatnia < .5f) return false; var n = Podpal(p, lont); if (n == null) return false;
        n.rb.isKinematic = false; n.rb.linearVelocity = v; n.rb.angularVelocity = Random.insideUnitSphere * 8; return true;
    }

    void Update()
    {
        // Gracz wsiadł, upadł albo zszedł do kanału: petarda wypada z ręki
        if (wRece != null && Time.frameCount - klatkaReki > 2) Rzuc(Vector3.zero);
        float dt = Time.deltaTime;
        foreach (var p in petardy)
        {
            if (!p.rb.gameObject.activeSelf) continue; Vector3 koniec = p.rb.transform.TransformPoint(0, .075f, 0);
            if ((p.lont -= dt) <= 0) { if (p == wRece) wRece = null; Vector3 m = p.rb.transform.position; p.syk.Stop(); p.rb.gameObject.SetActive(false); Wybuch(m); continue; }
            Dodaj(new Czastka { p = koniec, zycie = .05f, od = .16f, doo = .10f, kolor = new Color(1, .62f, .22f, 0) * .8f, rodzaj = Rodzaj.Blask });
            for (p.iskra += dt * 55; p.iskra > 1; p.iskra--) Dodaj(new Czastka { p = koniec, v = Random.insideUnitSphere * 1.3f + Vector3.up * .5f, zycie = Random.Range(.12f, .3f), od = .018f, doo = .006f, ciezar = 5, kolor = new Color(1, .75f, .3f, 0), rodzaj = Rodzaj.Blask });
            if (Random.value < dt * 14) Dodaj(new Czastka { p = koniec, v = Vector3.up * .5f + Random.insideUnitSphere * .15f, zycie = 1.1f, od = .05f, doo = .28f, kolor = new Color(.55f, .55f, .56f, .28f), rodzaj = Rodzaj.Dym, obrot = Random.value * 6 });
        }
    }

    // ------------------------------------------------------------ wybuch

    void Wybuch(Vector3 p)
    {
        Wybuchy++; Vector3 gracz = policja.Gracz; float odl = (gracz - p).magnitude; Dzwiek.Graj("petarda", p, 1, Random.Range(.92f, 1.08f)); gra.kamera.Wstrzasnij(Mathf.Clamp01(1.15f - odl / 13));
        Blyski(p); Rozrzuc(p);
        if (odl < 1.6f && !Kanaly.Wewnatrz && !rower.Pieszo && !rower.Rozbity && !policja.Trzyma) rower.Rozbij(rower.Cialo.linearVelocity * .7f + Vector3.up * 2.5f);
        else if (odl < 2.2f) gra.Komunikat("Za blisko! Odsuń się, gdy lont się pali", 3);
        if (Kanaly.Wewnatrz) return;
        golebie.Sploszenie(p); foreach (var a in FindObjectsByType<Ruch>()) if ((a.transform.position - p).sqrMagnitude < 36) { a.Ustap(); a.Zatrab(); }
        policja.Huk(p); bool widzieli = przechodnie.Huk(p), auto = parking.Alarm(p, 2.5f), szyba = Szyba(p);
        if (auto && parking.Alarm(p, .5f)) policja.Zglos("zniszczenie samochodu", p); else if (szyba) policja.Zglos("wybicie szyby", p); else if (widzieli) policja.Zglos("odpalanie petard przy ludziach", p);
    }

    /// <summary>Piłki, kamienie i inne petardy odlatują.</summary>
    void Rozrzuc(Vector3 p)
    {
        foreach (var k in Physics.OverlapSphere(p, 4, (1 << 11) | (1 << 12)))
        {
            var r = k.attachedRigidbody; if (!r || r.isKinematic) continue; var pilka = r.GetComponent<Pilka>(); if (pilka) { if (pilka.Trzymana) continue; pilka.Dotknij(); }
            r.AddExplosionForce(8, p, 4, .35f, ForceMode.VelocityChange);
        }
    }

    /// <summary>Szyba tuż obok pęka.</summary>
    bool Szyba(Vector3 p)
    {
        if (!Physics.CheckSphere(p, 1.3f, Szyby)) return false;
        for (int i = 0; i < 24; i++)
        {
            Vector3 k = Quaternion.Euler(-(i / 8) * 25, i * 45, 0) * Vector3.forward; if (!Physics.Raycast(p, k, out var h, 1.5f, Szyby)) continue;
            kamienie.Slad(h.point, h.normal, null); Dzwiek.Graj("szyba", h.point, 1); return true;
        }
        return false;
    }

    void Blyski(Vector3 p)
    {
        Color zar = new Color(1, .70f, .32f, 0); bool ziemia = Physics.Raycast(p + Vector3.up * .15f, Vector3.down, out var h, 1.2f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);
        Dodaj(new Czastka { p = p, zycie = .13f, od = 1.6f, doo = 3.4f, kolor = new Color(1, .93f, .78f, 0), rodzaj = Rodzaj.Blask }); Dodaj(new Czastka { p = p, zycie = .32f, od = 3.2f, doo = 1.2f, kolor = zar * .7f, rodzaj = Rodzaj.Blask });
        if (ziemia) Dodaj(new Czastka { p = h.point + h.normal * .03f, v = h.normal, zycie = 45, od = .75f, doo = .75f, kolor = new Color(.02f, .018f, .016f, .78f), rodzaj = Rodzaj.Slad, obrot = Random.value * 6 });
        for (int i = 0; i < 70; i++) { var k = Random.onUnitSphere; k.y = Mathf.Abs(k.y) + .1f; Dodaj(new Czastka { p = p, v = k * Random.Range(3, 12f), zycie = Random.Range(.25f, .9f), od = Random.Range(.03f, .07f), doo = .008f, ciezar = 9, kolor = Color.Lerp(zar, new Color(1, .95f, .8f, 0), Random.value), rodzaj = Rodzaj.Blask }); }
        for (int i = 0; i < 22; i++) { var k = Random.insideUnitSphere; float s = Random.Range(.42f, .68f); k.y = Mathf.Abs(k.y); Dodaj(new Czastka { p = p + k * .25f, v = k * Random.Range(1, 3.2f) + Vector3.up * .5f, zycie = Random.Range(1.6f, 3.6f), od = Random.Range(.35f, .7f), doo = Random.Range(1.5f, 2.6f), kolor = new Color(s, s, s * 1.02f, .5f), rodzaj = Rodzaj.Dym, obrot = Random.value * 6 }); }
        // Strzępy czerwonego papieru
        for (int i = 0; i < 26; i++) { var k = Random.onUnitSphere; k.y = Mathf.Abs(k.y) + .3f; Dodaj(new Czastka { p = p, v = k * Random.Range(1.5f, 5), zycie = Random.Range(1, 2.2f), od = .035f, doo = .03f, ciezar = 4, kolor = new Color(.42f, .05f, .04f, 1), rodzaj = Rodzaj.Dym, obrot = Random.value * 6 }); }
    }

    // ------------------------------------------------------------ rysowanie

    void Dodaj(Czastka c) { if (czastki.Count < NajwiecejCzastek) czastki.Add(c); }

    void LateUpdate()
    {
        if (czastki.Count == 0) { if (obraz.enabled) obraz.enabled = false; return; }
        float dt = Time.deltaTime; wierz.Clear(); uv.Clear(); barwy.Clear(); ind.Clear(); Vector3 wPrawo = kam.right, wGore = kam.up;
        for (int i = czastki.Count - 1; i >= 0; i--)
        {
            var c = czastki[i]; if ((c.wiek += dt) >= c.zycie) { czastki[i] = czastki[czastki.Count - 1]; czastki.RemoveAt(czastki.Count - 1); continue; }
            float u = c.wiek / c.zycie, r = Mathf.Lerp(c.od, c.doo, c.rodzaj == Rodzaj.Dym ? Mathf.Sqrt(u) : u) / 2; Color k = c.kolor; Vector3 a = wPrawo, b = wGore;
            if (c.rodzaj == Rodzaj.Slad) { Vector3 n = c.v; a = Vector3.Cross(n, Vector3.forward).normalized; b = Vector3.Cross(n, a); k.a *= Mathf.Clamp01((1 - u) * 5); }
            else
            {
                c.v += Vector3.down * (c.ciezar * dt); c.v *= Mathf.Exp(-(c.rodzaj == Rodzaj.Dym ? 1.7f : .8f) * dt); c.p += c.v * dt;
                float gasnie = c.rodzaj == Rodzaj.Blask ? 1 - u * u : Mathf.Clamp01(u * 12) * (1 - u); if (c.rodzaj == Rodzaj.Blask) k *= gasnie; else if (c.ciezar == 0) k.a *= gasnie;
                // Iskra w locie jest kreską wzdłuż toru
                if (c.rodzaj == Rodzaj.Blask && c.ciezar > 0) { float v = c.v.magnitude; if (v > .5f) { b = c.v / v; a = Vector3.Cross(b, kam.forward).normalized; b *= 1 + Mathf.Min(6, v * .7f); } }
            }
            czastki[i] = c; float co = Mathf.Cos(c.obrot), si = Mathf.Sin(c.obrot); Vector3 x = (a * co + b * si) * r, y = (b * co - a * si) * r; int s = wierz.Count; float rodzaj = c.rodzaj == Rodzaj.Blask ? 0 : c.ciezar > 0 ? 2 : 1;
            // Duże karty bliżej kamery, żeby ziemia nie ucinała ich prostą linią
            Vector3 pelna = c.p; if (c.rodzaj != Rodzaj.Slad && r > .2f) c.p += (kam.position - c.p).normalized * Mathf.Min(r * .8f, 1.2f);
            wierz.Add(c.p - x - y); wierz.Add(c.p + x - y); wierz.Add(c.p + x + y); wierz.Add(c.p - x + y);
            uv.Add(new Vector3(0, 0, rodzaj)); uv.Add(new Vector3(1, 0, rodzaj)); uv.Add(new Vector3(1, 1, rodzaj)); uv.Add(new Vector3(0, 1, rodzaj));
            c.p = pelna; for (int j = 0; j < 4; j++) barwy.Add(k); ind.Add(s); ind.Add(s + 1); ind.Add(s + 2); ind.Add(s); ind.Add(s + 2); ind.Add(s + 3);
        }
        chmura.Clear(); chmura.SetVertices(wierz); chmura.SetUVs(0, uv); chmura.SetColors(barwy); chmura.SetTriangles(ind, 0); obraz.enabled = wierz.Count > 0;
    }
}
