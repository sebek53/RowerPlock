using System.Collections.Generic;
using UnityEngine;

/// <summary>Ruchome sprzęty na placach zabaw i w ogródku jordanowskim: huśtawki, karuzele i trampoliny.</summary>
public class Ogrodek : MonoBehaviour
{
    public Mesh siedzisko, karuzela, trampolina; public Material material; public Pieszy pieszy; public Gra gra;
    const float G = 9.81f, MaxKat = 78 * Mathf.Deg2Rad, Siega = 1.3f, WysokoscKaruzeli = .22f;

    class Sprzet { public char co; public Vector3 p; public Quaternion q; public float r, kat, v; public Transform t; }
    readonly List<Sprzet> sprzety = new List<Sprzet>(); Sprzet na, pod; MaterialPropertyBlock bialy; float lot; int seria;

    /// <summary>Gracz stoi na huśtawce.</summary>
    public bool Hustany => na != null;
    public int Skoki { get; private set; }
    public IEnumerable<(char co, Vector3 p, float r)> Spis { get { foreach (var s in sprzety) yield return (s.co, s.p, s.r); } }

    void Start()
    {
        bialy = new MaterialPropertyBlock(); bialy.SetColor(Parking.Kolor, Color.white);
        foreach (var d in Otoczenie.Dane.ruchome)
        {
            var g = new GameObject(d.rodzaj); g.transform.SetParent(transform); var s = new Sprzet { co = d.rodzaj[0], p = new Vector3(d.p[0], d.p[1], d.p[2]), q = Quaternion.Euler(0, d.kat, 0), r = d.r, t = g.transform }; g.transform.SetPositionAndRotation(s.p, s.q);
            g.AddComponent<MeshFilter>().sharedMesh = s.co == 'h' ? siedzisko : s.co == 'k' ? karuzela : trampolina; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.SetPropertyBlock(bialy); g.transform.localScale = s.co == 'h' ? new Vector3(1, d.r, 1) : new Vector3(d.r, 1, d.r);
            if (s.co != 'h') { var c = g.AddComponent<MeshCollider>(); c.sharedMesh = s.co == 'k' ? karuzela : trampolina; }
            sprzety.Add(s);
        }
        Debug.Log($"[PLAC] sprzętów {sprzety.Count}");
    }

    static Vector3 Siedzi(Sprzet s) => s.p + s.q * new Vector3(0, -Mathf.Cos(s.kat), Mathf.Sin(s.kat)) * s.r;

    Sprzet Obok(Vector3 p, char co, float siega) { Sprzet n = null; foreach (var s in sprzety) { if (s.co != co) continue; Vector3 m = co == 'h' ? Siedzi(s) : s.p; if (Mathf.Abs(m.y - p.y) > 1.6f) continue; m.y = p.y; float d = (m - p).magnitude; if (d < siega) { siega = d; n = s; } } return n; }

    public string Podpowiedz(Vector3 p) => Obok(p, 'h', Siega) != null ? "E: wejdź na huśtawkę" : Obok(p, 'k', 2.1f) != null ? "Shift: rozkręć karuzelę" : Obok(p, 't', 1.2f) != null ? "Spacja: odbij się wyżej" : "";

    public bool Wejdz(Vector3 p) { na = Obok(p, 'h', Siega); if (na == null) return false; seria = 0; Dzwiek.Graj("plot", p, .4f); return true; }

    /// <summary>Gracz na huśtawce: W i S w rytmie wahania rozbujają, a E albo Spacja to zeskok z rozpędem.</summary>
    public void Hustaj(Transform gracz, PoleceniaPieszego we, bool zeskok, out Vector3? lec)
    {
        lec = null; float pcha = Mathf.Clamp(we.ruch + we.kier.y, -1, 1); if (pcha != 0) na.v += pcha * 1.5f * Time.deltaTime * (Mathf.Sign(na.v) == Mathf.Sign(pcha) || Mathf.Abs(na.v) < .2f ? 1 : -.35f);
        gracz.SetPositionAndRotation(Siedzi(na) + Vector3.up * .05f, na.q * Quaternion.Euler(-na.kat * Mathf.Rad2Deg * .75f, 0, 0)); if (!zeskok) return;
        float v = na.v * na.r; lec = na.q * new Vector3(0, Mathf.Sin(na.kat), Mathf.Cos(na.kat)) * v * 1.25f + Vector3.up * 1.6f; if (Mathf.Abs(v) > 3) gra.Nagroda("Zeskok z huśtawki", 60); gracz.rotation = na.q; na = null;
    }

    public void Zejdz() => na = null;

    /// <summary>Trampolina i karuzela działają na idącego gracza.</summary>
    public void Dzialaj(CharacterController cc, PoleceniaPieszego we, ref float pion, ref Vector3 poziom, float dt)
    {
        Vector3 p = cc.transform.position; var t = Obok(p, 't', 1.15f);
        if (t != null && cc.isGrounded && p.y < t.p.y + .5f)
        {
            // Odbicie: samo lekko podrzuca, ze Spacją coraz wyżej
            bool skok = we.skok; if (skok || lot > .25f) { seria = skok ? Mathf.Min(seria + 1, 6) : 0; pion = skok ? 4.6f + seria * .75f : Mathf.Max(2.4f, pion); Skoki++; Dzwiek.Graj("sprezyna", p, .5f, .9f + seria * .05f); t.v = -.16f; if (seria == 6) gra.Nagroda("Wysoko na trampolinie", 20); }
        }
        else if (cc.isGrounded) seria = 0;
        lot = cc.isGrounded ? 0 : lot + dt;
        var k = Obok(p, 'k', 2.2f); pod = null; if (k == null || p.y > k.p.y + .8f) return; Vector3 d = p - k.p; d.y = 0;
        if (d.magnitude < k.r + .05f && p.y > k.p.y + WysokoscKaruzeli * .5f) { pod = k; var o = Quaternion.Euler(0, k.v * Mathf.Rad2Deg * dt, 0); Vector3 krok = o * d - d; cc.Move(krok); cc.transform.rotation = o * cc.transform.rotation; if (we.bieg) k.v = Mathf.MoveTowards(k.v, 3.4f, 1.4f * dt); }
        else if (d.magnitude < k.r + .75f && poziom.magnitude > 2) k.v = Mathf.MoveTowards(k.v, Mathf.Sign(Vector3.Cross(d, poziom).y) * 3.4f, 2.2f * dt);      // bieg obok popycha poręcze
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .05f), wiatr = Dzwiek.Podmuch;
        foreach (var s in sprzety)
        {
            if (s.co == 'h')
            {
                s.v += (-G / s.r * Mathf.Sin(s.kat) - s.v * (s == na ? .07f : .35f) + (s == na ? 0 : wiatr * .5f * Mathf.Sin(Time.time * 1.9f + s.p.x))) * dt; s.kat += s.v * dt; if (Mathf.Abs(s.kat) > MaxKat) { s.kat = Mathf.Sign(s.kat) * MaxKat; s.v = 0; }
                s.t.rotation = s.q * Quaternion.Euler(-s.kat * Mathf.Rad2Deg, 0, 0);
            }
            else if (s.co == 'k') { s.v = Mathf.MoveTowards(s.v, 0, .28f * dt); s.t.Rotate(0, s.v * Mathf.Rad2Deg * dt, 0); }
            else if (s.v != 0) { s.kat += s.v * dt * 14; s.v = Mathf.MoveTowards(s.v, 0, .5f * dt); s.kat = Mathf.Lerp(s.kat, 0, 9 * dt); s.t.localScale = new Vector3(s.r, 1 + s.kat * .6f, s.r); }
        }
    }
}
