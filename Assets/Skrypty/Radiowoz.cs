using System.Collections.Generic;
using UnityEngine;

/// <summary>Radiowóz albo karetka: jedzie wyznaczoną trasą po ulicach, na sygnale, i hamuje przed ludźmi.</summary>
[RequireComponent(typeof(Rigidbody))]
public class Radiowoz : MonoBehaviour
{
    public Transform[] kola; public Renderer[] lampy; public Transform nadwozie; public float promien = .32f, dlugosc = 4.66f, rozstaw = 2.8f; public Shader napisy;
    public GameObject[] ludzie; public Light[] swiatla; public string napis = "POLICJA", dzwiek = "syrena"; public Color lakier = new Color(.74f, .76f, .79f); public bool karetka, prowadzony; [System.NonSerialized] public bool szybko, patrol;      // szybko: gracz ucieka autem
    float MaxV => patrol ? 7.5f : szybko ? 21 : 14.5f; const float Hamowanie = 7; static readonly int Emisja = Shader.PropertyToID("_Emisja");
    readonly List<Vector2> trasa = new List<Vector2>(); readonly List<float> odc = new List<float>();
    Rigidbody rb; AudioSource syrena; MaterialPropertyBlock blok; float[] zwrotKol; float s, v, kat, y, pochyl, obrot, kolys, kolysV, przeszkoda = 99; int krok; Ruch[] ruch;

    public bool Sygnal { get; private set; }
    public float Predkosc => v;
    public bool Stoj { get; set; }
    /// <summary>Ile sekund coś stoi przed maską. Po czterech auto przeciska się dalej.</summary>
    public float Zablokowany { get; private set; }
    /// <summary>Koniec trasy albo brak trasy.</summary>
    public bool NaMiejscu => trasa.Count < 2 || s > odc[odc.Count - 1] - 2.5f;
    public Vector3 Oko => transform.position + Vector3.up * 1.35f;

    Rower rower;
    /// <summary>Długość drogi, która została do końca trasy.</summary>
    public float Zostalo => trasa.Count < 2 ? 0 : odc[odc.Count - 1] - s;

    void Awake()
    {
        rower = FindAnyObjectByType<Rower>();
        rb = GetComponent<Rigidbody>(); rb.isKinematic = !prowadzony; rb.interpolation = RigidbodyInterpolation.Interpolate; blok = new MaterialPropertyBlock(); ruch = FindObjectsByType<Ruch>();
        zwrotKol = new float[kola.Length]; for (int i = 0; i < kola.Length; i++) zwrotKol[i] = Vector3.Dot(kola[i].right, transform.right) > 0 ? 1 : -1;
        Kabina.Pomaluj(gameObject, lakier);
        // Napis na drzwiach
        var cz = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); var mat = new Material(napisy) { mainTexture = cz.material.mainTexture }; var granat = new Color(.02f, .07f, .30f);
        if (karetka)
        {
            var czerwony = new Color(.72f, .03f, .04f); foreach (int zn in new[] { -1, 1 }) Napis(new Vector3(zn * 1.0f, 1.30f, -.95f), Quaternion.Euler(0, zn * -90, 0), 2.2f, cz, mat, czerwony, .34f);
            Napis(new Vector3(0, 1.98f, -2.80f), Quaternion.identity, 1.3f, cz, mat, czerwony); Napis(new Vector3(0, 1.10f, 2.30f), Quaternion.Euler(70, 180, 0), .8f, cz, mat, czerwony, .2f, true); return;      // z przodu lustrzanie, do czytania we wstecznym lusterku
        }
        foreach (int zn in new[] { -1, 1 }) Napis(new Vector3(zn * .935f, .70f, -.05f), Quaternion.Euler(0, zn * -90, 0), 1.35f, cz, mat, Color.white);
        Napis(new Vector3(0, .80f, -2.36f), Quaternion.identity, .9f, cz, mat, granat); Napis(new Vector3(0, 1.49f, -.95f), Quaternion.Euler(90, 0, 0), 1, cz, mat, granat); Napis(new Vector3(0, 1.03f, 1.45f), Quaternion.Euler(80, 180, 0), .85f, cz, mat, granat);
    }

    /// <summary>Ludzie w środku widoczni tylko, gdy policjanci siedzą w aucie.</summary>
    public void Zaloga(bool tak) { foreach (var g in ludzie) g.SetActive(tak); }

    void Napis(Vector3 p, Quaternion q, float szer, Font cz, Material mat, Color k, float wys = .24f, bool lustro = false)
    {
        var g = new GameObject("Napis_auta"); g.transform.SetParent(nadwozie, false); g.transform.localPosition = p; g.transform.localRotation = q; if (lustro) g.transform.localScale = new Vector3(-1, 1, 1); Napisy.Tekst(g.transform, napis, cz, mat, k, szer, wys, 0);
    }

    public void Wlacz(bool tak)
    {
        Sygnal = tak;
        if (tak && !syrena) { syrena = gameObject.AddComponent<AudioSource>(); syrena.clip = Dzwiek.Nagranie(dzwiek); syrena.loop = true; syrena.spatialBlend = 1; syrena.minDistance = 9; syrena.maxDistance = 220; syrena.dopplerLevel = .6f; syrena.volume = .5f; }
        if (!syrena) return; if (tak && !syrena.isPlaying) syrena.Play(); else if (!tak) syrena.Stop();
    }
    /// <summary>Po zatrzymaniu lampy świecą dalej, a syrena cichnie.</summary>
    public void Ucisz(bool tak) { if (syrena) syrena.volume = tak ? 0 : .5f; }

    /// <summary>Stawia auto na początku trasy, przodem do kierunku jazdy.</summary>
    public void Postaw(List<Vector2> t)
    {
        gameObject.SetActive(true); Jedz(t); v = 8; Stoj = false; Vector2 a = t[0], d = t[1] - t[0]; kat = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; var p = DaneZycia.NaZiemi(new Vector3(a.x, 0, a.y)); y = p.y; pochyl = 0;
        transform.SetPositionAndRotation(p, Quaternion.Euler(0, kat, 0)); rb.position = p; rb.rotation = transform.rotation;
    }

    public void Jedz(List<Vector2> t)
    {
        trasa.Clear(); trasa.AddRange(t); odc.Clear(); float o = 0; for (int i = 0; i < trasa.Count; i++) { if (i > 0) o += Vector2.Distance(trasa[i - 1], trasa[i]); odc.Add(o); }
        s = 0; if (trasa.Count > 1) s = Rzut(0, 12);
    }

    Vector2 Punkt(float q)
    {
        int i = 1; while (i < odc.Count - 1 && odc[i] < q) i++; return Vector2.Lerp(trasa[i - 1], trasa[i], (q - odc[i - 1]) / Mathf.Max(.01f, odc[i] - odc[i - 1]));
    }

    /// <summary>Miejsce na trasie najbliższe autu, szukane tylko do przodu.</summary>
    float Rzut(float od, float doo)
    {
        Vector2 p = Nawigacja.Plasko(transform.position); float naj = od, d = float.MaxValue, koniec = Mathf.Min(doo, odc[odc.Count - 1]);
        for (float q = od; q <= koniec; q += .5f) { float x = (Punkt(q) - p).sqrMagnitude; if (x < d) { d = x; naj = q; } }
        return naj;
    }

    void FixedUpdate()
    {
        if (prowadzony) { if (++krok % 10 == 0 && Sygnal) Przeszkody(); return; }      // jazdą zajmuje się Samochod
        float dt = Time.fixedDeltaTime, cel = 0, vPrzed = v; Vector3 p = rb.position;
        // Porzucony pojazd gracza na drodze zostaje odsunięty na bok
        if (rower.Pieszo && v > .5f) { Vector3 l = transform.InverseTransformPoint(rower.transform.position); if (Mathf.Abs(l.x) < 1.6f && l.z > -2.6f && l.z < 5 && Mathf.Abs(l.y) < 2) { var q = rower.transform.position + transform.right * ((l.x < 0 ? -1 : 1) * 4 * dt); rower.transform.position = q; rower.Cialo.position = q; } }
        if (trasa.Count > 1 && !Stoj)
        {
            s = Rzut(s, s + 6); float zostalo = odc[odc.Count - 1] - s; Vector2 k = Punkt(s + 3.6f + v * .38f) - Nawigacja.Plasko(p);
            float skret = k.sqrMagnitude > .5f ? Mathf.DeltaAngle(kat, Mathf.Atan2(k.x, k.y) * Mathf.Rad2Deg) : 0;
            // Przed zakrętem zwalnia tak, żeby zdążyć
            cel = Mathf.Min(MaxV, Mathf.Sqrt(2 * 4.5f * Mathf.Max(0, zostalo - 1)));
            for (float q = 4; q < 30 && s + q + 4 < odc[odc.Count - 1]; q += 4)
            {
                Vector2 a = Punkt(s + q) - Punkt(s + q - 4), b = Punkt(s + q + 4) - Punkt(s + q); float w = Mathf.Lerp(MaxV, 4, Vector2.Angle(a, b) / 50);
                cel = Mathf.Min(cel, Mathf.Sqrt(w * w + 2 * 5 * Mathf.Max(0, q - 4)));
            }
            cel = Mathf.Min(cel, Mathf.Lerp(MaxV, 3.2f, Mathf.Abs(skret) / 45));
            if (++krok % 8 == 0) Przeszkody(); if (przeszkoda < .5f && v < .5f) Zablokowany += dt; else if (przeszkoda > 90) Zablokowany = Mathf.Max(0, Zablokowany - dt); if (Zablokowany < 4) cel = Mathf.Min(cel, przeszkoda); else if (Zablokowany < 99 && v > 3) Zablokowany = 99; if (Zablokowany >= 99 && (Zablokowany += dt) > 101) Zablokowany = 0;
            kat += Mathf.Clamp(skret * 3.2f, -1, 1) * Mathf.Min(Mathf.Abs(skret) * 5, v / 4 * Mathf.Rad2Deg) * dt;
        }
        v = Mathf.MoveTowards(v, cel, (cel < v ? Hamowanie : 4.2f) * dt);
        Vector3 przod = Quaternion.Euler(0, kat, 0) * Vector3.forward; p += przod * (v * dt);
        // Wysokość i pochylenie z ziemi pod osiami
        float yp = Ziemia(p + przod * (rozstaw / 2)), yt = Ziemia(p - przod * (rozstaw / 2)), gl = 1 - Mathf.Exp(-12 * dt);
        y = Mathf.Lerp(y, (yp + yt) / 2, gl); pochyl = Mathf.Lerp(pochyl, Mathf.Atan2(yt - yp, rozstaw) * Mathf.Rad2Deg, gl); p.y = y;
        rb.MovePosition(p); rb.MoveRotation(Quaternion.Euler(pochyl, kat, 0));
        kolysV += ((Mathf.Clamp((vPrzed - v) / dt * .30f, -1.6f, 2.4f) - kolys) * 70 - kolysV * 7) * dt; kolys += kolysV * dt; nadwozie.localRotation = Quaternion.Euler(kolys, 0, 0);
        obrot += v / promien * dt * Mathf.Rad2Deg; for (int i = 0; i < kola.Length; i++) kola[i].localRotation = Quaternion.Euler(0, zwrotKol[i] > 0 ? 0 : 180, 0) * Quaternion.Euler(obrot * zwrotKol[i], 0, 0);
    }

    float Ziemia(Vector3 p)
    {
        p.y = y; return Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var h, 4, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) && h.point.y < y + .5f ? h.point.y : y;
    }

    /// <summary>Hamuje przed człowiekiem i graczem, a inne auta zjeżdżają na bok.</summary>
    void Przeszkody()
    {
        Vector3 oko = transform.position + Vector3.up * .8f + transform.forward * (dlugosc / 2 + .2f); float droga = 3 + v * v / (2 * Hamowanie);
        przeszkoda = Physics.SphereCast(oko, .8f, transform.forward, out var h, droga, (1 << 8) | (1 << 9), QueryTriggerInteraction.Ignore) && !(rower.Pieszo && h.rigidbody == rower.Cialo) ? Mathf.Sqrt(2 * Hamowanie * Mathf.Max(0, h.distance - 2)) : 99;
        if (!Sygnal) return;
        foreach (var r in ruch) if (r && !r.pirat && (r.transform.position - transform.position).sqrMagnitude < 24 * 24) r.Ustap();
    }

    void Update()
    {
        // Dwa niebieskie światła błyskają na zmianę podwójnymi impulsami
        float f = Mathf.Repeat(Time.time * 2.1f, 1);
        for (int i = 0; i < lampy.Length; i++) { float g = Mathf.Repeat(f + i * .5f, 1); blok.SetFloat(Emisja, Sygnal && (g < .14f || g > .22f && g < .36f) ? 2.6f : .12f); lampy[i].SetPropertyBlock(blok); if (i < swiatla.Length) swiatla[i].enabled = Sygnal && (g < .14f || g > .22f && g < .36f); }
    }
}
