using UnityEngine;

/// <summary>Kamera podążająca za kierunkiem jazdy, z omijaniem przeszkód.</summary>
[DefaultExecutionOrder(100)]
public class Kamera : MonoBehaviour
{
    public Rower rower; public Jezdziec jezdziec; public Pieszy pieszy; [System.NonSerialized] public bool podglad;   // menu: kamera stoi przed graczem
    const float Sztywnosc = 16; float kat, pochylenie, zaPojazdem, spojrzenie; int tryb; [System.NonSerialized] public Mysz mysz;
    /// <summary>Kierunek patrzenia w poziomie.</summary>
    public float Kat => kat;
    /// <summary>Gracz skręca klawiszami albo cofa, więc widok idzie za pojazdem.</summary>
    [System.NonSerialized] public bool klawisze;
    const float Rozgladanie = 40, PowrotPo = .5f, NajdalejWBok = 70, CzuloscJazdy = .6f, SpokojPoStarcie = 1;     // stopnie na sekundę, sekundy, stopnie
    float startJazdy, tempoMyszy, rozgladal = -99;
    Vector3 cel, poprz; Camera kam;
    static readonly Vector3[] Tryby = { new Vector3(0, 1.75f, 3.9f), new Vector3(0, 2.7f, 6.5f), new Vector3(0, 0.75f, 2.6f) }, ZaAutem = { new Vector3(0, 2.5f, 6.6f), new Vector3(0, 3.6f, 10), new Vector3(0, 1.45f, 4.6f) };

    /// <summary>Pojazd albo idący gracz.</summary>
    Transform Gracz => rower.Pieszo ? pieszy.transform : rower.transform;

    void Awake() => kam = GetComponent<Camera>();
    public void Zmien() => tryb = (tryb + 1) % Tryby.Length;

    public void Przeskocz()
    {
        var t = Gracz; kat = zaPojazdem = t.eulerAngles.y; pochylenie = spojrzenie = 0; cel = poprz = t.position + Vector3.up;
        Ustaw(1);
    }

    /// <summary>Krótki wstrząs obrazu, np. po wybuchu; siła 0-1.</summary>
    public void Wstrzasnij(float sila) => wstrzas = Mathf.Max(wstrzas, sila);
    float wstrzas;
    void Trzes()
    {
        if (wstrzas <= 0) return; wstrzas -= Time.deltaTime * 2; float s = Mathf.Max(0, wstrzas), t = Time.time * 28;
        transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(t, 1) - .5f) * 5 * s, (Mathf.PerlinNoise(1, t) - .5f) * 5 * s, (Mathf.PerlinNoise(t, t) - .5f) * 4 * s);
    }

    void LateUpdate()
    {
        if (!podglad || rower.Rozbity) { Ustaw(Time.deltaTime); Trzes(); return; }
        // Gracz stoi w prawej części kadru, bo po lewej jest menu
        cel = Gracz.position + Vector3.up * .85f; startJazdy = Time.time;
        var q = Quaternion.Euler(8, Gracz.eulerAngles.y + 150, 0); Vector3 kier = q * Vector3.back; float d = 3.6f;
        if (Physics.SphereCast(cel, .2f, kier, out var h, d, Maska, QueryTriggerInteraction.Ignore)) d = Mathf.Max(1.4f, h.distance);
        transform.rotation = q; transform.position = cel + kier * d - q * Vector3.right * (d * .27f); kam.fieldOfView = 50;
    }
    const int Maska = ~((1 << 8) | (1 << 9) | (1 << 11) | (1 << 12) | (1 << 2));

    void Ustaw(float dt)
    {
        bool auto = pieszy.Auto, pieszo = rower.Pieszo; Vector3 v = pieszo ? pieszy.Predkosc : rower.Cialo.linearVelocity; float szybkosc = v.magnitude; v.y = 0;
        Vector3 przod = Gracz.forward; przod.y = 0;
        Vector3 kier = rower.Rozbity ? Vector3.zero : pieszo || rower.NaZiemi ? (przod.magnitude > 0.35f ? przod : v) : (v.magnitude > 2.5f ? v : Vector3.zero);
        bool idzie = pieszo && !auto, krok = dt < .5f, rusza;
        Vector2 ruch = mysz != null && krok ? mysz.Ruch : Vector2.zero;
        // Po kliknięciu „Jedź” ręka jeszcze przesuwa mysz; na pojeździe nie może to obrócić widoku
        if (!idzie) ruch = Time.time - startJazdy < SpokojPoStarcie ? Vector2.zero : ruch * CzuloscJazdy;
        // W pojeździe drżenie ręki na myszy to jeszcze nie rozglądanie się, więc nie wstrzymuje powrotu widoku za plecy
        if (krok && dt > 1e-5f) { tempoMyszy = Mathf.Lerp(tempoMyszy, ruch.magnitude / dt, 1 - Mathf.Exp(-14 * dt)); if (tempoMyszy > Rozgladanie) rozgladal = Time.time; }
        rusza = mysz != null && !rower.Rozbity && (idzie ? mysz.Ruszana(3) : Time.time - rozgladal < PowrotPo);
        pochylenie = Mathf.Clamp(pochylenie - ruch.y, idzie ? -18 : -8, idzie ? 50 : 25); if (!rusza && krok) pochylenie *= Mathf.Exp(-2 * dt);
        if (!idzie)
        {
            bool stoi = auto && v.magnitude < 1 && Mathf.Abs(pieszy.Auto.Predkosc) < 1 && krok;     // na postoju kamera zostaje tam, gdzie była
            if (!stoi && kier.sqrMagnitude > .05f) zaPojazdem = Mathf.LerpAngle(zaPojazdem, Mathf.Atan2(kier.x, kier.z) * Mathf.Rad2Deg, 1 - Mathf.Exp(-(auto ? 3.6f : rower.NaZiemi ? 5.5f : 1.6f) * dt));
            // Mysz rusza głową: widok się obraca, pojazd jedzie swoim torem
            spojrzenie = Mathf.Clamp(spojrzenie + ruch.x, -NajdalejWBok, NajdalejWBok); if (!stoi && krok) spojrzenie *= Mathf.Exp(-(rusza ? klawisze ? 1.5f : 0 : szybkosc > 1 ? 4 : 2.5f) * dt); kat = zaPojazdem + spojrzenie;
        }
        else if (!rusza)
        {
            // Za idącym kamera skręca tym mocniej, im bardziej on idzie w bok; gdy biegnie w stronę kamery, widać go z przodu
            float cel0 = Mathf.Atan2(przod.x, przod.z) * Mathf.Rad2Deg, r = Mathf.DeltaAngle(kat, cel0), tempo = pieszy.we.kier.sqrMagnitude > .01f ? Mathf.Lerp(1.1f, 2.1f, szybkosc / 7) : pieszy.we.ruch != 0 || pieszy.we.obrot != 0 ? 6 : 1.2f;
            kat += (tempo > 5 ? r : Mathf.Sin(r * Mathf.Deg2Rad) * Mathf.Rad2Deg) * (1 - Mathf.Exp(-tempo * dt));
        }
        else kat += ruch.x;
        if (idzie) { zaPojazdem = kat; spojrzenie = 0; }
        jezdziec.Spojrzenie = idzie || auto || rower.Rozbity ? Vector2.zero : new Vector2(spojrzenie, pochylenie);
        Vector3 p = rower.Rozbity ? jezdziec.PozycjaCiala + Vector3.up * 0.3f : Gracz.position + Vector3.up * (pieszo ? pieszy.Kuca ? .72f : 1.05f : 0.95f);
        // Dokładne rozwiązanie dla celu w ruchu: odległość od gracza nie zależy od długości klatki, więc gracz nie skacze w kadrze
        if (dt > 1e-5f) { Vector3 zostaje = (p - poprz) / dt / Sztywnosc; cel = p - zostaje + (cel - poprz + zostaje) * Mathf.Exp(-Sztywnosc * dt); }
        poprz = p;
        Vector3 o = (auto ? ZaAutem : Tryby)[tryb]; int maska = auto ? Maska & ~(1 << 10) : Maska;
        Vector3 poz = cel + Quaternion.Euler(pochylenie, kat, 0) * new Vector3(0, o.y - 0.75f, -o.z);
        Vector3 d = poz - cel;
        if (Physics.SphereCast(cel, 0.22f, d.normalized, out var h, d.magnitude, maska, QueryTriggerInteraction.Ignore))
            poz = cel + d.normalized * Mathf.Max(0.6f, h.distance);
        transform.position = poz;
        transform.rotation = Quaternion.LookRotation(cel + Quaternion.Euler(pochylenie, kat, 0) * Vector3.forward * 1.2f - poz);
        kam.fieldOfView = Mathf.Lerp(kam.fieldOfView, Mathf.Lerp(58, 78, szybkosc / (auto ? 24f : 16f)), 1 - Mathf.Exp(-3 * dt));
    }
}
