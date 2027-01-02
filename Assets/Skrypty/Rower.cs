using UnityEngine;

/// <summary>Polecenia gracza (z klawiatury, pada albo z testu automatycznego).</summary>
public struct Polecenia
{
    public float skret, gaz, hamulec, pochyl, beczka;
    public bool sprint, skok, manual;
    public int trik;                                    // 1-4, gdy wciśnięty klawisz triku
}

/// <summary>
/// Fizyka roweru, hulajnóg i deskorolki (różnią się danymi w klasie Pojazd): bryła sztywna, dwa koła ze sprężynami i tarciem opon.
/// Koła działają siłami w punktach styku, więc przyspieszanie, hamowanie, skręt,
/// wybicia i lądowania wynikają z sił, a nie z animacji.
/// Początek układu leży na ziemi między kołami, przód to +Z.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Rower : Jazda
{
    public const float R = 0.335f;                     // promień koła
    /// <summary>Krok fizyki w sekundach. Sprężyny i opony są do niego dobrane: przy dwa razy dłuższym pojazd drga i kręci się w miejscu.</summary>
    public const float KrokFizyki = .01f;
    const float Masa = 55f;                            // rower 13 kg + jeździec 42 kg
    const float SkokZaw = 0.33f;                       // ugięcie: opona + widelec + nogi jeźdźca
    static readonly Vector3[] Piasty = { new Vector3(0, 0.33f, 0.60f), new Vector3(0, 0.33f, -0.42f) };

    [Header("Opony i zawieszenie")]
    public float sprezyna = 10500f, progresja = 42000f, tlumienie = 820f;
    public float sztywnoscBoczna = 600f, silaHamulca = 400f;
    [Header("Powietrze")]
    public bool asysta = true;

    public Transform model;                            // część widoczna

    public Rigidbody Cialo { get; private set; }
    public override Vector3 PredkoscKatowa => Cialo.angularVelocity;
    public override Vector3 PredkoscLiniowa => Cialo.linearVelocity;
    public override float Predkosc => Vector3.Dot(Cialo.linearVelocity, transform.forward);
    public float Ladowanie { get; private set; }       // naładowanie skoku 0..1
    public float CzasLotu { get; private set; }
    public bool Poslizg { get; private set; }
    public Vector3 NormalnaPodloza { get; private set; } = Vector3.up;

    public event System.Action<float> Wyladowal;       // czas lotu
    public event System.Action Wybicie;
    public event System.Action<int> WykonanoTrik;

    int maska;
    float czasStyku, czasRampy = -9;
    Vector3 normalnaRampy = Vector3.up;
    bool lecial, poprzSkok;
    Vector3 predkoscPrzed;                             // sprzed zderzenia
    Collider[] kolizjeUpadku;

    void Awake()
    {
        Time.fixedDeltaTime = KrokFizyki;              // ustawienia projektu nie trafiały do wersji przeglądarkowej
        Cialo = GetComponent<Rigidbody>();
        Cialo.mass = Masa;
        Cialo.centerOfMass = new Vector3(0, 0.80f, 0.0f);
        Cialo.inertiaTensor = new Vector3(8.5f, 4.2f, 7f);
        Cialo.inertiaTensorRotation = Quaternion.identity;
        Cialo.linearDamping = 0; Cialo.angularDamping = 0.05f;
        Cialo.maxAngularVelocity = 14;
        Cialo.interpolation = RigidbodyInterpolation.Interpolate;
        Cialo.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        maska = ~((1 << 8) | (1 << 9) | (1 << 11) | (1 << 12) | (1 << 2));

        // Kolizje w czasie jazdy: rama i tułów jeźdźca
        var sliski = new PhysicsMaterial("rama") { dynamicFriction = 0.25f, staticFriction = 0.25f, bounciness = 0,
                                                   frictionCombine = PhysicsMaterialCombine.Minimum };
        var rama = gameObject.AddComponent<CapsuleCollider>();
        rama.direction = 2; rama.radius = 0.09f; rama.height = 0.9f; rama.center = new Vector3(0, 0.50f, 0.08f); rama.material = sliski;
        var tulow = gameObject.AddComponent<CapsuleCollider>();
        tulow.radius = 0.17f; tulow.height = 0.75f; tulow.center = new Vector3(0, 1.10f, 0.0f); tulow.material = sliski;

        // Dodatkowe bryły leżącego roweru, włączane po upadku
        kolizjeUpadku = new Collider[3];
        for (int i = 0; i < 2; i++)
        {
            var b = gameObject.AddComponent<BoxCollider>();
            b.center = Piasty[i]; b.size = new Vector3(0.02f, 0.60f, 0.60f); kolizjeUpadku[i] = b;
        }
        var k = gameObject.AddComponent<BoxCollider>();
        k.center = new Vector3(0, 0.92f, 0.38f); k.size = new Vector3(0.64f, 0.06f, 0.08f); kolizjeUpadku[2] = k;
        foreach (var c in kolizjeUpadku) c.enabled = false;
        this.tulow = tulow;
    }
    Collider tulow;

    float korbaPoprz;
    public override float KorbaObrazu => Mathf.Lerp(korbaPoprz, KatKorby, (Time.time - Time.fixedTime) / Time.fixedDeltaTime);

    void FixedUpdate()
    {
        korbaPoprz = KatKorby;
        float dt = Time.fixedDeltaTime;
        if (Rozbity || Pieszo) return;

        ZnajdzStyki();
        bool ziemia = NaZiemi;
        Vector3 v = predkoscPrzed = Cialo.linearVelocity;
        float pr = Predkosc;

        if (ziemia)
        {
            NormalnaPodloza = kola[0].styk && kola[1].styk
                ? (kola[0].normalna + kola[1].normalna).normalized
                : (kola[0].styk ? kola[0].normalna : kola[1].normalna);
            if (lecial && CzasLotu > 0.12f)
            {
                if (SprawdzLadowanie(v)) return;
                if (Trik > 0) ZakonczTrik();
                Wyladowal?.Invoke(CzasLotu);
            }
            if (Trik > 0) Trik = 0;                      // ledwie podskok: trik się nie zaczął
            CzasLotu = 0; lecial = false; czasStyku += dt;
            // Najbardziej stroma normalna z ostatniej chwili (krawędź rampy ma już inną)
            if (NormalnaPodloza.y < 0.55f && (NormalnaPodloza.y <= normalnaRampy.y || Time.time - czasRampy > 0.25f)) { normalnaRampy = NormalnaPodloza; czasRampy = Time.time; }
        }
        else
        {
            if (!lecial) { lecial = true; WyjscieZQuartera(v); Wybicie?.Invoke(); }
            CzasLotu += dt; czasStyku = pochyl = 0;
        }

        // Skręt kierownicy ograniczony tak, by nie przekroczyć przyczepności
        // i żeby pojazd nie kręcił się szybciej, niż da się to opanować
        const float rozstaw = 1.02f, przeciazenie = .92f * 9.81f, najszybszyObrot = 1.9f;
        float maxKat = Mathf.Min(Dane.katMax, Mathf.Atan(rozstaw * Mathf.Min(przeciazenie / Mathf.Max(.5f, pr * pr), najszybszyObrot / Mathf.Max(.5f, Mathf.Abs(pr)))) * Mathf.Rad2Deg);
        float korekta = TrzymajKierunek(pr, rozstaw, dt);
        // Kierownica wraca na wprost szybciej, niż skręca: po puszczeniu klawisza pojazd ma od razu jechać prosto
        bool powrot = Mathf.Abs(we.skret) < .05f || we.skret * KatSkretu < 0;
        KatSkretu = Mathf.MoveTowards(KatSkretu, ziemia ? Mathf.Clamp(we.skret * maxKat + korekta, -maxKat, maxKat) : we.skret * 12f, (ziemia && !powrot ? 190f : 340f) * dt);

        SilyKol(dt, pr);
        if (ziemia) Rownowaga(pr, v); else SterowanieWPowietrzu();
        Skok(dt); Triki(dt, ziemia);

        // Opór powietrza: 0.5 * ro * CdA * v^2
        Cialo.AddForce(-0.27f * v.magnitude * v);

        float cel = Mathf.Clamp01((kola[0].ugiecie + kola[1].ugiecie) * 0.5f / 0.24f) + Ladowanie * 0.7f + (ziemia ? 0 : 0.25f);
        Przysiad = Mathf.Lerp(Przysiad, Mathf.Clamp01(cel), 1 - Mathf.Exp(-18f * dt));
    }

    /// <summary>
    /// Bez wciśniętego skrętu jeździec sam trzyma obrany kierunek: lekko kontruje kierownicą,
    /// gdy pochyłość albo krawężnik obraca pojazd. Zwraca poprawkę kąta kierownicy w stopniach.
    /// </summary>
    float TrzymajKierunek(float pr, float rozstaw, float dt)
    {
        const float maxOdchylka = 25f, maxPochylosc = 30f;
        bool skreca = Mathf.Abs(we.skret) > 0.05f;
        czasProsto = skreca ? 0 : czasProsto + dt;
        // Na ścianach ramp, w dłuższym locie i podczas skręcania kierunek wybiera gracz albo rampa
        if (skreca || CzasLotu > 0.3f || Vector3.Angle(NormalnaPodloza, Vector3.up) > maxPochylosc) { maKierunek = false; return 0; }
        if (!NaZiemi) return 0;

        float kat = Mathf.Atan2(transform.forward.x, transform.forward.z) * Mathf.Rad2Deg;
        float obrot = Vector3.Dot(Cialo.angularVelocity, transform.up);
        // Po puszczeniu skrętu kierunek ustala się dopiero, gdy zakręt wygaśnie
        bool zakretTrwa = !maKierunek && czasProsto < 0.25f && Mathf.Abs(obrot) > 0.4f;
        if (zakretTrwa) return 0;
        float blad = Mathf.DeltaAngle(kat, kierunek);
        // Duża odchyłka to odbicie od przeszkody: nowy kierunek zamiast wracania na siłę
        if (!maKierunek || Mathf.Abs(blad) > maxOdchylka) { kierunek = kat; maKierunek = true; blad = 0; }
        if (Mathf.Abs(pr) < 0.4f) return 0;

        float zadanyObrot = blad * Mathf.Deg2Rad * 4f - obrot * 0.3f;
        float ster = Mathf.Atan(zadanyObrot * rozstaw / Mathf.Max(1f, Mathf.Abs(pr))) * Mathf.Rad2Deg * Mathf.Sign(pr);
        return Mathf.Clamp(ster, -12f, 12f);
    }
    float kierunek, czasProsto; bool maKierunek;

    /// <summary>Szuka najgłębszego styku obwodu koła promieniami w jego płaszczyźnie.</summary>
    void ZnajdzStyki()
    {
        Vector3 gora = transform.up;
        for (int i = 0; i < 2; i++)
        {
            Vector3 piasta = transform.TransformPoint(Piasty[i]), start = piasta + gora * 0.36f;
            var k = kola[i];
            k.styk = false; k.ugiecie = 0; k.nacisk = 0;
            for (int a = -75; a <= 75; a += 15)
            {
                float rad = a * Mathf.Deg2Rad;
                Vector3 obwod = piasta + (transform.forward * Mathf.Sin(rad) - gora * Mathf.Cos(rad)) * R;
                Vector3 d = obwod - start;
                if (!Physics.Raycast(start, d.normalized, out var h, d.magnitude, maska, QueryTriggerInteraction.Ignore)) continue;
                float gl = Vector3.Dot(h.point - obwod, h.normal);
                // Pionowa ściana to zderzenie ramy, nie podparcie koła
                // W przechyle bok krawężnika wygląda jak podłoże; po pionowej ścianie jedzie się tylko stojąc do niej prostopadle, jak w quarterze
                if (gl <= k.ugiecie || Vector3.Dot(h.normal, gora) < (h.normal.y > .5f ? .35f : .85f)) continue;
                k.styk = true; k.ugiecie = Mathf.Min(gl, SkokZaw); k.normalna = h.normal; k.punkt = h.point;
            }
            kola[i] = k;
        }
    }

    void SilyKol(float dt, float pr)
    {
        Poslizg = false; Pedaluje = false;
        bool cofanie = we.hamulec > 0.1f && pr < 0.4f && we.gaz < 0.1f;
        for (int i = 0; i < 2; i++)
        {
            var k = kola[i];
            if (!k.styk)
            {
                k.kat += k.obroty * dt; k.obroty *= 1 - 0.15f * dt; kola[i] = k;
                continue;
            }
            Vector3 vp = Cialo.GetPointVelocity(k.punkt);
            float vn = Vector3.Dot(vp, k.normalna);
            float n = sprezyna * k.ugiecie + progresja * k.ugiecie * k.ugiecie - tlumienie * vn;
            n = Mathf.Clamp(n, 0, 9000f);
            k.nacisk = n;

            Vector3 przod = i == 0 ? Quaternion.AngleAxis(KatSkretu, transform.up) * transform.forward : transform.forward;
            przod = Vector3.ProjectOnPlane(przod, k.normalna).normalized;
            Vector3 bok = Vector3.Cross(k.normalna, przod);
            float vWzdl = Vector3.Dot(vp, przod), vBok = Vector3.Dot(vp, bok);

            // Trawnik hamuje, najmocniej małe twarde kółka, i słabiej trzyma w zakręcie
            bool trawa = NaTrawniku(k.punkt); miekko = Mathf.MoveTowards(miekko, trawa ? 1 : 0, 2 * dt);
            float toczenie = trawa ? Mathf.Min(Dane.toczenie * 2.2f, .05f) + .008f * Mathf.InverseLerp(R, .03f, Dane.promienKola) : Dane.toczenie;
            float wzdl = -toczenie * n * Mathf.Clamp(vWzdl, -1, 1);          // opór toczenia
            if (i == 1 && we.gaz > 0.05f)
            {
                float p = we.sprint ? Dane.mocSprint : Dane.moc, vm = we.sprint ? Dane.vSprint : Dane.vMax;
                float kadencja = Mathf.InverseLerp(vm, vm * 0.77f, vWzdl);  // powyżej tej prędkości napęd już nie pomaga
                // Gdy przód robi się lekki, jeździec odpuszcza, żeby pojazd nie stanął dęba. Na tylnym kole jedzie się tylko celowo
                float przyczepnie = we.manual ? 1 : Mathf.Lerp(.35f, 1, Mathf.InverseLerp(10, 75, kola[0].nacisk));
                wzdl += przyczepnie * we.gaz * Mathf.Min(Dane.silaMax * (we.sprint ? 1.2f : 1f), p / Mathf.Max(1f, vWzdl)) * kadencja;
                Pedaluje = kadencja > 0.02f && !Dane.naped;
            }
            if (i == 1 && cofanie) wzdl -= vWzdl > -1.4f ? 70f : 0;
            float ham = cofanie ? 0 : we.hamulec * silaHamulca * (i == 0 ? 0.55f : 0.45f);
            // Hamulec i postój: siła nie większa niż potrzebna do zatrzymania
            if (we.gaz < 0.05f && !cofanie && Mathf.Abs(vWzdl) < 0.3f) ham = Mathf.Max(ham, 60f);
            wzdl -= Mathf.Clamp(vWzdl * Masa * 0.08f / dt, -ham, ham);      // mocniejszy chwyt przeskakiwał przez zero i kołysał pojazdem
            float poprz = -vBok * sztywnoscBoczna;

            // Koło tarcia: suma sił opony nie przekracza mi * N
            Vector2 f = new Vector2(wzdl, poprz);
            float max = Dane.tarcie * (trawa ? .78f : 1) * n;
            if (f.magnitude > max) { f = f.normalized * max; if (Mathf.Abs(vBok) > 0.8f) Poslizg = true; }
            Cialo.AddForceAtPosition(k.normalna * n + przod * f.x + bok * f.y, k.punkt);

            k.obroty = vWzdl / R; k.kat += k.obroty * dt;
            kola[i] = k;
        }
        // Korba: kręci się z przełożeniem przy pedałowaniu, inaczej ustawia się poziomo
        if (Pedaluje) KatKorby += (typ == Typ.Rower ? Mathf.Clamp(kola[1].obroty * 0.55f, 3f, 11f) : we.sprint ? 4.6f : 3.5f) * dt;
        else KatKorby = Mathf.Lerp(KatKorby, Mathf.Round(KatKorby / Mathf.PI) * Mathf.PI, 1 - Mathf.Exp(-9f * dt));
    }

    static bool NaTrawniku(Vector3 p)
    {
        var d = Otoczenie.Dane; return d != null && d.Trawa(p.x, p.z) && Mathf.Abs(p.y - d.Teren(p.x, p.z) - .06f) < .2f;     // rampa nad trawnikiem to nie trawa
    }
    float miekko;
    /// <summary>0 na twardej nawierzchni, 1 na trawniku.</summary>
    public float Miekko => NaZiemi ? miekko : 0;

    /// <summary>Praca ciałem: moment utrzymujący pochylenie potrzebne w zakręcie.</summary>
    void Rownowaga(float pr, Vector3 v)
    {
        Vector3 przod = transform.forward;
        float stromo = Vector3.Angle(NormalnaPodloza, Vector3.up);
        float przysp = pr * Mathf.Abs(pr) * Mathf.Tan(KatSkretu * Mathf.Deg2Rad) / 1.02f;
        // Prostowanie z głębokiego przechyłu podnosi ciało; zbyt szybkie podrzucało pojazd i kończyło się upadkiem
        pochyl = Mathf.MoveTowards(pochyl, Mathf.Clamp(Mathf.Atan(przysp / 9.81f) * Mathf.Rad2Deg, -NajwiekszyPrzechyl, NajwiekszyPrzechyl), TempoPrzechylu * Time.fixedDeltaTime);
        // Równowaga w zakręcie zależy od pionu, nie od kąta bandy; dopiero na ścianie rampy ciało ustawia się do niej prostopadle
        Vector3 wZakrecie = Quaternion.AngleAxis(-pochyl, przod) * Vector3.ProjectOnPlane(Vector3.up, przod).normalized;
        Vector3 doRampy = Vector3.ProjectOnPlane(NormalnaPodloza, przod).normalized;
        Vector3 cel = Vector3.Slerp(wZakrecie, doRampy, Mathf.InverseLerp(38f, 58f, stromo));
        float blad = Vector3.SignedAngle(transform.up, cel, przod) * Mathf.Deg2Rad;
        float w = Vector3.Dot(Cialo.angularVelocity, przod);
        // Wzmocnienie musi przewyższać moment wywracający m*g*h = 431 Nm/rad; siła zależy od docisku kół
        // Podbicie koła na krawędzi płyty nie odbiera jeźdźcowi równowagi, dlatego część siły zostaje zawsze
        float docisk = Mathf.Lerp(.45f, 1, (kola[0].nacisk + kola[1].nacisk) / 260f);
        Cialo.AddTorque(przod * (docisk * Mathf.Clamp(blad * 2100f - w * 300f, -1500f, 1500f)));

        // Na postoju noga na ziemi równoważy lekki spadek, więc pojazd nie pełznie
        if (we.gaz < .05f && we.hamulec < .1f && Mathf.Abs(pr) < .3f && stromo < 12 && kola[0].styk && kola[1].styk)
            Cialo.AddForce(-Vector3.Project(Physics.gravity * Masa, Vector3.ProjectOnPlane(przod, NormalnaPodloza)));

        // Jeździec dokręca biodrami: pojazd od razu słucha kierownicy i nie obraca się w poślizgu
        float zadany = pr * Mathf.Tan(KatSkretu * Mathf.Deg2Rad) / 1.02f, obrot = Vector3.Dot(Cialo.angularVelocity, NormalnaPodloza);
        if (stromo < 35 && kola[0].styk && kola[1].styk) Cialo.AddTorque(NormalnaPodloza * (docisk * Mathf.Clamp((zadany - obrot) * 75, -150, 150)));

        // Manual: odchylenie do tyłu z balansem na tylnym kole
        Vector3 prawo = transform.right;
        float wx = Vector3.Dot(Cialo.angularVelocity, prawo);
        if (we.manual && kola[1].styk && pr > 1.5f)
        {
            float kat = 90f - Vector3.Angle(przod, NormalnaPodloza);        // uniesienie przodu
            Cialo.AddTorque(prawo * Mathf.Clamp(-(24f - kat) * 26f - wx * 75f, -330f, 200f));
        }
        else if (kola[0].styk != kola[1].styk)
        {
            Cialo.AddTorque(-prawo * wx * 14f); float uniesiony = 90f - Vector3.Angle(przod, NormalnaPodloza);
            if (kola[1].styk && uniesiony > 8 && uniesiony < 80) Cialo.AddTorque(prawo * Mathf.Clamp((uniesiony - 8) * 14 - wx * 45, 0, 330));
        }

        // Chwilowy przechył da się jeszcze uratować, przewraca dopiero taki, który trwa
        lezy = Vector3.Angle(transform.up, NormalnaPodloza) > 68f ? lezy + Time.fixedDeltaTime : 0;
        if (lezy > .3f && czasStyku > 0.1f) { Debug.Log($"[UPADEK] przewrót, pion {transform.up}, podłoże {NormalnaPodloza}, styki {kola[0].styk}/{kola[1].styk}, ster {KatSkretu:0}"); Rozbij(v); }
    }

    const float NajwiekszyPrzechyl = 36, TempoPrzechylu = 130;     // stopnie, stopnie na sekundę
    float lezy, pochyl;

    /// <summary>W locie moment pędu zostaje; gracz dodaje ograniczony moment ciałem.</summary>
    void SterowanieWPowietrzu()
    {
        Vector3 w = transform.InverseTransformDirection(Cialo.angularVelocity);
        Vector3 zad = new Vector3(we.pochyl * 6.2f, we.skret * 5.6f, -we.beczka * 6f);
        bool steruje = Mathf.Abs(we.pochyl) + Mathf.Abs(we.skret) + Mathf.Abs(we.beczka) > 0.15f;
        Vector3 e;
        if (steruje) e = (zad - w) * 5.5f;
        else if (asysta && Przewidz(out var n, out var vl, out float tl))
        {
            Vector3 kier = Vector3.ProjectOnPlane(vl, n);
            if (kier.magnitude < 1.5f) kier = Vector3.ProjectOnPlane(transform.forward, n);
            Quaternion q = Quaternion.LookRotation(kier, n) * Quaternion.Inverse(transform.rotation);
            if (q.w < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            q.ToAngleAxis(out float kat, out Vector3 os);
            if (float.IsInfinity(os.x)) os = Vector3.up;
            float szybko = Mathf.Clamp(kat * Mathf.Deg2Rad / Mathf.Max(0.18f, tl * 0.55f), 0, 7f);
            e = (transform.InverseTransformDirection(os.normalized * szybko) - w) * 9f;
        }
        else e = -w * 1.2f;
        e = Vector3.ClampMagnitude(e, 42f);
        Cialo.AddRelativeTorque(Vector3.Scale(e, Cialo.inertiaTensor));
    }

    /// <summary>Tor balistyczny: gdzie i na jakie podłoże spadnie rower.</summary>
    bool Przewidz(out Vector3 n, out Vector3 vl, out float t)
    {
        Vector3 p = transform.position + transform.up * 0.3f, v = Cialo.linearVelocity;
        const float k = 0.06f;
        for (t = 0; t < 3f; t += k)
        {
            Vector3 d = v * k + 0.5f * k * k * Physics.gravity;
            if (Physics.Raycast(p, d.normalized, out var h, d.magnitude + 0.25f, maska, QueryTriggerInteraction.Ignore)
                && h.normal.y > 0.12f) { n = h.normal; vl = v; return true; }
            p += d; v += Physics.gravity * k;
        }
        n = Vector3.up; vl = v; return false;
    }

    /// <summary>Przy wylocie z niemal pionowej rampy jeździec odpycha się od krawędzi, by wrócić na łuk.</summary>
    void WyjscieZQuartera(Vector3 v)
    {
        if (!asysta || Time.time - czasRampy > 0.3f || v.y < 2.2f) return;
        Vector3 odRampy = Vector3.ProjectOnPlane(normalnaRampy, Vector3.up).normalized;
        Cialo.AddForce(odRampy * (0.9f - Vector3.Dot(v, odRampy)), ForceMode.VelocityChange);
    }

    void Skok(float dt)
    {
        if (we.skok) Ladowanie = Mathf.MoveTowards(Ladowanie, 1, dt / 0.25f);
        else
        {
            if (poprzSkok && Ladowanie > 0 && czasStyku > 0.03f)
            {
                Vector3 kier = (NormalnaPodloza * 0.6f + Vector3.up * 0.4f).normalized;
                Cialo.AddForce(kier * ((2.5f + 1.7f * Ladowanie) * Dane.skok), ForceMode.VelocityChange);
            }
            Ladowanie = Mathf.MoveTowards(Ladowanie, 0, dt / 0.12f);
        }
        poprzSkok = we.skok;
    }

    int zamowiony, poprzTrik; float czekaNaLot;

    /// <summary>Trik z ziemi zaczyna się od pełnego wyskoku; w locie rusza od razu, a na dużych rampach można łączyć kilka.</summary>
    void Triki(float dt, bool ziemia)
    {
        float czas = Trik == PodwojnyTrik(typ) ? .6f : .42f; int k = we.trik; bool nowy = k > 0 && poprzTrik == 0 && k <= Dane.triki.Length; poprzTrik = k; czekaNaLot -= dt;
        if (nowy && ziemia && czekaNaLot <= 0 && czasStyku > .03f)
        {
            Vector3 kier = (NormalnaPodloza * .6f + Vector3.up * .4f).normalized; zamowiony = k; czekaNaLot = .3f; Ladowanie = 0;
            Cialo.AddForce(kier * (4.1f * Mathf.Max(.95f, Dane.skok)), ForceMode.VelocityChange); return;
        }
        if (ziemia) { if (czekaNaLot <= 0) zamowiony = 0; return; }
        if (Trik == 0 && (nowy || zamowiony > 0) && CzasLotu > .02f) { Trik = nowy ? k : zamowiony; PostepTriku = 0; zamowiony = 0; }
        if (Trik > 0 && (PostepTriku += dt / czas) >= 1) ZakonczTrik();
    }

    /// <summary>Trik z dwoma pełnymi obrotami trwa dłużej.</summary>
    public static int PodwojnyTrik(Typ t) => t == Typ.Rower ? -1 : t == Typ.Deskorolka ? 6 : 5;

    void ZakonczTrik() { int t = Trik; Trik = 0; PostepTriku = 0; WykonanoTrik?.Invoke(t); }

    /// <summary>Zostawia pojazd na miejscu, gdy gracz idzie pieszo.</summary>
    public void Zaparkuj(bool tak)
    {
        if (tak == Pieszo) return;
        we = default; chod = default; Trik = zamowiony = 0; Ladowanie = Przysiad = 0; Pedaluje = false; maKierunek = false;
        if (tak) { Cialo.linearVelocity = Cialo.angularVelocity = Vector3.zero; Pieszo = true; Cialo.isKinematic = true; tulow.enabled = false; KatSkretu = 0; return; }
        Pieszo = false; Cialo.isKinematic = false; tulow.enabled = true;
    }

    /// <summary>Zwraca true, gdy lądowanie kończy się upadkiem.</summary>
    bool SprawdzLadowanie(Vector3 v)
    {
        Vector3 po = Vector3.ProjectOnPlane(v, NormalnaPodloza);
        float przechyl = Vector3.Angle(Vector3.ProjectOnPlane(transform.up, transform.forward), Vector3.ProjectOnPlane(NormalnaPodloza, transform.forward));
        float bokiem = Vector3.Angle(Vector3.ProjectOnPlane(transform.forward, NormalnaPodloza), po);
        float uderzenie = -Vector3.Dot(v, NormalnaPodloza);
        bool zle = przechyl > (CzasLotu < .5f ? 80f : 58f) || Vector3.Angle(transform.up, NormalnaPodloza) > 70f || uderzenie > 13.5f
                   || (CzasLotu > .4f && po.magnitude > 4.5f && bokiem > 63f && bokiem < 117f)
                   || Trik > 0 && PostepTriku < .6f;                       // deska albo podest jeszcze w obrocie
        if (zle) { Debug.Log($"[UPADEK] lądowanie po {CzasLotu:0.00} s: przechył {przechyl:0}, bokiem {bokiem:0}, uderzenie {uderzenie:0.0}, podłoże {NormalnaPodloza}"); Rozbij(v); }
        return zle;
    }

    void OnCollisionEnter(Collision c)
    {
        if (Rozbity || Pieszo || c.gameObject.layer >= 11) return;     // piłka i kamień nie przewracają
        float sila = c.impulse.magnitude / Masa;
        bool wTulow = c.GetContact(0).thisCollider == tulow;
        if (sila <= (wTulow ? 3.6f : 5.5f)) return;
        var k = c.GetContact(0); Debug.Log($"[UPADEK] {c.collider.name}, siła {sila:0.0}, tułów={wTulow}, punkt {transform.InverseTransformPoint(k.point)}, normalna {k.normal}");
        Rozbij(predkoscPrzed);
    }

    public void Rozbij(Vector3 v)
    {
        if (Rozbity || Pieszo) return;
        Rozbity = true; Trik = zamowiony = 0; lezy = 0;
        tulow.enabled = false;
        foreach (var c in kolizjeUpadku) c.enabled = true;
        Cialo.mass = 13f;
        Cialo.centerOfMass = new Vector3(0, 0.45f, 0.05f);
        Cialo.inertiaTensor = new Vector3(2f, 1.8f, 1.1f);
        Cialo.angularDamping = 0.6f;
        Cialo.AddRelativeTorque(new Vector3(0, Random.Range(-1f, 1f), Random.value < .5f ? -4f : 4f), ForceMode.VelocityChange);
        Ladowanie = 0;
        ZglosUpadek(v);
    }

    public void Ustaw(Vector3 p, Quaternion q)
    {
        Rozbity = false; Trik = zamowiony = 0;
        tulow.enabled = true;
        foreach (var c in kolizjeUpadku) c.enabled = false;
        Cialo.mass = Masa;
        Cialo.centerOfMass = new Vector3(0, 0.80f, 0);
        Cialo.inertiaTensor = new Vector3(8.5f, 4.2f, 7f);
        Cialo.angularDamping = 0.05f;
        Cialo.position = p; Cialo.rotation = q;
        transform.SetPositionAndRotation(p, q);
        Cialo.linearVelocity = Cialo.angularVelocity = Vector3.zero;
        KatSkretu = Ladowanie = CzasLotu = 0; lecial = false; poprzSkok = false; maKierunek = false; NormalnaPodloza = Vector3.up;
        for (int i = 0; i < 2; i++) kola[i] = default;
    }
}
