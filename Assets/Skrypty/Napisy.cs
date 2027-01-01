using UnityEngine;

/// <summary>Tabliczki z adresami, nazwami ulic i szyldy sklepów; włączane tylko w pobliżu kamery.</summary>
public class Napisy : MonoBehaviour
{
    public Material niebieski, bialy, zielony; public Shader shader; public Mesh plyta;
    struct Tabliczka { public GameObject g; public Vector3 p; public float zasieg; }
    Tabliczka[] t; float czas; Transform kam;

    void Start()
    {
        kam = Camera.main.transform;
        var cz = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); var mat = new Material(shader) { mainTexture = cz.material.mainTexture };
        var d = Otoczenie.Dane.napisy; t = new Tabliczka[d.Length];
        for (int i = 0; i < d.Length; i++)
        {
            var o = d[i]; Vector3 p = new Vector3(o.p[0], o.p[1], o.p[2]), n = new Vector3(o.n[0], o.n[1], o.n[2]); bool dwie = !string.IsNullOrEmpty(o.t2);
            var g = new GameObject("Napis"); g.transform.SetParent(transform); g.transform.SetPositionAndRotation(p + n * .04f, Quaternion.LookRotation(-n));
            float w = o.s, h = o.typ == 0 ? w * (dwie ? .42f : .2f) : Mathf.Clamp(w * .2f, .35f, .9f);
            var pl = new GameObject("Plyta"); pl.transform.SetParent(g.transform, false); pl.transform.localScale = new Vector3(w, h, .03f);
            pl.AddComponent<MeshFilter>().sharedMesh = plyta; pl.AddComponent<MeshRenderer>().sharedMaterial = o.typ == 0 ? niebieski : o.typ == 2 ? zielony : bialy;
            Color k = o.typ == 1 ? new Color(.12f, .14f, .2f) : Color.white;
            Tekst(g.transform, o.t, cz, mat, k, w * .9f, h * (dwie ? .38f : .7f), dwie ? h * .24f : 0);
            if (dwie) Tekst(g.transform, o.t2, cz, mat, k, w * .9f, h * .48f, -h * .2f);
            g.SetActive(false); t[i] = new Tabliczka { g = g, p = p, zasieg = o.typ == 0 ? 45 + 20 * w : 130 };
        }
    }

    public static void Tekst(Transform rodzic, string s, Font cz, Material mat, Color k, float szer, float wys, float y)
    {
        var g = new GameObject("Tekst"); g.transform.SetParent(rodzic, false); g.transform.localPosition = new Vector3(0, y, -.02f);
        var tm = g.AddComponent<TextMesh>(); tm.font = cz; tm.fontSize = 48; tm.characterSize = 1; tm.anchor = TextAnchor.MiddleCenter; tm.richText = false; tm.text = s; tm.color = k;
        var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Dopasuj napis do tabliczki
        cz.RequestCharactersInTexture(s, 48); float w = 0; foreach (char c in s) if (cz.GetCharacterInfo(c, out var ci, 48)) w += ci.advance;
        g.transform.localScale = Vector3.one * Mathf.Min(szer / Mathf.Max(1, w * .1f), wys / 4.4f);
    }

    void Update()
    {
        if ((czas -= Time.deltaTime) > 0) return; czas = .3f; Odswiez();
    }

    public void Odswiez()
    {
        if (t == null) return; Vector3 k = kam.position;
        foreach (var x in t) { bool w = (x.p - k).sqrMagnitude < x.zasieg * x.zasieg; if (x.g.activeSelf != w) x.g.SetActive(w); }
    }
}
