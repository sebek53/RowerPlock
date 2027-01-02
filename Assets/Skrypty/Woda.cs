using UnityEngine;

/// <summary>Wisła: kto do niej wpadnie, ląduje z pluskiem z powrotem w ostatnim suchym miejscu.</summary>
public class Woda : MonoBehaviour
{
    public Gra gra; public Rower rower; public Pieszy pieszy;
    Vector3 sucho, kandydat; float katSuchy, katKandydata, czas, mokro; public int Kapiele { get; private set; }

    Transform Gracz => pieszy.Auto ? pieszy.Auto.transform : rower.Pieszo ? pieszy.transform : rower.transform;

    void Update()
    {
        if (Kanaly.Wewnatrz) return; var t = Gracz; Vector3 p = t.position; float poziom = Otoczenie.Dane.woda, dno = Otoczenie.Dane.Teren(p.x, p.z);
        if (dno > poziom - .35f || p.y > poziom - .25f)
        {
            mokro = 0; if ((czas -= Time.deltaTime) > 0 || dno < poziom + .6f) return; czas = .5f;
            // Zapamiętane jest miejsce sprzed chwili, a nie sam brzeg
            sucho = kandydat; katSuchy = katKandydata; kandydat = p; katKandydata = t.eulerAngles.y; return;
        }
        if (mokro == 0) { Dzwiek.Graj("plask", p, 1, .45f); Dzwiek.Graj("plask", p, .8f, .7f); Kapiele++; gra.Komunikat("Wpadasz do Wisły!", 2.5f); }
        if ((mokro += Time.deltaTime) < .7f) return; mokro = 0; if (sucho == Vector3.zero) { gra.Teleport(1); return; }
        float kat = katSuchy + 180; Vector3 cel = DaneZycia.NaZiemi(sucho) + Vector3.up * .2f;
        if (pieszy.Auto) pieszy.Auto.Postaw(cel, Quaternion.Euler(0, kat, 0)); else if (rower.Pieszo) pieszy.Przenies(cel, kat); else gra.Postaw(cel, kat);
        Debug.Log($"[WODA] kąpiel {Kapiele}, powrót na {cel}");
    }
}
