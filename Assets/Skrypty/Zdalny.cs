using System.Collections.Generic;
using UnityEngine;

/// <summary>Inny gracz: odtwarza ruch z pakietów sieciowych z małym opóźnieniem, żeby był płynny.</summary>
public class Zdalny : Jazda
{
    public struct Stan { public ushort numer; public byte typ, flagi; public Vector3 p, v; public Quaternion q; public float skret, przysiad, korba, czas;
        public bool pieszo, wLocie, trzyma; public byte akcja; public float postep, chod, katPojazdu; public Vector3 pojazd; public int pilka; }

    const float Opoznienie = .22f;
    readonly List<Stan> bufor = new List<Stan>(); Jezdziec jez; float predkosc; Vector3 katowa; Quaternion poprz = Quaternion.identity;
    public string Nick = ""; public float OstatniPakiet { get; private set; }
    public override float Predkosc => predkosc;
    public override Vector3 PredkoscKatowa => katowa;
    public override Vector3 PredkoscLiniowa => liniowa;
    Vector3 liniowa;

    [System.NonSerialized] public Boiska boiska; public byte Kamien; public int Pilka { get; private set; } = -1;
    Transform wezel;                                   // miejsce postaci, gdy gracz idzie pieszo
    /// <summary>Punkt, nad którym widać pseudonim.</summary>
    public Vector3 Miejsce => Rozbity ? jez.PozycjaCiala : (Pieszo ? wezel : transform).position + Vector3.up * 1.6f;

    void Awake() { jez = GetComponent<Jezdziec>(); OstatniPakiet = Time.realtimeSinceStartup; }

    /// <summary>Kolor koszulki wynika z identyfikatora, więc u wszystkich jest taki sam.</summary>
    public void UstawKolor(string id)
    {
        int h = 0; foreach (char c in id) h = h * 31 + c;
        var blok = new MaterialPropertyBlock(); blok.SetColor("_Color", Color.HSVToRGB((h & 255) / 255f, .75f, .8f));
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++) if (m[i] && m[i].name == "Koszulka") r.SetPropertyBlock(blok, i);
        }
    }

    /// <summary>Zwraca false, gdy stan jest powtórzony albo starszy.</summary>
    public bool Przyjmij(Stan s)
    {
        // Ten sam pakiet przychodzi z dwóch serwerów; bierzemy pierwszy i tylko nowsze
        if (bufor.Count > 0 && (short)(s.numer - bufor[bufor.Count - 1].numer) <= 0) return false;
        s.czas = OstatniPakiet = Time.realtimeSinceStartup;
        if (bufor.Count > 0)
        {
            // Równomierny czas nadania wygładza wahania opóźnień sieci
            var o = bufor[bufor.Count - 1]; float rowno = o.czas + .1f * (ushort)(s.numer - o.numer);
            s.czas = Mathf.Lerp(rowno, s.czas, Mathf.Abs(rowno - s.czas) > .5f ? 1 : .12f);
            if (Vector3.Distance(o.p, s.p) > 12) bufor.Clear();           // teleport
        }
        bufor.Add(s); if (bufor.Count > 20) bufor.RemoveAt(0); return true;
    }

    void Update()
    {
        if (bufor.Count == 0) return;
        float t = Time.realtimeSinceStartup - Opoznienie; int i = bufor.Count - 1; while (i > 0 && bufor[i].czas > t) i--;
        Stan a = bufor[i], b = bufor[Mathf.Min(i + 1, bufor.Count - 1)]; float u = b.czas > a.czas ? Mathf.Clamp01((t - a.czas) / (b.czas - a.czas)) : 0;
        if (a.pieszo != b.pieszo) { a = b; u = 1; }          // zejście i wsiadanie bez przelotu w powietrzu
        Vector3 p = Vector3.Lerp(a.p, b.p, u); if (i == bufor.Count - 1) p += a.v * Mathf.Clamp(t - a.czas, 0, .3f);
        Quaternion q = Quaternion.Slerp(a.q, b.q, u); ZmienChod(a.pieszo);
        if (a.pieszo) { Idz(a, b, u, p, q); return; }
        Trik = a.akcja == b.akcja ? a.akcja : 0; PostepTriku = Mathf.Lerp(a.postep, b.postep, u);
        transform.SetPositionAndRotation(p, q);
        float dt = Mathf.Max(1e-4f, Time.deltaTime); (q * Quaternion.Inverse(poprz)).ToAngleAxis(out float kat, out var os); poprz = q;
        katowa = float.IsInfinity(os.x) || kat > 180 ? Vector3.zero : Vector3.ClampMagnitude(os * (kat * Mathf.Deg2Rad / dt), 10);

        Vector3 v = liniowa = Vector3.Lerp(a.v, b.v, u); predkosc = Vector3.Dot(v, transform.forward);
        bool ziemia = (a.flagi & 1) != 0, rozbity = (a.flagi & 2) != 0;
        if ((Typ)a.typ != typ && !Rozbity) { typ = (Typ)a.typ; jez.Zmien(typ); }
        KatSkretu = Mathf.Lerp(a.skret, b.skret, u); Przysiad = Mathf.Lerp(a.przysiad, b.przysiad, u); Pedaluje = (a.flagi & 4) != 0;
        KatKorby = Mathf.LerpAngle(a.korba * Mathf.Rad2Deg, b.korba * Mathf.Rad2Deg, u) * Mathf.Deg2Rad;
        we = new Polecenia { manual = (a.flagi & 8) != 0, sprint = (a.flagi & 16) != 0, skret = Mathf.Clamp(KatSkretu / 12, -1, 1) };
        for (int k = 0; k < 2; k++) { kola[k].styk = ziemia; kola[k].kat = Mathf.Repeat(kola[k].kat + predkosc / Rower.R * dt, 2000 * Mathf.PI); }
        if (rozbity && !Rozbity) { Rozbity = true; ZglosUpadek(v); }
        else if (!rozbity && Rozbity) { Rozbity = false; jez.Wstan(); }
    }

    void ZmienChod(bool pieszo)
    {
        if (pieszo == Pieszo) return;
        if (Rozbity) { Rozbity = false; jez.Wstan(); }
        if (!wezel) wezel = new GameObject("Pieszy_zdalny").transform;
        Pieszo = pieszo; chod = default; Pilka = -1; if (pieszo) jez.Zejdz(wezel); else jez.Wsiadz();
    }

    /// <summary>Postać idzie, a pojazd stoi tam, gdzie został.</summary>
    void Idz(Stan a, Stan b, float u, Vector3 p, Quaternion q)
    {
        if ((Typ)a.typ != typ) { typ = (Typ)a.typ; jez.Zmien(typ); }
        wezel.SetPositionAndRotation(p, q); transform.SetPositionAndRotation(a.pojazd, Quaternion.Euler(0, a.katPojazdu, 0)); poprz = transform.rotation;
        we = default; Trik = 0; Pedaluje = false; KatSkretu = Przysiad = predkosc = 0; katowa = Vector3.zero; for (int k = 0; k < 2; k++) kola[k].styk = true;
        Pilka = b.pilka; bool ma = Pilka >= 0 && Pilka < boiska.Pilki.Length;
        chod = new Chod { predkosc = Mathf.Lerp(a.chod, b.chod, u), postep = a.akcja == b.akcja ? Mathf.Lerp(a.postep, b.postep, u) : a.postep, akcja = (Akcja)a.akcja, wLocie = a.wLocie, trzyma = a.trzyma && ma, pilka = ma ? boiska.Pilki[Pilka].transform.position : default };
    }

    public void Usun() { if (!this) return; if (Pieszo) jez.Wsiadz(); if (wezel) Destroy(wezel.gameObject); if (Rozbity) { Rozbity = false; jez.Wstan(); } Destroy(gameObject); }
}
