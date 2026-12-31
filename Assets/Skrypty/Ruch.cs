using UnityEngine;

/// <summary>Auto jadące po trasie z mapy; hamuje przed graczem i innym autem.</summary>
[RequireComponent(typeof(Rigidbody))]
public class Ruch : MonoBehaviour
{
    public Vector3[] trasa; public float start, predkosc = 11f, promien = 0.31f, dlugosc = 4.3f;
    public Transform[] kola; public Color lakier = Color.white;
    int krok; float wolno = 99, postoj, trabi; float[] zwrotKol;
    float[] odc; float s, v, obrot; Rigidbody rb;

    void Awake()
    {
        krok = transform.GetSiblingIndex(); rb = GetComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
        // Koła po drugiej stronie są obrócone o 180 stopni, więc kręcą się w przeciwną stronę
        zwrotKol = new float[kola.Length]; for (int i = 0; i < kola.Length; i++) zwrotKol[i] = Vector3.Dot(kola[i].right, transform.right) > 0 ? 1 : -1;
        var blok = new MaterialPropertyBlock(); blok.SetColor(Parking.Kolor, lakier); foreach (var r in GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(blok);
        odc = new float[trasa.Length];
        for (int i = 1; i < trasa.Length; i++) odc[i] = odc[i - 1] + Vector3.Distance(trasa[i - 1], trasa[i]);
        s = Mathf.Repeat(start, odc[odc.Length - 1]); v = predkosc;
        Vector3 p = Punkt(s); transform.SetPositionAndRotation(p, Quaternion.LookRotation(Punkt(s + 1.5f) - Punkt(s - 1.5f)));
    }

    public float S => s;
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
        if ((postoj -= dt) > 0) cel = 0;
        cel = Mathf.Min(cel, wolno);
        v = Mathf.MoveTowards(v, cel, (cel < v ? 7.5f : 2.5f) * dt);
        s += v * dt;
        if (s > odc[odc.Length - 1] - 1) { s = 1; rb.position = Punkt(s); transform.position = rb.position; }
        rb.MovePosition(Punkt(s));
        rb.MoveRotation(Quaternion.LookRotation(Punkt(s + 1.5f) - Punkt(s - 1.5f)));
        obrot += v / promien * dt * Mathf.Rad2Deg;
        for (int i = 0; i < kola.Length; i++) kola[i].localRotation = Quaternion.Euler(0, zwrotKol[i] > 0 ? 0 : 180, 0) * Quaternion.Euler(obrot * zwrotKol[i], 0, 0);
    }
}
