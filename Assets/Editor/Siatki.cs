using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Zasobnik na siatki osiedla. Zapis binarny, bo tekstowy miałby setki megabajtów.</summary>
[PreferBinarySerialization]
public class Siatki : ScriptableObject
{
    const string Plik = "Assets/Generowane/osiedle.asset";

    /// <summary>Czyta osiedle.bytes z Blendera i zapisuje siatki jako zasoby Unity.</summary>
    public static Dictionary<string, Mesh> Wczytaj(string sciezka)
    {
        var w = new Dictionary<string, Mesh>(); Directory.CreateDirectory("Assets/Generowane"); AssetDatabase.DeleteAsset(Plik);
        var zas = CreateInstance<Siatki>(); AssetDatabase.CreateAsset(zas, Plik);
        using (var r = new BinaryReader(File.OpenRead(sciezka)))
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                string nazwa = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())); int nv = r.ReadInt32(), ni = r.ReadInt32(), rodzaj = r.ReadInt32();
                var m = new Mesh { name = nazwa, indexFormat = nv > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                var poz = Wektory(r, nv);
                var normalne = rodzaj > 0 ? Wektory(r, nv) : null; float[] uv = null;
                if (rodzaj == 2) { uv = new float[nv * 2]; for (int i = 0; i < uv.Length; i++) uv[i] = r.ReadSingle(); }
                var kol = rodzaj > 0 ? r.ReadBytes(nv * 4) : null; var ind = new int[ni]; for (int i = 0; i < ni; i++) ind[i] = r.ReadInt32();
                for (int i = 0; i < ni; i += 3) (ind[i + 1], ind[i + 2]) = (ind[i + 2], ind[i + 1]);      // Unity: przód trójkąta zgodnie z zegarem, Blender odwrotnie
                Zloz(m, poz, normalne, uv, kol); m.SetTriangles(ind, 0, true); m.RecalculateBounds();
                if (rodzaj > 0) { MeshUtility.Optimize(m); m.UploadMeshData(false); }
                AssetDatabase.AddObjectToAsset(m, zas); w[nazwa] = m;
            }
        AssetDatabase.SaveAssets(); return w;
    }

    public static void Dodaj(Mesh m) { AssetDatabase.AddObjectToAsset(m, Plik); AssetDatabase.SaveAssets(); }

    static Vector3[] Wektory(BinaryReader r, int n)
    {
        var w = new Vector3[n]; for (int i = 0; i < n; i++) w[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return w;
    }

    /// <summary>Układa wierzchołki w zwartej postaci: 20 bajtów (24 z UV) zamiast 28 lub 36.</summary>
    static void Zloz(Mesh m, Vector3[] p, Vector3[] n, float[] uv, byte[] k)
    {
        if (n == null) { m.SetVertices(p); return; }
        var op = new List<VertexAttributeDescriptor> { new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4) };
        if (uv != null) op.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2));
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
        {
            for (int i = 0; i < p.Length; i++)
            {
                w.Write(p[i].x); w.Write(p[i].y); w.Write(p[i].z);
                for (int j = 0; j < 3; j++) w.Write((sbyte)Mathf.RoundToInt(Mathf.Clamp(n[i][j], -1, 1) * 127)); w.Write((sbyte)0);
                w.Write(k, i * 4, 4);
                if (uv != null) { w.Write(Mathf.FloatToHalf(uv[2 * i])); w.Write(Mathf.FloatToHalf(uv[2 * i + 1])); }
            }
            m.SetVertexBufferParams(p.Length, op.ToArray()); m.SetVertexBufferData(ms.ToArray(), 0, 0, (int)ms.Length);
        }
    }

    /// <summary>Kępka trawy: dwadzieścia sześć cienkich, wygiętych źdźbeł; czerwień wierzchołka to wysokość na źdźble.</summary>
    public static Mesh Kepka()
    {
        var los = new System.Random(3); var b = new Budowniczy();
        for (int i = 0; i < 26; i++) b.Zdzblo(los, new Vector3(L(los, -.23f, .23f), 0, L(los, -.23f, .23f)), L(los, .05f, .18f), L(los, .0035f, .0075f), L(los, .03f, .10f));
        return b.Siatka("Kepka");
    }

    /// <summary>Trzy kwiaty na łodygach: stokrotki i mlecz. Zieleń wierzchołka: 128 płatek biały, 255 żółty.</summary>
    public static Mesh Kwiaty()
    {
        var los = new System.Random(5); var b = new Budowniczy();
        for (int i = 0; i < 3; i++)
        {
            var o = new Vector3(L(los, -.18f, .18f), 0, L(los, -.18f, .18f)); float wys = L(los, .13f, .20f); bool mlecz = i == 2;
            b.Zdzblo(los, o, wys, .004f, 0); var gora = o + Vector3.up * wys;
            if (!mlecz) b.Platki(gora, .024f, 128, los);
            b.Platki(gora + Vector3.up * .004f, mlecz ? .022f : .009f, 255, los);
        }
        return b.Siatka("Kwiaty");
    }

    /// <summary>Piłka z gęstej siatki: łaty nożnej albo szwy koszykowej w kolorach wierzchołków.</summary>
    public static Mesh Pilka(bool doKosza)
    {
        float zl = (1 + Mathf.Sqrt(5)) / 2; var srodki = new List<Vector3>(); foreach (int a in new[] { -1, 1 }) foreach (int c in new[] { -1, 1 }) { srodki.Add(new Vector3(0, a, c * zl).normalized); srodki.Add(new Vector3(a, c * zl, 0).normalized); srodki.Add(new Vector3(c * zl, 0, a).normalized); }
        Color32 Barwa(Vector3 n)
        {
            if (doKosza)
            {
                // Dwa południki, równik i dwa boczne łuki
                float o = Mathf.Min(Mathf.Min(Mathf.Abs(n.x), Mathf.Abs(n.y)), Mathf.Min(Mathf.Abs(Vector3.Angle(n, Vector3.right) - 52), Mathf.Abs(Vector3.Angle(n, Vector3.left) - 52)) * Mathf.Deg2Rad);
                return o < .035f ? new Color32(28, 22, 20, 0) : new Color32(214, 104, 38, 60);
            }
            // Czarne pięciokąty, szare szwy między białymi sześciokątami
            float d1 = 9, d2 = 9; foreach (var s in srodki) { float d = Vector3.Angle(n, s) * Mathf.Deg2Rad; if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d; }
            return d1 < .36f ? new Color32(24, 24, 26, 128) : d2 - d1 < .035f ? new Color32(120, 120, 122, 128) : new Color32(240, 240, 238, 128);
        }
        return Kula(doKosza ? "Pilka_kosz" : "Pilka_noga", doKosza ? .12f : .11f, 48, 32, Barwa, n => 1);
    }

    /// <summary>Kanciasty kamień polny.</summary>
    public static Mesh Kamien() => Kula("Kamien", .05f, 9, 6, n => { byte s = (byte)(128 + 34 * Mathf.PerlinNoise(n.x * 3 + 9, n.y * 3 + n.z * 2 + 9)); return new Color32(s, (byte)(s - 5), (byte)(s - 12), 0); }, n => .72f + .5f * Mathf.PerlinNoise(n.x * 1.7f + 5, n.z * 1.7f + n.y + 5));

    static Mesh Kula(string nazwa, float r, int nu, int nv, System.Func<Vector3, Color32> barwa, System.Func<Vector3, float> ksztalt)
    {
        var v = new List<Vector3>(); var k = new List<Color32>(); var t = new List<int>();
        for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
        {
            float a = i % nu * 2 * Mathf.PI / nu, b = Mathf.PI * j / nv; var n = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a)); v.Add(n * (r * ksztalt(n))); k.Add(barwa(n));
            if (i == nu || j == nv) continue; int p = j * (nu + 1) + i; foreach (int x in new[] { p, p + 1, p + nu + 1, p + 1, p + nu + 2, p + nu + 1 }) t.Add(x);
        }
        var m = new Mesh { name = nazwa }; m.SetVertices(v); m.SetColors(k); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    /// <summary>Złoty kapsel z karbowanym brzegiem.</summary>
    public static Mesh Kapsel()
    {
        const int n = 84; var v = new List<Vector3>(); var k = new List<Color32>(); var t = new List<int>(); (float r, float y)[] obrys = { (0, .035f), (.15f, .035f), (.185f, .022f), (.215f, -.035f), (.200f, -.035f), (.170f, .010f), (0, .018f) };
        for (int j = 0; j < obrys.Length; j++) for (int i = 0; i <= n; i++)
        {
            float a = i * 2 * Mathf.PI / n, r = obrys[j].r * (j >= 2 && j <= 4 ? 1 + .045f * Mathf.Sign(Mathf.Sin(a * 21)) : 1); v.Add(new Vector3(Mathf.Cos(a) * r, obrys[j].y, Mathf.Sin(a) * r)); k.Add(new Color32(255, 255, 255, 255));
            if (i == n || j == obrys.Length - 1) continue; int p = j * (n + 1) + i; foreach (int x in new[] { p, p + 1, p + n + 1, p + 1, p + n + 2, p + n + 1 }) t.Add(x);
        }
        var m = new Mesh { name = "Kapsel" }; m.SetVertices(v); m.SetColors(k); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    /// <summary>Gołąb bez skrzydeł: obręcze od ogona do dzioba i dwie nogi. Alfa 0 daje matowe pióra.</summary>
    public static Mesh Golab()
    {
        var v = new List<Vector3>(); var k = new List<Color32>(); var t = new List<int>(); const int n = 12; Color32 K(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 0);
        (float z, float y, float rx, float ry, Color32 b)[] o = { (-.205f, .094f, .030f, .003f, K(48, 52, 60)), (-.165f, .098f, .030f, .008f, K(70, 76, 86)), (-.105f, .102f, .030f, .024f, K(120, 126, 138)), (-.05f, .098f, .046f, .044f, K(134, 140, 152)), (.01f, .096f, .054f, .052f, K(128, 134, 146)), (.055f, .106f, .046f, .047f, K(98, 104, 122)),
            (.083f, .132f, .029f, .030f, K(66, 104, 96)), (.093f, .162f, .021f, .022f, K(88, 72, 112)), (.104f, .182f, .021f, .021f, K(76, 84, 98)), (.120f, .184f, .015f, .015f, K(76, 84, 98)), (.127f, .181f, .006f, .006f, K(210, 205, 200)), (.146f, .175f, .0015f, .0015f, K(50, 46, 46)) };
        for (int j = 0; j < o.Length; j++) for (int i = 0; i <= n; i++)
        {
            float a = i * 2 * Mathf.PI / n; v.Add(new Vector3(Mathf.Cos(a) * o[j].rx, o[j].y + Mathf.Sin(a) * o[j].ry, o[j].z)); k.Add(o[j].b);
            if (i == n || j == o.Length - 1) continue; int p = j * (n + 1) + i; foreach (int x in new[] { p, p + 1, p + n + 1, p + 1, p + n + 2, p + n + 1 }) t.Add(x);
        }
        foreach (float zn in new[] { -1f, 1f })
        {
            // Noga: cienki trójkątny słupek
            int s = v.Count; for (int i = 0; i < 6; i++) { float a = i % 3 * 2.094f; v.Add(new Vector3(zn * .018f + Mathf.Cos(a) * .0035f, i < 3 ? 0 : .06f, .005f + Mathf.Sin(a) * .0035f)); k.Add(K(190, 84, 78)); }
            for (int i = 0; i < 3; i++) foreach (int x in new[] { i, i + 3, (i + 1) % 3, (i + 1) % 3, i + 3, (i + 1) % 3 + 3 }) t.Add(s + x);
        }
        var m = new Mesh { name = "Golab" }; m.SetVertices(v); m.SetColors(k); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    /// <summary>Rozłożone skrzydło w stronę +X, widoczne z obu stron.</summary>
    public static Mesh Skrzydlo()
    {
        (float x, float przod, float tyl)[] o = { (0, .055f, -.085f), (.09f, .070f, -.080f), (.18f, .060f, -.075f), (.27f, .010f, -.070f), (.33f, -.055f, -.075f) }; var v = new List<Vector3>(); var k = new List<Color32>(); var t = new List<int>();
        foreach (int strona in new[] { 1, -1 })
        {
            int s = v.Count; for (int i = 0; i < o.Length; i++) for (int j = 0; j < 4; j++) { float u = j / 3f; v.Add(new Vector3(o[i].x, .010f * Mathf.Sin(u * Mathf.PI) + strona * .001f, Mathf.Lerp(o[i].przod, o[i].tyl, u))); k.Add(j == 3 || i == 4 ? new Color32(52, 56, 64, 0) : j == 2 ? new Color32(96, 102, 112, 0) : new Color32(150, 156, 168, 0)); }
            for (int i = 0; i < o.Length - 1; i++) for (int j = 0; j < 3; j++) { int p = s + i * 4 + j; int[] q = { p, p + 4, p + 1, p + 1, p + 4, p + 5 }; if (strona < 0) System.Array.Reverse(q); t.AddRange(q); }
        }
        var m = new Mesh { name = "Skrzydlo" }; m.SetVertices(v); m.SetColors(k); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static float L(System.Random los, float a, float b) => a + (b - a) * (float)los.NextDouble();

    // ------------------------------------------------------------ studzienki, policja, bazy

    /// <summary>Bryła obrotowa z profilu (promień, wysokość, kolor); skala Z pozwala ją spłaszczyć.</summary>
    static void Obrot(List<Vector3> v, List<Color32> k, List<int> t, int n, float sz, Vector3 o, params (float r, float y, Color32 k)[] profil)
    {
        for (int j = 1; j < profil.Length; j++)
        {
            int s = v.Count; foreach (var q in new[] { profil[j - 1], profil[j] }) for (int i = 0; i <= n; i++) { float a = i * 2 * Mathf.PI / n; v.Add(o + new Vector3(Mathf.Cos(a) * q.r, q.y, Mathf.Sin(a) * q.r * sz)); k.Add(profil[j].k); }
            for (int i = 0; i < n; i++) foreach (int x in new[] { 0, 1, n + 1, 1, n + 2, n + 1 }) t.Add(s + i + x);
        }
    }

    static Mesh Gotowa(string nazwa, List<Vector3> v, List<Color32> k, List<int> t) { var m = new Mesh { name = nazwa }; m.SetVertices(v); m.SetColors(k); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m; }
    static Color32 B(int r, int g, int b, int a = 0) => new Color32((byte)r, (byte)g, (byte)b, (byte)a);

    /// <summary>Prostopadłościan o podanym środku, wymiarach i obrocie.</summary>
    static void Pudlo(List<Vector3> v, List<Color32> k, List<int> t, Vector3 c, Vector3 w, Color32 kol, Quaternion? obrot = null)
    {
        var q = obrot ?? Quaternion.identity; foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
        {
            Vector3 a = n.y != 0 ? Vector3.right : Vector3.up, b = Vector3.Cross(n, a); int s = v.Count;
            foreach (var (i, j) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { v.Add(c + q * Vector3.Scale(n + a * i + b * j, w / 2)); k.Add(kol); }
            foreach (int x in new[] { 0, 1, 2, 0, 2, 3 }) t.Add(s + x);
        }
    }

    /// <summary>Petarda: czerwona tulejka z paskiem i lontem.</summary>
    public static Mesh Petarda()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 c = B(190, 26, 22), z = B(226, 178, 52), g = B(70, 62, 52);
        Obrot(v, k, t, 12, 1, Vector3.zero, (0, .055f, g), (.018f, .055f, g), (.022f, .052f, c), (.022f, .02f, c), (.0225f, .02f, z), (.0225f, -.005f, z), (.022f, -.005f, c), (.022f, -.05f, c), (0, -.052f, g));
        Pudlo(v, k, t, new Vector3(0, .066f, 0), new Vector3(.005f, .026f, .005f), B(200, 190, 165)); return Gotowa("Petarda", v, k, t);
    }

    public static Mesh Telefon() { var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Pudlo(v, k, t, Vector3.zero, new Vector3(.012f, .15f, .072f), B(18, 19, 22, 90)); return Gotowa("Telefon", v, k, t); }

    /// <summary>Psia kupa: trzy zwężające się wałki ze szpicem.</summary>
    public static Mesh Kupa()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 a = B(74, 46, 24, 40), b = B(92, 60, 32, 50);
        foreach (var (r, y, x, kol) in new[] { (.062f, 0f, 0f, a), (.047f, .030f, .006f, b), (.031f, .056f, -.005f, a) }) Obrot(v, k, t, 12, .88f, new Vector3(x, y, x), (0, .034f, kol), (r * .62f, .033f, kol), (r * .95f, .022f, kol), (r, .012f, kol), (r * .9f, 0, kol));
        Obrot(v, k, t, 10, 1, new Vector3(0, .08f, 0), (0, .034f, b), (.008f, .02f, b), (.019f, 0, b)); return Gotowa("Kupa", v, k, t);
    }

    /// <summary>Kretowisko: nierówny kopczyk ziemi z grudkami.</summary>
    public static Mesh Kretowisko()
    {
        var los = new System.Random(8); var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 Z() { int j = los.Next(-12, 12); return B(112 + j, 84 + j, 58 + j); }
        Obrot(v, k, t, 16, 1, Vector3.zero, (0, .17f, Z()), (.07f, .155f, Z()), (.14f, .11f, Z()), (.20f, .055f, Z()), (.27f, .01f, Z()), (.31f, -.03f, Z()));
        for (int i = 0; i < v.Count; i++) { var p = v[i]; float s = 1 + .30f * (Mathf.PerlinNoise(p.x * 11 + 5, p.z * 11 + 5) - .5f); v[i] = new Vector3(p.x * s, p.y * s, p.z * s); }
        for (int i = 0; i < 26; i++) { float q = L(los, 0, 6.28f), r = L(los, .05f, .36f), w = L(los, .018f, .045f); Pudlo(v, k, t, new Vector3(Mathf.Cos(q) * r, Mathf.Max(.008f, .165f * (1 - r / .29f)), Mathf.Sin(q) * r), Vector3.one * w, Z(), Quaternion.Euler(L(los, 0, 90), L(los, 0, 90), 0)); }
        return Gotowa("Kretowisko", v, k, t);
    }

    /// <summary>Żeliwny właz z wypukłymi polami.</summary>
    public static Mesh Wlaz()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var z = B(74, 72, 70, 70); Obrot(v, k, t, 36, 1, Vector3.zero, (0, .018f, z), (.30f, .018f, z), (.305f, .026f, B(96, 94, 90, 90)), (.335f, .026f, B(96, 94, 90, 90)), (.335f, 0, z));
        for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++) { var p = new Vector3(i * .082f, .020f, j * .082f); if (p.x * p.x + p.z * p.z < .073f) Pudlo(v, k, t, p, new Vector3(.052f, .010f, .052f), B(92, 90, 86, 90), Quaternion.Euler(0, 45, 0)); }
        return Gotowa("Wlaz", v, k, t);
    }
    public static Mesh Obrecz() { var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Obrot(v, k, t, 36, 1, Vector3.zero, (.335f, .012f, B(120, 117, 110)), (.44f, .012f, B(128, 125, 118)), (.46f, -.01f, B(110, 107, 100))); return Gotowa("Obrecz", v, k, t); }
    public static Mesh Dziura() { var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Obrot(v, k, t, 36, 1, Vector3.zero, (0, .004f, B(4, 4, 5)), (.335f, .004f, B(4, 4, 5))); return Gotowa("Dziura", v, k, t); }
    public static Mesh Szczebel()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var z = B(150, 96, 60, 30); Pudlo(v, k, t, Vector3.zero, new Vector3(.42f, .03f, .03f), z); foreach (int i in new[] { -1, 1 }) { Pudlo(v, k, t, new Vector3(i * .2f, 0, .07f), new Vector3(.03f, .03f, .14f), z); Pudlo(v, k, t, new Vector3(i * .2f, 0, 0), new Vector3(.03f, .32f, .02f), z); }
        return Gotowa("Szczebel", v, k, t);
    }

    /// <summary>Policyjna czapka: otok, rozszerzony wierzch, daszek i orzełek. Środek otoku w zerze.</summary>
    public static Mesh Czapka()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 g = B(20, 27, 52), c = B(12, 14, 20, 120); const float sz = 1.18f;
        Obrot(v, k, t, 30, sz, Vector3.zero, (0, .100f, g), (.075f, .102f, g), (.128f, .082f, g), (.134f, .070f, g), (.106f, .034f, g), (.104f, .034f, B(92, 128, 190)), (.104f, -.008f, B(92, 128, 190)));
        // Daszek: łuk z przodu, lekko w dół
        int s = v.Count; const int n = 14; for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(25, 155, i / (float)n) * Mathf.Deg2Rad, w = .068f * Mathf.Sin(Mathf.PI * i / n); foreach (var (r, y) in new[] { (.102f, .002f), (.102f + w, .002f - w * .55f) }) { v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r * sz)); k.Add(c); } }
        for (int i = 0; i < n; i++) { int p = s + 2 * i; foreach (int x in new[] { 0, 2, 1, 1, 2, 3, 0, 1, 2, 1, 3, 2 }) t.Add(p + x); }
        Pudlo(v, k, t, new Vector3(0, .050f, .139f), new Vector3(.030f, .034f, .008f), B(214, 214, 220, 120), Quaternion.Euler(20, 0, 0)); return Gotowa("Czapka", v, k, t);
    }

    /// <summary>Belka świetlna na dachu: podstawa i dwa klosze osobno, bo klosze świecą na zmianę.</summary>
    public static Mesh Belka() { var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Pudlo(v, k, t, new Vector3(0, .03f, 0), new Vector3(1.10f, .05f, .20f), B(28, 29, 32, 80)); Pudlo(v, k, t, new Vector3(0, .085f, 0), new Vector3(.26f, .08f, .19f), B(210, 212, 216, 110)); return Gotowa("Belka", v, k, t); }
    public static Mesh Klosz() { var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Obrot(v, k, t, 14, 1, Vector3.zero, (0, .10f, B(30, 90, 255)), (.07f, .095f, B(30, 90, 255)), (.098f, .055f, B(30, 90, 255)), (.098f, 0, B(30, 90, 255))); for (int i = 0; i < v.Count; i++) v[i] = Vector3.Scale(v[i], new Vector3(2.05f, 1, 1)); return Gotowa("Klosz", v, k, t); }

    /// <summary>Niebieski pas na bokach auta: siatka punktów rzucona z boku na karoserię, więc przylega do blachy.</summary>
    public static Mesh Pas(Mesh auto, float y0, float y1, float z0, float z1)
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var g = new GameObject("Pomiar"); g.transform.position = new Vector3(0, -500, 0); var c = g.AddComponent<MeshCollider>(); c.sharedMesh = auto; Physics.SyncTransforms(); const int nz = 90, ny = 4; var kol = B(24, 70, 190, 128);
        foreach (int zn in new[] { -1, 1 })
        {
            var nr = new int[nz + 1, ny + 1]; for (int i = 0; i <= nz; i++) for (int j = 0; j <= ny; j++)
            {
                nr[i, j] = -1; var p = new Vector3(zn * 2, Mathf.Lerp(y0, y1, j / (float)ny), Mathf.Lerp(z0, z1, i / (float)nz)); if (!c.Raycast(new Ray(g.transform.position + p, Vector3.left * zn), out var h, 1.6f)) continue;
                var q = h.point - g.transform.position + Vector3.right * (zn * .006f); if (Mathf.Abs(q.x) < .74f) continue; nr[i, j] = v.Count; v.Add(q); k.Add(kol);      // nadkole jest głębiej, tam pasa nie ma
            }
            for (int i = 0; i < nz; i++) for (int j = 0; j < ny; j++)
            {
                int a = nr[i, j], b = nr[i + 1, j], d = nr[i, j + 1], e = nr[i + 1, j + 1]; if (a < 0 || b < 0 || d < 0 || e < 0 || Mathf.Abs(v[a].x - v[e].x) > .05f) continue;
                foreach (int x in zn > 0 ? new[] { a, d, b, b, d, e } : new[] { a, b, d, b, e, d }) t.Add(x);
            }
        }
        Object.DestroyImmediate(g); return Gotowa("Pas_policji", v, k, t);
    }

    /// <summary>Pęknięta szyba: ciemna dziurka i jasne, nierówne rysy w płaszczyźnie XY.</summary>
    public static Mesh Pekniecie()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var los = new System.Random(4); void Trojkat(Vector3 a, Vector3 b, Vector3 c, Color32 kol) { int s = v.Count; v.AddRange(new[] { a, b, c }); k.AddRange(new[] { kol, kol, kol }); var n = Vector3.Cross(b - a, c - a); foreach (int x in n.z > 0 ? new[] { 0, 1, 2 } : new[] { 0, 2, 1 }) t.Add(s + x); }
        Vector3 K(float a, float r, float z = 0) => new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z); const int n = 13; var kat = new float[n]; var dl = new float[n]; for (int i = 0; i < n; i++) { kat[i] = (i + L(los, -.3f, .3f)) * 2 * Mathf.PI / n; dl[i] = L(los, .13f, .32f); }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n; Trojkat(Vector3.forward * .002f, K(kat[i], .035f, .002f), K(kat[j], .035f, .002f), B(14, 16, 18)); float s = .0035f; Trojkat(K(kat[i] - s / .03f, .03f, .001f), K(kat[i] + s / .03f, .03f, .001f), K(kat[i], dl[i], .001f), B(235, 240, 244));
            float r = L(los, .07f, .12f); Vector3 a = K(kat[i], r), b = K(kat[j], r * L(los, .8f, 1.2f)), w = (a + b).normalized * .004f; Trojkat(a, b, b + w, B(220, 226, 230)); Trojkat(a, b + w, a + w, B(220, 226, 230));
        }
        return Gotowa("Pekniecie", v, k, t);
    }

    static Color32 Drewno(System.Random los) { int j = los.Next(-22, 22); return B(168 + j, 128 + j, 84 + j * 3 / 4); }

    /// <summary>Element bazy. Spód w zerze, wymiary jak w Bazy.Elementy.</summary>
    public static Mesh ElementBazy(int typ)
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var los = new System.Random(20 + typ); var w = Bazy.Elementy[typ].wymiar;
        switch (typ)
        {
            case 0: case 1:
                // Deski poziomo, z tyłu dwie listwy
                int ile = typ == 0 ? 8 : 4; for (int i = 0; i < ile; i++) Pudlo(v, k, t, new Vector3(L(los, -.01f, .01f), w.y * (i + .5f) / ile, .015f), new Vector3(w.x - L(los, 0, .05f), w.y / ile - .012f, .035f), Drewno(los), Quaternion.Euler(0, 0, L(los, -.35f, .35f)));
                foreach (float x in new[] { -.8f, .8f }) Pudlo(v, k, t, new Vector3(x, w.y / 2, -.02f), new Vector3(.09f, w.y - .01f, .035f), Drewno(los)); break;
            case 2:
                for (int i = 0; i < 9; i++) Pudlo(v, k, t, new Vector3(0, .055f, w.z * ((i + .5f) / 9 - .5f)), new Vector3(w.x - L(los, 0, .05f), .035f, w.z / 9 - .012f), Drewno(los)); foreach (float x in new[] { -.85f, 0, .85f }) Pudlo(v, k, t, new Vector3(x, .019f, 0), new Vector3(.09f, .036f, w.z - .02f), Drewno(los)); break;
            case 3: Paleta(v, k, t, los, Vector3.zero); break;
            case 4:
                Pudlo(v, k, t, Vector3.up * w.y / 2, w - Vector3.one * .05f, B(96, 72, 48)); for (int i = 0; i < 4; i++) { float y = w.y * (i + .5f) / 4, h = w.y / 4 - .014f; foreach (int z in new[] { -1, 1 }) { Pudlo(v, k, t, new Vector3(0, y, z * (w.z / 2 - .012f)), new Vector3(w.x, h, .024f), Drewno(los)); Pudlo(v, k, t, new Vector3(z * (w.x / 2 - .012f), y, 0), new Vector3(.024f, h, w.z - .05f), Drewno(los)); } Pudlo(v, k, t, new Vector3(0, w.y - .012f, w.z * ((i + .5f) / 4 - .5f)), new Vector3(w.x - .05f, .024f, w.z / 4 - .012f), Drewno(los)); } break;
            case 5: Opona(v, k, t); break;
            case 6: Blacha(v, k, t, w, false); break;
            case Bazy.Schody:
                // Stopnie na dwóch skośnych belkach
                float hs = w.y / Bazy.Stopni, ds = w.z / Bazy.Stopni, kat = Mathf.Atan2(w.y, w.z) * Mathf.Rad2Deg; for (int i = 0; i < Bazy.Stopni; i++) Pudlo(v, k, t, new Vector3(0, hs * (i + 1) - .02f, ds * (i + .5f) - w.z / 2), new Vector3(w.x, .04f, ds + .03f), Drewno(los));
                foreach (float x in new[] { -.44f, .44f }) Pudlo(v, k, t, new Vector3(x, w.y / 2 - .07f, .03f), new Vector3(.05f, .15f, Mathf.Sqrt(w.y * w.y + w.z * w.z) - .2f), Drewno(los), Quaternion.Euler(-kat, 0, 0)); break;
        }
        return Gotowa("Baza_" + typ, v, k, t);
    }

    static void Paleta(List<Vector3> v, List<Color32> k, List<int> t, System.Random los, Vector3 o)
    {
        for (int i = 0; i < 6; i++) Pudlo(v, k, t, o + new Vector3(-.52f + i * .208f, .137f, 0), new Vector3(.15f, .022f, .75f), Drewno(los)); foreach (float z in new[] { -.33f, 0, .33f }) { Pudlo(v, k, t, o + new Vector3(0, .115f, z), new Vector3(1.25f, .022f, .09f), Drewno(los)); Pudlo(v, k, t, o + new Vector3(0, .011f, z), new Vector3(1.25f, .022f, .09f), Drewno(los)); foreach (float x in new[] { -.56f, 0, .56f }) Pudlo(v, k, t, o + new Vector3(x, .063f, z), new Vector3(.12f, .082f, .09f), Drewno(los)); }
    }
    static void Opona(List<Vector3> v, List<Color32> k, List<int> t) { Color32 g = B(34, 34, 36, 20), c = B(24, 24, 26, 10); Obrot(v, k, t, 28, 1, Vector3.zero, (.17f, .05f, c), (.18f, .17f, c), (.22f, .2f, g), (.29f, .195f, g), (.32f, .16f, c), (.32f, .04f, c), (.29f, .005f, g), (.22f, 0, g), (.17f, .05f, c)); }

    /// <summary>Falista blacha, pionowo albo na płasko; widoczna z obu stron.</summary>
    static void Blacha(List<Vector3> v, List<Color32> k, List<int> t, Vector3 w, bool plasko)
    {
        const int n = 72; foreach (int zn in new[] { -1, 1 })
        {
            int s = v.Count; for (int i = 0; i <= n; i++) { float x = w.x * (i / (float)n - .5f), z = .018f * Mathf.Sin(i * 2 * Mathf.PI / 6) + zn * .002f; for (int j = 0; j < 2; j++) { v.Add(plasko ? new Vector3(x, .03f + z, w.y * (j - .5f)) : new Vector3(x, w.y * j, z)); int r = (i * 7 + j * 11) % 9 * 3; k.Add(j == 0 ? B(140 + r, 112 + r, 92 + r, 70) : B(150 + r, 156 + r, 160 + r, 90)); } }
            for (int i = 0; i < n; i++) { int p = s + 2 * i; foreach (int x in zn > 0 != plasko ? new[] { 0, 2, 1, 1, 2, 3 } : new[] { 0, 1, 2, 1, 3, 2 }) t.Add(p + x); }
        }
    }

    /// <summary>Surowiec leżący w trawie: stos desek, paleta, skrzynka, opona albo blacha.</summary>
    public static Mesh Znalezisko(int s)
    {
        if (s == 1) return Przemianuj(ElementBazy(3)); if (s == 2) return Przemianuj(ElementBazy(4)); if (s == 3) return Przemianuj(ElementBazy(5));
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var los = new System.Random(50 + s); if (s == 4) { Blacha(v, k, t, new Vector3(1.75f, 1.3f, 0), true); return Gotowa("Znalezisko_4", v, k, t); }
        for (int i = 0; i < 4; i++) Pudlo(v, k, t, new Vector3(L(los, -.06f, .06f), .035f + i / 2 * .045f, (i % 2 - .5f) * .24f + L(los, -.03f, .03f)), new Vector3(1.9f, .04f, .17f), Drewno(los), Quaternion.Euler(0, L(los, -7, 7), 0)); return Gotowa("Znalezisko_0", v, k, t);
        Mesh Przemianuj(Mesh m) { m.name = "Znalezisko_" + s; return m; }
    }

    class Budowniczy
    {
        readonly List<Vector3> v = new List<Vector3>(); readonly List<Color32> k = new List<Color32>(); readonly List<int> t = new List<int>();

        public void Zdzblo(System.Random los, Vector3 o, float wys, float sz, float zgiecie)
        {
            float kat = L(los, 0, 6.28f); var bok = new Vector3(Mathf.Cos(kat), 0, Mathf.Sin(kat)); var z = new Vector3(-bok.z, 0, bok.x) * zgiecie; int s = v.Count;
            v.Add(o - bok * sz); v.Add(o + bok * sz); v.Add(o - bok * sz * .7f + z * .35f + Vector3.up * wys * .6f); v.Add(o + bok * sz * .7f + z * .35f + Vector3.up * wys * .6f); v.Add(o + z + Vector3.up * wys);
            foreach (byte c in new byte[] { 0, 0, 150, 150, 255 }) k.Add(new Color32(c, 0, 0, 255));
            foreach (int x in new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3 }) t.Add(s + x);
        }

        /// <summary>Lekko przechylony sześciokąt.</summary>
        public void Platki(Vector3 p, float r, byte barwa, System.Random los)
        {
            var q = Quaternion.Euler(L(los, -30, 30), 0, L(los, -30, 30)); int s = v.Count;
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; v.Add(p + q * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r); k.Add(new Color32(255, barwa, 0, 255)); }
            for (int i = 1; i < 5; i++) { t.Add(s); t.Add(s + i + 1); t.Add(s + i); }
        }

        public Mesh Siatka(string n) { var m = new Mesh { name = n }; m.SetVertices(v); m.SetColors(k); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m; }
    }
}
