using UnityEngine;

/// <summary>Wczytuje dane osiedla raz i udostępnia je drzewom, trawie i napisom.</summary>
[DefaultExecutionOrder(-100)]
public class Otoczenie : MonoBehaviour
{
    public TextAsset json, maska; public Rower gracz; public Bounds[] bezTrawy;   // nawierzchnie skateparku, których nie ma na ortofotomapie
    public static DaneOsiedla Dane { get; private set; }

    void Awake()
    {
        Dane = DaneOsiedla.Wczytaj(json, maska); foreach (var b in bezTrawy) Dane.Wytnij(b);
    }
}
