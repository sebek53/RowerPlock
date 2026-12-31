using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ustawia kości postaci: stopy na pedałach, dłonie na chwytach (IK dwóch kości),
/// ugina nogi przy lądowaniu. Po upadku zamienia postać w ragdoll.
/// </summary>
[DefaultExecutionOrder(50)]
public class Jezdziec : MonoBehaviour
{
    public Rower rower;
    public Transform postac, modelRoweru, ster, koloP, koloT, korby, pedalL, pedalR;

    class Kosc { public Transform t; public Vector3 poz; public Quaternion obr; }
    readonly Dictionary<string, Kosc> kosci = new Dictionary<string, Kosc>();
    Vector3 sterPoz, korbyPoz, kolP, kolT; Vector3[] pedalPoz;
    Vector3 osSteru;
    readonly Dictionary<string, Vector3> dlonPoz = new Dictionary<string, Vector3>();
    readonly Dictionary<string, Quaternion> dlonObr = new Dictionary<string, Quaternion>();
    readonly List<Component> ragdoll = new List<Component>();
    float bujanie, patrz;
    Transform rodzicPostaci; Vector3 postacPoz; Quaternion postacObr;

    static readonly Vector3 PiastaL = new Vector3(-0.13f, 0.31f, 0.135f);

    void Awake()
    {
        rodzicPostaci = postac.parent; postacPoz = postac.localPosition; postacObr = postac.localRotation;
        foreach (var t in postac.GetComponentsInChildren<Transform>(true))
            if (!kosci.ContainsKey(t.name))
                kosci[t.name] = new Kosc { t = t, poz = postac.InverseTransformPoint(t.position), obr = Quaternion.Inverse(postac.rotation) * t.rotation };
        sterPoz = ster.localPosition; korbyPoz = korby.localPosition; kolP = koloP.localPosition; kolT = koloT.localPosition;
        pedalPoz = new[] { pedalL.localPosition - korbyPoz, pedalR.localPosition - korbyPoz };
        osSteru = new Vector3(0, 0.12f, -0.045f).normalized;
        // Na zdjęciu rower stał obok, pochylony o 8 stopni: przeliczenie dłoni na układ roweru
        var uklad = Matrix4x4.TRS(new Vector3(0.40f, 0, -0.08f), Quaternion.Euler(0, 0, 8), Vector3.one);
        foreach (var s in new[] { "L", "R" })
        {
            var d = kosci["Dlon." + s];
            dlonPoz[s] = uklad.inverse.MultiplyPoint3x4(d.poz);
            dlonObr[s] = Quaternion.Inverse(uklad.rotation) * d.obr;
        }
        rower.Upadek += Rozpadnij;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        // Koła na powierzchni: ciało fizyczne ugina się, model roweru zostaje na ziemi
        float up = rower.Rozbity ? 0 : rower.kola[0].ugiecie, ut = rower.Rozbity ? 0 : rower.kola[1].ugiecie;
        float sr = Mathf.Lerp(ut, up, 0.42f / 1.02f), pochyl = Mathf.Atan2(ut - up, 1.02f) * Mathf.Rad2Deg;
        float gl = 1 - Mathf.Exp(-35f * dt);
        if (rower.Pedaluje) bujanie = Mathf.Sin(rower.KatKorby) * Mathf.Lerp(1.5f, 4.5f, rower.we.sprint ? 1 : 0); else bujanie = Mathf.Lerp(bujanie, 0, 8 * dt);
        modelRoweru.localPosition = Vector3.Lerp(modelRoweru.localPosition, new Vector3(0, sr, 0), gl);
        modelRoweru.localRotation = Quaternion.Slerp(modelRoweru.localRotation, Quaternion.Euler(pochyl, 0, bujanie), gl);

        Quaternion skret = Quaternion.AngleAxis(rower.KatSkretu, osSteru);
        ster.localRotation = skret;
        koloP.localPosition = sterPoz + skret * (kolP - sterPoz);
        koloP.localRotation = skret * Quaternion.Euler(rower.kola[0].kat * Mathf.Rad2Deg, 0, 0);
        koloT.localRotation = Quaternion.Euler(rower.kola[1].kat * Mathf.Rad2Deg, 0, 0);
        var kr = Quaternion.Euler(rower.KatKorby * Mathf.Rad2Deg, 0, 0);
        korby.localRotation = kr;
        pedalL.localPosition = korbyPoz + kr * pedalPoz[0];
        pedalR.localPosition = korbyPoz + kr * pedalPoz[1];
        if (rower.Rozbity) return;

        // Biodra i tułów
        float c = rower.Przysiad, tylem = rower.we.manual && rower.NaZiemi ? 1 : 0;
        manual = Mathf.Lerp(manual, tylem, 1 - Mathf.Exp(-8 * dt));
        Vector3 biodra = new Vector3(-bujanie * 0.006f, 0.83f - 0.25f * c - 0.05f * manual, -0.17f - 0.12f * c - 0.20f * manual);
        var mied = kosci["Miednica"];
        Ustaw("Miednica", Quaternion.Euler(18 + 18 * c, 0, -bujanie * 0.8f));
        mied.t.position = modelRoweru.TransformPoint(biodra);
        Ustaw("Kregoslup", Quaternion.Euler(34 + 20 * c - 8 * manual, rower.KatSkretu * 0.1f, 0));
        Ustaw("Klatka", Quaternion.Euler(44 + 20 * c - 10 * manual, rower.KatSkretu * 0.2f, 0));
        Ustaw("Szyja", Quaternion.Euler(24 + 8 * c, rower.KatSkretu * 0.3f - 15, 0));
        patrz = Mathf.Lerp(patrz, rower.we.skret * 28f, 1 - Mathf.Exp(-5 * dt));
        Ustaw("Glowa", Quaternion.Euler(6, patrz, 0) * Quaternion.Euler(0, -42, 0));   // w modelu głowa była obrócona o 42 stopnie

        foreach (var s in new[] { "L", "R" })
        {
            float zn = s == "L" ? -1 : 1;
            Vector3 cel = modelRoweru.TransformPoint(sterPoz + skret * (dlonPoz[s] - sterPoz));
            Ustaw("Obojczyk." + s, Quaternion.Euler(44 + 20 * c - 10 * manual, 0, 0));
            Konczyna("Ramie." + s, "Przedramie." + s, cel, modelRoweru.TransformDirection(new Vector3(zn, 0.15f, -0.45f)), new Vector3(zn * .9f, -.55f, -.45f));
            kosci["Dlon." + s].t.rotation = modelRoweru.rotation * skret * dlonObr[s];
            Vector3 ped = (s == "L" ? pedalL : pedalR).position;
            float palce = Mathf.Sin(rower.KatKorby + (s == "L" ? 0 : Mathf.PI)) * 9f;
            Quaternion st = Quaternion.Euler(4 + (rower.Pedaluje ? palce : 0), 0, 0);
            Vector3 kostka = ped + modelRoweru.rotation * (st * new Vector3(0, 0.092f, -0.075f));
            Konczyna("Udo." + s, "Podudzie." + s, kostka, modelRoweru.TransformDirection(new Vector3(zn * 0.28f, 0.1f, 1)), Vector3.forward);
            Ustaw("Stopa." + s, st);
        }
    }
    float manual;

    void Ustaw(string n, Quaternion zmiana) => kosci[n].t.rotation = modelRoweru.rotation * zmiana * kosci[n].obr;

    /// <summary>IK dwóch kości z kierunkiem zgięcia.</summary>
    void Konczyna(string a, string b, Vector3 cel, Vector3 zgiecie, Vector3 zgiecieSpocz)
    {
        Kosc ka = kosci[a], kb = kosci[b], kc = kosci[b.StartsWith("Prz") ? "Dlon" + b.Substring(b.Length - 2) : "Stopa" + b.Substring(b.Length - 2)];
        float l1 = Vector3.Distance(ka.poz, kb.poz), l2 = Vector3.Distance(kb.poz, kc.poz);
        Vector3 p = ka.t.position, d = cel - p;
        float dl = Mathf.Clamp(d.magnitude, 0.05f, (l1 + l2) * 0.999f);
        d.Normalize();
        float x = (l1 * l1 - l2 * l2 + dl * dl) / (2 * dl);
        Vector3 bok = Vector3.ProjectOnPlane(zgiecie, d).normalized;
        Vector3 staw = p + d * x + bok * Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
        Obroc(ka, kb.poz - ka.poz, staw - p, zgiecieSpocz, bok);
        Obroc(kb, kc.poz - kb.poz, p + d * dl - staw, zgiecieSpocz, bok);
    }

    static void Obroc(Kosc k, Vector3 spocz, Vector3 nowy, Vector3 bokSpocz, Vector3 bok) =>
        k.t.rotation = Quaternion.LookRotation(nowy, bok) * Quaternion.Inverse(Quaternion.LookRotation(spocz, bokSpocz)) * k.obr;

    // ------------------------------------------------------------ ragdoll

    void Rozpadnij(Vector3 v)
    {
        postac.SetParent(null, true);
        Rigidbody mied = Czesc("Miednica", null, 10, v, 0.13f, "Klatka", 0.9f);
        Rigidbody klatka = Czesc("Klatka", mied, 12, v, 0.13f, "Glowa", 0.9f);
        Glowa(klatka, v);
        foreach (var s in new[] { ".L", ".R" })
        {
            var r = Czesc("Ramie" + s, klatka, 1.6f, v, 0.042f, "Przedramie" + s, 1);
            Czesc("Przedramie" + s, r, 1.2f, v, 0.036f, "Dlon" + s, 1.25f);
            var u = Czesc("Udo" + s, mied, 4.5f, v, 0.065f, "Podudzie" + s, 1);
            Czesc("Podudzie" + s, u, 2.8f, v, 0.048f, "Stopa" + s, 1.15f);
        }
    }

    Rigidbody Cialo(Transform t, float masa, Vector3 v)
    {
        t.gameObject.layer = 9;
        var rb = t.gameObject.AddComponent<Rigidbody>();
        rb.mass = masa; rb.linearVelocity = v + Random.insideUnitSphere * 0.4f;
        rb.angularVelocity = rower.Cialo.angularVelocity * 0.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.angularDamping = 1.5f; rb.linearDamping = 0.05f; rb.solverIterations = 14; rb.maxAngularVelocity = 18;
        ragdoll.Add(rb);
        return rb;
    }

    Rigidbody Czesc(string n, Rigidbody rodzic, float masa, Vector3 v, float r, string koniec, float dl)
    {
        Transform t = kosci[n].t;
        var rb = Cialo(t, masa, v);
        Vector3 lok = t.InverseTransformPoint(kosci[koniec].t.position) * dl;
        // Kapsuła wzdłuż najdłuższej osi lokalnej kości
        int os = Mathf.Abs(lok.x) > Mathf.Abs(lok.y) ? (Mathf.Abs(lok.x) > Mathf.Abs(lok.z) ? 0 : 2) : (Mathf.Abs(lok.y) > Mathf.Abs(lok.z) ? 1 : 2);
        float sk = Mathf.Max(1e-4f, Mathf.Abs(t.lossyScale.x));
        var k = t.gameObject.AddComponent<CapsuleCollider>();
        k.direction = os; k.center = lok * 0.5f; k.height = lok.magnitude + r / sk; k.radius = r / sk;
        ragdoll.Insert(0, k);
        if (rodzic) Staw(t, rodzic, n);
        return rb;
    }

    void Glowa(Rigidbody klatka, Vector3 v)
    {
        Transform t = kosci["Glowa"].t;
        Cialo(t, 4f, v);
        float sk = Mathf.Max(1e-4f, Mathf.Abs(t.lossyScale.x));
        var k = t.gameObject.AddComponent<SphereCollider>();
        k.radius = 0.135f / sk;
        k.center = t.InverseTransformPoint(t.position + t.rotation * Quaternion.Inverse(kosci["Glowa"].obr) * new Vector3(0, 0.13f, 0));
        ragdoll.Insert(0, k);
        Staw(t, klatka, "Glowa");
    }

    void Staw(Transform t, Rigidbody rodzic, string n)
    {
        var j = t.gameObject.AddComponent<CharacterJoint>();
        j.connectedBody = rodzic; j.enablePreprocessing = false; j.enableProjection = true;
        bool zawias = n.StartsWith("Przed") || n.StartsWith("Podu");
        Quaternion przod = t.rotation * Quaternion.Inverse(kosci[n].obr);
        j.axis = t.InverseTransformDirection(przod * Vector3.right);
        j.swingAxis = t.InverseTransformDirection(przod * Vector3.forward);
        float a = n.StartsWith("Ramie") ? 60 : n.StartsWith("Udo") ? 45 : zawias ? 50 : 22;
        j.lowTwistLimit = new SoftJointLimit { limit = -a }; j.highTwistLimit = new SoftJointLimit { limit = a };
        j.swing1Limit = new SoftJointLimit { limit = zawias ? 6 : a * 0.8f }; j.swing2Limit = new SoftJointLimit { limit = zawias ? 6 : a * 0.6f };
        ragdoll.Insert(0, j);
    }

    /// <summary>Usuwa ragdoll i sadza postać z powrotem na rowerze.</summary>
    public void Wstan()
    {
        foreach (var c in ragdoll) if (c is Joint) DestroyImmediate(c);
        foreach (var c in ragdoll) if (c && c is Collider) DestroyImmediate(c);
        foreach (var c in ragdoll) if (c) DestroyImmediate(c);
        ragdoll.Clear();
        postac.SetParent(rodzicPostaci, false);
        postac.localPosition = postacPoz; postac.localRotation = postacObr;
        // Spoczynkowe położenia kości, w kolejności od korzenia
        foreach (var t in postac.GetComponentsInChildren<Transform>(true))
            if (kosci.TryGetValue(t.name, out var k) && k.t == t && t != postac)
                t.SetPositionAndRotation(postac.TransformPoint(k.poz), postac.rotation * k.obr);
    }

    public Vector3 PozycjaCiala => kosci["Klatka"].t.position;
}
