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
        rower.Wyladowal += t => huk.PlayOneShot(huk.clip, Mathf.Clamp01(.2f + t * .5f));
        rower.Upadek += _ => huk.PlayOneShot(huk.clip, 1);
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
        float v = rower.Cialo.linearVelocity.magnitude, g = 1 - Mathf.Exp(-12 * Time.deltaTime); bool jedzie = !rower.Rozbity;
        float w = Mathf.Clamp01(v / 18), male = rower.typ == Typ.Rower ? 1 : rower.typ == Typ.Elektryczna ? 1.3f : 2.2f;
        wiatr.volume = Mathf.Lerp(wiatr.volume, w * w * .6f, g);
        opony.volume = Mathf.Lerp(opony.volume, rower.NaZiemi && jedzie ? Mathf.Clamp01(v / 12) * .22f * male : 0, g); opony.pitch = (rower.typ == Typ.Rower ? .8f : 1.1f) + w * .6f;
        float obr = Mathf.Abs(rower.kola[1].obroty);
        klik.volume = rower.typ == Typ.Rower && !rower.Pedaluje && jedzie && v > .6f ? .16f : 0; klik.pitch = Mathf.Clamp(obr * .16f, .05f, 3);
        pisk.volume = Mathf.Lerp(pisk.volume, rower.Poslizg && jedzie ? .22f : 0, g);
        silnik.volume = Mathf.Lerp(silnik.volume, rower.typ == Typ.Elektryczna && jedzie && v > .3f ? (rower.we.gaz > .1f ? .20f : .07f) : 0, g); silnik.pitch = Mathf.Clamp(.35f + v * .16f, .3f, 2.5f);
    }
}
