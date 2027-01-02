using System.Collections.Generic;
using UnityEngine;

/// <summary>Rysuje zaparkowane auta grupami: z bliska pełny model, dalej prostszy. Każde ma własną kolizję, bo można do niego wsiąść i odjechać.</summary>
public class Parking : MonoBehaviour
{
    public Mesh[] modele; public Material material;    // modele: typ * 3 + poziom szczegółów
    const int Poziomy = 3, NaRaz = 250;
    struct Auto { public Matrix4x4 m; public Vector3 p; public Vector4 kolor; public int typ, lakier; public bool zabrane; public Transform bryla; }
    class Wiadro { public readonly Matrix4x4[] m = new Matrix4x4[NaRaz]; public readonly Vector4[] k = new Vector4[NaRaz]; public int n; }
    Auto[] auta; Wiadro[] wiadra; Camera kam; MaterialPropertyBlock blok; readonly Plane[] stozek = new Plane[6];
    public static readonly int Kolor = Shader.PropertyToID("_Kolor");

    void Start()
    {
        kam = Camera.main; blok = new MaterialPropertyBlock(); wiadra = new Wiadro[modele.Length]; for (int i = 0; i < wiadra.Length; i++) wiadra[i] = new Wiadro();
        float[] d = Otoczenie.Dane.parking; auta = new Auto[d.Length / 8];
        for (int i = 0; i < auta.Length; i++)
        {
            int k = i * 8; var p = new Vector3(d[k], d[k + 1], d[k + 2]);
            // Co któreś auto jest zielone: wolno je wypożyczyć, reszta ma właścicieli
            var q = NaStoku(ref p, d[k + 3]); bool naMinuty = i % CoIle == 7; Color kolor = naMinuty ? Samochod.Lakiery[Samochod.NaMinuty] : Lakier(d[k + 5], d[k + 6], d[k + 7]);
            auta[i] = new Auto { p = p, typ = (int)d[k + 4], m = Matrix4x4.TRS(p, q, Vector3.one), kolor = kolor, lakier = naMinuty ? Samochod.NaMinuty : Podobny(kolor), bryla = Bryla((int)d[k + 4], p, q) };
        }
    }
    const int CoIle = 12;

    /// <summary>Auto stoi na wszystkich kołach: pochyla się tak jak ulica pod nim. Zmienia też wysokość na średnią spod osi.</summary>
    static Quaternion NaStoku(ref Vector3 p, float kat)
    {
        const float Os = 1.3f, Bok = .75f; var d = Otoczenie.Dane; Vector3 przod = Quaternion.Euler(0, kat, 0) * Vector3.forward, bok = new Vector3(przod.z, 0, -przod.x);
        float H(Vector3 q) => d.Teren(q.x, q.z);
        float a = H(p + przod * Os), b = H(p - przod * Os), c = H(p + bok * Bok), e = H(p - bok * Bok); p.y += (a + b) / 2 - H(p);
        Vector3 wzdluz = przod * (2 * Os) + Vector3.up * (a - b), wszerz = bok * (2 * Bok) + Vector3.up * (c - e); return Quaternion.LookRotation(wzdluz, Vector3.Cross(wzdluz, wszerz));
    }

    static int Podobny(Color k) { int naj = 0; float d = 9; for (int i = 0; i < Samochod.NaMinuty; i++) { Vector4 r = Samochod.Lakiery[i] - k; r.w = 0; if (r.sqrMagnitude < d) { d = r.sqrMagnitude; naj = i; } } return naj; }

    /// <summary>Kolizja zaparkowanego auta: nadwozie i kabina.</summary>
    Transform Bryla(int typ, Vector3 p, Quaternion q)
    {
        var g = new GameObject("Kolizja_auta").transform; g.SetParent(transform); g.SetPositionAndRotation(p, q); var b = modele[typ * Poziomy].bounds;
        void Pudlo(float y0, float y1, float z, float w, float l) { var c = g.gameObject.AddComponent<BoxCollider>(); c.center = new Vector3(0, (y0 + y1) / 2, z); c.size = new Vector3(w, y1 - y0, l); }
        Pudlo(.1f, .88f, b.center.z, 1.78f, b.size.z - .1f); Pudlo(.88f, b.max.y - .03f, b.center.z - .35f, 1.4f, b.size.z * .52f); return g;
    }

    // ------------------------------------------------------------ wsiadanie

    /// <summary>Numer auta, przy którym stoi gracz, albo -1.</summary>
    public int Obok(Vector3 p)
    {
        int naj = -1; float ocena = 1.1f; if (auta == null) return -1;
        for (int i = 0; i < auta.Length; i++)
        {
            if (auta[i].zabrane || (auta[i].p - p).sqrMagnitude > 12) continue; Vector3 l = auta[i].m.inverse.MultiplyPoint3x4(p); var b = modele[auta[i].typ * Poziomy].bounds; if (Mathf.Abs(l.y) > 1.2f) continue;
            float d = new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - .9f), Mathf.Max(0, Mathf.Abs(l.z - b.center.z) - b.extents.z * .6f)).magnitude; if (d < ocena) { ocena = d; naj = i; }
        }
        return naj;
    }
    public int Ile => auta.Length;
    public Vector3 Miejsce(int i) => auta[i].p; public Quaternion Obrot(int i) => auta[i].m.rotation; public int Typ(int i) => auta[i].typ; public int Kolor16(int i) => auta[i].lakier; public bool NaMinuty(int i) => auta[i].lakier == Samochod.NaMinuty;
    public void Zabierz(int i) { auta[i].zabrane = true; auta[i].bryla.gameObject.SetActive(false); }
    /// <summary>Gracz zostawia auto tam, gdzie wysiadł.</summary>
    public void Odstaw(int i, Vector3 p, Quaternion q) { ref var a = ref auta[i]; a.zabrane = false; a.p = p; a.m = Matrix4x4.TRS(p, q, Vector3.one); a.kolor = Samochod.Lakiery[a.lakier]; a.bryla.SetPositionAndRotation(p, q); a.bryla.gameObject.SetActive(true); }
    /// <summary>Właściciel zapomniał wyłączyć alarm.</summary>
    public void Wyj(Vector3 p) { dzwiekSkad = p; alarm = -2; alarmDo = Time.time + 4; } Vector3 dzwiekSkad;

    /// <summary>Zdjęcie z góry wybiela lakier odbiciem nieba, więc wyraźne barwy dostają z powrotem nasycenie.</summary>
    static Color Lakier(float r, float g, float b)
    {
        Color.RGBToHSV(new Color(r / 255, g / 255, b / 255), out float h, out float s, out float v); bool barwny = s > .16f;
        return Color.HSVToRGB(h, barwny ? Mathf.Min(.9f, s * 1.9f) : s * .5f, barwny ? v * .72f : v).linear;
    }

    int alarm = -1; float alarmDo, sygnal;

    /// <summary>Zaparkowane auto w tym miejscu włącza alarm. Zwraca false, gdy żadne tu nie stoi.</summary>
    public bool Alarm(Vector3 p, float zapas = .15f)
    {
        for (int i = 0; i < auta.Length; i++)
        {
            if (auta[i].zabrane || (auta[i].p - p).sqrMagnitude > 36) continue; var b = modele[auta[i].typ * Poziomy].bounds; b.Expand(2 * zapas); if (!b.Contains(auta[i].m.inverse.MultiplyPoint3x4(p))) continue;
            alarm = i; alarmDo = Time.time + 7; return true;
        }
        return false;
    }
    void Update() { if (alarm == -1 || Time.time < sygnal) return; if (Time.time > alarmDo) { alarm = -1; return; } sygnal = Time.time + .8f; Dzwiek.Graj("klakson", (alarm < 0 ? dzwiekSkad : auta[alarm].p) + Vector3.up, .5f, 1.25f); }

    void LateUpdate()
    {
        GeometryUtility.CalculateFrustumPlanes(kam, stozek);
        Vector3 oko = kam.transform.position; float wsp = Jakosc.Teraz.drzewa, dal = Mathf.Min(kam.farClipPlane, 420 * wsp);
        for (int i = 0; i < auta.Length; i++)
        {
            ref var a = ref auta[i]; if (a.zabrane) continue; float odl = (a.p - oko).magnitude; if (odl > dal || !Widac(a.p + Vector3.up * .8f)) continue;
            int w = a.typ * Poziomy + (odl < 20 * wsp ? 0 : odl < 60 * wsp ? 1 : 2); var x = wiadra[w];
            x.m[x.n] = a.m; x.k[x.n] = a.kolor; if (++x.n == NaRaz) Rysuj(w);
        }
        for (int w = 0; w < wiadra.Length; w++) Rysuj(w);
    }

    bool Widac(Vector3 p) { for (int i = 0; i < 6; i++) if (stozek[i].GetDistanceToPoint(p) < -3.5f) return false; return true; }

    void Rysuj(int w)
    {
        var x = wiadra[w]; if (x.n == 0) return;
        blok.Clear(); blok.SetVectorArray(Kolor, x.k);
        Graphics.DrawMeshInstanced(modele[w], 0, material, x.m, x.n, blok, w % Poziomy < 2 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off, true, 0, null, UnityEngine.Rendering.LightProbeUsage.Off);
        x.n = 0;
    }
}
