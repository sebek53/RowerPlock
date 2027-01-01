using System.Collections.Generic;
using UnityEngine;

/// <summary>Rysuje zaparkowane auta grupami: z bliska pełny model, dalej prostszy. Kolizje są w siatce osiedla.</summary>
public class Parking : MonoBehaviour
{
    public Mesh[] modele; public Material material;    // modele: typ * 3 + poziom szczegółów
    const int Poziomy = 3, NaRaz = 250;
    struct Auto { public Matrix4x4 m; public Vector3 p; public Vector4 kolor; public int typ; }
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
            auta[i] = new Auto { p = p, typ = (int)d[k + 4], m = Matrix4x4.TRS(p, Quaternion.Euler(0, d[k + 3], 0), Vector3.one), kolor = Lakier(d[k + 5], d[k + 6], d[k + 7]) };
        }
    }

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
            if ((auta[i].p - p).sqrMagnitude > 36) continue; var b = modele[auta[i].typ * Poziomy].bounds; b.Expand(2 * zapas); if (!b.Contains(auta[i].m.inverse.MultiplyPoint3x4(p))) continue;
            alarm = i; alarmDo = Time.time + 7; return true;
        }
        return false;
    }
    void Update() { if (alarm < 0 || Time.time < sygnal) return; if (Time.time > alarmDo) { alarm = -1; return; } sygnal = Time.time + .8f; Dzwiek.Graj("klakson", auta[alarm].p + Vector3.up, .5f, 1.25f); }

    void LateUpdate()
    {
        GeometryUtility.CalculateFrustumPlanes(kam, stozek);
        Vector3 oko = kam.transform.position; float wsp = Jakosc.Teraz.drzewa, dal = Mathf.Min(kam.farClipPlane, 420 * wsp);
        for (int i = 0; i < auta.Length; i++)
        {
            ref var a = ref auta[i]; float odl = (a.p - oko).magnitude; if (odl > dal || !Widac(a.p + Vector3.up * .8f)) continue;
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
