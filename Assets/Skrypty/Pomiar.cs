using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Pomiar płynności do testów: adres gry z „pomiar=1” albo opcja -pomiar.
/// Co 2 sekundy wypisuje, jak równe są klatki i jak bardzo drżą widok i pojazd. Zwykły gracz go nie uruchamia.
/// </summary>
[DefaultExecutionOrder(300)]
public class Pomiar : MonoBehaviour
{
    Camera kam; Gra gra; float od, katStart; readonly List<float> klatki = new List<float>();
    readonly Drzenie obrot = new Drzenie(), kadrX = new Drzenie(), kadrY = new Drzenie(), przechyl = new Drzenie(), wysokosc = new Drzenie(), pochyl = new Drzenie();

    /// <summary>Drżenie to odchyłka od gładkiego ruchu: o ile środkowa z trzech klatek odstaje od prostej między sąsiednimi.</summary>
    class Drzenie
    {
        float a, b, ta, tb, suma, max; int n, ile;
        public void Dodaj(float x, float t, bool kat = false)
        {
            if (kat && n > 0) x = b + Mathf.DeltaAngle(b, x);
            if (n++ >= 2) { float e = Mathf.Abs(b - Mathf.Lerp(a, x, (tb - ta) / Mathf.Max(1e-5f, t - ta))); suma += e * e; max = Mathf.Max(max, e); ile++; }
            a = b; ta = tb; b = x; tb = t;
        }
        public string Wynik(string f) { string w = $"{Mathf.Sqrt(suma / Mathf.Max(1, ile)).ToString(f)}/{max.ToString(f)}"; suma = max = 0; ile = 0; return w; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Wlacz()
    {
        if (!(Application.absoluteURL ?? "").Contains("pomiar=1") && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pomiar") < 0) return;
        new GameObject("Pomiar").AddComponent<Pomiar>(); Debug.Log($"[POMIAR] karta {SystemInfo.graphicsDeviceName}, ekran {Screen.width}x{Screen.height}");
    }

    void LateUpdate()
    {
        if (!kam) { kam = Camera.main; gra = FindAnyObjectByType<Gra>(); katStart = kam.transform.eulerAngles.y; }
        if (gra.jakosc.Rozgrzewka) return;
        var r = gra.rower.transform; float t = Time.time; Vector3 e = kam.WorldToViewportPoint(r.position + Vector3.up * .8f), o = r.eulerAngles;
        klatki.Add(Time.unscaledDeltaTime * 1000);
        obrot.Dodaj(kam.transform.eulerAngles.y, t, true); kadrX.Dodaj(e.x * 1000, t); kadrY.Dodaj(e.y * 1000, t);      // kadr w tysięcznych częściach ekranu
        przechyl.Dodaj(o.z, t, true); pochyl.Dodaj(o.x, t, true); wysokosc.Dodaj(r.position.y * 1000, t);
        if (Time.unscaledTime - od < 2) return; od = Time.unscaledTime;
        klatki.Sort(); int n = klatki.Count; float kat = kam.transform.eulerAngles.y;
        Debug.Log($"[POMIAR] {(gra.Menu ? "menu" : "jazda")} {Jakosc.Teraz.nazwa} v={gra.rower.Predkosc:0.0} klatka {klatki[n / 20]:0.0}/{klatki[n / 2]:0.0}/{klatki[n * 19 / 20]:0.0} ms, max {klatki[n - 1]:0} | widok obrócony {Mathf.DeltaAngle(katStart, kat):0} st. | drżenie śr./max: obrót {obrot.Wynik("0.00")} kadr {kadrX.Wynik("0.0")} {kadrY.Wynik("0.0")} przechył {przechyl.Wynik("0.00")} pochył {pochyl.Wynik("0.00")} wys {wysokosc.Wynik("0.0")} mm");
        katStart = kat; klatki.Clear();
        if (++okno % 3 == 1) Debug.Log("[POMIAR] widoczne: " + string.Join(", ", FindObjectsByType<Renderer>().Where(x => x.isVisible).GroupBy(Nazwa).OrderByDescending(g => g.Count()).Take(25).Select(g => $"{g.Key} {g.Count()}")));
    }
    int okno;

    /// <summary>Główny obiekt i pierwszy człon nazwy części, żeby było widać, co mnoży rysowanie.</summary>
    static string Nazwa(Renderer r) => r.transform.root.name.TrimEnd("0123456789".ToCharArray()) + "/" + r.name.Split('_', '.')[0] + (r is SkinnedMeshRenderer ? "*" : "");
}
