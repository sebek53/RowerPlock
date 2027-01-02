using UnityEngine;

public enum Typ { Rower, Hulajnoga, Elektryczna, Deskorolka }

/// <summary>Własności jezdne pojazdu.</summary>
public class Pojazd
{
    public string nazwa, opis;
    public float moc, mocSprint, silaMax, vMax, vSprint, skok, katMax, tarcie, toczenie, promienKola;
    public bool naped;                                  // silnik zamiast nóg

    public string[] triki = new string[0];              // pod klawiszami U, I, O, P, K, L

    public static readonly Pojazd[] Wszystkie =
    {
        new Pojazd { nazwa = "Rower", opis = "Najszybszy na zjazdach\ni najlepszy do trików", moc = 800, mocSprint = 1500, silaMax = 255, vMax = 10.5f, vSprint = 15.5f, skok = 1, katMax = 42, tarcie = 1.35f, toczenie = .007f, promienKola = .335f, triki = new[] { "Barspin", "Tailwhip", "X-up", "No Hander", "Superman", "Tabletop" } },
        new Pojazd { nazwa = "Hulajnoga", opis = "Odpychasz się nogą,\nzwrotna i skoczna", moc = 620, mocSprint = 1000, silaMax = 215, vMax = 7.2f, vSprint = 10.2f, skok = 1.08f, katMax = 40, tarcie = 1.3f, toczenie = .010f, promienKola = .10f, triki = new[] { "Tailwhip", "Barspin", "Heelwhip", "Indy Grab", "Double Whip", "No Hander" } },
        new Pojazd { nazwa = "Hulajnoga elektryczna", opis = "Sam gaz: 20 km/h,\nShift: tryb sport 32 km/h", moc = 800, mocSprint = 1250, silaMax = 235, vMax = 5.8f, vSprint = 9.1f, skok = .78f, katMax = 38, tarcie = 1.3f, toczenie = .010f, promienKola = .125f, naped = true, triki = new[] { "Tailwhip", "Barspin", "Heelwhip", "Indy Grab", "Double Whip", "No Hander" } },
        new Pojazd { nazwa = "Deskorolka", opis = "Stoisz bokiem,\nnajwyższe ollie", moc = 560, mocSprint = 900, silaMax = 205, vMax = 7, vSprint = 9.6f, skok = 1.22f, katMax = 30, tarcie = 1.3f, toczenie = .012f, promienKola = .034f, triki = new[] { "Kickflip", "Heelflip", "360 Shove-it", "360 Flip", "Laser Flip", "Double Kickflip" } }
    };
}

/// <summary>Co gracz na piechotę robi rękami lub nogą.</summary>
public enum Akcja : byte { Brak, Zamach, Rzut, ZamachNoga, Kop, Wspinanie, Telefon }

/// <summary>Stan gracza na piechotę potrzebny do animacji.</summary>
public struct Chod { public float predkosc, postep; public bool wLocie, trzyma, wAucie, kuca; public Akcja akcja; public Vector3 pilka; }

/// <summary>
/// Stan jazdy potrzebny do animacji postaci. Wypełnia go fizyka (Rower)
/// albo dane z sieci (Zdalny), więc jeździec wygląda tak samo u wszystkich graczy.
/// </summary>
public abstract class Jazda : MonoBehaviour
{
    public struct Kolo { public bool styk; public Vector3 punkt, normalna; public float ugiecie, nacisk, obroty, kat; }

    public Typ typ;
    public Polecenia we;
    public int postac;                                  // 0: chłopiec, 1: dziewczyna
    public readonly Kolo[] kola = new Kolo[2];
    public Pojazd Dane => Pojazd.Wszystkie[(int)typ];
    public bool Pieszo { get; protected set; }           // gracz zszedł, pojazd stoi
    public Chod chod;
    public int Trik { get; protected set; }              // 0: żaden, 1-4: numer triku pojazdu
    public float PostepTriku { get; protected set; }
    public bool Rozbity { get; protected set; }
    public bool NaZiemi => kola[0].styk || kola[1].styk;
    public float KatSkretu { get; protected set; }
    public float KatKorby { get; protected set; }
    /// <summary>Kąt korby do rysowania, wygładzony między krokami fizyki.</summary>
    public virtual float KorbaObrazu => KatKorby;
    public bool Pedaluje { get; protected set; }
    public float Przysiad { get; protected set; }
    public abstract float Predkosc { get; }
    public abstract Vector3 PredkoscKatowa { get; }
    public abstract Vector3 PredkoscLiniowa { get; }
    /// <summary>Okrzyk pokazywany nad głową.</summary>
    public string Dymek => Time.time < dymekDo ? dymek : ""; string dymek; float dymekDo;
    public void Powiedz(string s, float czas = 2.2f) { dymek = s; dymekDo = Time.time + czas; }
    public event System.Action<Vector3> Upadek;         // prędkość w chwili upadku
    protected void ZglosUpadek(Vector3 v) => Upadek?.Invoke(v);
}
