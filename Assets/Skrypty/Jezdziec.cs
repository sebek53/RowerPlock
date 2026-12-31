using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ustawia kości postaci na rowerze, hulajnodze i deskorolce (IK dwóch kości),
/// ugina nogi przy lądowaniu. Po upadku zamienia postać w ragdoll.
/// </summary>
[DefaultExecutionOrder(50)]
public class Jezdziec : MonoBehaviour
{
    public Jazda rower;
    public Transform[] zestawy;                        // widoczne części pojazdów, w kolejności Typ
    public OpisPojazdu[] opisy;                        // położenia części hulajnóg i deskorolki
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
        sterRower = ster; koloPRower = koloP; koloTRower = koloT; pozRower = new[] { sterPoz, kolP, kolT };
        // Na zdjęciu rower stał obok, pochylony o 8 stopni: przeliczenie dłoni na układ roweru
        var uklad = Matrix4x4.TRS(new Vector3(0.40f, 0, -0.08f), Quaternion.Euler(0, 0, 8), Vector3.one);
        foreach (var s in new[] { "L", "R" })
        {
            var d = kosci["Dlon." + s];
            dlonPoz[s] = uklad.inverse.MultiplyPoint3x4(d.poz);
            dlonObr[s] = Quaternion.Inverse(uklad.rotation) * d.obr;
            Vector3 lokiec = kosci["Przedramie." + s].poz; palce[s] = (d.poz - lokiec).normalized; grzbiet[s] = Vector3.ProjectOnPlane(new Vector3(0, 1, 0.35f), palce[s]).normalized;
            dlugoscReki = Vector3.Distance(kosci["Ramie." + s].poz, lokiec) + Vector3.Distance(lokiec, d.poz);
        }
        rower.Upadek += Rozpadnij;
        Zmien(rower.typ);
    }

    [System.Serializable] public class OpisPojazdu { public string nazwa; public float[] ster, koloP, koloT, dlon; public float poklad, r; }
    Transform sterRower, koloPRower, koloTRower; Vector3[] pozRower; Typ typ; OpisPojazdu opis;
    float pchanie, postoj, lot, zwrot = 78, dlugoscReki;
    // Kierunek palców i grzbietu dłoni w pozie spoczynkowej (chwyt kierownicy)
    readonly Dictionary<string, Vector3> palce = new Dictionary<string, Vector3>(), grzbiet = new Dictionary<string, Vector3>();

    /// <summary>Pokazuje wybrany pojazd i podpina jego koła oraz kierownicę.</summary>
    public void Zmien(Typ t)
    {
        typ = t;
        for (int i = 0; i < zestawy.Length; i++) zestawy[i].gameObject.SetActive(i == (int)t);
        if (t == Typ.Rower) { opis = null; ster = sterRower; koloP = koloPRower; koloT = koloTRower; sterPoz = pozRower[0]; kolP = pozRower[1]; kolT = pozRower[2]; return; }
        opis = opisy[(int)t - 1]; var z = zestawy[(int)t];
        ster = z.Find("Ster"); koloP = z.Find("KoloP"); koloT = z.Find("KoloT");
        sterPoz = V(opis.ster); kolP = V(opis.koloP); kolT = V(opis.koloT);
    }
    static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        // Koła na powierzchni: ciało fizyczne ugina się, model roweru zostaje na ziemi
        float up = rower.Rozbity ? 0 : rower.kola[0].ugiecie, ut = rower.Rozbity ? 0 : rower.kola[1].ugiecie;
        float sr = Mathf.Lerp(ut, up, 0.42f / 1.02f), pochyl = Mathf.Atan2(ut - up, 1.02f) * Mathf.Rad2Deg;
        float gl = 1 - Mathf.Exp(-35f * dt);
        if (rower.Pedaluje && typ == Typ.Rower) bujanie = Mathf.Sin(rower.KatKorby) * Mathf.Lerp(1.5f, 4.5f, rower.we.sprint ? 1 : 0); else bujanie = Mathf.Lerp(bujanie, 0, 8 * dt);
        modelRoweru.localPosition = Vector3.Lerp(modelRoweru.localPosition, new Vector3(0, sr, 0), gl);
        modelRoweru.localRotation = Quaternion.Slerp(modelRoweru.localRotation, Quaternion.Euler(pochyl, 0, bujanie), gl);

        Quaternion skret = Quaternion.AngleAxis(rower.KatSkretu, osSteru);
        // Fizyka liczy koło roweru; mniejsze koła kręcą się odpowiednio szybciej
        float szybciej = Mathf.Min(6, Rower.R / rower.Dane.promienKola);
        if (ster) ster.localRotation = skret;
        koloP.localPosition = ster ? sterPoz + skret * (kolP - sterPoz) : kolP;
        koloP.localRotation = (ster ? skret : Quaternion.Euler(0, rower.KatSkretu * 0.3f, 0)) * Quaternion.Euler(rower.kola[0].kat * szybciej * Mathf.Rad2Deg % 360, 0, 0);
        koloT.localRotation = Quaternion.Euler(rower.kola[1].kat * szybciej * Mathf.Rad2Deg % 360, 0, 0);
        if (typ != Typ.Rower) { if (!rower.Rozbity) Stojac(dt, skret); return; }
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
            float wspiecie = Mathf.Sin(rower.KatKorby + (s == "L" ? 0 : Mathf.PI)) * 9f;
            Quaternion st = Quaternion.Euler(4 + (rower.Pedaluje ? wspiecie : 0), 0, 0);
            Vector3 kostka = ped + modelRoweru.rotation * (st * new Vector3(0, 0.092f, -0.075f));
            Konczyna("Udo." + s, "Podudzie." + s, kostka, modelRoweru.TransformDirection(new Vector3(zn * 0.28f, 0.1f, 1)), Vector3.forward);
            Ustaw("Stopa." + s, st);
        }
    }
    float manual;

    /// <summary>Postawa stojąca: hulajnogi przodem, deskorolka bokiem; prawa noga odpycha się od ziemi.</summary>
    void Stojac(float dt, Quaternion skret)
    {
        bool deska = typ == Typ.Deskorolka;
        float h = opis.poklad, c = Mathf.Max(rower.Przysiad, deska ? 0.10f : 0), gl = 1 - Mathf.Exp(-9f * dt);
        pchanie = Mathf.Lerp(pchanie, rower.Pedaluje ? 1 : 0, gl);
        postoj = Mathf.Lerp(postoj, rower.NaZiemi && Mathf.Abs(rower.Predkosc) < 0.5f && !rower.Pedaluje ? 1 : 0, gl);
        zwrot = Mathf.Lerp(zwrot, deska ? Mathf.Lerp(78, 32, Mathf.Max(pchanie, postoj)) : 0, gl);
        manual = Mathf.Lerp(manual, rower.we.manual && rower.NaZiemi ? 1 : 0, gl);
        lot = Mathf.Lerp(lot, rower.NaZiemi ? 0 : 1, 1 - Mathf.Exp(-6f * dt));
        patrz = Mathf.Lerp(patrz, rower.we.skret * 28f, 1 - Mathf.Exp(-5 * dt));

        // W zakręcie deska zostaje bliżej podłoża niż pochylone ciało
        if (deska) zestawy[(int)typ].localRotation = Quaternion.Euler(0, 0, rower.NaZiemi ? -0.7f * Mathf.Clamp(Mathf.DeltaAngle(0, transform.eulerAngles.z), -30, 30) : 0);

        // Stopy: lewa na podeście, prawa krąży: przód, odepchnięcie po ziemi, powrót
        Vector3 lewa = new Vector3(-0.015f, h, deska ? 0.20f : 0.10f), prawa = new Vector3(0.015f, h, deska ? -0.23f : -0.13f), odbicie;
        float f = Mathf.Repeat(rower.KatKorby / Mathf.PI, 1), bok = deska ? 0.22f : 0.17f;
        Vector3 przod = new Vector3(bok, 0, 0.16f), tyl = new Vector3(bok, 0, -0.42f);
        if (f < 0.22f) odbicie = Vector3.Lerp(prawa, przod, f / 0.22f) + Vector3.up * (0.06f * Mathf.Sin(f / 0.22f * Mathf.PI));
        else if (f < 0.62f) odbicie = Vector3.Lerp(przod, tyl, (f - 0.22f) / 0.40f);
        else odbicie = Vector3.Lerp(tyl, prawa, (f - 0.62f) / 0.38f) + Vector3.up * (0.13f * Mathf.Sin((f - 0.62f) / 0.38f * Mathf.PI));
        prawa = Vector3.Lerp(prawa, odbicie, pchanie); prawa = Vector3.Lerp(prawa, new Vector3(bok, 0, -0.02f), postoj);

        float pochyl = Mathf.Lerp(deska ? 6 : 9, deska ? 30 : 46, c) + 9 * pchanie - 8 * manual;
        Quaternion obrot = Quaternion.Euler(0, zwrot, 0);
        Quaternion Cz(float ile) => obrot * Quaternion.Euler(pochyl * ile, 0, 0);
        Vector3 biodra = new Vector3(0.03f * pchanie + 0.05f * postoj, h + kosci["Miednica"].poz.y - 0.035f - 0.23f * c - 0.06f * pchanie, (deska ? 0 : -0.06f) - 0.10f * c - 0.16f * manual)
                         - obrot * Vector3.forward * (deska ? 0.03f + 0.1f * c : 0);
        Ustaw("Miednica", Cz(0.35f)); kosci["Miednica"].t.position = modelRoweru.TransformPoint(biodra);
        Ustaw("Kregoslup", Cz(0.7f)); Ustaw("Klatka", Cz(1)); Ustaw("Szyja", Quaternion.Euler(0, zwrot * 0.45f, 0) * Quaternion.Euler(pochyl * 0.5f, 0, 0));
        Ustaw("Glowa", Quaternion.Euler(5, patrz + (deska ? 12 : 0), 0) * Quaternion.Euler(0, -42, 0));

        foreach (var s in new[] { "L", "R" })
        {
            float zn = s == "L" ? -1 : 1;
            Ustaw("Obojczyk." + s, Cz(1));
            Vector3 spocz = new Vector3(zn * .9f, -.55f, -.45f);
            if (deska)
            {
                // Ręce luźno w dół, lekko od ciała; w przysiadzie do przodu, w locie na boki, przy odpychaniu machają na zmianę
                Vector3 kier = Vector3.Lerp(new Vector3(zn * 0.36f, -1, 0.10f), new Vector3(zn * 0.55f, -0.75f, 0.45f), c);
                kier = Vector3.Lerp(kier, new Vector3(zn * 0.95f, -0.45f, 0.18f), lot);
                kier += new Vector3(-zn * 0.10f * pchanie, rower.we.skret * zn * 0.14f + 0.12f * Mathf.Abs(rower.we.skret), -zn * 0.38f * pchanie * Mathf.Cos(f * 2 * Mathf.PI));
                float zgiecie = Mathf.Lerp(Mathf.Lerp(0.955f, 0.86f, c), 0.93f, lot) - 0.05f * pchanie;
                Vector3 bark = kosci["Ramie." + s].t.position;
                Konczyna("Ramie." + s, "Przedramie." + s, bark + modelRoweru.TransformDirection(obrot * kier.normalized) * (dlugoscReki * zgiecie), modelRoweru.TransformDirection(obrot * new Vector3(zn * 0.45f, 0.1f, -1)), spocz);
                // Dłoń przedłuża przedramię, wnętrzem do uda
                Kosc pr = kosci["Przedramie." + s], dl = kosci["Dlon." + s];
                Vector3 os = (dl.t.position - pr.t.position).normalized;
                dl.t.rotation = Quaternion.LookRotation(os, modelRoweru.TransformDirection(obrot * new Vector3(zn, 0.2f, 0.25f))) * Quaternion.Inverse(Quaternion.LookRotation(palce[s], grzbiet[s])) * dl.obr;
            }
            else
            {
                // Chwyt jak na rowerze, przeniesiony na kierownicę hulajnogi
                Vector3 chwyt = new Vector3(zn * opis.dlon[0], opis.dlon[1], opis.dlon[2]) + dlonPoz[s] - new Vector3(zn * 0.265f, 0.935f, 0.3825f);
                Konczyna("Ramie." + s, "Przedramie." + s, modelRoweru.TransformPoint(sterPoz + skret * (chwyt - sterPoz)), modelRoweru.TransformDirection(new Vector3(zn * 0.7f, -0.6f, -0.45f)), spocz);
                kosci["Dlon." + s].t.rotation = modelRoweru.rotation * skret * dlonObr[s];
            }
            bool l = s == "L"; float naZiemi = l ? 0 : Mathf.Max(pchanie, postoj);
            Quaternion st = Quaternion.Euler(0, Mathf.Lerp(deska ? 74 : l ? 6 : 28, deska ? 20 : 4, naZiemi), 0) * Quaternion.Euler(l ? 0 : pchanie * Mathf.InverseLerp(0.45f, 0.62f, f) * Mathf.InverseLerp(0.95f, 0.62f, f) * 32, 0, 0);
            Konczyna("Udo." + s, "Podudzie." + s, modelRoweru.TransformPoint((l ? lewa : prawa) + st * new Vector3(0, 0.085f, -0.06f)), modelRoweru.TransformDirection(obrot * new Vector3(zn * 0.22f, 0.1f, 1)), Vector3.forward);
            Ustaw("Stopa." + s, st);
        }
    }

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
        rb.angularVelocity = rower.PredkoscKatowa * 0.5f;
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
