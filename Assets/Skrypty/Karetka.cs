using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pogotowie: po ciężkim wypadku ktoś wzywa karetkę. Przyjeżdża na sygnale, dwoje ratowników biegnie z noszami do rannego,
/// opatruje go i zabiera do karetki. Gdy rannych jest więcej, ratownicy wracają po następnego.
/// </summary>
public class Karetka : MonoBehaviour
{
    public Radiowoz auto; public Policjant[] ludzie; public Transform nosze; public GameObject[] pacjenci; public Policja policja; public Gra gra; public TextAsset json;
    public enum Stan { Spokoj, Wezwanie, Jedzie, Biegna, Opatruja, Niosa, Odjezdza }
    public Stan Teraz { get; private set; }
    /// <summary>Ilu rannych zabrała karetka od początku gry.</summary>
    public int Zabrani { get; private set; }

    const float Postoj = 9, CzasOpatrunku = 6, LimitAkcji = 90;
    readonly List<Przechodzien> ranni = new List<Przechodzien>(); readonly List<Vector2> trasa = new List<Vector2>();
    Nawigacja ulice, biegowe; Przechodzien ranny; float czas, akcja, plan; int ktoryPacjent; float obok;

    void Start()
    {
        var d = DaneZycia.Wczytaj(json); ulice = new Nawigacja(d.ulice); biegowe = new Nawigacja(d.biegowe);
        for (int i = 0; i < ludzie.Length; i++)
        {
            var j = ludzie[i].GetComponent<Jezdziec>(); j.rower = ludzie[i]; ludzie[i].gameObject.SetActive(true); j.UstawPostac(1 - i); j.SkalaGlowy(.88f); j.UstawKolor(null, Color.black); ludzie[i].gameObject.SetActive(false);
        }
        auto.gameObject.SetActive(false); nosze.gameObject.SetActive(false);
    }

    /// <summary>Człowiek jest ranny i sam nie wstanie: leży, dopóki nie przyjadą ratownicy.</summary>
    public void Wezwij(Przechodzien p)
    {
        if (p.ranny) return; p.ranny = true; ranni.Add(p); gra.Komunikat("Ktoś jest ranny! Świadkowie wzywają karetkę", 4); Debug.Log($"[KARETKA] ranny {p.name}, czeka {ranni.Count}");
        if (Teraz == Stan.Spokoj) Zmien(Stan.Wezwanie); else if (Teraz == Stan.Odjezdza) { ranny = p; Zmien(Stan.Jedzie); auto.Stoj = false; auto.Ucisz(false); plan = 0; }
    }

    void Zmien(Stan s) { Teraz = s; czas = 0; if (s == Stan.Wezwanie || s == Stan.Jedzie) akcja = 0; }

    void Update()
    {
        float dt = Time.deltaTime; if (dt <= 0 || Teraz == Stan.Spokoj) return; czas += dt; akcja += dt;
        // Zabezpieczenie: gdy karetka nie może dojechać, ranny po prostu wstaje
        if (akcja > LimitAkcji && Teraz != Stan.Odjezdza && Teraz != Stan.Niosa) { Debug.Log($"[KARETKA] przerwana w stanie {Teraz}"); foreach (var p in ranni) p.ranny = false; ranni.Clear(); ranny = null; Odjedz(); return; }
        switch (Teraz)
        {
            case Stan.Wezwanie: if (czas > 7 && !Wyjedz()) czas = 5; break;
            case Stan.Jedzie: Jedz(dt); break;
            case Stan.Biegna: Biegnij(dt); break;
            case Stan.Opatruja: Opatruj(dt); break;
            case Stan.Niosa: Nies(dt); break;
            case Stan.Odjezdza: Znikaj(dt); break;
        }
    }

    Vector3 Cialo => ranny.jez.PozycjaCiala;

    /// <summary>Karetka pojawia się na ulicy 70-160 metrów od rannego, w miejscu, którego gracz nie widzi.</summary>
    bool Wyjedz()
    {
        ranny = ranni[0]; int cel = ulice.Najblizszy(Cialo), start = -1; float naj = float.MaxValue; var kam = Camera.main; var srodek = new Vector3(ulice.Punkty[cel].x, 0, ulice.Punkty[cel].y);
        for (int i = 0; i < 14; i++)
        {
            int w = ulice.Losowy(srodek, 70, 160); if (w < 0) break; if (!ulice.Trasa(w, cel, trasa) || trasa.Count < 4) continue;
            Vector3 p = DaneZycia.NaZiemi(new Vector3(ulice.Punkty[w].x, 0, ulice.Punkty[w].y)) + Vector3.up, e = kam.WorldToViewportPoint(p); bool widac = e.z > 0 && e.x > -.1f && e.x < 1.1f && !Physics.Linecast(kam.transform.position, p, DaneZycia.Podloze, QueryTriggerInteraction.Ignore);
            float dl = widac ? 400 : 0; for (int j = 1; j < trasa.Count; j++) dl += (trasa[j] - trasa[j - 1]).magnitude; if (dl < naj) { naj = dl; start = w; }
        }
        if (start < 0 || !ulice.Trasa(start, cel, trasa) || trasa.Count < 2) return false;
        auto.Postaw(trasa); auto.Wlacz(true); auto.Ucisz(false); auto.Zaloga(true); Zmien(Stan.Jedzie); plan = 3; Debug.Log($"[KARETKA] rusza, trasa {naj:0} m"); return true;
    }

    void Jedz(float dt)
    {
        float d = (auto.transform.position - Cialo).magnitude; auto.Stoj = d < Postoj;
        if ((plan -= dt) <= 0) { plan = 3; if (ulice.Trasa(ulice.Najblizszy(auto.transform.position + auto.transform.forward * 3), ulice.Najblizszy(Cialo), trasa) && trasa.Count > 1) auto.Jedz(trasa); }
        bool zastawiona = auto.Zablokowany > 2 && auto.Zablokowany < 4 && d < 40; if (zastawiona) auto.Stoj = true;
        if (auto.Predkosc < .4f && czas > 2 && (auto.Stoj || auto.NaMiejscu)) Wysiadz();
    }

    void Wysiadz()
    {
        auto.Stoj = true; auto.Ucisz(true); auto.Zaloga(false); var t = auto.transform; Dzwiek.Graj("drzwi", t.position, .8f);
        for (int i = 0; i < ludzie.Length; i++) ludzie[i].Postaw(DaneZycia.NaZiemi(t.position + t.right * (i == 0 ? -1.45f : 1.45f) - t.forward * (i == 0 ? 2.2f : -.6f)), t.eulerAngles.y + 180);
        Pacjent(false); ludzie[1].Powiedz("Pogotowie! Proszę się odsunąć!", 3); Ruszaj();
    }

    void Ruszaj() { Zmien(Stan.Biegna); Debug.Log($"[KARETKA] ratownicy biegną {(auto.transform.position - Cialo).magnitude:0} m"); }

    /// <summary>Nosze jadą przed pierwszym ratownikiem, który je pcha.</summary>
    void Nosze(bool widoczne = true)
    {
        nosze.gameObject.SetActive(widoczne); if (!widoczne) return; var t = ludzie[0].transform; obok = Mathf.MoveTowards(obok, Teraz == Stan.Opatruja ? 1 : 0, Time.deltaTime * 1.5f);      // przy opatrywaniu stoją z boku, nie nad rannym
        nosze.SetPositionAndRotation(DaneZycia.NaZiemi(t.position + t.forward * Mathf.Lerp(1.42f, -.2f, obok) + t.right * (1.05f * obok)), Quaternion.Euler(0, t.eulerAngles.y, 0));
    }
    void Pacjent(bool tak) { for (int i = 0; i < pacjenci.Length; i++) pacjenci[i].SetActive(tak && i == ktoryPacjent); }

    /// <summary>Miejsca przy rannym: pierwszy ratownik z jednej strony, drugi z przeciwnej.</summary>
    Vector3 Obok(int i) { Vector3 w = Quaternion.Euler(0, ranny.jez.KatLezenia + 90, 0) * Vector3.forward; return DaneZycia.NaZiemi(Cialo + w * (i == 0 ? 1.9f : -.75f)); }

    void Biegnij(float dt)
    {
        int gotowi = 0; for (int i = 0; i < ludzie.Length; i++) if (ludzie[i].Idz(biegowe, Obok(i), i == 0 ? 3.6f : 4.4f, .5f, dt, Cialo)) gotowi++;
        Nosze(); if (gotowi < ludzie.Length && czas < 35) return;
        Zmien(Stan.Opatruja); ludzie[1].Powiedz("Słyszy mnie pan? Spokojnie, pomagamy".Replace("pan?", ranny.jez.Ktora == 0 ? "pan?" : "pani?"), 3.5f); Debug.Log("[KARETKA] opatrują");
    }

    void Opatruj(float dt)
    {
        for (int i = 0; i < ludzie.Length; i++) { ludzie[i].Idz(biegowe, Obok(i), 1, 1.5f, dt, Cialo); ludzie[i].chod.kuca = i == 1; }
        Nosze(); if (czas < CzasOpatrunku) return;
        // Ranny znika z ziemi i pojawia się na noszach
        ludzie[1].chod.kuca = false; ktoryPacjent = ranny.jez.Ktora; ranni.Remove(ranny); ranny.ranny = false; ranny.lezy = 0; ranny.jez.Podnies(); ranny.gameObject.SetActive(false); ranny = null; Zabrani++;
        Pacjent(true); ludzie[0].Powiedz("Zabieramy do szpitala", 3); Zmien(Stan.Niosa); Debug.Log($"[KARETKA] ranny na noszach, zabrani {Zabrani}");
    }

    void Nies(float dt)
    {
        Transform t = auto.transform; bool dojechali = ludzie[0].Idz(biegowe, t.position - t.forward * (auto.dlugosc / 2 + 2.1f), 1.9f, .7f, dt, t.position); ludzie[1].Idz(biegowe, t.position - t.forward * (auto.dlugosc / 2 + 1.2f) + t.right * 1.3f, 1.9f, .6f, dt, t.position);
        Nosze(); if (!dojechali && czas < 40) return; Dzwiek.Graj("drzwi", t.position, .8f); Pacjent(false);
        ranni.RemoveAll(p => !p.gameObject.activeSelf); Przechodzien nastepny = null; foreach (var p in ranni) if (!nastepny || (p.jez.PozycjaCiala - t.position).sqrMagnitude < (nastepny.jez.PozycjaCiala - t.position).sqrMagnitude) nastepny = p;
        if (nastepny) { ranny = nastepny; akcja = 0; if ((Cialo - t.position).magnitude < 45) { Ruszaj(); return; } Wsiadaj(); Zmien(Stan.Jedzie); plan = 0; return; }
        Odjedz();
    }

    void Wsiadaj() { foreach (var p in ludzie) { p.chod.kuca = false; p.gameObject.SetActive(false); } Nosze(false); auto.Zaloga(true); auto.Stoj = false; auto.Ucisz(false); }

    void Odjedz() { Wsiadaj(); Zmien(Stan.Odjezdza); plan = 0; if (!auto.gameObject.activeSelf) Zmien(Stan.Spokoj); }

    void Znikaj(float dt)
    {
        if ((plan -= dt) <= 0) { plan = 8; int c = ulice.Losowy(auto.transform.position, 120, 260); if (c >= 0 && ulice.Trasa(ulice.Najblizszy(auto.transform.position + auto.transform.forward * 3), c, trasa) && trasa.Count > 1) auto.Jedz(trasa); }
        float d = (auto.transform.position - policja.Gracz).magnitude; if (d > 110 || d > 45 && czas > 60 || czas > 120) { auto.Wlacz(false); auto.gameObject.SetActive(false); Zmien(Stan.Spokoj); Debug.Log("[KARETKA] odjechała"); }
    }
}
