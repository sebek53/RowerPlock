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

    /// <summary>Kępka trawy: osiemnaście wygiętych źdźbeł; czerwień wierzchołka to wysokość na źdźble.</summary>
    public static Mesh Kepka()
    {
        var los = new System.Random(3); var b = new Budowniczy();
        for (int i = 0; i < 18; i++) b.Zdzblo(los, new Vector3(L(los, -.21f, .21f), 0, L(los, -.21f, .21f)), L(los, .08f, .20f), L(los, .007f, .014f), L(los, .02f, .08f));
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
