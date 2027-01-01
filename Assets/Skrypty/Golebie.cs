using UnityEngine;

/// <summary>Stada gołębi: dziobią na chodniku, a gdy ktoś podejdzie albo podjedzie, zrywają się do lotu i po chwili wracają.</summary>
public class Golebie : MonoBehaviour
{
    public Rower rower; public Pieszy pieszy; public TextAsset json; public Mesh tulow, skrzydlo; public Material material;
    const int WStadzie = 9; const float Widac = 80; enum Stan { Chodzi, Leci, Nie_ma, Wraca }
    class Ptak { public Vector3 p, v, dom; public float kat, czas, dziob, faza, odcien; public Stan stan; }
    class Stado { public Vector3 srodek; public Ptak[] ptaki; public bool wysokosc; }
    Stado[] stada; Matrix4x4[] ciala, lewe, prawe; Vector4[] kolory; MaterialPropertyBlock blok; public int Zerwane { get; private set; }

    void Start()
    {
        var d = DaneZycia.Wczytaj(json).golebie; stada = new Stado[d.Length / 2]; ciala = new Matrix4x4[WStadzie]; lewe = new Matrix4x4[WStadzie]; prawe = new Matrix4x4[WStadzie];
        for (int i = 0; i < stada.Length; i++)
        {
            var s = stada[i] = new Stado { srodek = DaneZycia.NaZiemi(d, i), ptaki = new Ptak[WStadzie] };
            for (int k = 0; k < WStadzie; k++) { var o = Random.insideUnitCircle * 2.6f; var p = DaneZycia.NaZiemi(s.srodek + new Vector3(o.x, 0, o.y)); s.ptaki[k] = new Ptak { p = p, dom = p, kat = Random.value * 360, faza = Random.value * 9, czas = Random.value * 2 }; }
        }
        blok = new MaterialPropertyBlock(); blok.SetColor("_Kolor", Color.white);
    }

    public Vector3 Srodek(int i) => stada[i].srodek;

    void Update()
    {
        Vector3 ja = rower.Pieszo ? pieszy.transform.position : rower.transform.position; float v = (rower.Pieszo ? pieszy.Predkosc : rower.PredkoscLiniowa).magnitude, dt = Time.deltaTime, strach = v > 2.5f ? 5.5f : v > .5f ? 3 : 1.4f;
        foreach (var s in stada)
        {
            if ((s.srodek - ja).sqrMagnitude > Widac * Widac) continue;
            bool uciekaj = false; foreach (var p in s.ptaki) if (p.stan == Stan.Chodzi && (p.p - ja).sqrMagnitude < strach * strach) { uciekaj = true; break; }
            if (uciekaj) { Zerwane++; Dzwiek.Graj("trzepot", s.srodek + Vector3.up, .7f); }
            int n = 0;
            foreach (var p in s.ptaki) { if (uciekaj && p.stan == Stan.Chodzi) Zerwij(p, ja); Krok(p, ja, dt); if (p.stan != Stan.Nie_ma) Uloz(p, n++); }
            if (n == 0) continue;
            Graphics.DrawMeshInstanced(tulow, 0, material, ciala, n, blok, UnityEngine.Rendering.ShadowCastingMode.On); Graphics.DrawMeshInstanced(skrzydlo, 0, material, prawe, n, blok, UnityEngine.Rendering.ShadowCastingMode.Off); Graphics.DrawMeshInstanced(skrzydlo, 0, material, lewe, n, blok, UnityEngine.Rendering.ShadowCastingMode.Off);
        }
    }

    /// <summary>Huk zrywa wszystkie gołębie w okolicy.</summary>
    public void Sploszenie(Vector3 gdzie)
    {
        foreach (var s in stada) { if ((s.srodek - gdzie).sqrMagnitude > 45 * 45) continue; bool byly = false; foreach (var p in s.ptaki) if (p.stan == Stan.Chodzi) { Zerwij(p, gdzie); byly = true; } if (byly) { Zerwane++; Dzwiek.Graj("trzepot", s.srodek + Vector3.up, .7f); } }
    }

    static void Zerwij(Ptak p, Vector3 ja)
    {
        Vector3 od = p.p - ja; od.y = 0; od = Quaternion.Euler(0, Random.Range(-45, 45f), 0) * od.normalized; p.v = od * Random.Range(3.5f, 5.5f) + Vector3.up * Random.Range(2.6f, 4); p.stan = Stan.Leci; p.czas = Random.Range(4.5f, 6);
    }

    static void Krok(Ptak p, Vector3 ja, float dt)
    {
        p.czas -= dt; p.faza += dt;
        if (p.stan == Stan.Chodzi)
        {
            // Na zmianę: parę kroków, dziobanie, stanie
            p.dziob = Mathf.MoveTowards(p.dziob, Mathf.PerlinNoise(p.faza * .5f, p.dom.x) > .52f ? Mathf.Max(0, Mathf.Sin(p.faza * 9)) : 0, dt * 7);
            if (p.czas < 0) { p.czas = Random.Range(.8f, 3); p.v = Random.value < .55f ? Quaternion.Euler(0, Random.value * 360, 0) * Vector3.forward * .28f : Vector3.zero; if ((p.p - p.dom).sqrMagnitude > 2.5f) p.v = (p.dom - p.p).normalized * .3f; p.v.y = 0; }
            if (p.v.sqrMagnitude > .01f) { p.kat = Mathf.LerpAngle(p.kat, Mathf.Atan2(p.v.x, p.v.z) * Mathf.Rad2Deg, 6 * dt); if (p.dziob < .1f) p.p += p.v * dt; }
        }
        else if (p.stan == Stan.Leci)
        {
            p.v = Quaternion.Euler(0, 22 * dt, 0) * p.v + Vector3.up * (.4f * dt); p.v += new Vector3(p.v.x, 0, p.v.z).normalized * (2.2f * dt); p.p += p.v * dt; p.kat = Mathf.Atan2(p.v.x, p.v.z) * Mathf.Rad2Deg; p.dziob = 0;
            if (p.czas < 0) { p.stan = Stan.Nie_ma; p.czas = Random.Range(14, 20f); }
        }
        else if (p.stan == Stan.Nie_ma) { if (p.czas < 0 && (p.dom - ja).sqrMagnitude > 200) { p.stan = Stan.Wraca; var o = Quaternion.Euler(0, Random.value * 360, 0) * Vector3.forward; p.p = p.dom + o * 26 + Vector3.up * 13; } }
        else
        {
            Vector3 d = p.dom - p.p; float l = d.magnitude; if (l < .12f) { p.stan = Stan.Chodzi; p.p = p.dom; p.v = Vector3.zero; p.czas = 1; return; }
            p.v = d / l * Mathf.Clamp(l * 1.6f, .9f, 7); p.p += p.v * dt; p.kat = Mathf.Atan2(p.v.x, p.v.z) * Mathf.Rad2Deg;
        }
    }

    void Uloz(Ptak p, int n)
    {
        bool lot = p.stan != Stan.Chodzi; float macha = lot ? Mathf.Sin(p.faza * 46) * 52 + 12 : 0, idzie = !lot && p.v.sqrMagnitude > .01f ? Mathf.Abs(Mathf.Sin(p.faza * 13)) * .008f : 0;
        var c = Matrix4x4.TRS(p.p + Vector3.up * idzie, Quaternion.Euler(lot ? -Mathf.Clamp(p.v.y * 5, -18, 22) : p.dziob * 48, p.kat, 0), Vector3.one * 1.15f); ciala[n] = c;
        // Złożone skrzydło leży wzdłuż ciała, rozłożone wystaje w bok
        Matrix4x4 S(float zn) => c * Matrix4x4.TRS(new Vector3(zn * .035f, .125f, .025f), lot ? Quaternion.Euler(0, 0, zn * macha) : Quaternion.Euler(0, 0, -zn * 72), new Vector3(zn * (lot ? 1 : .27f), 1, lot ? 1 : 1.25f));
        prawe[n] = S(1); lewe[n] = S(-1);
    }
}
