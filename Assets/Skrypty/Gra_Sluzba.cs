using UnityEngine;

/// <summary>Obraz i napisy trybu policjanta.</summary>
public partial class Gra
{
    public Sluzba sluzba;

    /// <summary>Punkty za sprawę, z dużym napisem na środku.</summary>
    public void Nagroda(int pkt, string co) { Dopisz(pkt); trik = $"{co}   +{pkt}"; trikCzas = 3.5f; }

    /// <summary>W czasie wezwania trzeba dojechać, a nie przenieść się na miejsce.</summary>
    bool NaWezwaniu() { if (!sluzba.Wezwany) return false; Komunikat("Masz wezwanie, trzeba tam dojechać"); return true; }

    /// <summary>Karta sprawy po prawej: portret, opis, czas i odległość, a u góry strzałka do celu.</summary>
    void RysujSluzbe(float sz)
    {
        var s = sluzba; float x = sz - 420, y = 110;
        if (!s.Wezwany)
        {
            GUI.Box(new Rect(x, y, 390, 96), GUIContent.none, ramka); GUI.Label(new Rect(x + 20, y + 10, 360, 80), $"<b>{s.Stopien}</b>\n<size=20>Czekasz na wezwanie{new string('.', (int)(Time.time * 2) % 4)}</size>", maly); return;
        }
        bool portret = s.Portret; float wys = portret ? 462 : 232; GUI.Box(new Rect(x, y, 390, wys), GUIContent.none, ramka); bool niebieski = Mathf.Repeat(Time.time * 2, 1) < .5f;
        GUI.Label(new Rect(x + 20, y + 10, 360, 40), $"<b><color={(niebieski ? "#7db4ff" : "#ffffff")}>{s.Tytul}</color></b>", maly);
        if (portret) { GUI.color = Color.white; GUI.DrawTexture(new Rect(x + 92, y + 52, 206, 232), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(x + 98, y + 58, 194, 220), s.Portret, ScaleMode.ScaleAndCrop); }
        float yt = y + (portret ? 292 : 54); GUI.Label(new Rect(x + 20, yt, 365, 100), $"<size=20>{s.Opis}</size>", maly);
        float odl = Vector3.Distance(s.Cel, pieszy.Aktywny ? pieszy.transform.position : rower.transform.position); GUI.Label(new Rect(x + 20, yt + 92, 365, 36), $"<size=22><b>{odl:0} m</b>     czas {(int)s.Pozostalo / 60}:{(int)s.Pozostalo % 60:00}</size>", maly);
        if (s.Postep > .02f) { GUI.DrawTexture(new Rect(x + 20, yt + 130, 350, 14), tlo); GUI.DrawTexture(new Rect(x + 22, yt + 132, 346 * s.Postep, 10), pasek); }
        Wskaz(sz, s.Cel, 60);
    }

    /// <summary>Przycisk trybu w menu.</summary>
    void PrzyciskSluzby(float x)
    {
        if (GUI.Button(new Rect(x, 898, 380, 62), GUIContent.none, sluzba.Trwa ? wybrany : przycisk))
        {
            if (sluzba.Trwa) sluzba.Zakoncz(); else if (!Scigany() && MoznaWejsc()) { wZjezdzie = false; miejsce = -1; if (wyzwania.Trwa >= 0) wyzwania.Przerwij("Zaczynasz służbę"); sluzba.Zacznij(); OtworzMenu(false); }
        }
        GUI.Label(new Rect(x + 20, 902, 355, 60), $"<b>Tryb policjanta: {(sluzba.Trwa ? "tak" : "nie")}</b>\n<size=19>{sluzba.Stopien}, spraw: {sluzba.Zalatwione}{(sluzba.DoAwansu > 0 ? $", do awansu {sluzba.DoAwansu}" : "")}</size>", maly);
    }

    const string PomocSluzby = "<b>SŁUŻBA</b>\nCzekaj na wezwanie. Po prawej zobaczysz portret,\nopis i odległość, a strzałka pokaże kierunek.\n\n<b>W</b> gaz     <b>S</b> hamulec, potem wsteczny     <b>A / D</b> skręt\n<b>Q</b> syrena     <b>F</b> klakson     <b>Spacja</b> ręczny     <b>E</b> wysiądź\n\n" +
        "<b>POSZUKIWANY</b>  trzymaj się blisko, aż się podda,\nwysiądź i załóż kajdanki (<b>E</b>)\n<b>ZAGINIONY</b>  znajdź w okolicy i podejdź (<b>E</b>)\n<b>PIRAT DROGOWY</b>  jedź za nim na sygnale, potem\nskontroluj kierowcę (<b>E</b>)\n<b>WYPADEK</b>  pilnuj rannego do przyjazdu karetki\n\n" +
        "Na sygnale wolno jechać szybciej i po chodniku.\nZa potrącenie i stłuczkę jest skarga.\n\n<b>R</b> radiowóz podjeżdża albo wraca na ulicę\n<b>M</b> menu, tam kończysz służbę     <b>H</b> ukryj";
}
