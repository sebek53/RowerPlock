using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Łączy siatki osiedla z jednego pola mapy w dwie: rzucającą cień i bez cienia. Faktury trafiają do tablicy tekstur.
/// W przeglądarce każde polecenie rysowania kosztuje procesor, więc jedna duża siatka jest dużo tańsza niż czternaście małych.
/// </summary>
public static class Laczenie
{
    /// <summary>Nawierzchnie z fakturą 512x512. Trawnik i żywopłot mają większe tekstury i zostają osobno.</summary>
    static readonly string[] Typy = { "Asfalt", "Kostka", "Plyty", "Ziemia", "Tartan", "Beton", "Farba", "Elewacja", "Szyba", "Dach", "Dachowka", "Drzwi", "Metal", "Lampa", "Lakier", "Drewno" };
    const int Bok = 512;

    public static bool Laczony(string typ) => System.Array.IndexOf(Typy, typ) >= 0;

    public static void Zloz(Dictionary<string, Mesh> siatki, Dictionary<string, Material> mat, Material material, Transform rodzic, string[] bezCienia)
    {
        material.SetTexture("_Faktury", Tablica(mat, "_MainTex", false)); material.SetTexture("_Wypuklosci", Tablica(mat, "_Normalna", true)); EditorUtility.SetDirty(material);
        var m = rodzic.gameObject.AddComponent<MaterialOsiedla>(); m.material = material;
        m.wlasnosci = Typy.Select(t => mat["O_" + t]).Select(x => new Vector4(x.GetFloat("_Skala"), x.GetFloat("_Glossiness"), x.GetFloat("_Metallic"), x.GetFloat("_Sila"))).ToArray();
        m.barwy = Typy.Select(t => mat["O_" + t]).Select(x => { Color c = x.color.linear; return new Vector4(c.r, c.g, c.b, x.GetFloat("_Zacieki")); }).ToArray(); m.Ustaw();

        int ile = 0;
        foreach (var pole in siatki.Where(k => Laczony(k.Key.Split('_')[0])).GroupBy(k => (pole: k.Key.Substring(k.Key.IndexOf('_') + 1), cien: !bezCienia.Contains(k.Key.Split('_')[0]))))
        {
            var s = Polacz($"{(pole.Key.cien ? "Bryly" : "Plaskie")}_{pole.Key.pole}", pole); Siatki.Dopisz(s); ile++;
            var g = new GameObject(s.name); g.transform.SetParent(rodzic); g.isStatic = true; GameObjectUtility.SetStaticEditorFlags(g, 0);
            g.AddComponent<MeshFilter>().sharedMesh = s; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = pole.Key.cien ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
        AssetDatabase.SaveAssets(); Debug.Log($"[BUDOWA] info: połączone siatki osiedla: {ile}");
    }

    static Mesh Polacz(string nazwa, IEnumerable<KeyValuePair<string, Mesh>> czesci)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var k = new List<Color32>(); var t = new List<int>();
        foreach (var (klucz, s) in czesci.Select(c => (c.Key, c.Value)))
        {
            byte nr = (byte)(System.Array.IndexOf(Typy, klucz.Split('_')[0]) * 16); int od = v.Count;
            v.AddRange(s.vertices); n.AddRange(s.normals); var kol = s.colors32; for (int i = 0; i < kol.Length; i++) { kol[i].a = nr; k.Add(kol[i]); }
            foreach (int i in s.triangles) t.Add(i + od);
        }
        var m = new Mesh { name = nazwa, indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); m.SetColors(k); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
    }

    static Texture2DArray Tablica(Dictionary<string, Material> mat, string pole, bool normalne)
    {
        var tab = new Texture2DArray(Bok, Bok, Typy.Length, normalne ? TextureFormat.DXT5 : TextureFormat.DXT1, true, normalne) { name = pole, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        for (int w = 0; w < Typy.Length; w++)
        {
            var wzor = mat["O_" + Typy[w]].GetTexture(pole); var t = new Texture2D(Bok, Bok, TextureFormat.RGBA32, true, normalne);
            if (wzor)
            {
                t.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(wzor))); if (t.width != Bok || t.height != Bok) throw new System.Exception($"Faktura {wzor.name} ma inny rozmiar niż {Bok}");
                // Wypukłości: x w alfie, y w zieleni, bo te kanały DXT5 zachowuje najdokładniej
                if (normalne) { var p = t.GetPixels32(); for (int i = 0; i < p.Length; i++) p[i] = new Color32(0, p[i].g, 0, p[i].r); Object.DestroyImmediate(t); t = new Texture2D(Bok, Bok, TextureFormat.RGBA32, true, true); t.SetPixels32(p); t.Apply(true); }
            }
            else { t.SetPixels32(Enumerable.Repeat(normalne ? new Color32(0, 128, 0, 128) : new Color32(255, 255, 255, 255), Bok * Bok).ToArray()); t.Apply(true); }
            EditorUtility.CompressTexture(t, tab.format, TextureCompressionQuality.Best);
            for (int mip = 0; mip < t.mipmapCount; mip++) tab.SetPixelData(t.GetPixelData<byte>(mip), mip, w);
            Object.DestroyImmediate(t);
        }
        tab.Apply(false, true);
        Siatki.Dopisz(tab); return tab;
    }
}
