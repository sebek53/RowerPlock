using UnityEngine;

/// <summary>Stan idącego przechodnia dla animacji postaci.</summary>
public class Przechodzien : Jazda
{
    public override float Predkosc => chod.predkosc;
    public override Vector3 PredkoscKatowa => Vector3.zero;
    public override Vector3 PredkoscLiniowa => transform.forward * chod.predkosc;
    [System.NonSerialized] public int cel, skad; [System.NonSerialized] public float tempo, odsun, uskok, postoj; [System.NonSerialized] public Vector3 sciezka;
    void Awake() { Pieszo = true; for (int i = 0; i < 2; i++) kola[i].styk = true; }
}
