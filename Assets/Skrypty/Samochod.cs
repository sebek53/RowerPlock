using System.Collections.Generic;
using UnityEngine;

/// <summary>Auto prowadzone przez gracza: cztery koła na promieniach ze sprężynami, tarcie boczne i silnik na obie osie.</summary>
[RequireComponent(typeof(Rigidbody))]
public class Samochod : MonoBehaviour
{
    public struct Ster { public float gaz, skret; public bool reczny, klakson; }

    public Transform[] kola; public Transform nadwozie; public GameObject[] kierowcy; public int typ; public float promien = .32f, dlugosc = 4.4f, szerokosc = 1.8f;
    public Gra gra; public Kamera kamera; public Parking parking;
    const float Skok = .35f, Ugiecie = .08f, Masa = 1150, Sprezyna = 36000, Tlumik = 4200, MaxV = 24, MaxWstecz = 6, Sila = 7600, Hamulec = 10500;
    /// <summary>Lakiery możliwe do przesłania innym graczom jednym numerem.</summary>
    public static readonly Color[] Lakiery =
    {
        new Color(.62f, .63f, .65f), new Color(.08f, .08f, .09f), new Color(.52f, .05f, .05f), new Color(.84f, .84f, .82f), new Color(.06f, .14f, .36f), new Color(.27f, .29f, .31f), new Color(.10f, .26f, .18f), new Color(.62f, .48f, .10f),
        new Color(.35f, .18f, .10f), new Color(.30f, .50f, .62f), new Color(.70f, .28f, .05f), new Color(.38f, .36f, .30f), new Color(.30f, .08f, .22f), new Color(.52f, .46f, .36f), new Color(.05f, .30f, .36f), new Color(.02f, .50f, .18f)
    };
    public const int NaMinuty = 15;                     // zielone auta do wypożyczenia

    /// <summary>Typ i lakier w jednej liczbie 0-1, do pakietu sieciowego.</summary>
    public static float Kod(int typ, int lakier) => (typ * 16 + lakier + .5f) / 255;
    public static (int typ, int lakier) ZKodu(float k) { int n = Mathf.RoundToInt(k * 255); return (n / 16, n % 16); }

    [System.NonSerialized] public Ster we;
    public Rigidbody Cialo { get; private set; }
    public int Lakier { get; private set; }
    public float Predkosc => Vector3.Dot(Cialo.linearVelocity, transform.forward);
    /// <summary>Ostatnie mocne uderzenie: czas i czy w inne auto.</summary>
    public float CzasStluczki { get; private set; } = -99;
    float[] ugiecie, ostatnie, zwrot; float skret, obrot, odwrocony, glosnosc; AudioSource silnik, pisk; bool styk; float poslizg;

    void Awake()
    {
        Cialo = GetComponent<Rigidbody>(); Cialo.isKinematic = false; Cialo.mass = Masa; Cialo.centerOfMass = new Vector3(0, .32f, .05f); Cialo.inertiaTensor = new Vector3(1500, 1700, 420); Cialo.inertiaTensorRotation = Quaternion.identity; Cialo.interpolation = RigidbodyInterpolation.Interpolate; Cialo.maxAngularVelocity = 4; Cialo.angularDamping = .6f;
        ugiecie = new float[4]; ostatnie = new float[4]; zwrot = new float[4]; for (int i = 0; i < 4; i++) zwrot[i] = Vector3.Dot(kola[i].right, transform.right) > 0 ? 1 : -1;
        silnik = Glos("silnik_auta"); pisk = Glos("pisk_opon");
    }
    AudioSource Glos(string n) { var g = gameObject.AddComponent<AudioSource>(); g.loop = true; g.volume = 0; g.spatialBlend = .6f; g.minDistance = 6; g.dopplerLevel = 0; g.clip = Dzwiek.Nagranie(n); return g; }

    /// <summary>Gracz zajmuje miejsce za kierownicą auta, które stało w tym miejscu.</summary>
    public void Przejmij(Vector3 p, Quaternion q, int lakier, int postac)
    {
        transform.SetPositionAndRotation(p + Vector3.up * .04f, q); gameObject.SetActive(true); Cialo.position = transform.position; Cialo.rotation = q; Cialo.linearVelocity = Cialo.angularVelocity = Vector3.zero; we = default; skret = odwrocony = 0; Lakier = lakier; CzasStluczki = -99;
        ZaCiasno(p, q); for (int i = 0; i < 4; i++) ostatnie[i] = Ugiecie; Kabina.Pomaluj(gameObject, Lakiery[lakier]); for (int i = 0; i < kierowcy.Length; i++) kierowcy[i].SetActive(i == postac); silnik.Play(); pisk.Play(); Dzwiek.Graj("rozrusznik", p, .7f);
    }

    /// <summary>Auto zostaje w świecie bez kierowcy, na ręcznym.</summary>
    public void Zaparkuj() { we = new Ster { reczny = true }; foreach (var k in kierowcy) k.SetActive(false); silnik.Stop(); pisk.Stop(); }
    /// <summary>Stawia puste auto w podanym miejscu; kierowca, jeśli jest, zostaje w środku.</summary>
    public void Postaw(Vector3 p, Quaternion q)
    {
        bool nowe = !gameObject.activeSelf; gameObject.SetActive(true); p += Vector3.up * .05f; transform.SetPositionAndRotation(p, q); Cialo.position = p; Cialo.rotation = q; Cialo.linearVelocity = Cialo.angularVelocity = Vector3.zero; for (int i = 0; i < 4; i++) ostatnie[i] = Ugiecie; if (nowe) Zaparkuj();
    }

    readonly List<Collider> sasiedzi = new List<Collider>(); Vector3 start;

    /// <summary>Auta na parkingu stoją zderzak w zderzak. Dopóki gracz nie wyjedzie z miejsca, sąsiednie mu nie przeszkadzają.</summary>
    void ZaCiasno(Vector3 p, Quaternion q)
    {
        Puszczaj(false); start = p; var moje = GetComponentsInChildren<Collider>();
        foreach (var c in Physics.OverlapBox(p + Vector3.up * .9f, new Vector3(szerokosc / 2 + .45f, .7f, dlugosc / 2 + .7f), q, ~0, QueryTriggerInteraction.Ignore)) if (c.name == "Kolizja_auta") sasiedzi.Add(c);
        Puszczaj(true);
    }
    void Puszczaj(bool tak) { foreach (var c in sasiedzi) if (c && c.gameObject.activeInHierarchy) foreach (var m in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(m, c, tak); if (!tak) sasiedzi.Clear(); }

    void FixedUpdate()
    {
        if (sasiedzi.Count > 0 && (transform.position - start).sqrMagnitude > 49) Puszczaj(false);
        float dt = Time.fixedDeltaTime, v = Predkosc, szybko = Mathf.Abs(v); styk = false; float naKolo = Masa * 9.81f / 4; poslizg = 0;
        float cel = we.skret * Mathf.Lerp(34, 6.5f, Mathf.Clamp01(szybko / 22)); skret = Mathf.MoveTowards(skret, cel, (Mathf.Abs(cel) < Mathf.Abs(skret) ? 230 : 130) * dt);
        // Gaz wstecz najpierw hamuje, a dopiero na postoju włącza wsteczny
        float naped = 0, hamuje = 0; if (we.gaz > .05f) { if (v < -.5f) hamuje = we.gaz; else naped = we.gaz * Mathf.Min(Sila, 85000 / Mathf.Max(5, szybko)) * Mathf.Clamp01((MaxV - v) / 2); }
        else if (we.gaz < -.05f) { if (v > .5f) hamuje = -we.gaz; else naped = we.gaz * 3600 * Mathf.Clamp01((MaxWstecz + v) / 2); }
        else if (szybko < 1) hamuje = .5f;                 // na luzie auto stoi, także na pochyłości
        for (int i = 0; i < 4; i++)
        {
            bool przod = i < 2; Vector3 os = transform.up, skad = transform.TransformPoint(kola[i].localPosition.x, promien + Skok, kola[i].localPosition.z); float dl = promien + Skok + Ugiecie;
            if (!Physics.Raycast(skad, -os, out var h, dl, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) { ugiecie[i] = Mathf.MoveTowards(ugiecie[i], 0, dt); ostatnie[i] = 0; continue; }
            styk = true; float c = dl - h.distance, n = Mathf.Clamp(Sprezyna * c + Tlumik * (c - ostatnie[i]) / dt, 0, naKolo * 4); ostatnie[i] = c; ugiecie[i] = c; Cialo.AddForceAtPosition(h.normal * n, h.point);
            Vector3 kier = Vector3.ProjectOnPlane(Quaternion.AngleAxis(przod ? skret : 0, os) * transform.forward, h.normal).normalized, bok = Vector3.Cross(h.normal, kier), w = Cialo.GetPointVelocity(h.point); float vw = Vector3.Dot(w, kier), vb = Vector3.Dot(w, bok);
            bool zablokowane = we.reczny && !przod; float tarcie = (Otoczenie.Dane.Trawa(h.point.x, h.point.z) ? .72f : 1.08f) * (zablokowane ? .55f : 1) * n;
            float fb = -vb * Masa / 4 / dt * .30f, fw = naped / 4 - Mathf.Clamp(vw * Masa / 4 / dt * .5f, -1, 1) * (zablokowane ? tarcie : Mathf.Min(Mathf.Abs(vw) * Masa / 4 / dt * .5f, hamuje * Hamulec / 4)) - vw * 9;
            var f = new Vector2(fb, fw); if (f.magnitude > tarcie) { poslizg = Mathf.Max(poslizg, Mathf.Abs(vb) + (zablokowane ? Mathf.Abs(vw) * .5f : 0)); f = f.normalized * tarcie; } Cialo.AddForceAtPosition(bok * f.x + kier * f.y, h.point + os * .12f);
        }
        Cialo.AddForce(-Cialo.linearVelocity * (.6f * Cialo.linearVelocity.magnitude));
        // Auto na dachu po chwili staje na koła
        odwrocony = transform.up.y < .35f && Cialo.linearVelocity.magnitude < 2 ? odwrocony + dt : 0; if (odwrocony > 1.2f) { odwrocony = 0; Cialo.position += Vector3.up * 1.1f; Cialo.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0); Cialo.angularVelocity = Vector3.zero; }
        if (transform.position.y < Otoczenie.Dane.Teren(transform.position.x, transform.position.z) - 5) { Cialo.position = DaneZycia.NaZiemi(transform.position) + Vector3.up * .5f; Cialo.linearVelocity = Vector3.zero; }
    }

    void Update()
    {
        float v = Predkosc, dt = Time.deltaTime; obrot = Mathf.Repeat(obrot + v / promien * dt * Mathf.Rad2Deg, 360);
        for (int i = 0; i < 4; i++) { var p = kola[i].localPosition; p.y = Mathf.Lerp(p.y, promien + Mathf.Clamp(ugiecie[i] - Ugiecie, -.07f, .09f), 1 - Mathf.Exp(-20 * dt)); kola[i].localPosition = p; kola[i].localRotation = Quaternion.Euler(0, (zwrot[i] > 0 ? 0 : 180) + (i < 2 ? skret : 0), 0) * Quaternion.Euler(obrot * zwrot[i], 0, 0); }
        // Trzy biegi: obroty rosną i spadają przy zmianie
        float sz = Mathf.Abs(v), bieg = sz < 6 ? sz / 6 : sz < 13 ? .45f + (sz - 6) / 7 * .5f : .5f + (sz - 13) / 11 * .5f; silnik.pitch = Mathf.Lerp(silnik.pitch, .75f + bieg * 1.25f + Mathf.Abs(we.gaz) * .12f, 1 - Mathf.Exp(-7 * dt)); silnik.volume = Mathf.Lerp(silnik.volume, .20f + .22f * Mathf.Abs(we.gaz), 1 - Mathf.Exp(-6 * dt));
        pisk.volume = Mathf.Lerp(pisk.volume, styk && poslizg > 1.5f ? Mathf.Clamp01(poslizg * .07f) : 0, 1 - Mathf.Exp(-14 * dt));
        if (we.klakson && Time.time > klaksonOd) { klaksonOd = Time.time + .7f; Dzwiek.Graj("klakson", transform.position + Vector3.up, .7f); }
    }
    float klaksonOd;

    void OnCollisionEnter(Collision c)
    {
        float v = c.relativeVelocity.magnitude; if (v < 2 || Mathf.Abs(c.GetContact(0).normal.y) > .7f) return; Dzwiek.Graj(v > 5 ? "zderzenie" : "blacha", c.GetContact(0).point, Mathf.Clamp01(v / 10)); kamera.Wstrzasnij(Mathf.Clamp01(v / 16));
        bool auto = c.gameObject.layer == 10; if (auto) c.gameObject.GetComponentInParent<Ruch>()?.Zatrab(); else auto = parking.Alarm(c.GetContact(0).point, .25f); if (auto && v > 2.5f) CzasStluczki = Time.time;
    }
}

/// <summary>Kolory auta bez ruszania ubrań kierowcy i pasażerów.</summary>
public static class Kabina
{
    public static void Pomaluj(GameObject auto, Color lakier)
    {
        var b = new MaterialPropertyBlock(); b.SetColor(Parking.Kolor, lakier); foreach (var r in auto.GetComponentsInChildren<Renderer>(true)) if (r.name == "Nadwozie" || r.name == "Kolo") r.SetPropertyBlock(b);
    }
    /// <summary>Losowy kolor bluzy dla ludzi w aucie.</summary>
    public static void Ubierz(GameObject auto, System.Random los)
    {
        foreach (var r in auto.GetComponentsInChildren<Renderer>(true)) { if (r.name != "Osoba") continue; var b = new MaterialPropertyBlock(); var k = Color.HSVToRGB((float)los.NextDouble(), .15f + .45f * (float)los.NextDouble(), .25f + .5f * (float)los.NextDouble()); b.SetColor(Parking.Kolor, k); r.SetPropertyBlock(b); }
    }
}
