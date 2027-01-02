using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Gracze sterowani przez komputer: jeżdżą po osiedlu, robią triki, kopią piłkę i uciekają.
/// Wyglądają jak gracze z sieci (Zdalny), tylko stany podaje im ten skrypt. Każdy prawdziwy gracz w pokoju zajmuje miejsce jednego bota.
/// </summary>
public class Boty : MonoBehaviour
{
    public const int Najwiecej = 4;
    public Rower rower; public Pieszy pieszy; public Siec siec; public Boiska boiska; public Policja policja; public Petardy petardy; public Przechodnie przechodnie; public Gra gra; public TextAsset json;
    static readonly (string nick, int postac, Typ typ)[] Osoby = { ("Kuba", 0, Typ.Rower), ("Zuzia", 1, Typ.Hulajnoga), ("Olek", 0, Typ.Deskorolka), ("Maja", 1, Typ.Elektryczna) };

    readonly List<Bot> boty = new List<Bot>(); Vector2[] wezly; List<int>[] sasiedzi; int[] skadWezel; int wybuchow; float[] odZdarzenia = new float[2];
    public bool Wlaczone { get; private set; }
    /// <summary>Boty, które są teraz na mapie.</summary>
    public IEnumerable<Zdalny> Widoczne => boty.Where(b => b.Jest).Select(b => b.z);
    public IReadOnlyList<Bot> Lista => boty; public int Ile => boty.Count(b => b.Jest);
    public Vector2[] Wezly => wezly; public List<int>[] Sasiedzi => sasiedzi;
    public Vector3 Gracz => rower.Pieszo ? pieszy.transform.position : rower.transform.position;
    public Vector3 PredkoscGracza => rower.Pieszo ? pieszy.Predkosc : rower.PredkoscLiniowa;
    /// <summary>Gracza nie ma na ulicy: jest w kanale albo w bloku.</summary>
    public bool GraczSchowany => Kanaly.Wewnatrz || Klatka.Gdzie != Klatka.Strefa.Dwor;

    IEnumerator Start()
    {
        var d = DaneZycia.Wczytaj(json).biegowe; wezly = new Vector2[d.w.Length / 2]; sasiedzi = new List<int>[wezly.Length]; skadWezel = new int[wezly.Length];
        for (int i = 0; i < wezly.Length; i++) { wezly[i] = new Vector2(d.w[2 * i], d.w[2 * i + 1]); sasiedzi[i] = new List<int>(3); }
        // W testach innych części gry boty tylko by przeszkadzały
        Wlaczone = Test.Uruchomiony ? Test.Opcja("-boty", "0") != "0" : PlayerPrefs.GetInt("boty", 1) == 1;

        // Mapa nie zna wszystkich płotów, więc każdy odcinek jest raz sprawdzany w świecie gry, po trochu na klatkę
        yield return null; int zle = 0;
        for (int i = 0; i < d.k.Length; i += 2)
        {
            int a = d.k[i], c = d.k[i + 1]; if (!Bot.Zajete(NaZiemi(a)) && !Bot.Zajete(NaZiemi(c)) && Bot.Przejscie(NaZiemi(a), NaZiemi(c)) && Bot.Przejscie(NaZiemi(c), NaZiemi(a))) { sasiedzi[a].Add(c); sasiedzi[c].Add(a); } else zle++;
            if (i % 400 == 398) yield return null;
        }
        int odciete = ZostawNajwieksza(); Gotowe = true; if (Test.Uruchomiony) Debug.Log($"[BOTY] odcinki {d.k.Length / 2}, zagrodzone {zle}, odcięte węzły {odciete}, po {Time.timeSinceLevelLoad:0.0} s");
    }

    public bool Gotowe { get; private set; }

    readonly List<Bot> zWezwan = new List<Bot>();
    /// <summary>Ludzie z wezwań policyjnych: poszukiwani i zaginieni.</summary>
    public IEnumerable<Zdalny> ZWezwan => zWezwan.Select(b => b.z);
    public Bot Dodaj(int postac, Typ typ, Color bluza, int wezel, bool czeka)
    {
        var z = Instantiate(siec.wzor); z.name = "Z_wezwania"; z.boiska = boiska; z.samochody = pieszy.samochody; z.typ = typ; z.gameObject.SetActive(true); z.UstawKolor(bluza); z.BezKasku(); var b = new Bot(this, z, typ, postac, 0); b.ZWezwania(wezel, czeka); zWezwan.Add(b); return b;
    }
    public void Usun(Bot b) { zWezwan.Remove(b); b.z.Usun(); }

    Vector3 NaZiemi(int i) => DaneZycia.NaZiemi(new Vector3(wezly[i].x, 0, wezly[i].y));

    /// <summary>Usuwa kawałki sieci odcięte od reszty, żeby z każdego miejsca dało się dojechać wszędzie.</summary>
    int ZostawNajwieksza()
    {
        var wyspa = new int[wezly.Length]; var ile = new List<int> { 0 }; var stos = new Stack<int>();
        for (int i = 0; i < wezly.Length; i++)
        {
            if (wyspa[i] != 0) continue; int nr = ile.Count; ile.Add(0); stos.Push(i); wyspa[i] = nr;
            while (stos.Count > 0) { int w = stos.Pop(); ile[nr]++; foreach (int s in sasiedzi[w]) if (wyspa[s] == 0) { wyspa[s] = nr; stos.Push(s); } }
        }
        int naj = ile.IndexOf(ile.Max()); for (int i = 0; i < wezly.Length; i++) if (wyspa[i] != naj) sasiedzi[i].Clear(); return wezly.Length - ile[naj];
    }

    public void Przelacz() { Wlaczone = !Wlaczone; PlayerPrefs.SetInt("boty", Wlaczone ? 1 : 0); PlayerPrefs.Save(); }

    void Update()
    {
        if (!Gotowe || gra.jakosc.Rozgrzewka) return;
        int ma = Wlaczone ? Mathf.Max(0, Najwiecej - siec.Ilu) : 0;
        while (boty.Count > ma) { boty[boty.Count - 1].z.Usun(); boty.RemoveAt(boty.Count - 1); }
        if (boty.Count < ma) boty.Add(Nowy(boty.Count));        // najwyżej jeden na klatkę
        if (petardy.Wybuchy != wybuchow) { wybuchow = petardy.Wybuchy; foreach (var b in boty) if ((b.P - Gracz).magnitude < 28) b.Uciekaj(Gracz, 9, "Petarda! Wiejemy!"); }
        foreach (var b in boty) b.Krok(); foreach (var b in zWezwan) b.Krok();
    }

    Bot Nowy(int i)
    {
        var o = Osoby[i]; var z = Instantiate(siec.wzor); z.name = "Bot_" + o.nick; z.Nick = o.nick; z.boiska = boiska; z.samochody = pieszy.samochody; z.typ = o.typ; z.gameObject.SetActive(true); z.UstawKolor("bot" + o.nick);
        return new Bot(this, z, o.typ, o.postac, i);
    }

    // ------------------------------------------------------------ mapa chodników

    /// <summary>Losowy węzeł w pierścieniu wokół punktu albo -1.</summary>
    public int Losowy(Vector3 p, float od, float doo, System.Func<Vector3, bool> pasuje = null)
    {
        var g = new Vector2(p.x, p.z);
        for (int proba = 0; proba < 400; proba++)
        {
            int i = Random.Range(0, wezly.Length); float d = (wezly[i] - g).magnitude;
            if (d > od && d < doo && sasiedzi[i].Count > 0 && (pasuje == null || pasuje(new Vector3(wezly[i].x, 0, wezly[i].y)))) return i;
        }
        return -1;
    }

    public int Najblizszy(Vector3 p) { var g = new Vector2(p.x, p.z); int n = 0; float d = float.MaxValue; for (int i = 0; i < wezly.Length; i++) { float e = (wezly[i] - g).sqrMagnitude; if (e < d && sasiedzi[i].Count > 0) { d = e; n = i; } } return n; }

    /// <summary>Najbliższy węzeł, do którego nie trzeba przechodzić przez płot ani ścianę.</summary>
    public int Najblizszy(Vector3 p, bool dostepny)
    {
        if (dostepny) { var g = new Vector2(p.x, p.z); foreach (int i in Enumerable.Range(0, wezly.Length).Where(i => sasiedzi[i].Count > 0 && (wezly[i] - g).sqrMagnitude < 625).OrderBy(i => (wezly[i] - g).sqrMagnitude).Take(12)) if (Bot.Przejscie(p, NaZiemi(i))) return i; }
        return Najblizszy(p);
    }

    /// <summary>Odcinek, na którym bot utknął, nie jest już używany.</summary>
    public void Zamknij(int a, int c) { if (sasiedzi[a].Count < 2 || sasiedzi[c].Count < 2) return; sasiedzi[a].Remove(c); sasiedzi[c].Remove(a); }

    readonly Queue<int> kolejka = new Queue<int>();
    /// <summary>Droga po chodnikach między węzłami; pusta, gdy nie ma połączenia.</summary>
    public bool Droga(int skad, int dokad, List<int> wynik)
    {
        wynik.Clear(); System.Array.Fill(skadWezel, -1); kolejka.Clear(); kolejka.Enqueue(dokad); skadWezel[dokad] = dokad;
        while (kolejka.Count > 0 && skadWezel[skad] < 0) { int w = kolejka.Dequeue(); foreach (int s in sasiedzi[w]) if (skadWezel[s] < 0) { skadWezel[s] = w; kolejka.Enqueue(s); } }
        if (skadWezel[skad] < 0) return false; for (int w = skad; w != dokad; w = skadWezel[w]) wynik.Add(w); wynik.Add(dokad); return true;
    }

    /// <summary>Miejsce jest przed kamerą, więc nikt nie może się tam nagle pojawić.</summary>
    public bool NaWidoku(Vector3 p) { var e = Camera.main.WorldToViewportPoint(p + Vector3.up); return e.z > 0 && e.x > -.1f && e.x < 1.1f; }

    /// <summary>Czy gracza goni policja blisko tego miejsca.</summary>
    public bool PolicjaObok(Vector3 p) => policja.Teraz == Policja.Stan.Poscig && (policja.policjanciGdzie - p).sqrMagnitude < 26 * 26;
}

/// <summary>Jeden bot. Dziesięć razy na sekundę liczy, dokąd jechać, a płynny obraz robi z tego Zdalny.</summary>
public class Bot
{
    public enum Zajecie { Jedzie, Stoi, Ucieka, DoPilki, Gra, Wraca, Lezy, Czeka }
    const float Rytm = .1f, Grawitacja = 9.81f, Promien = .32f;

    readonly Boty b; public readonly Zdalny z; readonly Typ typ; readonly int postac; readonly List<int> droga = new List<int>();
    public Zajecie Co { get; private set; } = Zajecie.Jedzie; public Vector3 P => p; public float V => v;
    public bool Jest => jest; public int Skokow { get; private set; } public int Trikow { get; private set; } public int Kopniec { get; private set; } public int Ucieczek { get; private set; } public int Utkniec { get; private set; } public int Przeniesien { get; private set; }
    Vector3 p, skadUcieka; float kat, v, vy, obrot, zegar, doKonca, doSkoku, lot, czasLotu, korba, utknal, bezBoku, niePowtarzaj, chod, kop = -1, omija; int krok, trik, zRzedu; Vector3 ostatnioTu, gdzieUtknal; ushort numer; bool jest, pieszo, kopnal; Vector3 normalna = Vector3.up, rowerP; float rowerKat; Pilka pilka;

    float Predkosc => Pojazd.Wszystkie[(int)typ].vMax * .68f;
    float Ucieczka => Pojazd.Wszystkie[(int)typ].vSprint * .82f * (zmeczenie > 35 ? .7f : 1);
    bool zWezwania, zakuty; float zmeczenie; public int Postac => postac;

    public Bot(Boty boty, Zdalny zdalny, Typ t, int kto, int nr) { b = boty; z = zdalny; typ = t; postac = kto; zegar = nr * Rytm / 4; doSkoku = 3 + nr * 2; }

    public void Krok()
    {
        if (jest) Potracenie(); zegar += Time.unscaledDeltaTime; if (zegar < Rytm) return; int ile = Mathf.Min(5, (int)(zegar / Rytm)); zegar -= ile * Rytm; if (zegar > Rytm) zegar = 0; float dt = ile * Rytm;
        if (!jest || !zWezwania && (p - b.Gracz).magnitude > 130 && !b.NaWidoku(p)) { if (!Postaw() && !jest) return; }
        Reaguj(dt);
        switch (Co)
        {
            case Zajecie.Lezy: if ((doKonca -= dt) <= 0) { Co = Zajecie.Jedzie; z.Powiedz(Jeden("Ej!", "Ała, moje kolano!", "Uważaj, jak jedziesz!")); if (Random.value < .5f) Uciekaj(b.Gracz, 7, null); } break;
            case Zajecie.Czeka: break;
            case Zajecie.Stoi: v = Mathf.MoveTowards(v, 0, 6 * dt); if ((doKonca -= dt) <= 0) NowyCel(); Jedz(dt); break;
            case Zajecie.DoPilki: case Zajecie.Gra: case Zajecie.Wraca: Pieszo(dt); break;
            default: Prowadz(dt); break;
        }
        Nadaj(ile);
    }

    // ------------------------------------------------------------ decyzje

    bool Postaw()
    {
        int w = b.Losowy(b.Gracz, jest ? 45 : 14, 85, q => !b.NaWidoku(DaneZycia.NaZiemi(q))); if (w < 0) return false;
        p = DaneZycia.NaZiemi(new Vector3(b.Wezly[w].x, 0, b.Wezly[w].y)); if (jest) Przeniesien++; jest = true; pieszo = false; pilka = null; v = vy = lot = 0; kat = Random.Range(0, 360f); Co = Zajecie.Jedzie; NowyCel(w); if (droga.Count > 1) kat = Kurs(Punkt(1)); return true;
    }

    /// <summary>Osoba z wezwania: uciekinier jeździ po okolicy i ucieka przed policją, zaginiony czeka w miejscu.</summary>
    public void ZWezwania(int w, bool czeka)
    {
        zWezwania = jest = true; p = DaneZycia.NaZiemi(new Vector3(b.Wezly[w].x, 0, b.Wezly[w].y)); kat = Random.Range(0, 360f); if (czeka) Stan(); else { NowyCel(w); if (droga.Count > 1) kat = Kurs(Punkt(1)); } Nadaj(1);
    }
    void Stan() { pilka = null; droga.Clear(); v = chod = obrot = lot = vy = 0; trik = 0; if (!pieszo) { rowerP = p; rowerKat = kat; p += Quaternion.Euler(0, kat, 0) * Vector3.left * .6f; } pieszo = true; Co = Zajecie.Czeka; }
    public void Poddaj(string co) { Stan(); z.Powiedz(co); }
    public void Zakuj() { zakuty = true; z.Powiedz("No dobra, moja wina"); }

    void NowyCel(int skad = -1)
    {
        Co = Zajecie.Jedzie; if (skad < 0) skad = b.Najblizszy(p, true); krok = 0; pilka = null;
        // Raz na jakiś czas piłka, poza tym jazda po okolicy, często w stronę gracza
        if (!zWezwania && Random.value < .3f && SzukajPilki(skad)) return;
        for (int i = 0; i < 4; i++) { int d = zWezwania ? b.Losowy(p, 25, 80) : Random.value < .6f ? b.Losowy(b.Gracz, 5, 28) : b.Losowy(b.Gracz, 20, 75); if (d >= 0 && d != skad && b.Droga(skad, d, droga)) { PominCofanie(); return; } }
        droga.Clear(); Co = Zajecie.Stoi; doKonca = 2;
    }

    /// <summary>Najbliższy węzeł bywa za plecami; wtedy od razu do następnego.</summary>
    void PominCofanie() { if (droga.Count > 1 && Vector3.Dot(Punkt(0) - p, Punkt(1) - p) < 0 && Przejscie(p, Punkt(1))) krok = 1; }

    /// <summary>Od razu do piłki, bez losowania. Używa tego test.</summary>
    public bool NaBoisko() { if (!jest || !SzukajPilki(b.Najblizszy(p, true))) return false; Co = Zajecie.Jedzie; krok = 0; PominCofanie(); return true; }

    bool SzukajPilki(int skad)
    {
        var q = b.boiska.Pilki.Where(x => !x.doKosza && !x.Trzymana && (x.transform.position - b.Gracz).sqrMagnitude < 90 * 90 && !b.Lista.Any(o => o != this && o.pilka == x && o.Co != Zajecie.DoPilki)).OrderBy(x => (x.transform.position - p).sqrMagnitude).Take(3);
        foreach (var x in q) if (DojsciePrzez(x, skad)) return true; return false;
    }

    bool DojsciePrzez(Pilka q, int skad)
    {
        // Zsiada tam, skąd do piłki nie trzeba przechodzić przez siatkę
        Vector3 c = q.transform.position; var g = new Vector2(c.x, c.z); int w = Enumerable.Range(0, b.Wezly.Length).Where(i => b.Sasiedzi[i].Count > 0 && (b.Wezly[i] - g).sqrMagnitude < 50 * 50).OrderBy(i => (b.Wezly[i] - g).sqrMagnitude).Take(30).Where(i => Przejscie(DaneZycia.NaZiemi(new Vector3(b.Wezly[i].x, 0, b.Wezly[i].y)), c)).DefaultIfEmpty(-1).First();
        if (w < 0 || !b.Droga(skad, w, droga)) return false; pilka = q; PominCofanie(); return true;
    }

    public static bool Przejscie(Vector3 a, Vector3 c) { return !Zderzenie(a, (c - a).normalized, (c - a).magnitude, Promien + .03f, DaneZycia.Podloze, out _); }

    /// <summary>W tym miejscu nie da się stanąć, bo jest w ścianie albo w płocie.</summary>
    public static bool Zajete(Vector3 a) => Physics.CheckCapsule(a + Vector3.up * .6f, a + Vector3.up * 1.35f, .25f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);

    /// <summary>Kapsuła wysokości człowieka, więc nie prześliźnie się między poprzeczkami płotu. Krawężniki zostają pod nią.</summary>
    static bool Zderzenie(Vector3 a, Vector3 d, float ile, float r, int maska, out RaycastHit h) => Physics.CapsuleCast(a + Vector3.up * (.3f + r), a + Vector3.up * (1.6f - r), r, d, out h, ile, maska, QueryTriggerInteraction.Ignore) && h.normal.y < .6f;

    public void Uciekaj(Vector3 skad, float ile, string krzyk)
    {
        if (Co == Zajecie.Czeka) return; if (Co == Zajecie.Lezy || Co == Zajecie.Ucieka) { doKonca = Mathf.Max(doKonca, ile); return; }
        if (krzyk != null && z.Dymek == "") z.Powiedz(krzyk); Ucieczek++; if (pieszo) { pieszo = false; p = rowerP; kat = rowerKat; }
        skadUcieka = skad; pilka = null; Co = Zajecie.Ucieka; doKonca = ile; krok = 0; Vector3 od = p - skad; od.y = 0; od = od.sqrMagnitude < .1f ? Quaternion.Euler(0, kat, 0) * Vector3.forward : od.normalized;
        int d = b.Losowy(p + od * 65, 0, 35); if (d < 0 || !b.Droga(b.Najblizszy(p, true), d, droga)) droga.Clear(); else PominCofanie();
    }

    void Reaguj(float dt)
    {
        niePowtarzaj -= dt; if (b.GraczSchowany || Co == Zajecie.Lezy || Co == Zajecie.Czeka) return; Vector3 d = b.Gracz - p; d.y = 0; Vector3 vg = b.PredkoscGracza; vg.y = 0; float odl = d.magnitude;
        if (zWezwania)
        {
            if (Co == Zajecie.Ucieka) { zmeczenie += dt; if (odl < 45) doKonca = Mathf.Max(doKonca, 4); }
            else { zmeczenie = Mathf.Max(0, zmeczenie - dt / 2); if (odl < 30 && !Physics.Linecast(p + Vector3.up * 1.4f, b.Gracz + Vector3.up * 1.4f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) Uciekaj(b.Gracz, 9, Jeden("O nie, policja!", "Nie złapiecie mnie!", "Spadam!")); }
            return;
        }
        if (b.gra.sluzba.Trwa) { if (Co != Zajecie.Ucieka && niePowtarzaj <= 0 && odl < 7 && vg.magnitude < 2) { niePowtarzaj = 60; z.Powiedz(Jeden("Dzień dobry!", "Ja nic nie zrobiłem!", "Kogo szukacie?")); } return; }
        if (b.PolicjaObok(p)) { Uciekaj(b.policja.policjanciGdzie, 10, Jeden("Policja! Spadamy!", "Wiejemy!", "To nie ja!")); return; }
        // Berek: gracz siedzi na ogonie, więc bot próbuje mu uciec
        if (Co == Zajecie.Jedzie && niePowtarzaj <= 0 && odl < 5 && vg.magnitude > 3 && Vector3.Dot(d, Przod) < 0 && Vector3.Dot(vg.normalized, Przod) > .6f) { niePowtarzaj = 45; if (Random.value < .6f) Uciekaj(b.Gracz, 12, Jeden("Nie złapiesz mnie!", "Goń mnie!", "Kto pierwszy?")); }
        else if (Co != Zajecie.Ucieka && niePowtarzaj <= 0 && odl < 7 && vg.magnitude < 2) { niePowtarzaj = 60; z.Powiedz(Jeden("Cześć!", "Siema!", "Jedziesz z nami?", "Hej!")); }
    }

    /// <summary>Rozpędzony gracz przewraca bota. Liczy się miejsce, w którym bota widać, a nie wyliczone naprzód.</summary>
    void Potracenie()
    {
        if (Co == Zajecie.Lezy || Co == Zajecie.Czeka || b.GraczSchowany || b.rower.Rozbity) return; Vector3 d = z.Miejsce - Vector3.up * 1.6f - b.Gracz, vg = b.PredkoscGracza; if (Mathf.Abs(d.y) > 1.3f) return; d.y = vg.y = 0;
        if (d.magnitude < (b.pieszy.Auto ? 1.7f : .95f) && vg.magnitude > 3.4f && Vector3.Dot(d, vg) > 0) Przewroc(vg);
    }

    void Przewroc(Vector3 vg) { if (pieszo) { pieszo = false; rowerP = p; } Co = Zajecie.Lezy; doKonca = 2.6f; v = Mathf.Min(4, vg.magnitude * .5f); lot = vy = 0; pilka = null; trik = 0; niePowtarzaj = 20; Dzwiek.Graj("odbicie", p, 1, .55f); }

    static string Jeden(params string[] t) => t[Random.Range(0, t.Length)];

    // ------------------------------------------------------------ jazda

    Vector3 Przod => Quaternion.Euler(0, kat, 0) * Vector3.forward;
    Vector3 Punkt(int i) { var w = b.Wezly[droga[i]]; return new Vector3(w.x, p.y, w.y); }
    float Kurs(Vector3 c) => Mathf.Atan2(c.x - p.x, c.z - p.z) * Mathf.Rad2Deg;

    void Prowadz(float dt)
    {
        bool ucieka = Co == Zajecie.Ucieka; if (ucieka && (doKonca -= dt) <= 0) { NowyCel(); return; }
        while (krok < droga.Count)
        {
            // Róg wolno ściąć tylko wtedy, gdy do następnego punktu nie stoi na drodze płot
            float doPunktu = Plasko(Punkt(krok) - p).magnitude; if (doPunktu > 1.1f + v * .22f || doPunktu > .5f && krok + 1 < droga.Count && !Przejscie(p, Punkt(krok + 1))) break; krok++;
        }
        if (krok >= droga.Count) { Dojechal(ucieka); Jedz(dt); return; }
        // Trzyma się prawej strony chodnika, więc boty i ludzie się mijają
        Vector3 c = Punkt(krok), os = krok > 0 ? Plasko(c - Punkt(krok - 1)).normalized : Plasko(c - p).normalized; if ((bezBoku -= dt) <= 0) c += Vector3.Cross(Vector3.up, os) * .35f;
        float chce = Kurs(c), najszybciej = ucieka ? Ucieczka : Predkosc; (float skret, float wolne) = Omin(chce); float r = Mathf.DeltaAngle(kat, chce + skret);
        // Przed zakrętem zwalnia, żeby zmieścić się na chodniku
        float zakret = krok + 1 < droga.Count ? Vector3.Angle(os, Plasko(Punkt(krok + 1) - Punkt(krok))) : 90, doZakretu = Plasko(Punkt(krok) - p).magnitude, vZakret = Mathf.Lerp(najszybciej, 2.6f, Mathf.InverseLerp(20, 90, zakret));
        float cel = Mathf.Min(najszybciej, Mathf.Sqrt(vZakret * vZakret + 2 * 3 * doZakretu)) * Mathf.Lerp(1, .35f, Mathf.InverseLerp(20, 80, Mathf.Abs(r))) * Mathf.Clamp01(wolne); if (wolne > .2f) cel = Mathf.Max(cel, 1.3f);
        v = Mathf.MoveTowards(v, cel, (cel > v ? ucieka ? 3.6f : 2.4f : 7) * dt);
        float naj = Mathf.Min(150, 7.5f / Mathf.Max(1, v) * Mathf.Rad2Deg); obrot = lot > 0 ? 0 : Mathf.Clamp(r / .25f, -naj, naj); kat += obrot * dt;
        // Skoki i triki tylko na prostej i przy wolnej drodze
        doSkoku -= dt; if (doSkoku <= 0 && lot <= 0 && v > 3.2f && wolne >= 1 && Mathf.Abs(r) < 8 && ProstaDroga() > v * 1.1f) Skocz();
        if (Utknal(dt)) { if (krok > 0 && krok < droga.Count) b.Zamknij(droga[krok - 1], droga[krok]); bezBoku = 6; kat += 150; NowyCel(); }
        Jedz(dt);
    }

    /// <summary>Bot od dłuższej chwili jest w tym samym miejscu. Przy kolejnym razie z rzędu stawiany jest gdzie indziej, jeśli nikt tego nie widzi.</summary>
    bool Utknal(float dt)
    {
        if (Plasko(p - ostatnioTu).magnitude > 1) { if (Plasko(p - gdzieUtknal).magnitude > 15) zRzedu = 0; ostatnioTu = p; utknal = 0; return false; }
        if ((utknal += dt) < 2) return false; utknal = 0; Utkniec++; gdzieUtknal = p; if (++zRzedu > 2 && !b.NaWidoku(p) && Postaw()) zRzedu = 0; return true;
    }

    /// <summary>Ile metrów zostało do najbliższego wyraźnego zakrętu; lekkie załamania drogi się nie liczą.</summary>
    float ProstaDroga()
    {
        float d = Plasko(Punkt(krok) - p).magnitude; Vector3 os = Plasko(Punkt(krok) - p);
        for (int i = krok; i + 1 < droga.Count && d < 20; i++) { Vector3 n = Plasko(Punkt(i + 1) - Punkt(i)); if (Vector3.Angle(os, n) > 15) break; d += n.magnitude; }
        return d;
    }

    void Dojechal(bool ucieka)
    {
        if (ucieka) { int d = b.Losowy(p + Plasko(p - skadUcieka).normalized * 50, 0, 35); if (d >= 0 && b.Droga(b.Najblizszy(p, true), d, droga)) { krok = 0; PominCofanie(); } else doKonca = 0; return; }
        if (pilka) { Co = Zajecie.DoPilki; pieszo = true; rowerP = p; rowerKat = kat; v = obrot = 0; doKonca = Random.Range(18, 32); return; }
        Co = Zajecie.Stoi; obrot = 0; doKonca = Random.Range(.5f, 5);
    }

    /// <summary>O ile skręcić, żeby ominąć przeszkodę, i jaka część drogi jest wolna.</summary>
    (float, float) Omin(float chce)
    {
        float daleko = 1.1f + v * .7f; float Wolne(float k)
        {
            Vector3 d = Quaternion.Euler(0, k, 0) * Vector3.forward; float w = Zderzenie(p, d, daleko, Promien, DaneZycia.Podloze | 1 << 10, out var h) ? h.distance / daleko : 1;
            void Ktos(Vector3 q) { Vector3 e = Plasko(q - p); float wz = Vector3.Dot(e, d); if (wz > 0 && wz < daleko && (e - d * wz).magnitude < .75f) w = Mathf.Min(w, wz / daleko); }
            if (!b.GraczSchowany) Ktos(b.Gracz); if (utknal > 1) return w; foreach (var o in b.Lista) if (o != this) Ktos(o.p); foreach (var l in b.przechodnie.Ludzie) if (l.gameObject.activeSelf) Ktos(l.transform.position); return w;
        }
        float prosto = Wolne(chce); if (prosto >= 1) { omija = 0; return (0, 1); }
        float naj = prosto, kt = 0; foreach (float k in new[] { 22f, -22, 45, -45, 75, -75 }) { float w = Wolne(chce + k) - Mathf.Abs(k) * .002f + (k * omija > 0 ? .15f : 0); if (w > naj + .05f) { naj = w; kt = k; } } omija = kt; return (kt, Mathf.Max(.15f, naj));
    }

    void Skocz()
    {
        Skokow++; doSkoku = Random.Range(5, 14); vy = Random.Range(2.5f, 3.4f) * Mathf.Min(1.1f, Pojazd.Wszystkie[(int)typ].skok); lot = .001f; czasLotu = 2 * vy / Grawitacja;
        int ile = Pojazd.Wszystkie[(int)typ].triki.Length; trik = ile > 0 && Random.value < .7f ? Random.Range(1, ile + 1) : 0; if (trik > 0) Trikow++;
    }

    /// <summary>Przesuwa bota i stawia na ziemi; przez ścianę nie przejedzie nigdy.</summary>
    void Jedz(float dt)
    {
        if (Co == Zajecie.Stoi) obrot = 0; Rusz(Przod, v * dt); korba += v / .335f * .55f * dt;
        if (lot > 0) { lot += dt; p.y += vy * dt - Grawitacja * dt * dt / 2; vy -= Grawitacja * dt; }
        if (!Physics.Raycast(new Vector3(p.x, p.y + .9f, p.z), Vector3.down, out var h, 3.5f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore)) { p.y = DaneZycia.NaZiemi(p).y; return; }
        if (lot > 0 && p.y > h.point.y) { normalna = Vector3.up; return; }
        if (lot > 0) { lot = 0; trik = 0; Dzwiek.Graj("odbicie", h.point, .25f, .8f); }
        p.y = Mathf.Abs(h.point.y - p.y) > .4f ? h.point.y : Mathf.Lerp(p.y, h.point.y, .7f); normalna = Vector3.Slerp(normalna, h.normal.y > .7f ? h.normal : Vector3.up, .6f);
    }

    void Rusz(Vector3 d, float ile)
    {
        if (ile <= 0) return; if (Zderzenie(p, d, ile + .06f, Promien - .04f, DaneZycia.Podloze | 1 << 10, out var h)) { ile = Mathf.Max(0, h.distance - .06f); v = Mathf.Min(v, 1); }
        p += d * ile;
    }

    // ------------------------------------------------------------ piłka

    void Pieszo(float dt)
    {
        doKonca -= dt; if (kop < 0 && Utknal(dt)) { if (Co == Zajecie.Wraca) p = rowerP; else Co = Zajecie.Wraca; }
        if (doKonca <= 0 && Co != Zajecie.Wraca || !pilka || pilka.Trzymana) Co = Zajecie.Wraca; if (kop >= 0) { Kop(dt); return; }
        Vector3 cel = Co == Zajecie.Wraca ? rowerP : pilka.transform.position, d = Plasko(cel - p); float odl = d.magnitude;
        if (Co == Zajecie.Wraca && (odl < .9f || doKonca < -25)) { pieszo = false; p = rowerP; kat = rowerKat; chod = v = 0; NowyCel(); return; }
        if (Co != Zajecie.Wraca && odl < .55f) { Co = Zajecie.Gra; kop = 0; kopnal = false; return; }
        kat = Mathf.MoveTowardsAngle(kat, Kurs(cel) + Omin(Kurs(cel)).Item1, 420 * dt); chod = Mathf.MoveTowards(chod, odl > 3 ? 4.6f : 2, 9 * dt); v = chod; Rusz(Przod, Mathf.Min(chod * dt, odl)); p.y = DaneZycia.NaZiemi(p).y;
    }

    /// <summary>Kopnięcie do kolegi, który też gra, albo przed siebie w stronę środka boiska.</summary>
    void Kop(float dt)
    {
        kop += dt / .5f; chod = 0;
        if (!kopnal && kop >= .5f)
        {
            kopnal = true; Kopniec++; Vector3 s = pilka.transform.position; var kolega = b.Lista.FirstOrDefault(o => o != this && o.pieszo); Vector3 c = kolega != null ? kolega.p : rowerP + Plasko(s - rowerP) * Random.Range(.6f, 1.3f) + Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward * 6;
            Vector3 d = Plasko(c - s); if (Plasko(s - p).magnitude < 1.3f) pilka.KopnijObcy(d.normalized * Mathf.Clamp(d.magnitude * .9f, 3.5f, 9) + Vector3.up * Random.Range(.6f, 2.2f));
        }
        if (kop >= 1) kop = -1;
    }

    // ------------------------------------------------------------ stan dla Zdalny

    static Vector3 Plasko(Vector3 w) { w.y = 0; return w; }

    void Nadaj(int ile)
    {
        numer += (ushort)ile; bool lezy = Co == Zajecie.Lezy, ziemia = lot <= 0; float ster = Mathf.Clamp(Mathf.Atan(obrot * Mathf.Deg2Rad * 1.02f / Mathf.Max(1.5f, v)) * Mathf.Rad2Deg, -35, 35);
        var s = new Zdalny.Stan { numer = numer, typ = (byte)typ, p = p, v = Przod * (pieszo ? chod : v) + Vector3.up * (ziemia ? 0 : vy), skret = ster, przysiad = ziemia ? doSkoku < .25f && v > 3.2f ? .7f : .1f : .35f, korba = korba, pilka = -1 };
        s.flagi = (byte)((ziemia ? 1 : 0) | (lezy ? 2 : 0) | (v > .6f && ziemia && Co != Zajecie.Stoi ? 4 : 0) | (Co == Zajecie.Ucieka ? 16 : 0) | (postac == 1 ? 32 : 0));
        if (pieszo) { s.pieszo = true; s.kuca = zakuty; s.q = Quaternion.Euler(0, kat, 0); s.chod = chod; s.pojazd = rowerP; s.katPojazdu = rowerKat; if (kop >= 0) { s.akcja = (byte)(kop < .5f ? Akcja.ZamachNoga : Akcja.Kop); s.postep = kop < .5f ? kop * 2 : kop * 2 - 1; } }
        else
        {
            float przechyl = ziemia ? Mathf.Clamp(-Mathf.Atan(v * obrot * Mathf.Deg2Rad / Grawitacja) * Mathf.Rad2Deg, -30, 30) : 0; Vector3 f = Vector3.ProjectOnPlane(Przod, normalna).normalized;
            s.q = Quaternion.LookRotation(f, normalna) * Quaternion.Euler(0, 0, przechyl); if (trik > 0 && !ziemia) { s.akcja = (byte)trik; s.postep = Mathf.Clamp01(lot / (czasLotu * .92f)); }
        }
        z.Przyjmij(s);
    }
}
