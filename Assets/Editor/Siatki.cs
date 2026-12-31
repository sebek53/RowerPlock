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

    /// <summary>Kępka trawy: szesnaście wygiętych źdźbeł; czerwień wierzchołka to wysokość na źdźble.</summary>
    public static Mesh Kepka()
    {
        var los = new System.Random(3); float L(float a, float b) => a + (b - a) * (float)los.NextDouble();
        var v = new List<Vector3>(); var k = new List<Color32>(); var t = new List<int>();
        for (int i = 0; i < 16; i++)
        {
            float kat = L(0, 6.28f), wys = L(.08f, .19f), sz = L(.006f, .012f); var o = new Vector3(L(-.2f, .2f), 0, L(-.2f, .2f)); var bok = new Vector3(Mathf.Cos(kat), 0, Mathf.Sin(kat)); var zgiecie = new Vector3(-bok.z, 0, bok.x) * L(.02f, .07f); int s = v.Count;
            v.Add(o - bok * sz); v.Add(o + bok * sz); v.Add(o - bok * sz * .7f + zgiecie * .35f + Vector3.up * wys * .6f); v.Add(o + bok * sz * .7f + zgiecie * .35f + Vector3.up * wys * .6f); v.Add(o + zgiecie + Vector3.up * wys);
            foreach (byte c in new byte[] { 0, 0, 150, 150, 255 }) k.Add(new Color32(c, 0, 0, 255));
            foreach (int x in new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3 }) t.Add(s + x);
        }
        var m = new Mesh { name = "Kepka" }; m.SetVertices(v); m.SetColors(k); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }
}
