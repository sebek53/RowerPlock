using UnityEngine;

/// <summary>Stan idącego przechodnia dla animacji postaci.</summary>
public class Przechodzien : Jazda
{
    public override float Predkosc => chod.predkosc;
    public override Vector3 PredkoscKatowa => Vector3.zero;
    public override Vector3 PredkoscLiniowa => transform.forward * chod.predkosc;
    // ocena: 1 zauważył pędzącego gracza, -1 nie zauważył
    [System.NonSerialized] public int cel, skad; [System.NonSerialized] public float tempo, odsun, uskok, postoj, strach, lezy, gapi; [System.NonSerialized] public int ocena; [System.NonSerialized] public bool dzwoni, ranny; [System.NonSerialized] public Jezdziec jez; [System.NonSerialized] public Vector3 sciezka;
    void Awake() { Pieszo = true; for (int i = 0; i < 2; i++) kola[i].styk = true; }
}
