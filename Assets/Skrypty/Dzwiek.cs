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
        if (!probki.TryGetValue(n, out var k) || glosno < .02f) return;
        var g = new GameObject("Dzwiek_" + n); g.transform.position = p; var s = g.AddComponent<AudioSource>(); s.clip = k; s.volume = Mathf.Clamp01(glosno); s.pitch = wysokosc; s.spatialBlend = 1; s.minDistance = 4; s.maxDistance = 90; s.dopplerLevel = 0; s.Play(); Destroy(g, k.length / wysokosc + .1f);
    }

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

    void Update()
    {
        float v = rower.Cialo.linearVelocity.magnitude, g = 1 - Mathf.Exp(-12 * Time.deltaTime); bool jedzie = !rower.Rozbity && !rower.Pieszo;
        float w = Mathf.Clamp01(v / 18), male = rower.typ == Typ.Rower ? 1 : rower.typ == Typ.Elektryczna ? 1.3f : 2.2f;
        wiatr.volume = Mathf.Lerp(wiatr.volume, w * w * .6f, g);
        opony.volume = Mathf.Lerp(opony.volume, rower.NaZiemi && jedzie ? Mathf.Clamp01(v / 12) * .22f * male : 0, g); opony.pitch = (rower.typ == Typ.Rower ? .8f : 1.1f) + w * .6f;
        float obr = Mathf.Abs(rower.kola[1].obroty);
        klik.volume = rower.typ == Typ.Rower && !rower.Pedaluje && jedzie && v > .6f ? .16f : 0; klik.pitch = Mathf.Clamp(obr * .16f, .05f, 3);
        pisk.volume = Mathf.Lerp(pisk.volume, rower.Poslizg && jedzie ? .22f : 0, g);
        silnik.volume = Mathf.Lerp(silnik.volume, rower.typ == Typ.Elektryczna && jedzie && v > .3f ? (rower.we.gaz > .1f ? .20f : .07f) : 0, g); silnik.pitch = Mathf.Clamp(.35f + v * .16f, .3f, 2.5f);
    }
}
