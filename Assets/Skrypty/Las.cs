using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drzewa i krzewy z ortofotomapy, rysowane instancjami z trzema poziomami szczegółów.
/// Pnie mają kolizję tylko w pobliżu gracza.
/// </summary>
[DefaultExecutionOrder(110)]
public class Las : MonoBehaviour
{
    const int Gatunki = 5, Poziomy = 3, Krzew = 4, NaRaz = 1023, IlePni = 40;
    public Mesh[] lisc, pien;                          // [gatunek * 3 + poziom]; krzew nie ma pnia
    public Material liscie, igly, kora;
    public float[] dodatkowe;                          // drzewa z góry za skateparkiem, ten sam układ co w danych

    struct Drzewo { public Vector3 p; public float r; public int gat; public Matrix4x4 m; public Vector4 kolor; }
    Drzewo[] drzewa;
    class Wiadro { public readonly Matrix4x4[] m = new Matrix4x4[NaRaz]; public readonly Vector4[] k = new Vector4[NaRaz]; public int n; }
    readonly Wiadro[] wiadra = new Wiadro[Gatunki * Poziomy];
    readonly Plane[] stozek = new Plane[6]; readonly List<CapsuleCollider> pnie = new List<CapsuleCollider>();
    MaterialPropertyBlock blok; Camera kam; Transform gracz; Rower rower; float czasPni;
    static readonly int Kolor = Shader.PropertyToID("_Kolor");

    void Start()
    {
        kam = Camera.main; rower = GetComponent<Otoczenie>().gracz; gracz = rower.transform; blok = new MaterialPropertyBlock();
        for (int i = 0; i < wiadra.Length; i++) wiadra[i] = new Wiadro();
        var d = new List<float>(Otoczenie.Dane.drzewa); if (dodatkowe != null) d.AddRange(dodatkowe);
        drzewa = new Drzewo[d.Count / 8];
        for (int i = 0; i < drzewa.Length; i++)
        {
            int k = i * 8; float r = d[k + 3]; int gat = (int)d[k + 4]; float los = Mathf.Repeat(d[k] * 12.99f + d[k + 2] * 78.23f, 1);
            // Wysokość rośnie wolniej niż korona
            float s = gat == Krzew ? r : r / 3f, w = gat == Krzew ? Mathf.Clamp(r, .5f, 1.6f) : Mathf.Pow(s, .6f) * (.88f + .24f * los);
            var kol = new Color(d[k + 5] / 255f, d[k + 6] / 255f, d[k + 7] / 255f).linear;
            var p = new Vector3(d[k], d[k + 1], d[k + 2]);
            drzewa[i] = new Drzewo { p = p, r = Mathf.Max(r, gat == Krzew ? 1 : 5 * w), gat = gat, m = Matrix4x4.TRS(p, Quaternion.Euler(0, los * 360, 0), new Vector3(s, w, s)), kolor = kol };
        }
        for (int i = 0; i < IlePni; i++)
        {
            var c = new GameObject("Pien").AddComponent<CapsuleCollider>(); c.transform.SetParent(transform); c.enabled = false; pnie.Add(c);
        }
    }

    // Wymiary wzorów z Narzedzia/osiedle.py: wysokość i promień korony
    static readonly float[] WysWzoru = { 8.5f, 7.4f, 10.5f, 10 }, PromWzoru = { 3, 3.2f, 2.4f, 2.5f };

    /// <summary>Drzewo, na które da się wejść: środek pnia przy ziemi i jak wysoko można się wspiąć.</summary>
    public class Pien
    {
        public Vector3 p; public float szczyt; internal float skala, wys, sk;
        /// <summary>Grubość pnia na danej wysokości nad ziemią.</summary>
        public float Promien(float h) { float u = h / wys; return skala * (u < .45f ? Mathf.Lerp(.17f * sk + .04f, .10f * sk + .02f, u / .45f) : Mathf.Lerp(.10f * sk + .02f, .03f, (u - .45f) / .4f)); }
    }

    /// <summary>Do testów: duże drzewo najbliżej miejsca.</summary>
    public Vector3 Duze(Vector3 g) { Vector3 w = g; float b = float.MaxValue; foreach (var d in drzewa) { float o = (d.p - g).sqrMagnitude; if (d.gat == 0 && WysWzoru[0] * d.m.lossyScale.y > 8 && o < b) { b = o; w = d.p; } } return w; }

    /// <summary>Najbliższy pień w zasięgu ręki albo null. Młode drzewka są za cienkie.</summary>
    public Pien Obok(Vector3 g, float zasieg)
    {
        Pien naj = null; float blisko = zasieg;
        foreach (var d in drzewa)
        {
            float dx = d.p.x - g.x, dz = d.p.z - g.z; if (d.gat == Krzew || Mathf.Abs(dx) > 2 || Mathf.Abs(dz) > 2 || Mathf.Abs(d.p.y - g.y) > 1.2f) continue;
            Vector3 s = d.m.lossyScale; float wys = WysWzoru[d.gat] * s.y; if (wys < 4.5f) continue;
            var x = new Pien { p = d.p, skala = s.x, wys = wys, sk = PromWzoru[d.gat] / 3, szczyt = Mathf.Min(wys * .6f, 7) }; float odl = Mathf.Sqrt(dx * dx + dz * dz) - x.Promien(.5f); if (odl < blisko) { blisko = odl; naj = x; }
        }
        return naj;
    }

    void LateUpdate()
    {
        if ((czasPni -= Time.deltaTime) < 0) { czasPni = .2f; UstawPnie(); }
        GeometryUtility.CalculateFrustumPlanes(kam, stozek);
        Vector3 oko = kam.transform.position; float dal = kam.farClipPlane, wsp = Jakosc.Teraz.drzewa;
        for (int i = 0; i < drzewa.Length; i++)
        {
            ref var d = ref drzewa[i];
            float odl = (d.p - oko).magnitude;
            if (odl > (d.gat == Krzew ? 220 * wsp : dal)) continue;
            // Blisko rysuj także drzewa za plecami, bo rzucają cień w kadr
            if (odl > (Jakosc.Teraz.cienie > 0 ? 45 : 12) && !Widac(d.p + Vector3.up * d.r * .8f, d.r * 1.6f)) continue;
            int lod = odl < 38 * wsp ? 0 : odl < 120 * wsp ? 1 : 2, w = d.gat * Poziomy + lod; var x = wiadra[w];
            x.m[x.n] = d.m; x.k[x.n] = d.kolor; if (++x.n == NaRaz) Rysuj(w);
        }
        for (int w = 0; w < wiadra.Length; w++) Rysuj(w);
    }

    bool Widac(Vector3 p, float r)
    {
        for (int i = 0; i < 6; i++) if (stozek[i].GetDistanceToPoint(p) < -r) return false;
        return true;
    }

    void Rysuj(int w)
    {
        var x = wiadra[w]; if (x.n == 0) return;
        var cien = w % Poziomy < 2 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        blok.Clear(); blok.SetVectorArray(Kolor, x.k);
        Graphics.DrawMeshInstanced(lisc[w], 0, w / Poziomy == 3 ? igly : liscie, x.m, x.n, blok, cien, true, 0, null, UnityEngine.Rendering.LightProbeUsage.Off);
        if (pien[w]) Graphics.DrawMeshInstanced(pien[w], 0, kora, x.m, x.n, null, cien, true, 0, null, UnityEngine.Rendering.LightProbeUsage.Off);
        x.n = 0;
    }

    /// <summary>Przenosi kapsuły na pnie stojące najbliżej gracza.</summary>
    void UstawPnie()
    {
        int n = 0; Vector3 g = rower.Pieszo ? kam.transform.position : gracz.position;       // kamera idzie tuż za pieszym
        for (int i = 0; i < drzewa.Length && n < IlePni; i++)
        {
            ref var d = ref drzewa[i]; if (d.gat == Krzew) continue;
            float dx = d.p.x - g.x, dz = d.p.z - g.z; if (dx * dx + dz * dz > 625) continue;
            var c = pnie[n++]; c.transform.position = d.p; c.height = 5; c.center = Vector3.up * 2; c.radius = .14f * d.m.lossyScale.x + .02f; c.enabled = true;
        }
        for (; n < IlePni; n++) pnie[n].enabled = false;
    }
}
