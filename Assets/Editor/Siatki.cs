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

    /// <summary>Dokłada zasób bez zapisu na dysk; przy wielu naraz zapisuje się je na końcu.</summary>
    public static void Dopisz(Object o) => AssetDatabase.AddObjectToAsset(o, Plik);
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
        for (int i = 0; i < 28; i++) b.Zdzblo(los, new Vector3(L(los, -.24f, .24f), 0, L(los, -.24f, .24f)), L(los, .06f, .20f), L(los, .0045f, .0095f), L(los, .03f, .12f));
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

    // ------------------------------------------------------------ plecak

    /// <summary>Plecak: przód komory w zerze (dotyka pleców), środek w pionie.</summary>
    public static Mesh PlecakNaPlecy()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 c = B(206, 74, 34, 20), c2 = B(150, 48, 24, 20), s = B(30, 32, 38, 40), o = B(220, 226, 228, 120);
        Pudlo(v, k, t, new Vector3(0, 0, -.055f), new Vector3(.25f, .34f, .11f), c); Pudlo(v, k, t, new Vector3(0, .165f, -.06f), new Vector3(.21f, .05f, .09f), c2); Pudlo(v, k, t, new Vector3(0, .02f, -.12f), new Vector3(.20f, .25f, .03f), c); Pudlo(v, k, t, new Vector3(0, -.075f, -.145f), new Vector3(.18f, .13f, .045f), c2); Pudlo(v, k, t, new Vector3(0, -.015f, -.155f), new Vector3(.17f, .014f, .035f), s); Pudlo(v, k, t, new Vector3(0, .075f, -.137f), new Vector3(.16f, .022f, .006f), o);
        foreach (int z in new[] { -1, 1 }) { Pudlo(v, k, t, new Vector3(z * .14f, -.07f, -.055f), new Vector3(.045f, .15f, .08f), c2); Pudlo(v, k, t, new Vector3(z * .08f, .185f, .03f), new Vector3(.04f, .018f, .16f), s, Quaternion.Euler(-14, 0, 0)); }
        Obrot(v, k, t, 10, 1, new Vector3(.145f, -.03f, -.055f), (.022f, 0, B(60, 140, 200, 90)), (.022f, .12f, B(60, 140, 200, 90)), (.012f, .14f, B(230, 232, 236, 90)), (.012f, .16f, B(230, 232, 236, 90)), (0, .16f, B(230, 232, 236, 90)));
        Pudlo(v, k, t, new Vector3(0, .215f, -.05f), new Vector3(.07f, .015f, .015f), s); return Gotowa("Plecak", v, k, t);
    }

    /// <summary>Latarka wzdłuż osi Z, świeci w przód.</summary>
    public static Mesh Latarka()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 c = B(240, 196, 40, 90), s = B(28, 29, 33, 90), sz = B(255, 250, 220, 200); Obrot(v, k, t, 12, 1, Vector3.zero, (0, -.07f, s), (.016f, -.07f, s), (.016f, .05f, c), (.027f, .08f, s), (.027f, .10f, s), (.024f, .10f, s), (0, .098f, sz));
        var q = Quaternion.Euler(90, 0, 0); for (int i = 0; i < v.Count; i++) v[i] = q * v[i]; Pudlo(v, k, t, new Vector3(0, .017f, .01f), new Vector3(.01f, .006f, .022f), B(200, 50, 40, 90)); return Gotowa("Latarka", v, k, t);
    }

    /// <summary>Drobne rzeczy do plecaka w kolejności Plecak.Rzecz.</summary>
    public static Mesh Rzecz(int i)
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 zl = B(226, 178, 62, 200), sr = B(190, 194, 200, 200), rdza = B(150, 84, 46, 70), cz = B(28, 29, 33, 90);
        void Krag(float r, float g, Vector3 o, Color32 a, Color32 b) { int s = v.Count; Obrot(v, k, t, 18, 1, Vector3.zero, (0, -g, a), (r, -g, a), (r, g, a), (r * .84f, g, a), (r * .84f, g * .6f, b), (0, g * .6f, b)); var q = Quaternion.Euler(-90, 0, 0); for (int j = s; j < v.Count; j++) v[j] = q * v[j] + o; }
        switch ((Plecak.Rzecz)i)
        {
            case Plecak.Rzecz.Bateria: Obrot(v, k, t, 14, 1, Vector3.down * .05f, (0, 0, sr), (.022f, 0, sr), (.022f, .07f, cz), (.022f, .092f, B(216, 140, 50, 150)), (.008f, .092f, sr), (.008f, .102f, sr), (0, .102f, sr)); break;
            case Plecak.Rzecz.Jablko: Obrot(v, k, t, 14, 1, Vector3.zero, (.012f, -.036f, B(150, 30, 26, 110)), (.034f, -.026f, B(190, 34, 30, 110)), (.044f, .004f, B(206, 40, 34, 110)), (.036f, .032f, B(214, 62, 40, 110)), (.014f, .038f, B(200, 90, 40, 110)), (0, .028f, B(120, 90, 40, 80))); Pudlo(v, k, t, new Vector3(0, .046f, 0), new Vector3(.006f, .03f, .006f), B(90, 62, 36)); Pudlo(v, k, t, new Vector3(.016f, .05f, 0), new Vector3(.028f, .003f, .014f), B(70, 140, 50, 40), Quaternion.Euler(0, 0, 24)); break;
            case Plecak.Rzecz.Butelka: { Color32 z = B(40, 120, 66, 200); Obrot(v, k, t, 14, 1, Vector3.down * .09f, (0, 0, z), (.030f, 0, z), (.030f, .04f, z), (.031f, .04f, z), (.031f, .09f, B(232, 226, 200, 30)), (.030f, .09f, z), (.030f, .11f, z), (.012f, .145f, z), (.012f, .18f, z), (.015f, .18f, z), (.015f, .19f, z), (0, .19f, zl)); break; }
            case Plecak.Rzecz.Moneta: Krag(.045f, .006f, Vector3.zero, zl, B(196, 148, 44, 180)); Pudlo(v, k, t, new Vector3(0, 0, -.005f), new Vector3(.012f, .045f, .004f), zl); break;
            case Plecak.Rzecz.Klucz: Krag(.028f, .006f, Vector3.up * .05f, rdza, B(40, 26, 18)); Pudlo(v, k, t, new Vector3(0, -.015f, 0), new Vector3(.011f, .09f, .011f), rdza); Pudlo(v, k, t, new Vector3(.014f, -.048f, 0), new Vector3(.024f, .012f, .008f), rdza); Pudlo(v, k, t, new Vector3(.012f, -.028f, 0), new Vector3(.018f, .010f, .008f), rdza); break;
            case Plecak.Rzecz.Kompas: Krag(.05f, .012f, Vector3.zero, zl, B(236, 232, 214, 60)); Pudlo(v, k, t, new Vector3(0, .016f, -.011f), new Vector3(.009f, .032f, .004f), B(210, 40, 34, 90)); Pudlo(v, k, t, new Vector3(0, -.016f, -.011f), new Vector3(.009f, .032f, .004f), B(40, 60, 120, 90)); break;
            case Plecak.Rzecz.Zegarek: Krag(.036f, .010f, Vector3.zero, sr, B(240, 240, 236, 90)); Pudlo(v, k, t, new Vector3(0, .009f, -.010f), new Vector3(.004f, .022f, .003f), cz); Pudlo(v, k, t, new Vector3(.007f, 0, -.010f), new Vector3(.018f, .004f, .003f), cz); foreach (int z in new[] { -1, 1 }) Pudlo(v, k, t, new Vector3(0, z * .060f, 0), new Vector3(.030f, .055f, .007f), B(92, 54, 32, 50)); break;
            case Plecak.Rzecz.Resorak: Pudlo(v, k, t, new Vector3(0, -.008f, 0), new Vector3(.045f, .022f, .105f), B(40, 110, 210, 190)); Pudlo(v, k, t, new Vector3(0, .012f, -.006f), new Vector3(.038f, .020f, .054f), B(30, 36, 46, 200)); Pudlo(v, k, t, new Vector3(0, .024f, -.006f), new Vector3(.036f, .005f, .046f), B(40, 110, 210, 190)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Pudlo(v, k, t, new Vector3(a * .022f, -.018f, b * .032f), new Vector3(.010f, .022f, .022f), cz); break;
            default: foreach (var (x, h, kat) in new[] { (0f, .11f, 0f), (.022f, .07f, -22f), (-.022f, .08f, 18f), (.004f, .06f, 34f) }) { int s = v.Count; Color32 kr = B(120, 200, 240, 230), kg = B(190, 236, 255, 230); Obrot(v, k, t, 6, 1, Vector3.zero, (.010f, 0, kr), (.017f, h * .25f, kr), (.015f, h * .75f, kg), (0, h, kg)); var q = Quaternion.Euler(0, 0, kat); for (int j = s; j < v.Count; j++) v[j] = q * v[j] + new Vector3(x, -.05f, 0); } break;
        }
        return Gotowa("Rzecz_" + i, v, k, t);
    }

    // ------------------------------------------------------------ plac zabaw i skarby

    /// <summary>Siedzisko na łańcuchach; zawieszenie w zerze, długość 1 (skalowana w pionie).</summary>
    public static Mesh Siedzisko()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); foreach (int i in new[] { -1, 1 }) for (int j = 0; j < 26; j++) Pudlo(v, k, t, new Vector3(i * .24f, -(j + .5f) / 26, 0), new Vector3(j % 2 == 0 ? .020f : .008f, .030f, j % 2 == 0 ? .008f : .020f), B(150, 154, 160, 120));
        Pudlo(v, k, t, new Vector3(0, -1, 0), new Vector3(.52f, .022f, .20f), B(36, 38, 42, 60)); return Gotowa("Siedzisko", v, k, t);
    }

    /// <summary>Karuzela o promieniu 1: talerz w kolorowe kliny, poręcze i ławeczki.</summary>
    public static Mesh Karuzela()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var barwy = new[] { B(206, 60, 48, 100), B(240, 190, 50, 100), B(50, 120, 200, 100), B(70, 160, 90, 100) }; const int n = 32;
        for (int i = 0; i < n; i++)
        {
            float a = i * 2 * Mathf.PI / n, b = (i + 1) * 2 * Mathf.PI / n; Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), q = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)), h = Vector3.up * .22f, d = Vector3.up * .08f; int s = v.Count; var c = barwy[i / 4 % 4];
            v.AddRange(new[] { h, p + h, q + h, p + h, q + h, p + d, q + d }); for (int j = 0; j < 7; j++) k.Add(j < 3 ? c : B(120, 124, 130, 110)); foreach (int x in new[] { 0, 2, 1, 3, 4, 5, 4, 6, 5 }) t.Add(s + x);
        }
        Obrot(v, k, t, 12, 1, Vector3.up * .22f, (0, .78f, B(200, 204, 210, 120)), (.05f, .76f, B(200, 204, 210, 120)), (.05f, 0, B(200, 204, 210, 120)));
        for (int i = 0; i < 4; i++) { var q = Quaternion.Euler(0, i * 90 + 45, 0); foreach (float y in new[] { .5f, .9f }) Pudlo(v, k, t, q * new Vector3(.48f, 0, 0) + Vector3.up * y, new Vector3(.9f, .035f, .035f), barwy[i], q); Pudlo(v, k, t, q * new Vector3(.92f, 0, 0) + Vector3.up * .56f, new Vector3(.035f, .70f, .035f), barwy[i], q); }
        return Gotowa("Karuzela", v, k, t);
    }

    /// <summary>Trampolina w ziemi: czarna mata i niebieski kołnierz, promień 1.</summary>
    public static Mesh Trampolina()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Obrot(v, k, t, 36, 1, Vector3.zero, (0, .035f, B(24, 25, 28, 30)), (.80f, .045f, B(30, 31, 35, 30))); Obrot(v, k, t, 36, 1, Vector3.zero, (.80f, .05f, B(40, 110, 200, 70)), (.98f, .06f, B(40, 110, 200, 70)), (1, 0, B(30, 80, 150, 70))); return Gotowa("Trampolina", v, k, t);
    }

    /// <summary>Skrzynia ze skarbem; wieko osobno, z zawiasem w zerze.</summary>
    public static Mesh Skrzynia(bool wieko)
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 d = B(122, 74, 38, 30), o = B(214, 168, 60, 130);
        if (wieko) { Pudlo(v, k, t, new Vector3(0, .07f, .22f), new Vector3(.74f, .14f, .46f), d); Pudlo(v, k, t, new Vector3(0, .15f, .22f), new Vector3(.74f, .05f, .30f), d); foreach (float x in new[] { -.26f, .26f }) Pudlo(v, k, t, new Vector3(x, .09f, .22f), new Vector3(.06f, .20f, .48f), o); Pudlo(v, k, t, new Vector3(0, -.01f, .46f), new Vector3(.11f, .15f, .03f), o); return Gotowa("Skrzynia_wieko", v, k, t); }
        Pudlo(v, k, t, new Vector3(0, .03f, 0), new Vector3(.74f, .06f, .46f), d); foreach (int z in new[] { -1, 1 }) { Pudlo(v, k, t, new Vector3(0, .19f, z * .215f), new Vector3(.74f, .38f, .03f), d); Pudlo(v, k, t, new Vector3(z * .355f, .19f, 0), new Vector3(.03f, .38f, .46f), d); foreach (float x in new[] { -.26f, .26f }) Pudlo(v, k, t, new Vector3(x, .19f, z * .233f), new Vector3(.06f, .385f, .012f), o); }
        var los = new System.Random(4); for (int i = 0; i < 40; i++) Pudlo(v, k, t, new Vector3(L(los, -.30f, .30f), .20f + L(los, 0, .05f), L(los, -.17f, .17f)), new Vector3(.055f, .012f, .055f), o, Quaternion.Euler(L(los, -40, 40), L(los, 0, 90), L(los, -40, 40))); return Gotowa("Skrzynia", v, k, t);
    }

    // ------------------------------------------------------------ wnętrze auta

    /// <summary>Dzieli nadwozie na blachę i szyby. Szyby poznaje po kolorze z Narzedzia/auta.py.</summary>
    public static (Mesh blacha, Mesh szyby, Mesh wnetrze) Rozdziel(Mesh auto)
    {
        var p = auto.vertices; var n = auto.normals; var k = auto.colors32; var t = auto.triangles; bool Szklo(int i) => k[i].a > 100 && k[i].a < 160 && Mathf.Abs(k[i].r - 26) < 4 && Mathf.Abs(k[i].g - 32) < 4 && Mathf.Abs(k[i].b - 38) < 4;
        Mesh Wez(string nazwa, bool szklo, bool odwrotnie)
        {
            var nr = new Dictionary<int, int>(); var v = new List<Vector3>(); var no = new List<Vector3>(); var ko = new List<Color32>(); var tr = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                if ((Szklo(t[i]) && Szklo(t[i + 1]) && Szklo(t[i + 2])) != szklo) continue; if (odwrotnie && Mathf.Max(p[t[i]].y, p[t[i + 1]].y, p[t[i + 2]].y) < .45f) continue;
                for (int j = 0; j < 3; j++) { int q = t[i + (odwrotnie ? 2 - j : j)]; if (!nr.TryGetValue(q, out int x)) { x = nr[q] = v.Count; v.Add(p[q] - (odwrotnie ? n[q] * .03f : Vector3.zero)); no.Add(odwrotnie ? -n[q] : n[q]); ko.Add(odwrotnie ? B(46, 47, 50) : k[q]); } tr.Add(x); }
            }
            var m = new Mesh { name = auto.name + nazwa, indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(no); m.SetColors(ko); m.SetTriangles(tr, 0); m.RecalculateBounds(); return m;
        }
        return (Wez("_blacha", false, false), Wez("_szyby", true, false), Wez("_wnetrze", false, true));
    }

    /// <summary>Fotele, podłoga, deska rozdzielcza i kierownica. Siedzenie na wysokości y, przód foteli w z.</summary>
    public static Mesh Fotele(string nazwa, float y, float z, float x, float tyl, int rzedy)
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 f = B(52, 54, 60), g = B(38, 39, 43), d = B(30, 31, 34, 30);
        for (int r = 0; r < rzedy; r++) foreach (int s in new[] { -1, 1 })
        {
            float zz = z - r * tyl; Pudlo(v, k, t, new Vector3(s * x, y - .09f, zz), new Vector3(.48f, .16f, .48f), f); Pudlo(v, k, t, new Vector3(s * x, y + .25f, zz - .27f), new Vector3(.46f, .56f, .11f), g, Quaternion.Euler(-14, 0, 0)); Pudlo(v, k, t, new Vector3(s * x, y + .60f, zz - .36f), new Vector3(.24f, .15f, .08f), f, Quaternion.Euler(-10, 0, 0));
        }
        Pudlo(v, k, t, new Vector3(0, y - .28f, z - .4f), new Vector3(1.5f, .05f, 2.6f), g); Pudlo(v, k, t, new Vector3(0, y + .22f, z + .80f), new Vector3(1.38f, .22f, .30f), d);
        // Kierownica: obręcz z krótkich odcinków
        var o = new Vector3(-x, y + .30f, z + .50f); var q = Quaternion.Euler(-62, 0, 0); for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8; Pudlo(v, k, t, o + q * new Vector3(Mathf.Cos(a) * .17f, 0, Mathf.Sin(a) * .17f), new Vector3(.07f, .022f, .022f), d, q * Quaternion.Euler(0, 90 - a * Mathf.Rad2Deg, 0)); } Pudlo(v, k, t, o, new Vector3(.32f, .02f, .05f), d, q);
        return Gotowa(nazwa, v, k, t);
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

    /// <summary>Pas z wyposażeniem policjanta: środek bioder w zerze, promienie z pomiaru postaci.</summary>
    public static Mesh PasWyposazenia(float rx, float rz)
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var czarny = B(18, 18, 21, 70); const int n = 28;
        for (int i = 0; i < n; i++)
        {
            float a = i * 2 * Mathf.PI / n; var p = new Vector3(Mathf.Sin(a) * rx, 0, Mathf.Cos(a) * rz); Pudlo(v, k, t, p, new Vector3(2 * Mathf.PI * Mathf.Max(rx, rz) / n * 1.1f, .045f, .014f), czarny, Quaternion.LookRotation(new Vector3(Mathf.Sin(a) / rx, 0, Mathf.Cos(a) / rz)));
        }
        void Kieszen(float stopnie, Vector3 w, Color32 kol) { float a = stopnie * Mathf.Deg2Rad; var q = Quaternion.LookRotation(new Vector3(Mathf.Sin(a) / rx, 0, Mathf.Cos(a) / rz)); Pudlo(v, k, t, new Vector3(Mathf.Sin(a) * rx, -w.y * .30f, Mathf.Cos(a) * rz) + q * Vector3.forward * (w.z / 2), w, kol, q); }
        Kieszen(0, new Vector3(.05f, .04f, .018f), B(170, 174, 180, 160)); Kieszen(98, new Vector3(.055f, .15f, .045f), czarny); Kieszen(112, new Vector3(.03f, .05f, .05f), B(40, 41, 46, 90)); Kieszen(-58, new Vector3(.06f, .07f, .03f), czarny); Kieszen(-92, new Vector3(.045f, .12f, .035f), B(30, 31, 36, 90)); Kieszen(150, new Vector3(.07f, .06f, .025f), czarny); Kieszen(-145, new Vector3(.035f, .035f, .035f), B(190, 194, 200, 160));
        return Gotowa($"Pas_wyposazenia_{rx:0.00}", v, k, t);
    }

    /// <summary>Radio na ramieniu z antenką.</summary>
    public static Mesh Radio() { var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Pudlo(v, k, t, Vector3.zero, new Vector3(.04f, .065f, .024f), B(20, 21, 24, 90)); Pudlo(v, k, t, new Vector3(0, -.008f, .013f), new Vector3(.026f, .026f, .004f), B(60, 62, 68, 60)); Pudlo(v, k, t, new Vector3(.013f, .06f, 0), new Vector3(.006f, .07f, .006f), B(14, 14, 16, 60)); return Gotowa("Radio", v, k, t); }

    /// <summary>Nosze na kółkach z podniesionym oparciem; zero na ziemi pod środkiem, głowa pacjenta z tyłu (-Z).</summary>
    public static Mesh Nosze()
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Color32 rama = B(196, 200, 206, 128), materac = B(232, 128, 22), czarny = B(20, 20, 22);
        foreach (int z in new[] { -1, 1 })
        {
            Pudlo(v, k, t, new Vector3(z * .28f, .70f, 0), new Vector3(.035f, .035f, 1.95f), rama); Pudlo(v, k, t, new Vector3(z * .28f, .36f, 0), new Vector3(.03f, .03f, 1.50f), rama); Pudlo(v, k, t, new Vector3(z * .30f, .86f, .25f), new Vector3(.02f, .03f, .70f), rama); foreach (float s in new[] { -.05f, .55f }) Pudlo(v, k, t, new Vector3(z * .30f, .78f, s), new Vector3(.02f, .16f, .02f), rama);
            foreach (int s in new[] { -1, 1 }) { Pudlo(v, k, t, new Vector3(z * .28f, .42f, s * .62f), new Vector3(.03f, .60f, .03f), rama, Quaternion.Euler(s * 9, 0, 0)); Pudlo(v, k, t, new Vector3(z * .28f, .09f, s * .68f), new Vector3(.04f, .18f, .18f), czarny, Quaternion.Euler(45, 0, 0)); }
        }
        foreach (float s in new[] { -.95f, -.62f, .62f, .95f }) Pudlo(v, k, t, new Vector3(0, .70f, s), new Vector3(.56f, .03f, .03f), rama);
        Pudlo(v, k, t, new Vector3(0, .755f, .28f), new Vector3(.52f, .08f, 1.32f), materac); Pudlo(v, k, t, new Vector3(0, .98f, -.58f), new Vector3(.52f, .08f, .66f), materac, Quaternion.Euler(52, 0, 0)); Pudlo(v, k, t, new Vector3(0, 1.20f, -.70f), new Vector3(.40f, .08f, .22f), B(240, 240, 238), Quaternion.Euler(52, 0, 0)); return Gotowa("Nosze", v, k, t);
    }
    /// <summary>Koc na nogach pacjenta i dwa pasy.</summary>
    public static Mesh Koc() { var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); Pudlo(v, k, t, new Vector3(0, .07f, .52f), new Vector3(.50f, .22f, .86f), B(196, 30, 34)); foreach (float z in new[] { .28f, .72f }) Pudlo(v, k, t, new Vector3(0, .075f, z), new Vector3(.52f, .225f, .05f), B(24, 24, 28)); return Gotowa("Koc", v, k, t); }

    /// <summary>Dodatki radiowozu: antena, orurowanie z przodu, szyny belki i odblaski na zderzaku; zero na ziemi pod środkiem auta.</summary>
    public static Mesh Osprzet(float h, float przod, float tyl)
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var c = B(22, 23, 26, 90); Pudlo(v, k, t, new Vector3(.25f, h + .24f, -1.15f), new Vector3(.012f, .55f, .012f), c, Quaternion.Euler(-18, 0, 0)); Pudlo(v, k, t, new Vector3(.25f, h, -1.07f), new Vector3(.05f, .03f, .08f), c);
        foreach (int z in new[] { -1, 1 }) { Pudlo(v, k, t, new Vector3(z * .32f, .52f, przod + .05f), new Vector3(.05f, .34f, .05f), c); Pudlo(v, k, t, new Vector3(z * .62f, .50f, tyl - .012f), new Vector3(.34f, .05f, .012f), B(200, 216, 40, 90)); }
        foreach (float y in new[] { .42f, .66f }) Pudlo(v, k, t, new Vector3(0, y, przod + .07f), new Vector3(.86f, .045f, .045f), c); return Gotowa("Osprzet_radiowozu", v, k, t);
    }

    /// <summary>Kolorowy pas na bokach auta: siatka punktów rzucona z boku na karoserię, więc przylega do blachy.</summary>
    public static Mesh Pas(Mesh auto, float y0, float y1, float z0, float z1, Color32 kol)
    {
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var g = new GameObject("Pomiar"); g.transform.position = new Vector3(0, -500, 0); var c = g.AddComponent<MeshCollider>(); c.sharedMesh = auto; Physics.SyncTransforms(); const int nz = 90, ny = 4;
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
        Object.DestroyImmediate(g); return Gotowa($"Pas_policji_{y0:0.00}", v, k, t);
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
            case 8:
                // Mur z pojedynczych cegieł, co drugi rząd przesunięty
                const int rzedow = 14; float hc = w.y / rzedow; Pudlo(v, k, t, Vector3.up * w.y / 2, new Vector3(w.x - .03f, w.y - .01f, w.z - .03f), B(150, 144, 132));
                for (int i = 0; i < rzedow; i++) { float x0 = -w.x / 2; bool pol = i % 2 == 1; while (x0 < w.x / 2 - .01f) { float dl = Mathf.Min(pol ? .125f : .25f, w.x / 2 - x0); pol = false; int j = los.Next(-18, 18); Pudlo(v, k, t, new Vector3(x0 + dl / 2, hc * (i + .5f), 0), new Vector3(dl - .012f, hc - .012f, w.z), B(160 + j, 84 + j / 2, 62 + j / 3)); x0 += dl; } } break;
            case Bazy.Lampa: Lampka(v, k, t); break;
        }
        return Gotowa("Baza_" + typ, v, k, t);
    }

    /// <summary>Stara latarenka: podstawa, świecący klosz i uchwyt.</summary>
    static void Lampka(List<Vector3> v, List<Color32> k, List<int> t)
    {
        Color32 m = B(58, 64, 60, 60), s = B(255, 214, 140, 255); Obrot(v, k, t, 16, 1, Vector3.zero, (.07f, .29f, m), (.10f, .25f, m), (.085f, .24f, m)); Obrot(v, k, t, 16, 1, Vector3.zero, (.062f, .245f, s), (.078f, .16f, s), (.062f, .07f, s)); Obrot(v, k, t, 16, 1, Vector3.zero, (.07f, .07f, m), (.10f, .05f, m), (.105f, 0, m));
        foreach (int i in new[] { -1, 1 }) Pudlo(v, k, t, new Vector3(i * .088f, .18f, 0), new Vector3(.01f, .28f, .014f), m); Pudlo(v, k, t, new Vector3(0, .325f, 0), new Vector3(.186f, .012f, .014f), m);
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
        if (s == 1) return Przemianuj(ElementBazy(3)); if (s == 2) return Przemianuj(ElementBazy(4)); if (s == 3) return Przemianuj(ElementBazy(5)); if (s == 6) return Przemianuj(ElementBazy(Bazy.Lampa));
        var (v, k, t) = (new List<Vector3>(), new List<Color32>(), new List<int>()); var los = new System.Random(50 + s); if (s == 4) { Blacha(v, k, t, new Vector3(1.75f, 1.3f, 0), true); return Gotowa("Znalezisko_4", v, k, t); }
        if (s == 5) { for (int i = 0; i < 14; i++) { int j = los.Next(-18, 18); Pudlo(v, k, t, new Vector3((i % 3 - 1) * .27f + L(los, -.03f, .03f), .06f + i / 6 * .115f, (i / 3 % 2 - .5f) * .2f + L(los, -.02f, .02f)), new Vector3(.25f, .11f, .12f), B(160 + j, 84 + j / 2, 62 + j / 3), Quaternion.Euler(0, L(los, -14, 14), 0)); } return Gotowa("Znalezisko_5", v, k, t); }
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
