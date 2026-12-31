using System.Collections.Generic;
using UnityEngine;

/// <summary>Ludzie na chodnikach wokół gracza. Chodzą po sieci chodników z mapy, przystają i odskakują przed rozpędzonym graczem.</summary>
public class Przechodnie : MonoBehaviour
{
    public Rower rower; public Pieszy pieszy; public Przechodzien wzor; public TextAsset json;
    const float Blisko = 32, Daleko = 75; Vector2[] wezly; List<int>[] sasiedzi; readonly List<Przechodzien> ludzie = new List<Przechodzien>(); readonly List<int> wZasiegu = new List<int>(); int kolej;
    public IReadOnlyList<Przechodzien> Ludzie => ludzie; public int Uskoki { get; private set; }

    void Start()
    {
        var d = JsonUtility.FromJson<DaneZycia>(json.text); wezly = new Vector2[d.wezly.Length / 2]; sasiedzi = new List<int>[wezly.Length];
        for (int i = 0; i < wezly.Length; i++) { wezly[i] = new Vector2(d.wezly[2 * i], d.wezly[2 * i + 1]); sasiedzi[i] = new List<int>(3); }
        for (int i = 0; i < d.krawedzie.Length; i += 2) { sasiedzi[d.krawedzie[i]].Add(d.krawedzie[i + 1]); sasiedzi[d.krawedzie[i + 1]].Add(d.krawedzie[i]); }
        for (int i = 0, n = Jakosc.Przegladarka ? 7 : 14; i < n; i++)
        {
            var p = Instantiate(wzor, transform); p.gameObject.SetActive(true); p.name = "Przechodzien" + i; var j = p.GetComponent<Jezdziec>(); j.rower = p; j.UstawPostac(i % 2);
            // Co druga para to dorośli: wyżsi, z mniejszą głową w stosunku do ciała
            bool dorosly = i % 4 >= 2; p.transform.localScale = Vector3.one * (dorosly ? Random.Range(1.17f, 1.26f) : Random.Range(.96f, 1.06f)); if (dorosly) j.SkalaGlowy(.88f);
            foreach (var r in p.GetComponentsInChildren<Renderer>(true)) if (r.name == "Kask") r.gameObject.SetActive(false);
            j.UstawKolor(Color.HSVToRGB(Random.value, Random.Range(.08f, .65f), Random.Range(.25f, .8f)), Color.black);
            p.tempo = Random.Range(1.05f, 1.5f); p.odsun = Random.Range(.25f, .7f); ludzie.Add(p); p.gameObject.SetActive(false);
        }
    }

    Vector3 Gracz => rower.Pieszo ? pieszy.transform.position : rower.transform.position;

    /// <summary>Stawia przechodnia na losowym węźle w pierścieniu wokół gracza.</summary>
    void Postaw(Przechodzien p, Vector3 ja)
    {
        wZasiegu.Clear(); var g = new Vector2(ja.x, ja.z); bool start = Time.timeSinceLevelLoad < 3;
        for (int i = 0; i < wezly.Length; i++) { float d = (wezly[i] - g).magnitude; if (d > (start ? 9 : Blisko) && d < Daleko - 10 && sasiedzi[i].Count > 0) wZasiegu.Add(i); }
        if (wZasiegu.Count == 0) { p.gameObject.SetActive(false); return; }
        p.skad = wZasiegu[Random.Range(0, wZasiegu.Count)]; p.cel = sasiedzi[p.skad][Random.Range(0, sasiedzi[p.skad].Count)]; p.sciezka = new Vector3(wezly[p.skad].x, 0, wezly[p.skad].y); p.uskok = p.postoj = 0; p.gameObject.SetActive(true);
        var k = wezly[p.cel] - wezly[p.skad]; p.transform.SetPositionAndRotation(DaneZycia.NaZiemi(p.sciezka), Quaternion.LookRotation(new Vector3(k.x, 0, k.y)));
    }

    void Update()
    {
        Vector3 ja = Gracz; float dt = Time.deltaTime; if (dt <= 0) return; kolej = (kolej + 1) % ludzie.Count;
        for (int i = 0; i < ludzie.Count; i++)
        {
            var p = ludzie[i]; Vector3 d = p.transform.position - ja; d.y = 0;
            // Zniknięcie i pojawienie się tylko daleko od gracza, po jednej osobie na klatkę
            if (!p.gameObject.activeSelf || d.sqrMagnitude > Daleko * Daleko) { if (i == kolej) Postaw(p, ja); if (!p.gameObject.activeSelf) continue; }
            Idz(p, ja, dt);
        }
    }

    void Idz(Przechodzien p, Vector3 ja, float dt)
    {
        var cel = new Vector3(wezly[p.cel].x, 0, wezly[p.cel].y); Vector3 k = cel - p.sciezka; float dl = k.magnitude;
        if (dl < .35f)
        {
            // Na skrzyżowaniu wybiera inną drogę niż ta, którą przyszedł
            var s = sasiedzi[p.cel]; int nowy = p.skad; if (s.Count > 1) do nowy = s[Random.Range(0, s.Count)]; while (nowy == p.skad);
            p.skad = p.cel; p.cel = nowy; if (Random.value < .02f) p.postoj = Random.Range(3, 8f); return;
        }
        k /= dl; Vector3 bok = Vector3.Cross(Vector3.up, k), tu = p.transform.position;
        // Rozpędzony gracz przejedzie tuż obok: odskok w stronę przeciwną do jego toru
        Vector3 v = rower.Pieszo ? pieszy.Predkosc : rower.PredkoscLiniowa, wzgl = tu - ja; v.y = wzgl.y = 0; float szybko = v.magnitude, za = szybko > 1.5f ? Vector3.Dot(wzgl, v) / (szybko * szybko) : -1; bool uwaga = false;
        if (za > -.15f && za < 1.5f)
        {
            Vector3 mija = wzgl - v * za; if (mija.magnitude < 1.5f)
            {
                uwaga = true; if (Mathf.Abs(p.uskok) < .05f) { Uskoki++; float str = Vector3.Dot(mija, bok); p.uskok = str >= 0 ? .06f : -.06f; }
                p.uskok = Mathf.MoveTowards(p.uskok, Mathf.Sign(p.uskok) * 1.7f, 3.4f * dt);
            }
        }
        if (!uwaga) p.uskok = Mathf.MoveTowards(p.uskok, 0, .7f * dt);
        p.postoj -= dt; float tempo = uwaga ? .3f : p.postoj > 0 ? 0 : p.tempo; p.sciezka += k * (tempo * dt);
        Vector3 nowe = p.sciezka + bok * (p.odsun + p.uskok); nowe.y = tu.y; Vector3 krok = nowe - tu;
        // Wyrównanie do ścieżki jest stopniowe, więc na zakrętach postać nie przeskakuje
        krok = Vector3.ClampMagnitude(krok, Mathf.Max(tempo * 1.25f, uwaga ? 3.4f : .8f) * dt); nowe = tu + krok;
        if (Physics.Raycast(nowe + Vector3.up * .8f, Vector3.down, out var h, 2.2f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore) && h.point.y - tu.y < .3f) nowe.y = Mathf.Lerp(tu.y, h.point.y, 1 - Mathf.Exp(-14 * dt));
        krok.y = 0; float szybkosc = krok.magnitude / dt; p.chod.predkosc = Mathf.Lerp(p.chod.predkosc, szybkosc, 1 - Mathf.Exp(-8 * dt));
        Vector3 patrz = uwaga ? -wzgl.normalized + k : szybkosc > .3f ? krok : k; p.transform.SetPositionAndRotation(nowe, Quaternion.Slerp(p.transform.rotation, Quaternion.LookRotation(patrz.sqrMagnitude > .001f ? patrz : k), 1 - Mathf.Exp(-5 * dt)));
    }
}
