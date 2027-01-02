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
    public Transform modelRoweru, ster, koloP, koloT, korby, pedalL, pedalR;

    class Kosc { public Transform t; public Vector3 poz; public Quaternion obr; }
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
        var pierwsza = postacie[0]; rodzicPostaci = pierwsza.parent; postacPoz = pierwsza.localPosition; postacObr = pierwsza.localRotation;
        szkielety = new Dictionary<string, Kosc>[postacie.Length];
        for (int i = 0; i < postacie.Length; i++)
        {
            var k = szkielety[i] = new Dictionary<string, Kosc>(); var p = postacie[i];
            foreach (var t in p.GetComponentsInChildren<Transform>(true))
                if (!k.ContainsKey(t.name)) k[t.name] = new Kosc { t = t, poz = p.InverseTransformPoint(t.position), obr = Quaternion.Inverse(p.rotation) * t.rotation };
        }
        if (!modelRoweru) { baza = transform; UstawPostac(0); return; }                   // przechodzień: sama postać, bez pojazdu
        sterPoz = ster.localPosition; korbyPoz = korby.localPosition; kolP = koloP.localPosition; kolT = koloT.localPosition;
        pedalPoz = new[] { pedalL.localPosition - korbyPoz, pedalR.localPosition - korbyPoz };
        osSteru = new Vector3(0, 0.12f, -0.045f).normalized;
        sterRower = ster; koloPRower = koloP; koloTRower = koloT; pozRower = new[] { sterPoz, kolP, kolT };
        rower.Upadek += Rozpadnij; baza = modelRoweru; UstawPostac(0);
        Zmien(rower.typ);
    }

    // ------------------------------------------------------------ wybór postaci

    public Transform[] postacie; Dictionary<string, Kosc>[] szkielety; Dictionary<string, Kosc> kosci; Transform postac;
    public int Ktora { get; private set; } = -1;
    public Transform Postac => postac;

    /// <summary>0: chłopiec, 1: dziewczyna. Po upadku postać można zmienić dopiero, gdy wstanie.</summary>
    public void UstawPostac(int nr)
    {
        nr = Mathf.Clamp(nr, 0, postacie.Length - 1); if (nr == Ktora || rower && rower.Rozbity) return;
        for (int i = 0; i < postacie.Length; i++) postacie[i].gameObject.SetActive(i == nr);
        Ktora = nr; postac = postacie[nr]; kosci = szkielety[nr]; if (baza) Przenies(baza == modelRoweru || !modelRoweru ? rodzicPostaci : baza);
        foreach (var s in new[] { "L", "R" })
        {
            // Kierunek palców i grzbietu dłoni w pozie spoczynkowej, wyliczony z położenia knykci
            Vector3 d = kosci["Dlon." + s].poz, w = kosci["Wskazujacy." + s].poz, m = kosci["Maly." + s].poz, sr = (w + m) / 2;
            palce[s] = (sr - d).normalized; grzbiet[s] = Vector3.Cross(w - d, m - d).normalized * (s == "L" ? 1 : -1); osPalcow[s] = (w - m).normalized;
            // Chwyt: drążek leży w zgięciu palców, grzbiet dłoni do góry i lekko do przodu
            Quaternion q = Quaternion.LookRotation(new Vector3(0, -.12f, 1), new Vector3(0, 1, .12f)) * Quaternion.Inverse(Quaternion.LookRotation(palce[s], grzbiet[s]));
            dlonObr[s] = q * kosci["Dlon." + s].obr; dlonPoz[s] = new Vector3(s == "L" ? -Drazek.x : Drazek.x, Drazek.y, Drazek.z) - q * (sr - d - grzbiet[s] * .026f - palce[s] * .004f);
            // W którą stronę zgina się łokieć w pozie spoczynkowej
            Vector3 b = kosci["Ramie." + s].poz, l = kosci["Przedramie." + s].poz; lokiecSpocz[s] = Vector3.ProjectOnPlane(l - b, d - b).normalized;
            dlugoscReki = Vector3.Distance(b, l) + Vector3.Distance(l, d);
        }
    }
    static readonly Vector3 Drazek = new Vector3(.285f, .932f, .372f);                    // środek chwytu na kierownicy roweru
    readonly Dictionary<string, Vector3> osPalcow = new Dictionary<string, Vector3>(), lokiecSpocz = new Dictionary<string, Vector3>();

    /// <summary>Obraca dłoń i zgina palce: 0 luźna ręka, 1 zaciśnięta na drążku.</summary>
    void Dlon(string s, Quaternion obrot, float scisk)
    {
        Kosc d = kosci["Dlon." + s], p = kosci["Palce." + s]; d.t.rotation = obrot;
        p.t.rotation = obrot * Quaternion.Inverse(d.obr) * Quaternion.AngleAxis((s == "L" ? 1 : -1) * Mathf.Lerp(8, 62, scisk), osPalcow[s]) * p.obr;
    }

    /// <summary>Gracz siedzi w aucie: zamiast niego widać kierowcę za szybą.</summary>
    public void Ukryj(bool tak) => postac.gameObject.SetActive(!tak);

    public Vector3 SrodekGlowy => kosci["Glowa"].t.position + Vector3.up * .09f;
    public void SkalaGlowy(float s) { foreach (var k in szkielety) k["Glowa"].t.localScale *= s; }

    /// <summary>Kolor koszulki; bez koloru zostaje oryginalna.</summary>
    public void UstawKolor(Color? koszulka, Color kask)
    {
        var a = new MaterialPropertyBlock(); var b = new MaterialPropertyBlock(); var k = koszulka ?? Color.white; k.a = koszulka.HasValue ? 1 : 0; a.SetColor("_Kolor", k); b.SetColor("_Color", kask);
        foreach (var p in postacie) foreach (var r in p.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(r.name == "Kask" ? b : a);
    }

    [System.Serializable] public class OpisPojazdu { public string nazwa; public float[] ster, koloP, koloT, dlon; public float poklad, r; }
    Transform sterRower, koloPRower, koloTRower; Vector3[] pozRower; Typ typ; OpisPojazdu opis;
    float pchanie, postoj, lot, zwrot = 78, dlugoscReki;
    // Kierunek palców i grzbietu dłoni w pozie spoczynkowej (chwyt kierownicy)
    readonly Dictionary<string, Vector3> palce = new Dictionary<string, Vector3>(), grzbiet = new Dictionary<string, Vector3>();

    Transform baza;                                    // układ, w którym liczona jest poza: pojazd albo idący gracz

    /// <summary>Postać schodzi z pojazdu i od teraz należy do węzła pieszego.</summary>
    public void Zejdz(Transform wezel) { baza = wezel; Przenies(wezel); faza = 0; }
    public void Wsiadz() { baza = modelRoweru; Przenies(rodzicPostaci); manual = pchanie = lot = 0; }
    void Przenies(Transform rodzic) { postac.SetParent(rodzic, false); postac.localPosition = postacPoz; postac.localRotation = postacObr; }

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
        float dt = Time.deltaTime; if (!modelRoweru) { if (lezy) return; Ozyw(dt); Idac(dt); Wstawaj(dt); return; }
        // Koła na powierzchni: ciało fizyczne ugina się, model roweru zostaje na ziemi
        float up = rower.Rozbity ? 0 : rower.kola[0].ugiecie, ut = rower.Rozbity ? 0 : rower.kola[1].ugiecie;
        float sr = Mathf.Lerp(ut, up, 0.42f / 1.02f), pochyl = Mathf.Atan2(ut - up, 1.02f) * Mathf.Rad2Deg;
        float gl = 1 - Mathf.Exp(-35f * dt); if (lezy) return;      // pieszy gracz obalony przez policjanta
        Ozyw(dt);
        // Nacisk lewą nogą pochyla rower w prawo; na postoju rower opiera się na prawej nodze jeźdźca
        float buja = typ != Typ.Rower ? 0 : -9 * podparcie - (rower.Pedaluje ? Mathf.Sin(rower.KorbaObrazu) * Mathf.Lerp(1.2f, 6, wstaje) : 0); bujanie = Mathf.Lerp(bujanie, buja, 1 - Mathf.Exp(-14 * dt));
        modelRoweru.localPosition = Vector3.Lerp(modelRoweru.localPosition, new Vector3(0, sr, 0), gl);
        modelRoweru.localRotation = Quaternion.Slerp(modelRoweru.localRotation, Quaternion.Euler(pochyl, 0, rower.Pieszo ? typ == Typ.Rower ? 9 : typ == Typ.Deskorolka ? 0 : 13 : bujanie), gl);   // porzucony pojazd stoi na nóżce

        Quaternion skret = Quaternion.AngleAxis(rower.KatSkretu, osSteru);
        // Fizyka liczy koło roweru; mniejsze koła kręcą się odpowiednio szybciej
        float szybciej = Mathf.Min(6, Rower.R / rower.Dane.promienKola);
        if (ster) ster.localRotation = skret;
        koloP.localPosition = ster ? sterPoz + skret * (kolP - sterPoz) : kolP;
        koloP.localRotation = (ster ? skret : Quaternion.Euler(0, rower.KatSkretu * 0.3f, 0)) * Quaternion.Euler(rower.kola[0].kat * szybciej * Mathf.Rad2Deg % 360, 0, 0);
        koloT.localRotation = Quaternion.Euler(rower.kola[1].kat * szybciej * Mathf.Rad2Deg % 360, 0, 0);
        Bezwladnosc(dt);
        if (typ != Typ.Rower) { if (rower.Pieszo) { UstawTrik(0, 0, skret); Idac(dt); } else if (!rower.Rozbity) Stojac(dt, skret); return; }
        int trik = rower.Pieszo || rower.Rozbity ? 0 : rower.Trik; float pt = Mathf.Clamp01(rower.PostepTriku), unies = trik > 0 ? Mathf.Sin(Mathf.PI * pt) : 0; unies = Mathf.Sqrt(unies) * unies;
        var ramaT = zestawy[0]; Quaternion skretT = TrikRoweru(trik, Mathf.SmoothStep(0, 1, pt), unies, skret);
        float bezRak = trik == 4 ? unies : 0, lezac = trik == 5 ? unies : 0;
        var kr = Quaternion.Euler(rower.KorbaObrazu * Mathf.Rad2Deg, 0, 0);
        korby.localRotation = kr;
        pedalL.localPosition = korbyPoz + kr * pedalPoz[0];
        pedalR.localPosition = korbyPoz + kr * pedalPoz[1];
        if (rower.Rozbity) return;
        if (rower.Pieszo) { Idac(dt); return; }

        // Trzy pozycje: na siodełku, na stojąco w sprincie i nisko nad rowerem na zjazdach; na postoju noga na ziemi
        float c = rower.Przysiad, tylem = rower.we.manual && rower.NaZiemi ? 1 : 0, noga = Mathf.Sin(rower.KorbaObrazu) * pedaluje, jazda = 1 - podparcie;   // noga: 1, gdy naciska lewa
        manual = Mathf.Lerp(manual, tylem, 1 - Mathf.Exp(-8 * dt));
        Vector3 biodra = new Vector3(0, .80f - .25f * c - .05f * manual, -.17f - .12f * c - .20f * manual - .05f * lot);
        biodra = Vector3.Lerp(biodra, new Vector3(0, .765f, -.135f), siedzi); biodra = Vector3.Lerp(biodra, new Vector3(0, .80f + .015f * Mathf.Cos(2 * rower.KorbaObrazu), .02f), wstaje); biodra = Vector3.Lerp(biodra, new Vector3(.02f, .71f, .06f), podparcie);
        float luz = 1 - .7f * siedzi;                   // z siodełka ciało mniej się rusza
        biodra += new Vector3(cialo.x * .6f, cialo.y * 1.5f, cialo.z) * luz + new Vector3(-noga * Mathf.Lerp(.010f, .035f, wstaje) + bujanie * Mathf.Deg2Rad * .55f * wstaje - skretM * .03f * jazda + Szum(1) * .006f, Szum(2) * .004f, 0);
        if (trik == 2) biodra += new Vector3(0, .20f, -.04f) * unies; biodra = Vector3.Lerp(biodra, new Vector3(0, 1.10f, -.50f), lezac);
        float pochylT = Mathf.Lerp(Mathf.Lerp(40 + 20 * c - 9 * manual, 33, siedzi), 47, wstaje); pochylT = Mathf.Lerp(pochylT, 24, podparcie) + 1.2f * oddech + 1.5f * Szum(3); pochylT = Mathf.Lerp(Mathf.Lerp(pochylT, 12, bezRak), 78, lezac);
        // W zakręcie tułów kładzie się do środka, a barki idą za kierownicą; przy pedałowaniu barki pracują przeciwnie do bioder
        float przechylT = -skretM * 7 * jazda - cialo.x * 80 - bujanie * .7f - noga * Mathf.Lerp(1.5f, 4, wstaje), obrotT = rower.KatSkretu * .2f + noga * Mathf.Lerp(1.5f, 5, wstaje);
        Quaternion Tulow(float ile, float dod) => Quaternion.Euler(pochylT * ile + dod, obrotT * ile, przechylT * ile);
        var mied = kosci["Miednica"]; Vector3 kostkaL = Pedal("L", dt, out var stL), kostkaR = Pedal("R", dt, out var stR);
        // Tailwhip: stopy czekają w górze, aż rama wróci. Superman: nogi wyprostowane do tyłu
        if (trik == 2) { kostkaL = modelRoweru.TransformPoint(pedalL.localPosition + new Vector3(0, .09f + .30f * unies, -.07f)); kostkaR = modelRoweru.TransformPoint(pedalR.localPosition + new Vector3(0, .09f + .30f * unies, -.07f)); }
        if (lezac > 0) { kostkaL = Vector3.Lerp(kostkaL, modelRoweru.TransformPoint(new Vector3(-.11f, 1.10f, -1.34f)), lezac); kostkaR = Vector3.Lerp(kostkaR, modelRoweru.TransformPoint(new Vector3(.11f, 1.16f, -1.36f)), lezac); stL = Quaternion.Slerp(stL, Quaternion.Euler(75, 0, 0), lezac); stR = Quaternion.Slerp(stR, Quaternion.Euler(75, 0, 0), lezac); }
        for (int i = 0; i < 4; i++)
        {
            Ustaw("Miednica", Quaternion.Euler(pochylT * Mathf.Lerp(.45f, .95f, lezac), -noga * 3, noga * Mathf.Lerp(2, 5, wstaje) - bujanie * .4f)); mied.t.position = modelRoweru.TransformPoint(biodra); Siegaj(kostkaL, kostkaR);
            Ustaw("Kregoslup", Tulow(.8f, cialo.z * 90)); Ustaw("Klatka", Tulow(1.05f, cialo.z * 130)); Ustaw("Obojczyk.L", Tulow(1.05f, 0)); Ustaw("Obojczyk.R", Tulow(1.05f, 0));
            // Ręce muszą sięgać kierownicy z lekko ugiętymi łokciami: jeśli nie sięgają, tułów pochyla się mocniej
            float brak = Mathf.Max(Vector3.Distance(kosci["Ramie.L"].t.position, Chwyt("L", skretT)), Vector3.Distance(kosci["Ramie.R"].t.position, Chwyt("R", skretT))) - dlugoscReki * .95f; brak *= 1 - bezRak;
            if (brak <= 0) break; pochylT = lezac > 0 ? Mathf.Min(pochylT + brak * 150, 86) : pochylT + brak * 150;
        }
        Ustaw("Szyja", Quaternion.Euler(pochylT * .55f, rower.KatSkretu * .3f, przechylT * .4f));
        Glowa(4 + 12 * lot + Mathf.Abs(noga) * 1.5f * wstaje, rower.KatSkretu * .25f);

        foreach (var s in new[] { "L", "R" })
        {
            float zn = s == "L" ? -1 : 1;
            // Barspin: dłonie puszczają kierownicę i łapią ją po obrocie. No Hander: ręce szeroko na boki
            Vector3 dlon = Chwyt(s, skretT) + (trik == 1 ? modelRoweru.TransformDirection(new Vector3(zn * .12f, .16f, -.10f)) * unies : Vector3.zero);
            dlon = Vector3.Lerp(dlon, kosci["Ramie." + s].t.position + modelRoweru.TransformDirection(new Vector3(zn * .94f, .30f, .05f).normalized) * (dlugoscReki * .96f), bezRak);
            Konczyna("Ramie." + s, "Przedramie." + s, dlon, modelRoweru.TransformDirection(new Vector3(zn, 0.15f - .5f * podparcie - .3f * siedzi, -0.45f)), lokiecSpocz[s]);
            Dlon(s, modelRoweru.rotation * (trik == 6 ? ramaT.localRotation : Quaternion.identity) * skretT * dlonObr[s], 1 - Mathf.Max(bezRak, trik == 1 ? .8f * unies : 0));
            // Kolano od wewnętrznej strony zakrętu odchyla się na bok
            Konczyna("Udo." + s, "Podudzie." + s, s == "L" ? kostkaL : kostkaR, modelRoweru.TransformDirection(new Vector3(zn * (.24f + .55f * Mathf.Max(0, zn * skretM) * (1 - pedaluje)) + Szum(zn > 0 ? 4 : 5) * .06f, 0.1f, 1)), Vector3.forward);
            Ustaw("Stopa." + s, s == "L" ? stL : stR);
        }
    }

    /// <summary>Chwyt na kierownicy. Przy tabletopie kierownica kładzie się razem z rowerem, przy tailwhipie zostaje na miejscu.</summary>
    Vector3 Chwyt(string s, Quaternion skret)
    {
        Vector3 p = sterPoz + skret * (dlonPoz[s] - sterPoz); return rower.Trik == 6 ? zestawy[0].TransformPoint(p) : modelRoweru.TransformPoint(p);
    }

    /// <summary>Triki na rowerze: 1 barspin, 2 tailwhip, 3 x-up, 4 bez rąk, 5 superman, 6 tabletop. Zwraca skręt, za którym idą dłonie.</summary>
    Quaternion TrikRoweru(int trik, float p, float unies, Quaternion skret)
    {
        var z = zestawy[0]; z.localRotation = Quaternion.identity; z.localPosition = Vector3.zero;
        void Przod(Quaternion q) { ster.localRotation = q * ster.localRotation; koloP.localPosition = sterPoz + q * (koloP.localPosition - sterPoz); koloP.localRotation = q * koloP.localRotation; }
        if (trik == 1) Przod(Quaternion.AngleAxis(360 * p, osSteru));
        else if (trik == 2)
        {
            // Rama okrąża główkę, a kierownica z przednim kołem stoi w miejscu
            var q = Quaternion.AngleAxis(-360 * p, osSteru); z.localRotation = q; z.localPosition = sterPoz - q * sterPoz; Przod(Quaternion.Inverse(q));
        }
        else if (trik == 3) { var q = Quaternion.AngleAxis(95 * unies, osSteru); Przod(q); return q * skret; }
        else if (trik == 6) { var q = Quaternion.Euler(0, 0, 62 * unies); Vector3 sr = new Vector3(0, .72f, 0); z.localRotation = q; z.localPosition = sr - q * sr; }
        return skret;
    }

    /// <summary>Kostka nad pedałem; prawa noga na postoju stoi palcami na ziemi.</summary>
    Vector3 Pedal(string s, float dt, out Quaternion st)
    {
        // Pięta opada przy nacisku i unosi się na dole obrotu
        float f = rower.KorbaObrazu + (s == "L" ? 0 : Mathf.PI); st = Quaternion.Euler(6 + pedaluje * (12 - 14 * Mathf.Cos(f)) + 6 * lot, 0, 0);
        Vector3 k = (s == "L" ? pedalL : pedalR).position + modelRoweru.rotation * (st * new Vector3(0, 0.092f, -0.075f)); if (s == "L" || podparcie < .001f) return k;
        Quaternion q = Quaternion.Euler(24, 14, 0); Vector3 ziemia = transform.TransformPoint(new Vector3(.25f, 0, .09f)) + transform.rotation * (q * new Vector3(0, .085f, -.06f));
        st = Quaternion.Slerp(st, Quaternion.Inverse(modelRoweru.rotation) * transform.rotation * q, podparcie); return Vector3.Lerp(k, ziemia, podparcie) + transform.up * (.06f * Mathf.Sin(podparcie * Mathf.PI));
    }

    /// <summary>Zniża i przesuwa biodra, aż obie nogi sięgną stóp bez prostowania kolan na sztywno.</summary>
    void Siegaj(Vector3 kostkaL, Vector3 kostkaR, float ile = .982f)
    {
        var m = kosci["Miednica"].t;
        for (int i = 0; i < 4; i++) for (int k = 0; k < 2; k++)
        {
            string s = k == 0 ? "L" : "R"; Kosc u = kosci["Udo." + s], p = kosci["Podudzie." + s], st = kosci["Stopa." + s]; float max = (Vector3.Distance(u.poz, p.poz) + Vector3.Distance(p.poz, st.poz)) * ile * Skala;
            Vector3 d = (k == 0 ? kostkaL : kostkaR) - u.t.position; if (d.magnitude > max) m.position += d.normalized * (d.magnitude - max);
        }
    }

    // ------------------------------------------------------------ życie: oddech, rozglądanie się, przenoszenie ciężaru

    float czas, oddech, zmeczenie, skretM, siedzi, wstaje, podparcie, pedaluje, spojY, spojX, spojYV, spojXV, celY, celX, nastepne, poziomP;
    /// <summary>Powolny, gładki szum -1..1, u każdej postaci inny.</summary>
    float Szum(int nr) => Mathf.Clamp(Mathf.PerlinNoise(czas * .55f + nr * 17.3f, ziarno) * 2.4f - 1.2f, -1, 1);
    float ziarno;

    void Ozyw(float dt)
    {
        if (ziarno == 0) ziarno = 1 + Random.value * 90;
        float v = rower.Pieszo ? rower.chod.predkosc : rower.Predkosc; bool stoi = Mathf.Abs(v) < .5f && rower.NaZiemi && !rower.Pedaluje, sprint = rower.Pedaluje && rower.we.sprint;
        float g = 1 - Mathf.Exp(-6 * dt); czas += dt; zmeczenie = Mathf.MoveTowards(zmeczenie, sprint || rower.Pieszo && Mathf.Abs(v) > 4 ? 1 : 0, dt * (sprint ? .12f : .06f));
        fazaOddechu += dt * Mathf.Lerp(1.6f, 4.2f, zmeczenie); oddech = Mathf.Sin(fazaOddechu) * Mathf.Lerp(.8f, 1.8f, zmeczenie);
        skretM = Mathf.Lerp(skretM, rower.we.skret * Mathf.Clamp01(Mathf.Abs(v) / 3), g); pedaluje = Mathf.Lerp(pedaluje, rower.Pedaluje ? 1 : 0, g); wstaje = Mathf.Lerp(wstaje, sprint && rower.NaZiemi ? 1 : 0, g);
        podparcie = Mathf.Clamp01(Mathf.SmoothDamp(podparcie, stoi && !rower.Pieszo ? 1 : 0, ref podparcieV, stoi ? .22f : .13f, 20, Mathf.Max(dt, 1e-4f))); if (!stoi && podparcie < .002f) podparcie = 0;
        siedzi = Mathf.Lerp(siedzi, rower.NaZiemi && !sprint && !rower.we.manual && !rower.we.skok && rower.Przysiad < .55f && (rower.Pedaluje || Mathf.Abs(v) < 4) ? 1 : 0, g);
        if (typ == Typ.Rower) lot = Mathf.Lerp(lot, rower.NaZiemi ? 0 : 1, g);
        // Spojrzenie: na postoju swobodnie dookoła, w ruchu krótkie zerknięcia na boki
        if ((nastepne -= dt) < 0) { bool prosto = Random.value < (stoi ? .3f : .6f); nastepne = Random.Range(1.2f, stoi ? 3.5f : 5); celY = prosto ? 0 : Random.Range(-1f, 1) * (stoi ? 48 : 16); celX = prosto ? 0 : Random.Range(-6f, stoi ? 12 : 4); }
        if (!stoi) celY = Mathf.Clamp(celY, -16, 16);
        spojY = Mathf.SmoothDamp(spojY, celY, ref spojYV, .16f, 400, Mathf.Max(dt, 1e-4f)); spojX = Mathf.SmoothDamp(spojX, celX, ref spojXV, .2f, 400, Mathf.Max(dt, 1e-4f));
        poziomP = Mathf.Lerp(poziomP, rower.NaZiemi && !rower.Rozbity ? Mathf.Clamp(Mathf.DeltaAngle(0, baza.eulerAngles.z), -35, 35) : 0, 1 - Mathf.Exp(-10 * dt));
    }
    float fazaOddechu, podparcieV;

    /// <summary>Dokąd gracz patrzy myszą: w bok i w dół, w stopniach względem pojazdu.</summary>
    [System.NonSerialized] public Vector2 Spojrzenie;
    const float NajdalejGlowa = 70;
    /// <summary>Kierunek, w którym zwrócona jest twarz, w stopniach.</summary>
    public float KatGlowy { get { Vector3 d = kosci["Glowa"].t.rotation * Quaternion.Inverse(kosci["Glowa"].obr) * Vector3.forward; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; } }

    /// <summary>Głowa patrzy tam, gdzie gracz, albo w stronę skrętu, rozgląda się i trzyma poziom, gdy ciało kładzie się w zakręt.</summary>
    void Glowa(float pochylenie, float obrot)
    {
        float g = 1 - Mathf.Exp(-(Spojrzenie.sqrMagnitude > 25 ? 12 : 6) * Time.deltaTime);
        patrz = Mathf.Lerp(patrz, Mathf.Clamp(rower.we.skret * 34 + Spojrzenie.x, -NajdalejGlowa, NajdalejGlowa), g); patrzWDol = Mathf.Lerp(patrzWDol, Mathf.Clamp(Spojrzenie.y * .7f, -15, 25), g);
        Ustaw("Glowa", Quaternion.Euler(0, 0, -poziomP * .75f) * Quaternion.Euler(pochylenie + patrzWDol + spojX - oddech * .6f, patrz + obrot + spojY, -patrz * .12f));
    }
    float manual, patrzWDol;

    Vector3 cialo, cialoV, predkoscPrzed;              // wychylenie bioder w metrach, w układzie pojazdu
    /// <summary>Ciało nie jest przyklejone do pojazdu: zostaje w tyle przy ruszaniu, leci do przodu przy hamowaniu, sprężynuje na nierównościach.</summary>
    void Bezwladnosc(float dt)
    {
        if (dt < 1e-4f) return;
        Vector3 v = rower.Rozbity || rower.Pieszo ? Vector3.zero : rower.PredkoscLiniowa, a = Vector3.ClampMagnitude(transform.InverseTransformDirection((v - predkoscPrzed) / dt), 14); predkoscPrzed = v;
        Vector3 cel = new Vector3(-a.x * .0030f, rower.NaZiemi ? -Mathf.Clamp(a.y, -6, 10) * .0035f : 0, -a.z * .0075f);
        // Małe kroki, żeby sprężyna była stabilna także przy długich klatkach
        for (float t = Mathf.Min(dt, .1f); t > 0; t -= .01f) { float h = Mathf.Min(t, .01f); cialoV += ((cel - cialo) * 110 - cialoV * 15) * h; cialo += cialoV * h; }
        cialo = new Vector3(Mathf.Clamp(cialo.x, -.05f, .05f), Mathf.Clamp(cialo.y, -.05f, .03f), Mathf.Clamp(cialo.z, -.07f, .07f));
    }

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
        // Kolana amortyzują i dociążają deskę w zakręcie
        float vJ = Mathf.Clamp01(Mathf.Abs(rower.Predkosc) / 6); c = Mathf.Clamp01(c + .10f * Mathf.Abs(skretM) + .035f * (1 + Szum(6)) * vJ - cialo.y * 2.2f);

        // Trik: pojazd obraca się pod postacią, nogi idą w górę i na koniec łapią podest
        int trik = rower.Trik; float unies = trik > 0 ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(rower.PostepTriku)) : 0; bool chwytDeski = !deska && trik == 4, bezRak = !deska && trik == 6;
        UstawTrik(trik, Mathf.SmoothStep(0, 1, rower.PostepTriku), skret); if (chwytDeski) c = Mathf.Max(c, unies);

        // Stopy: lewa na podeście, prawa krąży: przód, odepchnięcie po ziemi, powrót
        Vector3 lewa = new Vector3(-0.015f, h, deska ? 0.20f : 0.10f), prawa = new Vector3(0.015f, h, deska ? -0.23f : -0.13f), odbicie;
        float f = Mathf.Repeat(rower.KorbaObrazu / Mathf.PI, 1), bok = deska ? 0.22f : 0.17f;
        Vector3 przod = new Vector3(bok, 0, 0.16f), tyl = new Vector3(bok, 0, -0.42f);
        if (f < 0.22f) odbicie = Vector3.Lerp(prawa, przod, Mathf.SmoothStep(0, 1, f / 0.22f)) + Vector3.up * (0.06f * Mathf.Sin(f / 0.22f * Mathf.PI));
        else if (f < 0.62f) odbicie = Vector3.Lerp(przod, tyl, (f - 0.22f) / 0.40f);
        else odbicie = Vector3.Lerp(tyl, prawa, Mathf.SmoothStep(0, 1, (f - 0.62f) / 0.38f)) + Vector3.up * (0.13f * Mathf.Sin((f - 0.62f) / 0.38f * Mathf.PI));
        if (unies > 0 && !chwytDeski && !bezRak && (deska || trik != 2)) { Vector3 g = Vector3.up * ((deska ? .26f : .30f) * unies); lewa += g + Vector3.forward * (.05f * unies); prawa += g - Vector3.forward * (.05f * unies); }
        prawa = Vector3.Lerp(prawa, odbicie, pchanie); prawa = Vector3.Lerp(prawa, new Vector3(bok, 0, -0.02f), postoj);

        // Odepchnięcie: ciało opada i pochyla się z nogą, potem się prostuje; barki skręcają się przeciwnie do bioder
        float pcha = pchanie * Mathf.Sin(Mathf.PI * Mathf.Clamp01((f - .12f) / .5f)), macha = pchanie * Mathf.Cos(f * 2 * Mathf.PI), stoiL = Mathf.Max(postoj, .35f * (1 - pchanie) * (1 - vJ));
        float pochyl = Mathf.Lerp(deska ? 6 : 9, deska ? 30 : 46, c) + 5 * pchanie + 11 * pcha - 8 * manual + 1.2f * oddech + 1.5f * Szum(3), przechylC = -skretM * (deska ? 9 : 6) * (1 - lot) - 3 * pcha + 2.5f * Szum(7) * stoiL;
        Quaternion obrot = Quaternion.Euler(0, zwrot, 0);
        Quaternion Cz(float ile) => Quaternion.Euler(cialo.z * 220 * ile, macha * (18 * ile - 9) + 4 * Szum(8) * stoiL * ile, (przechylC - cialo.x * 140) * ile) * obrot * Quaternion.Euler(pochyl * ile, 0, 0);
        Vector3 biodra = new Vector3(0.03f * pchanie + 0.05f * postoj, h + kosci["Miednica"].poz.y - 0.035f - 0.23f * c - 0.035f * pchanie - 0.045f * pcha, (deska ? 0 : -0.06f) - 0.10f * c - 0.16f * manual)
                         - obrot * Vector3.forward * (deska ? 0.03f + 0.1f * c : 0) + cialo * 1.2f + new Vector3(skretM * .035f * (1 - lot) + (.010f + .022f * postoj) * Szum(1), 0, .012f * Szum(2));
        Ustaw("Miednica", Cz(0.35f)); kosci["Miednica"].t.position = modelRoweru.TransformPoint(biodra);
        Quaternion Stopa(bool l) => Quaternion.Euler(0, Mathf.Lerp(deska ? 74 : l ? 6 : 28, deska ? 20 : 4, l ? 0 : Mathf.Max(pchanie, postoj)), 0) * Quaternion.Euler(l ? 0 : pchanie * Mathf.InverseLerp(0.45f, 0.62f, f) * Mathf.InverseLerp(0.95f, 0.62f, f) * 32, 0, 0);
        Vector3 Kostka(bool l) => modelRoweru.TransformPoint((l ? lewa : prawa) + Stopa(l) * new Vector3(0, 0.085f, -0.06f));
        Siegaj(Kostka(true), Kostka(false));
        Ustaw("Kregoslup", Cz(0.7f)); Ustaw("Klatka", Cz(1)); Ustaw("Szyja", Quaternion.Euler(0, zwrot * 0.45f, 0) * Quaternion.Euler(pochyl * 0.5f, 0, 0));
        Glowa(5 + 14 * lot + 5 * pcha, deska ? 12 : 0);

        foreach (var s in new[] { "L", "R" })
        {
            float zn = s == "L" ? -1 : 1;
            Ustaw("Obojczyk." + s, Cz(1));
            Vector3 spocz = lokiecSpocz[s];
            if (deska)
            {
                // Ręce luźno w dół, lekko od ciała; w przysiadzie do przodu, w locie na boki, przy odpychaniu machają na zmianę
                Vector3 kier = Vector3.Lerp(new Vector3(zn * 0.36f, -1, 0.10f), new Vector3(zn * 0.55f, -0.75f, 0.45f), c);
                kier = Vector3.Lerp(kier, new Vector3(zn * 0.95f, -0.45f, 0.18f), lot);
                kier += new Vector3(-zn * 0.10f * pchanie, rower.we.skret * zn * 0.14f + 0.12f * Mathf.Abs(rower.we.skret), -zn * 0.38f * pchanie * Mathf.Cos(f * 2 * Mathf.PI));
                // Ręce balansują: spóźniają się za ciałem i pływają niezależnie od siebie
                kier += Quaternion.Inverse(obrot) * new Vector3(-cialo.x * 7, Mathf.Max(0, -cialo.y) * 7, -cialo.z * 4) + new Vector3(zn * .10f * vJ, .10f * vJ + .05f * Szum(zn > 0 ? 9 : 10), .10f * Szum(zn > 0 ? 11 : 12));
                float zgiecie = Mathf.Lerp(Mathf.Lerp(0.94f, 0.84f, c), 0.90f, lot) - 0.03f * pchanie - .03f * vJ;
                Vector3 bark = kosci["Ramie." + s].t.position;
                Konczyna("Ramie." + s, "Przedramie." + s, bark + modelRoweru.TransformDirection(obrot * kier.normalized) * (dlugoscReki * zgiecie), modelRoweru.TransformDirection(obrot * new Vector3(zn * 0.45f, 0.1f, -1)), spocz);
                // Dłoń przedłuża przedramię, wnętrzem do uda
                Kosc pr = kosci["Przedramie." + s], dl = kosci["Dlon." + s];
                Vector3 os = (dl.t.position - pr.t.position).normalized;
                Dlon(s, Quaternion.LookRotation(os, modelRoweru.TransformDirection(obrot * new Vector3(zn, 0.2f, 0.25f))) * Quaternion.Inverse(Quaternion.LookRotation(palce[s], grzbiet[s])) * dl.obr, .1f);
            }
            else
            {
                // Chwyt jak na rowerze, przeniesiony na kierownicę hulajnogi
                Vector3 chwyt = new Vector3(zn * opis.dlon[0], opis.dlon[1], opis.dlon[2]) + dlonPoz[s] - new Vector3(zn * Drazek.x, Drazek.y, Drazek.z);
                Konczyna("Ramie." + s, "Przedramie." + s, modelRoweru.TransformPoint(Vector3.Lerp(sterPoz + skret * (chwyt - sterPoz) + (trik == 2 ? new Vector3(zn * .10f, .10f, -.06f) * unies : Vector3.zero), new Vector3(.09f, h + .02f, -.03f), chwytDeski && s == "R" ? unies : 0)) * (bezRak ? 1 - unies : 1) + (bezRak ? kosci["Ramie." + s].t.position + modelRoweru.TransformDirection(new Vector3(zn * .94f, .30f, .05f).normalized) * (dlugoscReki * .96f) : Vector3.zero) * (bezRak ? unies : 0), modelRoweru.TransformDirection(new Vector3(zn * 0.7f, -0.6f, -0.45f)), spocz);
                Dlon(s, modelRoweru.rotation * skret * dlonObr[s], 1);
            }
            bool l = s == "L";
            Konczyna("Udo." + s, "Podudzie." + s, Kostka(l), modelRoweru.TransformDirection(obrot * new Vector3(zn * 0.22f, 0.1f, 1)), Vector3.forward);
            Ustaw("Stopa." + s, Stopa(l));
        }
    }

    /// <summary>Obrót deski, podestu albo kierownicy w czasie triku; bez triku części wracają na miejsce.</summary>
    void UstawTrik(int trik, float p, Quaternion skret)
    {
        var z = zestawy[(int)typ]; float kat = 360 * p;
        if (typ == Typ.Deskorolka)
        {
            // W zakręcie deska zostaje bliżej podłoża niż pochylone ciało
            Quaternion lezy = Quaternion.Euler(0, 0, rower.NaZiemi && !rower.Pieszo ? -0.7f * Mathf.Clamp(Mathf.DeltaAngle(0, transform.eulerAngles.z), -30, 30) : 0);
            Quaternion o = trik == 1 ? Quaternion.Euler(0, 0, kat) : trik == 2 ? Quaternion.Euler(0, 0, -kat) : trik == 3 ? Quaternion.Euler(0, kat, 0) : trik == 4 ? Quaternion.Euler(0, kat, 0) * Quaternion.Euler(0, 0, kat) : trik == 5 ? Quaternion.Euler(0, -kat, 0) * Quaternion.Euler(0, 0, -kat) : trik == 6 ? Quaternion.Euler(0, 0, 2 * kat) : Quaternion.identity;
            Vector3 sr = new Vector3(0, opis.poklad, 0); z.localRotation = lezy * o; z.localPosition = lezy * (sr - o * sr) + Vector3.up * (trik > 0 ? .05f * Mathf.Sin(Mathf.PI * p) : 0); return;
        }
        // Tailwhip i heelwhip: podest z tylnym kołem krąży wokół kierownicy; barspin: kręci się sama kierownica
        Quaternion q = trik == 1 || trik == 3 || trik == 5 ? Quaternion.AngleAxis(trik == 1 ? -kat : trik == 5 ? -2 * kat : kat, osSteru) : Quaternion.identity; var rama = z.Find("Rama");
        rama.localRotation = q; rama.localPosition = sterPoz - q * sterPoz; koloT.localPosition = sterPoz + q * (kolT - sterPoz); koloT.localRotation = q * koloT.localRotation;
        if (trik != 2) return;
        Quaternion b = skret * Quaternion.AngleAxis(kat, osSteru); ster.localRotation = b; koloP.localPosition = sterPoz + b * (kolP - sterPoz); koloP.localRotation = b;
    }

    float faza, bieg, lotPieszo, wPrzysiad, ladow, ladowV, vPoprz, przysp, katPoprz, skretP, ciezar, vKroku, obnizenie; bool bylWLocie;

    /// <summary>Chód, bieg, skok, przechodzenie przez płot, kopnięcia i rzuty.</summary>
    void Idac(float dt)
    {
        var ch = rower.chod; float gl = 1 - Mathf.Exp(-10 * dt), v = vKroku = Mathf.Lerp(vKroku, ch.predkosc / Skala, 1 - Mathf.Exp(-14 * dt)); bool plot = ch.akcja == Akcja.Wspinanie;
        bieg = Mathf.Lerp(bieg, Mathf.Clamp01(Mathf.Abs(v) / 5.5f), gl); lotPieszo = Mathf.Lerp(lotPieszo, ch.wLocie ? 1 : 0, gl);
        faza = Mathf.Repeat(faza + v * dt / Mathf.Lerp(1.05f, 2.8f, bieg) * 2 * Mathf.PI, 2 * Mathf.PI);
        wyprost = Mathf.Clamp01(bieg * 2.2f - .35f);
        float idzie = Mathf.Clamp01(Mathf.Abs(v) / .8f), krok = Mathf.Lerp(.18f, .34f, bieg) * idzie, unies = Mathf.Lerp(.04f, .13f, bieg) * idzie;
        float zam = ch.akcja == Akcja.Zamach || ch.akcja == Akcja.ZamachNoga ? Mathf.Clamp01(ch.postep * 3) : 0, wyk = ch.akcja == Akcja.Rzut || ch.akcja == Akcja.Kop ? Mathf.Clamp01(ch.postep) : 0;
        bool rzut = ch.akcja == Akcja.Zamach || ch.akcja == Akcja.Rzut, kop = ch.akcja == Akcja.ZamachNoga || ch.akcja == Akcja.Kop;
        wPrzysiad = Mathf.Lerp(wPrzysiad, ch.kuca && !plot ? .40f : plot ? .10f : ch.trzyma && ch.pilka.y - baza.position.y < .6f ? .03f : 0, gl);

        // Rozpęd i hamowanie pochylają ciało, zakręt kładzie je do środka, lądowanie ugina kolana
        float dtB = Mathf.Max(dt, 1e-4f), katT = baza.eulerAngles.y; przysp = Mathf.Lerp(przysp, Mathf.Clamp((v - vPoprz) / dtB, -14, 14), gl); vPoprz = v; skretP = Mathf.Lerp(skretP, Mathf.Clamp(Mathf.DeltaAngle(katPoprz, katT) / dtB, -160, 160), gl); katPoprz = katT;
        if (bylWLocie && !ch.wLocie) ladowV = 1.5f; bylWLocie = ch.wLocie; for (float h = Mathf.Min(dt, .1f); h > 0; h -= .01f) { ladowV += (-ladow * 160 - ladowV * 18) * Mathf.Min(h, .01f); ladow += ladowV * Mathf.Min(h, .01f); }
        // Na postoju ciężar przechodzi z nogi na nogę
        float spokoj = (1 - idzie) * (1 - lotPieszo) * (plot || kop ? 0 : 1); ciezar = Mathf.Lerp(ciezar, Szum(13) > 0 ? 1 : -1, 1 - Mathf.Exp(-2.2f * dt));
        float sF = Mathf.Sin(faza), cF = Mathf.Cos(faza), kolysz = -sF * idzie, przechylP = -skretP * .055f * bieg - ciezar * 1.5f * spokoj;
        float pochyl = 2 + 13 * bieg + przysp * .9f + 1.2f * oddech + (rzut ? -9 * zam + 14 * Mathf.Sin(wyk * Mathf.PI) : 0) + (plot ? 8 : 0) + Mathf.Clamp01(wPrzysiad / .4f - .25f) * 30, bok = cF * idzie;
        Vector3 Noga(string s, out Quaternion obr)
        {
            float zn = s == "L" ? -1 : 1, f = faza + (s == "L" ? 0 : Mathf.PI), cs = Mathf.Cos(f), sn = Mathf.Sin(f);
            // Stopa: przy ziemi cofa się, w górze wraca do przodu
            float wznios = Mathf.Max(0, -Mathf.Sin(f - .25f * bieg));
            Vector3 st = new Vector3(zn * Mathf.Lerp(.095f, .06f, bieg), wznios * wznios * unies, cs * krok - .06f * bieg); 
            // Pięta dotyka ziemi pierwsza, a na końcu kroku stopa odbija się z palców
            float pieta = (Mathf.SmoothStep(0, 1, (-Mathf.Cos(f + .55f) - .1f) / .9f) * Mathf.Lerp(24, 34, bieg) - Mathf.SmoothStep(0, 1, (cs - .3f) / .7f) * Mathf.Lerp(17, 6, bieg)) * idzie;
            // Nieobciążona noga stoi luźno z przodu
            float wolna = Mathf.Clamp01(-ciezar * zn) * spokoj; st += new Vector3(zn * (.012f + .03f * wolna), 0, .05f * wolna - .015f * spokoj);
            st = Vector3.Lerp(st, new Vector3(zn * .10f, .20f + zn * .05f, .06f + zn * .14f), lotPieszo);
            if (plot) st = ch.postep < .68f ? new Vector3(zn * .10f, .12f + .13f * Mathf.Sin(ch.postep * 26 + (zn > 0 ? Mathf.PI : 0)), .16f) : new Vector3(zn * .12f, .16f * (1 - ch.postep) * 3, .05f + zn * .1f);
            if (kop && s == "R")
            {
                Vector3 tyl = new Vector3(.10f, .26f, -.46f), przod = new Vector3(.05f, .34f, .56f);
                st = ch.akcja == Akcja.ZamachNoga ? Vector3.Lerp(st, tyl, zam) : wyk < .4f ? Vector3.Lerp(tyl, przod, Mathf.SmoothStep(0, 1, wyk / .4f)) : Vector3.Lerp(przod, st, (wyk - .4f) / .6f); pieta = 20 * (1 - wyk);
            }
            obr = Quaternion.Euler(pieta, zn * Mathf.Lerp(7, 16, spokoj), 0); return baza.TransformPoint(st + obr * new Vector3(0, .085f, -.06f));
        }
        Quaternion Cz(float ile) => Quaternion.Euler(pochyl * ile, bok * Mathf.Lerp(7, -Mathf.Lerp(7, 13, bieg), ile) + 3 * Szum(8) * spokoj * ile + (rzut ? 18 * zam * ile - 14 * Mathf.Sin(wyk * Mathf.PI) * ile : 0), przechylP * ile + (kolysz * 4 + ciezar * 4 * spokoj) * Mathf.Lerp(1, -.6f, ile));
        Ustaw("Miednica", Cz(.1f) * Quaternion.Euler(pochyl * .3f, 0, 0)); kosci["Miednica"].t.position = baza.TransformPoint(new Vector3(kolysz * Mathf.Lerp(.024f, .012f, bieg) + ciezar * .032f * spokoj, kosci["Miednica"].poz.y - .018f - .045f * bieg - wPrzysiad - Mathf.Clamp(ladow, 0, .16f) + Mathf.Lerp(.012f, -.030f, bieg) * -Mathf.Cos(2 * faza) * idzie, .02f * bieg));
        // Biodra schodzą niżej przy długim kroku, płynnie i tylko w pionie
        var mt = kosci["Miednica"].t; Vector3 mp = mt.position; Siegaj(Noga("L", out _), Noga("R", out _), Mathf.Lerp(.997f, .985f, wyprost)); obnizenie = Mathf.Lerp(obnizenie, Mathf.Clamp(mp.y - mt.position.y, 0, .09f), 1 - Mathf.Exp(-12 * dt)); mt.position = mp + Vector3.down * obnizenie;
        Ustaw("Kregoslup", Cz(.7f)); Ustaw("Klatka", Cz(1)); Ustaw("Szyja", Quaternion.Euler(pochyl * .5f, 0, 0)); Glowa(3 + 6 * lotPieszo, skretP * .12f);
        foreach (var s in new[] { "L", "R" })
        {
            float zn = s == "L" ? -1 : 1, f = faza + (s == "L" ? 0 : Mathf.PI) - .35f, cs = Mathf.Cos(f);      // ręce spóźniają się za nogami
            Vector3 kostka = Noga(s, out var os); Konczyna("Udo." + s, "Podudzie." + s, kostka, baza.TransformDirection(new Vector3(zn * (.12f + .10f * spokoj), .1f, 1)), Vector3.forward); Ustaw("Stopa." + s, os);

            Ustaw("Obojczyk." + s, Cz(1)); Vector3 bark = kosci["Ramie." + s].t.position;
            // Ręka macha przeciwnie do nogi po tej samej stronie; w biegu łokcie są zgięte
            Vector3 kier = new Vector3(zn * (.13f + .07f * bieg + .03f * Szum(zn > 0 ? 9 : 10)) - zn * .12f * bieg * Mathf.Max(0, -cs), -1, .07f + .22f * bieg - cs * Mathf.Lerp(.38f, .85f, bieg) * idzie + .04f * Szum(zn > 0 ? 11 : 12)); float zgiecie = Mathf.Lerp(.95f, .74f, bieg) - Mathf.Max(0, -cs) * .07f * idzie;
            kier = Vector3.Lerp(kier, new Vector3(zn * .9f, -.55f, .1f), lotPieszo * .8f); Vector3 cel = bark + baza.TransformDirection(kier.normalized) * (dlugoscReki * Skala * zgiecie), lokiec = new Vector3(zn * .35f, -.1f, -1);
            if (plot) { cel = baza.TransformPoint(new Vector3(zn * .17f, ch.postep < .5f ? 1.42f + .12f * Mathf.Sin(ch.postep * 26 + (zn > 0 ? 0 : Mathf.PI)) : Mathf.Lerp(1.30f, .70f, (ch.postep - .5f) / .25f), .30f)); lokiec = new Vector3(zn * .8f, -.6f, -.2f); }
            else if (ch.trzyma)
            {
                bool nisko = ch.pilka.y - baza.position.y < .9f && Mathf.Abs(v) > .6f;       // kozłowanie jedną ręką
                if (!nisko) { cel = ch.pilka + baza.TransformDirection(new Vector3(zn * .135f, -.02f, -.03f)); lokiec = new Vector3(zn * .8f, -.8f, -.2f); }
                else if (s == "R") { cel = baza.position + baza.right * .30f + baza.forward * .30f + Vector3.up * Mathf.Max(.74f, ch.pilka.y - baza.position.y + .13f); lokiec = new Vector3(.6f, -.3f, -1); }
            }
            else if (ch.akcja == Akcja.Telefon && s == "R") { cel = kosci["Glowa"].t.position + baza.TransformDirection(new Vector3(.125f, .03f, .05f)) * Skala; lokiec = new Vector3(.8f, -1, .15f); }
            else if (rzut && s == "R")
            {
                Vector3 tyl = new Vector3(.62f, .35f, -.72f), gora = new Vector3(.25f, 1, .25f), przod = new Vector3(-.05f, -.25f, 1); float dl = Mathf.Lerp(zgiecie, .80f, zam);
                Vector3 k = ch.akcja == Akcja.Zamach ? Vector3.Slerp(kier.normalized, tyl.normalized, zam) : wyk < .3f ? Vector3.Slerp(tyl.normalized, gora.normalized, wyk / .3f) : wyk < .6f ? Vector3.Slerp(gora.normalized, przod.normalized, (wyk - .3f) / .3f) : Vector3.Slerp(przod.normalized, kier.normalized, (wyk - .6f) / .4f);
                cel = bark + baza.TransformDirection(k) * (dlugoscReki * (ch.akcja == Akcja.Rzut ? .95f : dl)); lokiec = new Vector3(.8f, -.3f, -.5f);
            }
            else if (rzut) cel = bark + baza.TransformDirection(Vector3.Slerp(kier.normalized, new Vector3(-.35f, -.15f, 1).normalized, zam * .8f)) * (dlugoscReki * .9f);
            Konczyna("Ramie." + s, "Przedramie." + s, cel, baza.TransformDirection(lokiec), lokiecSpocz[s]);
            Kosc pr = kosci["Przedramie." + s], dl2 = kosci["Dlon." + s]; Vector3 os2 = (dl2.t.position - pr.t.position).normalized;
            Dlon(s, Quaternion.LookRotation(os2, baza.TransformDirection(new Vector3(zn, .2f, .25f))) * Quaternion.Inverse(Quaternion.LookRotation(palce[s], grzbiet[s])) * dl2.obr, plot ? .8f : .15f + .5f * bieg);
        }
    }

    void Ustaw(string n, Quaternion zmiana) => kosci[n].t.rotation = baza.rotation * zmiana * kosci[n].obr;

    /// <summary>IK dwóch kości z kierunkiem zgięcia.</summary>
    void Konczyna(string a, string b, Vector3 cel, Vector3 zgiecie, Vector3 zgiecieSpocz)
    {
        Kosc ka = kosci[a], kb = kosci[b], kc = kosci[b.StartsWith("Prz") ? "Dlon" + b.Substring(b.Length - 2) : "Stopa" + b.Substring(b.Length - 2)];
        float l1 = Vector3.Distance(ka.poz, kb.poz) * Skala, l2 = Vector3.Distance(kb.poz, kc.poz) * Skala;
        Vector3 p = ka.t.position, d = cel - p;
        float dl = Mathf.Clamp(d.magnitude, 0.05f, (l1 + l2) * 0.999f);
        // Tuż przed wyprostem kończyna zwalnia, inaczej kolano strzela w jednej klatce
        bool noga = a[0] == 'U'; float prosta = noga ? Mathf.Lerp(.972f, .92f, wyprost) : .955f, miekko = (l1 + l2) * prosta, zapas = (l1 + l2) * (.999f - prosta); if (d.magnitude > miekko) dl = miekko + zapas * (1 - Mathf.Exp(-(d.magnitude - miekko) / zapas));
        d.Normalize();
        float x = (l1 * l1 - l2 * l2 + dl * dl) / (2 * dl);
        Vector3 bok = Vector3.ProjectOnPlane(zgiecie, d).normalized;
        Vector3 staw = p + d * x + bok * Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
        Obroc(ka, kb.poz - ka.poz, staw - p, zgiecieSpocz, bok);
        Obroc(kb, kc.poz - kb.poz, p + d * dl - staw, zgiecieSpocz, bok);
    }

    float wyprost = 1;                                  // 0: spokojny chód, noga prostuje się prawie do końca, 1: bieg i jazda, kolano zostaje ugięte
    float Skala => baza.lossyScale.x;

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
        rb.mass = masa; rb.linearVelocity = v + Vector3.Cross(rower.PredkoscKatowa, t.position - (modelRoweru ? modelRoweru : transform).position) * .7f + Random.insideUnitSphere * 0.3f;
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

    // ------------------------------------------------------------ przechodnie: upadek i płynne wstawanie

    bool lezy; float wstawanie = 1; Vector3 miednicaPoz; Quaternion miednicaObr; readonly Dictionary<Transform, Quaternion> lezenie = new Dictionary<Transform, Quaternion>();
    public bool Lezy => lezy;
    public Transform PrawaDlon => kosci["Dlon.R"].t;
    public void Przewroc(Vector3 v) { if (lezy) return; lezy = true; Rozpadnij(v); }
    /// <summary>Kierunek, w którym leży głowa.</summary>
    public float KatLezenia { get { Vector3 d = kosci["Glowa"].t.position - kosci["Miednica"].t.position; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; } }

    /// <summary>Kończy ragdoll; poza leżąca przechodzi w stojącą w ciągu sekundy.</summary>
    public void Podnies()
    {
        if (!lezy) return; lezenie.Clear(); foreach (var k in kosci.Values) if (k.t != postac) lezenie[k.t] = k.t.localRotation;
        var m = kosci["Miednica"].t; miednicaPoz = m.position; miednicaObr = m.rotation; Wstan(); lezy = false; wstawanie = 0;
    }
    void Wstawaj(float dt)
    {
        if (wstawanie >= 1) return; wstawanie = Mathf.Min(1, wstawanie + dt / 1.1f); float u = Mathf.SmoothStep(0, 1, wstawanie); var m = kosci["Miednica"].t;
        Vector3 p = m.position; Quaternion q = m.rotation; foreach (var x in lezenie) if (x.Key != m) x.Key.localRotation = Quaternion.Slerp(x.Value, x.Key.localRotation, u);
        m.SetPositionAndRotation(Vector3.Lerp(miednicaPoz, p, u), Quaternion.Slerp(miednicaObr, q, u));
    }

    public Vector3 PozycjaCiala => kosci["Klatka"].t.position;
}
