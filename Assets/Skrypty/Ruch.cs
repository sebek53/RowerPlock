using UnityEngine;

/// <summary>Auto jadące po trasie z mapy; hamuje przed graczem i innym autem.</summary>
[RequireComponent(typeof(Rigidbody))]
public class Ruch : MonoBehaviour
{
    public Vector3[] trasa; public float start, predkosc = 11f, promien = 0.31f, dlugosc = 4.3f;
    public Transform[] kola; public Color lakier = Color.white; [System.NonSerialized] public bool pirat;      // pirat: ścigany przez gracza policjanta, nie ustępuje sam
    int krok; float ustap, odsun, wolno = 99, postoj, trabi; float[] zwrotKol;
    float[] odc; float s, v, obrot; Rigidbody rb;
    // Nadwozie na resorach: nurkuje przy hamowaniu, przysiada przy ruszaniu, kładzie się w zakręcie
    Transform nadwozie; float kolys, kolysV, przechyl, przechylV; Vector3 przodPrzed;

    void Awake()
    {
        krok = transform.GetSiblingIndex(); rb = GetComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
        // Koła po drugiej stronie są obrócone o 180 stopni, więc kręcą się w przeciwną stronę
        zwrotKol = new float[kola.Length]; for (int i = 0; i < kola.Length; i++) zwrotKol[i] = Vector3.Dot(kola[i].right, transform.right) > 0 ? 1 : -1;
        Kabina.Pomaluj(gameObject, lakier); Kabina.Ubierz(gameObject, new System.Random(krok * 31 + 7));
        odc = new float[trasa.Length];
        for (int i = 1; i < trasa.Length; i++) odc[i] = odc[i - 1] + Vector3.Distance(trasa[i - 1], trasa[i]);
        nadwozie = transform.Find("Nadwozie");
        s = Mathf.Repeat(start, odc[odc.Length - 1]); v = predkosc;
        Vector3 p = Punkt(s); transform.SetPositionAndRotation(p, Quaternion.LookRotation(Punkt(s + 1.5f) - Punkt(s - 1.5f)));
    }

    public float S => s;
    /// <summary>Wychylenie nadwozia w stopniach: x nurkowanie, y przechył na bok.</summary>
    public Vector2 Wychylenie => new Vector2(kolys, przechyl);
    public Vector3 Punkt(float q)
    {
        q = Mathf.Clamp(q, 0, odc[odc.Length - 1] - 0.01f);
        int i = System.Array.BinarySearch(odc, q); if (i < 0) i = ~i; i = Mathf.Clamp(i, 1, trasa.Length - 1);
        return Vector3.Lerp(trasa[i - 1], trasa[i], (q - odc[i - 1]) / Mathf.Max(1e-4f, odc[i] - odc[i - 1]));
    }

    /// <summary>Kierowca trafiony kamieniem trąbi i na chwilę staje.</summary>
    public void Zatrab()
    {
        postoj = 2.5f; if (Time.time < trabi) return;
        trabi = Time.time + 2; Dzwiek.Graj("klakson", transform.position + Vector3.up, .8f, dlugosc > 8 ? .7f : 1);
    }

    /// <summary>Auto na sygnale: zjedź na bok i poczekaj.</summary>
    public void Ustap() => ustap = Time.time + 1.2f;

    /// <summary>Kontrola drogowa: auto zjeżdża na bok i stoi przez podany czas.</summary>
    public void Zatrzymaj(float s) => ustap = Time.time + s;
    public void Pusc() => ustap = 0;
    public bool Stoi => v < .1f;

    /// <summary>Sprężyna z tłumikiem: dochodzi do celu z lekkim zakołysaniem.</summary>
    static void Resor(ref float x, ref float w, float cel, float dt) { w += ((cel - x) * 70 - w * 7) * dt; x += w * dt; }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime, cel = predkosc;
        // Zwolnij w zakręcie
        Vector3 k1 = Punkt(s + 1) - Punkt(s), k2 = Punkt(s + 9) - Punkt(s + 8);
        cel = Mathf.Min(cel, Mathf.Lerp(predkosc, 2.6f, Vector3.Angle(k1, k2) / 60f));
        // Przeszkoda przed maską
        Vector3 oko = transform.position + Vector3.up * 0.7f + transform.forward * (dlugosc * 0.5f + 0.7f);
        float droga = 3f + v * v / 9f;
        if (++krok % 10 == 0) wolno = Physics.SphereCast(oko, 0.6f, transform.forward, out var h, droga, (1 << 8) | (1 << 9) | (1 << 10), QueryTriggerInteraction.Ignore) && h.rigidbody != rb ? Mathf.Max(0, (h.distance - 2f) * 1.2f) : 99;
        bool zjezdza = Time.time < ustap; odsun = Mathf.MoveTowards(odsun, zjezdza ? .85f : 0, .9f * dt); if ((postoj -= dt) > 0 || zjezdza && odsun > .7f) cel = 0; else if (zjezdza) cel = Mathf.Min(cel, 3);
        cel = Mathf.Min(cel, wolno);
        float vPrzed = v; v = Mathf.MoveTowards(v, cel, (cel < v ? 7.5f : 2.5f) * dt);
        s += v * dt;
        if (s > odc[odc.Length - 1] - 1) { s = 1; rb.position = Punkt(s); transform.position = rb.position; }
        Vector3 przod = (Punkt(s + 1.5f) - Punkt(s - 1.5f)).normalized; rb.MovePosition(Punkt(s) + Vector3.Cross(Vector3.up, przod) * odsun); rb.MoveRotation(Quaternion.LookRotation(przod));
        float skret = przodPrzed == Vector3.zero ? 0 : Vector3.SignedAngle(przodPrzed, przod, Vector3.up) * Mathf.Deg2Rad / dt; przodPrzed = przod;
        Resor(ref kolys, ref kolysV, Mathf.Clamp((vPrzed - v) / dt * .30f, -1.6f, 2.4f), dt); Resor(ref przechyl, ref przechylV, Mathf.Clamp(v * skret * .55f, -3, 3), dt);
        if (nadwozie) nadwozie.localRotation = Quaternion.Euler(kolys, 0, przechyl);
        obrot += v / promien * dt * Mathf.Rad2Deg;
        for (int i = 0; i < kola.Length; i++) kola[i].localRotation = Quaternion.Euler(0, zwrotKol[i] > 0 ? 0 : 180, 0) * Quaternion.Euler(obrot * zwrotKol[i], 0, 0);
    }
}
