using System.Collections.Generic;
using UnityEngine;

/// <summary>Złote kapsle ukryte na osiedlu. Zebrane zostają zapisane; za komplet jest złoty kask.</summary>
public class Kapsle : MonoBehaviour
{
    public Rower rower; public Pieszy pieszy; public Gra gra; public TextAsset json; public Mesh siatka; public Material material;
    const float Widac = 90; Vector3[] miejsca; readonly HashSet<int> zebrane = new HashSet<int>(); MaterialPropertyBlock blok;
    public int Zebrane => zebrane.Count; public int Wszystkie => miejsca?.Length ?? 0; public bool Komplet => Zebrane == Wszystkie;
    public Vector3 Miejsce(int i) => miejsca[i];

    void Start()
    {
        var d = JsonUtility.FromJson<DaneZycia>(json.text).kapsle; miejsca = new Vector3[d.Length / 2]; for (int i = 0; i < miejsca.Length; i++) miejsca[i] = DaneZycia.NaZiemi(d, i) + Vector3.up * .75f;
        if (gra.Zapisuje) foreach (var s in PlayerPrefs.GetString("kapsle", "").Split(',')) if (int.TryParse(s, out int k) && k >= 0 && k < miejsca.Length) zebrane.Add(k);
        blok = new MaterialPropertyBlock(); blok.SetColor("_Kolor", new Color(1, .72f, .16f)); gra.UbierzPostac();
    }

    void Update()
    {
        Vector3 ja = rower.Pieszo ? pieszy.transform.position : rower.transform.position; ja.y += .6f; float t = Time.time;
        for (int i = 0; i < miejsca.Length; i++)
        {
            if (zebrane.Contains(i)) continue;
            float d = (miejsca[i] - ja).sqrMagnitude; if (d > Widac * Widac) continue;
            if (d < 1.7f && !rower.Rozbity) { Zbierz(i); continue; }
            Graphics.DrawMesh(siatka, Matrix4x4.TRS(miejsca[i] + Vector3.up * (.07f * Mathf.Sin(t * 2.2f + i)), Quaternion.Euler(0, t * 95 + i * 40, 0) * Quaternion.Euler(80, 0, 0), Vector3.one), material, 0, null, 0, blok, false);
        }
    }

    void Zbierz(int i)
    {
        zebrane.Add(i); if (gra.Zapisuje) { PlayerPrefs.SetString("kapsle", string.Join(",", zebrane)); PlayerPrefs.Save(); }
        Dzwiek.Graj("kapsel", miejsca[i], .8f); Debug.Log($"[KAPSEL] {i} ({Zebrane}/{Wszystkie})");
        gra.Nagroda(Komplet ? "KOMPLET KAPSLI! Złoty kask jest twój" : $"Kapsel {Zebrane} z {Wszystkie}", Komplet ? 3000 : 100); if (Komplet) gra.UbierzPostac();
    }
}
