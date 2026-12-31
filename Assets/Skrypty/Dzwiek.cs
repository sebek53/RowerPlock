using UnityEngine;

/// <summary>Dźwięki liczone w locie: wiatr, opony, wolnobieg, uderzenia i poślizg.</summary>
[RequireComponent(typeof(AudioSource))]
public class Dzwiek : MonoBehaviour
{
    public Rower rower;
    volatile float wiatr, opony, klik, huk, pisk;
    float n1, n2, n3, faza, klikEnv, hukFaza; double probki; uint los = 12345;

    void Start()
    {
        probki = AudioSettings.outputSampleRate;
        rower.Wyladowal += t => huk = Mathf.Clamp01(0.25f + t * 0.5f);
        rower.Upadek += _ => huk = 1;
        GetComponent<AudioSource>().Play();
    }

    void Update()
    {
        float v = rower.Cialo.linearVelocity.magnitude;
        wiatr = Mathf.Clamp01(v / 18f); wiatr *= wiatr * 0.55f;
        opony = rower.NaZiemi && !rower.Rozbity ? Mathf.Clamp01(v / 12f) * 0.16f : 0;
        klik = !rower.Pedaluje && !rower.Rozbity && v > 0.6f ? Mathf.Abs(rower.kola[1].obroty) * 3.2f : 0;
        pisk = rower.Poslizg ? 0.18f : 0;
    }

    void OnAudioFilterRead(float[] d, int kanaly)
    {
        for (int i = 0; i < d.Length; i += kanaly)
        {
            los = los * 1664525u + 1013904223u;
            float b = (los >> 8) / 8388608f - 1f;
            n1 += (b - n1) * (0.02f + wiatr * 0.09f);
            n2 += (b - n2) * 0.25f; n3 += (b - n3) * 0.5f;
            faza += (float)(klik / probki);
            if (faza > 1) { faza -= 1; klikEnv = 1; }
            klikEnv *= 0.985f;
            hukFaza += (float)(2 * Mathf.PI * 62 / probki);
            huk *= 0.99975f;
            float s = n1 * wiatr * 3f + n2 * opony + (b - n3) * klikEnv * 0.10f + (Mathf.Sin(hukFaza) * 0.6f + n2 * 0.5f) * huk * huk * 0.9f + (n3 - n2) * pisk * 2f;
            for (int k = 0; k < kanaly; k++) d[i + k] = Mathf.Clamp(s, -1, 1) * 0.7f;
        }
    }
}
