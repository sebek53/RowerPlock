using System.Collections.Generic;
using UnityEngine;

/// <summary>Policjant na piechotę: biegnie na wprost albo siecią chodników, omija przeszkody i przełazi przez płoty.</summary>
[RequireComponent(typeof(CharacterController))]
public class Policjant : Jazda
{
    CharacterController cc; Vector3 poziom, punkt, od, nad, za; float pion, zablokowany, omija, strona = 1, plan, nowaTrasa, ogluszony, postep, czasPlotu; bool wspina;
    readonly List<Vector2> trasa = new List<Vector2>();

    public override float Predkosc => chod.predkosc;
    public override Vector3 PredkoscKatowa => Vector3.zero;
    public override Vector3 PredkoscLiniowa => poziom;
    public Vector3 Oko => transform.position + Vector3.up * 1.6f;
    public bool Ogluszony => ogluszony > 0;
    /// <summary>Policjant zszedł do kanału.</summary>
    public bool PodZiemia { get; private set; }
    /// <summary>Od ilu sekund stoi przy włazie.</summary>
    [System.NonSerialized] public float przyWlazie; public static Kanaly Kanaly;
    /// <summary>Policjant wszedł za graczem do bloku albo na dach.</summary>
    [System.NonSerialized] public Klatka.Strefa strefa;

    void Awake()
    {
        Pieszo = true; for (int i = 0; i < 2; i++) kola[i].styk = true;
        cc = GetComponent<CharacterController>(); float sk = transform.localScale.x; cc.height = 1.72f / sk; cc.radius = .24f / sk; cc.center = new Vector3(0, .88f / sk, 0); cc.stepOffset = .36f; cc.slopeLimit = 55; cc.skinWidth = .02f;
    }

    public void Postaw(Vector3 p, float kat, bool podZiemia = false)
    {
        PodZiemia = podZiemia; przyWlazie = 0; strefa = Klatka.Strefa.Dwor;
        gameObject.SetActive(true); cc.enabled = false; transform.SetPositionAndRotation(p, Quaternion.Euler(0, kat, 0)); cc.enabled = true;
        poziom = Vector3.zero; pion = zablokowany = omija = plan = nowaTrasa = ogluszony = 0; wspina = false; chod = default; punkt = p; trasa.Clear();
    }

    public void Odskocz(Vector3 v) => poziom = v;
    public void Ogluszaj(float s) { ogluszony = s; chod.akcja = Akcja.Brak; }

    /// <summary>Czy między policjantem a punktem da się przebiec na wprost.</summary>
    bool Prosto(Vector3 c)
    {
        Vector3 a = transform.position + Vector3.up * .75f, k = c + Vector3.up * .75f - a; float d = k.magnitude; if (d < .6f) return true;
        return d < 45 && Mathf.Abs(k.y) < .6f * d + .4f && !Physics.SphereCast(a, .24f, k / d, out _, d, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);
    }
    Vector3 NaMapie(Vector2 p) { var q = new Vector3(p.x, 0, p.y); q.y = PodZiemia ? Kanaly.Dno(q) : Otoczenie.Dane.Teren(p.x, p.y); return q; }

    void Planuj(Nawigacja siec, Vector3 cel)
    {
        plan = .3f; if (Prosto(cel)) { punkt = cel; trasa.Clear(); nowaTrasa = 0; return; }
        if (nowaTrasa <= 0 || trasa.Count == 0) { nowaTrasa = 1.5f; siec.Trasa(siec.Najblizszy(transform.position), siec.Najblizszy(cel), trasa); }
        // Najdalszy punkt trasy, do którego da się pobiec na wprost
        int naj = -1; float blisko = float.MaxValue; for (int i = 0; i < trasa.Count; i++) { float d = (trasa[i] - Nawigacja.Plasko(transform.position)).sqrMagnitude; if (d < blisko) { blisko = d; naj = i; } }
        if (naj < 0) { punkt = cel; return; }
        for (int i = Mathf.Min(trasa.Count - 1, naj + 7); i > naj; i--) if (Prosto(NaMapie(trasa[i]))) { punkt = NaMapie(trasa[i]); return; }
        // Od ostatniego punktu sieci do celu: reszta na wprost, choćby przez płot
        punkt = naj >= trasa.Count - 2 ? cel : NaMapie(trasa[naj + (blisko < 1 ? 1 : 0)]);
    }

    /// <summary>Jeden krok w stronę celu. Zwraca true, gdy policjant jest na miejscu.</summary>
    public bool Idz(Nawigacja siec, Vector3 cel, float szybkosc, float blisko, float dt, Vector3? naCo = null)
    {
        if (wspina) { Wspinaj(dt); return false; }
        plan -= dt; nowaTrasa -= dt; omija -= dt; ogluszony -= dt; if (plan <= 0) Planuj(siec, cel);
        Vector3 d = cel - transform.position; d.y = 0; bool koniec = d.magnitude < blisko; Vector3 k = punkt - transform.position; k.y = 0; if (k.magnitude < .5f) { k = d; plan = Mathf.Min(plan, .05f); }
        float v = koniec || ogluszony > 0 ? 0 : szybkosc; k = k.sqrMagnitude > .01f ? k.normalized : transform.forward; if (omija > 0) k = Quaternion.Euler(0, 75 * strona, 0) * k;
        poziom = Vector3.MoveTowards(poziom, k * v, 14 * dt); pion = cc.isGrounded ? -2 : pion - 9.81f * dt; Vector3 przed = transform.position; cc.Move(new Vector3(poziom.x, pion, poziom.z) * dt); Rozsun();
        Vector3 r = transform.position - przed; r.y = 0; float ruch = dt > 0 ? r.magnitude / dt : 0; chod.predkosc = Mathf.Lerp(chod.predkosc, ruch, 1 - Mathf.Exp(-10 * dt));
        Vector3 patrz = koniec ? d : k; if (koniec && naCo != null) { patrz = naCo.Value - transform.position; patrz.y = 0; } if (patrz.sqrMagnitude > .01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(patrz), 1 - Mathf.Exp(-9 * dt));
        // Stoi w miejscu mimo biegu: najpierw płot, potem obejście bokiem
        zablokowany = v > 1 && ruch < v * .3f ? zablokowany + dt : Mathf.Max(0, zablokowany - 2 * dt);
        if (zablokowany > .35f && omija <= 0)
        {
            if (!PodZiemia && Pieszy.SzukajPlotu(transform.position, transform.forward, out od, out nad, out za)) { wspina = true; postep = 0; czasPlotu = 1.1f + .5f * (nad.y - transform.position.y); cc.enabled = false; Vector3 w = za - od; w.y = 0; transform.rotation = Quaternion.LookRotation(w); zablokowany = 0; }
            else if (zablokowany > .7f) { omija = Random.Range(.5f, 1.1f); strona = -strona; zablokowany = 0; }
        }
        if (PodZiemia) { float y = Kanaly.Dno(transform.position); if (transform.position.y < y - 2) { var q = Kanaly.Siec.Punkty[Kanaly.Siec.Najblizszy(transform.position)]; Postaw(new Vector3(q.x, y + .05f, q.y), transform.eulerAngles.y, true); } }
        else if (transform.position.y < Otoczenie.Dane.Teren(transform.position.x, transform.position.z) - 4) Postaw(DaneZycia.NaZiemi(transform.position), transform.eulerAngles.y);
        return koniec;
    }

    public static Rower Omijany; public static Pieszy Gracz;
    /// <summary>Policjant nie wchodzi w rower ani w gracza: kto jest za blisko, zostaje odsunięty na bok.</summary>
    void Rozsun()
    {
        if (Omijany && !Omijany.Rozbity)
        {
            Transform t = Omijany.transform; Vector3 l = Quaternion.Inverse(t.rotation) * (transform.position - t.position); float z = Mathf.Clamp(l.z, -.8f, .8f); var d = new Vector2(l.x, l.z - z); const float Luz = .52f;
            if (Mathf.Abs(l.y) < 1.1f && d.magnitude < Luz) { Vector2 w = d.magnitude > .02f ? d.normalized : Vector2.right; w *= Luz - d.magnitude; Vector3 s = t.rotation * new Vector3(w.x, 0, w.y); s.y = 0; cc.Move(s); }
        }
        if (!Omijany || !Omijany.Pieszo || global::Kanaly.Wewnatrz != PodZiemia) return;
        Vector3 k = transform.position - Gracz.transform.position; if (Mathf.Abs(k.y) > 1.5f) return; k.y = 0; float m = k.magnitude; if (m < .5f) cc.Move((m > .02f ? k / m : transform.right) * (.5f - m));
    }

    void Wspinaj(float dt)
    {
        postep = Mathf.Min(1, postep + dt / czasPlotu); transform.position = Pieszy.NaPlocie(od, nad, za, postep); chod.akcja = Akcja.Wspinanie; chod.postep = postep; chod.predkosc = 0;
        if (postep < 1) return; wspina = false; transform.position = za + Vector3.up * .03f; cc.enabled = true; chod.akcja = Akcja.Brak; plan = 0; poziom = Vector3.zero;
    }
}
