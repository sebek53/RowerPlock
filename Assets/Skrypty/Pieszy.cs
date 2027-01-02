using UnityEngine;

/// <summary>Polecenia dla gracza na piechotę.</summary>
/// <remarks>kier: kierunek względem kamery (x w bok, y w przód); gdy jest zerowy, działają ruch i obrot.</remarks>
public struct PoleceniaPieszego { public float ruch, obrot; public Vector2 kier; public Samochod.Ster auto; public bool bieg, skok, akcja, kamien, petarda, uzyj, kucnij; }

/// <summary>
/// Gracz na piechotę: chodzi, biega, skacze, przełazi przez ogrodzenia, kopie i rzuca piłkami oraz kamieniami.
/// Może też wsiąść do zaparkowanego auta i nim pojechać.
/// Pojazd stoi wtedy tam, gdzie gracz z niego zszedł.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class Pieszy : MonoBehaviour
{
    public Rower rower; public Jezdziec jezdziec; public Boiska boiska; public Kamienie kamienie; public Kanaly kanaly; public Krzaki krzaki; public Bazy bazy; public Petardy petardy; public Policja policja; public Parking parking; public Samochod[] samochody; public Ogrodek ogrodek; public Odkrycia odkrycia; public Las las; public Klatka klatka;
    [System.NonSerialized] public PoleceniaPieszego we;
    public bool Aktywny => rower.Pieszo;
    public Pilka Trzymana { get; private set; }
    public float Zamach { get; private set; }           // naładowanie rzutu lub kopnięcia 0..1
    public float Idealnie { get; private set; } = -1;   // siła, przy której piłka trafi do kosza; -1 gdy nie ma celu
    public string Podpowiedz { get; private set; } = "";
    /// <summary>Siły na sprint, 0-1. Po wyczerpaniu gracz biegnie wolniej, aż odsapnie.</summary>
    public float Kondycja { get; private set; } = 1;
    public bool Zmeczony { get; private set; }
    /// <summary>Gracz kuca: jest niższy, cichszy i wolniejszy.</summary>
    public bool Kuca { get; private set; }
    /// <summary>Drzewo, na którym gracz wisi, albo null.</summary>
    Las.Pien drzewo; float naWys, naKat;
    public bool NaDrzewie => drzewo != null;
    /// <summary>Gracz siedzi wysoko między liśćmi, więc z daleka go nie widać.</summary>
    public bool WKoronie => drzewo != null && naWys > 2.4f;
    public void Odpocznij() { Kondycja = 1; Zmeczony = false; }
    /// <summary>Auto, które gracz prowadzi, albo null.</summary>
    public Samochod Auto { get; private set; }
    public Vector3 Predkosc => Auto ? Auto.Cialo.linearVelocity : new Vector3(poziom.x, cc.isGrounded || wspina ? 0 : pion, poziom.z);

    const float Wzrost = 1.5f, Promien = .22f, MaxPlot = 3.1f, ZasiegPilki = 1.25f, ZasiegPojazdu = 2.2f;
    const int Teren = ~((1 << 8) | (1 << 9) | (1 << 11) | (1 << 12) | (1 << 2));
    enum Rodzaj { Brak, Pilka, Kamien, Petarda }

    const float Skradanie = 1.9f, WzrostKucania = .95f, Chod = 3.8f, Bieg = 5.8f, Sprint = 7.4f, CzasSprintu = 6, CzasOddechu = 5, NiskiPlot = 1.3f;
    CharacterController cc; int nrAuta; float krokStop; Vector3 poziom; float pion, czasSkoku, czasAkcji, kozlowanie, krokPlotu; Rodzaj zamach; bool poprzAkcja, poprzKamien, poprzPetarda, poprzSkok;
    // Przechodzenie przez ogrodzenie
    bool wspina; float pedPoPlocie, postep, czasWspinania; Vector3 od, nad, za;

    void Awake()
    {
        cc = GetComponent<CharacterController>(); cc.height = Wzrost; cc.radius = Promien; cc.center = new Vector3(0, Wzrost / 2 + .02f, 0); cc.stepOffset = .32f; cc.slopeLimit = 52; cc.skinWidth = .02f; cc.enabled = false;
    }

    // ------------------------------------------------------------ zejście i powrót na pojazd

    public bool Zejdz()
    {
        if (Aktywny || rower.Rozbity || !rower.NaZiemi || rower.Cialo.linearVelocity.magnitude > 3) return false;
        var tr = rower.transform; Vector3 przod = Vector3.ProjectOnPlane(tr.forward, Vector3.up).normalized, bok = Vector3.Cross(Vector3.up, przod), p = tr.position - bok * .55f;
        // Z lewej, a gdy tam ciasno, z prawej strony albo za pojazdem
        foreach (var d in new[] { -bok * .55f, bok * .55f, -przod * .9f }) if (!Physics.CheckCapsule(tr.position + d + Vector3.up * .5f, tr.position + d + Vector3.up * 1.2f, Promien, Teren, QueryTriggerInteraction.Ignore)) { p = tr.position + d; break; }
        if (Physics.Raycast(p + Vector3.up * .9f, Vector3.down, out var h, 3, Teren, QueryTriggerInteraction.Ignore)) p = h.point;
        rower.Zaparkuj(true); cc.enabled = false; transform.SetPositionAndRotation(p, Quaternion.LookRotation(przod)); cc.enabled = true;
        poziom = Vector3.zero; pion = 0; wspina = false; Zamach = 0; zamach = Rodzaj.Brak; poprzAkcja = poprzKamien = poprzSkok = true; Podpowiedz = "";
        foreach (var q in boiska.Pilki) Physics.IgnoreCollision(cc, q.GetComponent<Collider>());
        jezdziec.Zejdz(transform); return true;
    }

    public void Wsiadz()
    {
        if (!Aktywny) return; if (Auto) WysiadzZAuta(true); ogrodek.Zejdz(); drzewo = null; Kucaj(false); cc.enabled = true;
        kanaly.Przerwij(); klatka.Przerwij(); PuscPilke(Vector3.zero); cc.enabled = false; jezdziec.Wsiadz(); rower.Zaparkuj(false); Zamach = 0; Podpowiedz = "";
    }

    /// <summary>Stawia idącego gracza w innym miejscu.</summary>
    public void Przenies(Vector3 p, float kat) { klatka.Przerwij(); ogrodek.Zejdz(); drzewo = null; Kucaj(false); cc.enabled = false; transform.SetPositionAndRotation(p, Quaternion.Euler(0, kat, 0)); cc.enabled = true; poziom = Vector3.zero; }

    void PuscPilke(Vector3 v) { if (Trzymana) Trzymana.Pusc(v); Trzymana = null; }

    // ------------------------------------------------------------ auto

    /// <summary>Gracz wsiada do zaparkowanego auta. Zielone wolno wypożyczyć, każde inne to kradzież.</summary>
    public void WsiadzDoAuta(int i)
    {
        if (Auto || !Aktywny) return; Kucaj(false); PuscPilke(Vector3.zero); Zamach = 0; zamach = Rodzaj.Brak; nrAuta = i; bool moje = parking.NaMinuty(i); Vector3 p = parking.Miejsce(i); parking.Zabierz(i); Zajmij(samochody[parking.Typ(i)], p, parking.Obrot(i), parking.Kolor16(i));
        if (!moje) { parking.Wyj(p); policja.Zglos("kradzież auta", p); } Debug.Log($"[AUTO] wsiada nr {i} typ {parking.Typ(i)} na minuty={moje}");
    }

    void Zajmij(Samochod s, Vector3 p, Quaternion q, int lakier)
    {
        Auto = s;
        foreach (var a in Auto.GetComponentsInChildren<Collider>()) { foreach (var b in rower.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(a, b); foreach (var l in policja.ludzie) Physics.IgnoreCollision(a, l.GetComponent<Collider>()); }
        Auto.Przejmij(p, q, lakier, rower.postac); cc.enabled = false; poziom = Vector3.zero; pion = 0; jezdziec.Ukryj(true); Dzwiek.Graj("drzwi", p, .8f); rower.chod = default; rower.chod.wAucie = true; Podpowiedz = "";
    }

    /// <summary>Radiowóz na służbie nie należy do parkingu, więc po wyjściu stoi tam, gdzie stanął.</summary>
    public void WsiadzDoRadiowozu(Samochod s)
    {
        if (Auto || !Aktywny) return; Kucaj(false); PuscPilke(Vector3.zero); Zamach = 0; zamach = Rodzaj.Brak; nrAuta = -1; Zajmij(s, s.transform.position, s.transform.rotation, 0);
    }

    /// <summary>Auto zostaje na miejscu, a gracz staje obok. Bez przymusu trzeba najpierw zwolnić.</summary>
    public bool WysiadzZAuta(bool przymus = false)
    {
        if (!Auto || !przymus && Mathf.Abs(Auto.Predkosc) > 2.5f) return false; var t = Auto.transform; Vector3 miejsce = t.position + Vector3.up * .1f; float bok = Auto.szerokosc / 2 + .45f;
        foreach (var d in new[] { -t.right * bok, t.right * bok, -t.forward * (Auto.dlugosc / 2 + .6f), t.forward * (Auto.dlugosc / 2 + .6f), Vector3.up * 1.7f })
        {
            Vector3 c = t.position + d; if (Physics.Linecast(t.position + Vector3.up * .9f, c + Vector3.up * .9f, Teren & ~(1 << 10), QueryTriggerInteraction.Ignore) || Physics.CheckCapsule(c + Vector3.up * .5f, c + Vector3.up * 1.3f, Promien, Teren & ~(1 << 10), QueryTriggerInteraction.Ignore)) continue;
            miejsce = Physics.Raycast(c + Vector3.up * 1.2f, Vector3.down, out var h, 4, Teren & ~(1 << 10), QueryTriggerInteraction.Ignore) ? h.point : c; break;
        }
        var q = Quaternion.LookRotation(Vector3.ProjectOnPlane(t.forward, Vector3.up)); Physics.Raycast(t.position + Vector3.up, Vector3.down, out var z, 3, DaneZycia.Podloze, QueryTriggerInteraction.Ignore); Vector3 n = z.collider ? z.normal : Vector3.up;
        if (nrAuta < 0) Auto.Zaparkuj(); else Auto.gameObject.SetActive(false); if (nrAuta >= 0) parking.Odstaw(nrAuta, z.collider ? z.point : t.position, Quaternion.FromToRotation(Vector3.up, n) * q); Auto = null; rower.chod = default; jezdziec.Ukryj(false); Przenies(miejsce + Vector3.up * .03f, q.eulerAngles.y); czasSkoku = 0; poprzSkok = poprzAkcja = poprzKamien = true; Dzwiek.Graj("drzwi", miejsce, .8f); return true;
    }

    /// <summary>Gracz siedzi w aucie: postać jedzie razem z nim.</summary>
    void Prowadzi()
    {
        Auto.we = we.auto; transform.SetPositionAndRotation(Auto.transform.position, Auto.transform.rotation); rower.chod.wAucie = true; rower.chod.predkosc = 0; rower.chod.postep = Samochod.Kod(Auto.typ, Auto.Lakier); Podpowiedz = Mathf.Abs(Auto.Predkosc) < 1 && we.auto.gaz == 0 ? "W: jedź   E: wysiądź" : "";
        if (we.uzyj && !WysiadzZAuta()) gra.Komunikat("Zatrzymaj się, żeby wysiąść");
    }
    public Gra gra;

    // ------------------------------------------------------------ krok

    /// <summary>Wywoływane przez Gra co klatkę, gdy gracz idzie pieszo.</summary>
    public void Krok(float dt)
    {
        if (klatka.Trwa)
        {
            cc.enabled = false; Zamach = 0; zamach = Rodzaj.Brak; poziom = Vector3.zero; pion = 0; Podpowiedz = ""; klatka.Krok(dt); if (!klatka.Trwa) { cc.enabled = true; czasSkoku = 0; poprzSkok = poprzAkcja = poprzKamien = true; } Zapisz(dt); return;
        }
        if (kanaly.Trwa)
        {
            cc.enabled = false; Zamach = 0; zamach = Rodzaj.Brak; poziom = Vector3.zero; pion = 0; Podpowiedz = ""; rower.chod.trzyma = false; kanaly.Krok(dt, ref rower.chod);
            if (!kanaly.Trwa) { cc.enabled = true; czasSkoku = 0; poprzSkok = poprzAkcja = poprzKamien = true; rower.chod.akcja = Akcja.Brak; } return;
        }
        if (Auto) { Prowadzi(); return; }
        if (ogrodek.Hustany)
        {
            cc.enabled = false; poziom = Vector3.zero; pion = 0; ogrodek.Hustaj(transform, we, we.uzyj || we.skok && !poprzSkok, out var lec); poprzSkok = we.skok; Podpowiedz = "W / S: rozbujaj się   Spacja: zeskocz"; Zapisz(dt);
            if (lec is Vector3 l) { cc.enabled = true; pion = l.y; l.y = 0; poziom = l; czasSkoku = .1f; } return;
        }
        if (wspina) { Wspinaj(dt); Zapisz(dt); return; }
        if (drzewo != null) { NaPniu(dt); return; }
        if (we.kucnij || Kuca && (we.bieg || we.skok && !poprzSkok)) { if (!Kuca) Kucaj(true); else if (MoznaWstac) Kucaj(false); }
        if (we.kier.sqrMagnitude > .01f)
        {
            // Idzie tam, gdzie pokazuje klawisz względem kamery, i sam się tam obraca
            var kam = Camera.main.transform.eulerAngles.y; float cel = kam + Mathf.Atan2(we.kier.x, we.kier.y) * Mathf.Rad2Deg, zostalo = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, cel));
            transform.rotation = Quaternion.Euler(0, Mathf.MoveTowardsAngle(transform.eulerAngles.y, cel, (we.bieg ? 480 : 620) * dt), 0); we.ruch = Mathf.Min(1, we.kier.magnitude) * (zostalo > 100 ? .25f : 1);
        }
        else transform.Rotate(0, we.obrot * (we.bieg ? 125 : 160) * dt, 0);
        // Sprint męczy; zmęczony gracz biegnie wolniej, dopóki nie odsapnie
        bool sprint = we.bieg && we.ruch > .3f && !Zmeczony && Zamach <= 0 && !Kuca; Kondycja = Mathf.Clamp01(Kondycja + (sprint ? -dt / CzasSprintu : dt / CzasOddechu * (we.bieg ? .5f : 1))); if (Kondycja <= 0) Zmeczony = true; else if (Kondycja > .4f) Zmeczony = false;
        float v = we.ruch > 0 ? we.ruch * (sprint ? Sprint : we.bieg ? Bieg : Chod) : we.ruch * 1.7f; if (Zamach > 0) v = Mathf.Min(v, 2); if (Kuca) v = Mathf.Min(v, Skradanie);
        bool ziemia = cc.isGrounded || czasSkoku > 0 && czasSkoku < .08f && pion <= 0;
        poziom = Vector3.MoveTowards(poziom, transform.forward * v, (ziemia ? 16 : 4) * dt);
        if (cc.isGrounded) { pion = Mathf.Max(pion, -2); if (pion < 0) czasSkoku = 0; }
        bool skok = we.skok && !poprzSkok, plot = cc.isGrounded && !(Trzymana && Zamach > 0) && !Kanaly.Wewnatrz && SzukajPlotu(transform.position, transform.forward, out od, out nad, out za);
        // W biegu niski płot albo ławkę przeskakuje sam
        plot &= nad.y - transform.position.y > NiskiPlot || !sprint || poziom.magnitude < 4.5f || (skok = true);
        skok &= !Kuca; if (skok && plot) { ZacznijWspinanie(); poprzSkok = true; return; }
        if (skok && ziemia) { pion = poziom.magnitude > 4.5f ? 4.3f : 3.6f; czasSkoku = .1f; }
        if (!Kanaly.Wewnatrz) { float byl = pion; ogrodek.Dzialaj(cc, we, ref pion, ref poziom, dt); if (pion > byl + .5f) czasSkoku = .1f; }
        pion -= 9.81f * dt; czasSkoku += dt;
        cc.Move(new Vector3(poziom.x, pion, poziom.z) * dt);
        // Po zderzeniu ze ścianą nie zachowuj prędkości, bo nogi biegłyby w miejscu
        Vector3 r = cc.velocity; r.y = 0; if (dt > 0 && r.magnitude < poziom.magnitude * .6f) poziom = Vector3.Lerp(poziom, r, .5f);
        Kroki(dt); Akcje(dt); Podpowiedzi(plot); Prowadz(); Zapisz(dt);
        poprzSkok = we.skok; poprzAkcja = we.akcja; poprzKamien = we.kamien; poprzPetarda = we.petarda;
        if (transform.position.y < Otoczenie.Dane.Teren(transform.position.x, transform.position.z) - 15) Wsiadz();
    }

    /// <summary>Odgłos stóp zależny od tego, po czym gracz idzie.</summary>
    void Kroki(float dt)
    {
        float v = poziom.magnitude; if (!cc.isGrounded || v < .8f) { krokStop = .2f; return; }
        if ((krokStop -= dt) > 0) return; krokStop = Mathf.Lerp(.52f, .27f, v / Sprint); Vector3 p = transform.position; bool trawa = !Kanaly.Wewnatrz && Otoczenie.Dane.Trawa(p.x, p.z);
        Dzwiek.Graj(Kanaly.Wewnatrz ? "krok_kanal" : trawa ? "krok_trawa" : "krok", p, Mathf.Lerp(.16f, .42f, v / Sprint) * (Kuca ? .3f : 1), Random.Range(.88f, 1.12f));
    }

    /// <summary>Stan do animacji i do wysłania innym graczom.</summary>
    void Zapisz(float dt)
    {
        czasAkcji -= dt; ref var c = ref rower.chod;
        c.predkosc = Vector3.Dot(poziom, transform.forward); c.wLocie = !wspina && czasSkoku > .16f; c.postep = Zamach; c.kuca = Kuca;
        if (drzewo != null) { c.akcja = Akcja.Wspinanie; c.postep = .02f + Mathf.Repeat(naWys * .3f + naKat * .004f, .2417f); c.predkosc = 0; c.wLocie = false; }        // pełny ruch rąk i nóg co .2417
        else if (wspina) { c.akcja = Akcja.Wspinanie; c.postep = postep; c.predkosc = 0; }
        else if (czasAkcji > 0) c.postep = 1 - czasAkcji / .4f;
        else c.akcja = Zamach > 0 ? zamach == Rodzaj.Pilka && !Trzymana ? Akcja.ZamachNoga : Akcja.Zamach : Akcja.Brak;
        c.trzyma = Trzymana; if (Trzymana) c.pilka = Trzymana.transform.position;
    }

    // ------------------------------------------------------------ piłki i kamienie

    Vector3 Reka => transform.position + transform.up * 1.62f + transform.forward * .18f + transform.right * .12f;

    float DoPojazdu => (rower.transform.position - transform.position).magnitude;
    /// <summary>Piłka w zasięgu rąk, o ile pojazd nie stoi bliżej.</summary>
    Pilka PilkaObok { get { var p = boiska.Najblizsza(transform.position + Vector3.up * .3f, ZasiegPilki); return p && (p.transform.position - transform.position).magnitude < DoPojazdu ? p : null; } }

    void Akcje(float dt)
    {
        if (we.uzyj)
        {
            if (!Trzymana && gra.sluzba.Uzyj(transform.position)) return;
            var p = PilkaObok; float doPojazdu = DoPojazdu;
            if (Trzymana) PuscPilke(poziom + transform.forward * .5f);
            else if (klatka.Uzyj(transform.position)) { Kucaj(false); return; }
            else if (Klatka.Gdzie != Klatka.Strefa.Dwor) return;
            else if (p) { p.Chwyc(); Trzymana = p; kozlowanie = 0; }
            else if (kanaly.Obok(transform.position) is var w && w >= 0) { kanaly.Uzyj(w); return; }
            else if (odkrycia.Otworz(transform.position) || bazy.Wez(transform.position)) return;
            else if (Kanaly.Wewnatrz || ogrodek.Wejdz(transform.position)) return;
            else if (doPojazdu > 1.2f && WejdzNaDrzewo()) return;
            else if (doPojazdu < ZasiegPojazdu) { Wsiadz(); return; }
            else if (parking.Obok(transform.position) is var a && a >= 0) { WsiadzDoAuta(a); return; }
        }
        if (zamach == Rodzaj.Brak && (we.kamien && !poprzKamien || we.petarda && !poprzPetarda) && !Kanaly.Wewnatrz && Otoczenie.Dane.Cisza(transform.position)) gra.Komunikat("To cmentarz. Zachowaj ciszę");
        else if (zamach == Rodzaj.Brak) { if (we.akcja && !poprzAkcja) zamach = Rodzaj.Pilka; else if (we.kamien && !poprzKamien && !Trzymana) zamach = Rodzaj.Kamien; else if (we.petarda && !poprzPetarda && !Trzymana && petardy.WezDoReki(Reka)) zamach = Rodzaj.Petarda; }
        if (zamach == Rodzaj.Petarda) petardy.Trzymaj(Reka + transform.up * .05f, transform.rotation);
        bool trzyma = zamach == Rodzaj.Pilka && we.akcja || zamach == Rodzaj.Kamien && we.kamien || zamach == Rodzaj.Petarda && we.petarda && !petardy.CzasRzucac;
        Idealnie = -1; var kosz = Trzymana && Trzymana.doKosza ? boiska.NaWprost(transform.position, transform.forward) : null; Vector3 rzut = Vector3.zero;
        if (kosz != null)
        {
            float odl = Vector3.ProjectOnPlane(kosz.srodek - Reka, Vector3.up).magnitude; Idealnie = Mathf.Clamp(.34f + odl * .05f, .34f, .92f); rzut = Boiska.RzutDo(Reka, kosz.srodek, Mathf.Lerp(73, 57, odl / 9));
        }
        if (trzyma) { Zamach = Mathf.Min(1, Zamach + dt / .95f); return; }
        if (zamach == Rodzaj.Brak || Zamach <= 0) { zamach = Rodzaj.Brak; Zamach = 0; return; }
        float s = Zamach; Rodzaj co = zamach; Zamach = 0; zamach = Rodzaj.Brak;
        if (co == Rodzaj.Petarda) { Wykonaj(Akcja.Rzut); petardy.Rzuc(Skos(Mathf.Lerp(3, 15, s), Mathf.Lerp(20, 36, s)) + poziom); Dzwiek.Graj("swist", transform.position, .2f); return; }
        if (co == Rodzaj.Kamien) { Wykonaj(Akcja.Rzut); kamienie.Rzuc(Reka, Skos(Mathf.Lerp(7, 21, s), Mathf.Lerp(12, 28, s)) + poziom, true); Dzwiek.Graj("swist", transform.position, .25f + s * .3f); return; }
        if (Trzymana)
        {
            Wykonaj(Akcja.Rzut); Trzymana.transform.position = Trzymana.Cialo.position = Reka;
            // Do kosza: im bliżej znacznika na pasku, tym celniej
            float blad = s - Idealnie; PuscPilke(kosz != null ? rzut * (1 + (Mathf.Abs(blad) < .07f ? 0 : blad * .45f)) : Skos(Mathf.Lerp(4, 14, s), 38) + poziom); return;
        }
        Wykonaj(Akcja.Kop); var q = boiska.Najblizsza(transform.position + transform.forward * .45f + Vector3.up * .15f, ZasiegPilki);
        if (q) q.Kopnij(Skos(Mathf.Lerp(6, 21, s), Mathf.Lerp(4, 24, s)) + poziom * .4f);
    }

    void Wykonaj(Akcja a) { rower.chod.akcja = a; czasAkcji = .4f; }
    Vector3 Skos(float v, float stopnie) => Quaternion.AngleAxis(-stopnie, transform.right) * transform.forward * v;

    /// <summary>Piłka w rękach albo kozłowana; nożna toczy się przed stopami.</summary>
    void Prowadz()
    {
        if (Trzymana)
        {
            bool idzie = Trzymana.doKosza && Mathf.Abs(rower.chod.predkosc) > .6f && Zamach <= 0; Vector3 cel; Vector3 p = transform.position;
            float poprz = kozlowanie; kozlowanie = idzie ? kozlowanie + Time.deltaTime * 1.9f : 0;
            if (Zamach > 0) cel = p + transform.up * (1.35f + .25f * Mathf.Min(1, Zamach * 3)) + transform.forward * .2f;
            else if (idzie)
            {
                float f = Mathf.Repeat(kozlowanie, 1), w = Mathf.Abs(2 * f - 1); cel = p + transform.right * .30f + transform.forward * .34f + Vector3.up * Mathf.Lerp(Trzymana.Promien, .82f, 1 - (1 - w) * (1 - w));
                if (Mathf.Repeat(poprz, 1) < .5f && f >= .5f) Dzwiek.Graj("odbicie", cel, .35f, .85f);
            }
            else cel = p + transform.up * .98f + transform.forward * .30f;
            Trzymana.transform.position = Trzymana.Cialo.position = cel; return;
        }
        foreach (var q in boiska.Pilki)
        {
            Vector3 d = q.transform.position - transform.position; float wys = d.y; d.y = 0; if (q.Trzymana || wys > .6f || wys < -.3f || d.magnitude > .5f || Zamach > 0) continue;
            Vector3 v = q.Cialo.linearVelocity; float ja = poziom.magnitude;
            if (ja > .5f && Vector3.Dot(d, poziom) > -.05f) { if (Vector3.Dot(v, poziom.normalized) < ja + .4f) { q.Dotknij(); q.Cialo.linearVelocity = transform.forward * (ja * 1.25f + .7f) + Vector3.up * Mathf.Min(0, v.y); } }
            else if (ja <= .5f && Vector3.Dot(v, d) < 0) { q.Dotknij(); q.Cialo.linearVelocity = v * .25f; }     // przyjęcie piłki
        }
    }

    void Podpowiedzi(bool plot)
    {
        var p = PilkaObok;
        string sluzba = gra.sluzba.Podpowiedz(transform.position); Podpowiedz = sluzba != "" ? sluzba : Trzymana ? Idealnie > 0 ? "Przytrzymaj F i puść na znaczniku: rzut do kosza" : "F: rzut   E: odłóż piłkę"
            : zamach == Rodzaj.Petarda ? "Lont się pali! Puść Z, żeby rzucić"
            : klatka.Podpowiedz(transform.position) is var kl && (kl != "" || Klatka.Gdzie != Klatka.Strefa.Dwor) ? kl
            : plot ? "Spacja: przejdź przez siatkę"
            : p ? "F: kopnij   E: weź piłkę" : kanaly.Obok(transform.position) >= 0 ? Kanaly.Wewnatrz ? "E: wyjdź po drabince" : "E: otwórz studzienkę i zejdź"
            : odkrycia.Podpowiedz(transform.position) is var sk && sk != "" ? sk : bazy.Podpowiedz(transform.position) is var z && z != "" ? z : Kanaly.Wewnatrz ? "" : ogrodek.Podpowiedz(transform.position) is var h && h != "" ? h : DoPojazdu > 1.2f && las.Obok(transform.position, ZasiegDrzewa) != null ? "E: wejdź na drzewo" : DoPojazdu < ZasiegPojazdu ? "E: wsiądź" : parking.Obok(transform.position) is var a && a >= 0 ? parking.NaMinuty(a) ? "E: wypożycz auto na minuty" : "E: wsiądź do cudzego auta (to kradzież!)" : krzaki.Schowany ? "Siedzisz w krzakach. Nie ruszaj się" : "";
    }

    // ------------------------------------------------------------ kucanie i drzewa

    bool MoznaWstac => !Physics.CheckCapsule(transform.position + Vector3.up * .8f, transform.position + Vector3.up * (Wzrost - Promien + .03f), Promien - .03f, Teren, QueryTriggerInteraction.Ignore);
    void Kucaj(bool tak) { if (Kuca == tak) return; Kuca = tak; float h = tak ? WzrostKucania : Wzrost; cc.height = h; cc.center = new Vector3(0, h / 2 + .02f, 0); rower.chod.kuca = tak; }

    const float ZasiegDrzewa = .75f, OdPnia = .27f, PredkoscWspinania = 1.5f;
    Vector3 MiejsceNaPniu(float wys, float kat) => drzewo.p + Vector3.up * wys + Quaternion.Euler(0, kat, 0) * Vector3.forward * (drzewo.Promien(wys + .7f) + OdPnia);
    /// <summary>Balkon albo ściana przy drzewie zatrzymuje wspinaczkę.</summary>
    static bool Wolne(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * .35f, p + Vector3.up * 1.35f, .17f, Teren, QueryTriggerInteraction.Ignore);

    bool WejdzNaDrzewo()
    {
        if (Trzymana || (drzewo = las.Obok(transform.position, ZasiegDrzewa)) == null) return false; Vector3 d = transform.position - drzewo.p; naKat = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; naWys = .25f;
        if (!Wolne(MiejsceNaPniu(naWys, naKat))) { drzewo = null; return false; }
        Kucaj(false); cc.enabled = false; poziom = Vector3.zero; pion = 0; Zamach = 0; zamach = Rodzaj.Brak; krokPlotu = naWys; poprzSkok = true; Dzwiek.Graj("szelest", transform.position, .4f, .8f); return true;
    }

    /// <summary>Gracz wisi na pniu: W i S w górę i w dół, A i D dookoła, spacja zeskakuje.</summary>
    void NaPniu(float dt)
    {
        float gora = we.kier.sqrMagnitude > .01f ? we.kier.y : we.ruch, bok = we.kier.sqrMagnitude > .01f ? we.kier.x : we.obrot; bool skacze = we.skok && !poprzSkok || we.uzyj; poprzSkok = we.skok;
        float w = Mathf.Min(drzewo.szczyt, naWys + gora * PredkoscWspinania * dt), k = naKat - bok * 75 * dt; if (Wolne(MiejsceNaPniu(w, naKat))) naWys = w; if (Wolne(MiejsceNaPniu(naWys, k))) naKat = k;
        Vector3 od = Quaternion.Euler(0, naKat, 0) * Vector3.forward; transform.SetPositionAndRotation(Vector3.Lerp(transform.position, MiejsceNaPniu(Mathf.Max(0, naWys), naKat), 1 - Mathf.Exp(-16 * dt)), Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-od), 1 - Mathf.Exp(-12 * dt)));
        if (Mathf.Abs(naWys - krokPlotu) > .55f) { krokPlotu = naWys; Dzwiek.Graj("szelest", transform.position, naWys > 2 ? .35f : .18f, Random.Range(.7f, .95f)); }
        Podpowiedz = "W / S: w górę i w dół   A / D: dookoła pnia   Spacja: zeskocz";
        if (skacze || naWys <= 0)
        {
            transform.rotation = Quaternion.LookRotation(skacze ? od : -od); transform.position += od * .12f + Vector3.up * .05f; drzewo = null; cc.enabled = true; poziom = skacze ? od * 2.6f : Vector3.zero; pion = skacze ? 2.2f : 0; czasSkoku = skacze ? .1f : 0; poprzAkcja = poprzKamien = true;
        }
        Zapisz(dt);
    }

    // ------------------------------------------------------------ ogrodzenia

    /// <summary>Szuka przed graczem cienkiej przeszkody, za którą da się bezpiecznie zeskoczyć.</summary>
    public static bool SzukajPlotu(Vector3 p, Vector3 przod, out Vector3 od, out Vector3 nad, out Vector3 za)
    {
        od = nad = za = p;
        if (!Physics.Raycast(p + Vector3.up * .4f, przod, out var h, .85f, Teren, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.normal.y) > .3f) return false;
        Vector3 w = -Vector3.ProjectOnPlane(h.normal, Vector3.up).normalized; if (Vector3.Dot(w, przod) < .5f) return false;
        Vector3 s = h.point + w * .05f; s.y = p.y + MaxPlot + .3f;
        // Nad płotem jest pusto; nad niskim wystającym kawałkiem ściany stoi dalej ściana
        if (Physics.SphereCast(new Vector3(p.x, s.y, p.z), .12f, w, out _, h.distance + .7f, Teren, QueryTriggerInteraction.Ignore)) return false;
        if (!Physics.Raycast(s, Vector3.down, out var g, MaxPlot + .3f, Teren, QueryTriggerInteraction.Ignore)) return false;
        float wys = g.point.y - p.y; if (wys < .45f || wys > MaxPlot) return false;
        Vector3 t = h.point + w * .8f; t.y = g.point.y + .5f;
        if (!Physics.Raycast(t, Vector3.down, out var d, 5, Teren, QueryTriggerInteraction.Ignore) || d.point.y > g.point.y - .35f || d.normal.y < .6f) return false;
        if (Physics.CheckCapsule(d.point + Vector3.up * (Promien + .12f), d.point + Vector3.up * (Wzrost - Promien), Promien, Teren, QueryTriggerInteraction.Ignore)) return false;
        od = h.point - w * .32f; od.y = p.y; nad = h.point + w * .05f; nad.y = g.point.y; za = d.point; return true;
    }

    void ZacznijWspinanie()
    {
        wspina = true; postep = 0; bool susem = nad.y - transform.position.y < NiskiPlot && poziom.magnitude > 4; pedPoPlocie = susem ? poziom.magnitude * .8f : 0; czasWspinania = susem ? .5f : .75f + .35f * (nad.y - transform.position.y); cc.enabled = false; poziom = Vector3.zero; pion = 0;
        Vector3 w = za - od; w.y = 0; transform.rotation = Quaternion.LookRotation(w); krokPlotu = 0;
    }

    /// <summary>Miejsce stóp podczas przechodzenia: w górę, na szczyt i zeskok.</summary>
    public static Vector3 NaPlocie(Vector3 od, Vector3 nad, Vector3 za, float postep)
    {
        Vector3 b = new Vector3(od.x, nad.y - .55f, od.z), c = nad + Vector3.up * .04f;
        if (postep < .5f) return Vector3.Lerp(od, b, Mathf.SmoothStep(0, 1, postep / .5f));
        if (postep < .7f) return Vector3.Lerp(b, c, Mathf.SmoothStep(0, 1, (postep - .5f) / .2f));
        float u = (postep - .7f) / .3f; Vector3 p = Vector3.Lerp(c, za, u); p.y = Mathf.Lerp(c.y, za.y, u * u) + .12f * Mathf.Sin(u * Mathf.PI); return p;
    }

    void Wspinaj(float dt)
    {
        postep = Mathf.Min(1, postep + dt / czasWspinania); Vector3 p = NaPlocie(od, nad, za, postep);
        transform.position = p; if (Trzymana) Trzymana.transform.position = Trzymana.Cialo.position = p + transform.up * 1.0f + transform.forward * .3f;
        if (postep * czasWspinania > krokPlotu && postep < .7f) { krokPlotu += .28f; Dzwiek.Graj("plot", p, .5f, Random.Range(.9f, 1.1f)); }
        if (postep < 1) return;
        wspina = false; transform.position = za + Vector3.up * .03f; cc.enabled = true; poziom = transform.forward * pedPoPlocie; czasSkoku = 0; poprzSkok = poprzAkcja = poprzKamien = true;
    }
}
