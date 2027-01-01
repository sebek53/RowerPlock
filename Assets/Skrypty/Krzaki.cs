using System.Collections.Generic;
using UnityEngine;

/// <summary>Kępy gęstych krzaków na trawnikach. Kto stoi w nich spokojnie, tego policja nie widzi z dalszej odległości.</summary>
[DefaultExecutionOrder(-60)]
public class Krzaki : MonoBehaviour
{
    public TextAsset json; public Las las; public Rower rower; public Pieszy pieszy;
    const int Ile = 90; public const float Promien = 1.5f, Blisko = 4.5f; readonly List<Vector3> kepy = new List<Vector3>(); float szelest; bool byl;
    public IReadOnlyList<Vector3> Kepy => kepy;
    /// <summary>Gracz siedzi w krzakach i się nie rusza.</summary>
    public bool Schowany { get; private set; }

    void Start()
    {
        // Zawsze to samo ziarno, więc krzaki u każdego rosną w tych samych miejscach
        var d = DaneZycia.Wczytaj(json); var los = new System.Random(77); float L(float a, float b) => a + (b - a) * (float)los.NextDouble(); var teren = Otoczenie.Dane; var w = new List<float>(las.dodatkowe);
        for (int proba = 0; proba < 9000 && kepy.Count < Ile; proba++)
        {
            int i = los.Next(d.wezly.Length / 2); float a = L(0, 2 * Mathf.PI), r = L(4, 11); var p = new Vector3(d.wezly[2 * i] + Mathf.Cos(a) * r, 0, d.wezly[2 * i + 1] + Mathf.Sin(a) * r); if (!Wolne(p, teren)) continue;
            p.y = teren.Teren(p.x, p.z); kepy.Add(p);
            for (int j = 0; j < 8; j++)
            {
                // Pierścień gęstych krzewów z miejscem w środku
                float k = j * Mathf.PI / 4 + L(-.25f, .25f), o = L(.95f, 1.35f), x = p.x + Mathf.Cos(k) * o, z = p.z + Mathf.Sin(k) * o; w.AddRange(new[] { x, teren.Teren(x, z) - .05f, z, L(.95f, 1.3f), 4, L(88, 120), L(116, 142), L(58, 74) });
            }
        }
        las.dodatkowe = w.ToArray(); Debug.Log($"[KRZAKI] kęp {kepy.Count}");
    }

    bool Wolne(Vector3 p, DaneOsiedla teren)
    {
        foreach (var k in kepy) { float x = k.x - p.x, z = k.z - p.z; if (x * x + z * z < 23 * 23) return false; }
        for (int i = 0; i < 9; i++) { float a = i * Mathf.PI / 4, r = i == 8 ? 0 : 2.3f; if (!teren.Trawa(p.x + Mathf.Cos(a) * r, p.z + Mathf.Sin(a) * r)) return false; }
        p.y = teren.Teren(p.x, p.z) + 2.9f; return !Physics.CheckSphere(p, 2.5f, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);
    }

    void Update()
    {
        bool w = false; if (rower.Pieszo && !Kanaly.Wewnatrz) { Vector3 ja = pieszy.transform.position; foreach (var k in kepy) if ((k - ja).sqrMagnitude < Promien * Promien) { w = true; break; } }
        float v = pieszy.Predkosc.magnitude; if (w && (!byl || v > 1 && (szelest -= Time.deltaTime) < 0)) { szelest = .5f; Dzwiek.Graj("szelest", pieszy.transform.position, .5f, Random.Range(.85f, 1.15f)); }
        byl = w; Schowany = w && v < (pieszy.Kuca ? 2.2f : 1.2f);
    }
}
