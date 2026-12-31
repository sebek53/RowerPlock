using UnityEngine;

/// <summary>Kamera podążająca za kierunkiem jazdy, z omijaniem przeszkód.</summary>
[DefaultExecutionOrder(100)]
public class Kamera : MonoBehaviour
{
    public Rower rower; public Jezdziec jezdziec; [System.NonSerialized] public bool podglad;   // menu: kamera krąży wokół gracza
    float kat; int tryb; Vector3 cel; Camera kam;
    static readonly Vector3[] Tryby = { new Vector3(0, 1.75f, 3.9f), new Vector3(0, 2.7f, 6.5f), new Vector3(0, 0.75f, 2.6f) };

    void Awake() => kam = GetComponent<Camera>();
    public void Zmien() => tryb = (tryb + 1) % Tryby.Length;

    public void Przeskocz()
    {
        kat = rower.transform.eulerAngles.y; cel = rower.transform.position + Vector3.up;
        Ustaw(1);
    }

    void LateUpdate()
    {
        if (!podglad || rower.Rozbity) { Ustaw(Time.deltaTime); return; }
        // Gracz stoi w prawej części kadru, bo po lewej jest menu
        cel = rower.transform.position + Vector3.up * .85f; katMenu += 12 * Time.deltaTime;
        var q = Quaternion.Euler(8, rower.transform.eulerAngles.y + 150 + katMenu, 0); Vector3 kier = q * Vector3.back; float d = 3.6f;
        if (Physics.SphereCast(cel, .2f, kier, out var h, d, Maska, QueryTriggerInteraction.Ignore)) d = Mathf.Max(1.4f, h.distance);
        transform.rotation = q; transform.position = cel + kier * d - q * Vector3.right * (d * .27f); kam.fieldOfView = 50;
    }
    float katMenu; const int Maska = ~((1 << 8) | (1 << 9) | (1 << 2));

    void Ustaw(float dt)
    {
        Vector3 v = rower.Cialo.linearVelocity; v.y = 0;
        Vector3 przod = rower.transform.forward; przod.y = 0;
        Vector3 kier = rower.Rozbity ? Vector3.zero : rower.NaZiemi ? (przod.magnitude > 0.35f ? przod : v) : (v.magnitude > 2.5f ? v : Vector3.zero);
        if (kier.sqrMagnitude > 0.05f) kat = Mathf.LerpAngle(kat, Mathf.Atan2(kier.x, kier.z) * Mathf.Rad2Deg, 1 - Mathf.Exp(-(rower.NaZiemi ? 4.2f : 1.6f) * dt));
        Vector3 p = rower.Rozbity ? jezdziec.PozycjaCiala + Vector3.up * 0.3f : rower.transform.position + Vector3.up * 0.95f;
        cel = Vector3.Lerp(cel, p, 1 - Mathf.Exp(-16f * dt));
        Vector3 o = Tryby[tryb];
        Vector3 poz = cel + Quaternion.Euler(0, kat, 0) * new Vector3(0, o.y - 0.75f, -o.z);
        Vector3 d = poz - cel;
        if (Physics.SphereCast(cel, 0.22f, d.normalized, out var h, d.magnitude, Maska, QueryTriggerInteraction.Ignore))
            poz = cel + d.normalized * Mathf.Max(0.6f, h.distance);
        transform.position = poz;
        transform.rotation = Quaternion.LookRotation(cel + Quaternion.Euler(0, kat, 0) * Vector3.forward * 1.2f - poz);
        kam.fieldOfView = Mathf.Lerp(kam.fieldOfView, Mathf.Lerp(58, 78, rower.Cialo.linearVelocity.magnitude / 16f), 1 - Mathf.Exp(-3 * dt));
    }
}
