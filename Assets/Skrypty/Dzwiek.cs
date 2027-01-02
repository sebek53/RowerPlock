using System;
using UnityEngine;

/// <summary>Dźwięki z próbek wyliczonych przy starcie (działa też w przeglądarce): wiatr, opony, wolnobieg, silnik, uderzenia.</summary>
public class Dzwiek : MonoBehaviour
{
    public Rower rower;
    const int F = 44100;
    AudioSource wiatr, opony, klik, pisk, silnik, huk;

    void Start()
    {
        var los = new System.Random(7); float Szum() => (float)los.NextDouble() * 2 - 1;
        float a = 0, b = 0, c = 0, d = 0;
        wiatr = Petla("wiatr", 3, i => (a += (Szum() - a) * .05f) * 3.2f);
        opony = Petla("opony", 2, i => (b += (Szum() - b) * .28f) * .9f);
        klik = Petla("klik", 1, i => Mathf.Exp(-(i % (F / 20)) * .012f) * Szum() * .55f);                    // 20 kliknięć na sekundę
        pisk = Petla("pisk", 1, i => { float s = Szum(); c += (s - c) * .5f; d += (s - d) * .2f; return (c - d) * .9f; });
        silnik = Petla("silnik", 1, i => { float t = i / (float)F * 2 * Mathf.PI; return Mathf.Sin(t * 180) * .30f + Mathf.Sin(t * 360) * .16f + Mathf.Sin(t * 1080) * .07f; });
        huk = gameObject.AddComponent<AudioSource>(); huk.playOnAwake = false; float e = 0;
        huk.clip = Probka("huk", .7f, i => { float t = i / (float)F; e += (Szum() - e) * .2f; return (Mathf.Sin(t * 2 * Mathf.PI * 62) * .6f + e * .6f) * Mathf.Exp(-t * 9); });
        Zdarzenia(Szum);
        rower.Wyladowal += t => huk.PlayOneShot(huk.clip, Mathf.Clamp01(.2f + t * .5f));
        rower.Upadek += _ => huk.PlayOneShot(huk.clip, 1);
    }

    static readonly System.Collections.Generic.Dictionary<string, AudioClip> probki = new System.Collections.Generic.Dictionary<string, AudioClip>();

    /// <summary>Krótkie dźwięki w miejscu zdarzenia: piłka, kosz, gwizdek, kamień, klakson.</summary>
    public static void Graj(string n, Vector3 p, float glosno, float wysokosc = 1)
    {
        // W kanale głośniejsze dźwięki wracają echem
        if (!Echo && Kanaly.Wewnatrz && glosno > .3f && n != "krok_kanal") { Echo = true; for (int i = 1; i < 4; i++) Graj(n, p, glosno * .34f / i, wysokosc * (1 - .015f * i), i * .15f); Echo = false; }
        Graj(n, p, glosno, wysokosc, 0);
    }
    static bool Echo;

    static void Graj(string n, Vector3 p, float glosno, float wysokosc, float zaChwile)
    {
        if (!probki.TryGetValue(n, out var k) || glosno < .02f) return;
        var g = new GameObject("Dzwiek_" + n); g.transform.position = p; var s = g.AddComponent<AudioSource>(); s.clip = k; s.volume = Mathf.Clamp01(glosno); s.pitch = wysokosc; s.spatialBlend = 1; s.minDistance = 4; s.maxDistance = 90; s.dopplerLevel = 0; if (zaChwile > 0) s.PlayDelayed(zaChwile); else s.Play(); Destroy(g, k.length / wysokosc + zaChwile + .1f);
    }

    public static AudioClip Nagranie(string n) => probki.TryGetValue(n, out var k) ? k : null;

    /// <summary>Wylicza próbki krótkich dźwięków.</summary>
    static void Zdarzenia(Func<float> szum)
    {
        float a = 0, b = 0, c = 0, d = 0; float T(int i) => i / (float)F; float Ton(int i, float hz) => Mathf.Sin(T(i) * 2 * Mathf.PI * hz);
        probki["odbicie"] = Probka("odbicie", .25f, i => { a += (szum() - a) * .25f; return (Mathf.Sin(2 * Mathf.PI * (150 * T(i) - 120 * T(i) * T(i))) * .8f + a * .5f) * Mathf.Exp(-T(i) * 24); });
        probki["siatka"] = Probka("siatka", .35f, i => { b += (szum() - b) * .6f; return b * .7f * Mathf.Sin(Mathf.PI * Mathf.Min(1, T(i) / .35f)) * Mathf.Exp(-T(i) * 7); });
        probki["gwizdek"] = Probka("gwizdek", .7f, i => (Ton(i, 2850) + Ton(i, 2960) * .6f) * .3f * (.7f + .3f * Ton(i, 32)) * Mathf.Min(1, T(i) * 60) * Mathf.Min(1, (.7f - T(i)) * 18));
        probki["stuk"] = Probka("stuk", .09f, i => (szum() * .5f + Ton(i, 1500) * .5f + Ton(i, 2330) * .3f) * Mathf.Exp(-T(i) * 85));
        probki["blacha"] = Probka("blacha", .4f, i => (Ton(i, 410) * .5f + Ton(i, 957) * .4f + Ton(i, 1730) * .2f + szum() * .2f * Mathf.Exp(-T(i) * 60)) * Mathf.Exp(-T(i) * 13));
        probki["klakson"] = Probka("klakson", .7f, i => Mathf.Clamp((Ton(i, 420) + Ton(i, 520)) * .9f, -.6f, .6f) * Mathf.Min(1, T(i) * 50) * Mathf.Min(1, (.7f - T(i)) * 25));
        probki["swist"] = Probka("swist", .22f, i => { c += (szum() - c) * .3f; d += (c - d) * .1f; return (c - d) * Mathf.Sin(Mathf.PI * T(i) / .22f); });
        // Rozrywka: bramka, kapsel, meta i zrywające się ptaki
        probki["bramka"] = Probka("bramka", .3f, i => (Ton(i, 880) * .4f + Ton(i, 1320) * .25f) * Mathf.Min(1, T(i) * 90) * Mathf.Exp(-T(i) * 11));
        probki["kapsel"] = Probka("kapsel", .5f, i => (T(i) < .09f ? Ton(i, 1318) : Ton(i, 1976)) * .4f * Mathf.Exp(-(T(i) < .09f ? T(i) : T(i) - .09f) * 8));
        probki["fanfara"] = Probka("fanfara", 1.2f, i => { float hz = T(i) < .15f ? 523 : T(i) < .3f ? 659 : T(i) < .45f ? 784 : 1047; return (Ton(i, hz) + Ton(i, hz * 2) * .4f + Ton(i, hz * 3) * .15f) * .33f * Mathf.Min(1, (1.2f - T(i)) * 2.2f); });
        float e = 0; probki["trzepot"] = Probka("trzepot", 1.1f, i => { e += (szum() - e) * .22f; float m = Mathf.Max(0, Mathf.Sin(2 * Mathf.PI * 13 * T(i))); return e * 1.6f * m * m * Mathf.Exp(-T(i) * 2.2f); });
        // Policja, ludzie, szkody, kanały i bazy
        // Karetka: dwa tony na zmianę
        probki["syrena_karetki"] = Probka("syrena_karetki", 1.2f, i => { float hz = T(i) < .6f ? 960 : 770, o = Mathf.Min(1, Mathf.Min(T(i) % .6f, .6f - T(i) % .6f) * 60); return Mathf.Clamp(Ton(i, hz) * 1.5f + Ton(i, 2 * hz) * .35f, -.7f, .7f) * .6f * o; });
        probki["syrena"] = Probka("syrena", 2, i => { float f = 2 * Mathf.PI * (980 * T(i) - 360 / Mathf.PI * (Mathf.Cos(Mathf.PI * T(i)) - 1)); return Mathf.Clamp(Mathf.Sin(f) * 1.5f + Mathf.Sin(2 * f) * .3f, -.7f, .7f) * .6f; });
        float g = 0; probki["krzyk"] = Probka("krzyk", .42f, i =>
        {
            // Głos: harmoniczne tonu podstawowego wzmocnione wokół formantów samogłoski
            float t = T(i), hz = 245 + 130 * Mathf.Sin(Mathf.PI * Mathf.Min(1, t / .30f)); g += hz / F; float w = 0; for (int h = 1; h < 15; h++) { float q = h * hz, a1 = (q - 720) / 260, a2 = (q - 1500) / 330; w += Mathf.Sin(2 * Mathf.PI * h * g) * (Mathf.Exp(-a1 * a1) + .55f * Mathf.Exp(-a2 * a2) + .07f); }
            return w * .34f * Mathf.Min(1, t * 35) * Mathf.Min(1, (.42f - t) * 9);
        });
        probki["szyba"] = Probka("szyba", .9f, i => { float t = T(i), w = szum() * Mathf.Exp(-t * 26) * .7f; foreach (var (hz, od) in new[] { (3120f, 0f), (4270f, .05f), (2540f, .11f), (5230f, .17f), (3660f, .26f), (4810f, .36f) }) if (t > od) w += Mathf.Sin(2 * Mathf.PI * hz * t) * .22f * Mathf.Exp(-(t - od) * 15); return w; });
        float j = 0; probki["wlaz"] = Probka("wlaz", .9f, i => { j += (szum() - j) * .35f; float t = T(i); return (Ton(i, 173) * .4f + Ton(i, 318) * .3f + Ton(i, 547) * .25f) * (Mathf.Exp(-t * 9) + (t > .68f ? Mathf.Exp(-(t - .68f) * 14) : 0)) + j * .5f * (t > .1f && t < .66f ? .5f + .5f * Ton(i, 19) : 0); });
        probki["kapniecie"] = Probka("kapniecie", .3f, i => Mathf.Sin(2 * Mathf.PI * (760 * T(i) + 2600 * T(i) * T(i))) * .7f * Mathf.Exp(-T(i) * 30) + Mathf.Sin(2 * Mathf.PI * 1180 * T(i)) * .18f * Mathf.Exp(-T(i) * 11));
        float l = 0; probki["drzwi"] = Probka("drzwi", .35f, i => { l += (szum() - l) * .18f; return (Ton(i, 92) * .6f + l * .9f) * Mathf.Exp(-T(i) * 20) + szum() * .25f * Mathf.Exp(-T(i) * 90); });
        probki["kajdanki"] = Probka("kajdanki", .5f, i => { float t = T(i), w = 0; foreach (float od in new[] { 0, .06f, .12f, .30f, .36f }) if (t > od) w += (Mathf.Sin(2 * Mathf.PI * 3400 * t) * .4f + szum() * .4f) * Mathf.Exp(-(t - od) * 110); return w; });
        probki["krata"] = Probka("krata", 1.4f, i => (Ton(i, 121) * .5f + Ton(i, 263) * .35f + Ton(i, 419) * .25f + Ton(i, 887) * .12f) * Mathf.Exp(-T(i) * 4) + szum() * .5f * Mathf.Exp(-T(i) * 45));
        float m = 0, n2 = 0; probki["szelest"] = Probka("szelest", .45f, i => { float w = szum(); m += (w - m) * .6f; n2 += (w - n2) * .15f; return (m - n2) * .55f * Mathf.Sin(Mathf.PI * T(i) / .45f) * (.5f + .5f * Mathf.Abs(Ton(i, 11))); });
        probki["drewno"] = Probka("drewno", .22f, i => (Ton(i, 235) * .6f + Ton(i, 410) * .4f + Ton(i, 790) * .2f + szum() * .3f * Mathf.Exp(-T(i) * 80)) * Mathf.Exp(-T(i) * 26));
        // Kroki, auto gracza, ptaki, echo w kanale i liście na wietrze
        float k1 = 0, k2 = 0, k3 = 0; probki["krok"] = Probka("krok", .13f, i => { float t = T(i), s = szum(); k1 += (s - k1) * .22f; return (k1 * 1.3f + Mathf.Sin(2 * Mathf.PI * 105 * t) * .5f) * Mathf.Exp(-t * 46) + s * .10f * Mathf.Exp(-t * 130); });
        probki["krok_trawa"] = Probka("krok_trawa", .2f, i => { float t = T(i), s = szum(); k2 += (s - k2) * .45f; return k2 * .8f * Mathf.Sin(Mathf.PI * t / .2f) * Mathf.Exp(-t * 11); });
        probki["krok_kanal"] = Probka("krok_kanal", .7f, i => { float t = T(i), s = szum(); k3 += (s - k3) * .2f; float w = 0; foreach (var (od, ile) in new[] { (0f, 1f), (.11f, .40f), (.23f, .22f), (.37f, .11f) }) if (t > od) w += (k3 * 1.2f + Mathf.Sin(2 * Mathf.PI * 130 * t) * .45f) * ile * Mathf.Exp(-(t - od) * 40); return w; });
        probki["sprezyna"] = Probka("sprezyna", .4f, i => Mathf.Sin(2 * Mathf.PI * (120 * T(i) + 260 * T(i) * T(i))) * .6f * Mathf.Exp(-T(i) * 8));
        float z1 = 0; probki["zderzenie"] = Probka("zderzenie", .8f, i => { float t = T(i), s = szum(); z1 += (s - z1) * .3f; return Mathf.Clamp(z1 * 2.2f * Mathf.Exp(-t * 15) + (Ton(i, 88) * .7f + Ton(i, 213) * .4f + Ton(i, 467) * .25f) * Mathf.Exp(-t * 11) + s * .35f * Mathf.Exp(-t * 7) * (Ton(i, 31) > .6f ? 1 : .1f), -.95f, .95f); });
        float r1 = 0; probki["rozrusznik"] = Probka("rozrusznik", 1.1f, i => { float t = T(i), s = szum(); r1 += (s - r1) * .15f; return t < .55f ? (Ton(i, 190) * .3f + r1 * .6f) * (.55f + .45f * Ton(i, 9)) : (Mathf.Clamp(Ton(i, 62) * 1.6f, -.6f, .6f) + r1 * .5f) * Mathf.Exp(-(t - .55f) * 4); });
        // Silnik: harmoniczne zapłonów czterech cylindrów; częstotliwości całkowite, więc pętla nie trzeszczy
        float s1 = 0; probki["silnik_auta"] = Probka("silnik_auta", 1, i => { s1 += (szum() - s1) * .1f; float w = 0; foreach (var (hz, ile) in new[] { (34f, .30f), (68f, .55f), (102f, .18f), (136f, .30f), (204f, .14f), (272f, .10f), (408f, .05f) }) w += Ton(i, hz) * ile; return Mathf.Clamp(w * 1.1f, -.75f, .75f) * .7f + s1 * .25f; });
        float p1 = 0, p2 = 0; probki["pisk_opon"] = Probka("pisk_opon", 1, i => { float s = szum(); p1 += (s - p1) * .35f; p2 += (p1 - p2) * .12f; return (Ton(i, 870) * .22f + Ton(i, 1310) * .12f) * (.7f + .3f * Ton(i, 17)) + (p1 - p2) * .5f; });
        for (int q = 0; q < 3; q++)
        {
            int nr = q; float dl = q == 0 ? .9f : q == 1 ? .55f : 1.3f, faza = 0; probki["ptak" + q] = Probka("ptak" + q, dl, i =>
            {
                // Sikorka na dwa tony, wróbel krótkimi ćwierknięciami, kos z opadającą frazą
                float t = T(i), u = nr == 0 ? Mathf.Repeat(t, .3f) : nr == 1 ? Mathf.Repeat(t, .11f) : Mathf.Repeat(t, .26f), hz = nr == 0 ? u < .13f ? 5200 : 4100 : nr == 1 ? 3600 + 9000 * u : 2300 + 500 * Mathf.Sin(t * 9) - 380 * t + 160 * Mathf.Sin(t * 130), okno = nr == 1 ? .07f : nr == 0 ? .26f : .2f;
                faza += hz / F; return u > okno ? 0 : Mathf.Sin(2 * Mathf.PI * faza) * .5f * Mathf.Sin(Mathf.PI * u / okno);
            });
        }
        // Petarda: trzask, po nim niski huk i echo od bloków; lont syczy w pętli
        float gl = 0, ni = 0; probki["petarda"] = Probka("petarda", 1.9f, i => { float t = T(i), s = szum(); gl += (s - gl) * .35f; ni += (s - ni) * .03f; return Mathf.Clamp(s * 1.3f * Mathf.Exp(-t * 130) + gl * 1.6f * Mathf.Exp(-t * 22) + Mathf.Sin(2 * Mathf.PI * (48 * t + 3 * (1 - Mathf.Exp(-t * 30)))) * .8f * Mathf.Exp(-t * 9) + ni * 2.6f * Mathf.Exp(-t * 2.6f) * (t > .16f ? 1 : .35f), -.98f, .98f); });
        float lo = 0; probki["lont"] = Probka("lont", 1, i => { float s = szum(); lo += (s - lo) * .25f; return (s - lo) * (.22f + .3f * Mathf.Pow(Mathf.Abs(szum()), 6)); });
        float za = 0; probki["zapalka"] = Probka("zapalka", .45f, i => { float s = szum(); za += (s - za) * .4f; return (s - za) * .7f * Mathf.Min(1, T(i) * 40) * Mathf.Exp(-T(i) * 7); });
        float pl = 0; probki["plask"] = Probka("plask", .32f, i => { float t = T(i), s = szum(); pl += (s - pl) * (.10f + .25f * Mathf.Exp(-t * 20)); return pl * 2.4f * Mathf.Exp(-t * 14) * (.6f + .4f * Mathf.Sin(t * 190)); });
        probki["plot"] = Probka("plot", .3f, i => (Ton(i, 1240) * .3f + Ton(i, 2110) * .25f + Ton(i, 3170) * .15f + szum() * .25f * Mathf.Exp(-T(i) * 30)) * (.6f + .4f * Ton(i, 23)) * Mathf.Exp(-T(i) * 12));
    }

    static AudioClip Probka(string n, float dl, Func<int, float> f)
    {
        var d = new float[(int)(dl * F)]; for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp(f(i), -1, 1);
        var k = AudioClip.Create(n, d.Length, 1, F, false); k.SetData(d, 0); return k;
    }

    AudioSource Petla(string n, float dl, Func<int, float> f)
    {
        var s = gameObject.AddComponent<AudioSource>(); s.clip = Probka(n, dl, f); s.loop = true; s.volume = 0; s.Play(); return s;
    }

    /// <summary>Siła podmuchu 0-1, ta sama co w shaderach trawy i liści.</summary>
    public static float Podmuch { get; private set; }
    float ptak = 3;

    /// <summary>Podmuchy wiatru, szum liści i ptaki w koronach drzew wokół gracza.</summary>
    void Przyroda()
    {
        float t = Time.time; Podmuch = Mathf.Clamp01(Mathf.PerlinNoise(t * .11f, 3.7f) * 1.7f - .35f); Shader.SetGlobalFloat("_Podmuch", Podmuch); if (Kanaly.Wewnatrz || (ptak -= Time.deltaTime) > 0) return;
        ptak = UnityEngine.Random.Range(1.6f, 6.5f); var k = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(9, 30f); Graj("ptak" + UnityEngine.Random.Range(0, 3), Camera.main.transform.position + new Vector3(k.x, 6, k.y), UnityEngine.Random.Range(.25f, .6f), UnityEngine.Random.Range(.9f, 1.12f));
    }

    void Update()
    {
        float v = rower.Cialo.linearVelocity.magnitude, g = 1 - Mathf.Exp(-12 * Time.deltaTime); bool jedzie = !rower.Rozbity && !rower.Pieszo;
        float w = Mathf.Clamp01(v / 18), male = rower.typ == Typ.Rower ? 1 : rower.typ == Typ.Elektryczna ? 1.3f : 2.2f;
        if (rower.chod.wAucie) w = 0; Przyroda(); wiatr.volume = Mathf.Lerp(wiatr.volume, Mathf.Max(w * w * .6f, Kanaly.Wewnatrz ? .025f : .05f + .13f * Podmuch), g); wiatr.pitch = Kanaly.Wewnatrz ? .45f : .8f + .35f * Mathf.Max(w, Podmuch);
        opony.volume = Mathf.Lerp(opony.volume, rower.NaZiemi && jedzie ? Mathf.Clamp01(v / 12) * .22f * male : 0, g); opony.pitch = (rower.typ == Typ.Rower ? .8f : 1.1f) + w * .6f;
        float obr = Mathf.Abs(rower.kola[1].obroty);
        klik.volume = rower.typ == Typ.Rower && !rower.Pedaluje && jedzie && v > .6f ? .16f : 0; klik.pitch = Mathf.Clamp(obr * .16f, .05f, 3);
        pisk.volume = Mathf.Lerp(pisk.volume, rower.Poslizg && jedzie ? .22f : 0, g);
        silnik.volume = Mathf.Lerp(silnik.volume, rower.typ == Typ.Elektryczna && jedzie && v > .3f ? (rower.we.gaz > .1f ? .20f : .07f) : 0, g); silnik.pitch = Mathf.Clamp(.35f + v * .16f, .3f, 2.5f);
    }
}
